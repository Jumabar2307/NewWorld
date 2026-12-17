using System.Collections.Generic;
using System.IO;
using NewWorld.Data;
using UnityEditor;
using UnityEngine;

namespace NewWorld.Editor
{
    /// <summary>
    /// Genera texturas PNG pixel-art auténticas (16x16, 22x22, 24x24) en Assets/Art/UI
    /// para marcos, terrenos sin hierba y biomas, con FilterMode.Point y sin compresión.
    /// </summary>
    public static class PixelArtUIGenerator
    {
        public const string ArtFolder = "Assets/Art/UI";
        public const string BarFramePath = ArtFolder + "/bar_frame.png";
        public const string SlotNormalPath = ArtFolder + "/slot_normal.png";
        public const string SlotSelectedPath = ArtFolder + "/slot_selected.png";

        public struct GeneratedUISprites
        {
            public Sprite barFrame;
            public Sprite slotNormal;
            public Sprite slotSelected;
            public Dictionary<TileType, Sprite> materialIcons;
            public Dictionary<BiomeType, Sprite> biomeIcons;
            public Dictionary<PropType, Sprite> propIcons;
            public Dictionary<EntitySpecies, Sprite> entityIcons;
            public Dictionary<GodPowerType, Sprite> powerIcons;
        }

        public static Dictionary<TileType, string> GetTerrainIconPaths()
        {
            return new Dictionary<TileType, string>
            {
                { TileType.DeepWater,    ArtFolder + "/icon_deep_water.png" },
                { TileType.ShallowWater, ArtFolder + "/icon_shallow_water.png" },
                { TileType.Sand,         ArtFolder + "/icon_sand.png" },
                { TileType.Dirt,         ArtFolder + "/icon_dirt.png" },
                { TileType.FertileDirt,  ArtFolder + "/icon_fertile_dirt.png" },
                { TileType.Mountain,     ArtFolder + "/icon_mountain.png" },
                { TileType.HighMountain, ArtFolder + "/icon_high_mountain.png" }
            };
        }

        public static Dictionary<BiomeType, string> GetBiomeIconPaths()
        {
            return new Dictionary<BiomeType, string>
            {
                { BiomeType.Forest,      ArtFolder + "/icon_biome_forest.png" },
                { BiomeType.Savanna,     ArtFolder + "/icon_biome_savanna.png" },
                { BiomeType.Jungle,      ArtFolder + "/icon_biome_jungle.png" },
                { BiomeType.MagicForest, ArtFolder + "/icon_biome_magic.png" },
                { BiomeType.None,        ArtFolder + "/icon_biome_clear.png" }
            };
        }

        public static Dictionary<PropType, string> GetPropIconPaths()
        {
            return new Dictionary<PropType, string>
            {
                { PropType.Tree,       ArtFolder + "/icon_prop_tree.png" },
                { PropType.BerryBush,  ArtFolder + "/icon_prop_bush.png" },
                { PropType.Rock,       ArtFolder + "/icon_prop_rock.png" },
                { PropType.CopperRock, ArtFolder + "/icon_prop_copper.png" },
                { PropType.IronRock,   ArtFolder + "/icon_prop_iron.png" },
                { PropType.None,       ArtFolder + "/icon_prop_clear.png" }
            };
        }

        public static Dictionary<EntitySpecies, string> GetEntityIconPaths()
        {
            return new Dictionary<EntitySpecies, string>
            {
                { EntitySpecies.Human,   ArtFolder + "/icon_entity_human.png" },
                { EntitySpecies.Chicken, ArtFolder + "/icon_entity_chicken.png" },
                { EntitySpecies.Cow,     ArtFolder + "/icon_entity_cow.png" },
                { EntitySpecies.Wolf,    ArtFolder + "/icon_entity_wolf.png" },
                { EntitySpecies.None,    ArtFolder + "/icon_entity_clear.png" }
            };
        }

        public static Dictionary<GodPowerType, string> GetPowerIconPaths()
        {
            return new Dictionary<GodPowerType, string>
            {
                { GodPowerType.Rain,      ArtFolder + "/icon_power_rain.png" },
                { GodPowerType.SeedRain,  ArtFolder + "/icon_power_seeds.png" },
                { GodPowerType.Lightning, ArtFolder + "/icon_power_lightning.png" },
                { GodPowerType.Meteor,    ArtFolder + "/icon_power_meteor.png" }
            };
        }

        public static GeneratedUISprites GenerateAll()
        {
            Directory.CreateDirectory(ArtFolder);

            WriteBarFrame(BarFramePath);
            WriteSlotNormal(SlotNormalPath);
            WriteSlotSelected(SlotSelectedPath);

            Dictionary<TileType, string> terrainPaths = GetTerrainIconPaths();
            WriteDeepWaterIcon(terrainPaths[TileType.DeepWater]);
            WriteShallowWaterIcon(terrainPaths[TileType.ShallowWater]);
            WriteSandIcon(terrainPaths[TileType.Sand]);
            WriteDirtIcon(terrainPaths[TileType.Dirt]);
            WriteFertileDirtIcon(terrainPaths[TileType.FertileDirt]);
            WriteMountainIcon(terrainPaths[TileType.Mountain]);
            WriteHighMountainIcon(terrainPaths[TileType.HighMountain]);

            Dictionary<BiomeType, string> biomePaths = GetBiomeIconPaths();
            WriteBiomeForestIcon(biomePaths[BiomeType.Forest]);
            WriteBiomeSavannaIcon(biomePaths[BiomeType.Savanna]);
            WriteBiomeJungleIcon(biomePaths[BiomeType.Jungle]);
            WriteBiomeMagicIcon(biomePaths[BiomeType.MagicForest]);
            WriteBiomeClearIcon(biomePaths[BiomeType.None]);

            Dictionary<PropType, string> propPaths = GetPropIconPaths();
            WritePropTreeIcon(propPaths[PropType.Tree]);
            WritePropBushIcon(propPaths[PropType.BerryBush]);
            WritePropRockIcon(propPaths[PropType.Rock]);
            WritePropCopperRockIcon(propPaths[PropType.CopperRock]);
            WritePropIronRockIcon(propPaths[PropType.IronRock]);
            WritePropClearIcon(propPaths[PropType.None]);

            Dictionary<EntitySpecies, string> entityPaths = GetEntityIconPaths();
            WriteEntityHumanIcon(entityPaths[EntitySpecies.Human]);
            WriteEntityChickenIcon(entityPaths[EntitySpecies.Chicken]);
            WriteEntityCowIcon(entityPaths[EntitySpecies.Cow]);
            WriteEntityWolfIcon(entityPaths[EntitySpecies.Wolf]);
            WriteEntityClearIcon(entityPaths[EntitySpecies.None]);

            Dictionary<GodPowerType, string> powerPaths = GetPowerIconPaths();
            WritePowerRainIcon(powerPaths[GodPowerType.Rain]);
            WritePowerSeedRainIcon(powerPaths[GodPowerType.SeedRain]);
            WritePowerLightningIcon(powerPaths[GodPowerType.Lightning]);
            WritePowerMeteorIcon(powerPaths[GodPowerType.Meteor]);

            AssetDatabase.Refresh();

            ConfigureSpriteImporter(BarFramePath, new Vector4(6, 6, 6, 6));
            ConfigureSpriteImporter(SlotNormalPath, new Vector4(4, 4, 4, 4));
            ConfigureSpriteImporter(SlotSelectedPath, new Vector4(4, 4, 4, 4));

            foreach (KeyValuePair<TileType, string> kvp in terrainPaths)
            {
                ConfigureSpriteImporter(kvp.Value, Vector4.zero);
            }

            foreach (KeyValuePair<BiomeType, string> kvp in biomePaths)
            {
                ConfigureSpriteImporter(kvp.Value, Vector4.zero);
            }

            foreach (KeyValuePair<PropType, string> kvp in propPaths)
            {
                ConfigureSpriteImporter(kvp.Value, Vector4.zero);
            }

            foreach (KeyValuePair<EntitySpecies, string> kvp in entityPaths)
            {
                ConfigureSpriteImporter(kvp.Value, Vector4.zero);
            }

            foreach (KeyValuePair<GodPowerType, string> kvp in powerPaths)
            {
                ConfigureSpriteImporter(kvp.Value, Vector4.zero);
            }

            AssetDatabase.Refresh();
            return LoadAllExisting();
        }

        public static GeneratedUISprites LoadAllExisting()
        {
            GeneratedUISprites result = new GeneratedUISprites
            {
                barFrame = AssetDatabase.LoadAssetAtPath<Sprite>(BarFramePath),
                slotNormal = AssetDatabase.LoadAssetAtPath<Sprite>(SlotNormalPath),
                slotSelected = AssetDatabase.LoadAssetAtPath<Sprite>(SlotSelectedPath),
                materialIcons = new Dictionary<TileType, Sprite>(),
                biomeIcons = new Dictionary<BiomeType, Sprite>(),
                propIcons = new Dictionary<PropType, Sprite>(),
                entityIcons = new Dictionary<EntitySpecies, Sprite>(),
                powerIcons = new Dictionary<GodPowerType, Sprite>()
            };

            foreach (KeyValuePair<TileType, string> kvp in GetTerrainIconPaths())
            {
                result.materialIcons[kvp.Key] = AssetDatabase.LoadAssetAtPath<Sprite>(kvp.Value);
            }

            foreach (KeyValuePair<BiomeType, string> kvp in GetBiomeIconPaths())
            {
                result.biomeIcons[kvp.Key] = AssetDatabase.LoadAssetAtPath<Sprite>(kvp.Value);
            }

            foreach (KeyValuePair<PropType, string> kvp in GetPropIconPaths())
            {
                result.propIcons[kvp.Key] = AssetDatabase.LoadAssetAtPath<Sprite>(kvp.Value);
            }

            foreach (KeyValuePair<EntitySpecies, string> kvp in GetEntityIconPaths())
            {
                result.entityIcons[kvp.Key] = AssetDatabase.LoadAssetAtPath<Sprite>(kvp.Value);
            }

            foreach (KeyValuePair<GodPowerType, string> kvp in GetPowerIconPaths())
            {
                result.powerIcons[kvp.Key] = AssetDatabase.LoadAssetAtPath<Sprite>(kvp.Value);
            }

            return result;
        }

        private static void WriteBarFrame(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { '.', new Color32(0, 0, 0, 0) },
                { 'K', new Color32(16, 17, 24, 255) },
                { 'H', new Color32(138, 104, 68, 255) },
                { 'W', new Color32(98, 72, 48, 255) },
                { 'S', new Color32(58, 42, 30, 255) },
                { 'G', new Color32(232, 188, 92, 255) },
                { 'g', new Color32(164, 118, 46, 255) },
                { 'D', new Color32(22, 24, 34, 255) },
                { 'B', new Color32(35, 39, 52, 248) }
            };

            string[] rows =
            {
                "..KKKKKKKKKKKKKKKKKKKK..",
                ".KHHHHHHHHHHHHHHHHHHHHK.",
                "KHWWWWWWWWWWWWWWWWWWWWSK",
                "KHWGWWWWWWWWWWWWWWWWGWSK",
                "KHWgWDDDDDDDDDDDDDDWgWSK",
                "KHWWDBBBBBBBBBBBBBBDWWSK",
                "KHWWDBBBBBBBBBBBBBBDWWSK",
                "KHWWDBBBBBBBBBBBBBBDWWSK",
                "KHWWDBBBBBBBBBBBBBBDWWSK",
                "KHWWDBBBBBBBBBBBBBBDWWSK",
                "KHWWDBBBBBBBBBBBBBBDWWSK",
                "KHWWDBBBBBBBBBBBBBBDWWSK",
                "KHWWDBBBBBBBBBBBBBBDWWSK",
                "KHWWDBBBBBBBBBBBBBBDWWSK",
                "KHWWDBBBBBBBBBBBBBBDWWSK",
                "KHWWDBBBBBBBBBBBBBBDWWSK",
                "KHWWDBBBBBBBBBBBBBBDWWSK",
                "KHWWDBBBBBBBBBBBBBBDWWSK",
                "KHWWDBBBBBBBBBBBBBBDWWSK",
                "KHWGWDDDDDDDDDDDDDDWGWSK",
                "KHWgWWWWWWWWWWWWWWWWgWSK",
                "KHSSSSSSSSSSSSSSSSSSSSSK",
                ".KSSSSSSSSSSSSSSSSSSSSK.",
                "..KKKKKKKKKKKKKKKKKKKK.."
            };

            SavePixelGrid(path, 24, 24, rows, pal);
        }

        private static void WriteSlotNormal(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { '.', new Color32(0, 0, 0, 0) },
                { 'K', new Color32(18, 20, 28, 255) },
                { 'L', new Color32(82, 90, 114, 255) },
                { 'M', new Color32(56, 62, 82, 255) },
                { 'D', new Color32(28, 31, 43, 255) },
                { 'I', new Color32(43, 48, 64, 255) }
            };

            string[] rows =
            {
                ".KKKKKKKKKKKKKKKKKKKK.",
                "KLLLLLLLLLLLLLLLLLLLMK",
                "KLMMMMMMMMMMMMMMMMMMDK",
                "KLMIIIIIIIIIIIIIIIIMDK",
                "KLMIIIIIIIIIIIIIIIIMDK",
                "KLMIIIIIIIIIIIIIIIIMDK",
                "KLMIIIIIIIIIIIIIIIIMDK",
                "KLMIIIIIIIIIIIIIIIIMDK",
                "KLMIIIIIIIIIIIIIIIIMDK",
                "KLMIIIIIIIIIIIIIIIIMDK",
                "KLMIIIIIIIIIIIIIIIIMDK",
                "KLMIIIIIIIIIIIIIIIIMDK",
                "KLMIIIIIIIIIIIIIIIIMDK",
                "KLMIIIIIIIIIIIIIIIIMDK",
                "KLMIIIIIIIIIIIIIIIIMDK",
                "KLMIIIIIIIIIIIIIIIIMDK",
                "KLMIIIIIIIIIIIIIIIIMDK",
                "KLMIIIIIIIIIIIIIIIIMDK",
                "KLMIIIIIIIIIIIIIIIIMDK",
                "KLMDDDDDDDDDDDDDDDDDDK",
                "KMDDDDDDDDDDDDDDDDDDDK",
                ".KKKKKKKKKKKKKKKKKKKK."
            };

            SavePixelGrid(path, 22, 22, rows, pal);
        }

        private static void WriteSlotSelected(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { '.', new Color32(0, 0, 0, 0) },
                { 'K', new Color32(24, 16, 8, 255) },
                { 'Y', new Color32(255, 236, 140, 255) },
                { 'G', new Color32(236, 180, 58, 255) },
                { 'O', new Color32(166, 108, 24, 255) },
                { 'I', new Color32(62, 58, 74, 255) }
            };

            string[] rows =
            {
                ".KKKKKKKKKKKKKKKKKKKK.",
                "KYYYYYYYYYYYYYYYYYYYGK",
                "KYGGGGGGGGGGGGGGGGGGOK",
                "KYGIIIIIIIIIIIIIIIIGOK",
                "KYGIIIIIIIIIIIIIIIIGOK",
                "KYGIIIIIIIIIIIIIIIIGOK",
                "KYGIIIIIIIIIIIIIIIIGOK",
                "KYGIIIIIIIIIIIIIIIIGOK",
                "KYGIIIIIIIIIIIIIIIIGOK",
                "KYGIIIIIIIIIIIIIIIIGOK",
                "KYGIIIIIIIIIIIIIIIIGOK",
                "KYGIIIIIIIIIIIIIIIIGOK",
                "KYGIIIIIIIIIIIIIIIIGOK",
                "KYGIIIIIIIIIIIIIIIIGOK",
                "KYGIIIIIIIIIIIIIIIIGOK",
                "KYGIIIIIIIIIIIIIIIIGOK",
                "KYGIIIIIIIIIIIIIIIIGOK",
                "KYGIIIIIIIIIIIIIIIIGOK",
                "KYGIIIIIIIIIIIIIIIIGOK",
                "KYGOOOOOOOOOOOOOOOOOOK",
                "KGOOOOOOOOOOOOOOOOOOOK",
                ".KKKKKKKKKKKKKKKKKKKK."
            };

            SavePixelGrid(path, 22, 22, rows, pal);
        }

        // ---------------------------------------------------------------------
        // ICONOS DE PINCEL (16x16) - Estilo unificado:
        // marco redondeado oscuro, vista cenital como en el mapa, luz desde arriba-izquierda
        // y los mismos tonos que la paleta del terreno para que "lo que ves es lo que pintas".
        // ---------------------------------------------------------------------

        private static readonly Color32 IconOutline = new Color32(20, 18, 28, 255);

        private static readonly string[] IconFrameMask =
        {
            "..KKKKKKKKKKKK..",
            ".K############K.",
            "K##############K",
            "K##############K",
            "K##############K",
            "K##############K",
            "K##############K",
            "K##############K",
            "K##############K",
            "K##############K",
            "K##############K",
            "K##############K",
            "K##############K",
            "K##############K",
            ".K############K.",
            "..KKKKKKKKKKKK.."
        };

        private static void WriteDeepWaterIcon(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'A', new Color32(14, 38, 92, 255) },    // Fondo abisal
                { 'D', new Color32(24, 64, 136, 255) },   // Agua profunda (paleta)
                { 'M', new Color32(42, 94, 174, 255) },   // Lomo de ola
                { 'H', new Color32(110, 170, 230, 255) }  // Brillo de cresta
            };

            string[] rows =
            {
                "DDDDDDDDDDDDDDDD",
                "DDDDDDDDDDDDDDDD",
                "DDMMHHMDDDDDDDDD",
                "DMMDDDMMDDDDDDDD",
                "DDDDDDDDDDMMHMDD",
                "DDDDDDDDDMMDDMMD",
                "DDDDDDDDDDDDDDDD",
                "DDDMHHMDDDDDDDDD",
                "DDMMDDMMDDDDDDDD",
                "DDDDDDDDDDDMHMDD",
                "AADDDDDDDDMMDMMD",
                "AAAADDDDDDDDDDAA",
                "AAAMMHMAAAAAAAAA",
                "AAMMAAMMAAAAMMAA",
                "AAAAAAAAAAAMMAMA",
                "AAAAAAAAAAAAAAAA"
            };

            SaveFramedIcon(path, rows, pal);
        }

        private static void WriteShallowWaterIcon(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'T', new Color32(56, 142, 212, 255) },  // Agua somera (paleta)
                { 'B', new Color32(40, 114, 184, 255) },  // Sombra del fondo
                { 'C', new Color32(108, 194, 242, 255) }, // Ola clara
                { 'W', new Color32(216, 246, 255, 255) }, // Espuma
                { 'S', new Color32(170, 190, 150, 255) }  // Arena que se transparenta
            };

            string[] rows =
            {
                "TTTTTTTTTTTTTTTT",
                "TTTTTTTTTTTTTTTT",
                "TTCWWCTTTTTTTTTT",
                "TCCTTCCTTTTTTTTT",
                "TTTTTTTTTCWWCTTT",
                "TTTTTTTTCCTTCCTT",
                "TTBBTTTTTTTTTTTT",
                "TTTTTTTCWCTTTTTT",
                "TTTTTTCCTCCTTBBT",
                "TCWCTTTTTTTTTTTT",
                "CCTCCTTTTTTTTTTT",
                "TTTTTTTTTTCWWCTT",
                "TTTTBBTTTCCTTCCT",
                "SSTTTTTTTTTTTTSS",
                "SSSSTTTTTTTTSSSS",
                "SSSSSSSSSSSSSSSS"
            };

            SaveFramedIcon(path, rows, pal);
        }

        private static void WriteSandIcon(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'S', new Color32(234, 210, 138, 255) }, // Arena (paleta)
                { 'L', new Color32(248, 232, 176, 255) }, // Cresta de duna
                { 'D', new Color32(206, 176, 104, 255) }, // Sombra de duna
                { 'P', new Color32(172, 138, 76, 255) },  // Guijarro
                { 'W', new Color32(252, 244, 220, 255) }  // Concha
            };

            string[] rows =
            {
                "SSSSSSSSSSSSSSSS",
                "SSSSSSSSSSSSSSSS",
                "SSLLLLSSSSSSSSSS",
                "SLLSSDDSSSSSSSSS",
                "SSSSSSSDDSSSSLLS",
                "SSSSSSSSSSSLLSSS",
                "SSSSPSSSSSSDDSSS",
                "SSSSSSSLLLLSSSSS",
                "SSSSSLLSSSDDSSSS",
                "SSSSSSSSSSSSDSSS",
                "SLLLSSSSSSSSSSSS",
                "LLSSDDSSSSSWSSSS",
                "SSSSSSDDSSWPSSSS",
                "SSSSSSSSSSSSSSSS",
                "SSSDSSSSSSSSDSSS",
                "SSSSSSSSSSSSSSSS"
            };

            SaveFramedIcon(path, rows, pal);
        }

        private static void WriteDirtIcon(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'B', new Color32(156, 112, 72, 255) },  // Tierra (paleta)
                { 'L', new Color32(184, 136, 92, 255) },  // Terrón iluminado
                { 'D', new Color32(124, 86, 52, 255) },   // Sombra del terrón
                { 'X', new Color32(94, 62, 36, 255) },    // Grieta
                { 'P', new Color32(200, 192, 180, 255) }  // Piedrecita
            };

            string[] rows =
            {
                "BBBBBBBBBBBBBBBB",
                "BBBBBBBBBBBBBBBB",
                "BBBLLLBBBBBBBBBB",
                "BBLLLLLBBBBLLBBB",
                "BBDDDDDBBBLLLLBB",
                "BBBXXDBBBBDDDDBB",
                "BBBBBBBBPBBXXBBB",
                "BLLBBBBBBBBBBBBB",
                "LLLLBBBBLLLBBBBB",
                "DDDDBBBLLLLLBBBB",
                "BXXBBBBDDDDDBBPB",
                "BBBBBBBBXXXBBBBB",
                "BBBPBBBBBBBBLLBB",
                "BBBBBLLBBBBDDDDB",
                "BBBBBDDBBBBBXXBB",
                "BBBBBBBBBBBBBBBB"
            };

            SaveFramedIcon(path, rows, pal);
        }

        private static void WriteFertileDirtIcon(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'F', new Color32(122, 84, 52, 255) },   // Tierra fértil (paleta)
                { 'L', new Color32(148, 104, 68, 255) },  // Terrón húmedo iluminado
                { 'D', new Color32(92, 60, 36, 255) },    // Humus
                { 'X', new Color32(66, 42, 24, 255) },    // Humus profundo
                { 'G', new Color32(138, 210, 92, 255) },  // Brote claro
                { 'g', new Color32(72, 148, 60, 255) }    // Brote sombra
            };

            string[] rows =
            {
                "FFFFFFFFFFFFFFFF",
                "FFFFFFFFFFFFFFFF",
                "FFLLLFFFFFFFLLFF",
                "FLLLLLFFFFFLLLLF",
                "FDDDDDXFFFFDDDDF",
                "FFXXXFFFGFGFXXFF",
                "FFFFFFFFFGgFFFFF",
                "FLLFFFFFFgFFFFFF",
                "LLLLFFFFDDDFFLLF",
                "DDDDXFFFFFFFLLLL",
                "FXXFFFLLLFFFDDDD",
                "FFFFFLLLLLFFFXXF",
                "FFGFGDDDDDXFFFFF",
                "FFFGgFXXXFFFFLLF",
                "FFFgFFFFFFFFFDDF",
                "FFFFFFFFFFFFFFFF"
            };

            SaveFramedIcon(path, rows, pal);
        }

        private static void WriteMountainIcon(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'C', new Color32(112, 172, 222, 255) }, // Cielo
                { 'L', new Color32(162, 160, 172, 255) }, // Ladera iluminada
                { 'M', new Color32(118, 116, 124, 255) }, // Roca (paleta)
                { 'D', new Color32(78, 76, 86, 255) },    // Ladera en sombra
                { 'S', new Color32(54, 52, 62, 255) }     // Grieta profunda
            };

            string[] rows =
            {
                "CCCCCCCCCCCCCCCC",
                "CCCCCCCCCCCCCCCC",
                "CCCCCCLMCCCCCCCC",
                "CCCCCLLMDCCCCCCC",
                "CCCCLLLMMDCCCCCC",
                "CCCLLLMMMDDCCCCC",
                "CCCLLMMMMDDCCLCC",
                "CCLLLMMMDDDDLLMC",
                "CCLLMMMMDDDLLMMD",
                "CLLLMMMDDSDLLMDD",
                "CLLMMMMDDSLLMMDD",
                "LLLMMMDDDSLMMMDD",
                "LLMMMMDDSSMMMDDD",
                "LMMMMDDDSSMMDDDS",
                "MMMDDDDSSSMDDDSS",
                "SSSSSSSSSSSSSSSS"
            };

            SaveFramedIcon(path, rows, pal);
        }

        private static void WriteHighMountainIcon(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'C', new Color32(112, 172, 222, 255) }, // Cielo
                { 'W', new Color32(248, 252, 255, 255) }, // Nieve al sol
                { 'I', new Color32(198, 218, 238, 255) }, // Nieve en sombra
                { 'L', new Color32(144, 146, 158, 255) }, // Roca iluminada
                { 'M', new Color32(98, 100, 114, 255) },  // Roca
                { 'D', new Color32(62, 64, 78, 255) }     // Roca en sombra
            };

            string[] rows =
            {
                "CCCCCCCCCCCCCCCC",
                "CCCCCCCWCCCCCCCC",
                "CCCCCCWWICCCCCCC",
                "CCCCCWWWIICCCCCC",
                "CCCCWWWWIIICCCCC",
                "CCCCWWWWWIICCCCC",
                "CCCWWWLWWIIICCCC",
                "CCCWWLLMWIIDCCCC",
                "CCWWLLLMMIDDDCCC",
                "CCLLLLMMMDDDDCCC",
                "CLLLLMMMMMDDDDCC",
                "CLLLMMMMMMDDDDDC",
                "LLLMMMMMMMDDDDDD",
                "LLMMMMMMMDDDDDDD",
                "LMMMMMMMDDDDDDDD",
                "DDDDDDDDDDDDDDDD"
            };

            SaveFramedIcon(path, rows, pal);
        }

        private static void WriteBiomeForestIcon(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'G', new Color32(112, 188, 76, 255) },  // Pradera (paleta baja)
                { 'g', new Color32(84, 156, 60, 255) },   // Hierba en sombra
                { 'L', new Color32(96, 176, 72, 255) },   // Copa iluminada
                { 'F', new Color32(48, 124, 56, 255) },   // Copa (paleta alta)
                { 'D', new Color32(28, 84, 40, 255) },    // Copa en sombra
                { 'T', new Color32(118, 76, 44, 255) },   // Tronco
                { 'Y', new Color32(252, 228, 92, 255) }   // Flor silvestre
            };

            string[] rows =
            {
                "GGGGGGGGGGGGGGGG",
                "GGGGGGGGGGGGGGGG",
                "GGGGLLLGGGGGGGGG",
                "GGGLLFFFGGGGgGGG",
                "GGLLFFFFFGGGGGGG",
                "GGLFFFFFDGGLLLGG",
                "GGFFFFFDDGLLFFFG",
                "GGGFFDDDGLLFFFFF",
                "GGGgDTDggLFFFFFD",
                "GGGGgTgGGFFFFFDD",
                "GYGGGGGGGGFFDDDG",
                "GGGGGGGGGGgDTDgG",
                "GGLLLGGGGGGgTgGG",
                "GLFFFFGGGGGGGGYG",
                "GFFFDDgGGGGGGGGG",
                "GGDDDgGGGGGGGGGG"
            };

            SaveFramedIcon(path, rows, pal);
        }

        private static void WriteBiomeSavannaIcon(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'G', new Color32(224, 184, 76, 255) },  // Pasto dorado (paleta baja)
                { 'g', new Color32(196, 150, 58, 255) },  // Pasto en sombra
                { 'd', new Color32(170, 120, 48, 255) },  // Hierba alta seca
                { 'A', new Color32(164, 170, 72, 255) },  // Copa de acacia
                { 'a', new Color32(116, 124, 44, 255) },  // Copa en sombra
                { 'T', new Color32(112, 68, 38, 255) },   // Tronco y ramas
                { 's', new Color32(176, 134, 52, 255) }   // Sombra en el suelo
            };

            string[] rows =
            {
                "GGGGGGGGGGGGGGGG",
                "GGGGGGGGGGGGGGGG",
                "GGAAAAAAAAGGGGGG",
                "GAAAAAAAAAAGGGgG",
                "GaaaaaaaaaaaGGGG",
                "GGGaaTaTaaGGGGGG",
                "GGGGGTTTGGGGgGGG",
                "GGGGGGTGGGGGGGGG",
                "GGGssssTsssGGdGG",
                "GgGGsssssGGGdGdG",
                "GGGGGGGGGGGGGGGG",
                "GGdGGGGgGGGGGGGG",
                "GdGdGGGGGGGAAAAG",
                "GGGGGGGGGGAaaaaa",
                "GGGGgGGGGGGGTsGG",
                "GGGGGGGGGGGGGGGG"
            };

            SaveFramedIcon(path, rows, pal);
        }

        private static void WriteBiomeJungleIcon(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'B', new Color32(16, 72, 54, 255) },    // Sotobosque profundo
                { 'L', new Color32(76, 222, 132, 255) },  // Hoja tropical al sol
                { 'J', new Color32(44, 174, 108, 255) },  // Follaje (paleta baja)
                { 'D', new Color32(20, 114, 74, 255) },   // Follaje en sombra (paleta alta)
                { 'P', new Color32(255, 92, 138, 255) },  // Flor exótica
                { 'Y', new Color32(255, 214, 74, 255) }   // Centro de la flor
            };

            string[] rows =
            {
                "JJLLLJJDJJLLLJJJ",
                "JLLJJJJDJLLJJJJD",
                "LLJJJJJDLLJJJJJD",
                "LJJJJJDDLJJJJJDD",
                "JJJJJDDBJJJJJDDB",
                "JJJJDDBBDJJJDDBB",
                "DDDDDBLLLDDDDBLL",
                "BBBBBLLJJJBPBLLJ",
                "JLLLBLJJJJBPYLJJ",
                "LLJJJJJJJJDBPJJJ",
                "LJJJJJJJJDDBBJJJ",
                "JJJJJJJJDDBLLLJJ",
                "JJJJJJDDDBLLJJJJ",
                "DJJJDDDBBLLJJJJJ",
                "BDDDDBBBBLJJJJJD",
                "BBBBBBBBBJJJJDDB"
            };

            SaveFramedIcon(path, rows, pal);
        }

        private static void WriteBiomeMagicIcon(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'M', new Color32(176, 106, 228, 255) }, // Pradera mágica (paleta baja)
                { 'm', new Color32(140, 80, 196, 255) },  // Pradera en sombra
                { 'N', new Color32(70, 40, 110, 255) },   // Raíz oscura
                { 'L', new Color32(226, 158, 255, 255) }, // Copa encantada al sol
                { 'V', new Color32(150, 80, 210, 255) },  // Copa violeta
                { 'D', new Color32(100, 46, 160, 255) },  // Copa en sombra (paleta alta)
                { 'C', new Color32(124, 246, 255, 255) }, // Chispa cian
                { 'Y', new Color32(255, 238, 132, 255) }  // Chispa dorada
            };

            string[] rows =
            {
                "MMMMMMMMMMMMMMMM",
                "MMMCMMMMMMMMMMMM",
                "MMMMMMLLLMMMMMMM",
                "MMMMMLLVVVMMMMYM",
                "MMMMLLVVVVVMMMMM",
                "MYMMLVVVVVDMMMMM",
                "MMMMVVVVVDDMMMMM",
                "MMMMMVVDDDMMMLLM",
                "MMMmmmDNDmmMLLVV",
                "MMMMMmNmMMMMLVVV",
                "MMLLLMMMMCMMVVVD",
                "MLLVVVMMMMMMmVDD",
                "MLVVVVDMMMMmmNDm",
                "MVVVVDDMYMMMmNmM",
                "MMVDDDmMMMMMMMMM",
                "MMMmNmMMMMMCMMMM"
            };

            SaveFramedIcon(path, rows, pal);
        }

        private static void WriteBiomeClearIcon(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'B', new Color32(156, 112, 72, 255) },  // Tierra limpia
                { 'D', new Color32(124, 86, 52, 255) },   // Sombra del terrón
                { 'L', new Color32(184, 136, 92, 255) },  // Terrón iluminado
                { 'R', new Color32(222, 74, 62, 255) },   // Aspa roja
                { 'W', new Color32(255, 168, 150, 255) }  // Brillo del aspa
            };

            string[] rows =
            {
                "BBBBBBBBBBBBBBBB",
                "BBBBBBBBBBBBBBBB",
                "BBWRBBBBBBBBRWBB",
                "BBRRRBBBBBBRRRBB",
                "BBBRRRBLLBRRRBBB",
                "BBBBRRRBBRRRBBBB",
                "BLLBBRRRRRRBBBBB",
                "BDDDBBRRRRBBBLLB",
                "BBBBBBRRRRBBDDDB",
                "BBBBBRRRRRRBBBBB",
                "BBBBRRRBBRRRBBBB",
                "BBBRRRBBBBRRRBBB",
                "BBRRRBBLLBBRRRBB",
                "BBWRBBDDDDBBRWBB",
                "BBBBBBBBBBBBBBBB",
                "BBBBBBBBBBBBBBBB"
            };

            SaveFramedIcon(path, rows, pal);
        }

        private static void WritePropTreeIcon(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'S', new Color32(74, 134, 198, 255) },
                { 'L', new Color32(156, 226, 98, 255) },
                { 'G', new Color32(78, 168, 64, 255) },
                { 'D', new Color32(38, 108, 44, 255) },
                { 't', new Color32(146, 98, 58, 255) },
                { 'T', new Color32(102, 64, 36, 255) },
                { 'Y', new Color32(248, 224, 118, 255) },
                { 'F', new Color32(96, 166, 68, 255) }
            };

            string[] rows =
            {
                "SSSSSSSSSSSSSSSS",
                "SSYSSSLLLLSSSSYS",
                "SSSSLLLLLLLLSSSS",
                "SSSLLLGGGGLLGSSS",
                "SSLLLGGGGGGGGGSS",
                "SSLLGGGGGGGGDDSS",
                "SSSLGGGGGGGDDDSS",
                "SYSSLGGGGGDDDSSS",
                "SSSSSDDDDDDDSSYS",
                "SSSSSSStTTSSSSSS",
                "SSSSSSStTTSSSSSS",
                "SSSSSSStTTSSSSSS",
                "SSSSSSttTTTSSSSS",
                "FFFFFFFFFFFFFFFF",
                "DDDDFFFFFFFFDDDD",
                "DDDDDDDDDDDDDDDD"
            };

            SaveFramedIcon(path, rows, pal);
        }

        private static void WritePropBushIcon(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'S', new Color32(74, 134, 198, 255) },
                { 'L', new Color32(154, 224, 96, 255) },
                { 'G', new Color32(76, 166, 64, 255) },
                { 'D', new Color32(36, 106, 44, 255) },
                { 'R', new Color32(246, 64, 76, 255) },
                { 'r', new Color32(178, 28, 44, 255) },
                { 'Y', new Color32(255, 228, 112, 255) },
                { 'F', new Color32(96, 166, 68, 255) }
            };

            string[] rows =
            {
                "SSSSSSSSSSSSSSSS",
                "SSSSSSSSSSSSSSSS",
                "SSYSSSSSSSSSSYSS",
                "SSSSSLLLLLLSSSSS",
                "SSSLLLLGGGLLLSSS",
                "SSLLLRrGGGGLLLSS",
                "SSLLGGGGGRrGGLSS",
                "SSLGGRrGGGGGGDSS",
                "SSLGGrGGGGGRrDSS",
                "SSSLGGGGGGGrDDSS",
                "SSSDDRrGGGDDDDSS",
                "SSSSDDDDDDDDDSSS",
                "FFFFFFFFFFFFFFFF",
                "FFFFDDDDDDDDFFFF",
                "DDDDDDDDDDDDDDDD",
                "DDDDDDDDDDDDDDDD"
            };

            SaveFramedIcon(path, rows, pal);
        }

        private static void WritePropRockIcon(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'B', new Color32(126, 92, 62, 255) },
                { 'E', new Color32(98, 68, 44, 255) },
                { 'W', new Color32(204, 208, 218, 255) },
                { 'L', new Color32(162, 166, 176, 255) },
                { 'M', new Color32(118, 120, 132, 255) },
                { 'D', new Color32(78, 80, 92, 255) },
                { 'K', new Color32(46, 48, 58, 255) }
            };

            string[] rows =
            {
                "BBBBBBBBBBBBBBBB",
                "BBBBBBBBBBBBBBBB",
                "BBBBBBBBBBBBBBBB",
                "BBBBBWWWWLBBBBBB",
                "BBBBWWWWWLLLBBBB",
                "BBBWLLLLLMMMLBBB",
                "BBBWLMMMMKMMDBBB",
                "BBWWLMMMKMMMDBBB",
                "BBWLLMMKMMMMDDBB",
                "BBWLMMKMMMMDDDBB",
                "BBMMMMDDDKKDDDBB",
                "BBDDDDDDDDKKDDBB",
                "EEEDDDDDDDDDDEEE",
                "EEEEEEEEEEEEEEEE",
                "EEEEEEEEEEEEEEEE",
                "EEEEEEEEEEEEEEEE"
            };

            SaveFramedIcon(path, rows, pal);
        }

        private static void WritePropCopperRockIcon(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'B', new Color32(118, 84, 56, 255) },
                { 'E', new Color32(88, 60, 38, 255) },
                { 'L', new Color32(156, 158, 168, 255) },
                { 'M', new Color32(110, 112, 124, 255) },
                { 'D', new Color32(72, 74, 86, 255) },
                { 'Y', new Color32(255, 206, 128, 255) },
                { 'C', new Color32(244, 142, 68, 255) },
                { 'O', new Color32(188, 88, 36, 255) },
                { 'V', new Color32(94, 198, 158, 255) }
            };

            string[] rows =
            {
                "BBBBBBBBBBBBBBBB",
                "BBBBBBBBBBBBBBBB",
                "BBBBBBBBBBBBBBBB",
                "BBBBBLLLLMBBBBBB",
                "BBBBLLYCLLMMLBBB",
                "BBBLLCCOMMMMMLBB",
                "BBBLMCCOMMYCCLBB",
                "BBBLLMMOMMCCOMDB",
                "BBBLMMYCCMMOODDB",
                "BBBMMCCOVMMDDDDB",
                "BBBMMOODDDDDDDDB",
                "BBBDDDDDDDDDDDDB",
                "EEEDDDDDDDDDDEEE",
                "EEEEEEEEEEEEEEEE",
                "EEEEEEEEEEEEEEEE",
                "EEEEEEEEEEEEEEEE"
            };

            SaveFramedIcon(path, rows, pal);
        }

        private static void WritePropIronRockIcon(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'B', new Color32(106, 82, 64, 255) },
                { 'E', new Color32(78, 58, 44, 255) },
                { 'M', new Color32(98, 102, 116, 255) },
                { 'D', new Color32(64, 68, 82, 255) },
                { 'K', new Color32(42, 44, 56, 255) },
                { 'W', new Color32(236, 246, 255, 255) },
                { 'I', new Color32(168, 188, 214, 255) },
                { 'S', new Color32(114, 134, 162, 255) },
                { 'R', new Color32(146, 88, 68, 255) }
            };

            string[] rows =
            {
                "BBBBBBBBBBBBBBBB",
                "BBBBBBBBBBBBBBBB",
                "BBBBBBBBBBBBBBBB",
                "BBBBBMMMMDBBBBBB",
                "BBBBMMWIMMDDBBBB",
                "BBBMMWIISDDDDDBB",
                "BBBMDDIISMWIIDBB",
                "BBBMMDRDDWIISDDB",
                "BBBMDDWIMDSSDDKB",
                "BBBDDWIISDRDDKKB",
                "BBBDDSSKKKKKKKKB",
                "BBBKKKKKKKKKKKKB",
                "EEEKKKKKKKKKKEEE",
                "EEEEEEEEEEEEEEEE",
                "EEEEEEEEEEEEEEEE",
                "EEEEEEEEEEEEEEEE"
            };

            SaveFramedIcon(path, rows, pal);
        }

        private static void WritePropClearIcon(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'G', new Color32(96, 166, 68, 255) },
                { 'D', new Color32(64, 124, 48, 255) },
                { 'R', new Color32(222, 74, 62, 255) },
                { 'W', new Color32(255, 168, 150, 255) }
            };

            string[] rows =
            {
                "GGGGGGGGGGGGGGGG",
                "GGGGGGGGGGGGGGGG",
                "GGWRGGGGGGGGRWGG",
                "GGRRRGGGGGGRRRGG",
                "GGGRRRGDDGRRRGGG",
                "GGGGRRRGGRRRGGGG",
                "GDDGGRRRRRRGGGGG",
                "GGGGGRRRRRRGGDDG",
                "GGGGGGRRRRGGGGGG",
                "GGGGGRRRRRRGGGGG",
                "GGGGRRRGGRRRGGGG",
                "GGGRRRGGGGRRRGGG",
                "GGRRRGGDDGGRRRGG",
                "GGWRGGGGGGGGRWGG",
                "GGGGGGGGGGGGGGGG",
                "GGGGGGGGGGGGGGGG"
            };

            SaveFramedIcon(path, rows, pal);
        }

        private static void WriteEntityHumanIcon(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'C', new Color32(74, 134, 198, 255) },
                { 'F', new Color32(96, 166, 68, 255) },
                { 'H', new Color32(108, 68, 38, 255) },
                { 'S', new Color32(242, 198, 156, 255) },
                { 'E', new Color32(34, 28, 34, 255) },
                { 'B', new Color32(66, 138, 224, 255) },
                { 'b', new Color32(42, 92, 168, 255) },
                { 'K', new Color32(58, 44, 34, 255) }
            };

            string[] rows =
            {
                "CCCCCCCCCCCCCCCC",
                "CCCCCCHHHHCCCCCC",
                "CCCCCHHHHHHCCCCC",
                "CCCCCHSSSSHCcccc".ToUpperInvariant(),
                "CCCCCSESSSESCCCC",
                "CCCCCCHSSSHCCCCC",
                "CCCCBBBBBBBBCCCC",
                "CCCSBBBBBBBBSCcc".ToUpperInvariant(),
                "CCCSBBBBbbbBSCCC",
                "CCCCBBBBbbbbCCCC",
                "CCCCCbbbbbbCCCCC",
                "CCCCCbKCCKbCCCCC",
                "CCCCCKKCCKKCCCCC",
                "FFFFFFFFFFFFFFFF",
                "FFFFFFFFFFFFFFFF",
                "FFFFFFFFFFFFFFFF"
            };

            SaveFramedIcon(path, rows, pal);
        }

        private static void WriteEntityChickenIcon(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'C', new Color32(78, 142, 204, 255) },
                { 'F', new Color32(96, 166, 68, 255) },
                { 'R', new Color32(232, 62, 54, 255) },
                { 'W', new Color32(252, 250, 244, 255) },
                { 'G', new Color32(212, 208, 198, 255) },
                { 'E', new Color32(28, 24, 30, 255) },
                { 'O', new Color32(246, 156, 46, 255) }
            };

            string[] rows =
            {
                "CCCCCCCCCCCCCCCC",
                "CCCCCCCCCCCCCCCC",
                "CCCCCCCcRRCCCCCC".ToUpperInvariant(),
                "CCCCCCCRRRRCCCCC",
                "CCCCCCWWWWWWCCCC",
                "CCCCCCWWEWWOOCCC",
                "CCCWWWWWWWWOOCCC",
                "CCWWWWWWWWGGCCCC",
                "CCWWWWWWGGGGCCCC",
                "CCCWWWWGGGGCCCCC",
                "CCCCGGGGGGCCCCCC",
                "CCCCCCOCCOCCCCCC",
                "CCCCCOOCCOOCCCCC",
                "FFFFFFFFFFFFFFFF",
                "FFFFFFFFFFFFFFFF",
                "FFFFFFFFFFFFFFFF"
            };

            SaveFramedIcon(path, rows, pal);
        }

        private static void WriteEntityCowIcon(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'C', new Color32(78, 142, 204, 255) },
                { 'F', new Color32(96, 166, 68, 255) },
                { 'W', new Color32(248, 244, 236, 255) },
                { 'G', new Color32(204, 198, 188, 255) },
                { 'B', new Color32(74, 54, 42, 255) },
                { 'P', new Color32(234, 186, 164, 255) },
                { 'E', new Color32(26, 22, 28, 255) }
            };

            string[] rows =
            {
                "CCCCCCCCCCCCCCCC",
                "CCCCCCCCCCCCCCCC",
                "CCCCCCCCCCCCCCCC",
                "CCCCCCCCCBCBCBCC",
                "CCWWWWWWWWBBWWCC",
                "CWWBBWWWWWEWWPCC",
                "CWWBBWWWWWWWPPPC",
                "CWWWWBBWWWWWPPPC",
                "CGGWWBBGGGGWWPCC",
                "CCGGGGGGGGGGCCCC",
                "CCWWCCCCCCWWCCCC",
                "CCBBCCCCCCBBCCCC",
                "FFFFFFFFFFFFFFFF",
                "FFFFFFFFFFFFFFFF",
                "FFFFFFFFFFFFFFFF",
                "FFFFFFFFFFFFFFFF"
            };

            SaveFramedIcon(path, rows, pal);
        }

        private static void WriteEntityWolfIcon(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'C', new Color32(46, 56, 86, 255) },
                { 'F', new Color32(62, 114, 56, 255) },
                { 'L', new Color32(174, 180, 192, 255) },
                { 'M', new Color32(118, 124, 138, 255) },
                { 'D', new Color32(72, 76, 88, 255) },
                { 'Y', new Color32(255, 214, 62, 255) },
                { 'N', new Color32(28, 26, 32, 255) }
            };

            string[] rows =
            {
                "CCCCCCCCCCCCCCCC",
                "CCCCCCCCCCCCCCCC",
                "CCCCCCCCCcDCcDCC".ToUpperInvariant(),
                "CCCCCCCCCDMMMDCC",
                "CLLCCCCCDMYMMLLC",
                "CMLDDDDDMMMMLLMN",
                "CCMMMMMMLLMMMMCC",
                "CCCDDDDDLLDDDCCC",
                "CCCMMCCCCCCMMCCC",
                "CCCDDCCCCCCDDCCC",
                "FFFFFFFFFFFFFFFF",
                "FFFFFFFFFFFFFFFF",
                "FFFFFFFFFFFFFFFF",
                "FFFFFFFFFFFFFFFF",
                "FFFFFFFFFFFFFFFF",
                "FFFFFFFFFFFFFFFF"
            };

            SaveFramedIcon(path, rows, pal);
        }

        private static void WriteEntityClearIcon(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'C', new Color32(64, 92, 132, 255) },
                { 'R', new Color32(226, 74, 62, 255) },
                { 'W', new Color32(255, 174, 156, 255) }
            };

            string[] rows =
            {
                "CCCCCCCCCCCCCCCC",
                "CCCCCCCCCCCCCCCC",
                "CCWRCCCCCCCCRWCC",
                "CCRRRCCCCCCRRRCC",
                "CCCRRRCCCCRRRCCC",
                "CCCCRRRCCRRRCCCC",
                "CCCCCRRRRRRCCCCC",
                "CCCCCCRRRRCCCCCC",
                "CCCCCCRRRRCCCCCC",
                "CCCCCRRRRRRCCCCC",
                "CCCCRRRCCRRRCCCC",
                "CCCRRRCCCCRRRCCC",
                "CCRRRCCCCCCRRRCC",
                "CCWRCCCCCCCCRWCC",
                "CCCCCCCCCCCCCCCC",
                "CCCCCCCCCCCCCCCC"
            };

            SaveFramedIcon(path, rows, pal);
        }

        private static void WritePowerRainIcon(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'S', new Color32(42, 62, 98, 255) },
                { 'W', new Color32(226, 236, 248, 255) },
                { 'G', new Color32(166, 184, 210, 255) },
                { 'C', new Color32(104, 204, 255, 255) },
                { 'B', new Color32(52, 138, 224, 255) }
            };

            string[] rows =
            {
                "SSSSSSSSSSSSSSSS",
                "SSSSSwwwwSSSSSSS".ToUpperInvariant(),
                "SSSwwwwwwwwSSSSS".ToUpperInvariant(),
                "SSwwwwwwwwwwwSSS".ToUpperInvariant(),
                "SSwGGGGGGGGGGwSS".ToUpperInvariant(),
                "SSSGGGGGGGGGGSSS",
                "SSSSSSSSSSSSSSSS",
                "SSSCSSSSCSSSCSSS",
                "SSCBSSSCBSSCBSSS",
                "SSSBSSSSBSSSBSSS",
                "SSSSCSSSSCSSSSSS",
                "SSSCBSSSCBSSSSCS",
                "SSSBSSSSBSSSSCBs".ToUpperInvariant(),
                "SSSSSSCSSSSSSBss".ToUpperInvariant(),
                "SSSSSCBSSSSSSSSS",
                "SSSSSSSSSSSSSSSS"
            };

            SaveFramedIcon(path, rows, pal);
        }

        private static void WritePowerSeedRainIcon(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'S', new Color32(48, 86, 126, 255) },
                { 'L', new Color32(154, 232, 98, 255) },
                { 'G', new Color32(78, 174, 68, 255) },
                { 'Y', new Color32(252, 222, 102, 255) },
                { 'B', new Color32(142, 96, 56, 255) }
            };

            string[] rows =
            {
                "SSSSSSSSSSSSSSSS",
                "SSYSSSSSYSSSSYSS",
                "SSSYSSSSSYSSSSSS",
                "SSSSSSLSSSSSYSSS",
                "SSSYSLGLSSSSSSSS",
                "SSSSSSGSSSSSLSSS",
                "SSLSSSSSYSSLGLSS",
                "SLGLSSSSSSSSGSSS",
                "SSGSSSSSLSSSSYSS",
                "SSSSSSSLGLSSSSSS",
                "SSYSSSSSGSSSSSSS",
                "GGGGGGGGGGGGGGGG",
                "GGLLGGGGLLGGGGGG",
                "BBBBBBBBBBBBBBBB",
                "BBBBBBBBBBBBBBBB",
                "BBBBBBBBBBBBBBBB"
            };

            SaveFramedIcon(path, rows, pal);
        }

        private static void WritePowerLightningIcon(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'N', new Color32(26, 30, 56, 255) },
                { 'C', new Color32(118, 226, 255, 255) },
                { 'W', new Color32(255, 255, 228, 255) },
                { 'Y', new Color32(255, 224, 74, 255) },
                { 'O', new Color32(236, 154, 38, 255) }
            };

            string[] rows =
            {
                "NNNNNNNNNNNNNNNN",
                "NNNNNNNNNWWYNNNN",
                "NNNNNNNNWWYNNNNN",
                "NNNNNNNWWYNNNNNN",
                "NNNNNNWWYCNNNNNN",
                "NNNNNWWYYYYYNNNN",
                "NNNNNYYYYYYONNNN",
                "NNNNNNNCWWYONNNN",
                "NNNNNNNWWYNNNNNN",
                "NNNNNNWWYNNNNNNN",
                "NNNNNWWYNNNNNNNN",
                "NNNNWWYCNNNNNNNN",
                "NNNNWYNNNNNNNNNN",
                "NNNCYNNNNNNNNNNN",
                "NNNNNNNNNNNNNNNN",
                "NNNNNNNNNNNNNNNN"
            };

            SaveFramedIcon(path, rows, pal);
        }

        private static void WritePowerMeteorIcon(string path)
        {
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'N', new Color32(28, 20, 42, 255) },
                { 'Y', new Color32(255, 232, 108, 255) },
                { 'O', new Color32(252, 134, 48, 255) },
                { 'R', new Color32(204, 52, 38, 255) },
                { 'M', new Color32(118, 92, 86, 255) },
                { 'D', new Color32(66, 48, 48, 255) }
            };

            string[] rows =
            {
                "NNNNNNNNNNNNNNNN",
                "NNNNNNNNNNNRORNN",
                "NNNNNNNNNRROYNNN",
                "NNNNNNNNROYYONNN",
                "NNNNNNNRROYYNNNN",
                "NNNNNNROYYORNNNN",
                "NNNNNROYYONNNNNN",
                "NNNNROMMMRONNNNN",
                "NNNRMMMMMMONNNNN",
                "NNRMMMDMMMDNNNNN",
                "NNRMDDMMMMDNNNNN",
                "NNRMMMDDMDNNNNNN",
                "NNNRDDDDDNNNNNNN",
                "NNNNNNNNNNNNNNNN",
                "NNNNNNNNNNNNNNNN",
                "NNNNNNNNNNNNNNNN"
            };

            SaveFramedIcon(path, rows, pal);
        }

        /// <summary>
        /// Guarda un icono 16x16 aplicando el marco redondeado común de los pinceles.
        /// </summary>
        private static void SaveFramedIcon(string path, string[] contentRows, Dictionary<char, Color32> palette)
        {
            const int size = 16;
            Dictionary<char, Color32> framedPalette = new Dictionary<char, Color32>(palette);
            framedPalette['.'] = new Color32(0, 0, 0, 0);
            framedPalette['\u0001'] = IconOutline;

            string[] merged = new string[size];
            for (int row = 0; row < size; row++)
            {
                char[] line = new char[size];
                string mask = IconFrameMask[row];
                string content = row < contentRows.Length ? contentRows[row] : string.Empty;
                for (int x = 0; x < size; x++)
                {
                    char m = mask[x];
                    if (m == '.') line[x] = '.';
                    else if (m == 'K') line[x] = '\u0001';
                    else line[x] = x < content.Length ? content[x] : '.';
                }
                merged[row] = new string(line);
            }

            SavePixelGrid(path, size, size, merged, framedPalette);
        }

        private static void SavePixelGrid(string path, int width, int height, string[] rowsTopToBottom, Dictionary<char, Color32> palette)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: false);
            Color32[] pixels = new Color32[width * height];

            for (int row = 0; row < height; row++)
            {
                string line = rowsTopToBottom[row];
                int y = height - 1 - row;
                for (int x = 0; x < width; x++)
                {
                    char key = x < line.Length ? line[x] : '.';
                    if (!palette.TryGetValue(key, out Color32 color))
                    {
                        color = new Color32(255, 0, 255, 255);
                    }
                    pixels[y * width + x] = color;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            byte[] pngBytes = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            File.WriteAllBytes(path, pngBytes);
        }

        private static void ConfigureSpriteImporter(string assetPath, Vector4 border)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.spriteBorder = border;
            importer.SaveAndReimport();
        }
    }
}
