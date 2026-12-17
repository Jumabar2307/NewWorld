using System;
using System.Collections.Generic;
using NewWorld.Core;
using NewWorld.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace NewWorld.UI
{
    /// <summary>
    /// Gestiona las tres pantallas de menú en pixel-art:
    /// 1) Menú Principal, 2) Crear Mundo Nuevo (tamaño y semilla), 3) Cajón de Mundos (6 huecos).
    /// </summary>
    public class WorldMenuOverlay
    {
        private enum ScreenState
        {
            MainMenu,
            CreateNewWorld,
            WorldDrawer,
            Settings,
            Controls
        }

        private readonly WorldBootstrap _bootstrap;
        private readonly PixelUIStyle _style;
        private readonly Action<bool> _onVisibilityChanged;

        private readonly VisualElement _backdrop;
        private readonly List<Texture2D> _activeThumbnails = new List<Texture2D>();

        private ScreenState _currentScreen = ScreenState.MainMenu;
        private WorldSize _selectedSize = WorldSize.Medium;
        private string _pendingSeedText;
        private bool _drawerOpenedDirectlyFromHUD;

        public bool IsVisible { get; private set; }
        public VisualElement RootElement => _backdrop;

        public WorldMenuOverlay(WorldBootstrap bootstrap, PixelUIStyle style, Action<bool> onVisibilityChanged)
        {
            _bootstrap = bootstrap;
            _style = style;
            _onVisibilityChanged = onVisibilityChanged;
            _pendingSeedText = RollRandomSeedString();

            _backdrop = new VisualElement();
            _backdrop.pickingMode = PickingMode.Position;
            _backdrop.style.position = Position.Absolute;
            _backdrop.style.left = 0;
            _backdrop.style.right = 0;
            _backdrop.style.top = 0;
            _backdrop.style.bottom = 0;
            _backdrop.style.backgroundColor = new Color(0.04f, 0.06f, 0.11f, 0.78f);
            _backdrop.style.alignItems = Align.Center;
            _backdrop.style.justifyContent = Justify.Center;
            _backdrop.style.display = DisplayStyle.None;
        }

        public void OpenMainMenu()
        {
            _drawerOpenedDirectlyFromHUD = false;
            SetVisible(true);
            RenderScreen(ScreenState.MainMenu);
        }

        public void OpenDrawerDirectly()
        {
            _drawerOpenedDirectlyFromHUD = _bootstrap != null && _bootstrap.HasActiveSession;
            SetVisible(true);
            RenderScreen(ScreenState.WorldDrawer);
        }

        public void Close()
        {
            CleanupThumbnails();
            SetVisible(false);
        }

        public void Dispose()
        {
            CleanupThumbnails();
        }

        public void HandleEscapeKey()
        {
            if (!IsVisible)
            {
                return;
            }

            switch (_currentScreen)
            {
                case ScreenState.CreateNewWorld:
                case ScreenState.Settings:
                case ScreenState.Controls:
                    RenderScreen(ScreenState.MainMenu);
                    break;

                case ScreenState.WorldDrawer:
                    if (_drawerOpenedDirectlyFromHUD)
                    {
                        Close();
                    }
                    else
                    {
                        RenderScreen(ScreenState.MainMenu);
                    }
                    break;

                case ScreenState.MainMenu:
                    if (_bootstrap != null && _bootstrap.HasActiveSession)
                    {
                        Close();
                    }
                    break;
            }
        }

        private void SetVisible(bool visible)
        {
            if (IsVisible == visible)
            {
                return;
            }

            IsVisible = visible;
            _backdrop.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            _bootstrap?.SetMenuOpenState(visible);
            _onVisibilityChanged?.Invoke(visible);
        }

        private void RenderScreen(ScreenState state)
        {
            _currentScreen = state;
            CleanupThumbnails();
            _backdrop.Clear();

            switch (state)
            {
                case ScreenState.MainMenu:
                    BuildMainMenuView();
                    break;
                case ScreenState.CreateNewWorld:
                    BuildCreateWorldView();
                    break;
                case ScreenState.WorldDrawer:
                    BuildWorldDrawerView();
                    break;
                case ScreenState.Settings:
                    BuildSettingsView();
                    break;
                case ScreenState.Controls:
                    BuildControlsView();
                    break;
            }
        }

        private void BuildMainMenuView()
        {
            VisualElement card = _style.CreateFramePanel(paddingHorizontal: 30, paddingVertical: 26);
            card.style.minWidth = 390;
            card.style.alignItems = Align.Stretch;

            Label title = PixelUIStyle.CreateLabel("NEW WORLD", 24, PixelUIStyle.GoldText);
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.marginBottom = 4;
            card.Add(title);

            Label subtitle = PixelUIStyle.CreateLabel("Creador de Mundos", 12, PixelUIStyle.MutedText);
            subtitle.style.unityTextAlign = TextAnchor.MiddleCenter;
            subtitle.style.marginBottom = 20;
            card.Add(subtitle);

            // Si ya había un mundo en marcha detrás del menú, permitir volver a él en un clic
            if (_bootstrap != null && _bootstrap.HasActiveSession)
            {
                VisualElement resumeActiveBtn = _style.CreateButton(
                    "Volver al Mundo Actual",
                    Close,
                    out _,
                    highlighted: true,
                    fontSize: 14,
                    padV: 10);
                resumeActiveBtn.style.marginBottom = 12;
                card.Add(resumeActiveBtn);
            }

            // 1. Iniciar Mundo Nuevo
            VisualElement newWorldBtn = _style.CreateButton(
                "Iniciar Mundo Nuevo",
                () =>
                {
                    _pendingSeedText = RollRandomSeedString();
                    RenderScreen(ScreenState.CreateNewWorld);
                },
                out _,
                highlighted: _bootstrap == null || !_bootstrap.HasActiveSession,
                fontSize: 14,
                padV: 10);
            newWorldBtn.style.marginBottom = 10;
            card.Add(newWorldBtn);

            // 2. Continuar con la última partida guardada
            bool hasLast = WorldSaveSystem.HasLastSave();
            string continueLabel = "Continuar con la última partida guardada";
            VisualElement continueBtn = _style.CreateButton(
                continueLabel,
                () =>
                {
                    if (_bootstrap != null && _bootstrap.ContinueLastWorld())
                    {
                        Close();
                    }
                },
                out _,
                highlighted: false,
                enabled: hasLast,
                fontSize: 13,
                padV: 10);
            continueBtn.style.marginBottom = hasLast ? 4 : 10;
            card.Add(continueBtn);

            if (hasLast)
            {
                WorldSaveData lastInfo = WorldSaveSystem.LoadLastSessionHeader();
                if (lastInfo != null)
                {
                    Label infoLbl = PixelUIStyle.CreateLabel(
                        $"Última: {lastInfo.SizeCategory.GetDisplayName()} • Semilla {lastInfo.seedText} • {lastInfo.savedAt}",
                        11,
                        PixelUIStyle.MutedText);
                    infoLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                    infoLbl.style.marginBottom = 12;
                    card.Add(infoLbl);
                }
            }

            // 3. Abrir Cajón de Mundos
            VisualElement drawerBtn = _style.CreateButton(
                "Abrir Cajón de Mundos",
                () =>
                {
                    _drawerOpenedDirectlyFromHUD = false;
                    RenderScreen(ScreenState.WorldDrawer);
                },
                out _,
                highlighted: false,
                fontSize: 14,
                padV: 10);
            drawerBtn.style.marginBottom = 10;
            card.Add(drawerBtn);

            // 4. Ajustes y Controles en fila
            VisualElement secondaryRow = new VisualElement();
            secondaryRow.style.flexDirection = FlexDirection.Row;
            secondaryRow.style.justifyContent = Justify.SpaceBetween;
            secondaryRow.style.marginBottom = 10;

            VisualElement settingsBtn = _style.CreateButton(
                "Ajustes",
                () => RenderScreen(ScreenState.Settings),
                out _,
                highlighted: false,
                fontSize: 13,
                padV: 8);
            settingsBtn.style.flexGrow = 1f;
            settingsBtn.style.marginRight = 8;
            secondaryRow.Add(settingsBtn);

            VisualElement controlsBtn = _style.CreateButton(
                "Controles",
                () => RenderScreen(ScreenState.Controls),
                out _,
                highlighted: false,
                fontSize: 13,
                padV: 8);
            controlsBtn.style.flexGrow = 1f;
            secondaryRow.Add(controlsBtn);
            card.Add(secondaryRow);

            // 5. Salir del juego
            VisualElement quitBtn = _style.CreateButton(
                "Salir del Juego",
                QuitGame,
                out _,
                highlighted: false,
                fontSize: 13,
                padV: 8);
            card.Add(quitBtn);

            _backdrop.Add(card);
        }

        private void BuildSettingsView()
        {
            VisualElement card = _style.CreateFramePanel(paddingHorizontal: 30, paddingVertical: 24);
            card.style.minWidth = 420;
            card.style.alignItems = Align.Stretch;

            Label title = PixelUIStyle.CreateLabel("AJUSTES", 20, PixelUIStyle.GoldText);
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.marginBottom = 18;
            card.Add(title);

            AudioManager audio = AudioManager.EnsureInstance();

            card.Add(BuildVolumeRow(
                "Volumen de Música",
                audio.MusicVolume,
                delta =>
                {
                    audio.SetMusicVolume(audio.MusicVolume + delta);
                    RenderScreen(ScreenState.Settings);
                }));

            card.Add(BuildVolumeRow(
                "Volumen de Efectos",
                audio.SfxVolume,
                delta =>
                {
                    audio.SetSfxVolume(audio.SfxVolume + delta);
                    audio.PlayClick();
                    RenderScreen(ScreenState.Settings);
                }));

            string screenLabel = Screen.fullScreen ? "Pantalla: Completa (clic para Ventana)" : "Pantalla: Ventana (clic para Completa)";
            VisualElement screenBtn = _style.CreateButton(
                screenLabel,
                () =>
                {
                    Screen.fullScreen = !Screen.fullScreen;
                    RenderScreen(ScreenState.Settings);
                },
                out _,
                highlighted: false,
                fontSize: 13,
                padV: 9);
            screenBtn.style.marginTop = 6;
            screenBtn.style.marginBottom = 18;
            card.Add(screenBtn);

            VisualElement backBtn = _style.CreateButton(
                "Volver al Menú",
                () => RenderScreen(ScreenState.MainMenu),
                out _,
                highlighted: true,
                fontSize: 13,
                padV: 9);
            card.Add(backBtn);

            _backdrop.Add(card);
        }

        private VisualElement BuildVolumeRow(string labelText, float currentVol, Action<float> onStep)
        {
            VisualElement row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 12;

            Label lbl = PixelUIStyle.CreateLabel(labelText, 13, PixelUIStyle.CreamText);
            row.Add(lbl);

            VisualElement controls = new VisualElement();
            controls.style.flexDirection = FlexDirection.Row;
            controls.style.alignItems = Align.Center;

            VisualElement minus = _style.CreateButton("-", () => onStep(-0.1f), out _, fontSize: 13, padH: 10, padV: 4);
            controls.Add(minus);

            int pct = Mathf.RoundToInt(currentVol * 100f);
            Label valLbl = PixelUIStyle.CreateLabel($"{pct}%", 13, PixelUIStyle.GoldText);
            valLbl.style.minWidth = 52;
            valLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            controls.Add(valLbl);

            VisualElement plus = _style.CreateButton("+", () => onStep(0.1f), out _, fontSize: 13, padH: 10, padV: 4);
            controls.Add(plus);

            row.Add(controls);
            return row;
        }

        private void BuildControlsView()
        {
            VisualElement card = _style.CreateFramePanel(paddingHorizontal: 28, paddingVertical: 22);
            card.style.minWidth = 460;
            card.style.alignItems = Align.Stretch;

            Label title = PixelUIStyle.CreateLabel("GUÍA DE CONTROLES", 20, PixelUIStyle.GoldText);
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.marginBottom = 14;
            card.Add(title);

            string[] lines =
            {
                "• Mover cámara: WASD, Flechas o arrastrar con Clic Derecho",
                "• Acercar / Alejar (Zoom): Rueda del ratón o teclas Q / E",
                "• Pintar / Soltar criaturas / Poderes: Clic Izquierdo",
                "• Tamaño del pincel: Ctrl + Rueda o botones - / +",
                "• Pausar / Reanudar: Tecla Espacio",
                "• Cambiar pestaña inferior: Tecla Tab (o clic en la pestaña)",
                "• Seleccionar herramienta rápida: Teclas 1 a 7",
                "• Ver Territorios y Nombres: Botón Territorios o tecla T",
                "• Inspeccionar aldea o persona: Botón Inspeccionar o tecla I",
                "• Menú / Volver: Tecla Escape"
            };

            for (int i = 0; i < lines.Length; i++)
            {
                Label l = PixelUIStyle.CreateLabel(lines[i], 12, PixelUIStyle.CreamText);
                l.style.marginBottom = 5;
                card.Add(l);
            }

            VisualElement backBtn = _style.CreateButton(
                "Volver al Menú",
                () => RenderScreen(ScreenState.MainMenu),
                out _,
                highlighted: true,
                fontSize: 13,
                padV: 9);
            backBtn.style.marginTop = 12;
            card.Add(backBtn);

            _backdrop.Add(card);
        }

        private void QuitGame()
        {
            _bootstrap?.SaveCurrentAsLastSession();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void BuildCreateWorldView()
        {
            VisualElement card = _style.CreateFramePanel(paddingHorizontal: 30, paddingVertical: 24);
            card.style.minWidth = 430;
            card.style.alignItems = Align.Stretch;

            Label title = PixelUIStyle.CreateLabel("CREAR MUNDO NUEVO", 20, PixelUIStyle.GoldText);
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.marginBottom = 18;
            card.Add(title);

            // Selector de Tamaño del Mundo (Pequeño, Mediano, Grande)
            Label sizeHeader = PixelUIStyle.CreateLabel("Tamaño del mundo:", 13, PixelUIStyle.CreamText);
            sizeHeader.style.marginBottom = 8;
            card.Add(sizeHeader);

            VisualElement sizeRow = new VisualElement();
            sizeRow.style.flexDirection = FlexDirection.Row;
            sizeRow.style.justifyContent = Justify.SpaceBetween;
            sizeRow.style.marginBottom = 18;

            WorldSize[] sizes = { WorldSize.Small, WorldSize.Medium, WorldSize.Large };
            for (int i = 0; i < sizes.Length; i++)
            {
                WorldSize capturedSize = sizes[i];
                bool isSelected = _selectedSize == capturedSize;
                int dim = capturedSize.GetDimension();

                VisualElement sizeBtn = _style.CreateButton(
                    $"{capturedSize.GetDisplayName()}\n({dim}x{dim})",
                    () =>
                    {
                        _selectedSize = capturedSize;
                        RenderScreen(ScreenState.CreateNewWorld);
                    },
                    out Label lbl,
                    highlighted: isSelected,
                    fontSize: 12,
                    padH: 12,
                    padV: 9);

                lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                sizeBtn.style.flexGrow = 1f;
                sizeBtn.style.marginRight = i < sizes.Length - 1 ? 8 : 0;
                sizeRow.Add(sizeBtn);
            }
            card.Add(sizeRow);

            // Campo de Semilla
            Label seedHeader = PixelUIStyle.CreateLabel("Semilla de la isla:", 13, PixelUIStyle.CreamText);
            seedHeader.style.marginBottom = 8;
            card.Add(seedHeader);

            VisualElement seedRow = new VisualElement();
            seedRow.style.flexDirection = FlexDirection.Row;
            seedRow.style.alignItems = Align.Center;
            seedRow.style.marginBottom = 22;

            TextField seedField = PixelUIStyle.CreatePixelTextField(_pendingSeedText);
            seedField.style.flexGrow = 1f;
            seedField.RegisterValueChangedCallback(evt => _pendingSeedText = evt.newValue);
            seedField.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
                {
                    evt.StopPropagation();
                    _bootstrap?.StartNewWorld(_selectedSize, _pendingSeedText);
                    Close();
                }
            });
            seedRow.Add(seedField);

            VisualElement randomBtn = _style.CreateButton(
                "Aleatoria",
                () =>
                {
                    _pendingSeedText = RollRandomSeedString();
                    seedField.value = _pendingSeedText;
                },
                out _,
                highlighted: false,
                fontSize: 12,
                padH: 12,
                padV: 7);
            seedRow.Add(randomBtn);
            card.Add(seedRow);

            // Botones inferiores: Volver e Iniciar Mundo Nuevo
            VisualElement actionRow = new VisualElement();
            actionRow.style.flexDirection = FlexDirection.Row;
            actionRow.style.justifyContent = Justify.SpaceBetween;

            VisualElement backBtn = _style.CreateButton(
                "Volver",
                () => RenderScreen(ScreenState.MainMenu),
                out _,
                highlighted: false,
                fontSize: 13,
                padH: 18,
                padV: 10);
            backBtn.style.marginRight = 10;
            actionRow.Add(backBtn);

            VisualElement startBtn = _style.CreateButton(
                "Iniciar Mundo Nuevo",
                () =>
                {
                    _bootstrap?.StartNewWorld(_selectedSize, _pendingSeedText);
                    Close();
                },
                out _,
                highlighted: true,
                fontSize: 14,
                padH: 20,
                padV: 10);
            startBtn.style.flexGrow = 1f;
            actionRow.Add(startBtn);

            card.Add(actionRow);
            _backdrop.Add(card);
        }

        private void BuildWorldDrawerView()
        {
            VisualElement card = _style.CreateFramePanel(paddingHorizontal: 26, paddingVertical: 22);
            card.style.minWidth = 690;
            card.style.maxWidth = 760;
            card.style.alignItems = Align.Stretch;

            Label title = PixelUIStyle.CreateLabel("CAJÓN DE MUNDOS", 20, PixelUIStyle.GoldText);
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.marginBottom = 4;
            card.Add(title);

            string helperMsg = _bootstrap != null && _bootstrap.HasActiveSession
                ? "Guarda tu isla actual en cualquiera de los 6 huecos o carga otro mundo guardado"
                : "Elige uno de tus 6 mundos guardados para continuar jugando";
            Label subtitle = PixelUIStyle.CreateLabel(helperMsg, 12, PixelUIStyle.MutedText);
            subtitle.style.unityTextAlign = TextAnchor.MiddleCenter;
            subtitle.style.marginBottom = 16;
            card.Add(subtitle);

            // Cuadrícula de 6 huecos (2 filas de 3 columnas)
            for (int row = 0; row < 2; row++)
            {
                VisualElement rowEl = new VisualElement();
                rowEl.style.flexDirection = FlexDirection.Row;
                rowEl.style.justifyContent = Justify.SpaceBetween;
                rowEl.style.marginBottom = 10;

                for (int col = 0; col < 3; col++)
                {
                    int slotIndex = row * 3 + col;
                    VisualElement slotCard = BuildDrawerSlotCard(slotIndex);
                    slotCard.style.marginRight = col < 2 ? 10 : 0;
                    rowEl.Add(slotCard);
                }

                card.Add(rowEl);
            }

            VisualElement footer = new VisualElement();
            footer.style.flexDirection = FlexDirection.Row;
            footer.style.justifyContent = Justify.Center;
            footer.style.marginTop = 6;

            string backLabel = _drawerOpenedDirectlyFromHUD ? "Volver a la Isla" : "Volver al Menú";
            VisualElement backBtn = _style.CreateButton(
                backLabel,
                () =>
                {
                    if (_drawerOpenedDirectlyFromHUD)
                    {
                        Close();
                    }
                    else
                    {
                        RenderScreen(ScreenState.MainMenu);
                    }
                },
                out _,
                highlighted: _drawerOpenedDirectlyFromHUD,
                fontSize: 13,
                padH: 24,
                padV: 9);
            footer.Add(backBtn);

            card.Add(footer);
            _backdrop.Add(card);
        }

        private VisualElement BuildDrawerSlotCard(int slotIndex)
        {
            WorldSaveData data = WorldSaveSystem.LoadSlot(slotIndex);
            bool hasSave = data != null;
            bool canSaveCurrent = _bootstrap != null && _bootstrap.HasActiveSession;

            VisualElement box = new VisualElement();
            box.style.width = 216;
            box.style.paddingLeft = 10;
            box.style.paddingRight = 10;
            box.style.paddingTop = 10;
            box.style.paddingBottom = 10;
            box.style.flexDirection = FlexDirection.Column;
            box.style.justifyContent = Justify.SpaceBetween;
            _style.ApplyButtonFrame(box, useGold: false);

            // Cabecera + Miniatura
            VisualElement topInfo = new VisualElement();
            topInfo.style.flexDirection = FlexDirection.Row;
            topInfo.style.alignItems = Align.Center;
            topInfo.style.marginBottom = 8;

            VisualElement thumbFrame = new VisualElement();
            thumbFrame.style.width = 56;
            thumbFrame.style.height = 56;
            thumbFrame.style.marginRight = 10;
            thumbFrame.style.backgroundColor = new Color(0.08f, 0.10f, 0.16f, 1f);
            Color thumbBorder = hasSave ? new Color(0.75f, 0.58f, 0.25f, 1f) : new Color(0.25f, 0.28f, 0.36f, 1f);
            thumbFrame.style.borderLeftColor = thumbBorder;
            thumbFrame.style.borderRightColor = thumbBorder;
            thumbFrame.style.borderTopColor = thumbBorder;
            thumbFrame.style.borderBottomColor = thumbBorder;
            thumbFrame.style.borderLeftWidth = 2;
            thumbFrame.style.borderRightWidth = 2;
            thumbFrame.style.borderTopWidth = 2;
            thumbFrame.style.borderBottomWidth = 2;

            if (hasSave && _bootstrap != null && _bootstrap.Palette != null)
            {
                Texture2D thumbTex = WorldSaveSystem.BuildThumbnailTexture(data, _bootstrap.Palette, 52);
                if (thumbTex != null)
                {
                    _activeThumbnails.Add(thumbTex);
                    thumbFrame.style.backgroundImage = new StyleBackground(thumbTex);
                }
            }

            topInfo.Add(thumbFrame);

            VisualElement metaCol = new VisualElement();
            metaCol.style.flexDirection = FlexDirection.Column;
            metaCol.style.flexShrink = 1f;

            Label slotTitle = PixelUIStyle.CreateLabel(
                $"Hueco {slotIndex + 1}",
                13,
                hasSave ? PixelUIStyle.GoldText : PixelUIStyle.MutedText);
            metaCol.Add(slotTitle);

            if (hasSave)
            {
                metaCol.Add(PixelUIStyle.CreateLabel(data.SizeCategory.GetDisplayName(), 11, PixelUIStyle.CreamText));
                metaCol.Add(PixelUIStyle.CreateLabel($"Sem: {Truncate(data.seedText, 11)}", 10, PixelUIStyle.MutedText));
                metaCol.Add(PixelUIStyle.CreateLabel(data.savedAt, 9, PixelUIStyle.MutedText));
            }
            else
            {
                Label emptyLbl = PixelUIStyle.CreateLabel("Vacío", 11, PixelUIStyle.MutedText);
                emptyLbl.style.marginTop = 4;
                metaCol.Add(emptyLbl);
            }

            topInfo.Add(metaCol);
            box.Add(topInfo);

            // Botones del hueco
            VisualElement btnRow = new VisualElement();
            btnRow.style.flexDirection = FlexDirection.Row;
            btnRow.style.justifyContent = Justify.SpaceBetween;

            int capturedSlot = slotIndex;

            if (hasSave)
            {
                VisualElement playBtn = _style.CreateButton(
                    "Jugar",
                    () =>
                    {
                        if (_bootstrap != null && _bootstrap.LoadWorldFromSlot(capturedSlot))
                        {
                            Close();
                        }
                    },
                    out _,
                    highlighted: true,
                    fontSize: 11,
                    padH: 8,
                    padV: 5);
                playBtn.style.flexGrow = 1f;
                playBtn.style.marginRight = 4;
                btnRow.Add(playBtn);
            }

            if (canSaveCurrent)
            {
                string saveText = hasSave ? "Guardar" : "Guardar aquí";
                VisualElement saveBtn = _style.CreateButton(
                    saveText,
                    () =>
                    {
                        _bootstrap.SaveCurrentWorldToSlot(capturedSlot);
                        RenderScreen(ScreenState.WorldDrawer);
                    },
                    out _,
                    highlighted: !hasSave,
                    fontSize: 11,
                    padH: 8,
                    padV: 5);
                saveBtn.style.flexGrow = 1f;
                saveBtn.style.marginRight = hasSave ? 4 : 0;
                btnRow.Add(saveBtn);
            }

            if (hasSave)
            {
                VisualElement delBtn = _style.CreateButton(
                    "X",
                    () =>
                    {
                        WorldSaveSystem.DeleteSlot(capturedSlot);
                        RenderScreen(ScreenState.WorldDrawer);
                    },
                    out _,
                    highlighted: false,
                    fontSize: 11,
                    padH: 7,
                    padV: 5);
                btnRow.Add(delBtn);
            }

            box.Add(btnRow);
            return box;
        }

        private void CleanupThumbnails()
        {
            for (int i = 0; i < _activeThumbnails.Count; i++)
            {
                if (_activeThumbnails[i] != null)
                {
                    UnityEngine.Object.Destroy(_activeThumbnails[i]);
                }
            }
            _activeThumbnails.Clear();
        }

        private static string RollRandomSeedString()
        {
            return UnityEngine.Random.Range(100000, 999999).ToString();
        }

        private static string Truncate(string value, int maxLen)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= maxLen)
            {
                return value;
            }
            return value.Substring(0, maxLen) + "…";
        }
    }
}
