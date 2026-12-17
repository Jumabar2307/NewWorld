using System.IO;
using NewWorld.Data;
using NewWorld.Rendering;
using UnityEditor;
using UnityEngine;

namespace NewWorld.Editor
{
    /// <summary>
    /// Genera el atlas de texturas de detalle del terreno (128x128, 15 patrones de 32x32)
    /// y el material NewWorld/WorldTerrain.
    /// Cada patrón es un mapa de sombreado pixel art (no un color): el shader lo multiplica
    /// sobre el color de la paleta, así de lejos se ve el color plano y de cerca la textura.
    /// Canales: R = multiplicador de luz (0.5 = color base), G = píxel mecido por el viento,
    /// B = píxel que destella. Todos los patrones son cíclicos (sin costuras).
    /// </summary>
    public static class PixelArtTerrainGenerator
    {
        public const string TerrainFolder = "Assets/Art/Terrain";
        public const string AtlasPath = TerrainFolder + "/terrain_detail_atlas.png";
        public const string PreviewPath = TerrainFolder + "/terrain_detail_preview.png";
        public const string MaterialPath = TerrainFolder + "/WorldTerrain.mat";
        public const string ShaderPath = "Assets/Shaders/WorldTerrain.shader";

        // Rampa de sombreado pixel art (multiplicadores sobre el color de la paleta)
        private const float Dark2 = 0.72f;
        private const float Dark = 0.86f;
        private const float Base = 1.00f;
        private const float Light = 1.12f;
        private const float High = 1.26f;

        private const int N = TerrainDetailLayout.TileTexels;

        private sealed class Pattern
        {
            public readonly float[] shade = new float[N * N];
            public readonly bool[] sway = new bool[N * N];
            public readonly bool[] twinkle = new bool[N * N];

            public Pattern(float fill)
            {
                for (int i = 0; i < shade.Length; i++) shade[i] = fill;
            }

            private static int Wrap(int v) => ((v % N) + N) % N;
            private static int Idx(int x, int y) => Wrap(y) * N + Wrap(x);

            public void Set(int x, int y, float s, bool swayPixel = false, bool twinklePixel = false)
            {
                int i = Idx(x, y);
                shade[i] = s;
                sway[i] = swayPixel;
                twinkle[i] = twinklePixel;
            }

            public float Get(int x, int y) => shade[Idx(x, y)];
        }

        [MenuItem("NewWorld/Regenerar texturas de terreno")]
        public static void GenerateFromMenu()
        {
            GenerateAll();
            Debug.Log("[NewWorld] Atlas de texturas de terreno y material WorldTerrain regenerados.");
        }

        public static Texture2D GenerateAll()
        {
            Directory.CreateDirectory(TerrainFolder);

            Pattern[] patterns = BuildPatterns();
            WriteAtlas(patterns);
            WritePreview(patterns);

            AssetDatabase.ImportAsset(AtlasPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(PreviewPath, ImportAssetOptions.ForceUpdate);
            ConfigureDataTextureImporter(AtlasPath);
            ConfigurePreviewImporter(PreviewPath);

            Texture2D atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath);
            EnsureMaterial(atlas);
            return atlas;
        }

        public static Texture2D LoadAtlas() => AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath);
        public static Material LoadMaterial() => AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);

        // ---------------------------------------------------------------------
        // Patrones
        // ---------------------------------------------------------------------

        private static Pattern[] BuildPatterns()
        {
            Pattern[] p = new Pattern[TerrainDetailLayout.TileCount];

            p[(int)TileType.DeepWater] = Water(101, shallow: false);
            p[(int)TileType.ShallowWater] = Water(202, shallow: true);
            p[(int)TileType.Sand] = Sand(303);
            p[(int)TileType.Dirt] = Dirt(404, fertile: false);
            p[(int)TileType.FertileDirt] = Dirt(505, fertile: true);
            p[(int)TileType.Mountain] = Rock(606);
            p[(int)TileType.HighMountain] = Snow(707);

            p[TerrainDetailLayout.GetBiomeTileIndex(BiomeType.Forest, false)] = Grass(811, tufts: 24, minH: 1, maxH: 2, noiseLow: 0.95f, noiseHigh: 1.04f, sparkles: 0, tip: Light);
            p[TerrainDetailLayout.GetBiomeTileIndex(BiomeType.Forest, true)] = Grass(812, tufts: 34, minH: 2, maxH: 3, noiseLow: 0.93f, noiseHigh: 1.05f, sparkles: 0, tip: Light);

            p[TerrainDetailLayout.GetBiomeTileIndex(BiomeType.Savanna, false)] = Grass(821, tufts: 16, minH: 1, maxH: 2, noiseLow: 0.93f, noiseHigh: 1.05f, sparkles: 0, tip: Light);
            p[TerrainDetailLayout.GetBiomeTileIndex(BiomeType.Savanna, true)] = Grass(822, tufts: 26, minH: 2, maxH: 3, noiseLow: 0.91f, noiseHigh: 1.06f, sparkles: 0, tip: Light);

            p[TerrainDetailLayout.GetBiomeTileIndex(BiomeType.Jungle, false)] = Grass(831, tufts: 30, minH: 1, maxH: 2, noiseLow: 0.93f, noiseHigh: 1.05f, sparkles: 0, tip: Light);
            p[TerrainDetailLayout.GetBiomeTileIndex(BiomeType.Jungle, true)] = Grass(832, tufts: 42, minH: 2, maxH: 3, noiseLow: 0.91f, noiseHigh: 1.06f, sparkles: 0, tip: Light);

            p[TerrainDetailLayout.GetBiomeTileIndex(BiomeType.MagicForest, false)] = Grass(841, tufts: 22, minH: 1, maxH: 2, noiseLow: 0.94f, noiseHigh: 1.05f, sparkles: 7, tip: High);
            p[TerrainDetailLayout.GetBiomeTileIndex(BiomeType.MagicForest, true)] = Grass(842, tufts: 32, minH: 2, maxH: 3, noiseLow: 0.92f, noiseHigh: 1.06f, sparkles: 11, tip: High);

            for (int i = 0; i < p.Length; i++)
            {
                if (p[i] == null) p[i] = new Pattern(Base);
            }

            return p;
        }

        private static Pattern Water(int seed, bool shallow)
        {
            Pattern t = new Pattern(Base);
            ApplyNoiseBands(t, seed, 16, shallow ? 0.95f : 0.92f, Base, 0.38f, 2f);
            System.Random rng = new System.Random(seed + 1);

            // Crestas de ola en forma de arco: "LLL" con los extremos un píxel más abajo
            int crests = shallow ? 14 : 9;
            for (int c = 0; c < crests; c++)
            {
                int x = rng.Next(N);
                int y = rng.Next(N);
                int len = 3 + rng.Next(3);
                for (int i = 0; i < len; i++)
                {
                    bool glint = i == len / 2 && rng.NextDouble() < 0.6;
                    t.Set(x + i, y, glint && shallow ? High : Light, false, glint);
                }
                t.Set(x - 1, y - 1, Light);
                t.Set(x + len, y - 1, Light);
            }

            // Valles oscuros entre olas
            int troughs = shallow ? 6 : 10;
            for (int c = 0; c < troughs; c++)
            {
                int x = rng.Next(N);
                int y = rng.Next(N);
                int len = 2 + rng.Next(3);
                for (int i = 0; i < len; i++)
                {
                    if (t.Get(x + i, y) <= Base) t.Set(x + i, y, Dark);
                }
            }

            if (shallow)
            {
                // Piedrecitas del fondo que se transparentan
                for (int c = 0; c < 5; c++)
                {
                    int x = rng.Next(N);
                    int y = rng.Next(N);
                    if (t.Get(x, y) <= Base) t.Set(x, y, Dark);
                }
            }

            return t;
        }

        private static Pattern Sand(int seed)
        {
            Pattern t = new Pattern(Base);
            ApplyNoiseBands(t, seed, 16, 0.96f, 1.04f, 0.35f, 0.65f);
            System.Random rng = new System.Random(seed + 1);

            // Ondas de duna: línea clara con su sombra debajo
            for (int c = 0; c < 10; c++)
            {
                int x = rng.Next(N);
                int y = rng.Next(N);
                int len = 3 + rng.Next(3);
                for (int i = 0; i < len; i++)
                {
                    int yy = y + i / 3;
                    t.Set(x + i, yy, Light);
                    t.Set(x + i, yy - 1, Dark);
                }
            }

            for (int c = 0; c < 22; c++) t.Set(rng.Next(N), rng.Next(N), Dark);
            for (int c = 0; c < 14; c++) t.Set(rng.Next(N), rng.Next(N), Light);

            // Guijarros con brillo arriba
            for (int c = 0; c < 2; c++)
            {
                int x = rng.Next(N);
                int y = rng.Next(N);
                t.Set(x, y, Dark2);
                t.Set(x + 1, y, Dark);
                t.Set(x, y + 1, High);
            }

            return t;
        }

        private static Pattern Dirt(int seed, bool fertile)
        {
            Pattern t = new Pattern(Base);
            ApplyNoiseBands(t, seed, 8, fertile ? 0.88f : 0.92f, fertile ? 1.08f : 1.07f, 0.33f, 0.68f);
            System.Random rng = new System.Random(seed + 1);

            // Terrones: luz arriba, sombra abajo
            int clumps = fertile ? 16 : 12;
            for (int c = 0; c < clumps; c++)
            {
                int x = rng.Next(N);
                int y = rng.Next(N);
                int w = 2 + rng.Next(2);
                for (int i = 0; i < w; i++)
                {
                    t.Set(x + i, y + 1, Light);
                    t.Set(x + i, y, Base);
                    t.Set(x + i, y - 1, Dark);
                }
            }

            if (fertile)
            {
                // Humus: motitas muy oscuras
                for (int c = 0; c < 14; c++) t.Set(rng.Next(N), rng.Next(N), Dark2);
            }
            else
            {
                // Grietas secas
                for (int c = 0; c < 3; c++)
                {
                    int x = rng.Next(N);
                    int y = rng.Next(N);
                    int steps = 4 + rng.Next(3);
                    for (int s = 0; s < steps; s++)
                    {
                        t.Set(x, y, Dark2);
                        x += rng.Next(2) == 0 ? 1 : 0;
                        y += rng.Next(3) - 1;
                    }
                }
            }

            // Piedrecitas
            int pebbles = fertile ? 2 : 4;
            for (int c = 0; c < pebbles; c++)
            {
                int x = rng.Next(N);
                int y = rng.Next(N);
                t.Set(x, y, High);
                t.Set(x, y - 1, Dark2);
            }

            return t;
        }

        private static Pattern Rock(int seed)
        {
            Pattern t = new Pattern(Base);
            System.Random rng = new System.Random(seed);

            // Bloques de roca (Voronoi cíclico) iluminados desde arriba-izquierda
            const int count = 7;
            Vector2[] pts = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                pts[i] = new Vector2((float)rng.NextDouble() * N, (float)rng.NextDouble() * N);
            }

            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    float d1 = float.MaxValue;
                    float d2 = float.MaxValue;
                    Vector2 rel = Vector2.zero;
                    for (int i = 0; i < count; i++)
                    {
                        float dx = WrapDelta(x + 0.5f - pts[i].x);
                        float dy = WrapDelta(y + 0.5f - pts[i].y);
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        if (d < d1)
                        {
                            d2 = d1;
                            d1 = d;
                            rel = new Vector2(dx, dy);
                        }
                        else if (d < d2)
                        {
                            d2 = d;
                        }
                    }

                    float lit = (-rel.x + rel.y) / 6f;
                    float s;
                    if (d2 - d1 < 1.1f) s = Dark2;
                    else if (d2 - d1 < 2.2f && lit < 0f) s = Dark;
                    else if (lit > 0.45f) s = Light;
                    else if (lit < -0.55f) s = Dark;
                    else s = Base;

                    t.Set(x, y, s);
                }
            }

            for (int c = 0; c < 4; c++) t.Set(rng.Next(N), rng.Next(N), High);
            return t;
        }

        private static Pattern Snow(int seed)
        {
            Pattern t = new Pattern(Base);
            ApplyNoiseBands(t, seed, 16, 0.92f, Base, 0.38f, 2f);
            ApplyNoiseBands(t, seed + 7, 8, 0.96f, Base, 0.30f, 2f);
            System.Random rng = new System.Random(seed + 1);

            // Rocas que asoman entre la nieve
            for (int c = 0; c < 3; c++)
            {
                int x = rng.Next(N);
                int y = rng.Next(N);
                t.Set(x, y, Dark2);
                t.Set(x + 1, y, Dark2);
                t.Set(x, y + 1, Dark);
                t.Set(x + 1, y - 1, Dark);
            }

            // Purpurina de nieve
            for (int c = 0; c < 10; c++) t.Set(rng.Next(N), rng.Next(N), Base, false, true);
            return t;
        }

        private static Pattern Grass(int seed, int tufts, int minH, int maxH, float noiseLow, float noiseHigh, int sparkles, float tip)
        {
            Pattern t = new Pattern(Base);
            ApplyNoiseBands(t, seed, 8, noiseLow, noiseHigh, 0.35f, 0.65f);
            System.Random rng = new System.Random(seed + 1);

            // Matojos de 2-3 briznas: raíz en sombra, cuerpo y punta clara (la punta se mece)
            for (int c = 0; c < tufts; c++)
            {
                int x = rng.Next(N);
                int y = rng.Next(N);
                int blades = 2 + rng.Next(2);
                int start = x - blades / 2;
                for (int b = 0; b < blades; b++)
                {
                    int bx = start + b;
                    int h = (blades == 3 && b == 1) ? maxH : minH + rng.Next(maxH - minH + 1);
                    t.Set(bx, y, Dark);
                    for (int k = 1; k <= h; k++)
                    {
                        bool top = k == h;
                        t.Set(bx, y + k, top ? tip : 1.05f, top, false);
                    }
                }
            }

            for (int c = 0; c < sparkles; c++) t.Set(rng.Next(N), rng.Next(N), High, false, true);
            return t;
        }

        // ---------------------------------------------------------------------
        // Utilidades
        // ---------------------------------------------------------------------

        private static float WrapDelta(float d)
        {
            return d - N * Mathf.Round(d / N);
        }

        /// <summary>Ruido de valor cíclico (period debe dividir a N).</summary>
        private static float[] TileableNoise(int seed, int period)
        {
            int lattice = Mathf.Max(1, N / period);
            System.Random rng = new System.Random(seed);
            float[] grid = new float[lattice * lattice];
            for (int i = 0; i < grid.Length; i++) grid[i] = (float)rng.NextDouble();

            float[] result = new float[N * N];
            for (int y = 0; y < N; y++)
            {
                float gy = y / (float)period;
                int y0 = Mathf.FloorToInt(gy) % lattice;
                int y1 = (y0 + 1) % lattice;
                float ty = Mathf.SmoothStep(0f, 1f, gy - Mathf.Floor(gy));

                for (int x = 0; x < N; x++)
                {
                    float gx = x / (float)period;
                    int x0 = Mathf.FloorToInt(gx) % lattice;
                    int x1 = (x0 + 1) % lattice;
                    float tx = Mathf.SmoothStep(0f, 1f, gx - Mathf.Floor(gx));

                    float a = Mathf.Lerp(grid[y0 * lattice + x0], grid[y0 * lattice + x1], tx);
                    float b = Mathf.Lerp(grid[y1 * lattice + x0], grid[y1 * lattice + x1], tx);
                    result[y * N + x] = Mathf.Lerp(a, b, ty);
                }
            }

            return result;
        }

        private static void ApplyNoiseBands(Pattern t, int seed, int period, float low, float high, float lowThreshold, float highThreshold)
        {
            float[] noise = TileableNoise(seed, period);
            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    float n = noise[y * N + x];
                    if (n < lowThreshold) t.Set(x, y, low);
                    else if (n > highThreshold) t.Set(x, y, high);
                }
            }
        }

        private static void WriteAtlas(Pattern[] patterns)
        {
            int cols = TerrainDetailLayout.AtlasColumns;
            int size = TerrainDetailLayout.AtlasSize;
            Color32[] pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(128, 0, 0, 255);

            for (int p = 0; p < patterns.Length; p++)
            {
                int ox = (p % cols) * N;
                int oy = (p / cols) * N;
                Pattern pat = patterns[p];
                for (int y = 0; y < N; y++)
                {
                    for (int x = 0; x < N; x++)
                    {
                        int i = y * N + x;
                        byte r = (byte)Mathf.RoundToInt(Mathf.Clamp(pat.shade[i], 0f, 2f) * 127.5f);
                        pixels[(oy + y) * size + ox + x] = new Color32(
                            r,
                            pat.sway[i] ? (byte)255 : (byte)0,
                            pat.twinkle[i] ? (byte)255 : (byte)0,
                            255);
                    }
                }
            }

            SavePng(AtlasPath, size, size, pixels, linear: true);
        }

        /// <summary>
        /// Vista previa a color (patrón x color de paleta) para revisar el arte a simple vista.
        /// </summary>
        private static void WritePreview(Pattern[] patterns)
        {
            TilePalette palette = ScriptableObject.CreateInstance<TilePalette>();
            palette.ResetToDefaults();

            int cols = TerrainDetailLayout.AtlasColumns;
            int size = TerrainDetailLayout.AtlasSize;
            Color32[] pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(20, 18, 28, 255);

            for (int p = 0; p < patterns.Length; p++)
            {
                Color32 baseColor = ResolvePreviewColor(palette, p);
                int ox = (p % cols) * N;
                int oy = (p / cols) * N;
                Pattern pat = patterns[p];
                for (int y = 0; y < N; y++)
                {
                    for (int x = 0; x < N; x++)
                    {
                        float m = pat.shade[y * N + x];
                        pixels[(oy + y) * size + ox + x] = new Color32(
                            (byte)Mathf.Clamp(Mathf.RoundToInt(baseColor.r * m), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(baseColor.g * m), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(baseColor.b * m), 0, 255),
                            255);
                    }
                }
            }

            Object.DestroyImmediate(palette);
            SavePng(PreviewPath, size, size, pixels, linear: false);
        }

        private static Color32 ResolvePreviewColor(TilePalette palette, int tileIndex)
        {
            if (tileIndex < TerrainDetailLayout.FirstBiomeTile)
            {
                return palette.GetColor((TileType)tileIndex);
            }

            int offset = tileIndex - TerrainDetailLayout.FirstBiomeTile;
            BiomeType biome = (BiomeType)(offset / 2 + 1);
            bool high = (offset & 1) == 1;
            return palette.ResolveCellColor(high ? TileType.FertileDirt : TileType.Dirt, biome);
        }

        private static void SavePng(string path, int width, int height, Color32[] pixels, bool linear)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false, linear);
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void ConfigureDataTextureImporter(string assetPath)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;

            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false; // son datos, no color
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.isReadable = false;
            importer.SaveAndReimport();
        }

        private static void ConfigurePreviewImporter(string assetPath)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
        }

        private static void EnsureMaterial(Texture2D atlas)
        {
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null)
            {
                shader = Shader.Find(WorldRenderer.TerrainShaderName);
            }

            if (shader == null)
            {
                Debug.LogWarning("[NewWorld] No se encontró el shader NewWorld/WorldTerrain; el mapa seguirá en color plano.");
                return;
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "WorldTerrain" };
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetTexture("_DetailAtlas", atlas);
            mat.SetFloat("_AtlasTiles", TerrainDetailLayout.AtlasColumns);
            mat.SetFloat("_TileTexels", TerrainDetailLayout.TileTexels);
            mat.SetFloat("_TexelsPerCell", TerrainDetailLayout.TexelsPerCell);
            mat.SetFloat("_DetailFadeStart", 4.5f);
            mat.SetFloat("_DetailFadeEnd", 10f);
            mat.SetFloat("_EdgeBlend", 0.85f);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
        }
    }
}
