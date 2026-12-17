using System;
using System.Collections.Generic;
using UnityEngine;

namespace NewWorld.Data
{
    /// <summary>
    /// Definición visual y lógica de un tipo de terreno base.
    /// </summary>
    [Serializable]
    public struct TileDefinition
    {
        public TileType type;
        public string displayName;
        public Color32 color;
        public Sprite icon;
        public bool isLiquid;
    }

    /// <summary>
    /// Definición visual y velocidad de expansión de un bioma sobre tierra baja y tierra fértil.
    /// </summary>
    [Serializable]
    public struct BiomeDefinition
    {
        public BiomeType type;
        public string displayName;
        public Color32 lowlandColor;
        public Color32 highlandColor;
        [Range(0f, 1f)] public float spreadProbability;
        public Sprite icon;
    }

    /// <summary>
    /// Definición visual, recurso extraíble y crecimiento de un elemento del ecosistema.
    /// </summary>
    [Serializable]
    public struct PropDefinition
    {
        public PropType type;
        public string displayName;
        public ResourceKind resourceKind;
        [Min(0)] public int resourceYield;
        public bool startsAsSeed;
        [Range(0f, 1f)] public float growthProbability;
        public Color32 mapTintColor;
        public Sprite icon;
    }

    /// <summary>
    /// Paleta unificada de colores, iconos pixel art y parámetros de terrenos, biomas y ecosistema.
    /// </summary>
    [CreateAssetMenu(fileName = "TilePalette", menuName = "NewWorld/Tile Palette")]
    public class TilePalette : ScriptableObject
    {
        [SerializeField] private Color32 fallbackColor = new Color32(255, 0, 255, 255);
        [SerializeField] private List<TileDefinition> definitions = new List<TileDefinition>();
        [SerializeField] private List<BiomeDefinition> biomeDefinitions = new List<BiomeDefinition>();
        [SerializeField] private List<PropDefinition> propDefinitions = new List<PropDefinition>();
        [SerializeField] private List<EntitySpeciesDefinition> entityDefinitions = new List<EntitySpeciesDefinition>();
        [SerializeField] private List<GodPowerDefinition> powerDefinitions = new List<GodPowerDefinition>();

        private Color32[] _colorLookup;
        private TileDefinition[] _definitionLookup;
        private Color32[] _biomeLowColorLookup;
        private Color32[] _biomeHighColorLookup;
        private float[] _biomeSpreadLookup;
        private BiomeDefinition[] _biomeDefinitionLookup;
        private PropDefinition[] _propDefinitionLookup;
        private float[] _propGrowthLookup;
        private bool _lookupBuilt;

        public IReadOnlyList<TileDefinition> Definitions => definitions;
        public IReadOnlyList<BiomeDefinition> BiomeDefinitions => biomeDefinitions;
        public IReadOnlyList<PropDefinition> PropDefinitions => propDefinitions;
        public IReadOnlyList<EntitySpeciesDefinition> EntityDefinitions => entityDefinitions;
        public IReadOnlyList<GodPowerDefinition> PowerDefinitions => powerDefinitions;

        private void OnEnable()
        {
            EnsureDefaultsIfEmpty();
            RebuildLookup();
        }

        private void OnValidate()
        {
            RebuildLookup();
        }

        public Color32 GetColor(TileType type)
        {
            if (!_lookupBuilt)
            {
                RebuildLookup();
            }

            int index = (int)type;
            return (uint)index < (uint)_colorLookup.Length ? _colorLookup[index] : fallbackColor;
        }

        public Color32 ResolveCellColor(TileType terrain, BiomeType biome)
        {
            if (!_lookupBuilt)
            {
                RebuildLookup();
            }

            if (biome != BiomeType.None && terrain.CanHoldBiome())
            {
                int bIdx = (int)biome;
                if ((uint)bIdx < (uint)_biomeLowColorLookup.Length)
                {
                    return terrain.IsHighSoil() ? _biomeHighColorLookup[bIdx] : _biomeLowColorLookup[bIdx];
                }
            }

            int tIdx = (int)terrain;
            return (uint)tIdx < (uint)_colorLookup.Length ? _colorLookup[tIdx] : fallbackColor;
        }

        public float GetBiomeSpreadProbability(BiomeType biome)
        {
            if (!_lookupBuilt)
            {
                RebuildLookup();
            }

            int bIdx = (int)biome;
            return (uint)bIdx < (uint)_biomeSpreadLookup.Length ? _biomeSpreadLookup[bIdx] : 0f;
        }

        public float GetPropGrowthProbability(PropType prop)
        {
            if (!_lookupBuilt)
            {
                RebuildLookup();
            }

            int pIdx = (int)prop;
            return (uint)pIdx < (uint)_propGrowthLookup.Length ? _propGrowthLookup[pIdx] : 0f;
        }

        public PropDefinition GetPropDefinition(PropType prop)
        {
            if (!_lookupBuilt)
            {
                RebuildLookup();
            }

            int index = (int)prop;
            if ((uint)index < (uint)_propDefinitionLookup.Length)
            {
                return _propDefinitionLookup[index];
            }

            return new PropDefinition
            {
                type = prop,
                displayName = prop.ToString(),
                mapTintColor = fallbackColor
            };
        }

        public TileDefinition GetDefinition(TileType type)
        {
            if (!_lookupBuilt)
            {
                RebuildLookup();
            }

            int index = (int)type;
            if ((uint)index < (uint)_definitionLookup.Length)
            {
                return _definitionLookup[index];
            }

            return new TileDefinition
            {
                type = type,
                displayName = type.ToString(),
                color = fallbackColor,
                icon = null,
                isLiquid = false
            };
        }

        public BiomeDefinition GetBiomeDefinition(BiomeType biome)
        {
            if (!_lookupBuilt)
            {
                RebuildLookup();
            }

            int index = (int)biome;
            if ((uint)index < (uint)_biomeDefinitionLookup.Length)
            {
                return _biomeDefinitionLookup[index];
            }

            return new BiomeDefinition
            {
                type = biome,
                displayName = biome.ToString(),
                lowlandColor = fallbackColor,
                highlandColor = fallbackColor,
                spreadProbability = 0.2f,
                icon = null
            };
        }

        public void RebuildLookup()
        {
            int maxTile = 0;
            foreach (TileType val in Enum.GetValues(typeof(TileType)))
            {
                if ((int)val > maxTile) maxTile = (int)val;
            }

            int tileSize = maxTile + 1;
            _colorLookup = new Color32[tileSize];
            _definitionLookup = new TileDefinition[tileSize];

            for (int i = 0; i < tileSize; i++)
            {
                _colorLookup[i] = fallbackColor;
                _definitionLookup[i] = new TileDefinition
                {
                    type = (TileType)i,
                    displayName = ((TileType)i).ToString(),
                    color = fallbackColor
                };
            }

            if (definitions != null)
            {
                for (int i = 0; i < definitions.Count; i++)
                {
                    TileDefinition def = definitions[i];
                    int idx = (int)def.type;
                    if ((uint)idx < (uint)tileSize)
                    {
                        _colorLookup[idx] = def.color;
                        _definitionLookup[idx] = def;
                    }
                }
            }

            int maxBiome = 0;
            foreach (BiomeType val in Enum.GetValues(typeof(BiomeType)))
            {
                if ((int)val > maxBiome) maxBiome = (int)val;
            }

            int biomeSize = maxBiome + 1;
            _biomeLowColorLookup = new Color32[biomeSize];
            _biomeHighColorLookup = new Color32[biomeSize];
            _biomeSpreadLookup = new float[biomeSize];
            _biomeDefinitionLookup = new BiomeDefinition[biomeSize];

            for (int i = 0; i < biomeSize; i++)
            {
                _biomeLowColorLookup[i] = fallbackColor;
                _biomeHighColorLookup[i] = fallbackColor;
                _biomeSpreadLookup[i] = 0f;
                _biomeDefinitionLookup[i] = new BiomeDefinition
                {
                    type = (BiomeType)i,
                    displayName = ((BiomeType)i).ToString(),
                    lowlandColor = fallbackColor,
                    highlandColor = fallbackColor
                };
            }

            if (biomeDefinitions != null)
            {
                for (int i = 0; i < biomeDefinitions.Count; i++)
                {
                    BiomeDefinition bDef = biomeDefinitions[i];
                    int idx = (int)bDef.type;
                    if ((uint)idx < (uint)biomeSize)
                    {
                        _biomeLowColorLookup[idx] = bDef.lowlandColor;
                        _biomeHighColorLookup[idx] = bDef.highlandColor;
                        _biomeSpreadLookup[idx] = bDef.spreadProbability;
                        _biomeDefinitionLookup[idx] = bDef;
                    }
                }
            }

            int maxProp = 0;
            foreach (PropType val in Enum.GetValues(typeof(PropType)))
            {
                if ((int)val > maxProp) maxProp = (int)val;
            }

            int propSize = maxProp + 1;
            _propDefinitionLookup = new PropDefinition[propSize];
            _propGrowthLookup = new float[propSize];

            for (int i = 0; i < propSize; i++)
            {
                _propGrowthLookup[i] = 0.05f;
                _propDefinitionLookup[i] = new PropDefinition
                {
                    type = (PropType)i,
                    displayName = ((PropType)i).ToString(),
                    mapTintColor = fallbackColor
                };
            }

            if (propDefinitions != null)
            {
                for (int i = 0; i < propDefinitions.Count; i++)
                {
                    PropDefinition pDef = propDefinitions[i];
                    int idx = (int)pDef.type;
                    if ((uint)idx < (uint)propSize)
                    {
                        _propDefinitionLookup[idx] = pDef;
                        _propGrowthLookup[idx] = pDef.growthProbability;
                    }
                }
            }

            _lookupBuilt = true;
        }

        public void EnsureDefaultsIfEmpty()
        {
            bool needsTerrain = definitions == null || definitions.Count == 0;
            bool needsBiomes = biomeDefinitions == null || biomeDefinitions.Count == 0;
            bool needsProps = propDefinitions == null || propDefinitions.Count == 0;
            bool needsEntities = entityDefinitions == null || entityDefinitions.Count == 0;
            bool needsPowers = powerDefinitions == null || powerDefinitions.Count == 0;

            if (needsTerrain || needsBiomes || needsProps || needsEntities || needsPowers)
            {
                ResetToDefaults();
            }
        }

        public void ResetToDefaults()
        {
            definitions = new List<TileDefinition>
            {
                new TileDefinition { type = TileType.DeepWater,    displayName = "Agua profunda",      color = new Color32(24,  64, 136, 255), isLiquid = true },
                new TileDefinition { type = TileType.ShallowWater, displayName = "Agua poco profunda", color = new Color32(56, 142, 212, 255), isLiquid = true },
                new TileDefinition { type = TileType.Sand,         displayName = "Arena",              color = new Color32(234, 210, 138, 255), isLiquid = false },
                new TileDefinition { type = TileType.Dirt,         displayName = "Tierra",             color = new Color32(156, 112,  72, 255), isLiquid = false },
                new TileDefinition { type = TileType.FertileDirt,  displayName = "Tierra fértil",      color = new Color32(122,  84,  52, 255), isLiquid = false },
                new TileDefinition { type = TileType.Mountain,     displayName = "Montaña",            color = new Color32(118, 116, 124, 255), isLiquid = false },
                new TileDefinition { type = TileType.HighMountain, displayName = "Alta montaña",       color = new Color32(226, 234, 242, 255), isLiquid = false }
            };

            biomeDefinitions = new List<BiomeDefinition>
            {
                new BiomeDefinition
                {
                    type = BiomeType.Forest,
                    displayName = "Bosque",
                    lowlandColor = new Color32(112, 188, 76, 255),
                    highlandColor = new Color32(48, 124, 56, 255),
                    spreadProbability = 0.24f
                },
                new BiomeDefinition
                {
                    type = BiomeType.Savanna,
                    displayName = "Sabana",
                    lowlandColor = new Color32(224, 184, 76, 255),
                    highlandColor = new Color32(184, 126, 48, 255),
                    spreadProbability = 0.26f
                },
                new BiomeDefinition
                {
                    type = BiomeType.Jungle,
                    displayName = "Jungla",
                    lowlandColor = new Color32(44, 174, 108, 255),
                    highlandColor = new Color32(20, 114, 74, 255),
                    spreadProbability = 0.28f
                },
                new BiomeDefinition
                {
                    type = BiomeType.MagicForest,
                    displayName = "Bosque mágico",
                    lowlandColor = new Color32(176, 106, 228, 255),
                    highlandColor = new Color32(114, 56, 176, 255),
                    spreadProbability = 0.21f
                },
                new BiomeDefinition
                {
                    type = BiomeType.None,
                    displayName = "Quitar bioma",
                    lowlandColor = new Color32(156, 112, 72, 255),
                    highlandColor = new Color32(122, 84, 52, 255),
                    spreadProbability = 0f
                }
            };

            propDefinitions = new List<PropDefinition>
            {
                new PropDefinition
                {
                    type = PropType.Tree,
                    displayName = "Árboles",
                    resourceKind = ResourceKind.Wood,
                    resourceYield = 10,
                    startsAsSeed = true,
                    growthProbability = 0.055f,
                    mapTintColor = new Color32(30, 88, 38, 255)
                },
                new PropDefinition
                {
                    type = PropType.BerryBush,
                    displayName = "Arbustos",
                    resourceKind = ResourceKind.Fruit,
                    resourceYield = 6,
                    startsAsSeed = true,
                    growthProbability = 0.075f,
                    mapTintColor = new Color32(198, 48, 62, 255)
                },
                new PropDefinition
                {
                    type = PropType.Rock,
                    displayName = "Rocas",
                    resourceKind = ResourceKind.Stone,
                    resourceYield = 12,
                    startsAsSeed = false,
                    growthProbability = 0f,
                    mapTintColor = new Color32(138, 140, 148, 255)
                },
                new PropDefinition
                {
                    type = PropType.CopperRock,
                    displayName = "Rocas de cobre",
                    resourceKind = ResourceKind.Copper,
                    resourceYield = 10,
                    startsAsSeed = false,
                    growthProbability = 0f,
                    mapTintColor = new Color32(214, 118, 56, 255)
                },
                new PropDefinition
                {
                    type = PropType.IronRock,
                    displayName = "Rocas de hierro",
                    resourceKind = ResourceKind.Iron,
                    resourceYield = 10,
                    startsAsSeed = false,
                    growthProbability = 0f,
                    mapTintColor = new Color32(164, 182, 206, 255)
                },
                new PropDefinition
                {
                    type = PropType.None,
                    displayName = "Limpiar ecosistema",
                    resourceKind = ResourceKind.None,
                    resourceYield = 0,
                    startsAsSeed = false,
                    growthProbability = 0f,
                    mapTintColor = new Color32(156, 112, 72, 255)
                }
            };

            entityDefinitions = new List<EntitySpeciesDefinition>
            {
                new EntitySpeciesDefinition
                {
                    species = EntitySpecies.Human,
                    displayName = "Humano",
                    primaryColor = new Color32(236, 192, 152, 255),
                    secondaryColor = new Color32(66, 134, 214, 255)
                },
                new EntitySpeciesDefinition
                {
                    species = EntitySpecies.Chicken,
                    displayName = "Gallina",
                    primaryColor = new Color32(246, 244, 236, 255),
                    secondaryColor = new Color32(226, 72, 58, 255)
                },
                new EntitySpeciesDefinition
                {
                    species = EntitySpecies.Cow,
                    displayName = "Vaca",
                    primaryColor = new Color32(236, 232, 224, 255),
                    secondaryColor = new Color32(72, 56, 46, 255)
                },
                new EntitySpeciesDefinition
                {
                    species = EntitySpecies.Wolf,
                    displayName = "Lobo",
                    primaryColor = new Color32(138, 142, 154, 255),
                    secondaryColor = new Color32(78, 82, 92, 255)
                },
                new EntitySpeciesDefinition
                {
                    species = EntitySpecies.None,
                    displayName = "Quitar criaturas",
                    primaryColor = new Color32(222, 74, 62, 255),
                    secondaryColor = new Color32(124, 86, 52, 255)
                }
            };

            powerDefinitions = new List<GodPowerDefinition>
            {
                new GodPowerDefinition
                {
                    power = GodPowerType.Rain,
                    displayName = "Lluvia",
                    primaryColor = new Color32(84, 178, 248, 255),
                    secondaryColor = new Color32(42, 114, 198, 255)
                },
                new GodPowerDefinition
                {
                    power = GodPowerType.SeedRain,
                    displayName = "Lluvia de semillas",
                    primaryColor = new Color32(142, 224, 92, 255),
                    secondaryColor = new Color32(246, 206, 92, 255)
                },
                new GodPowerDefinition
                {
                    power = GodPowerType.Lightning,
                    displayName = "Rayo",
                    primaryColor = new Color32(255, 244, 128, 255),
                    secondaryColor = new Color32(118, 226, 255, 255)
                },
                new GodPowerDefinition
                {
                    power = GodPowerType.Meteor,
                    displayName = "Meteorito",
                    primaryColor = new Color32(255, 134, 52, 255),
                    secondaryColor = new Color32(186, 48, 34, 255)
                }
            };

            RebuildLookup();
        }

        public void AssignIcon(TileType type, Sprite iconSprite)
        {
            if (definitions == null) return;

            for (int i = 0; i < definitions.Count; i++)
            {
                if (definitions[i].type == type)
                {
                    TileDefinition updated = definitions[i];
                    updated.icon = iconSprite;
                    definitions[i] = updated;
                }
            }

            RebuildLookup();
        }

        public void AssignBiomeIcon(BiomeType biome, Sprite iconSprite)
        {
            if (biomeDefinitions == null) return;

            for (int i = 0; i < biomeDefinitions.Count; i++)
            {
                if (biomeDefinitions[i].type == biome)
                {
                    BiomeDefinition updated = biomeDefinitions[i];
                    updated.icon = iconSprite;
                    biomeDefinitions[i] = updated;
                }
            }

            RebuildLookup();
        }

        public void AssignPropIcon(PropType prop, Sprite iconSprite)
        {
            if (propDefinitions == null) return;

            for (int i = 0; i < propDefinitions.Count; i++)
            {
                if (propDefinitions[i].type == prop)
                {
                    PropDefinition updated = propDefinitions[i];
                    updated.icon = iconSprite;
                    propDefinitions[i] = updated;
                }
            }

            RebuildLookup();
        }

        public void AssignEntityIcon(EntitySpecies species, Sprite iconSprite)
        {
            if (entityDefinitions == null) return;

            for (int i = 0; i < entityDefinitions.Count; i++)
            {
                if (entityDefinitions[i].species == species)
                {
                    EntitySpeciesDefinition updated = entityDefinitions[i];
                    updated.icon = iconSprite;
                    entityDefinitions[i] = updated;
                }
            }

            RebuildLookup();
        }

        public void AssignPowerIcon(GodPowerType power, Sprite iconSprite)
        {
            if (powerDefinitions == null) return;

            for (int i = 0; i < powerDefinitions.Count; i++)
            {
                if (powerDefinitions[i].power == power)
                {
                    GodPowerDefinition updated = powerDefinitions[i];
                    updated.icon = iconSprite;
                    powerDefinitions[i] = updated;
                }
            }

            RebuildLookup();
        }
    }
}
