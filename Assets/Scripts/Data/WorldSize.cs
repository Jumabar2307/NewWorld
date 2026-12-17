namespace NewWorld.Data
{
    /// <summary>
    /// Tamaños predefinidos para la creación de mundos nuevos.
    /// </summary>
    public enum WorldSize : byte
    {
        Small = 0,
        Medium = 1,
        Large = 2
    }

    public static class WorldSizeExtensions
    {
        public static int GetDimension(this WorldSize size)
        {
            return size switch
            {
                WorldSize.Small => 128,
                WorldSize.Medium => 256,
                WorldSize.Large => 512,
                _ => 256
            };
        }

        public static string GetDisplayName(this WorldSize size)
        {
            return size switch
            {
                WorldSize.Small => "Pequeño",
                WorldSize.Medium => "Mediano",
                WorldSize.Large => "Grande",
                _ => "Mediano"
            };
        }

        public static WorldSize FromDimension(int width)
        {
            if (width <= 128) return WorldSize.Small;
            if (width >= 512) return WorldSize.Large;
            return WorldSize.Medium;
        }
    }
}
