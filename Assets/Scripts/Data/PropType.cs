namespace NewWorld.Data
{
    /// <summary>
    /// Elementos del ecosistema y recursos minerales sobre la superficie de la isla.
    /// </summary>
    public enum PropType : byte
    {
        None = 0,
        Tree = 1,
        BerryBush = 2,
        Rock = 3,
        CopperRock = 4,
        IronRock = 5
    }

    /// <summary>
    /// Tipos de recurso que futuros pobladores y criaturas podrán extraer de cada elemento.
    /// </summary>
    public enum ResourceKind : byte
    {
        None = 0,
        Wood = 1,
        Fruit = 2,
        Stone = 3,
        Copper = 4,
        Iron = 5
    }

    public static class PropTypeExtensions
    {
        public static bool IsLivingPlant(this PropType prop)
        {
            return prop == PropType.Tree || prop == PropType.BerryBush;
        }

        public static bool IsMineralRock(this PropType prop)
        {
            return prop == PropType.Rock || prop == PropType.CopperRock || prop == PropType.IronRock;
        }

        public static bool CanPlaceOnTerrain(this PropType prop, TileType terrain)
        {
            if (prop == PropType.None)
            {
                return true;
            }

            if (prop.IsLivingPlant())
            {
                return terrain.CanHoldBiome();
            }

            // Las rocas y vetas minerales pueden situarse en cualquier suelo firme fuera del agua
            return terrain != TileType.DeepWater && terrain != TileType.ShallowWater;
        }
    }
}
