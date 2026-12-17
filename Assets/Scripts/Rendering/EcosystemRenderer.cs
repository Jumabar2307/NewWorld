using System.Collections.Generic;
using NewWorld.Core;
using NewWorld.Data;
using UnityEngine;
using UnityEngine.Rendering;

namespace NewWorld.Rendering
{
    /// <summary>
    /// Renderizador pixel-art en 1 solo Draw Call (malla dinámica con ordenación Y)
    /// para todos los árboles (adaptados al bioma y etapa de crecimiento), arbustos con frutos
    /// y rocas minerales (piedra, cobre, hierro).
    /// </summary>
    public class EcosystemRenderer : MonoBehaviour
    {
        private const int TilePixels = 16;
        private const int AtlasSlotCount = 12;

        private const int SlotTreeSeed = 0;
        private const int SlotTreeSapling = 1;
        private const int SlotTreeForest = 2;
        private const int SlotTreeSavanna = 3;
        private const int SlotTreeJungle = 4;
        private const int SlotTreeMagic = 5;
        private const int SlotBushSeed = 6;
        private const int SlotBushYoung = 7;
        private const int SlotBushFruit = 8;
        private const int SlotRockCommon = 9;
        private const int SlotRockCopper = 10;
        private const int SlotRockIron = 11;

        private WorldGrid _grid;
        private GameObject _layerObject;
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private Mesh _mesh;
        private Texture2D _atlasTexture;
        private Material _material;

        private readonly List<Vector3> _vertices = new List<Vector3>(4096);
        private readonly List<Vector2> _uvs = new List<Vector2>(4096);
        private readonly List<int> _triangles = new List<int>(6144);

        public void Initialize(WorldGrid grid)
        {
            _grid = grid;
            EnsureLayerAndResources();
            RebuildMeshIfDirty(force: true);
        }

        private void LateUpdate()
        {
            RebuildMeshIfDirty(force: false);
        }

        public void RebuildMeshIfDirty(bool force = false)
        {
            if (_grid == null || _mesh == null)
            {
                return;
            }

            if (!force && !_grid.IsPropsDirty)
            {
                return;
            }

            _vertices.Clear();
            _uvs.Clear();
            _triangles.Clear();

            int width = _grid.Width;
            int height = _grid.Height;
            float invAtlasWidth = 1f / (AtlasSlotCount * TilePixels);

            // Recorrido de norte (Y mayor) a sur (Y menor) para ordenación Y natural (painter's algorithm)
            for (int y = height - 1; y >= 0; y--)
            {
                int rowOffset = y * width;
                for (int x = 0; x < width; x++)
                {
                    int idx = rowOffset + x;
                    PropType prop = _grid.GetProp(idx);
                    if (prop == PropType.None)
                    {
                        continue;
                    }

                    byte stage = _grid.GetPropStage(idx);
                    BiomeType biome = _grid.GetBiome(idx);
                    int slot = ResolveAtlasSlot(prop, stage, biome);
                    GetQuadDimensions(prop, stage, out float quadW, out float quadH, out float anchorYOffset);

                    uint h = WorldGrid.SpatialHash(x, y);
                    float jitterX = (((h & 0xFFu) / 255f) - 0.5f) * 0.34f;
                    float jitterY = ((((h >> 8) & 0xFFu) / 255f) - 0.5f) * 0.26f;
                    bool flipX = ((h >> 16) & 1u) != 0;

                    float centerX = x + 0.5f + jitterX;
                    float baseY = y + anchorYOffset + jitterY;
                    float halfW = quadW * 0.5f;

                    int vStart = _vertices.Count;
                    _vertices.Add(new Vector3(centerX - halfW, baseY, 0f));
                    _vertices.Add(new Vector3(centerX - halfW, baseY + quadH, 0f));
                    _vertices.Add(new Vector3(centerX + halfW, baseY + quadH, 0f));
                    _vertices.Add(new Vector3(centerX + halfW, baseY, 0f));

                    float uLeft = (slot * TilePixels + 0.04f) * invAtlasWidth;
                    float uRight = ((slot + 1) * TilePixels - 0.04f) * invAtlasWidth;
                    if (flipX)
                    {
                        (uLeft, uRight) = (uRight, uLeft);
                    }

                    _uvs.Add(new Vector2(uLeft, 0.005f));
                    _uvs.Add(new Vector2(uLeft, 0.995f));
                    _uvs.Add(new Vector2(uRight, 0.995f));
                    _uvs.Add(new Vector2(uRight, 0.005f));

                    _triangles.Add(vStart);
                    _triangles.Add(vStart + 1);
                    _triangles.Add(vStart + 2);
                    _triangles.Add(vStart);
                    _triangles.Add(vStart + 2);
                    _triangles.Add(vStart + 3);
                }
            }

            _mesh.Clear();
            if (_vertices.Count > 0)
            {
                _mesh.SetVertices(_vertices);
                _mesh.SetUVs(0, _uvs);
                _mesh.SetTriangles(_triangles, 0, calculateBounds: true);
            }

            _grid.ClearPropsDirty();
        }

        private static int ResolveAtlasSlot(PropType prop, byte stage, BiomeType biome)
        {
            switch (prop)
            {
                case PropType.Tree:
                    if (stage == 0) return SlotTreeSeed;
                    if (stage == 1) return SlotTreeSapling;
                    return biome switch
                    {
                        BiomeType.Savanna => SlotTreeSavanna,
                        BiomeType.Jungle => SlotTreeJungle,
                        BiomeType.MagicForest => SlotTreeMagic,
                        _ => SlotTreeForest
                    };

                case PropType.BerryBush:
                    if (stage == 0) return SlotBushSeed;
                    if (stage == 1) return SlotBushYoung;
                    return SlotBushFruit;

                case PropType.Rock:
                    return SlotRockCommon;

                case PropType.CopperRock:
                    return SlotRockCopper;

                case PropType.IronRock:
                    return SlotRockIron;

                default:
                    return SlotRockCommon;
            }
        }

        private static void GetQuadDimensions(PropType prop, byte stage, out float width, out float height, out float anchorY)
        {
            if (prop == PropType.Tree)
            {
                if (stage == 0)
                {
                    width = 0.95f;
                    height = 0.95f;
                    anchorY = 0.18f;
                }
                else if (stage == 1)
                {
                    width = 1.32f;
                    height = 1.40f;
                    anchorY = 0.16f;
                }
                else
                {
                    width = 1.75f;
                    height = 1.88f;
                    anchorY = 0.15f;
                }
                return;
            }

            if (prop == PropType.BerryBush)
            {
                if (stage == 0)
                {
                    width = 0.90f;
                    height = 0.90f;
                    anchorY = 0.18f;
                }
                else
                {
                    width = 1.28f;
                    height = 1.24f;
                    anchorY = 0.16f;
                }
                return;
            }

            // Rocas minerales
            width = 1.36f;
            height = 1.30f;
            anchorY = 0.15f;
        }

        private void EnsureLayerAndResources()
        {
            if (_atlasTexture == null)
            {
                _atlasTexture = BuildProceduralSpriteAtlas();
            }

            if (_material == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                _material = new Material(shader)
                {
                    mainTexture = _atlasTexture
                };
            }

            if (_layerObject == null)
            {
                Transform existing = transform.Find("EcosystemLayer");
                if (existing != null)
                {
                    _layerObject = existing.gameObject;
                }
                else
                {
                    _layerObject = new GameObject("EcosystemLayer");
                    _layerObject.transform.SetParent(transform, false);
                }
                _layerObject.transform.localPosition = new Vector3(0f, 0f, -0.05f);
            }

            if (_meshFilter == null)
            {
                _meshFilter = _layerObject.GetComponent<MeshFilter>();
                if (_meshFilter == null) _meshFilter = _layerObject.AddComponent<MeshFilter>();
            }

            if (_meshRenderer == null)
            {
                _meshRenderer = _layerObject.GetComponent<MeshRenderer>();
                if (_meshRenderer == null) _meshRenderer = _layerObject.AddComponent<MeshRenderer>();
                _meshRenderer.sortingOrder = 2;
                _meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
                _meshRenderer.receiveShadows = false;
            }

            _meshRenderer.sharedMaterial = _material;

            if (_mesh == null)
            {
                _mesh = new Mesh
                {
                    name = "EcosystemPropsMesh",
                    indexFormat = IndexFormat.UInt32
                };
                _mesh.MarkDynamic();
                _meshFilter.sharedMesh = _mesh;
            }
        }

        private static Texture2D BuildProceduralSpriteAtlas()
        {
            int atlasW = AtlasSlotCount * TilePixels;
            int atlasH = TilePixels;
            Color32[] pixels = new Color32[atlasW * atlasH];

            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { '.', new Color32(0, 0, 0, 0) },
                { 's', new Color32(10, 14, 20, 110) },    // Sombra suave en el suelo
                { 'K', new Color32(22, 20, 26, 255) },    // Contorno oscuro pixel-art

                // Madera / Troncos / Semillas
                { 't', new Color32(142, 96, 56, 255) },   // Tronco luz
                { 'T', new Color32(104, 66, 38, 255) },   // Tronco sombra
                { 'e', new Color32(214, 198, 238, 255) }, // Tronco élfico luz
                { 'E', new Color32(158, 138, 192, 255) }, // Tronco élfico sombra

                // Follaje Bosque / Arbusto
                { 'l', new Color32(152, 224, 96, 255) },  // Hoja verde brillante
                { 'g', new Color32(84, 172, 68, 255) },   // Hoja verde media
                { 'G', new Color32(42, 114, 48, 255) },   // Hoja verde sombra

                // Follaje Sabana (Acacia)
                { 'a', new Color32(196, 198, 78, 255) },  // Acacia luz
                { 'A', new Color32(144, 150, 52, 255) },  // Acacia media
                { 'o', new Color32(98, 104, 36, 255) },   // Acacia sombra

                // Follaje Jungla
                { 'j', new Color32(82, 232, 138, 255) },  // Jungla luz
                { 'J', new Color32(32, 168, 102, 255) },  // Jungla media
                { 'u', new Color32(16, 106, 68, 255) },   // Jungla sombra

                // Follaje Bosque Mágico
                { 'm', new Color32(236, 168, 255, 255) }, // Mágico luz
                { 'M', new Color32(176, 98, 232, 255) },  // Mágico medio
                { 'p', new Color32(112, 48, 172, 255) },  // Mágico sombra
                { 'c', new Color32(128, 248, 255, 255) }, // Chispa cian
                { 'y', new Color32(255, 236, 124, 255) }, // Chispa/baya dorada

                // Frutos del arbusto
                { 'r', new Color32(246, 68, 78, 255) },   // Baya roja brillante
                { 'R', new Color32(178, 32, 46, 255) },   // Baya roja sombra

                // Roca común y minerales (Cobre y Hierro)
                { 'w', new Color32(188, 192, 202, 255) }, // Roca luz
                { 'x', new Color32(138, 140, 150, 255) }, // Roca base
                { 'X', new Color32(92, 94, 106, 255) },   // Roca sombra
                { 'd', new Color32(58, 60, 72, 255) },    // Roca grieta

                { 'C', new Color32(248, 154, 78, 255) },  // Cobre brillante
                { 'b', new Color32(198, 98, 42, 255) },   // Cobre medio
                { 'v', new Color32(96, 196, 158, 255) },  // Pátina cobre

                { 'I', new Color32(228, 240, 255, 255) }, // Hierro acero brillante
                { 'i', new Color32(154, 174, 202, 255) }, // Hierro medio
                { 'f', new Color32(136, 84, 68, 255) }    // Veta ferrosa
            };

            // 0: Semilla / brote de árbol
            BlitSlot(pixels, atlasW, SlotTreeSeed, pal, new[]
            {
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                ".....KK..KK.....",
                "....KllKKlgK....",
                "....KggggGGK....",
                ".....KKtTKK.....",
                "......KtTK......",
                ".....KttTTK.....",
                "....ssssssss....",
                "................",
                "................"
            });

            // 1: Árbol joven
            BlitSlot(pixels, atlasW, SlotTreeSapling, pal, new[]
            {
                "................",
                "................",
                "................",
                "......KKKK......",
                "....KKllllKK....",
                "...KllggggggK...",
                "...KgggggGGGK...",
                "....KGGGGGGK....",
                ".....KKtTKK.....",
                "......KtTK......",
                "......KtTK......",
                ".....KttTTK.....",
                "....ssssssss....",
                "................",
                "................",
                "................"
            });

            // 2: Árbol maduro Bosque
            BlitSlot(pixels, atlasW, SlotTreeForest, pal, new[]
            {
                ".....KKKKKK.....",
                "...KKllllllKK...",
                "..KlllgggggglK..",
                ".KllgggggggggGK.",
                ".KlggggggggGGGK.",
                ".KgggggggGGGGGK.",
                "..KggggGGGGGGK..",
                "...KKGGGGGGKK...",
                ".....KKtTKK.....",
                "......KtTK......",
                "......KtTK......",
                ".....KttTTK.....",
                "....KttTTTTK....",
                "...ssssssssss...",
                "................",
                "................"
            });

            // 3: Árbol maduro Sabana (Acacia copa plana)
            BlitSlot(pixels, atlasW, SlotTreeSavanna, pal, new[]
            {
                "................",
                "..KKKKKKKKKKKK..",
                ".KaaaaaaaaaaaaK.",
                "KaaaaAAAAAAAAaaK",
                "KAAooooooooooAAK",
                ".KKKKKKKKKKKKKK.",
                "....K..KtTK.K...",
                "......KtTK......",
                ".....KtTK.......",
                ".....KtTK.......",
                "......KtTK......",
                ".....KttTTK.....",
                "....KttTTTTK....",
                "...ssssssssss...",
                "................",
                "................"
            });

            // 4: Árbol maduro Jungla
            BlitSlot(pixels, atlasW, SlotTreeJungle, pal, new[]
            {
                "....KKKKKKKK....",
                "..KKjjjjjjjjKK..",
                ".KjjjJJJJJJjjjK.",
                "KjjJJJJuuJJJJjjK",
                "KjJJJuuuuuuJJJjK",
                ".KKJuuKtTKuuJKK.",
                "..KJu.KtTK.uJK..",
                "......KtTK......",
                ".....KtTTK......",
                "......KtTK......",
                "......KtTTK.....",
                ".....KttTTK.....",
                "....KttTTTTK....",
                "...ssssssssss...",
                "................",
                "................"
            });

            // 5: Árbol maduro Bosque Mágico
            BlitSlot(pixels, atlasW, SlotTreeMagic, pal, new[]
            {
                "..c..KKKKKK..y..",
                "...KKmmmmmmKK...",
                "..KmmmMMMMMMmK..",
                ".KmmMMMMMMMMMpK.",
                ".KmMMMMMMcMMppK.",
                ".KMMMMMMMpppppK.",
                "..KMMMMppppppK..",
                ".y.KKppppppKK.c.",
                ".....KKeEKK.....",
                "......KeEK......",
                "......KeEK......",
                ".....KeeEEK.....",
                "....KeeEEEEK....",
                "...ssssssssss...",
                "................",
                "................"
            });

            // 6: Semilla / brote de arbusto
            BlitSlot(pixels, atlasW, SlotBushSeed, pal, new[]
            {
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "................",
                "......KKKK......",
                "....KKlllgKK....",
                "....KggggGGK....",
                ".....KGGGGK.....",
                "....ssssssss....",
                "................",
                "................",
                "................"
            });

            // 7: Arbusto joven (sin frutos aún)
            BlitSlot(pixels, atlasW, SlotBushYoung, pal, new[]
            {
                "................",
                "................",
                "................",
                "................",
                "................",
                "....KKKKKKKK....",
                "..KKllllggggKK..",
                ".KllggggggggGGK.",
                ".KlgggggggGGGGK.",
                ".KggggggGGGGGGK.",
                "..KGGGGGGGGGGK..",
                "...KKKKKKKKKK...",
                "..ssssssssssss..",
                "................",
                "................",
                "................"
            });

            // 8: Arbusto maduro con frutos rojos/dorados
            BlitSlot(pixels, atlasW, SlotBushFruit, pal, new[]
            {
                "................",
                "................",
                "................",
                "................",
                "....KKKKKKKK....",
                "..KKllrrggggKK..",
                ".KllggrRggyggGK.",
                ".KlgggggrrGGGGK.",
                ".KgrrgggrRGGGGK.",
                ".KgRRgggGGGGrrK.",
                "..KGGGGGGGGGRK..",
                "...KKKKKKKKKK...",
                "..ssssssssssss..",
                "................",
                "................",
                "................"
            });

            // 9: Roca común
            BlitSlot(pixels, atlasW, SlotRockCommon, pal, new[]
            {
                "................",
                "................",
                "................",
                "................",
                ".....KKKKKK.....",
                "...KKwwwwxxKK...",
                "..KwwwxxxxXXxK..",
                ".KwwxxxxdXXXXXK.",
                ".KwxxxxdXXXXXXK.",
                ".KxxxxdXXXXddXK.",
                ".KXXXXXXXXddddK.",
                "..KKKKKKKKKKKK..",
                "..ssssssssssss..",
                "................",
                "................",
                "................"
            });

            // 10: Roca de cobre
            BlitSlot(pixels, atlasW, SlotRockCopper, pal, new[]
            {
                "................",
                "................",
                "................",
                "................",
                ".....KKKKKK.....",
                "...KKwwCCxxKK...",
                "..KwwxCCbbXXxK..",
                ".KwxCCbbxXXXXXK.",
                ".KwxxbbxxCCbXXK.",
                ".KxxvxxxCCbbddK.",
                ".KXXXXXXbbddddK.",
                "..KKKKKKKKKKKK..",
                "..ssssssssssss..",
                "................",
                "................",
                "................"
            });

            // 11: Roca de hierro
            BlitSlot(pixels, atlasW, SlotRockIron, pal, new[]
            {
                "................",
                "................",
                "................",
                "................",
                ".....KKKKKK.....",
                "...KKdxIIxxKK...",
                "..KdxxIIiiXXdK..",
                ".KdxIIiixddXXXK.",
                ".KxxiifxxIIiXXK.",
                ".KXXfxxxIIiiddK.",
                ".KddddXXiiddddK.",
                "..KKKKKKKKKKKK..",
                "..ssssssssssss..",
                "................",
                "................",
                "................"
            });

            Texture2D tex = new Texture2D(atlasW, atlasH, TextureFormat.RGBA32, mipChain: false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "EcosystemPixelAtlas"
            };
            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        private static void BlitSlot(
            Color32[] atlasPixels,
            int atlasWidth,
            int slotIndex,
            Dictionary<char, Color32> palette,
            string[] rowsTopToBottom)
        {
            int xOffset = slotIndex * TilePixels;
            for (int row = 0; row < TilePixels; row++)
            {
                string line = row < rowsTopToBottom.Length ? rowsTopToBottom[row] : "";
                int dstY = TilePixels - 1 - row;
                int dstRowOffset = dstY * atlasWidth + xOffset;

                for (int x = 0; x < TilePixels; x++)
                {
                    char key = x < line.Length ? line[x] : '.';
                    if (!palette.TryGetValue(key, out Color32 col))
                    {
                        col = new Color32(0, 0, 0, 0);
                    }
                    atlasPixels[dstRowOffset + x] = col;
                }
            }
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
            if (_atlasTexture != null) Destroy(_atlasTexture);
        }
    }
}
