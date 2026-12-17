using System;
using NewWorld.Core;
using NewWorld.Data;
using UnityEngine;

namespace NewWorld.Simulation
{
    [Serializable]
    public struct ElevationBand
    {
        [Range(0f, 1f)] public float maxElevation;
        public TileType tileType;
    }

    [Serializable]
    public class WorldGenerationConfig
    {
        public int seed = 1337;
        public bool randomizeSeedOnStart = true;
        [Min(0.001f)] public float noiseScale = 0.024f;
        [Range(1, 6)] public int octaves = 4;
        [Range(0.1f, 0.9f)] public float persistence = 0.5f;
        [Range(1.2f, 3.5f)] public float lacunarity = 2.0f;
        [Range(0.5f, 4f)] public float islandFalloffPower = 2.0f;
        [Range(0f, 1f)] public float islandFalloffStrength = 0.62f;

        public ElevationBand[] elevationBands = new ElevationBand[]
        {
            new ElevationBand { maxElevation = 0.26f, tileType = TileType.DeepWater },
            new ElevationBand { maxElevation = 0.34f, tileType = TileType.ShallowWater },
            new ElevationBand { maxElevation = 0.40f, tileType = TileType.Sand },
            new ElevationBand { maxElevation = 0.56f, tileType = TileType.Dirt },
            new ElevationBand { maxElevation = 0.71f, tileType = TileType.FertileDirt },
            new ElevationBand { maxElevation = 0.84f, tileType = TileType.Mountain },
            new ElevationBand { maxElevation = 1.00f, tileType = TileType.HighMountain }
        };
    }

    /// <summary>
    /// Generador procedural de islas mediante Perlin Noise multi-octava y gradiente radial.
    /// </summary>
    public class WorldGenerator
    {
        public void Generate(WorldGrid grid, WorldGenerationConfig config)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            if (config == null) throw new ArgumentNullException(nameof(config));

            System.Random rng = new System.Random(config.seed);
            float offsetX = (float)rng.NextDouble() * 10000f;
            float offsetY = (float)rng.NextDouble() * 10000f;

            // Por defecto toda la isla nace con su tierra virgen sin hierba
            grid.ClearAllBiomes();

            int width = grid.Width;
            int height = grid.Height;
            float halfW = width * 0.5f;
            float halfH = height * 0.5f;

            for (int y = 0; y < height; y++)
            {
                float ny = (y - halfH) / halfH;

                for (int x = 0; x < width; x++)
                {
                    float nx = (x - halfW) / halfW;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    float falloff = Mathf.Pow(Mathf.Clamp01(dist), config.islandFalloffPower) * config.islandFalloffStrength;

                    float noise = SampleFbm(x, y, offsetX, offsetY, config);
                    float elevation = Mathf.Clamp01(noise - falloff);

                    TileType tile = EvaluateElevation(elevation, config.elevationBands);
                    grid.SetTile(x, y, tile);
                }
            }

            grid.MarkDirty();
        }

        private static float SampleFbm(int x, int y, float offsetX, float offsetY, WorldGenerationConfig config)
        {
            float amplitude = 1f;
            float frequency = config.noiseScale;
            float sum = 0f;
            float maxAmplitude = 0f;

            for (int o = 0; o < config.octaves; o++)
            {
                float sampleX = (x + offsetX) * frequency;
                float sampleY = (y + offsetY) * frequency;
                sum += Mathf.PerlinNoise(sampleX, sampleY) * amplitude;
                maxAmplitude += amplitude;
                amplitude *= config.persistence;
                frequency *= config.lacunarity;
            }

            return maxAmplitude > 0f ? sum / maxAmplitude : 0f;
        }

        private static TileType EvaluateElevation(float elevation, ElevationBand[] bands)
        {
            if (bands == null || bands.Length == 0)
            {
                return TileType.DeepWater;
            }

            for (int i = 0; i < bands.Length; i++)
            {
                if (elevation <= bands[i].maxElevation)
                {
                    return bands[i].tileType;
                }
            }

            return bands[bands.Length - 1].tileType;
        }
    }
}
