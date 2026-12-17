using System;
using System.Collections.Generic;
using NewWorld.Core;
using NewWorld.Data;
using UnityEngine;

namespace NewWorld.Simulation
{
    /// <summary>
    /// Motor de simulación por ticks con Play/Pausa, multiplicadores de velocidad (x1, x2, x5, x10),
    /// expansión orgánica de biomas sobre tierra desnuda y evaluación tabular de reglas de terreno.
    /// </summary>
    public class WorldSimulation : MonoBehaviour
    {
        public static readonly int[] SpeedPresets = { 1, 2, 5, 10 };

        private static readonly int[] NeighborDX = { -1, 1, 0, 0, -1, 1, -1, 1 };
        private static readonly int[] NeighborDY = { 0, 0, -1, 1, -1, -1, 1, 1 };

        [SerializeField] private TileRuleSet ruleSet;
        [SerializeField, Min(0.5f)] private float ticksPerSecond = 8f;
        [SerializeField] private bool playOnStart = true;

        private WorldGrid _grid;
        private TilePalette _palette;
        private WorldEntityManager _entityManager;
        private TileType[] _snapshotBuffer;
        private BiomeType[] _biomeSnapshot;
        private List<TileRule>[] _rulesBySource;
        private bool _hasActiveTerrainRules;
        private float _tickAccumulator;
        private uint _rngState = 2463534242u;

        public bool IsPlaying { get; private set; }
        public int SpeedMultiplier { get; private set; } = 1;
        public long CurrentTick { get; private set; }
        public WorldEntityManager EntityManager => _entityManager;

        public float TicksPerSecond
        {
            get => ticksPerSecond;
            set => ticksPerSecond = Mathf.Max(0.5f, value);
        }

        public event Action<long> OnTickCompleted;
        public event Action<bool> OnPlayStateChanged;
        public event Action<int> OnSpeedChanged;

        public void Initialize(
            WorldGrid grid,
            TileRuleSet rules = null,
            TilePalette palette = null,
            int seed = 1337,
            long initialTick = 0,
            bool? forcePlayState = null,
            IReadOnlyList<VillageData> savedVillages = null,
            IReadOnlyList<WorldBuilding> savedBuildings = null,
            IReadOnlyList<WorldEntity> savedEntities = null)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            if (rules != null)
            {
                ruleSet = rules;
            }
            if (palette != null)
            {
                _palette = palette;
            }

            if (ruleSet == null)
            {
                ruleSet = ScriptableObject.CreateInstance<TileRuleSet>();
                ruleSet.EnsureDefaultsIfEmpty();
            }

            _entityManager ??= new WorldEntityManager();
            _entityManager.Initialize(_grid, seed, savedVillages, savedBuildings, savedEntities);

            _snapshotBuffer = new TileType[_grid.Length];
            _biomeSnapshot = new BiomeType[_grid.Length];
            _rngState = (uint)(seed == 0 ? 1337 : seed);
            CurrentTick = initialTick;
            _tickAccumulator = 0f;

            RebuildRuleTable();
            bool shouldPlay = forcePlayState ?? playOnStart;
            IsPlaying = shouldPlay;
            OnPlayStateChanged?.Invoke(IsPlaying);
            OnSpeedChanged?.Invoke(SpeedMultiplier);
            OnTickCompleted?.Invoke(CurrentTick);
        }

        public void RebuildRuleTable()
        {
            int enumCount = Enum.GetValues(typeof(TileType)).Length;
            _rulesBySource = new List<TileRule>[enumCount];
            _hasActiveTerrainRules = false;

            for (int i = 0; i < enumCount; i++)
            {
                _rulesBySource[i] = new List<TileRule>();
            }

            if (ruleSet == null || ruleSet.Rules == null)
            {
                return;
            }

            IReadOnlyList<TileRule> allRules = ruleSet.Rules;
            for (int i = 0; i < allRules.Count; i++)
            {
                TileRule rule = allRules[i];
                if (!rule.enabled)
                {
                    continue;
                }

                int srcIdx = (int)rule.sourceType;
                if ((uint)srcIdx < (uint)_rulesBySource.Length)
                {
                    _rulesBySource[srcIdx].Add(rule);
                    _hasActiveTerrainRules = true;
                }
            }
        }

        public void Play() => SetPlaying(true);
        public void Pause() => SetPlaying(false);
        public void TogglePlayPause() => SetPlaying(!IsPlaying);

        public void SetPlaying(bool playing)
        {
            if (IsPlaying == playing)
            {
                return;
            }

            IsPlaying = playing;
            OnPlayStateChanged?.Invoke(IsPlaying);
        }

        public void SetSpeedMultiplier(int multiplier, bool autoResume = false)
        {
            int clamped = Mathf.Clamp(multiplier, 1, 25);
            if (SpeedMultiplier != clamped)
            {
                SpeedMultiplier = clamped;
                OnSpeedChanged?.Invoke(SpeedMultiplier);
            }

            if (autoResume && !IsPlaying)
            {
                Play();
            }
        }

        public void ResetTickCounter()
        {
            CurrentTick = 0;
            _tickAccumulator = 0f;
            OnTickCompleted?.Invoke(CurrentTick);
        }

        private void Update()
        {
            if (!IsPlaying || _grid == null)
            {
                return;
            }

            _entityManager?.StepSimulation(Time.deltaTime * SpeedMultiplier);

            float effectiveTps = Mathf.Max(0.5f, ticksPerSecond) * SpeedMultiplier;
            float tickInterval = 1f / effectiveTps;
            int maxStepsPerFrame = Mathf.Clamp(2 * SpeedMultiplier, 3, 14);

            _tickAccumulator += Time.deltaTime;
            if (_tickAccumulator > tickInterval * maxStepsPerFrame)
            {
                _tickAccumulator = tickInterval * maxStepsPerFrame;
            }

            int steps = 0;
            while (_tickAccumulator >= tickInterval && steps < maxStepsPerFrame)
            {
                _tickAccumulator -= tickInterval;
                StepSingleTick();
                steps++;
            }
        }

        public void StepSingleTick()
        {
            if (_grid == null)
            {
                return;
            }

            if (_hasActiveTerrainRules && _rulesBySource != null)
            {
                StepTerrainRules();
            }

            StepBiomeSpreading();
            StepPropGrowth();

            if (!IsPlaying)
            {
                _entityManager?.StepSimulation(1f / Mathf.Max(0.5f, ticksPerSecond));
            }

            CurrentTick++;
            OnTickCompleted?.Invoke(CurrentTick);
        }

        private void StepBiomeSpreading()
        {
            _grid.CopyBiomesTo(_biomeSnapshot);

            int width = _grid.Width;
            int height = _grid.Height;

            for (int y = 0; y < height; y++)
            {
                int rowOffset = y * width;
                for (int x = 0; x < width; x++)
                {
                    int idx = rowOffset + x;

                    // Solo la tierra desnuda (sin bioma) puede ser colonizada por biomas vecinos
                    if (_biomeSnapshot[idx] != BiomeType.None || !_grid.GetTile(idx).CanHoldBiome())
                    {
                        continue;
                    }

                    // Descarte rápido O(1): si ningún vecino tiene bioma, no gastar RNG
                    if (!HasAnyBiomeNeighbor(x, y, width, height))
                    {
                        continue;
                    }

                    // Elegir una dirección vecina al azar para lograr expansión circular y orgánica
                    int dir = (int)(NextUInt() & 7u);
                    int nx = x + NeighborDX[dir];
                    int ny = y + NeighborDY[dir];
                    if ((uint)nx >= (uint)width || (uint)ny >= (uint)height)
                    {
                        continue;
                    }

                    BiomeType candidate = _biomeSnapshot[ny * width + nx];
                    if (candidate == BiomeType.None)
                    {
                        continue;
                    }

                    float baseSpread = _palette != null ? _palette.GetBiomeSpreadProbability(candidate) : 0.24f;
                    // Compensar muestreo de 1/8 direcciones y distancia diagonal (1/sqrt(2))
                    float directionalWeight = dir < 4 ? 1.85f : 1.30f;
                    if (NextFloat() <= baseSpread * directionalWeight)
                    {
                        _grid.SetBiome(idx, candidate);
                    }
                }
            }
        }

        private void StepPropGrowth()
        {
            int length = _grid.Length;
            for (int i = 0; i < length; i++)
            {
                PropType prop = _grid.GetProp(i);
                if (!prop.IsLivingPlant() || _grid.GetPropStage(i) >= WorldGrid.MaxPropGrowthStage)
                {
                    continue;
                }

                float chance = _palette != null ? _palette.GetPropGrowthProbability(prop) : 0.06f;
                if (_grid.GetBiome(i) != BiomeType.None)
                {
                    chance *= 1.30f;
                }
                if (_grid.GetTile(i).IsHighSoil())
                {
                    chance *= 1.15f;
                }

                if (NextFloat() <= chance)
                {
                    _grid.AdvancePropStage(i);
                }
            }
        }

        private bool HasAnyBiomeNeighbor(int x, int y, int width, int height)
        {
            int row = y * width;
            if (x > 0 && _biomeSnapshot[row + x - 1] != BiomeType.None) return true;
            if (x + 1 < width && _biomeSnapshot[row + x + 1] != BiomeType.None) return true;
            if (y > 0 && _biomeSnapshot[(y - 1) * width + x] != BiomeType.None) return true;
            if (y + 1 < height && _biomeSnapshot[(y + 1) * width + x] != BiomeType.None) return true;

            if (x > 0 && y > 0 && _biomeSnapshot[(y - 1) * width + x - 1] != BiomeType.None) return true;
            if (x + 1 < width && y > 0 && _biomeSnapshot[(y - 1) * width + x + 1] != BiomeType.None) return true;
            if (x > 0 && y + 1 < height && _biomeSnapshot[(y + 1) * width + x - 1] != BiomeType.None) return true;
            if (x + 1 < width && y + 1 < height && _biomeSnapshot[(y + 1) * width + x + 1] != BiomeType.None) return true;

            return false;
        }

        private void StepTerrainRules()
        {
            _grid.CopyTo(_snapshotBuffer);

            int width = _grid.Width;
            int height = _grid.Height;

            for (int y = 0; y < height; y++)
            {
                int rowOffset = y * width;
                for (int x = 0; x < width; x++)
                {
                    int idx = rowOffset + x;
                    TileType current = _snapshotBuffer[idx];
                    List<TileRule> rules = _rulesBySource[(int)current];
                    if (rules == null || rules.Count == 0)
                    {
                        continue;
                    }

                    EvaluateRulesForTile(x, y, idx, width, height, rules);
                }
            }
        }

        private void EvaluateRulesForTile(int x, int y, int idx, int width, int height, List<TileRule> rules)
        {
            for (int r = 0; r < rules.Count; r++)
            {
                TileRule rule = rules[r];
                if (rule.requireNeighbor)
                {
                    int count = CountNeighborsInSnapshot(x, y, width, height, rule.requiredNeighborType, rule.useEightNeighbors);
                    if (count < rule.minNeighbors)
                    {
                        continue;
                    }
                }

                if (NextFloat() <= rule.probability)
                {
                    _grid.SetTile(idx, rule.targetType);
                    return;
                }
            }
        }

        private int CountNeighborsInSnapshot(int x, int y, int width, int height, TileType target, bool eightNeighbors)
        {
            int count = 0;
            if (x > 0 && _snapshotBuffer[y * width + (x - 1)] == target) count++;
            if (x + 1 < width && _snapshotBuffer[y * width + (x + 1)] == target) count++;
            if (y > 0 && _snapshotBuffer[(y - 1) * width + x] == target) count++;
            if (y + 1 < height && _snapshotBuffer[(y + 1) * width + x] == target) count++;

            if (!eightNeighbors) return count;

            if (x > 0 && y > 0 && _snapshotBuffer[(y - 1) * width + (x - 1)] == target) count++;
            if (x + 1 < width && y > 0 && _snapshotBuffer[(y - 1) * width + (x + 1)] == target) count++;
            if (x > 0 && y + 1 < height && _snapshotBuffer[(y + 1) * width + (x - 1)] == target) count++;
            if (x + 1 < width && y + 1 < height && _snapshotBuffer[(y + 1) * width + (x + 1)] == target) count++;

            return count;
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

        private float NextFloat()
        {
            return (NextUInt() & 0x00FFFFFFu) / 16777216f;
        }
    }
}
