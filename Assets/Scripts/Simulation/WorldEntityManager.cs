using System;
using System.Collections.Generic;
using NewWorld.Core;
using NewWorld.Data;
using UnityEngine;

namespace NewWorld.Simulation
{
    /// <summary>
    /// Gestor de simulación viva estilo WorldBox:
    /// - Animales: Gallinas (huyen y picotean), Vacas (pastan en manada) y Lobos (cazan presas).
    /// - Humanos: fundan aldeas con hoguera, talan árboles, recolectan frutos de arbustos,
    ///   minan piedra/cobre/hierro, construyen cabañas de ramas y paja, crían hijos y defienden su aldea.
    /// </summary>
    public class WorldEntityManager
    {
        private const int MaxTotalEntities = 440;
        private const int MaxChickens = 80;
        private const int MaxCows = 65;
        private const int MaxWolves = 35;
        private const int MaxHumans = 260;
        private const int MaxVillages = 16;
        private const int VillageMinDistance = 26;

        private const int SmallHutWoodCost = 4;
        private const int MediumHutWoodCost = 6;
        private const int LargeHutWoodCost = 9;
        private const int ChickenCoopWoodCost = 5;
        private const int CowStableWoodCost = 7;
        private const int ForgeStoneCost = 6;
        private const int ForgeWoodCost = 2;
        private const int CopperGearCost = 2;
        private const int CastleStoneCost = 8;
        private const int CastleIronCost = 3;
        private const int CastleWoodCost = 4;
        private const int IronGearCost = 2;
        private const int UpgradeHouseStoneCost = 4;
        private const int UpgradeHouseIronCost = 2;

        private static readonly Color32[] VillageBannerPalette =
        {
            new Color32(68, 138, 224, 255),  // Azul real
            new Color32(218, 66, 66, 255),   // Carmesí
            new Color32(64, 186, 98, 255),   // Esmeralda
            new Color32(236, 186, 56, 255),  // Oro
            new Color32(168, 88, 224, 255),  // Púrpura
            new Color32(232, 128, 52, 255),  // Ámbar
            new Color32(56, 194, 198, 255),  // Turquesa
            new Color32(226, 96, 158, 255)   // Rosa
        };

        private static readonly string[] VillageNamePrefixes =
        {
            "Val", "Alba", "Sol", "Roble", "Río", "Vega", "Monte", "Brisa", "Loma", "Pino"
        };

        private static readonly string[] VillageNameSuffixes =
        {
            "verde", "claro", "alto", "nuevo", "fuerte", "lindo", "hondo", "dorado"
        };

        private WorldGrid _grid;
        private uint _rngState = 123456789u;
        private int _nextEntityId = 1;
        private int _nextVillageId = 1;
        private int _nextBuildingId = 1;
        private int _nextColorIndex;

        private readonly List<WorldEntity> _entities = new List<WorldEntity>(128);
        private readonly List<VillageData> _villages = new List<VillageData>(16);
        private readonly List<WorldBuilding> _buildings = new List<WorldBuilding>(64);
        private readonly List<PowerVisualEffect> _visualEffects = new List<PowerVisualEffect>(32);

        public IReadOnlyList<WorldEntity> Entities => _entities;
        public IReadOnlyList<VillageData> Villages => _villages;
        public IReadOnlyList<WorldBuilding> Buildings => _buildings;
        public IReadOnlyList<PowerVisualEffect> VisualEffects => _visualEffects;

        public int HumanCount { get; private set; }
        public int AnimalCount { get; private set; }
        public int HutCount { get; private set; }
        public int StableCount { get; private set; }
        public int ForgeCount { get; private set; }
        public int CastleCount { get; private set; }
        public int StoneHouseCount { get; private set; }
        public float VisualTime { get; private set; }
        public WorldGrid Grid => _grid;

        public void Initialize(
            WorldGrid grid,
            int seed,
            IReadOnlyList<VillageData> savedVillages = null,
            IReadOnlyList<WorldBuilding> savedBuildings = null,
            IReadOnlyList<WorldEntity> savedEntities = null)
        {
            _grid = grid;
            _rngState = (uint)(seed == 0 ? 987654321 : seed ^ 0x5A3C9E1B);
            _entities.Clear();
            _villages.Clear();
            _buildings.Clear();
            _nextEntityId = 1;
            _nextVillageId = 1;
            _nextBuildingId = 1;
            _nextColorIndex = 0;
            VisualTime = 0f;

            if (savedVillages != null)
            {
                for (int i = 0; i < savedVillages.Count; i++)
                {
                    VillageData v = savedVillages[i];
                    _villages.Add(v);
                    if (v.id >= _nextVillageId) _nextVillageId = v.id + 1;
                }
                _nextColorIndex = _villages.Count % VillageBannerPalette.Length;
            }

            if (savedBuildings != null)
            {
                for (int i = 0; i < savedBuildings.Count; i++)
                {
                    WorldBuilding b = savedBuildings[i];
                    _buildings.Add(b);
                    if (b.id >= _nextBuildingId) _nextBuildingId = b.id + 1;
                }
            }

            if (savedEntities != null)
            {
                for (int i = 0; i < savedEntities.Count; i++)
                {
                    WorldEntity e = savedEntities[i];
                    _entities.Add(e);
                    if (e.id >= _nextEntityId) _nextEntityId = e.id + 1;
                }
            }

            RecountStats();
        }

        public bool SpawnEntity(
            EntitySpecies species,
            float worldX,
            float worldY,
            int forcedVillageId = -1,
            float? forcedAge = null,
            int homeBuildingId = -1)
        {
            if (_grid == null || species == EntitySpecies.None || _entities.Count >= MaxTotalEntities)
            {
                return false;
            }

            int tx = Mathf.FloorToInt(worldX);
            int ty = Mathf.FloorToInt(worldY);
            if (!IsWalkable(tx, ty))
            {
                return false;
            }

            if (CountBySpecies(species) >= GetSpeciesCap(species))
            {
                return false;
            }

            WorldEntity e = new WorldEntity
            {
                id = _nextEntityId++,
                species = species,
                x = Mathf.Clamp(worldX, 0.5f, _grid.Width - 0.5f),
                y = Mathf.Clamp(worldY, 0.5f, _grid.Height - 0.5f),
                hunger = 95f,
                villageId = forcedVillageId,
                homeBuildingId = homeBuildingId,
                task = EntityTask.Idle,
                animPhase = NextFloat() * 6.28f
            };

            switch (species)
            {
                case EntitySpecies.Human:
                    e.maxHp = 100f;
                    e.hp = 100f;
                    e.age = forcedAge ?? (18f + NextFloat() * 10f);
                    e.maxAge = 68f + NextFloat() * 20f;
                    e.isFemale = (NextUInt() & 1u) != 0;
                    e.hairStyle = (byte)(e.isFemale ? (1 + NextInt(3)) : NextInt(4));
                    e.skinTone = (byte)NextInt(4);
                    e.hairColor = (byte)NextInt(5);
                    e.outfitStyle = (byte)(e.isFemale ? (NextFloat() < 0.68f ? 1 : 2) : (NextFloat() < 0.68f ? 0 : 2));
                    e.preferredRole = (byte)NextInt(4);
                    e.decisionCooldown = 0.25f + NextFloat() * 2.0f;
                    break;

                case EntitySpecies.Chicken:
                    e.maxHp = 25f;
                    e.hp = 25f;
                    e.age = forcedAge ?? (2f + NextFloat() * 4f);
                    e.maxAge = 18f + NextFloat() * 8f;
                    break;

                case EntitySpecies.Cow:
                    e.maxHp = 60f;
                    e.hp = 60f;
                    e.age = forcedAge ?? (3f + NextFloat() * 6f);
                    e.maxAge = 28f + NextFloat() * 12f;
                    break;

                case EntitySpecies.Wolf:
                    e.maxHp = 75f;
                    e.hp = 75f;
                    e.age = forcedAge ?? (3f + NextFloat() * 5f);
                    e.maxAge = 24f + NextFloat() * 10f;
                    break;
            }

            _entities.Add(e);

            if (species == EntitySpecies.Human && e.villageId < 0)
            {
                AssignOrFoundVillage(e);
            }

            RecountStats();
            return true;
        }

        public bool ApplyEntityCircleBrush(int centerX, int centerY, int radius, EntitySpecies species)
        {
            if (_grid == null)
            {
                return false;
            }

            if (species == EntitySpecies.None)
            {
                return EraseEntitiesAndBuildingsInCircle(centerX, centerY, Mathf.Max(1, radius));
            }

            if (radius <= 0)
            {
                return SpawnEntity(species, centerX + 0.5f, centerY + 0.5f);
            }

            // En pinceles grandes, soltar entre 1 y 3 criaturas repartidas dentro del círculo (estilo WorldBox)
            int spawnAttempts = Mathf.Clamp(1 + radius / 4, 1, 3);
            bool anySpawned = false;

            for (int i = 0; i < spawnAttempts; i++)
            {
                float angle = NextFloat() * Mathf.PI * 2f;
                float dist = Mathf.Sqrt(NextFloat()) * radius;
                float sx = centerX + 0.5f + Mathf.Cos(angle) * dist;
                float sy = centerY + 0.5f + Mathf.Sin(angle) * dist;
                if (SpawnEntity(species, sx, sy))
                {
                    anySpawned = true;
                }
            }

            return anySpawned;
        }

        public void ApplyGodPower(int centerX, int centerY, int radius, GodPowerType power)
        {
            if (_grid == null || !_grid.InBounds(centerX, centerY))
            {
                return;
            }

            int r = Mathf.Max(2, radius);
            int rSq = r * r;
            int minX = Mathf.Max(0, centerX - r);
            int maxX = Mathf.Min(_grid.Width - 1, centerX + r);
            int minY = Mathf.Max(0, centerY - r);
            int maxY = Mathf.Min(_grid.Height - 1, centerY + r);

            switch (power)
            {
                case GodPowerType.Rain:
                    for (int y = minY; y <= maxY; y++)
                    {
                        int dy = y - centerY;
                        for (int x = minX; x <= maxX; x++)
                        {
                            int dx = x - centerX;
                            if (dx * dx + dy * dy > rSq) continue;
                            int idx = _grid.GetIndex(x, y);
                            if (_grid.GetProp(idx).IsLivingPlant())
                            {
                                _grid.AdvancePropStage(idx);
                            }
                        }
                    }

                    for (int i = 0; i < _entities.Count; i++)
                    {
                        WorldEntity e = _entities[i];
                        if (!e.IsAlive) continue;
                        if (DistanceSq(e.x, e.y, centerX + 0.5f, centerY + 0.5f) <= (r + 1f) * (r + 1f))
                        {
                            e.hp = Mathf.Min(e.maxHp, e.hp + 15f);
                        }
                    }

                    AddVisualEffect(centerX + 0.5f, centerY + 0.5f, r + 0.8f, 0.40f, new Color32(92, 186, 255, 165));
                    AudioManager.Instance?.PlayRain();
                    break;

                case GodPowerType.SeedRain:
                    _grid.ApplyPropCircleBrush(centerX, centerY, r, PropType.Tree);
                    _grid.ApplyPropCircleBrush(centerX + 1, centerY - 1, Mathf.Max(1, r - 1), PropType.BerryBush);
                    AddVisualEffect(centerX + 0.5f, centerY + 0.5f, r + 0.6f, 0.35f, new Color32(152, 234, 102, 150));
                    AudioManager.Instance?.PlaySpawn();
                    break;

                case GodPowerType.Lightning:
                    int boltR = Mathf.Max(3, r / 2 + 2);
                    ApplyBlast(centerX, centerY, boltR, damage: 80f, carveCrater: false);
                    AddVisualEffect(centerX + 0.5f, centerY + 0.5f, boltR + 1.2f, 0.32f, new Color32(255, 248, 152, 235));
                    AudioManager.Instance?.PlayLightning();
                    break;

                case GodPowerType.Meteor:
                    int meteorR = Mathf.Max(5, r + 2);
                    ApplyBlast(centerX, centerY, meteorR, damage: 160f, carveCrater: true);
                    AddVisualEffect(centerX + 0.5f, centerY + 0.5f, meteorR + 1.8f, 0.55f, new Color32(255, 124, 48, 235));
                    AudioManager.Instance?.PlayMeteor();
                    break;
            }
        }

        private void ApplyBlast(int cx, int cy, int radius, float damage, bool carveCrater)
        {
            int rSq = radius * radius;
            int innerWaterSq = Mathf.Max(2, (radius / 2) * (radius / 2));
            int minX = Mathf.Max(0, cx - radius);
            int maxX = Mathf.Min(_grid.Width - 1, cx + radius);
            int minY = Mathf.Max(0, cy - radius);
            int maxY = Mathf.Min(_grid.Height - 1, cy + radius);

            for (int y = minY; y <= maxY; y++)
            {
                int dy = y - cy;
                for (int x = minX; x <= maxX; x++)
                {
                    int dx = x - cx;
                    int dSq = dx * dx + dy * dy;
                    if (dSq > rSq) continue;

                    _grid.SetProp(x, y, PropType.None, 0);
                    _grid.SetBiome(x, y, BiomeType.None);
                    _grid.SetRoad(x, y, false);

                    if (carveCrater && dSq <= innerWaterSq)
                    {
                        _grid.SetTile(x, y, dSq <= innerWaterSq / 2 ? TileType.DeepWater : TileType.ShallowWater);
                    }
                    else if (carveCrater && _grid.GetTile(x, y) != TileType.DeepWater && _grid.GetTile(x, y) != TileType.ShallowWater)
                    {
                        _grid.SetTile(x, y, TileType.Dirt);
                    }
                }
            }

            float blastDistSq = (radius + 0.5f) * (radius + 0.5f);
            for (int i = _buildings.Count - 1; i >= 0; i--)
            {
                WorldBuilding b = _buildings[i];
                if (DistanceSq(b.tileX + 0.5f, b.tileY + 0.5f, cx + 0.5f, cy + 0.5f) <= blastDistSq)
                {
                    VillageData v = FindVillage(b.villageId);
                    if (v != null && b.IsHouse) v.needsRebuildHouse = true;
                    _buildings.RemoveAt(i);
                }
            }

            bool anyKilled = false;
            for (int i = _entities.Count - 1; i >= 0; i--)
            {
                WorldEntity e = _entities[i];
                if (DistanceSq(e.x, e.y, cx + 0.5f, cy + 0.5f) <= blastDistSq)
                {
                    DamageEntity(e, damage, null);
                    if (!e.IsAlive)
                    {
                        _entities.RemoveAt(i);
                        anyKilled = true;
                    }
                }
            }

            if (anyKilled) CleanupEmptyVillages();
            RecountStats();
        }

        private void AddVisualEffect(float x, float y, float radius, float duration, Color32 color)
        {
            _visualEffects.Add(new PowerVisualEffect
            {
                x = x,
                y = y,
                radius = radius,
                timeLeft = duration,
                duration = duration,
                color = color
            });
        }

        public bool TryPickInspectTarget(float worldX, float worldY, out WorldEntity entity, out VillageData village)
        {
            entity = null;
            village = null;

            float bestEntSq = 2.2f * 2.2f;
            for (int i = 0; i < _entities.Count; i++)
            {
                WorldEntity e = _entities[i];
                if (!e.IsAlive) continue;
                float dSq = DistanceSq(e.x, e.y, worldX, worldY);
                if (dSq < bestEntSq)
                {
                    bestEntSq = dSq;
                    entity = e;
                }
            }

            if (entity != null)
            {
                village = FindVillage(entity.villageId);
                return true;
            }

            // Si no se pinchó una persona/animal, buscar edificio o territorio de aldea
            float bestBldSq = 3.2f * 3.2f;
            for (int i = 0; i < _buildings.Count; i++)
            {
                WorldBuilding b = _buildings[i];
                float dSq = DistanceSq(b.tileX + 0.5f, b.tileY + 0.5f, worldX, worldY);
                if (dSq < bestBldSq)
                {
                    bestBldSq = dSq;
                    village = FindVillage(b.villageId);
                }
            }

            if (village != null) return true;

            float bestVilSq = float.MaxValue;
            for (int i = 0; i < _villages.Count; i++)
            {
                VillageData v = _villages[i];
                float dSq = DistanceSq(v.centerX + 0.5f, v.centerY + 0.5f, worldX, worldY);
                if (dSq <= v.territoryRadius * v.territoryRadius && dSq < bestVilSq)
                {
                    bestVilSq = dSq;
                    village = v;
                }
            }

            return village != null;
        }

        public void GetVillageSummary(
            int villageId,
            out int pop,
            out int housing,
            out int houses,
            out int stoneHouses,
            out int stables,
            out bool hasForge,
            out bool hasCastle)
        {
            pop = CountVillagePopulation(villageId);
            housing = 0;
            houses = 0;
            stoneHouses = 0;
            stables = 0;
            hasForge = false;
            hasCastle = false;

            for (int i = 0; i < _buildings.Count; i++)
            {
                WorldBuilding b = _buildings[i];
                if (b.villageId != villageId) continue;
                housing += b.HousingCapacity;
                if (!b.isComplete) continue;
                if (b.IsHouse)
                {
                    houses++;
                    if (b.upgradeTier > 0) stoneHouses++;
                }
                else if (b.IsStable) stables++;
                else if (b.type == BuildingType.Forge) hasForge = true;
                else if (b.type == BuildingType.Castle) hasCastle = true;
            }
        }

        private bool EraseEntitiesAndBuildingsInCircle(int centerX, int centerY, int radius)
        {
            float rSq = (radius + 0.5f) * (radius + 0.5f);
            float cx = centerX + 0.5f;
            float cy = centerY + 0.5f;
            bool removed = false;

            for (int i = _entities.Count - 1; i >= 0; i--)
            {
                float dx = _entities[i].x - cx;
                float dy = _entities[i].y - cy;
                if (dx * dx + dy * dy <= rSq)
                {
                    _entities.RemoveAt(i);
                    removed = true;
                }
            }

            for (int i = _buildings.Count - 1; i >= 0; i--)
            {
                float dx = (_buildings[i].tileX + 0.5f) - cx;
                float dy = (_buildings[i].tileY + 0.5f) - cy;
                if (dx * dx + dy * dy <= rSq)
                {
                    _buildings.RemoveAt(i);
                    removed = true;
                }
            }

            if (removed)
            {
                CleanupEmptyVillages();
                RecountStats();
            }

            return removed;
        }

        public void StepSimulation(float simDeltaTime)
        {
            if (_grid == null || simDeltaTime <= 0f)
            {
                return;
            }

            // Subdividir pasos grandes (ej. a x10) para mantener movimiento suave sin saltos
            const float maxStep = 0.08f;
            float remaining = Mathf.Min(simDeltaTime, 0.45f);
            while (remaining > 0.0001f)
            {
                float dt = Mathf.Min(remaining, maxStep);
                remaining -= dt;
                StepSubFrame(dt);
            }
        }

        private void StepSubFrame(float dt)
        {
            VisualTime += dt;

            for (int i = _visualEffects.Count - 1; i >= 0; i--)
            {
                PowerVisualEffect fx = _visualEffects[i];
                fx.timeLeft -= dt;
                if (fx.timeLeft <= 0f) _visualEffects.RemoveAt(i);
                else _visualEffects[i] = fx;
            }

            StepBuildingsIntegrity();
            StepVillages(dt);

            for (int i = 0; i < _entities.Count; i++)
            {
                WorldEntity e = _entities[i];
                if (!e.IsAlive) continue;

                UpdateVitalStats(e, dt);
                if (!e.IsAlive) continue;

                switch (e.species)
                {
                    case EntitySpecies.Human:
                        UpdateHumanAI(e, dt);
                        break;
                    case EntitySpecies.Chicken:
                        UpdateHerbivoreAI(e, dt, moveSpeed: 2.3f, fleeRadius: 6.5f, herdRadius: 8f);
                        break;
                    case EntitySpecies.Cow:
                        UpdateHerbivoreAI(e, dt, moveSpeed: 1.65f, fleeRadius: 5.5f, herdRadius: 12f);
                        break;
                    case EntitySpecies.Wolf:
                        UpdateWolfAI(e, dt);
                        break;
                }
            }

            // Limpiar entidades fallecidas
            bool anyDead = false;
            for (int i = _entities.Count - 1; i >= 0; i--)
            {
                if (!_entities[i].IsAlive)
                {
                    _entities.RemoveAt(i);
                    anyDead = true;
                }
            }

            if (anyDead)
            {
                CleanupEmptyVillages();
                RecountStats();
            }
        }

        private void UpdateVitalStats(WorldEntity e, float dt)
        {
            if (e.hurtFlashTimer > 0f) e.hurtFlashTimer = Mathf.Max(0f, e.hurtFlashTimer - dt);
            if (e.actionCooldown > 0f) e.actionCooldown = Mathf.Max(0f, e.actionCooldown - dt);

            // Envejecimiento (1 año cada ~15 segundos a velocidad x1)
            e.age += dt * 0.065f;
            if (e.age >= e.maxAge)
            {
                e.hp = 0f;
                return;
            }

            // Hambre progresiva
            float hungerDrain = e.species == EntitySpecies.Wolf ? 1.15f : 0.75f;
            e.hunger = Mathf.Max(0f, e.hunger - hungerDrain * dt);

            if (e.hunger <= 0f)
            {
                e.hp -= 2.5f * dt;
            }
            else if (e.hunger > 65f && e.hp < e.maxHp)
            {
                e.hp = Mathf.Min(e.maxHp, e.hp + 1.4f * dt);
            }

            // Si el jugador pintó agua profunda debajo, intentar salir o recibir daño
            int tx = Mathf.FloorToInt(e.x);
            int ty = Mathf.FloorToInt(e.y);
            if (!_grid.InBounds(tx, ty) || _grid.GetTile(tx, ty) == TileType.DeepWater)
            {
                e.hp -= 6f * dt;
            }
        }

        private void StepBuildingsIntegrity()
        {
            bool anyCollapsed = false;

            for (int i = _buildings.Count - 1; i >= 0; i--)
            {
                WorldBuilding b = _buildings[i];
                bool invalidTerrain = !_grid.InBounds(b.tileX, b.tileY) ||
                                      !_grid.GetTile(b.tileX, b.tileY).CanHoldBiome();
                if (!invalidTerrain)
                {
                    continue;
                }

                // El terreno debajo cambió (agua, arena o montaña): el edificio se derrumba
                _buildings.RemoveAt(i);
                anyCollapsed = true;

                if (b.IsStable)
                {
                    for (int e = 0; e < _entities.Count; e++)
                    {
                        if (_entities[e].homeBuildingId == b.id)
                        {
                            _entities[e].homeBuildingId = -1;
                        }
                    }
                }

                VillageData v = FindVillage(b.villageId);
                if (v != null)
                {
                    if (b.IsHouse)
                    {
                        v.needsRebuildHouse = true;
                        v.buildPlanCooldown = Mathf.Min(v.buildPlanCooldown, 0.8f);
                    }
                    else if (b.type == BuildingType.Campfire)
                    {
                        TryRelocateVillageCampfire(v);
                    }
                }
            }

            if (anyCollapsed)
            {
                RecountStats();
            }
        }

        private void TryRelocateVillageCampfire(VillageData v)
        {
            // Intentar recolocar la hoguera en un suelo válido cercano
            if (TryFindOrganicPlot(v, preferOuterRing: false, out int nx, out int ny))
            {
                v.centerX = nx;
                v.centerY = ny;
                _grid.SetProp(nx, ny, PropType.None, 0);
                _buildings.Add(new WorldBuilding
                {
                    id = _nextBuildingId++,
                    villageId = v.id,
                    type = BuildingType.Campfire,
                    tileX = nx,
                    tileY = ny,
                    buildProgress = 1f,
                    isComplete = true
                });
            }
        }

        private void StepVillages(float dt)
        {
            for (int vIdx = 0; vIdx < _villages.Count; vIdx++)
            {
                VillageData v = _villages[vIdx];
                if (v.reproCooldown > 0f) v.reproCooldown -= dt;
                if (v.buildPlanCooldown > 0f) v.buildPlanCooldown -= dt;
                if (v.raidCooldown > 0f) v.raidCooldown -= dt;
                if (v.expandCooldown > 0f) v.expandCooldown -= dt;
                if (v.upgradeCooldown > 0f) v.upgradeCooldown -= dt;

                int pop = 0;
                int adults = 0;
                int armedAdults = 0;
                for (int i = 0; i < _entities.Count; i++)
                {
                    WorldEntity e = _entities[i];
                    if (e.IsAlive && e.species == EntitySpecies.Human && e.villageId == v.id)
                    {
                        pop++;
                        if (e.IsAdult)
                        {
                            adults++;
                            if (e.hasCopperWeapon || e.hasCopperArmor || e.hasIronWeapon || e.hasIronArmor) armedAdults++;
                        }
                    }
                }

                if (pop == 0)
                {
                    continue;
                }

                int housing = 0;
                int smallHuts = 0;
                int mediumHuts = 0;
                int largeHuts = 0;
                int completedHouses = 0;
                int cowStables = 0;
                int chickenCoops = 0;
                int forges = 0;
                int castles = 0;
                int activeConstructions = 0;

                for (int i = 0; i < _buildings.Count; i++)
                {
                    WorldBuilding b = _buildings[i];
                    if (b.villageId != v.id) continue;
                    housing += b.HousingCapacity;

                    if (!b.isComplete) activeConstructions++;
                    if (b.IsHouse && b.isComplete) completedHouses++;

                    switch (b.type)
                    {
                        case BuildingType.SmallHut: smallHuts++; break;
                        case BuildingType.MediumHut: mediumHuts++; break;
                        case BuildingType.LargeHut: largeHuts++; break;
                        case BuildingType.CowStable: cowStables++; break;
                        case BuildingType.ChickenCoop: chickenCoops++; break;
                        case BuildingType.Forge: forges++; break;
                        case BuildingType.Castle: castles++; break;
                    }

                    if (b.isComplete && b.IsStable)
                    {
                        StepStableProduction(b, v, dt);
                    }
                    else if (b.isComplete && b.type == BuildingType.Forge)
                    {
                        StepForgeCrafting(b, v, dt);
                    }
                    else if (b.isComplete && b.type == BuildingType.Castle)
                    {
                        StepCastleArmory(b, v, dt);
                    }
                }

                int totalHouses = smallHuts + mediumHuts + largeHuts;

                // 0. Mejorar casas existentes a Piedra y Tejado de Madera cuando la aldea supera 10 casas
                if (completedHouses > 10 &&
                    v.upgradeCooldown <= 0f &&
                    v.stone >= UpgradeHouseStoneCost &&
                    v.iron >= UpgradeHouseIronCost)
                {
                    for (int i = 0; i < _buildings.Count; i++)
                    {
                        WorldBuilding b = _buildings[i];
                        if (b.villageId == v.id && b.IsHouse && b.isComplete && b.upgradeTier == 0)
                        {
                            v.stone -= UpgradeHouseStoneCost;
                            v.iron -= UpgradeHouseIronCost;
                            b.upgradeTier = 1;
                            v.upgradeCooldown = 4.5f;
                            RecountStats();
                            break;
                        }
                    }
                }

                // 1. Planificación urbana orgánica: casas (P/M/G), establos, forja y castillo
                int maxBuildings = Mathf.Clamp(14 + (v.territoryRadius - 12), 14, 30);
                if (v.buildPlanCooldown <= 0f &&
                    activeConstructions < 2 &&
                    (totalHouses + cowStables + chickenCoops + forges + castles) < maxBuildings)
                {
                    if (TryChooseNextVillageBuilding(
                        v, pop, housing, smallHuts, mediumHuts, largeHuts, cowStables, chickenCoops, forges, castles,
                        out BuildingType nextType, out int woodCost, out int stoneCost, out int ironCost))
                    {
                        bool preferOuterRing = nextType == BuildingType.CowStable || nextType == BuildingType.ChickenCoop;
                        if (TryFindOrganicPlot(v, preferOuterRing, out int plotX, out int plotY))
                        {
                            v.wood -= woodCost;
                            v.stone -= stoneCost;
                            v.iron -= ironCost;
                            if (nextType == BuildingType.SmallHut || nextType == BuildingType.MediumHut || nextType == BuildingType.LargeHut)
                            {
                                v.needsRebuildHouse = false;
                            }

                            _grid.SetProp(plotX, plotY, PropType.None, 0);
                            _buildings.Add(new WorldBuilding
                            {
                                id = _nextBuildingId++,
                                villageId = v.id,
                                type = nextType,
                                tileX = plotX,
                                tileY = plotY,
                                buildProgress = 0f,
                                isComplete = false
                            });

                            LayVillageRoad(v.centerX, v.centerY, plotX, plotY);

                            v.buildPlanCooldown = 3.5f;
                            RecountStats();
                        }
                        else
                        {
                            v.buildPlanCooldown = 5.0f;
                        }
                    }
                }

                // 2. Expansión territorial: enviar colonos para fundar nuevas subaldeas del mismo reino
                if (_villages.Count < MaxVillages &&
                    v.expandCooldown <= 0f &&
                    totalHouses >= 4 &&
                    adults >= 5 &&
                    v.food >= 6 &&
                    v.wood >= 4)
                {
                    if (TryLaunchSubVillageExpedition(v))
                    {
                        v.expandCooldown = 36f + NextFloat() * 14f;
                    }
                    else
                    {
                        v.expandCooldown = 14f;
                    }
                }

                // 3. Guerras / incursiones entre aldeas de DISTINTO reino cuando hay soldados con cobre
                if (_villages.Count >= 2 && v.raidCooldown <= 0f && armedAdults >= 2 && adults >= 4)
                {
                    VillageData rival = FindNearestRivalVillage(v);
                    if (rival != null)
                    {
                        LaunchVillageRaid(v, rival);
                        v.raidCooldown = 26f + NextFloat() * 10f;
                    }
                }

                // 3. Crecimiento poblacional estilo WorldBox
                if (v.reproCooldown <= 0f &&
                    adults >= 1 &&
                    pop < housing &&
                    v.food >= 4 &&
                    HumanCount < MaxHumans)
                {
                    v.food -= 2;
                    v.reproCooldown = adults >= 2 ? 7.5f : 11.5f;

                    float spawnX = v.centerX + 0.5f;
                    float spawnY = v.centerY + 0.5f;
                    for (int i = 0; i < _buildings.Count; i++)
                    {
                        WorldBuilding b = _buildings[i];
                        if (b.villageId == v.id && b.IsHouse && b.isComplete)
                        {
                            spawnX = b.tileX + 0.5f;
                            spawnY = b.tileY + 0.5f;
                            break;
                        }
                    }

                    SpawnEntity(EntitySpecies.Human, spawnX, spawnY, forcedVillageId: v.id, forcedAge: 2f);
                }
            }
        }

        private void StepForgeCrafting(WorldBuilding forge, VillageData village, float dt)
        {
            if (village.copper < CopperGearCost)
            {
                return;
            }

            forge.productionTimer -= dt;
            if (forge.productionTimer > 0f)
            {
                return;
            }

            // Buscar un adulto de la aldea que necesite arma o armadura de cobre
            WorldEntity candidate = null;
            for (int i = 0; i < _entities.Count; i++)
            {
                WorldEntity e = _entities[i];
                if (!e.IsAlive || e.species != EntitySpecies.Human || e.villageId != village.id || !e.IsAdult)
                {
                    continue;
                }

                if (!e.hasCopperWeapon)
                {
                    candidate = e;
                    break;
                }
                if (!e.hasCopperArmor && candidate == null)
                {
                    candidate = e;
                }
            }

            if (candidate == null)
            {
                forge.productionTimer = 6f;
                return;
            }

            village.copper -= CopperGearCost;
            if (!candidate.hasCopperWeapon)
            {
                candidate.hasCopperWeapon = true;
            }
            else if (!candidate.hasCopperArmor)
            {
                candidate.hasCopperArmor = true;
                candidate.maxHp = 165f;
                candidate.hp = Mathf.Min(candidate.maxHp, candidate.hp + 65f);
            }

            forge.productionTimer = 7.5f;
        }

        private void StepCastleArmory(WorldBuilding castle, VillageData village, float dt)
        {
            if (village.iron < IronGearCost)
            {
                return;
            }

            castle.productionTimer -= dt;
            if (castle.productionTimer > 0f)
            {
                return;
            }

            // En el Castillo arman a los guerreros con armas y armaduras de hierro
            WorldEntity candidate = null;
            for (int i = 0; i < _entities.Count; i++)
            {
                WorldEntity e = _entities[i];
                if (!e.IsAlive || e.species != EntitySpecies.Human || e.villageId != village.id || !e.IsAdult)
                {
                    continue;
                }

                if (!e.hasIronWeapon)
                {
                    candidate = e;
                    break;
                }
                if (!e.hasIronArmor && candidate == null)
                {
                    candidate = e;
                }
            }

            if (candidate == null)
            {
                castle.productionTimer = 6f;
                return;
            }

            village.iron -= IronGearCost;
            if (!candidate.hasIronWeapon)
            {
                candidate.hasIronWeapon = true;
            }
            else if (!candidate.hasIronArmor)
            {
                candidate.hasIronArmor = true;
                candidate.maxHp = 230f;
                candidate.hp = Mathf.Min(candidate.maxHp, candidate.hp + 80f);
            }

            castle.productionTimer = 7.0f;
        }

        private void LaunchVillageRaid(VillageData attacker, VillageData rival)
        {
            int sent = 0;
            for (int i = 0; i < _entities.Count && sent < 3; i++)
            {
                WorldEntity e = _entities[i];
                if (!e.IsAlive || e.species != EntitySpecies.Human || e.villageId != attacker.id || !e.IsAdult)
                {
                    continue;
                }

                if ((e.hasCopperWeapon || e.hasCopperArmor || e.hasIronWeapon || e.hasIronArmor) &&
                    e.hp > e.maxHp * 0.6f && e.task != EntityTask.DefendVillage)
                {
                    e.task = EntityTask.RaidVillage;
                    e.targetTileX = rival.centerX;
                    e.targetTileY = rival.centerY;
                    e.targetEntityId = -1;
                    e.taskTimer = 35f;
                    sent++;
                }
            }
        }

        private bool TryLaunchSubVillageExpedition(VillageData parent)
        {
            if (!TryFindSubVillageSite(parent, out int siteX, out int siteY))
            {
                return false;
            }

            List<WorldEntity> settlers = new List<WorldEntity>(2);
            for (int i = 0; i < _entities.Count && settlers.Count < 2; i++)
            {
                WorldEntity e = _entities[i];
                if (!e.IsAlive || e.species != EntitySpecies.Human || e.villageId != parent.id || !e.IsAdult)
                {
                    continue;
                }

                if (e.task != EntityTask.DefendVillage &&
                    e.task != EntityTask.RaidVillage &&
                    e.task != EntityTask.FoundSubVillage &&
                    e.carriedAmount == 0)
                {
                    settlers.Add(e);
                }
            }

            if (settlers.Count < 2)
            {
                return false;
            }

            parent.wood -= 3;
            parent.food -= 4;

            for (int i = 0; i < settlers.Count; i++)
            {
                WorldEntity s = settlers[i];
                s.task = EntityTask.FoundSubVillage;
                s.targetTileX = siteX;
                s.targetTileY = siteY;
                s.targetEntityId = -1;
                s.taskTimer = 55f;
            }

            return true;
        }

        private bool TryFindSubVillageSite(VillageData parent, out int bestX, out int bestY)
        {
            bestX = -1;
            bestY = -1;
            float bestScore = -1f;

            for (int attempt = 0; attempt < 56; attempt++)
            {
                float ang = NextFloat() * Mathf.PI * 2f;
                float dist = 27f + NextFloat() * 28f;
                int tx = parent.centerX + Mathf.RoundToInt(Mathf.Cos(ang) * dist);
                int ty = parent.centerY + Mathf.RoundToInt(Mathf.Sin(ang) * dist);

                if (tx < 6 || ty < 6 || tx >= _grid.Width - 6 || ty >= _grid.Height - 6) continue;
                if (!_grid.GetTile(tx, ty).CanHoldBiome()) continue;
                if (IsTooCloseToAnyVillage(tx, ty, VillageMinDistance)) continue;
                if (!HasWalkableCorridor(parent.centerX, parent.centerY, tx, ty)) continue;

                int landScore = CountFertileLandAndResources(tx, ty, out int resourceScore);
                if (landScore < 26) continue;

                // Priorizar zonas fértiles con árboles/arbustos/rocas frescas cerca
                float score = landScore + resourceScore * 3.5f - dist * 0.25f;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestX = tx;
                    bestY = ty;
                }
            }

            return bestX >= 0;
        }

        private bool IsTooCloseToAnyVillage(int tx, int ty, int minDist)
        {
            int minSq = minDist * minDist;
            for (int i = 0; i < _villages.Count; i++)
            {
                int dx = _villages[i].centerX - tx;
                int dy = _villages[i].centerY - ty;
                if (dx * dx + dy * dy < minSq) return true;
            }
            return false;
        }

        private bool HasWalkableCorridor(int x0, int y0, int x1, int y1)
        {
            int steps = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0));
            if (steps <= 1) return true;
            for (int s = 1; s < steps; s += 2)
            {
                float t = s / (float)steps;
                int x = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t));
                int y = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
                if (!_grid.InBounds(x, y)) return false;
                if (_grid.GetTile(x, y) == TileType.DeepWater) return false;
            }
            return true;
        }

        private int CountFertileLandAndResources(int cx, int cy, out int resourceCount)
        {
            int land = 0;
            resourceCount = 0;
            for (int dy = -5; dy <= 5; dy++)
            {
                for (int dx = -5; dx <= 5; dx++)
                {
                    int x = cx + dx;
                    int y = cy + dy;
                    if (!_grid.InBounds(x, y)) continue;
                    if (_grid.GetTile(x, y).CanHoldBiome()) land++;
                    if (_grid.GetProp(x, y) != PropType.None) resourceCount++;
                }
            }
            return land;
        }

        private VillageData FindNearestRivalVillage(VillageData self)
        {
            VillageData best = null;
            float bestDistSq = float.MaxValue;
            for (int i = 0; i < _villages.Count; i++)
            {
                VillageData v = _villages[i];
                if (v.id == self.id || v.kingdomId == self.kingdomId || CountVillagePopulation(v.id) == 0) continue;
                float dSq = DistanceSq(self.centerX, self.centerY, v.centerX, v.centerY);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = v;
                }
            }
            return best;
        }

        private bool AreSameKingdom(int villageIdA, int villageIdB)
        {
            if (villageIdA == villageIdB) return true;
            VillageData a = FindVillage(villageIdA);
            VillageData b = FindVillage(villageIdB);
            return a != null && b != null && a.kingdomId == b.kingdomId;
        }

        private bool TryChooseNextVillageBuilding(
            VillageData v,
            int pop,
            int housing,
            int smallHuts,
            int mediumHuts,
            int largeHuts,
            int cowStables,
            int chickenCoops,
            int forges,
            int castles,
            out BuildingType chosenType,
            out int woodCost,
            out int stoneCost,
            out int ironCost)
        {
            stoneCost = 0;
            ironCost = 0;
            int totalHouses = smallHuts + mediumHuts + largeHuts;

            // 0) Si se destruyó una casa por cambio de terreno, reconstruir prioritariamente
            if (v.needsRebuildHouse && v.wood >= SmallHutWoodCost)
            {
                chosenType = totalHouses >= 2 && v.wood >= MediumHutWoodCost ? BuildingType.MediumHut : BuildingType.SmallHut;
                woodCost = chosenType == BuildingType.MediumHut ? MediumHutWoodCost : SmallHutWoodCost;
                return true;
            }

            // 1) Primera cabaña pequeña de inicio
            if (totalHouses == 0)
            {
                if (v.wood >= SmallHutWoodCost)
                {
                    chosenType = BuildingType.SmallHut;
                    woodCost = SmallHutWoodCost;
                    return true;
                }
                chosenType = BuildingType.SmallHut;
                woodCost = 0;
                return false;
            }

            // 2) Forja de piedra en cuanto tengan suficiente piedra y al menos 1 casa
            if (forges == 0 && totalHouses >= 1 && v.stone >= ForgeStoneCost && v.wood >= ForgeWoodCost)
            {
                chosenType = BuildingType.Forge;
                woodCost = ForgeWoodCost;
                stoneCost = ForgeStoneCost;
                return true;
            }

            // 2b) Castillo en cuanto tengan piedra, hierro y al menos 4 casas
            if (castles == 0 && totalHouses >= 4 && v.stone >= CastleStoneCost && v.iron >= CastleIronCost && v.wood >= CastleWoodCost)
            {
                chosenType = BuildingType.Castle;
                woodCost = CastleWoodCost;
                stoneCost = CastleStoneCost;
                ironCost = CastleIronCost;
                return true;
            }

            // 3) Primer establo de gallinas tras la primera casa
            if (totalHouses >= 1 && chickenCoops == 0)
            {
                if (v.wood >= ChickenCoopWoodCost)
                {
                    chosenType = BuildingType.ChickenCoop;
                    woodCost = ChickenCoopWoodCost;
                    return true;
                }
                chosenType = BuildingType.ChickenCoop;
                woodCost = 0;
                return false;
            }

            // 4) Primer establo de vacas en cuanto la aldea tiene al menos 2 casas
            if (totalHouses >= 2 && cowStables == 0)
            {
                if (v.wood >= CowStableWoodCost)
                {
                    chosenType = BuildingType.CowStable;
                    woodCost = CowStableWoodCost;
                    return true;
                }
                chosenType = BuildingType.CowStable;
                woodCost = 0;
                return false;
            }

            // 5) Casas según necesidad de vivienda (variantes Pequeña, Mediana y Grande)
            bool needsHousing = housing <= pop + 4 || totalHouses < 12;
            if (needsHousing)
            {
                if (totalHouses >= 3 && largeHuts < mediumHuts)
                {
                    if (v.wood >= LargeHutWoodCost)
                    {
                        chosenType = BuildingType.LargeHut;
                        woodCost = LargeHutWoodCost;
                        return true;
                    }
                    chosenType = BuildingType.LargeHut;
                    woodCost = 0;
                    return false;
                }

                if (totalHouses >= 1 && mediumHuts <= smallHuts)
                {
                    if (v.wood >= MediumHutWoodCost)
                    {
                        chosenType = BuildingType.MediumHut;
                        woodCost = MediumHutWoodCost;
                        return true;
                    }
                    chosenType = BuildingType.MediumHut;
                    woodCost = 0;
                    return false;
                }

                if (v.wood >= SmallHutWoodCost)
                {
                    chosenType = BuildingType.SmallHut;
                    woodCost = SmallHutWoodCost;
                    return true;
                }
            }

            // 6) Segundo establo para aldeas grandes
            if (totalHouses >= 5 && chickenCoops < 2 && v.wood >= ChickenCoopWoodCost)
            {
                chosenType = BuildingType.ChickenCoop;
                woodCost = ChickenCoopWoodCost;
                return true;
            }

            if (totalHouses >= 6 && cowStables < 2 && v.wood >= CowStableWoodCost)
            {
                chosenType = BuildingType.CowStable;
                woodCost = CowStableWoodCost;
                return true;
            }

            chosenType = BuildingType.SmallHut;
            woodCost = 0;
            return false;
        }

        private void StepStableProduction(WorldBuilding stable, VillageData village, float dt)
        {
            EntitySpecies livestockSpecies = stable.type == BuildingType.CowStable
                ? EntitySpecies.Cow
                : EntitySpecies.Chicken;

            int desiredAnimals = stable.type == BuildingType.CowStable ? 2 : 3;
            int currentAnimals = CountAnimalsInStable(stable.id);

            stable.productionTimer -= dt;
            if (stable.productionTimer > 0f)
            {
                return;
            }

            if (currentAnimals < desiredAnimals)
            {
                float sx = stable.tileX + 0.5f + (NextFloat() - 0.5f) * 1.8f;
                float sy = stable.tileY - 0.6f + (NextFloat() - 0.5f) * 1.2f;
                SpawnEntity(livestockSpecies, sx, sy, forcedVillageId: village.id, homeBuildingId: stable.id);
                stable.productionTimer = 7.5f;
                return;
            }

            // Los establos producen leche/huevos sostenibles para alimentar la aldea
            village.food += stable.type == BuildingType.CowStable ? 3 : 2;
            stable.productionTimer = stable.type == BuildingType.CowStable ? 18f : 15f;
        }

        private int CountAnimalsInStable(int buildingId)
        {
            int count = 0;
            for (int i = 0; i < _entities.Count; i++)
            {
                if (_entities[i].IsAlive && _entities[i].homeBuildingId == buildingId)
                {
                    count++;
                }
            }
            return count;
        }

        private void UpdateHumanAI(WorldEntity h, float dt)
        {
            VillageData village = FindVillage(h.villageId);
            if (village == null)
            {
                AssignOrFoundVillage(h);
                village = FindVillage(h.villageId);
                if (village == null)
                {
                    DoWander(h, dt, 2.2f, h.x, h.y, 6f);
                    return;
                }
            }

            // 1. Comer del almacén de la aldea si tiene hambre
            if (h.hunger < 32f && village.food > 0)
            {
                village.food--;
                h.hunger = 100f;
            }

            if (h.decisionCooldown > 0f)
            {
                h.decisionCooldown = Mathf.Max(0f, h.decisionCooldown - dt);
            }

            // 2. Defensa de la aldea ante lobos o enemigos de otra aldea (solo adultos)
            if (h.IsAdult)
            {
                WorldEntity threat = FindNearestHostileForHuman(h, village, 11.5f);
                if (threat != null)
                {
                    h.task = EntityTask.DefendVillage;
                    h.targetEntityId = threat.id;
                    if (MoveTowards(h, threat.x, threat.y, 3.0f, dt, stopDist: 1.15f))
                    {
                        if (h.actionCooldown <= 0f)
                        {
                            DamageEntity(threat, GetHumanAttackDamage(h), h);
                            h.actionCooldown = 0.85f;
                        }
                    }
                    return;
                }
            }

            // 3. Niños juegan cerca de la hoguera y las casas
            if (!h.IsAdult)
            {
                DoWander(h, dt, 1.9f, village.centerX + 0.5f, village.centerY + 0.5f, 6.5f);
                return;
            }

            // 4. Expedición de colonos para fundar una subaldea del mismo reino
            if (h.task == EntityTask.FoundSubVillage)
            {
                if (ExecuteFoundSubVillageTask(h, village, dt)) return;
            }

            // 5. Incursión guerrera contra otra aldea rival
            if (h.task == EntityTask.RaidVillage)
            {
                if (ExecuteRaidTask(h, dt)) return;
            }

            // 5. Entregar recursos cargados en la hoguera de la aldea
            if (h.carriedAmount > 0 && h.carriedResource != ResourceKind.None)
            {
                h.task = EntityTask.DeliverResource;
                if (MoveTowards(h, village.centerX + 0.5f, village.centerY + 0.5f, 2.5f, dt, stopDist: 1.4f))
                {
                    DepositResource(village, h.carriedResource, h.carriedAmount);
                    h.carriedResource = ResourceKind.None;
                    h.carriedAmount = 0;

                    // Tras entregar, descansar o deambular un momento de forma independiente
                    if (NextFloat() < 0.32f)
                    {
                        h.task = EntityTask.Rest;
                        h.taskTimer = 1.8f + NextFloat() * 2.8f;
                    }
                    else
                    {
                        h.task = EntityTask.Idle;
                        h.decisionCooldown = 0.4f + NextFloat() * 1.4f;
                    }
                }
                return;
            }

            // 6. Descanso tranquilo independiente
            if (h.task == EntityTask.Rest)
            {
                h.vx = 0f;
                h.vy = 0f;
                h.taskTimer -= dt;
                if (h.taskTimer <= 0f)
                {
                    h.task = EntityTask.Idle;
                    h.decisionCooldown = 0.2f + NextFloat() * 0.8f;
                }
                return;
            }

            // 7. Ejecutar tarea activa si sigue siendo válida
            switch (h.task)
            {
                case EntityTask.BuildHut:
                    if (ExecuteBuildHutTask(h, village, dt)) return;
                    break;

                case EntityTask.GatherFood:
                    if (ExecuteGatherFoodTask(h, dt)) return;
                    break;

                case EntityTask.ChopWood:
                    if (ExecuteChopWoodTask(h, dt)) return;
                    break;

                case EntityTask.MineMineral:
                    if (ExecuteMineMineralTask(h, dt)) return;
                    break;

                case EntityTask.Hunt:
                    if (ExecuteHumanHuntTask(h, dt)) return;
                    break;
            }

            // 8. Elegir nueva tarea de forma escalonada (cada aldeano decide a su propio ritmo)
            if (h.decisionCooldown <= 0f)
            {
                ChooseNextHumanTask(h, village);
                h.decisionCooldown = 0.7f + NextFloat() * 1.6f;
            }

            if (h.task == EntityTask.Wander || h.task == EntityTask.Idle)
            {
                DoWander(h, dt, 2.05f, village.centerX + 0.5f, village.centerY + 0.5f, village.territoryRadius * 0.9f);
            }
        }

        private bool ExecuteFoundSubVillageTask(WorldEntity h, VillageData parentVillage, float dt)
        {
            h.taskTimer -= dt;
            if (h.taskTimer <= 0f || !_grid.InBounds(h.targetTileX, h.targetTileY))
            {
                h.task = EntityTask.Idle;
                return false;
            }

            if (MoveTowards(h, h.targetTileX + 0.5f, h.targetTileY + 0.5f, 2.75f, dt, stopDist: 2.2f))
            {
                // Si otro colono de nuestro reino acaba de fundar la subaldea justo aquí, unirse a ella
                for (int i = 0; i < _villages.Count; i++)
                {
                    VillageData existing = _villages[i];
                    if (existing.kingdomId == parentVillage.kingdomId &&
                        existing.id != parentVillage.id &&
                        DistanceSq(h.x, h.y, existing.centerX + 0.5f, existing.centerY + 0.5f) <= 16f * 16f)
                    {
                        h.villageId = existing.id;
                        h.task = EntityTask.Idle;
                        return false;
                    }
                }

                // Fundar la nueva subaldea heredando el reino y el color de estandarte
                if (_villages.Count < MaxVillages &&
                    _grid.GetTile(h.targetTileX, h.targetTileY).CanHoldBiome() &&
                    !IsTooCloseToAnyVillage(h.targetTileX, h.targetTileY, 18))
                {
                    VillageData subVillage = CreateVillageAt(
                        h.targetTileX,
                        h.targetTileY,
                        inheritedKingdomId: parentVillage.kingdomId,
                        inheritedColor: parentVillage.bannerColor,
                        startWood: 4,
                        startFood: 6);

                    h.villageId = subVillage.id;
                    RecountStats();
                }

                h.task = EntityTask.Idle;
                return false;
            }

            return true;
        }

        private bool ExecuteRaidTask(WorldEntity h, float dt)
        {
            h.taskTimer -= dt;
            if (h.taskTimer <= 0f || h.hp < h.maxHp * 0.35f)
            {
                h.task = EntityTask.Idle;
                return false;
            }

            // Buscar cualquier enemigo humano de otra aldea cercano durante la incursión
            WorldEntity enemy = FindNearestEnemyHuman(h, 14f);
            if (enemy != null)
            {
                if (MoveTowards(h, enemy.x, enemy.y, 3.05f, dt, stopDist: 1.15f))
                {
                    if (h.actionCooldown <= 0f)
                    {
                        DamageEntity(enemy, GetHumanAttackDamage(h), h);
                        h.actionCooldown = 0.85f;
                    }
                }
                return true;
            }

            if (_grid.InBounds(h.targetTileX, h.targetTileY))
            {
                if (MoveTowards(h, h.targetTileX + 0.5f, h.targetTileY + 0.5f, 2.85f, dt, stopDist: 2.0f))
                {
                    h.task = EntityTask.Idle;
                    return false;
                }
                return true;
            }

            h.task = EntityTask.Idle;
            return false;
        }

        private void ChooseNextHumanTask(WorldEntity h, VillageData v)
        {
            // Pequeña probabilidad de descansar o pasear tranquilamente (vida orgánica, no hormigas)
            float moodRoll = NextFloat();
            if (moodRoll < 0.14f)
            {
                h.task = EntityTask.Rest;
                h.taskTimer = 1.6f + NextFloat() * 2.5f;
                return;
            }
            if (moodRoll < 0.24f)
            {
                h.task = EntityTask.Wander;
                h.taskTimer = 2.0f + NextFloat() * 2.5f;
                return;
            }

            int hx = Mathf.FloorToInt(h.x);
            int hy = Mathf.FloorToInt(h.y);
            int pop = CountVillagePopulation(v.id);
            int searchR = v.territoryRadius + 12;
            bool hasForge = VillageHasBuilding(v.id, BuildingType.Forge);

            // Prioridad A: Construir obras pendientes (como máximo 2 constructores a la vez)
            WorldBuilding pendingHut = FindPendingHut(v.id);
            if (pendingHut != null && CountBuildersForBuilding(pendingHut.id, h.id) < 2)
            {
                h.task = EntityTask.BuildHut;
                h.targetBuildingId = pendingHut.id;
                return;
            }

            // Prioridad B: Comida (si la aldea necesita comida o el aldeano tiene hambre)
            bool needFood = v.food < pop * 2 + 4 || h.hunger < 50f;
            if (needFood)
            {
                if (FindUnclaimedProp(hx, hy, v.centerX, v.centerY, searchR, PropType.BerryBush, minStage: 2, h.id, out int bx, out int by))
                {
                    h.task = EntityTask.GatherFood;
                    h.targetTileX = bx;
                    h.targetTileY = by;
                    h.taskTimer = 0.8f;
                    return;
                }

                WorldEntity prey = FindNearestEntity(h.x, h.y, searchR, EntitySpecies.Chicken, EntitySpecies.Cow, ignoreDomestic: true);
                if (prey != null)
                {
                    h.task = EntityTask.Hunt;
                    h.targetEntityId = prey.id;
                    return;
                }
            }

            // Prioridad C: Minar piedra (Forja/Castillo/Casas de piedra), cobre o hierro
            bool hasCastle = VillageHasBuilding(v.id, BuildingType.Castle);
            bool wantStone = (!hasForge && v.stone < ForgeStoneCost) || (!hasCastle && v.stone < CastleStoneCost) || v.stone < 8;
            bool wantIron = (!hasCastle && v.iron < CastleIronCost) || (hasCastle && v.iron < 10) || v.iron < 4;
            bool wantCopper = hasForge && v.copper < 10;

            if ((wantStone || wantIron || wantCopper) && (h.preferredRole == 2 || NextFloat() < 0.55f))
            {
                PropType preferredRock = wantIron && NextFloat() < 0.45f
                    ? PropType.IronRock
                    : (wantStone ? PropType.Rock : (wantCopper ? PropType.CopperRock : PropType.IronRock));
                if (FindUnclaimedMineralRock(hx, hy, v.centerX, v.centerY, searchR, preferredRock, h.id, out int rx, out int ry))
                {
                    h.task = EntityTask.MineMineral;
                    h.targetTileX = rx;
                    h.targetTileY = ry;
                    h.taskTimer = 1.45f;
                    return;
                }
            }

            // Prioridad D: Talar madera para casas, establos y forja (sin repetir el mismo árbol que otro aldeano)
            if (v.wood < 18 || h.preferredRole == 1)
            {
                if (FindUnclaimedProp(hx, hy, v.centerX, v.centerY, searchR, PropType.Tree, minStage: 1, h.id, out int tx, out int ty))
                {
                    h.task = EntityTask.ChopWood;
                    h.targetTileX = tx;
                    h.targetTileY = ty;
                    h.taskTimer = 1.25f;
                    return;
                }
            }

            // Prioridad E: Minar cualquier mineral libre cercano
            if (FindUnclaimedMineralRock(hx, hy, v.centerX, v.centerY, searchR, PropType.None, h.id, out int mrx, out int mry))
            {
                h.task = EntityTask.MineMineral;
                h.targetTileX = mrx;
                h.targetTileY = mry;
                h.taskTimer = 1.45f;
                return;
            }

            // Prioridad F: Recolectar frutos libres si quedan cerca
            if (FindUnclaimedProp(hx, hy, v.centerX, v.centerY, searchR, PropType.BerryBush, minStage: 2, h.id, out int fbx, out int fby))
            {
                h.task = EntityTask.GatherFood;
                h.targetTileX = fbx;
                h.targetTileY = fby;
                h.taskTimer = 0.8f;
                return;
            }

            h.task = EntityTask.Wander;
            h.taskTimer = 2.0f + NextFloat() * 2.5f;
        }

        private static float GetHumanAttackDamage(WorldEntity h)
        {
            if (h.hasIronWeapon) return 38f;
            if (h.hasCopperWeapon) return 24f;
            return 10f;
        }

        private bool ExecuteBuildHutTask(WorldEntity h, VillageData v, float dt)
        {
            WorldBuilding b = FindBuilding(h.targetBuildingId);
            if (b == null || b.isComplete)
            {
                h.task = EntityTask.Idle;
                return false;
            }

            if (MoveTowards(h, b.tileX + 0.5f, b.tileY + 0.5f, 2.55f, dt, stopDist: 1.35f))
            {
                h.animPhase += dt * 10f;
                float buildSpeed = b.type == BuildingType.LargeHut ? 0.20f : (b.type == BuildingType.MediumHut ? 0.25f : 0.30f);
                b.buildProgress += dt * buildSpeed;
                if (b.buildProgress >= 1f)
                {
                    b.buildProgress = 1f;
                    b.isComplete = true;
                    v.territoryRadius = Mathf.Min(26, v.territoryRadius + 1);

                    // Al terminar un establo, poblarlo de inmediato con sus primeros animales
                    if (b.IsStable)
                    {
                        EntitySpecies sp = b.type == BuildingType.CowStable ? EntitySpecies.Cow : EntitySpecies.Chicken;
                        for (int k = 0; k < 2; k++)
                        {
                            SpawnEntity(sp, b.tileX + 0.5f + (k - 0.5f) * 0.9f, b.tileY - 0.5f, forcedVillageId: v.id, homeBuildingId: b.id);
                        }
                        b.productionTimer = 14f;
                    }

                    h.task = EntityTask.Idle;
                    RecountStats();
                }
            }

            return true;
        }

        private bool ExecuteGatherFoodTask(WorldEntity h, float dt)
        {
            if (!_grid.InBounds(h.targetTileX, h.targetTileY) ||
                _grid.GetProp(h.targetTileX, h.targetTileY) != PropType.BerryBush ||
                _grid.GetPropStage(h.targetTileX, h.targetTileY) < 2)
            {
                h.task = EntityTask.Idle;
                return false;
            }

            if (MoveTowards(h, h.targetTileX + 0.5f, h.targetTileY + 0.5f, 2.5f, dt, stopDist: 1.15f))
            {
                h.taskTimer -= dt;
                h.animPhase += dt * 8f;
                if (h.taskTimer <= 0f)
                {
                    // Recurso finito: al recolectar el arbusto desaparece
                    _grid.SetProp(h.targetTileX, h.targetTileY, PropType.None, 0);
                    h.carriedResource = ResourceKind.Fruit;
                    h.carriedAmount = 4;
                    h.hunger = Mathf.Min(100f, h.hunger + 20f);
                    h.task = EntityTask.DeliverResource;
                }
            }

            return true;
        }

        private bool ExecuteChopWoodTask(WorldEntity h, float dt)
        {
            if (!_grid.InBounds(h.targetTileX, h.targetTileY) ||
                _grid.GetProp(h.targetTileX, h.targetTileY) != PropType.Tree)
            {
                h.task = EntityTask.Idle;
                return false;
            }

            if (MoveTowards(h, h.targetTileX + 0.5f, h.targetTileY + 0.5f, 2.45f, dt, stopDist: 1.2f))
            {
                h.taskTimer -= dt;
                h.animPhase += dt * 11f;
                if (h.taskTimer <= 0f)
                {
                    byte stage = _grid.GetPropStage(h.targetTileX, h.targetTileY);
                    _grid.SetProp(h.targetTileX, h.targetTileY, PropType.None, 0);
                    h.carriedResource = ResourceKind.Wood;
                    h.carriedAmount = stage >= 2 ? 3 : 2;
                    h.task = EntityTask.DeliverResource;
                }
            }

            return true;
        }

        private bool ExecuteMineMineralTask(WorldEntity h, float dt)
        {
            if (!_grid.InBounds(h.targetTileX, h.targetTileY))
            {
                h.task = EntityTask.Idle;
                return false;
            }

            PropType prop = _grid.GetProp(h.targetTileX, h.targetTileY);
            if (!prop.IsMineralRock())
            {
                h.task = EntityTask.Idle;
                return false;
            }

            if (MoveTowards(h, h.targetTileX + 0.5f, h.targetTileY + 0.5f, 2.4f, dt, stopDist: 1.25f))
            {
                h.taskTimer -= dt;
                h.animPhase += dt * 11f;
                if (h.taskTimer <= 0f)
                {
                    // Recurso finito: al picar la roca/veta mineral desaparece
                    _grid.SetProp(h.targetTileX, h.targetTileY, PropType.None, 0);
                    h.carriedResource = prop switch
                    {
                        PropType.CopperRock => ResourceKind.Copper,
                        PropType.IronRock => ResourceKind.Iron,
                        _ => ResourceKind.Stone
                    };
                    h.carriedAmount = 3;
                    h.task = EntityTask.DeliverResource;
                }
            }

            return true;
        }

        private bool ExecuteHumanHuntTask(WorldEntity h, float dt)
        {
            WorldEntity prey = FindEntityById(h.targetEntityId);
            if (prey == null || !prey.IsAlive)
            {
                h.task = EntityTask.Idle;
                return false;
            }

            if (MoveTowards(h, prey.x, prey.y, 2.85f, dt, stopDist: 1.15f))
            {
                if (h.actionCooldown <= 0f)
                {
                    DamageEntity(prey, 15f, h);
                    h.actionCooldown = 0.9f;
                    if (!prey.IsAlive)
                    {
                        h.carriedResource = ResourceKind.Fruit; // Comida (carne)
                        h.carriedAmount = prey.species == EntitySpecies.Cow ? 6 : 3;
                        h.hunger = Mathf.Min(100f, h.hunger + 35f);
                        h.task = EntityTask.DeliverResource;
                    }
                }
            }

            return true;
        }

        private void UpdateHerbivoreAI(WorldEntity a, float dt, float moveSpeed, float fleeRadius, float herdRadius)
        {
            // 1. Huir de lobos cercanos
            WorldEntity wolf = FindNearestEntity(a.x, a.y, fleeRadius, EntitySpecies.Wolf);
            if (wolf != null)
            {
                a.task = EntityTask.Flee;
                float dx = a.x - wolf.x;
                float dy = a.y - wolf.y;
                float len = Mathf.Sqrt(dx * dx + dy * dy);
                if (len > 0.01f)
                {
                    MoveTowards(a, a.x + (dx / len) * 5f, a.y + (dy / len) * 5f, moveSpeed * 1.38f, dt, stopDist: 0.2f);
                }
                return;
            }

            // 2. Pastar hierba o arbustos si tiene hambre
            if (a.hunger < 65f)
            {
                int tx = Mathf.FloorToInt(a.x);
                int ty = Mathf.FloorToInt(a.y);
                if (_grid.InBounds(tx, ty) &&
                    (_grid.GetBiome(tx, ty) != BiomeType.None || _grid.GetProp(tx, ty) == PropType.BerryBush))
                {
                    a.hunger = Mathf.Min(100f, a.hunger + 22f * dt);
                    a.task = EntityTask.Idle;
                    return;
                }
            }

            // 3. Reproducción natural suave si está bien alimentado cerca de otro de su especie
            if (a.hunger > 78f && a.actionCooldown <= 0f && NextFloat() < 0.03f * dt)
            {
                WorldEntity mate = FindNearestSameSpecies(a, herdRadius);
                if (mate != null)
                {
                    if (SpawnEntity(a.species, a.x + (NextFloat() - 0.5f), a.y + (NextFloat() - 0.5f), forcedAge: 1f))
                    {
                        a.hunger -= 25f;
                        a.actionCooldown = 20f;
                    }
                }
            }

            // 4. Deambular suavemente (si pertenece a un establo se queda cerca de su corral)
            float anchorX = a.x;
            float anchorY = a.y;
            float radius = 6.5f;

            if (a.homeBuildingId >= 0)
            {
                WorldBuilding stable = FindBuilding(a.homeBuildingId);
                if (stable != null)
                {
                    anchorX = stable.tileX + 0.5f;
                    anchorY = stable.tileY - 0.4f;
                    radius = a.species == EntitySpecies.Cow ? 3.6f : 3.0f;
                }
                else
                {
                    a.homeBuildingId = -1;
                }
            }
            else if (a.species == EntitySpecies.Cow)
            {
                WorldEntity friend = FindNearestSameSpecies(a, herdRadius);
                if (friend != null)
                {
                    anchorX = friend.x;
                    anchorY = friend.y;
                }
            }

            DoWander(a, dt, moveSpeed, anchorX, anchorY, radius);
        }

        private void UpdateWolfAI(WorldEntity w, float dt)
        {
            // 1. Cazar presa si tiene hambre o ya tiene objetivo activo
            WorldEntity prey = w.targetEntityId >= 0 ? FindEntityById(w.targetEntityId) : null;
            if (prey != null && (!prey.IsAlive || DistanceSq(w.x, w.y, prey.x, prey.y) > 22f * 22f))
            {
                prey = null;
                w.targetEntityId = -1;
            }

            if (prey == null && w.hunger < 78f)
            {
                // Priorizar gallinas y vacas; si no hay, cazar humanos aislados
                prey = FindNearestEntity(w.x, w.y, 15f, EntitySpecies.Chicken, EntitySpecies.Cow);
                if (prey == null && w.hunger < 60f)
                {
                    prey = FindNearestEntity(w.x, w.y, 12f, EntitySpecies.Human);
                }
                if (prey != null)
                {
                    w.targetEntityId = prey.id;
                }
            }

            if (prey != null)
            {
                w.task = EntityTask.Hunt;
                if (MoveTowards(w, prey.x, prey.y, 3.65f, dt, stopDist: 1.15f))
                {
                    if (w.actionCooldown <= 0f)
                    {
                        DamageEntity(prey, 13f, w);
                        w.actionCooldown = 0.95f;
                        if (!prey.IsAlive)
                        {
                            w.hunger = 100f;
                            w.hp = Mathf.Min(w.maxHp, w.hp + 22f);
                            w.targetEntityId = -1;
                            w.task = EntityTask.Idle;
                        }
                    }
                }
                return;
            }

            // 2. Reproducción suave de manada cuando está saciado
            if (w.hunger > 80f && w.actionCooldown <= 0f && NextFloat() < 0.02f * dt)
            {
                WorldEntity mate = FindNearestSameSpecies(w, 12f);
                if (mate != null && SpawnEntity(EntitySpecies.Wolf, w.x + (NextFloat() - 0.5f), w.y + (NextFloat() - 0.5f), forcedAge: 1f))
                {
                    w.hunger -= 30f;
                    w.actionCooldown = 25f;
                }
            }

            DoWander(w, dt, 2.7f, w.x, w.y, 10f);
        }

        private void DoWander(WorldEntity e, float dt, float speed, float anchorX, float anchorY, float wanderRadius)
        {
            e.task = EntityTask.Wander;
            e.taskTimer -= dt;

            if (e.taskTimer <= 0f || !_grid.InBounds(e.targetTileX, e.targetTileY))
            {
                e.taskTimer = 1.6f + NextFloat() * 2.4f;
                for (int tries = 0; tries < 6; tries++)
                {
                    float ang = NextFloat() * Mathf.PI * 2f;
                    float dist = 1.5f + NextFloat() * wanderRadius;
                    int tx = Mathf.FloorToInt(anchorX + Mathf.Cos(ang) * dist);
                    int ty = Mathf.FloorToInt(anchorY + Mathf.Sin(ang) * dist);
                    if (IsWalkable(tx, ty))
                    {
                        e.targetTileX = tx;
                        e.targetTileY = ty;
                        break;
                    }
                }
            }

            if (_grid.InBounds(e.targetTileX, e.targetTileY))
            {
                if (MoveTowards(e, e.targetTileX + 0.5f, e.targetTileY + 0.5f, speed, dt, stopDist: 0.45f))
                {
                    e.vx = 0f;
                    e.vy = 0f;
                }
            }
        }

        private bool MoveTowards(WorldEntity e, float targetX, float targetY, float speed, float dt, float stopDist)
        {
            float dx = targetX - e.x;
            float dy = targetY - e.y;
            float distSq = dx * dx + dy * dy;
            if (distSq <= stopDist * stopDist)
            {
                e.vx = 0f;
                e.vy = 0f;
                return true;
            }

            float dist = Mathf.Sqrt(distSq);
            float effectiveSpeed = speed;
            if (e.species == EntitySpecies.Human && _grid.HasRoad(Mathf.FloorToInt(e.x), Mathf.FloorToInt(e.y)))
            {
                effectiveSpeed *= 1.22f;
            }
            float step = Mathf.Min(dist, effectiveSpeed * dt);
            float nx = e.x + (dx / dist) * step;
            float ny = e.y + (dy / dist) * step;

            int ntx = Mathf.FloorToInt(nx);
            int nty = Mathf.FloorToInt(ny);

            if (IsWalkable(ntx, nty))
            {
                e.x = nx;
                e.y = ny;
                e.vx = (dx / dist) * speed;
                e.vy = (dy / dist) * speed;
                if (Mathf.Abs(dx) > 0.05f) e.facingLeft = dx < 0f;
                e.animPhase += dt * (4.5f + speed * 1.4f);
            }
            else
            {
                // Intentar rodear borde de agua/montaña por eje X o Y
                if (IsWalkable(ntx, Mathf.FloorToInt(e.y)))
                {
                    e.x = nx;
                    e.animPhase += dt * 5f;
                }
                else if (IsWalkable(Mathf.FloorToInt(e.x), nty))
                {
                    e.y = ny;
                    e.animPhase += dt * 5f;
                }
                else
                {
                    e.taskTimer = 0f;
                    e.vx = 0f;
                    e.vy = 0f;
                }
            }

            return false;
        }

        private void DamageEntity(WorldEntity target, float amount, WorldEntity attacker)
        {
            if (target == null || !target.IsAlive) return;

            float mult = target.hasIronArmor ? 0.42f : (target.hasCopperArmor ? 0.60f : 1f);
            target.hp -= amount * mult;
            target.hurtFlashTimer = 0.22f;

            if (attacker != null && attacker.IsAlive)
            {
                if (target.species == EntitySpecies.Wolf)
                {
                    target.targetEntityId = attacker.id;
                }
                else if (target.species == EntitySpecies.Human && target.IsAdult && !AreSameKingdom(target.villageId, attacker.villageId))
                {
                    target.task = EntityTask.DefendVillage;
                    target.targetEntityId = attacker.id;
                }
            }
        }

        private void AssignOrFoundVillage(WorldEntity human)
        {
            VillageData nearest = null;
            float bestDistSq = VillageMinDistance * VillageMinDistance;

            for (int i = 0; i < _villages.Count; i++)
            {
                VillageData v = _villages[i];
                float dSq = DistanceSq(human.x, human.y, v.centerX + 0.5f, v.centerY + 0.5f);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    nearest = v;
                }
            }

            if (nearest != null)
            {
                human.villageId = nearest.id;
                return;
            }

            int cx = Mathf.FloorToInt(human.x);
            int cy = Mathf.FloorToInt(human.y);
            if (!_grid.InBounds(cx, cy)) return;

            VillageData newVillage = CreateVillageAt(cx, cy, inheritedKingdomId: -1, inheritedColor: null, startWood: 2, startFood: 4);
            human.villageId = newVillage.id;
        }

        private VillageData CreateVillageAt(
            int cx,
            int cy,
            int inheritedKingdomId,
            Color32? inheritedColor,
            int startWood,
            int startFood)
        {
            Color32 banner = inheritedColor ?? VillageBannerPalette[_nextColorIndex++ % VillageBannerPalette.Length];
            int vid = _nextVillageId++;
            int kid = inheritedKingdomId > 0 ? inheritedKingdomId : vid;

            string name = VillageNamePrefixes[NextInt(VillageNamePrefixes.Length)] +
                          VillageNameSuffixes[NextInt(VillageNameSuffixes.Length)];

            VillageData newVillage = new VillageData
            {
                id = vid,
                kingdomId = kid,
                name = name,
                bannerColor = banner,
                centerX = cx,
                centerY = cy,
                territoryRadius = 15,
                wood = startWood,
                food = startFood,
                expandCooldown = 28f + NextFloat() * 10f
            };

            _villages.Add(newVillage);
            _grid.SetProp(cx, cy, PropType.None, 0);

            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    _grid.SetRoad(cx + dx, cy + dy, true);
                }
            }

            _buildings.Add(new WorldBuilding
            {
                id = _nextBuildingId++,
                villageId = newVillage.id,
                type = BuildingType.Campfire,
                tileX = cx,
                tileY = cy,
                buildProgress = 1f,
                isComplete = true
            });

            return newVillage;
        }

        private bool TryFindOrganicPlot(VillageData v, bool preferOuterRing, out int outX, out int outY)
        {
            outX = -1;
            outY = -1;

            int minR = preferOuterRing ? 7 : 3;
            int maxR = Mathf.Clamp(v.territoryRadius, 12, 22);

            for (int r = minR; r <= maxR; r += 2)
            {
                int attempts = 14 + r * 2;
                float angleOffset = NextFloat() * Mathf.PI * 2f;

                for (int a = 0; a < attempts; a++)
                {
                    float ang = angleOffset + (a / (float)attempts) * Mathf.PI * 2f + (NextFloat() - 0.5f) * 0.35f;
                    float dist = r + (NextFloat() - 0.5f) * 2.2f;
                    int tx = v.centerX + Mathf.RoundToInt(Mathf.Cos(ang) * dist);
                    int ty = v.centerY + Mathf.RoundToInt(Mathf.Sin(ang) * dist);

                    if (IsValidPlot(tx, ty))
                    {
                        outX = tx;
                        outY = ty;
                        return true;
                    }
                }
            }

            return false;
        }

        private bool IsValidPlot(int tx, int ty)
        {
            if (!_grid.InBounds(tx, ty)) return false;
            TileType tile = _grid.GetTile(tx, ty);
            if (!tile.CanHoldBiome()) return false;
            if (_grid.GetProp(tx, ty).IsMineralRock()) return false;
            return IsClearOfBuildings(tx, ty, minSpacing: 3);
        }

        private void LayVillageRoad(int fromX, int fromY, int toX, int toY)
        {
            // Camino natural (ligeramente quebrado/orgánico) desde la plaza hasta la entrada
            int doorY = Mathf.Max(0, toY - 1);
            int x = fromX;
            int y = fromY;

            int safety = 0;
            while ((x != toX || y != doorY) && safety < 128)
            {
                safety++;
                _grid.SetRoad(x, y, true);

                int dx = toX - x;
                int dy = doorY - y;
                bool moveX = dy == 0 || (dx != 0 && (Mathf.Abs(dx) > Mathf.Abs(dy) ? NextFloat() < 0.72f : NextFloat() < 0.35f));
                if (moveX) x += dx > 0 ? 1 : -1;
                else y += dy > 0 ? 1 : -1;
            }

            _grid.SetRoad(toX, doorY, true);
            _grid.SetRoad(toX, toY, true);
        }

        private bool IsClearOfBuildings(int tx, int ty, int minSpacing)
        {
            int minSq = minSpacing * minSpacing;
            for (int i = 0; i < _buildings.Count; i++)
            {
                int dx = _buildings[i].tileX - tx;
                int dy = _buildings[i].tileY - ty;
                if (dx * dx + dy * dy < minSq)
                {
                    return false;
                }
            }
            return true;
        }

        private bool IsTileReservedByOther(int x, int y, int selfId)
        {
            for (int i = 0; i < _entities.Count; i++)
            {
                WorldEntity e = _entities[i];
                if (!e.IsAlive || e.id == selfId || e.species != EntitySpecies.Human) continue;
                if (e.targetTileX == x && e.targetTileY == y &&
                    (e.task == EntityTask.ChopWood || e.task == EntityTask.GatherFood || e.task == EntityTask.MineMineral))
                {
                    return true;
                }
            }
            return false;
        }

        private int CountBuildersForBuilding(int buildingId, int selfId)
        {
            int count = 0;
            for (int i = 0; i < _entities.Count; i++)
            {
                WorldEntity e = _entities[i];
                if (e.IsAlive && e.id != selfId && e.task == EntityTask.BuildHut && e.targetBuildingId == buildingId)
                {
                    count++;
                }
            }
            return count;
        }

        private bool VillageHasBuilding(int villageId, BuildingType type)
        {
            for (int i = 0; i < _buildings.Count; i++)
            {
                if (_buildings[i].villageId == villageId && _buildings[i].type == type)
                {
                    return true;
                }
            }
            return false;
        }

        private bool FindUnclaimedProp(
            int originX, int originY,
            int villageCenterX, int villageCenterY,
            int radius,
            PropType targetProp,
            byte minStage,
            int selfId,
            out int outX, out int outY)
        {
            outX = -1;
            outY = -1;
            int minX = Mathf.Max(0, villageCenterX - radius);
            int maxX = Mathf.Min(_grid.Width - 1, villageCenterX + radius);
            int minY = Mathf.Max(0, villageCenterY - radius);
            int maxY = Mathf.Min(_grid.Height - 1, villageCenterY + radius);

            float bestScore = float.MaxValue;
            for (int y = minY; y <= maxY; y++)
            {
                int dy = y - originY;
                for (int x = minX; x <= maxX; x++)
                {
                    if (_grid.GetProp(x, y) != targetProp || _grid.GetPropStage(x, y) < minStage)
                    {
                        continue;
                    }

                    if (IsTileReservedByOther(x, y, selfId))
                    {
                        continue;
                    }

                    int dx = x - originX;
                    // Pequeño ruido individual para que dos vecinos no elijan siempre el mismo objetivo
                    float score = (dx * dx + dy * dy) * (0.85f + NextFloat() * 0.35f);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        outX = x;
                        outY = y;
                    }
                }
            }

            return outX >= 0;
        }

        private bool FindUnclaimedMineralRock(
            int originX, int originY,
            int villageCenterX, int villageCenterY,
            int radius,
            PropType preferredRock,
            int selfId,
            out int outX, out int outY)
        {
            outX = -1;
            outY = -1;
            int minX = Mathf.Max(0, villageCenterX - radius);
            int maxX = Mathf.Min(_grid.Width - 1, villageCenterX + radius);
            int minY = Mathf.Max(0, villageCenterY - radius);
            int maxY = Mathf.Min(_grid.Height - 1, villageCenterY + radius);

            float bestScore = float.MaxValue;
            for (int y = minY; y <= maxY; y++)
            {
                int dy = y - originY;
                for (int x = minX; x <= maxX; x++)
                {
                    PropType p = _grid.GetProp(x, y);
                    if (!p.IsMineralRock()) continue;
                    if (preferredRock != PropType.None && p != preferredRock) continue;
                    if (IsTileReservedByOther(x, y, selfId)) continue;

                    int dx = x - originX;
                    float score = (dx * dx + dy * dy) * (0.85f + NextFloat() * 0.35f);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        outX = x;
                        outY = y;
                    }
                }
            }

            // Si no había del mineral preferido, buscar cualquier roca mineral disponible
            if (outX < 0 && preferredRock != PropType.None)
            {
                return FindUnclaimedMineralRock(originX, originY, villageCenterX, villageCenterY, radius, PropType.None, selfId, out outX, out outY);
            }

            return outX >= 0;
        }

        private WorldEntity FindNearestHostileForHuman(WorldEntity h, VillageData village, float radius)
        {
            float rSq = radius * radius;
            WorldEntity best = null;
            float bestDistSq = rSq;
            float vx = village.centerX + 0.5f;
            float vy = village.centerY + 0.5f;

            for (int i = 0; i < _entities.Count; i++)
            {
                WorldEntity e = _entities[i];
                if (!e.IsAlive) continue;

                bool isWolf = e.species == EntitySpecies.Wolf;
                bool isEnemyHuman = e.species == EntitySpecies.Human && e.villageId >= 0 && !AreSameKingdom(e.villageId, h.villageId);
                if (!isWolf && !isEnemyHuman) continue;

                float dHuman = DistanceSq(h.x, h.y, e.x, e.y);
                float dVillage = DistanceSq(vx, vy, e.x, e.y);
                float d = isEnemyHuman ? Mathf.Min(dHuman, dVillage) : Mathf.Min(dHuman, dVillage);
                if (d < bestDistSq)
                {
                    bestDistSq = d;
                    best = e;
                }
            }

            return best;
        }

        private WorldEntity FindNearestEnemyHuman(WorldEntity self, float radius)
        {
            float bestDistSq = radius * radius;
            WorldEntity best = null;
            for (int i = 0; i < _entities.Count; i++)
            {
                WorldEntity e = _entities[i];
                if (!e.IsAlive || e.species != EntitySpecies.Human || AreSameKingdom(e.villageId, self.villageId)) continue;
                float dSq = DistanceSq(self.x, self.y, e.x, e.y);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = e;
                }
            }
            return best;
        }

        private WorldEntity FindNearestEntity(
            float x,
            float y,
            float radius,
            EntitySpecies s1,
            EntitySpecies s2 = EntitySpecies.None,
            bool ignoreDomestic = false)
        {
            float bestDistSq = radius * radius;
            WorldEntity best = null;

            for (int i = 0; i < _entities.Count; i++)
            {
                WorldEntity e = _entities[i];
                if (!e.IsAlive) continue;
                if (ignoreDomestic && e.homeBuildingId >= 0) continue;
                if (e.species != s1 && (s2 == EntitySpecies.None || e.species != s2)) continue;

                float dSq = DistanceSq(x, y, e.x, e.y);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = e;
                }
            }

            return best;
        }

        private WorldEntity FindNearestSameSpecies(WorldEntity self, float radius)
        {
            float bestDistSq = radius * radius;
            WorldEntity best = null;

            for (int i = 0; i < _entities.Count; i++)
            {
                WorldEntity e = _entities[i];
                if (!e.IsAlive || e.id == self.id || e.species != self.species) continue;

                float dSq = DistanceSq(self.x, self.y, e.x, e.y);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = e;
                }
            }

            return best;
        }

        private WorldEntity FindEntityById(int id)
        {
            for (int i = 0; i < _entities.Count; i++)
            {
                if (_entities[i].id == id) return _entities[i];
            }
            return null;
        }

        public VillageData FindVillage(int villageId)
        {
            if (villageId < 0) return null;
            for (int i = 0; i < _villages.Count; i++)
            {
                if (_villages[i].id == villageId) return _villages[i];
            }
            return null;
        }

        private WorldBuilding FindBuilding(int buildingId)
        {
            for (int i = 0; i < _buildings.Count; i++)
            {
                if (_buildings[i].id == buildingId) return _buildings[i];
            }
            return null;
        }

        private WorldBuilding FindPendingHut(int villageId)
        {
            for (int i = 0; i < _buildings.Count; i++)
            {
                WorldBuilding b = _buildings[i];
                if (b.villageId == villageId && b.type != BuildingType.Campfire && !b.isComplete)
                {
                    return b;
                }
            }
            return null;
        }

        private int CountVillagePopulation(int villageId)
        {
            int count = 0;
            for (int i = 0; i < _entities.Count; i++)
            {
                if (_entities[i].IsAlive && _entities[i].species == EntitySpecies.Human && _entities[i].villageId == villageId)
                {
                    count++;
                }
            }
            return count;
        }

        private int CountBySpecies(EntitySpecies species)
        {
            int count = 0;
            for (int i = 0; i < _entities.Count; i++)
            {
                if (_entities[i].species == species) count++;
            }
            return count;
        }

        private static int GetSpeciesCap(EntitySpecies species)
        {
            return species switch
            {
                EntitySpecies.Human => MaxHumans,
                EntitySpecies.Chicken => MaxChickens,
                EntitySpecies.Cow => MaxCows,
                EntitySpecies.Wolf => MaxWolves,
                _ => 0
            };
        }

        private static void DepositResource(VillageData v, ResourceKind kind, int amount)
        {
            switch (kind)
            {
                case ResourceKind.Wood: v.wood += amount; break;
                case ResourceKind.Fruit: v.food += amount; break;
                case ResourceKind.Stone: v.stone += amount; break;
                case ResourceKind.Copper: v.copper += amount; break;
                case ResourceKind.Iron: v.iron += amount; break;
            }
        }

        private void CleanupEmptyVillages()
        {
            for (int i = _villages.Count - 1; i >= 0; i--)
            {
                int vid = _villages[i].id;
                if (CountVillagePopulation(vid) == 0)
                {
                    // Aldea abandonada: destruir TODAS sus casas y edificios, dejando intactos solo los caminos
                    for (int b = _buildings.Count - 1; b >= 0; b--)
                    {
                        if (_buildings[b].villageId == vid)
                        {
                            int destroyedId = _buildings[b].id;
                            if (_buildings[b].IsStable)
                            {
                                for (int e = 0; e < _entities.Count; e++)
                                {
                                    if (_entities[e].homeBuildingId == destroyedId)
                                    {
                                        _entities[e].homeBuildingId = -1;
                                    }
                                }
                            }
                            _buildings.RemoveAt(b);
                        }
                    }
                    _villages.RemoveAt(i);
                }
            }
        }

        private void RecountStats()
        {
            int humans = 0;
            int animals = 0;
            for (int i = 0; i < _entities.Count; i++)
            {
                if (!_entities[i].IsAlive) continue;
                if (_entities[i].species == EntitySpecies.Human) humans++;
                else animals++;
            }

            int huts = 0;
            int stoneHouses = 0;
            int stables = 0;
            int forges = 0;
            int castles = 0;
            for (int i = 0; i < _buildings.Count; i++)
            {
                if (!_buildings[i].isComplete) continue;
                if (_buildings[i].IsHouse)
                {
                    huts++;
                    if (_buildings[i].upgradeTier > 0) stoneHouses++;
                }
                else if (_buildings[i].IsStable) stables++;
                else if (_buildings[i].type == BuildingType.Forge) forges++;
                else if (_buildings[i].type == BuildingType.Castle) castles++;
            }

            HumanCount = humans;
            AnimalCount = animals;
            HutCount = huts;
            StoneHouseCount = stoneHouses;
            StableCount = stables;
            ForgeCount = forges;
            CastleCount = castles;
        }

        private bool IsWalkable(int x, int y)
        {
            if (!_grid.InBounds(x, y)) return false;
            TileType tile = _grid.GetTile(x, y);
            return tile != TileType.DeepWater &&
                   tile != TileType.ShallowWater &&
                   tile != TileType.HighMountain;
        }

        private static float DistanceSq(float ax, float ay, float bx, float by)
        {
            float dx = ax - bx;
            float dy = ay - by;
            return dx * dx + dy * dy;
        }

        private uint NextUInt()
        {
            uint x = _rngState;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _rngState = x;
            return x;
        }

        private int NextInt(int maxExclusive) => maxExclusive <= 1 ? 0 : (int)(NextUInt() % (uint)maxExclusive);
        private float NextFloat() => (NextUInt() & 0x00FFFFFFu) / 16777216f;
    }
}
