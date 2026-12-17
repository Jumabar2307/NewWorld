using NewWorld.Data;

namespace NewWorld.Rendering
{
    /// <summary>
    /// Modo de animación que el shader del terreno aplica a cada celda.
    /// </summary>
    public enum TerrainAnimMode : byte
    {
        Static = 0,
        Water = 1,
        Grass = 2
    }

    /// <summary>
    /// Contrato compartido entre el generador del atlas (Editor), el WorldRenderer (CPU)
    /// y el shader NewWorld/WorldTerrain (GPU) para las texturas de detalle por zoom.
    /// Atlas: rejilla de AtlasColumns x AtlasColumns casillas de TileTexels x TileTexels.
    /// Cada celda del mundo muestra TexelsPerCell x TexelsPerCell texels del patrón,
    /// así un patrón se repite cada (TileTexels / TexelsPerCell) celdas sin costuras.
    /// </summary>
    public static class TerrainDetailLayout
    {
        public const int TileTexels = 32;
        public const int AtlasColumns = 4;
        public const int TexelsPerCell = 8;
        public const int AtlasSize = TileTexels * AtlasColumns;

        // Índices fijos del atlas: 0-6 terrenos (mismo valor que TileType),
        // 7-14 biomas en pares (tierra baja = pradera, tierra fértil = arboleda).
        public const int FirstBiomeTile = 7;
        public const int TileCount = 15;

        public static int GetTileIndex(TileType terrain, BiomeType biome)
        {
            if (biome != BiomeType.None && terrain.CanHoldBiome())
            {
                int biomeOffset = ((int)biome - 1) * 2;
                return FirstBiomeTile + biomeOffset + (terrain.IsHighSoil() ? 1 : 0);
            }

            return (int)terrain;
        }

        public static int GetBiomeTileIndex(BiomeType biome, bool highSoil)
        {
            return FirstBiomeTile + ((int)biome - 1) * 2 + (highSoil ? 1 : 0);
        }

        public static TerrainAnimMode GetAnimMode(int tileIndex)
        {
            if (tileIndex == (int)TileType.DeepWater || tileIndex == (int)TileType.ShallowWater)
            {
                return TerrainAnimMode.Water;
            }

            if (tileIndex >= FirstBiomeTile && tileIndex < TileCount)
            {
                return TerrainAnimMode.Grass;
            }

            return TerrainAnimMode.Static;
        }
    }
}
