namespace NewWorld.Rendering
{
    /// <summary>
    /// Contrato compartido entre Donovis (EntityRenderer) y Mani (Artista Pixel Art)
    /// para el atlas de criaturas, humanos, casas (paja y piedra), establos, forja y castillo:
    /// Assets/Art/Entities/entities_atlas.png
    /// Rejilla de 8 columnas x 6 filas de casillas de 16x16 px (128x96 px total, FilterMode.Point).
    /// </summary>
    public static class EntityArtLayout
    {
        public const string AtlasAssetPath = "Assets/Art/Entities/entities_atlas.png";
        public const int TilePixels = 16;
        public const int Columns = 8;
        public const int Rows = 6;
        public const int AtlasWidth = Columns * TilePixels;  // 128 px
        public const int AtlasHeight = Rows * TilePixels;    // 96 px

        // Fila 0: Animales y camino
        public const int ChickenIdle = 0;
        public const int ChickenWalk = 1;
        public const int CowIdle = 2;
        public const int CowWalk = 3;
        public const int WolfIdle = 4;
        public const int WolfWalk = 5;
        public const int CarryDot = 6;
        public const int RoadTile = 7;

        // Fila 1: Humanos base (piel tintable) + 3 estilos de ropa
        public const int HumanSkinIdle = 8;
        public const int HumanSkinWalk = 9;
        public const int OutfitTunicIdle = 10;
        public const int OutfitTunicWalk = 11;
        public const int OutfitDressIdle = 12;
        public const int OutfitDressWalk = 13;
        public const int OutfitVestIdle = 14;
        public const int OutfitVestWalk = 15;

        // Fila 2: Hoguera, Casas de ramas/paja (P/M/G), banderín y casilla de territorio
        public const int CampfireFrame0 = 16;
        public const int CampfireFrame1 = 17;
        public const int ConstructionSite = 18;
        public const int SmallHut = 19;
        public const int MediumHut = 20;
        public const int LargeHut = 21;
        public const int BannerFlagMask = 22;
        public const int TerritoryTile = 23;

        // Fila 3: Establos, Forja animada y Castillo
        public const int CowStable = 24;
        public const int ChickenCoop = 25;
        public const int ForgeFrame0 = 26;
        public const int ForgeFrame1 = 27;
        public const int Castle = 28;

        // Fila 4: Peinados + Equipo de cobre + Equipo de hierro
        public const int HairShort = 32;
        public const int HairLong = 33;
        public const int HairCurly = 34;
        public const int HairBand = 35;
        public const int CopperArmorOverlay = 36;
        public const int CopperSwordOverlay = 37;
        public const int IronArmorOverlay = 38;
        public const int IronSwordOverlay = 39;

        // Fila 5: Casas mejoradas de PIEDRA y tejado de madera (P/M/G)
        public const int StoneSmallHut = 40;
        public const int StoneMediumHut = 41;
        public const int StoneLargeHut = 42;
    }
}
