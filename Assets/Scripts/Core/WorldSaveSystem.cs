using System;
using System.Collections.Generic;
using System.IO;
using NewWorld.Data;
using UnityEngine;

namespace NewWorld.Core
{
    /// <summary>
    /// Datos completos o cabecera resumida de un mundo guardado.
    /// </summary>
    public class WorldSaveData
    {
        public int width;
        public int height;
        public int seed;
        public string seedText;
        public long currentTick;
        public string savedAt;
        public byte[] rawTiles;
        public byte[] rawBiomes;
        public byte[] rawProps;
        public byte[] rawPropStages;
        public byte[] rawRoads;
        public List<VillageData> villages;
        public List<WorldBuilding> buildings;
        public List<WorldEntity> entities;

        public WorldSize SizeCategory => WorldSizeExtensions.FromDimension(width);
    }

    /// <summary>
    /// Sistema unificado de persistencia binaria rápida para la última partida
    /// y los 6 huecos del Cajón de Mundos. Incluye generación de miniaturas pixel-art.
    /// </summary>
    public static class WorldSaveSystem
    {
        public const int MaxDrawerSlots = 6;
        private const uint FileMagic = 0x4E575356; // "NWSV"
        private const byte FileVersion = 8;
        private const string LastSaveFileName = "last_world.nwsave";

        private static string SavesFolder
        {
            get
            {
                string dir = Path.Combine(Application.persistentDataPath, "Saves");
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                return dir;
            }
        }

        private static string LastSavePath => Path.Combine(SavesFolder, LastSaveFileName);

        private static string GetSlotPath(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= MaxDrawerSlots)
            {
                throw new ArgumentOutOfRangeException(nameof(slotIndex));
            }

            return Path.Combine(SavesFolder, $"drawer_slot_{slotIndex}.nwsave");
        }

        public static bool HasLastSave() => File.Exists(LastSavePath);

        public static bool HasSlotSave(int slotIndex) =>
            slotIndex >= 0 && slotIndex < MaxDrawerSlots && File.Exists(GetSlotPath(slotIndex));

        public static bool SaveLastSession(
            WorldGrid grid,
            int seed,
            string seedText,
            long currentTick,
            IReadOnlyList<VillageData> villages = null,
            IReadOnlyList<WorldBuilding> buildings = null,
            IReadOnlyList<WorldEntity> entities = null)
        {
            return WriteSaveFile(LastSavePath, grid, seed, seedText, currentTick, villages, buildings, entities);
        }

        public static bool SaveToSlot(
            int slotIndex,
            WorldGrid grid,
            int seed,
            string seedText,
            long currentTick,
            IReadOnlyList<VillageData> villages = null,
            IReadOnlyList<WorldBuilding> buildings = null,
            IReadOnlyList<WorldEntity> entities = null)
        {
            string slotPath = GetSlotPath(slotIndex);
            bool savedSlot = WriteSaveFile(slotPath, grid, seed, seedText, currentTick, villages, buildings, entities);
            if (savedSlot)
            {
                WriteSaveFile(LastSavePath, grid, seed, seedText, currentTick, villages, buildings, entities);
            }
            return savedSlot;
        }

        public static WorldSaveData LoadLastSession()
        {
            return ReadSaveFile(LastSavePath, includeTiles: true);
        }

        public static WorldSaveData LoadLastSessionHeader()
        {
            return ReadSaveFile(LastSavePath, includeTiles: false);
        }

        public static WorldSaveData LoadSlot(int slotIndex)
        {
            return ReadSaveFile(GetSlotPath(slotIndex), includeTiles: true);
        }

        public static void DeleteSlot(int slotIndex)
        {
            string path = GetSlotPath(slotIndex);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        /// <summary>
        /// Construye un Sprite pixel-art en miniatura a partir de los datos guardados del mundo.
        /// </summary>
        public static Texture2D BuildThumbnailTexture(WorldSaveData data, TilePalette palette, int thumbSize = 48)
        {
            if (data == null || data.rawTiles == null || palette == null || data.width <= 0 || data.height <= 0)
            {
                return null;
            }

            Texture2D tex = new Texture2D(thumbSize, thumbSize, TextureFormat.RGBA32, mipChain: false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color32[] pixels = new Color32[thumbSize * thumbSize];
            int maxTileVal = Enum.GetValues(typeof(TileType)).Length - 1;
            int maxBiomeVal = Enum.GetValues(typeof(BiomeType)).Length - 1;
            int maxPropVal = Enum.GetValues(typeof(PropType)).Length - 1;
            bool hasBiomes = data.rawBiomes != null && data.rawBiomes.Length == data.rawTiles.Length;
            bool hasProps = data.rawProps != null && data.rawProps.Length == data.rawTiles.Length;

            for (int ty = 0; ty < thumbSize; ty++)
            {
                int srcY = Mathf.Clamp((ty * data.height) / thumbSize, 0, data.height - 1);
                int srcRow = srcY * data.width;
                int dstRow = ty * thumbSize;

                for (int tx = 0; tx < thumbSize; tx++)
                {
                    int srcX = Mathf.Clamp((tx * data.width) / thumbSize, 0, data.width - 1);
                    int cellIdx = srcRow + srcX;
                    TileType type = (TileType)Mathf.Clamp(data.rawTiles[cellIdx], 0, maxTileVal);
                    BiomeType biome = hasBiomes
                        ? (BiomeType)Mathf.Clamp(data.rawBiomes[cellIdx], 0, maxBiomeVal)
                        : BiomeType.None;
                    Color32 baseCol = palette.ResolveCellColor(type, biome);

                    if (hasProps)
                    {
                        PropType prop = (PropType)Mathf.Clamp(data.rawProps[cellIdx], 0, maxPropVal);
                        if (prop != PropType.None)
                        {
                            Color32 propCol = palette.GetPropDefinition(prop).mapTintColor;
                            baseCol = Color32.Lerp(baseCol, propCol, 0.65f);
                        }
                    }

                    pixels[dstRow + tx] = baseCol;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        public static int ParseSeedString(string input, out string normalizedText)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                int randomSeed = UnityEngine.Random.Range(100000, 999999);
                normalizedText = randomSeed.ToString();
                return randomSeed;
            }

            normalizedText = input.Trim();
            if (int.TryParse(normalizedText, out int numericSeed))
            {
                return numericSeed;
            }

            // Hash determinista estable entre sesiones para semillas de texto
            unchecked
            {
                int hash = 23;
                for (int i = 0; i < normalizedText.Length; i++)
                {
                    hash = hash * 31 + normalizedText[i];
                }
                return hash;
            }
        }

        private static bool WriteSaveFile(
            string path,
            WorldGrid grid,
            int seed,
            string seedText,
            long currentTick,
            IReadOnlyList<VillageData> villages,
            IReadOnlyList<WorldBuilding> buildings,
            IReadOnlyList<WorldEntity> entities)
        {
            if (grid == null)
            {
                return false;
            }

            string tempPath = path + ".tmp";
            try
            {
                byte[] rawTiles = grid.ExportRawBytes();
                byte[] rawBiomes = grid.ExportRawBiomeBytes();
                byte[] rawProps = grid.ExportRawPropBytes();
                byte[] rawStages = grid.ExportRawPropStageBytes();
                string timestamp = DateTime.Now.ToString("dd/MM/yyyy HH:mm");

                using (FileStream fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                using (BinaryWriter writer = new BinaryWriter(fs))
                {
                    writer.Write(FileMagic);
                    writer.Write(FileVersion);
                    writer.Write(grid.Width);
                    writer.Write(grid.Height);
                    writer.Write(seed);
                    writer.Write(string.IsNullOrEmpty(seedText) ? seed.ToString() : seedText);
                    writer.Write(currentTick);
                    writer.Write(timestamp);
                    writer.Write(rawTiles.Length);
                    writer.Write(rawTiles);
                    writer.Write(rawBiomes.Length);
                    writer.Write(rawBiomes);
                    writer.Write(rawProps.Length);
                    writer.Write(rawProps);
                    writer.Write(rawStages.Length);
                    writer.Write(rawStages);

                    // v4: Aldeas, Edificios y Criaturas
                    int vCount = villages != null ? villages.Count : 0;
                    writer.Write(vCount);
                    for (int i = 0; i < vCount; i++)
                    {
                        VillageData v = villages[i];
                        writer.Write(v.id);
                        writer.Write(v.kingdomId);
                        writer.Write(v.name ?? "Aldea");
                        writer.Write(v.bannerColor.r);
                        writer.Write(v.bannerColor.g);
                        writer.Write(v.bannerColor.b);
                        writer.Write(v.centerX);
                        writer.Write(v.centerY);
                        writer.Write(v.territoryRadius);
                        writer.Write(v.wood);
                        writer.Write(v.food);
                        writer.Write(v.stone);
                        writer.Write(v.copper);
                        writer.Write(v.iron);
                    }

                    int bCount = buildings != null ? buildings.Count : 0;
                    writer.Write(bCount);
                    for (int i = 0; i < bCount; i++)
                    {
                        WorldBuilding b = buildings[i];
                        writer.Write(b.id);
                        writer.Write(b.villageId);
                        writer.Write((byte)b.type);
                        writer.Write(b.tileX);
                        writer.Write(b.tileY);
                        writer.Write(b.buildProgress);
                        writer.Write(b.isComplete);
                        writer.Write(b.upgradeTier);
                    }

                    int eCount = entities != null ? entities.Count : 0;
                    writer.Write(eCount);
                    for (int i = 0; i < eCount; i++)
                    {
                        WorldEntity e = entities[i];
                        writer.Write(e.id);
                        writer.Write((byte)e.species);
                        writer.Write(e.x);
                        writer.Write(e.y);
                        writer.Write(e.hp);
                        writer.Write(e.maxHp);
                        writer.Write(e.hunger);
                        writer.Write(e.age);
                        writer.Write(e.maxAge);
                        writer.Write(e.villageId);
                        writer.Write(e.homeBuildingId);
                        writer.Write((byte)e.carriedResource);
                        writer.Write(e.carriedAmount);
                        writer.Write(e.isFemale);
                        writer.Write(e.hairStyle);
                        writer.Write(e.skinTone);
                        writer.Write(e.hairColor);
                        writer.Write(e.outfitStyle);
                        writer.Write(e.hasCopperWeapon);
                        writer.Write(e.hasCopperArmor);
                        writer.Write(e.hasIronWeapon);
                        writer.Write(e.hasIronArmor);
                        writer.Write(e.preferredRole);
                    }

                    // v5: Caminos de aldea
                    byte[] rawRoads = grid.ExportRawRoadBytes();
                    writer.Write(rawRoads.Length);
                    writer.Write(rawRoads);

                    writer.Flush();
                }

                File.Copy(tempPath, path, overwrite: true);
                File.Delete(tempPath);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[NewWorld] Error al guardar partida ({path}): {ex.Message}");
                try
                {
                    if (File.Exists(tempPath))
                    {
                        File.Delete(tempPath);
                    }
                }
                catch
                {
                    // Ignorar limpieza fallida del temporal
                }
                return false;
            }
        }

        private static WorldSaveData ReadSaveFile(string path, bool includeTiles)
        {
            if (!File.Exists(path))
            {
                return null;
            }

            try
            {
                using FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                using BinaryReader reader = new BinaryReader(fs);

                uint magic = reader.ReadUInt32();
                byte version = reader.ReadByte();
                if (magic != FileMagic || version < 1 || version > FileVersion)
                {
                    Debug.LogWarning($"[NewWorld] Archivo de guardado incompatible: {path}");
                    return null;
                }

                int width = reader.ReadInt32();
                int height = reader.ReadInt32();
                int seed = reader.ReadInt32();
                string seedText = reader.ReadString();
                long tick = reader.ReadInt64();
                string savedAt = reader.ReadString();
                int len = reader.ReadInt32();

                if (width <= 0 || height <= 0 || len != width * height)
                {
                    return null;
                }

                byte[] tiles = null;
                byte[] biomes = null;
                byte[] props = null;
                byte[] propStages = null;
                byte[] roads = null;
                List<VillageData> villages = null;
                List<WorldBuilding> buildings = null;
                List<WorldEntity> entities = null;

                if (includeTiles)
                {
                    tiles = reader.ReadBytes(len);
                    if (tiles.Length != len)
                    {
                        return null;
                    }

                    if (version >= 2 && fs.Position < fs.Length)
                    {
                        int biomeLen = reader.ReadInt32();
                        if (biomeLen == len)
                        {
                            biomes = reader.ReadBytes(biomeLen);
                        }
                    }

                    if (version >= 3 && fs.Position < fs.Length)
                    {
                        int propLen = reader.ReadInt32();
                        if (propLen == len)
                        {
                            props = reader.ReadBytes(propLen);
                        }

                        if (fs.Position < fs.Length)
                        {
                            int stageLen = reader.ReadInt32();
                            if (stageLen == len)
                            {
                                propStages = reader.ReadBytes(stageLen);
                            }
                        }
                    }

                    if (version >= 4 && fs.Position < fs.Length)
                    {
                        int vCount = reader.ReadInt32();
                        villages = new List<VillageData>(Math.Max(0, vCount));
                        for (int i = 0; i < vCount; i++)
                        {
                            int vid = reader.ReadInt32();
                            int kid = version >= 7 ? reader.ReadInt32() : vid;
                            villages.Add(new VillageData
                            {
                                id = vid,
                                kingdomId = kid,
                                name = reader.ReadString(),
                                bannerColor = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), 255),
                                centerX = reader.ReadInt32(),
                                centerY = reader.ReadInt32(),
                                territoryRadius = reader.ReadInt32(),
                                wood = reader.ReadInt32(),
                                food = reader.ReadInt32(),
                                stone = reader.ReadInt32(),
                                copper = reader.ReadInt32(),
                                iron = reader.ReadInt32()
                            });
                        }

                        int bCount = reader.ReadInt32();
                        buildings = new List<WorldBuilding>(Math.Max(0, bCount));
                        for (int i = 0; i < bCount; i++)
                        {
                            buildings.Add(new WorldBuilding
                            {
                                id = reader.ReadInt32(),
                                villageId = reader.ReadInt32(),
                                type = (BuildingType)reader.ReadByte(),
                                tileX = reader.ReadInt32(),
                                tileY = reader.ReadInt32(),
                                buildProgress = reader.ReadSingle(),
                                isComplete = reader.ReadBoolean(),
                                upgradeTier = version >= 8 ? reader.ReadByte() : (byte)0
                            });
                        }

                        int eCount = reader.ReadInt32();
                        entities = new List<WorldEntity>(Math.Max(0, eCount));
                        for (int i = 0; i < eCount; i++)
                        {
                            WorldEntity ent = new WorldEntity
                            {
                                id = reader.ReadInt32(),
                                species = (EntitySpecies)reader.ReadByte(),
                                x = reader.ReadSingle(),
                                y = reader.ReadSingle(),
                                hp = reader.ReadSingle(),
                                maxHp = reader.ReadSingle(),
                                hunger = reader.ReadSingle(),
                                age = reader.ReadSingle(),
                                maxAge = reader.ReadSingle(),
                                villageId = reader.ReadInt32(),
                                homeBuildingId = version >= 5 ? reader.ReadInt32() : -1,
                                carriedResource = (ResourceKind)reader.ReadByte(),
                                carriedAmount = reader.ReadInt32()
                            };

                            if (version >= 6)
                            {
                                ent.isFemale = reader.ReadBoolean();
                                ent.hairStyle = reader.ReadByte();
                                ent.skinTone = reader.ReadByte();
                                ent.hairColor = reader.ReadByte();
                                ent.outfitStyle = reader.ReadByte();
                                ent.hasCopperWeapon = reader.ReadBoolean();
                                ent.hasCopperArmor = reader.ReadBoolean();
                                if (version >= 8)
                                {
                                    ent.hasIronWeapon = reader.ReadBoolean();
                                    ent.hasIronArmor = reader.ReadBoolean();
                                }
                                ent.preferredRole = reader.ReadByte();
                            }

                            entities.Add(ent);
                        }

                        if (version >= 5 && fs.Position < fs.Length)
                        {
                            int roadLen = reader.ReadInt32();
                            if (roadLen == len)
                            {
                                roads = reader.ReadBytes(roadLen);
                            }
                        }
                    }
                }

                return new WorldSaveData
                {
                    width = width,
                    height = height,
                    seed = seed,
                    seedText = seedText,
                    currentTick = tick,
                    savedAt = savedAt,
                    rawTiles = tiles,
                    rawBiomes = biomes,
                    rawProps = props,
                    rawPropStages = propStages,
                    rawRoads = roads,
                    villages = villages,
                    buildings = buildings,
                    entities = entities
                };
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[NewWorld] Error al leer partida guardada ({path}): {ex.Message}");
                return null;
            }
        }
    }
}
