using System;
using System.Collections.Generic;
using NewWorld.Core;
using NewWorld.Data;
using NewWorld.InputSystem;
using NewWorld.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace NewWorld.UI
{
    /// <summary>
    /// Controlador principal de interfaz pixel-art:
    /// - Barra superior: Play/Pausa, selector de velocidades (x1, x2, x5, x10), paso +1, Tick, Cajón y Menú.
    /// - Barra inferior con dos pestañas: Terreno y Biomas.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class WorldUIController : MonoBehaviour
    {
        private const int PixelScale = PixelUIStyle.PixelScale;
        private const int SlotPixelSize = 22 * PixelScale; // 66x66 px
        private const int IconPixelSize = 16 * PixelScale; // 48x48 px

        [Header("Configuración de Panel y Sprites Pixel Art")]
        [SerializeField] private PanelSettings panelSettings;
        [SerializeField] private Sprite barFrameSprite;
        [SerializeField] private Sprite slotNormalSprite;
        [SerializeField] private Sprite slotSelectedSprite;

        private struct HotbarEntry
        {
            public BrushCategory category;
            public TileType terrainType;
            public BiomeType biomeType;
            public PropType propType;
            public EntitySpecies entitySpecies;
            public GodPowerType powerType;
            public string displayName;
            public Sprite icon;
            public Color32 primaryColor;
            public Color32 secondaryColor;
        }

        private UIDocument _uiDocument;
        private WorldBootstrap _bootstrap;
        private WorldSimulation _simulation;
        private TileBrushController _brush;
        private TilePalette _palette;

        private PixelUIStyle _style;
        private WorldMenuOverlay _menuOverlay;
        private VisualElement _hudLayer;
        private VisualElement _territoryLabelsLayer;
        private VisualElement _inspectorPanel;
        private Label _inspectorTitle;
        private Label _inspectorBody;
        private VisualElement _hotbarContainer;

        private WorldEntity _inspectedEntity;
        private VillageData _inspectedVillage;
        private readonly List<Label> _villageNameLabels = new List<Label>();

        private VisualElement _playPauseBtn;
        private Label _playPauseLabel;
        private Label _tickLabel;
        private Label _populationLabel;
        private Label _materialTitleLabel;
        private Label _brushSizeLabel;

        private VisualElement _terrainTabBtn;
        private Label _terrainTabLabel;
        private VisualElement _biomesTabBtn;
        private Label _biomesTabLabel;
        private VisualElement _ecosystemTabBtn;
        private Label _ecosystemTabLabel;
        private VisualElement _creaturesTabBtn;
        private Label _creaturesTabLabel;
        private VisualElement _powersTabBtn;
        private Label _powersTabLabel;
        private VisualElement _inspectToggleBtn;
        private Label _inspectToggleLabel;
        private VisualElement _territoriesToggleBtn;
        private Label _territoriesToggleLabel;

        private readonly Dictionary<int, (VisualElement btn, Label label)> _speedButtons =
            new Dictionary<int, (VisualElement btn, Label label)>();

        private BrushCategory _activeTab = BrushCategory.Terrain;
        private TileType _selectedTerrain = TileType.Dirt;
        private BiomeType _selectedBiome = BiomeType.Forest;
        private PropType _selectedProp = PropType.Tree;
        private EntitySpecies _selectedSpecies = EntitySpecies.Human;
        private GodPowerType _selectedPower = GodPowerType.Rain;
        private int _hoveredSlotIndex = -1;

        private readonly List<HotbarEntry> _currentEntries = new List<HotbarEntry>();
        private readonly List<VisualElement> _slotElements = new List<VisualElement>();

        public void Initialize(
            WorldBootstrap bootstrap,
            WorldSimulation simulation,
            TileBrushController brush,
            TilePalette palette)
        {
            UnbindEvents();

            _bootstrap = bootstrap;
            _simulation = simulation;
            _brush = brush;
            _palette = palette;

            _uiDocument = GetComponent<UIDocument>();
            EnsurePanelAndSpritesReady();

            _style = new PixelUIStyle(barFrameSprite, slotNormalSprite, slotSelectedSprite);
            _menuOverlay?.Dispose();
            _menuOverlay = new WorldMenuOverlay(_bootstrap, _style, OnMenuVisibilityChanged);

            if (_brush != null)
            {
                _selectedTerrain = _brush.SelectedTile;
                _selectedBiome = _brush.SelectedBiome;
                _selectedProp = _brush.SelectedProp;
                _selectedSpecies = _brush.SelectedSpecies;
                _selectedPower = _brush.SelectedPower;
                _activeTab = _brush.ActiveCategory;
            }

            BuildUI();
            BindEvents();

            RefreshSimulationControls();
            UpdateTickLabel(_simulation != null ? _simulation.CurrentTick : 0);
            SwitchTab(_activeTab);

            // Al iniciar el juego, abrir siempre el Menú Principal
            _menuOverlay.OpenMainMenu();
        }

        private void EnsurePanelAndSpritesReady()
        {
#if UNITY_EDITOR
            if (panelSettings == null)
            {
                panelSettings = UnityEditor.AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/ScriptableObjects/MainPanelSettings.asset");
            }
            if (barFrameSprite == null)
            {
                barFrameSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/bar_frame.png");
            }
            if (slotNormalSprite == null)
            {
                slotNormalSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/slot_normal.png");
            }
            if (slotSelectedSprite == null)
            {
                slotSelectedSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/slot_selected.png");
            }
#endif
            if (_uiDocument.panelSettings == null)
            {
                if (panelSettings == null)
                {
                    panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
                    panelSettings.scaleMode = PanelScaleMode.ConstantPixelSize;
                    panelSettings.referenceResolution = new Vector2Int(1920, 1080);
                }
                _uiDocument.panelSettings = panelSettings;
            }
        }

        private void Update()
        {
            if (UnityEngine.Input.GetKeyDown(KeyCode.Escape))
            {
                if (_menuOverlay != null && _menuOverlay.IsVisible)
                {
                    _menuOverlay.HandleEscapeKey();
                }
                else if (_bootstrap != null && _bootstrap.HasActiveSession)
                {
                    _menuOverlay?.OpenMainMenu();
                }
                return;
            }

            if (_menuOverlay != null && _menuOverlay.IsVisible)
            {
                return;
            }

            if (UnityEngine.Input.GetKeyDown(KeyCode.Space))
            {
                _simulation?.TogglePlayPause();
            }

            if (UnityEngine.Input.GetKeyDown(KeyCode.Tab))
            {
                BrushCategory nextTab = _activeTab switch
                {
                    BrushCategory.Terrain => BrushCategory.Biome,
                    BrushCategory.Biome => BrushCategory.Ecosystem,
                    BrushCategory.Ecosystem => BrushCategory.Creatures,
                    BrushCategory.Creatures => BrushCategory.Powers,
                    _ => BrushCategory.Terrain
                };
                SwitchTab(nextTab);
            }

            if (UnityEngine.Input.GetKeyDown(KeyCode.T))
            {
                ToggleTerritoriesOverlay();
            }

            if (UnityEngine.Input.GetKeyDown(KeyCode.I))
            {
                ToggleInspectMode();
            }

            int count = Mathf.Min(_currentEntries.Count, 9);
            for (int i = 0; i < count; i++)
            {
                if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha1 + i))
                {
                    SelectSlotByIndex(i);
                }
            }
        }

        public bool IsPointerOverUI(Vector2 screenPosition)
        {
            if (_menuOverlay != null && _menuOverlay.IsVisible)
            {
                return true;
            }

            if (_uiDocument == null || _uiDocument.rootVisualElement == null || _uiDocument.rootVisualElement.panel == null)
            {
                return false;
            }

            VisualElement root = _uiDocument.rootVisualElement;
            Vector2 panelPos = RuntimePanelUtils.ScreenToPanel(
                root.panel,
                new Vector2(screenPosition.x, Screen.height - screenPosition.y)
            );
            VisualElement picked = root.panel.Pick(panelPos);
            return picked != null && picked != root && picked != _hudLayer && picked != _territoryLabelsLayer && root.Contains(picked);
        }

        private void LateUpdate()
        {
            UpdateFloatingVillageLabels();
        }

        private void BuildUI()
        {
            VisualElement root = _uiDocument.rootVisualElement;
            if (root == null)
            {
                return;
            }

            root.Clear();
            root.pickingMode = PickingMode.Ignore;
            root.style.flexGrow = 1f;
            root.style.width = Length.Percent(100);
            root.style.height = Length.Percent(100);

            _territoryLabelsLayer = new VisualElement();
            _territoryLabelsLayer.pickingMode = PickingMode.Ignore;
            _territoryLabelsLayer.style.position = Position.Absolute;
            _territoryLabelsLayer.style.left = 0;
            _territoryLabelsLayer.style.right = 0;
            _territoryLabelsLayer.style.top = 0;
            _territoryLabelsLayer.style.bottom = 0;
            _villageNameLabels.Clear();

            _hudLayer = new VisualElement();
            _hudLayer.pickingMode = PickingMode.Ignore;
            _hudLayer.style.flexGrow = 1f;
            _hudLayer.style.width = Length.Percent(100);
            _hudLayer.style.height = Length.Percent(100);
            _hudLayer.style.flexDirection = FlexDirection.Column;
            _hudLayer.style.justifyContent = Justify.SpaceBetween;
            _hudLayer.style.paddingTop = 12;
            _hudLayer.style.paddingBottom = 14;
            _hudLayer.style.paddingLeft = 12;
            _hudLayer.style.paddingRight = 12;

            BuildTopControlBar(_hudLayer);
            BuildInspectorPanel(_hudLayer);
            BuildBottomMaterialDock(_hudLayer);

            root.Add(_territoryLabelsLayer);
            root.Add(_hudLayer);
            root.Add(_menuOverlay.RootElement);
        }

        private void BuildInspectorPanel(VisualElement parent)
        {
            _inspectorPanel = _style.CreateFramePanel(paddingHorizontal: 14, paddingVertical: 12);
            _inspectorPanel.style.position = Position.Absolute;
            _inspectorPanel.style.right = 14;
            _inspectorPanel.style.top = 68;
            _inspectorPanel.style.width = 250;
            _inspectorPanel.style.display = DisplayStyle.None;

            VisualElement topBar = new VisualElement();
            topBar.style.flexDirection = FlexDirection.Row;
            topBar.style.justifyContent = Justify.SpaceBetween;
            topBar.style.alignItems = Align.Center;
            topBar.style.marginBottom = 6;

            _inspectorTitle = PixelUIStyle.CreateLabel("Inspector", 14, PixelUIStyle.GoldText);
            topBar.Add(_inspectorTitle);

            VisualElement closeBtn = _style.CreateButton("X", CloseInspector, out _, fontSize: 11, padH: 6, padV: 2);
            topBar.Add(closeBtn);
            _inspectorPanel.Add(topBar);

            _inspectorBody = PixelUIStyle.CreateLabel("", 12, PixelUIStyle.CreamText);
            _inspectorBody.style.whiteSpace = WhiteSpace.Normal;
            _inspectorPanel.Add(_inspectorBody);

            parent.Add(_inspectorPanel);
        }

        private void BuildTopControlBar(VisualElement parent)
        {
            VisualElement topRow = new VisualElement();
            topRow.pickingMode = PickingMode.Ignore;
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.justifyContent = Justify.SpaceBetween;
            topRow.style.alignItems = Align.FlexStart;
            topRow.style.width = Length.Percent(100);

            // Izquierda: Play/Pausa + Velocidades (x1, x2, x5, x10) + Paso +1 + Tick
            VisualElement simBar = _style.CreateFramePanel(paddingHorizontal: 14, paddingVertical: 10);
            simBar.style.flexDirection = FlexDirection.Row;
            simBar.style.alignItems = Align.Center;

            _playPauseBtn = _style.CreateButton(
                "Pausar",
                () => _simulation?.TogglePlayPause(),
                out _playPauseLabel,
                fontSize: 12,
                padH: 10,
                padV: 5);
            _playPauseBtn.style.minWidth = 78;
            _playPauseBtn.style.marginRight = 6;
            simBar.Add(_playPauseBtn);

            _speedButtons.Clear();
            int[] presets = WorldSimulation.SpeedPresets;
            for (int i = 0; i < presets.Length; i++)
            {
                int mult = presets[i];
                VisualElement speedBtn = _style.CreateButton(
                    $"x{mult}",
                    () => _simulation?.SetSpeedMultiplier(mult, autoResume: true),
                    out Label speedLbl,
                    fontSize: 12,
                    padH: 8,
                    padV: 5);
                speedBtn.style.marginRight = 4;
                _speedButtons[mult] = (speedBtn, speedLbl);
                simBar.Add(speedBtn);
            }

            VisualElement stepBtn = _style.CreateButton(
                "+1",
                () =>
                {
                    _simulation?.Pause();
                    _simulation?.StepSingleTick();
                },
                out _,
                fontSize: 12,
                padH: 9,
                padV: 5);
            stepBtn.style.marginLeft = 2;
            stepBtn.style.marginRight = 8;
            simBar.Add(stepBtn);

            _tickLabel = PixelUIStyle.CreateLabel("Tick: 0", 13, PixelUIStyle.CreamText);
            _tickLabel.style.minWidth = 68;
            simBar.Add(_tickLabel);

            _populationLabel = PixelUIStyle.CreateLabel("", 12, PixelUIStyle.GoldText);
            _populationLabel.style.marginLeft = 8;
            simBar.Add(_populationLabel);

            topRow.Add(simBar);

            // Derecha: Acceso rápido al Cajón de Mundos y al Menú Principal
            VisualElement menuBar = _style.CreateFramePanel(paddingHorizontal: 14, paddingVertical: 10);
            menuBar.style.flexDirection = FlexDirection.Row;
            menuBar.style.alignItems = Align.Center;

            VisualElement drawerBtn = _style.CreateButton(
                "Cajón de Mundos",
                () => _menuOverlay?.OpenDrawerDirectly(),
                out _,
                fontSize: 12,
                padH: 12,
                padV: 5);
            drawerBtn.style.marginRight = 6;
            menuBar.Add(drawerBtn);

            VisualElement mainMenuBtn = _style.CreateButton(
                "Menú",
                () => _menuOverlay?.OpenMainMenu(),
                out _,
                fontSize: 12,
                padH: 12,
                padV: 5);
            menuBar.Add(mainMenuBtn);

            topRow.Add(menuBar);
            parent.Add(topRow);
        }

        private void BuildBottomMaterialDock(VisualElement parent)
        {
            VisualElement bottomContainer = new VisualElement();
            bottomContainer.pickingMode = PickingMode.Ignore;
            bottomContainer.style.flexDirection = FlexDirection.Column;
            bottomContainer.style.alignItems = Align.Center;
            bottomContainer.style.alignSelf = Align.Center;

            // Cabecera compacta con las dos pestañas (Terreno | Biomas), nombre del pincel y radio
            VisualElement headerRow = _style.CreateFramePanel(paddingHorizontal: 14, paddingVertical: 8);
            headerRow.style.flexDirection = FlexDirection.Row;
            headerRow.style.alignItems = Align.Center;
            headerRow.style.marginBottom = 6;

            _terrainTabBtn = CreateTabButton("Terreno", BrushCategory.Terrain, out _terrainTabLabel);
            _terrainTabBtn.style.marginRight = 4;
            headerRow.Add(_terrainTabBtn);

            _biomesTabBtn = CreateTabButton("Biomas", BrushCategory.Biome, out _biomesTabLabel);
            _biomesTabBtn.style.marginRight = 4;
            headerRow.Add(_biomesTabBtn);

            _ecosystemTabBtn = CreateTabButton("Ecosistema", BrushCategory.Ecosystem, out _ecosystemTabLabel);
            _ecosystemTabBtn.style.marginRight = 4;
            headerRow.Add(_ecosystemTabBtn);

            _creaturesTabBtn = CreateTabButton("Criaturas", BrushCategory.Creatures, out _creaturesTabLabel);
            _creaturesTabBtn.style.marginRight = 4;
            headerRow.Add(_creaturesTabBtn);

            _powersTabBtn = CreateTabButton("Poderes", BrushCategory.Powers, out _powersTabLabel);
            _powersTabBtn.style.marginRight = 8;
            headerRow.Add(_powersTabBtn);

            _inspectToggleBtn = _style.CreateButton(
                "Inspeccionar",
                ToggleInspectMode,
                out _inspectToggleLabel,
                fontSize: 11,
                padH: 8,
                padV: 5);
            _inspectToggleBtn.style.marginRight = 4;
            headerRow.Add(_inspectToggleBtn);

            _territoriesToggleBtn = _style.CreateButton(
                "Territorios",
                ToggleTerritoriesOverlay,
                out _territoriesToggleLabel,
                fontSize: 11,
                padH: 8,
                padV: 5);
            _territoriesToggleBtn.style.marginRight = 8;
            headerRow.Add(_territoriesToggleBtn);
            RefreshTerritoriesButtonState();
            RefreshInspectButtonState();

            _materialTitleLabel = PixelUIStyle.CreateLabel("Tierra", 14, PixelUIStyle.GoldText);
            _materialTitleLabel.style.minWidth = 148;
            _materialTitleLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _materialTitleLabel.style.marginRight = 12;
            headerRow.Add(_materialTitleLabel);

            VisualElement minusBtn = CreateMiniRadiusButton("-", () => _brush?.SetRadius(_brush.BrushRadius - 1));
            headerRow.Add(minusBtn);

            int currentRadius = _brush != null ? _brush.BrushRadius : 4;
            _brushSizeLabel = PixelUIStyle.CreateLabel($"Pincel: {currentRadius}", 12, PixelUIStyle.CreamText);
            _brushSizeLabel.style.marginLeft = 5;
            _brushSizeLabel.style.marginRight = 5;
            _brushSizeLabel.style.minWidth = 70;
            _brushSizeLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            headerRow.Add(_brushSizeLabel);

            VisualElement plusBtn = CreateMiniRadiusButton("+", () => _brush?.SetRadius(_brush.BrushRadius + 1));
            plusBtn.style.marginRight = 0;
            headerRow.Add(plusBtn);

            bottomContainer.Add(headerRow);

            _hotbarContainer = _style.CreateFramePanel(paddingHorizontal: 18, paddingVertical: 15);
            _hotbarContainer.style.flexDirection = FlexDirection.Row;
            _hotbarContainer.style.alignItems = Align.Center;
            _hotbarContainer.style.justifyContent = Justify.Center;
            _hotbarContainer.style.minWidth = 534;

            bottomContainer.Add(_hotbarContainer);
            parent.Add(bottomContainer);
        }

        private VisualElement CreateTabButton(string text, BrushCategory targetCategory, out Label label)
        {
            VisualElement btn = new VisualElement();
            btn.pickingMode = PickingMode.Position;
            btn.style.paddingLeft = 12;
            btn.style.paddingRight = 12;
            btn.style.paddingTop = 5;
            btn.style.paddingBottom = 5;
            btn.style.alignItems = Align.Center;
            btn.style.justifyContent = Justify.Center;

            label = PixelUIStyle.CreateLabel(text, 12, PixelUIStyle.CreamText);
            label.pickingMode = PickingMode.Ignore;
            btn.Add(label);

            btn.RegisterCallback<ClickEvent>(_ => SwitchTab(targetCategory));
            btn.RegisterCallback<PointerEnterEvent>(_ => _style.ApplyButtonFrame(btn, useGold: true));
            btn.RegisterCallback<PointerLeaveEvent>(_ => _style.ApplyButtonFrame(btn, useGold: _activeTab == targetCategory));

            return btn;
        }

        private void SwitchTab(BrushCategory tab)
        {
            _activeTab = tab;
            _hoveredSlotIndex = -1;

            if (_brush != null)
            {
                _brush.InspectMode = false;
                _brush.ActiveCategory = tab;
                _brush.SelectedTile = _selectedTerrain;
                _brush.SelectedBiome = _selectedBiome;
                _brush.SelectedProp = _selectedProp;
                _brush.SelectedSpecies = _selectedSpecies;
                _brush.SelectedPower = _selectedPower;
            }

            RefreshInspectButtonState();
            RefreshTabVisualStates();
            RebuildHotbarSlots();
            UpdateMaterialTitle();
            RefreshSlotVisualStates();
        }

        private void ToggleInspectMode()
        {
            if (_brush == null) return;
            _brush.InspectMode = !_brush.InspectMode;
            if (!_brush.InspectMode)
            {
                CloseInspector();
            }
            RefreshInspectButtonState();
            UpdateMaterialTitle();
        }

        private void RefreshInspectButtonState()
        {
            bool active = _brush != null && _brush.InspectMode;
            ApplyTabHighlight(_inspectToggleBtn, _inspectToggleLabel, active);
        }

        private void CloseInspector()
        {
            _inspectedEntity = null;
            _inspectedVillage = null;
            if (_inspectorPanel != null)
            {
                _inspectorPanel.style.display = DisplayStyle.None;
            }
        }

        private void OnInspectTargetPicked(WorldEntity entity, VillageData village)
        {
            _inspectedEntity = entity;
            _inspectedVillage = village;
            RefreshInspectorContents();
        }

        private void RefreshInspectorContents()
        {
            if (_inspectorPanel == null || _inspectorTitle == null || _inspectorBody == null) return;

            if (_inspectedEntity != null && !_inspectedEntity.IsAlive)
            {
                _inspectedEntity = null;
            }

            if (_inspectedEntity == null && _inspectedVillage == null)
            {
                _inspectorPanel.style.display = DisplayStyle.None;
                return;
            }

            _inspectorPanel.style.display = DisplayStyle.Flex;

            if (_inspectedEntity != null)
            {
                WorldEntity e = _inspectedEntity;
                if (e.species == EntitySpecies.Human)
                {
                    string roleTitle = e.hasIronWeapon || e.hasIronArmor
                        ? (e.isFemale ? "Guerrera de Hierro" : "Guerrero de Hierro")
                        : (e.hasCopperWeapon || e.hasCopperArmor
                            ? (e.isFemale ? "Guerrera de Cobre" : "Guerrero de Cobre")
                            : (e.IsAdult ? (e.isFemale ? "Aldeana" : "Aldeano") : "Niño/a"));
                    string vilName = _inspectedVillage != null ? _inspectedVillage.name : "Nómada";
                    _inspectorTitle.text = $"{roleTitle}";

                    string gear = e.hasIronWeapon || e.hasIronArmor
                        ? "Hierro"
                        : (e.hasCopperWeapon || e.hasCopperArmor ? "Cobre" : "Ninguno");

                    _inspectorBody.text =
                        $"Aldea: {vilName}\n" +
                        $"Edad: {Mathf.FloorToInt(e.age)} años\n" +
                        $"Vida: {Mathf.CeilToInt(e.hp)} / {Mathf.CeilToInt(e.maxHp)}\n" +
                        $"Hambre: {Mathf.RoundToInt(e.hunger)}%\n" +
                        $"Equipo: {gear}\n" +
                        $"Acción: {TranslateTask(e.task)}";
                }
                else
                {
                    string spName = e.species switch
                    {
                        EntitySpecies.Chicken => "Gallina",
                        EntitySpecies.Cow => "Vaca",
                        EntitySpecies.Wolf => "Lobo",
                        _ => "Animal"
                    };
                    _inspectorTitle.text = spName;
                    string origin = e.homeBuildingId >= 0 ? "De establo" : "Salvaje";
                    _inspectorBody.text =
                        $"Tipo: {origin}\n" +
                        $"Edad: {Mathf.FloorToInt(e.age)} años\n" +
                        $"Vida: {Mathf.CeilToInt(e.hp)} / {Mathf.CeilToInt(e.maxHp)}\n" +
                        $"Hambre: {Mathf.RoundToInt(e.hunger)}%\n" +
                        $"Estado: {TranslateTask(e.task)}";
                }
                return;
            }

            if (_inspectedVillage != null && _simulation != null && _simulation.EntityManager != null)
            {
                VillageData v = _inspectedVillage;
                _simulation.EntityManager.GetVillageSummary(
                    v.id, out int pop, out int housing, out int houses, out int stoneHouses,
                    out int stables, out bool hasForge, out bool hasCastle);

                _inspectorTitle.text = $"Aldea {v.name}";
                _inspectorTitle.style.color = new StyleColor((Color)v.bannerColor);
                _inspectorBody.text =
                    $"Población: {pop} / {housing}\n" +
                    $"Casas: {houses} (Piedra: {stoneHouses})\n" +
                    $"Establos: {stables}\n" +
                    $"Forja: {(hasForge ? "Sí" : "No")}  •  Castillo: {(hasCastle ? "Sí" : "No")}\n" +
                    $"Madera: {v.wood}  •  Comida: {v.food}\n" +
                    $"Piedra: {v.stone}  •  Cobre: {v.copper}  •  Hierro: {v.iron}";
            }
        }

        private static string TranslateTask(EntityTask task)
        {
            return task switch
            {
                EntityTask.ChopWood => "Talando árboles",
                EntityTask.GatherFood => "Recolectando frutos",
                EntityTask.MineMineral => "Picando minerales",
                EntityTask.BuildHut => "Construyendo",
                EntityTask.DeliverResource => "Llevando recursos",
                EntityTask.DefendVillage => "Defendiendo aldea",
                EntityTask.RaidVillage => "Atacando aldea rival",
                EntityTask.FoundSubVillage => "Fundando subaldea",
                EntityTask.Rest => "Descansando",
                EntityTask.Flee => "Huyendo",
                EntityTask.Hunt => "Cazando",
                _ => "Paseando"
            };
        }

        private void UpdateFloatingVillageLabels()
        {
            if (_territoryLabelsLayer == null || _uiDocument == null || _uiDocument.rootVisualElement == null) return;

            bool show = _bootstrap != null && _bootstrap.ShowTerritories &&
                        (_menuOverlay == null || !_menuOverlay.IsVisible) &&
                        _simulation != null && _simulation.EntityManager != null;

            _territoryLabelsLayer.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;

            Camera cam = Camera.main;
            IPanel panel = _uiDocument.rootVisualElement.panel;
            if (cam == null || panel == null) return;

            IReadOnlyList<VillageData> villages = _simulation.EntityManager.Villages;
            while (_villageNameLabels.Count < villages.Count)
            {
                Label lbl = PixelUIStyle.CreateLabel("", 13, PixelUIStyle.GoldText);
                lbl.pickingMode = PickingMode.Ignore;
                lbl.style.position = Position.Absolute;
                lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                lbl.style.backgroundColor = new Color(0.06f, 0.08f, 0.12f, 0.65f);
                lbl.style.paddingLeft = 6;
                lbl.style.paddingRight = 6;
                lbl.style.paddingTop = 2;
                lbl.style.paddingBottom = 2;
                _territoryLabelsLayer.Add(lbl);
                _villageNameLabels.Add(lbl);
            }

            for (int i = 0; i < _villageNameLabels.Count; i++)
            {
                Label lbl = _villageNameLabels[i];
                if (i >= villages.Count)
                {
                    lbl.style.display = DisplayStyle.None;
                    continue;
                }

                VillageData v = villages[i];
                _simulation.EntityManager.GetVillageSummary(v.id, out int pop, out _, out _, out _, out _, out _, out _);
                Vector3 screen = cam.WorldToScreenPoint(new Vector3(v.centerX + 0.5f, v.centerY + 3.2f, 0f));
                if (screen.z < 0f)
                {
                    lbl.style.display = DisplayStyle.None;
                    continue;
                }

                Vector2 panelPos = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screen.x, Screen.height - screen.y));
                lbl.style.display = DisplayStyle.Flex;
                lbl.text = $"{v.name} ({pop})";
                lbl.style.color = new StyleColor((Color)v.bannerColor);
                lbl.style.left = panelPos.x - 45f;
                lbl.style.top = panelPos.y - 12f;
            }
        }

        private void ToggleTerritoriesOverlay()
        {
            if (_bootstrap == null) return;
            _bootstrap.ShowTerritories = !_bootstrap.ShowTerritories;
            RefreshTerritoriesButtonState();
        }

        private void RefreshTerritoriesButtonState()
        {
            bool active = _bootstrap != null && _bootstrap.ShowTerritories;
            ApplyTabHighlight(_territoriesToggleBtn, _territoriesToggleLabel, active);
        }

        private void RefreshTabVisualStates()
        {
            ApplyTabHighlight(_terrainTabBtn, _terrainTabLabel, _activeTab == BrushCategory.Terrain);
            ApplyTabHighlight(_biomesTabBtn, _biomesTabLabel, _activeTab == BrushCategory.Biome);
            ApplyTabHighlight(_ecosystemTabBtn, _ecosystemTabLabel, _activeTab == BrushCategory.Ecosystem);
            ApplyTabHighlight(_creaturesTabBtn, _creaturesTabLabel, _activeTab == BrushCategory.Creatures);
            ApplyTabHighlight(_powersTabBtn, _powersTabLabel, _activeTab == BrushCategory.Powers);
        }

        private void ApplyTabHighlight(VisualElement btn, Label lbl, bool active)
        {
            if (btn == null || lbl == null)
            {
                return;
            }

            _style.ApplyButtonFrame(btn, useGold: active);
            lbl.style.color = new StyleColor((Color)(active ? PixelUIStyle.GoldText : PixelUIStyle.CreamText));
        }

        private void RebuildHotbarSlots()
        {
            if (_hotbarContainer == null)
            {
                return;
            }

            _hotbarContainer.Clear();
            _currentEntries.Clear();
            _slotElements.Clear();

            if (_palette == null)
            {
                return;
            }

            if (_activeTab == BrushCategory.Terrain && _palette.Definitions != null)
            {
                IReadOnlyList<TileDefinition> defs = _palette.Definitions;
                for (int i = 0; i < defs.Count; i++)
                {
                    TileDefinition def = defs[i];
                    _currentEntries.Add(new HotbarEntry
                    {
                        category = BrushCategory.Terrain,
                        terrainType = def.type,
                        displayName = string.IsNullOrEmpty(def.displayName) ? def.type.ToString() : def.displayName,
                        icon = def.icon,
                        primaryColor = def.color,
                        secondaryColor = def.color
                    });
                }
            }
            else if (_activeTab == BrushCategory.Biome && _palette.BiomeDefinitions != null)
            {
                IReadOnlyList<BiomeDefinition> bDefs = _palette.BiomeDefinitions;
                for (int i = 0; i < bDefs.Count; i++)
                {
                    BiomeDefinition bDef = bDefs[i];
                    _currentEntries.Add(new HotbarEntry
                    {
                        category = BrushCategory.Biome,
                        biomeType = bDef.type,
                        displayName = string.IsNullOrEmpty(bDef.displayName) ? bDef.type.ToString() : bDef.displayName,
                        icon = bDef.icon,
                        primaryColor = bDef.highlandColor,
                        secondaryColor = bDef.lowlandColor
                    });
                }
            }
            else if (_activeTab == BrushCategory.Ecosystem && _palette.PropDefinitions != null)
            {
                IReadOnlyList<PropDefinition> pDefs = _palette.PropDefinitions;
                for (int i = 0; i < pDefs.Count; i++)
                {
                    PropDefinition pDef = pDefs[i];
                    _currentEntries.Add(new HotbarEntry
                    {
                        category = BrushCategory.Ecosystem,
                        propType = pDef.type,
                        displayName = string.IsNullOrEmpty(pDef.displayName) ? pDef.type.ToString() : pDef.displayName,
                        icon = pDef.icon,
                        primaryColor = pDef.mapTintColor,
                        secondaryColor = pDef.mapTintColor
                    });
                }
            }
            else if (_activeTab == BrushCategory.Creatures && _palette.EntityDefinitions != null)
            {
                IReadOnlyList<EntitySpeciesDefinition> eDefs = _palette.EntityDefinitions;
                for (int i = 0; i < eDefs.Count; i++)
                {
                    EntitySpeciesDefinition eDef = eDefs[i];
                    _currentEntries.Add(new HotbarEntry
                    {
                        category = BrushCategory.Creatures,
                        entitySpecies = eDef.species,
                        displayName = string.IsNullOrEmpty(eDef.displayName) ? eDef.species.ToString() : eDef.displayName,
                        icon = eDef.icon,
                        primaryColor = eDef.primaryColor,
                        secondaryColor = eDef.secondaryColor
                    });
                }
            }
            else if (_activeTab == BrushCategory.Powers && _palette.PowerDefinitions != null)
            {
                IReadOnlyList<GodPowerDefinition> pwDefs = _palette.PowerDefinitions;
                for (int i = 0; i < pwDefs.Count; i++)
                {
                    GodPowerDefinition pw = pwDefs[i];
                    _currentEntries.Add(new HotbarEntry
                    {
                        category = BrushCategory.Powers,
                        powerType = pw.power,
                        displayName = string.IsNullOrEmpty(pw.displayName) ? pw.power.ToString() : pw.displayName,
                        icon = pw.icon,
                        primaryColor = pw.primaryColor,
                        secondaryColor = pw.secondaryColor
                    });
                }
            }

            for (int i = 0; i < _currentEntries.Count; i++)
            {
                bool isLast = i == _currentEntries.Count - 1;
                VisualElement slot = CreateHotbarSlot(_currentEntries[i], i, isLast);
                _slotElements.Add(slot);
                _hotbarContainer.Add(slot);
            }
        }

        private VisualElement CreateHotbarSlot(HotbarEntry entry, int slotIndex, bool isLast)
        {
            int capturedIndex = slotIndex;

            VisualElement slot = new VisualElement();
            slot.pickingMode = PickingMode.Position;
            slot.style.width = SlotPixelSize;
            slot.style.height = SlotPixelSize;
            slot.style.marginRight = isLast ? 0 : 6;
            slot.style.alignItems = Align.Center;
            slot.style.justifyContent = Justify.Center;
            _style.ApplyExactSlotSprite(slot, selected: false);

            VisualElement icon = new VisualElement();
            icon.pickingMode = PickingMode.Ignore;
            icon.style.width = IconPixelSize;
            icon.style.height = IconPixelSize;

            if (entry.icon != null)
            {
                icon.style.backgroundImage = new StyleBackground(entry.icon);
            }
            else
            {
                // Respaldo visual bicolor limpio si aún no hubiera cargado el sprite
                icon.style.flexDirection = FlexDirection.Column;
                VisualElement topHalf = new VisualElement { pickingMode = PickingMode.Ignore };
                topHalf.style.flexGrow = 1f;
                topHalf.style.backgroundColor = new StyleColor((Color)new Color32(entry.primaryColor.r, entry.primaryColor.g, entry.primaryColor.b, 255));
                VisualElement bottomHalf = new VisualElement { pickingMode = PickingMode.Ignore };
                bottomHalf.style.flexGrow = 1f;
                bottomHalf.style.backgroundColor = new StyleColor((Color)new Color32(entry.secondaryColor.r, entry.secondaryColor.g, entry.secondaryColor.b, 255));
                icon.Add(topHalf);
                icon.Add(bottomHalf);
            }

            slot.Add(icon);

            int hotkeyNumber = slotIndex + 1;
            if (hotkeyNumber <= 9)
            {
                Label keyBadge = PixelUIStyle.CreateLabel(hotkeyNumber.ToString(), 10, new Color32(235, 232, 220, 220));
                keyBadge.pickingMode = PickingMode.Ignore;
                keyBadge.style.position = Position.Absolute;
                keyBadge.style.left = 6;
                keyBadge.style.top = 4;
                slot.Add(keyBadge);
            }

            slot.RegisterCallback<ClickEvent>(_ => SelectSlotByIndex(capturedIndex));
            slot.RegisterCallback<PointerEnterEvent>(_ =>
            {
                _hoveredSlotIndex = capturedIndex;
                UpdateMaterialTitle();
                RefreshSlotVisualStates();
            });
            slot.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (_hoveredSlotIndex == capturedIndex)
                {
                    _hoveredSlotIndex = -1;
                }
                UpdateMaterialTitle();
                RefreshSlotVisualStates();
            });

            return slot;
        }

        private void SelectSlotByIndex(int index)
        {
            if ((uint)index >= (uint)_currentEntries.Count)
            {
                return;
            }

            HotbarEntry entry = _currentEntries[index];
            switch (entry.category)
            {
                case BrushCategory.Terrain:
                    _selectedTerrain = entry.terrainType;
                    if (_brush != null)
                    {
                        _brush.ActiveCategory = BrushCategory.Terrain;
                        _brush.SelectedTile = _selectedTerrain;
                    }
                    break;

                case BrushCategory.Biome:
                    _selectedBiome = entry.biomeType;
                    if (_brush != null)
                    {
                        _brush.ActiveCategory = BrushCategory.Biome;
                        _brush.SelectedBiome = _selectedBiome;
                    }
                    break;

                case BrushCategory.Ecosystem:
                    _selectedProp = entry.propType;
                    if (_brush != null)
                    {
                        _brush.ActiveCategory = BrushCategory.Ecosystem;
                        _brush.SelectedProp = _selectedProp;
                    }
                    break;

                case BrushCategory.Creatures:
                    _selectedSpecies = entry.entitySpecies;
                    if (_brush != null)
                    {
                        _brush.InspectMode = false;
                        _brush.ActiveCategory = BrushCategory.Creatures;
                        _brush.SelectedSpecies = _selectedSpecies;
                    }
                    break;

                case BrushCategory.Powers:
                    _selectedPower = entry.powerType;
                    if (_brush != null)
                    {
                        _brush.InspectMode = false;
                        _brush.ActiveCategory = BrushCategory.Powers;
                        _brush.SelectedPower = _selectedPower;
                    }
                    break;
            }

            if (_brush != null) _brush.InspectMode = false;
            RefreshInspectButtonState();
            UpdateMaterialTitle();
            RefreshSlotVisualStates();
        }

        private bool IsEntrySelected(HotbarEntry entry)
        {
            return entry.category switch
            {
                BrushCategory.Terrain => entry.terrainType == _selectedTerrain,
                BrushCategory.Biome => entry.biomeType == _selectedBiome,
                BrushCategory.Ecosystem => entry.propType == _selectedProp,
                BrushCategory.Creatures => entry.entitySpecies == _selectedSpecies,
                BrushCategory.Powers => entry.powerType == _selectedPower,
                _ => false
            };
        }

        private void UpdateMaterialTitle()
        {
            if (_materialTitleLabel == null)
            {
                return;
            }

            if ((uint)_hoveredSlotIndex < (uint)_currentEntries.Count)
            {
                _materialTitleLabel.text = _currentEntries[_hoveredSlotIndex].displayName;
                return;
            }

            for (int i = 0; i < _currentEntries.Count; i++)
            {
                if (IsEntrySelected(_currentEntries[i]))
                {
                    _materialTitleLabel.text = _currentEntries[i].displayName;
                    return;
                }
            }
        }

        private void RefreshSlotVisualStates()
        {
            for (int i = 0; i < _slotElements.Count && i < _currentEntries.Count; i++)
            {
                bool isSelected = IsEntrySelected(_currentEntries[i]);
                bool isHovered = _hoveredSlotIndex == i;

                _style.ApplyExactSlotSprite(_slotElements[i], isSelected);

                float lift = isSelected ? -2 * PixelScale : (isHovered ? -1 * PixelScale : 0);
                _slotElements[i].style.top = lift;
            }
        }

        private VisualElement CreateMiniRadiusButton(string symbol, Action onClick)
        {
            VisualElement btn = _style.CreateButton(symbol, onClick, out _, fontSize: 12, padH: 0, padV: 0);
            btn.style.width = 26;
            btn.style.height = 26;
            btn.style.marginRight = 4;
            return btn;
        }

        private void OnMenuVisibilityChanged(bool menuVisible)
        {
            if (_hudLayer != null)
            {
                _hudLayer.style.display = menuVisible ? DisplayStyle.None : DisplayStyle.Flex;
            }
        }

        private void BindEvents()
        {
            if (_simulation != null)
            {
                _simulation.OnTickCompleted += UpdateTickLabel;
                _simulation.OnPlayStateChanged += OnSimulationStateChanged;
                _simulation.OnSpeedChanged += OnSimulationSpeedChanged;
            }

            if (_brush != null)
            {
                _brush.OnBrushRadiusChanged += OnBrushRadiusChanged;
                _brush.OnInspectTargetPicked += OnInspectTargetPicked;
            }
        }

        private void UnbindEvents()
        {
            if (_simulation != null)
            {
                _simulation.OnTickCompleted -= UpdateTickLabel;
                _simulation.OnPlayStateChanged -= OnSimulationStateChanged;
                _simulation.OnSpeedChanged -= OnSimulationSpeedChanged;
            }

            if (_brush != null)
            {
                _brush.OnBrushRadiusChanged -= OnBrushRadiusChanged;
                _brush.OnInspectTargetPicked -= OnInspectTargetPicked;
            }
        }

        private void OnDestroy()
        {
            UnbindEvents();
            _menuOverlay?.Dispose();
        }

        private void OnBrushRadiusChanged(int newRadius)
        {
            if (_brushSizeLabel != null)
            {
                _brushSizeLabel.text = $"Pincel: {newRadius}";
            }
        }

        private void OnSimulationStateChanged(bool _) => RefreshSimulationControls();
        private void OnSimulationSpeedChanged(int _) => RefreshSimulationControls();

        private void RefreshSimulationControls()
        {
            bool isPlaying = _simulation != null && _simulation.IsPlaying;
            int activeSpeed = _simulation != null ? _simulation.SpeedMultiplier : 1;

            if (_playPauseLabel != null)
            {
                _playPauseLabel.text = isPlaying ? "Pausar" : "Reanudar";
                _playPauseLabel.style.color = new StyleColor((Color)(!isPlaying ? PixelUIStyle.GoldText : PixelUIStyle.CreamText));
            }

            if (_playPauseBtn != null)
            {
                _style.ApplyButtonFrame(_playPauseBtn, useGold: !isPlaying);
            }

            foreach (KeyValuePair<int, (VisualElement btn, Label label)> kvp in _speedButtons)
            {
                bool isCurrentSpeed = kvp.Key == activeSpeed;
                bool highlightGold = isCurrentSpeed && isPlaying;
                _style.ApplyButtonFrame(kvp.Value.btn, useGold: highlightGold);
                kvp.Value.label.style.color = new StyleColor(
                    (Color)(isCurrentSpeed ? PixelUIStyle.GoldText : PixelUIStyle.CreamText));
            }
        }

        private void UpdateTickLabel(long tick)
        {
            if (_tickLabel != null)
            {
                _tickLabel.text = $"Tick: {tick}";
            }

            if (_populationLabel != null && _simulation != null && _simulation.EntityManager != null)
            {
                WorldEntityManager em = _simulation.EntityManager;
                if (em.HumanCount > 0 || em.AnimalCount > 0 || em.HutCount > 0 || em.StableCount > 0 || em.ForgeCount > 0 || em.CastleCount > 0)
                {
                    string extras = "";
                    if (em.ForgeCount > 0) extras += $"  Forjas: {em.ForgeCount}";
                    if (em.CastleCount > 0) extras += $"  Castillos: {em.CastleCount}";
                    _populationLabel.text = $"• Aldeas: {em.Villages.Count}  Hum: {em.HumanCount}  Ani: {em.AnimalCount}  Casas: {em.HutCount}  Establos: {em.StableCount}{extras}";
                }
                else
                {
                    _populationLabel.text = "";
                }
            }

            if (_inspectorPanel != null && _inspectorPanel.style.display == DisplayStyle.Flex)
            {
                RefreshInspectorContents();
            }
        }
    }
}
