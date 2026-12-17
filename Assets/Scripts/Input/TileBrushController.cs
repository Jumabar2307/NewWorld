using System;
using NewWorld.Core;
using NewWorld.Data;
using NewWorld.Rendering;
using NewWorld.Simulation;
using UnityEngine;

namespace NewWorld.InputSystem
{
    public enum BrushCategory : byte
    {
        Terrain = 0,
        Biome = 1,
        Ecosystem = 2,
        Creatures = 3,
        Powers = 4
    }

    /// <summary>
    /// Controlador unificado del pincel circular para moldear Terreno, sembrar Biomas,
    /// esparcir elementos del Ecosistema o invocar Criaturas (animales y humanos).
    /// </summary>
    public class TileBrushController : MonoBehaviour
    {
        private static readonly Color TerrainRingColor = new Color(1f, 1f, 1f, 0.85f);
        private static readonly Color BiomeRingColor = new Color(0.68f, 1f, 0.74f, 0.90f);
        private static readonly Color EcosystemRingColor = new Color(1f, 0.88f, 0.52f, 0.92f);
        private static readonly Color CreaturesRingColor = new Color(0.62f, 0.86f, 1f, 0.92f);
        private static readonly Color PowersRingColor = new Color(1f, 0.56f, 0.34f, 0.94f);

        private const float CreatureDragSpawnInterval = 0.14f;
        private const float PowerDragInterval = 0.24f;

        [SerializeField] private BrushCategory activeCategory = BrushCategory.Terrain;
        [SerializeField] private TileType selectedTile = TileType.Dirt;
        [SerializeField] private BiomeType selectedBiome = BiomeType.Forest;
        [SerializeField] private PropType selectedProp = PropType.Tree;
        [SerializeField] private EntitySpecies selectedSpecies = EntitySpecies.Human;
        [SerializeField] private GodPowerType selectedPower = GodPowerType.Rain;
        [SerializeField, Range(0, 25)] private int brushRadius = 4;
        [SerializeField] private bool showBrushPreview = true;

        private WorldGrid _grid;
        private WorldEntityManager _entityManager;
        private WorldRenderer _renderer;
        private Camera _camera;
        private Func<Vector2, bool> _isPointerOverUI;
        private LineRenderer _previewRing;
        private float _creatureSpawnCooldown;
        private bool _inspectMode;

        public bool InputEnabled { get; set; } = true;
        public bool InspectMode
        {
            get => _inspectMode;
            set => _inspectMode = value;
        }

        public event Action<WorldEntity, VillageData> OnInspectTargetPicked;

        public BrushCategory ActiveCategory
        {
            get => activeCategory;
            set
            {
                activeCategory = value;
                RefreshRingColor();
            }
        }

        public TileType SelectedTile
        {
            get => selectedTile;
            set => selectedTile = value;
        }

        public BiomeType SelectedBiome
        {
            get => selectedBiome;
            set => selectedBiome = value;
        }

        public PropType SelectedProp
        {
            get => selectedProp;
            set => selectedProp = value;
        }

        public EntitySpecies SelectedSpecies
        {
            get => selectedSpecies;
            set => selectedSpecies = value;
        }

        public GodPowerType SelectedPower
        {
            get => selectedPower;
            set => selectedPower = value;
        }

        public int BrushRadius
        {
            get => brushRadius;
            set => brushRadius = Mathf.Clamp(value, 0, 25);
        }

        public event Action<int> OnBrushRadiusChanged;

        public void Initialize(
            WorldGrid grid,
            WorldRenderer worldRenderer,
            Camera mainCamera,
            Func<Vector2, bool> isPointerOverUI,
            WorldEntityManager entityManager = null)
        {
            _grid = grid;
            _entityManager = entityManager;
            _renderer = worldRenderer;
            _camera = mainCamera;
            _isPointerOverUI = isPointerOverUI;

            EnsurePreviewRing();
            RefreshRingColor();
        }

        public void SetGrid(WorldGrid grid, WorldEntityManager entityManager = null)
        {
            _grid = grid;
            if (entityManager != null)
            {
                _entityManager = entityManager;
            }
        }

        private void Update()
        {
            if (_grid == null || _renderer == null || _camera == null)
            {
                return;
            }

            if (_creatureSpawnCooldown > 0f)
            {
                _creatureSpawnCooldown -= Time.unscaledDeltaTime;
            }

            if (!InputEnabled)
            {
                if (_previewRing != null)
                {
                    _previewRing.enabled = false;
                }
                return;
            }

            HandleRadiusInput();

            Vector3 screenPos = UnityEngine.Input.mousePosition;
            bool overUI = _isPointerOverUI != null && _isPointerOverUI(screenPos);
            Vector3 worldPos = _camera.ScreenToWorldPoint(screenPos);
            worldPos.z = 0f;

            bool insideWorld = _renderer.TryWorldToTile(worldPos, out int tileX, out int tileY);
            UpdatePreviewRing(insideWorld && !overUI && !_inspectMode, tileX, tileY);

            if (!overUI && insideWorld)
            {
                if (_inspectMode)
                {
                    if (UnityEngine.Input.GetMouseButtonDown(0) && _entityManager != null)
                    {
                        if (_entityManager.TryPickInspectTarget(worldPos.x, worldPos.y, out WorldEntity ent, out VillageData vil))
                        {
                            AudioManager.Instance?.PlayClick();
                            OnInspectTargetPicked?.Invoke(ent, vil);
                        }
                        else
                        {
                            OnInspectTargetPicked?.Invoke(null, null);
                        }
                    }
                    return;
                }

                if (UnityEngine.Input.GetMouseButton(0))
                {
                    switch (activeCategory)
                    {
                        case BrushCategory.Biome:
                            if (_grid.ApplyBiomeCircleBrush(tileX, tileY, brushRadius, selectedBiome))
                                AudioManager.Instance?.PlayPaintThrottled();
                            break;

                        case BrushCategory.Ecosystem:
                            if (_grid.ApplyPropCircleBrush(tileX, tileY, brushRadius, selectedProp))
                                AudioManager.Instance?.PlayPaintThrottled();
                            break;

                        case BrushCategory.Creatures:
                            bool isClickDown = UnityEngine.Input.GetMouseButtonDown(0);
                            if (selectedSpecies == EntitySpecies.None || isClickDown || _creatureSpawnCooldown <= 0f)
                            {
                                if (_entityManager != null && _entityManager.ApplyEntityCircleBrush(tileX, tileY, brushRadius, selectedSpecies))
                                {
                                    AudioManager.Instance?.PlaySpawn();
                                }
                                _creatureSpawnCooldown = CreatureDragSpawnInterval;
                            }
                            break;

                        case BrushCategory.Powers:
                            bool isPowerClick = UnityEngine.Input.GetMouseButtonDown(0);
                            bool continuousPower = selectedPower == GodPowerType.Rain || selectedPower == GodPowerType.SeedRain;
                            if (isPowerClick || (continuousPower && _creatureSpawnCooldown <= 0f))
                            {
                                _entityManager?.ApplyGodPower(tileX, tileY, brushRadius, selectedPower);
                                _creatureSpawnCooldown = PowerDragInterval;
                            }
                            break;

                        default:
                            if (_grid.ApplyCircleBrush(tileX, tileY, brushRadius, selectedTile))
                                AudioManager.Instance?.PlayPaintThrottled();
                            break;
                    }
                }
            }
        }

        private void HandleRadiusInput()
        {
            if (CameraController2D.IsBrushResizeModifierHeld)
            {
                float scroll = UnityEngine.Input.mouseScrollDelta.y;
                if (!Mathf.Approximately(scroll, 0f))
                {
                    int delta = scroll > 0f
                        ? Mathf.Max(1, Mathf.RoundToInt(scroll))
                        : Mathf.Min(-1, Mathf.RoundToInt(scroll));
                    SetRadius(brushRadius + delta);
                }
            }

            if (UnityEngine.Input.GetKeyDown(KeyCode.LeftBracket))
            {
                SetRadius(brushRadius - 1);
            }
            else if (UnityEngine.Input.GetKeyDown(KeyCode.RightBracket))
            {
                SetRadius(brushRadius + 1);
            }
        }

        public void SetRadius(int radius)
        {
            int clamped = Mathf.Clamp(radius, 0, 25);
            if (clamped == brushRadius)
            {
                return;
            }

            brushRadius = clamped;
            OnBrushRadiusChanged?.Invoke(brushRadius);
        }

        private void EnsurePreviewRing()
        {
            if (!showBrushPreview || _previewRing != null)
            {
                return;
            }

            GameObject ringGo = new GameObject("BrushPreviewRing");
            ringGo.transform.SetParent(transform, false);
            _previewRing = ringGo.AddComponent<LineRenderer>();
            _previewRing.useWorldSpace = true;
            _previewRing.loop = true;
            _previewRing.positionCount = 32;
            _previewRing.startWidth = 0.35f;
            _previewRing.endWidth = 0.35f;
            _previewRing.sortingOrder = 10;
            _previewRing.material = new Material(Shader.Find("Sprites/Default"));
            _previewRing.enabled = false;
            RefreshRingColor();
        }

        private void RefreshRingColor()
        {
            if (_previewRing == null)
            {
                return;
            }

            Color c = activeCategory switch
            {
                BrushCategory.Biome => BiomeRingColor,
                BrushCategory.Ecosystem => EcosystemRingColor,
                BrushCategory.Creatures => CreaturesRingColor,
                BrushCategory.Powers => PowersRingColor,
                _ => TerrainRingColor
            };
            _previewRing.startColor = c;
            _previewRing.endColor = c;
        }

        private void UpdatePreviewRing(bool visible, int tileX, int tileY)
        {
            if (_previewRing == null)
            {
                return;
            }

            _previewRing.enabled = showBrushPreview && visible;
            if (!_previewRing.enabled)
            {
                return;
            }

            Vector3 center = _renderer.TileToWorldCenter(tileX, tileY);
            float radiusWorld = Mathf.Max(0.5f, brushRadius + 0.5f);
            int count = _previewRing.positionCount;

            for (int i = 0; i < count; i++)
            {
                float angle = (i / (float)count) * Mathf.PI * 2f;
                Vector3 pos = new Vector3(
                    center.x + Mathf.Cos(angle) * radiusWorld,
                    center.y + Mathf.Sin(angle) * radiusWorld,
                    -0.1f
                );
                _previewRing.SetPosition(i, pos);
            }
        }
    }
}
