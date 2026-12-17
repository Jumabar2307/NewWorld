namespace NewWorld.Data
{
    /// <summary>
    /// Identificadores de los tipos físicos de terreno del mundo.
    /// La tierra (Dirt / FertileDirt) nace desnuda sin hierba y admite biomas encima.
    /// </summary>
    public enum TileType : byte
    {
        DeepWater = 0,
        ShallowWater = 1,
        Sand = 2,
        Dirt = 3,
        FertileDirt = 4,
        Mountain = 5,
        HighMountain = 6
    }

    public static class TileTypeExtensions
    {
        public static bool CanHoldBiome(this TileType tile)
        {
            return tile == TileType.Dirt || tile == TileType.FertileDirt;
        }

        public static bool IsHighSoil(this TileType tile)
        {
            return tile == TileType.FertileDirt;
        }
    }
}
