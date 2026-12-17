using System;
using NewWorld.Data;

namespace NewWorld.Core
{
    /// <summary>
    /// Cuadrícula 2D del mundo almacenada en arrays 1D contiguos:
    /// 1) Terreno físico (TileType)
    /// 2) Bioma vivo sobre tierra (BiomeType)
    /// 3) Ecosistema y recursos minerales (PropType + etapa de crecimiento 0..2)
    /// </summary>
    public class WorldGrid
    {
        public const byte MaxPropGrowthStage = 2;

        private readonly TileType[] _tiles;
        private readonly BiomeType[] _biomes;
        private readonly PropType[] _props;
        private readonly byte[] _propStages;
        private readonly byte[] _roads;

        public int Width { get; }
        public int Height { get; }
        public int Length => _tiles.Length;
        public bool IsDirty { get; private set; }
        public bool IsPropsDirty { get; private set; }

        public WorldGrid(int width, int height)
        {
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));

            Width = width;
            Height = height;
            int total = width * height;
            _tiles = new TileType[total];
            _biomes = new BiomeType[total];
            _props = new PropType[total];
            _propStages = new byte[total];
            _roads = new byte[total];
            IsDirty = true;
            IsPropsDirty = true;
        }

        public bool InBounds(int x, int y)
        {
            return (uint)x < (uint)Width && (uint)y < (uint)Height;
        }

        public int GetIndex(int x, int y) => y * Width + x;

        public TileType GetTile(int x, int y) => _tiles[y * Width + x];
        public TileType GetTile(int index) => _tiles[index];

        public BiomeType GetBiome(int x, int y) => _biomes[y * Width + x];
        public BiomeType GetBiome(int index) => _biomes[index];

        public PropType GetProp(int x, int y) => _props[y * Width + x];
        public PropType GetProp(int index) => _props[index];

        public byte GetPropStage(int x, int y) => _propStages[y * Width + x];
        public byte GetPropStage(int index) => _propStages[index];

        public bool HasRoad(int x, int y) => InBounds(x, y) && _roads[y * Width + x] != 0;
        public bool HasRoad(int index) => _roads[index] != 0;

        public bool SetRoad(int x, int y, bool hasRoad)
        {
            return InBounds(x, y) && SetRoad(y * Width + x, hasRoad);
        }

        public bool SetRoad(int index, bool hasRoad)
        {
            bool valid = hasRoad && _tiles[index] != TileType.DeepWater &&
                         _tiles[index] != TileType.ShallowWater &&
                         _tiles[index] != TileType.HighMountain;
            byte val = valid ? (byte)1 : (byte)0;
            if (_roads[index] == val)
            {
                return false;
            }

            _roads[index] = val;
            if (val != 0 && _props[index].IsLivingPlant())
            {
                _props[index] = PropType.None;
                _propStages[index] = 0;
                IsPropsDirty = true;
            }
            return true;
        }

        public bool SetTile(int x, int y, TileType type)
        {
            return InBounds(x, y) && SetTile(y * Width + x, type);
        }

        public bool SetTile(int index, TileType type)
        {
            bool terrainChanged = false;
            if (_tiles[index] != type)
            {
                _tiles[index] = type;
                terrainChanged = true;
            }

            if (!type.CanHoldBiome() && _biomes[index] != BiomeType.None)
            {
                _biomes[index] = BiomeType.None;
                terrainChanged = true;
            }

            if (_props[index] != PropType.None && !_props[index].CanPlaceOnTerrain(type))
            {
                _props[index] = PropType.None;
                _propStages[index] = 0;
                IsPropsDirty = true;
            }

            if (_roads[index] != 0 && (type == TileType.DeepWater || type == TileType.ShallowWater || type == TileType.HighMountain))
            {
                _roads[index] = 0;
            }

            if (terrainChanged)
            {
                IsDirty = true;
            }

            return terrainChanged;
        }

        public bool SetBiome(int x, int y, BiomeType biome)
        {
            return InBounds(x, y) && SetBiome(y * Width + x, biome);
        }

        public bool SetBiome(int index, BiomeType biome)
        {
            BiomeType effective = _tiles[index].CanHoldBiome() ? biome : BiomeType.None;
            if (_biomes[index] == effective)
            {
                return false;
            }

            _biomes[index] = effective;
            IsDirty = true;

            if (_props[index] == PropType.Tree)
            {
                IsPropsDirty = true;
            }

            return true;
        }

        public bool SetProp(int x, int y, PropType prop, byte stage = MaxPropGrowthStage)
        {
            return InBounds(x, y) && SetProp(y * Width + x, prop, stage);
        }

        public bool SetProp(int index, PropType prop, byte stage = MaxPropGrowthStage)
        {
            if (prop != PropType.None && !_tiles[index].Equals(_tiles[index]))
            {
                return false;
            }

            PropType effective = prop.CanPlaceOnTerrain(_tiles[index]) ? prop : PropType.None;
            byte effectiveStage = effective == PropType.None
                ? (byte)0
                : (stage > MaxPropGrowthStage ? MaxPropGrowthStage : stage);

            if (_props[index] == effective && _propStages[index] == effectiveStage)
            {
                return false;
            }

            _props[index] = effective;
            _propStages[index] = effectiveStage;
            IsPropsDirty = true;
            return true;
        }

        public bool AdvancePropStage(int index)
        {
            PropType prop = _props[index];
            if (!prop.IsLivingPlant() || _propStages[index] >= MaxPropGrowthStage)
            {
                return false;
            }

            _propStages[index]++;
            IsPropsDirty = true;
            return true;
        }

        public void ClearAllBiomes()
        {
            Array.Clear(_biomes, 0, _biomes.Length);
            Array.Clear(_props, 0, _props.Length);
            Array.Clear(_propStages, 0, _propStages.Length);
            Array.Clear(_roads, 0, _roads.Length);
            IsDirty = true;
            IsPropsDirty = true;
        }

        /// <summary>
        /// Pincel circular de Terreno: moldea el suelo físico y limpia bioma/objetos de la zona remodelada.
        /// </summary>
        public bool ApplyCircleBrush(int centerX, int centerY, int radius, TileType type)
        {
            int r = Math.Max(0, radius);
            int rSq = r * r;
            int minX = Math.Max(0, centerX - r);
            int maxX = Math.Min(Width - 1, centerX + r);
            int minY = Math.Max(0, centerY - r);
            int maxY = Math.Min(Height - 1, centerY + r);

            bool terrainChanged = false;
            bool propsChanged = false;

            for (int y = minY; y <= maxY; y++)
            {
                int dy = y - centerY;
                int dySq = dy * dy;
                int rowOffset = y * Width;

                for (int x = minX; x <= maxX; x++)
                {
                    int dx = x - centerX;
                    if (dx * dx + dySq <= rSq)
                    {
                        int idx = rowOffset + x;
                        if (_tiles[idx] != type || _biomes[idx] != BiomeType.None)
                        {
                            _tiles[idx] = type;
                            _biomes[idx] = BiomeType.None;
                            terrainChanged = true;
                        }

                        if (_props[idx] != PropType.None)
                        {
                            _props[idx] = PropType.None;
                            _propStages[idx] = 0;
                            propsChanged = true;
                        }

                        if (_roads[idx] != 0)
                        {
                            _roads[idx] = 0;
                        }
                    }
                }
            }

            if (terrainChanged) IsDirty = true;
            if (propsChanged) IsPropsDirty = true;

            return terrainChanged || propsChanged;
        }

        /// <summary>
        /// Pincel circular de Biomas: siembra o limpia un bioma sobre celdas de tierra sin borrar árboles ni costas.
        /// </summary>
        public bool ApplyBiomeCircleBrush(int centerX, int centerY, int radius, BiomeType biome)
        {
            int r = Math.Max(0, radius);
            int rSq = r * r;
            int minX = Math.Max(0, centerX - r);
            int maxX = Math.Min(Width - 1, centerX + r);
            int minY = Math.Max(0, centerY - r);
            int maxY = Math.Min(Height - 1, centerY + r);

            bool changed = false;
            bool treeAppearanceChanged = false;

            for (int y = minY; y <= maxY; y++)
            {
                int dy = y - centerY;
                int dySq = dy * dy;
                int rowOffset = y * Width;

                for (int x = minX; x <= maxX; x++)
                {
                    int dx = x - centerX;
                    if (dx * dx + dySq <= rSq)
                    {
                        int idx = rowOffset + x;
                        if (_tiles[idx].CanHoldBiome() && _biomes[idx] != biome)
                        {
                            _biomes[idx] = biome;
                            changed = true;
                            if (_props[idx] == PropType.Tree)
                            {
                                treeAppearanceChanged = true;
                            }
                        }
                    }
                }
            }

            if (changed) IsDirty = true;
            if (treeAppearanceChanged) IsPropsDirty = true;

            return changed;
        }

        /// <summary>
        /// Pincel circular de Ecosistema:
        /// - Esparce semillas de árboles o arbustos (etapa 0 -> crecen solos) sobre tierra.
        /// - Coloca rocas comunes, de cobre o de hierro sobre cualquier suelo firme con espaciado natural.
        /// - Con PropType.None limpia todos los elementos dentro del radio.
        /// </summary>
        public bool ApplyPropCircleBrush(int centerX, int centerY, int radius, PropType prop)
        {
            int r = Math.Max(0, radius);
            int rSq = r * r;
            int minX = Math.Max(0, centerX - r);
            int maxX = Math.Min(Width - 1, centerX + r);
            int minY = Math.Max(0, centerY - r);
            int maxY = Math.Min(Height - 1, centerY + r);

            bool changed = false;

            if (prop == PropType.None)
            {
                for (int y = minY; y <= maxY; y++)
                {
                    int dy = y - centerY;
                    int dySq = dy * dy;
                    int rowOffset = y * Width;

                    for (int x = minX; x <= maxX; x++)
                    {
                        int dx = x - centerX;
                        if (dx * dx + dySq <= rSq)
                        {
                            int idx = rowOffset + x;
                            if (_props[idx] != PropType.None)
                            {
                                _props[idx] = PropType.None;
                                _propStages[idx] = 0;
                                changed = true;
                            }
                        }
                    }
                }

                if (changed) IsPropsDirty = true;
                return changed;
            }

            byte initialStage = prop.IsLivingPlant() ? (byte)0 : MaxPropGrowthStage;

            // Con radio 0 colocamos con precisión exacta en la celda apuntada
            if (r == 0)
            {
                if (InBounds(centerX, centerY))
                {
                    int idx = centerY * Width + centerX;
                    if (prop.CanPlaceOnTerrain(_tiles[idx]) &&
                        (_props[idx] != prop || _propStages[idx] != initialStage))
                    {
                        _props[idx] = prop;
                        _propStages[idx] = initialStage;
                        IsPropsDirty = true;
                        return true;
                    }
                }
                return false;
            }

            int maxNeighborOccupation = prop.IsMineralRock() ? 0 : 2;
            uint densityThreshold = prop.IsMineralRock() ? 38u : 52u;

            for (int y = minY; y <= maxY; y++)
            {
                int dy = y - centerY;
                int dySq = dy * dy;
                int rowOffset = y * Width;

                for (int x = minX; x <= maxX; x++)
                {
                    int dx = x - centerX;
                    if (dx * dx + dySq > rSq)
                    {
                        continue;
                    }

                    int idx = rowOffset + x;
                    if (_props[idx] != PropType.None || !prop.CanPlaceOnTerrain(_tiles[idx]))
                    {
                        continue;
                    }

                    // Distribución orgánica determinista para evitar bloques cuadrados compactos al arrastrar
                    if ((SpatialHash(x, y) % 100u) >= densityThreshold)
                    {
                        continue;
                    }

                    if (CountOccupiedNeighbors(x, y) > maxNeighborOccupation)
                    {
                        continue;
                    }

                    _props[idx] = prop;
                    _propStages[idx] = initialStage;
                    changed = true;
                }
            }

            if (changed)
            {
                IsPropsDirty = true;
            }

            return changed;
        }

        private int CountOccupiedNeighbors(int x, int y)
        {
            int count = 0;
            int minY = Math.Max(0, y - 1);
            int maxY = Math.Min(Height - 1, y + 1);
            int minX = Math.Max(0, x - 1);
            int maxX = Math.Min(Width - 1, x + 1);

            for (int ny = minY; ny <= maxY; ny++)
            {
                int row = ny * Width;
                for (int nx = minX; nx <= maxX; nx++)
                {
                    if (nx == x && ny == y) continue;
                    if (_props[row + nx] != PropType.None)
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        public static uint SpatialHash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }
        }

        public void CopyTo(TileType[] destination)
        {
            if (destination == null || destination.Length < _tiles.Length)
            {
                throw new ArgumentException("El buffer de destino es nulo o insuficiente.", nameof(destination));
            }
            Array.Copy(_tiles, destination, _tiles.Length);
        }

        public void CopyBiomesTo(BiomeType[] destination)
        {
            if (destination == null || destination.Length < _biomes.Length)
            {
                throw new ArgumentException("El buffer de biomas es nulo o insuficiente.", nameof(destination));
            }
            Array.Copy(_biomes, destination, _biomes.Length);
        }

        public byte[] ExportRawBytes()
        {
            int length = _tiles.Length;
            byte[] bytes = new byte[length];
            for (int i = 0; i < length; i++) bytes[i] = (byte)_tiles[i];
            return bytes;
        }

        public byte[] ExportRawBiomeBytes()
        {
            int length = _biomes.Length;
            byte[] bytes = new byte[length];
            for (int i = 0; i < length; i++) bytes[i] = (byte)_biomes[i];
            return bytes;
        }

        public byte[] ExportRawPropBytes()
        {
            int length = _props.Length;
            byte[] bytes = new byte[length];
            for (int i = 0; i < length; i++) bytes[i] = (byte)_props[i];
            return bytes;
        }

        public byte[] ExportRawPropStageBytes()
        {
            int length = _propStages.Length;
            byte[] bytes = new byte[length];
            Buffer.BlockCopy(_propStages, 0, bytes, 0, length);
            return bytes;
        }

        public byte[] ExportRawRoadBytes()
        {
            int length = _roads.Length;
            byte[] bytes = new byte[length];
            Buffer.BlockCopy(_roads, 0, bytes, 0, length);
            return bytes;
        }

        public void LoadRawBytes(
            byte[] bytes,
            byte[] biomeBytes = null,
            byte[] propBytes = null,
            byte[] propStageBytes = null,
            byte[] roadBytes = null)
        {
            if (bytes == null || bytes.Length != _tiles.Length)
            {
                throw new ArgumentException("Los datos binarios no coinciden con las dimensiones del mundo.", nameof(bytes));
            }

            int maxTileValue = Enum.GetValues(typeof(TileType)).Length - 1;
            int maxBiomeValue = Enum.GetValues(typeof(BiomeType)).Length - 1;
            int maxPropValue = Enum.GetValues(typeof(PropType)).Length - 1;

            bool hasBiomes = biomeBytes != null && biomeBytes.Length == _biomes.Length;
            bool hasProps = propBytes != null && propBytes.Length == _props.Length;
            bool hasStages = propStageBytes != null && propStageBytes.Length == _propStages.Length;
            bool hasRoads = roadBytes != null && roadBytes.Length == _roads.Length;
            int length = _tiles.Length;

            for (int i = 0; i < length; i++)
            {
                byte rawTile = bytes[i];
                TileType tile = rawTile <= maxTileValue ? (TileType)rawTile : TileType.DeepWater;
                _tiles[i] = tile;

                if (hasBiomes && tile.CanHoldBiome())
                {
                    byte rawBiome = biomeBytes[i];
                    _biomes[i] = rawBiome <= maxBiomeValue ? (BiomeType)rawBiome : BiomeType.None;
                }
                else
                {
                    _biomes[i] = BiomeType.None;
                }

                if (hasProps)
                {
                    byte rawProp = propBytes[i];
                    PropType prop = rawProp <= maxPropValue ? (PropType)rawProp : PropType.None;
                    if (prop != PropType.None && prop.CanPlaceOnTerrain(tile))
                    {
                        _props[i] = prop;
                        byte st = hasStages ? propStageBytes[i] : MaxPropGrowthStage;
                        _propStages[i] = st > MaxPropGrowthStage ? MaxPropGrowthStage : st;
                    }
                    else
                    {
                        _props[i] = PropType.None;
                        _propStages[i] = 0;
                    }
                }
                else
                {
                    _props[i] = PropType.None;
                    _propStages[i] = 0;
                }

                _roads[i] = (hasRoads && roadBytes[i] != 0 && tile != TileType.DeepWater && tile != TileType.ShallowWater)
                    ? (byte)1
                    : (byte)0;
            }

            IsDirty = true;
            IsPropsDirty = true;
        }

        public void MarkDirty() => IsDirty = true;
        public void ClearDirty() => IsDirty = false;
        public void MarkPropsDirty() => IsPropsDirty = true;
        public void ClearPropsDirty() => IsPropsDirty = false;
    }
}
