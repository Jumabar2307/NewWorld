using NewWorld.Data;
using NewWorld.InputSystem;
using NewWorld.Rendering;
using NewWorld.Simulation;
using NewWorld.UI;
using UnityEngine;

namespace NewWorld.Core
{
    /// <summary>
    /// Punto de entrada único que coordina la creación, carga, autoguardado y ciclo de vida de los mundos.
    /// </summary>
    public class WorldBootstrap : MonoBehaviour
    {
        [Header("Dimensiones Iniciales por Defecto")]
        [SerializeField, Min(16)] private int worldWidth = 256;
        [SerializeField, Min(16)] private int worldHeight = 256;

        [Header("Configuración y Datos")]
        [SerializeField] private TilePalette tilePalette;
        [SerializeField] private TileRuleSet tileRuleSet;
        [SerializeField] private WorldGenerationConfig generationConfig = new WorldGenerationConfig();

        [Header("Subsistemas en Escena")]
        [SerializeField] private WorldRenderer worldRenderer;
        [SerializeField] private WorldSimulation worldSimulation;
        [SerializeField] private CameraController2D cameraController;
        [SerializeField] private TileBrushController brushController;
        [SerializeField] private WorldUIController uiController;

        private WorldGrid _grid;
        private WorldGenerator _generator;
        private bool _wasPlayingBeforeMenu = true;
        private bool _isMenuOpen;

        public bool HasActiveSession { get; private set; }
        public int CurrentSeed => generationConfig.seed;
        public string CurrentSeedText { get; private set; } = "";
        public WorldSize CurrentWorldSize => _grid != null ? WorldSizeExtensions.FromDimension(_grid.Width) : WorldSize.Medium;
        public TilePalette Palette => tilePalette;

        public bool ShowTerritories
        {
            get => worldRenderer != null && worldRenderer.ShowTerritories;
            set
            {
                if (worldRenderer != null)
                {
                    worldRenderer.ShowTerritories = value;
                }
            }
        }

        private void Awake()
        {
            AudioManager.EnsureInstance();
            EnsureDataAssetsReady();

            _generator = new WorldGenerator();

            // Isla decorativa de fondo mientras el jugador está en el Menú Principal inicial
            int previewSeed = System.Environment.TickCount;
            generationConfig.seed = previewSeed;
            CurrentSeedText = previewSeed.ToString();
            _grid = new WorldGrid(worldWidth, worldHeight);
            _generator.Generate(_grid, generationConfig);

            worldRenderer?.Initialize(_grid, tilePalette);
            worldSimulation?.Initialize(_grid, tileRuleSet, tilePalette, previewSeed, initialTick: 0, forcePlayState: false);
            worldRenderer?.BindEntityManager(worldSimulation?.EntityManager);
            cameraController?.CenterOnWorld(worldWidth, worldHeight);
        }

        private void EnsureDataAssetsReady()
        {
#if UNITY_EDITOR
            if (tilePalette == null)
            {
                tilePalette = UnityEditor.AssetDatabase.LoadAssetAtPath<TilePalette>("Assets/ScriptableObjects/DefaultTilePalette.asset");
            }
            if (tileRuleSet == null)
            {
                tileRuleSet = UnityEditor.AssetDatabase.LoadAssetAtPath<TileRuleSet>("Assets/ScriptableObjects/DefaultTileRuleSet.asset");
            }
#endif
            if (tilePalette == null)
            {
                tilePalette = ScriptableObject.CreateInstance<TilePalette>();
                tilePalette.EnsureDefaultsIfEmpty();
                tilePalette.RebuildLookup();
            }
        }

        private void Start()
        {
            if (brushController != null)
            {
                Camera mainCam = cameraController != null ? cameraController.GetComponent<Camera>() : Camera.main;
                brushController.Initialize(
                    _grid,
                    worldRenderer,
                    mainCam,
                    pos => uiController != null && uiController.IsPointerOverUI(pos),
                    worldSimulation != null ? worldSimulation.EntityManager : null
                );
            }

            if (uiController != null)
            {
                uiController.Initialize(this, worldSimulation, brushController, tilePalette);
            }
        }

        public void StartNewWorld(WorldSize size, string seedInput)
        {
            int dimension = size.GetDimension();
            int parsedSeed = WorldSaveSystem.ParseSeedString(seedInput, out string normalizedSeedText);

            worldWidth = dimension;
            worldHeight = dimension;
            generationConfig.seed = parsedSeed;
            CurrentSeedText = normalizedSeedText;

            _grid = new WorldGrid(dimension, dimension);
            _generator.Generate(_grid, generationConfig);

            ApplyGridToSubsystems(initialTick: 0, autoPlay: true);
            HasActiveSession = true;
            _wasPlayingBeforeMenu = true;

            SaveCurrentAsLastSession();
        }

        public bool ContinueLastWorld()
        {
            WorldSaveData data = WorldSaveSystem.LoadLastSession();
            return ApplyLoadedWorld(data);
        }

        public bool LoadWorldFromSlot(int slotIndex)
        {
            WorldSaveData data = WorldSaveSystem.LoadSlot(slotIndex);
            if (!ApplyLoadedWorld(data))
            {
                return false;
            }

            SaveCurrentAsLastSession();
            return true;
        }

        public void SaveCurrentWorldToSlot(int slotIndex)
        {
            if (!HasActiveSession || _grid == null)
            {
                return;
            }

            long tick = worldSimulation != null ? worldSimulation.CurrentTick : 0;
            WorldEntityManager em = worldSimulation != null ? worldSimulation.EntityManager : null;
            WorldSaveSystem.SaveToSlot(
                slotIndex, _grid, generationConfig.seed, CurrentSeedText, tick,
                em?.Villages, em?.Buildings, em?.Entities);
        }

        public void SaveCurrentAsLastSession()
        {
            if (!HasActiveSession || _grid == null)
            {
                return;
            }

            long tick = worldSimulation != null ? worldSimulation.CurrentTick : 0;
            WorldEntityManager em = worldSimulation != null ? worldSimulation.EntityManager : null;
            WorldSaveSystem.SaveLastSession(
                _grid, generationConfig.seed, CurrentSeedText, tick,
                em?.Villages, em?.Buildings, em?.Entities);
        }

        public void SetMenuOpenState(bool menuOpen)
        {
            if (cameraController != null)
            {
                cameraController.InputEnabled = !menuOpen;
            }

            if (brushController != null)
            {
                brushController.InputEnabled = !menuOpen;
            }

            if (_isMenuOpen == menuOpen)
            {
                return;
            }

            _isMenuOpen = menuOpen;

            if (worldSimulation == null || !HasActiveSession)
            {
                return;
            }

            if (menuOpen)
            {
                _wasPlayingBeforeMenu = worldSimulation.IsPlaying;
                worldSimulation.Pause();
                SaveCurrentAsLastSession();
            }
            else if (_wasPlayingBeforeMenu)
            {
                worldSimulation.Play();
            }
        }

        private bool ApplyLoadedWorld(WorldSaveData data)
        {
            if (data == null || data.rawTiles == null)
            {
                return false;
            }

            worldWidth = data.width;
            worldHeight = data.height;
            generationConfig.seed = data.seed;
            CurrentSeedText = string.IsNullOrEmpty(data.seedText) ? data.seed.ToString() : data.seedText;

            _grid = new WorldGrid(data.width, data.height);
            _grid.LoadRawBytes(data.rawTiles, data.rawBiomes, data.rawProps, data.rawPropStages, data.rawRoads);

            ApplyGridToSubsystems(
                initialTick: data.currentTick,
                autoPlay: true,
                savedVillages: data.villages,
                savedBuildings: data.buildings,
                savedEntities: data.entities);
            HasActiveSession = true;
            _wasPlayingBeforeMenu = true;
            return true;
        }

        private void ApplyGridToSubsystems(
            long initialTick,
            bool autoPlay,
            System.Collections.Generic.IReadOnlyList<VillageData> savedVillages = null,
            System.Collections.Generic.IReadOnlyList<WorldBuilding> savedBuildings = null,
            System.Collections.Generic.IReadOnlyList<WorldEntity> savedEntities = null)
        {
            worldRenderer?.Initialize(_grid, tilePalette);
            worldSimulation?.Initialize(
                _grid,
                tileRuleSet,
                tilePalette,
                generationConfig.seed,
                initialTick,
                forcePlayState: autoPlay,
                savedVillages: savedVillages,
                savedBuildings: savedBuildings,
                savedEntities: savedEntities);
            worldRenderer?.BindEntityManager(worldSimulation?.EntityManager);
            cameraController?.CenterOnWorld(_grid.Width, _grid.Height);
            brushController?.SetGrid(_grid, worldSimulation != null ? worldSimulation.EntityManager : null);
        }

        private void OnApplicationQuit()
        {
            SaveCurrentAsLastSession();
        }

        private void OnDisable()
        {
            // Asegura el autoguardado también al detener el botón Play en el Editor de Unity
            SaveCurrentAsLastSession();
        }
    }
}
