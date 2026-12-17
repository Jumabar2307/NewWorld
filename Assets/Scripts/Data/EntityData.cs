using System;
using UnityEngine;

namespace NewWorld.Data
{
    /// <summary>
    /// Especies vivas del mundo (animales y humanos).
    /// </summary>
    public enum EntitySpecies : byte
    {
        None = 0,
        Human = 1,
        Chicken = 2,
        Cow = 3,
        Wolf = 4
    }

    /// <summary>
    /// Estado / tarea actual en la máquina de estados estilo WorldBox.
    /// </summary>
    public enum EntityTask : byte
    {
        Idle = 0,
        Wander = 1,
        Flee = 2,
        Hunt = 3,
        GatherFood = 4,
        ChopWood = 5,
        MineMineral = 6,
        BuildHut = 7,
        DeliverResource = 8,
        DefendVillage = 9,
        Rest = 10,
        RaidVillage = 11,
        FoundSubVillage = 12
    }

    /// <summary>
    /// Tipos de edificios que construyen las aldeas humanas.
    /// </summary>
    public enum BuildingType : byte
    {
        Campfire = 0,
        SmallHut = 1,
        MediumHut = 2,
        LargeHut = 3,
        CowStable = 4,
        ChickenCoop = 5,
        Forge = 6,
        Castle = 7
    }

    /// <summary>
    /// Definición de UI y parámetros de especie para la pestaña Criaturas.
    /// </summary>
    [Serializable]
    public struct EntitySpeciesDefinition
    {
        public EntitySpecies species;
        public string displayName;
        public Color32 primaryColor;
        public Color32 secondaryColor;
        public Sprite icon;
    }

    /// <summary>
    /// Instancia viva de un animal o humano en simulación.
    /// </summary>
    public class WorldEntity
    {
        public int id;
        public EntitySpecies species;
        public float x;
        public float y;
        public float vx;
        public float vy;
        public bool facingLeft;

        public float hp;
        public float maxHp;
        public float hunger; // 0..100
        public float age;    // años simulados
        public float maxAge;

        public int villageId; // -1 si no pertenece a aldea
        public int homeBuildingId = -1; // Establo al que pertenece un animal domesticado (-1 si es salvaje)

        // Apariencia individual de aldeanos (hombre/mujer, peinado, piel, pelo, ropaje)
        public bool isFemale;
        public byte hairStyle;   // 0..3
        public byte skinTone;    // 0..3
        public byte hairColor;   // 0..4
        public byte outfitStyle; // 0..2

        // Equipamiento forjado en la Forja (cobre) o en el Castillo (hierro)
        public bool hasCopperWeapon;
        public bool hasCopperArmor;
        public bool hasIronWeapon;
        public bool hasIronArmor;

        // Personalidad y ritmo independiente (evita movimiento sincronizado tipo hormiga)
        public byte preferredRole; // 0=equilibrado, 1=leñador, 2=recolector/minero, 3=constructor/guardia
        public float decisionCooldown;

        public EntityTask task;
        public float taskTimer;
        public float actionCooldown;
        public float hurtFlashTimer;

        public int targetTileX = -1;
        public int targetTileY = -1;
        public int targetEntityId = -1;
        public int targetBuildingId = -1;

        public ResourceKind carriedResource;
        public int carriedAmount;

        public float animPhase;

        public bool IsAlive => hp > 0f;
        public bool IsAdult => species != EntitySpecies.Human || age >= 16f;
    }

    /// <summary>
    /// Estructura construida por una aldea (Hoguera, Cabañas Pequeña/Mediana/Grande y Establos).
    /// </summary>
    public class WorldBuilding
    {
        public int id;
        public int villageId;
        public BuildingType type;
        public int tileX;
        public int tileY;
        public float buildProgress; // 0..1
        public bool isComplete;
        public byte upgradeTier; // 0 = ramas/paja, 1 = piedra y tejado de madera
        public float productionTimer;

        public bool IsHouse =>
            type == BuildingType.SmallHut ||
            type == BuildingType.MediumHut ||
            type == BuildingType.LargeHut;

        public bool IsStable =>
            type == BuildingType.CowStable ||
            type == BuildingType.ChickenCoop;

        public int HousingCapacity
        {
            get
            {
                if (!isComplete) return 0;
                int bonus = IsHouse && upgradeTier > 0 ? 2 : 0;
                return type switch
                {
                    BuildingType.Campfire => 2,
                    BuildingType.SmallHut => 3 + bonus,
                    BuildingType.MediumHut => 5 + bonus,
                    BuildingType.LargeHut => 8 + bonus,
                    BuildingType.Castle => 6,
                    _ => 0
                };
            }
        }
    }

    /// <summary>
    /// Aldea o subaldea humana estilo WorldBox perteneciente a un mismo reino (kingdomId).
    /// </summary>
    public class VillageData
    {
        public int id;
        public int kingdomId;
        public string name;
        public Color32 bannerColor;
        public int centerX;
        public int centerY;
        public int territoryRadius = 15;

        public int wood;
        public int food;
        public int stone;
        public int copper;
        public int iron;

        public float reproCooldown;
        public float buildPlanCooldown;
        public float raidCooldown;
        public float expandCooldown;
        public float upgradeCooldown;
        public bool needsRebuildHouse;
    }
}
