using System.Collections.Generic;
using System.IO;
using NewWorld.Core;
using NewWorld.Data;
using NewWorld.InputSystem;
using NewWorld.Rendering;
using NewWorld.Simulation;
using NewWorld.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace NewWorld.Editor
{
    [InitializeOnLoad]
    public static class NewWorldSceneSetup
    {
        private const string PalettePath = "Assets/ScriptableObjects/DefaultTilePalette.asset";
        private const string RuleSetPath = "Assets/ScriptableObjects/DefaultTileRuleSet.asset";
        private const string PanelSettingsPath = "Assets/ScriptableObjects/MainPanelSettings.asset";
        private const string ScenePath = "Assets/Scenes/Main.unity";
        private const string SceneVersionPrefKey = "NewWorld_AutoSceneBuildVersion";
        private const int CurrentSceneVersion = 14; // v14: pestaña Poderes, Inspector, Ajustes, Controles y Audio

        static NewWorldSceneSetup()
        {
            EditorApplication.delayCall += AutoSyncIfNeeded;
        }

        private static void AutoSyncIfNeeded()
        {
            if (Application.isBatchMode)
            {
                return;
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.playModeStateChanged -= OnPlayModeChanged;
                EditorApplication.playModeStateChanged += OnPlayModeChanged;
                return;
            }

            bool missingSprites = !File.Exists(PixelArtUIGenerator.BarFramePath) ||
                                  !File.Exists(PixelArtUIGenerator.ArtFolder + "/icon_dirt.png") ||
                                  !File.Exists(PixelArtUIGenerator.ArtFolder + "/icon_fertile_dirt.png") ||
                                  !File.Exists(PixelArtUIGenerator.ArtFolder + "/icon_biome_magic.png") ||
                                  !File.Exists(PixelArtUIGenerator.ArtFolder + "/icon_biome_clear.png") ||
                                  !File.Exists(PixelArtUIGenerator.ArtFolder + "/icon_prop_tree.png") ||
                                  !File.Exists(PixelArtUIGenerator.ArtFolder + "/icon_prop_iron.png") ||
                                  !File.Exists(PixelArtUIGenerator.ArtFolder + "/icon_entity_human.png") ||
                                  !File.Exists(PixelArtUIGenerator.ArtFolder + "/icon_entity_wolf.png") ||
                                  !File.Exists(PixelArtUIGenerator.ArtFolder + "/icon_power_rain.png") ||
                                  !File.Exists(PixelArtUIGenerator.ArtFolder + "/icon_power_meteor.png") ||
                                  !File.Exists(EntityArtLayout.AtlasAssetPath) ||
                                  !File.Exists(PixelArtTerrainGenerator.AtlasPath) ||
                                  !File.Exists(PixelArtTerrainGenerator.MaterialPath);

            TilePalette existingPalette = AssetDatabase.LoadAssetAtPath<TilePalette>(PalettePath);
            bool outdatedPalette = existingPalette == null ||
                                   existingPalette.Definitions == null ||
                                   existingPalette.Definitions.Count != 7 ||
                                   existingPalette.Definitions[3].icon == null ||
                                   existingPalette.BiomeDefinitions == null ||
                                   existingPalette.BiomeDefinitions.Count != 5 ||
                                   existingPalette.BiomeDefinitions[0].icon == null ||
                                   existingPalette.PropDefinitions == null ||
                                   existingPalette.PropDefinitions.Count != 6 ||
                                   existingPalette.PropDefinitions[0].icon == null ||
                                   existingPalette.EntityDefinitions == null ||
                                   existingPalette.EntityDefinitions.Count != 5 ||
                                   existingPalette.EntityDefinitions[0].icon == null ||
                                   existingPalette.PowerDefinitions == null ||
                                   existingPalette.PowerDefinitions.Count != 4 ||
                                   existingPalette.PowerDefinitions[0].icon == null;

            bool outdatedVersion = EditorPrefs.GetInt(SceneVersionPrefKey, 0) < CurrentSceneVersion;

            UIDocument openDoc = Object.FindFirstObjectByType<UIDocument>();
            bool brokenUIDoc = openDoc != null && openDoc.panelSettings == null;

            WorldBootstrap openBootstrap = Object.FindFirstObjectByType<WorldBootstrap>();
            bool brokenBootstrapRefs = false;
            if (openBootstrap != null)
            {
                SerializedObject soCheck = new SerializedObject(openBootstrap);
                brokenBootstrapRefs =
                    soCheck.FindProperty("tilePalette").objectReferenceValue == null ||
                    soCheck.FindProperty("tileRuleSet").objectReferenceValue == null;
            }

            if (missingSprites || outdatedPalette || outdatedVersion || brokenUIDoc || brokenBootstrapRefs)
            {
                EditorPrefs.SetInt(SceneVersionPrefKey, CurrentSceneVersion);
                EnsureDataAndUIAssetsReady(regenerateSprites: true);

                if (!TryRepairOpenMainScene())
                {
                    BuildMainSceneAndAssets();
                }
            }
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.playModeStateChanged -= OnPlayModeChanged;
                AutoSyncIfNeeded();
            }
        }

        [MenuItem("NewWorld/Rebuild Main Scene")]
        public static void BuildMainSceneAndAssets()
        {
            EnsureDataAndUIAssetsReady(regenerateSprites: true);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Main Camera
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.backgroundColor = new Color(0.06f, 0.12f, 0.22f, 1f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            camGo.AddComponent<AudioListener>();
            CameraController2D cameraController = camGo.AddComponent<CameraController2D>();

            // World Root
            GameObject worldGo = new GameObject("World");
            WorldBootstrap bootstrap = worldGo.AddComponent<WorldBootstrap>();
            WorldRenderer renderer = worldGo.AddComponent<WorldRenderer>();
            worldGo.AddComponent<EcosystemRenderer>();
            worldGo.AddComponent<EntityRenderer>();
            WorldSimulation simulation = worldGo.AddComponent<WorldSimulation>();
            TileBrushController brush = worldGo.AddComponent<TileBrushController>();

            // UI Root
            GameObject uiGo = new GameObject("UI");
            UIDocument uiDoc = uiGo.AddComponent<UIDocument>();
            WorldUIController uiController = uiGo.AddComponent<WorldUIController>();

            if (renderer.GetComponent<EcosystemRenderer>() == null)
            {
                renderer.gameObject.AddComponent<EcosystemRenderer>();
            }
            if (renderer.GetComponent<EntityRenderer>() == null)
            {
                renderer.gameObject.AddComponent<EntityRenderer>();
            }

            BindAllSceneReferences(bootstrap, renderer, simulation, cameraController, brush, uiDoc, uiController);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[NewWorld] Escena Main.unity, terrenos sin hierba y 4 biomas vinculados correctamente.");
        }

        private static void EnsureDataAndUIAssetsReady(bool regenerateSprites)
        {
            Directory.CreateDirectory("Assets/ScriptableObjects");
            Directory.CreateDirectory("Assets/Scenes");

            PixelArtUIGenerator.GeneratedUISprites uiSprites = regenerateSprites
                ? PixelArtUIGenerator.GenerateAll()
                : PixelArtUIGenerator.LoadAllExisting();

            if (regenerateSprites || PixelArtTerrainGenerator.LoadMaterial() == null)
            {
                PixelArtTerrainGenerator.GenerateAll();
            }

            // Solo crea el atlas de criaturas si aún no existe para respetar el arte que mejore Mani
            EntityPixelArtGenerator.EnsureAtlasExists(forceOverwrite: false);

            TilePalette palette = GetOrCreateAsset<TilePalette>(PalettePath);
            palette.ResetToDefaults();

            foreach (KeyValuePair<TileType, Sprite> kvp in uiSprites.materialIcons)
            {
                if (kvp.Value != null)
                {
                    palette.AssignIcon(kvp.Key, kvp.Value);
                }
            }

            foreach (KeyValuePair<BiomeType, Sprite> kvp in uiSprites.biomeIcons)
            {
                if (kvp.Value != null)
                {
                    palette.AssignBiomeIcon(kvp.Key, kvp.Value);
                }
            }

            foreach (KeyValuePair<PropType, Sprite> kvp in uiSprites.propIcons)
            {
                if (kvp.Value != null)
                {
                    palette.AssignPropIcon(kvp.Key, kvp.Value);
                }
            }

            foreach (KeyValuePair<EntitySpecies, Sprite> kvp in uiSprites.entityIcons)
            {
                if (kvp.Value != null)
                {
                    palette.AssignEntityIcon(kvp.Key, kvp.Value);
                }
            }

            foreach (KeyValuePair<GodPowerType, Sprite> kvp in uiSprites.powerIcons)
            {
                if (kvp.Value != null)
                {
                    palette.AssignPowerIcon(kvp.Key, kvp.Value);
                }
            }

            EditorUtility.SetDirty(palette);

            TileRuleSet ruleSet = GetOrCreateAsset<TileRuleSet>(RuleSetPath);
            ruleSet.ResetToDefaults();
            EditorUtility.SetDirty(ruleSet);

            PanelSettings panelSettings = GetOrCreateAsset<PanelSettings>(PanelSettingsPath);
            panelSettings.scaleMode = PanelScaleMode.ConstantPixelSize;
            panelSettings.referenceResolution = new Vector2Int(1920, 1080);
            EditorUtility.SetDirty(panelSettings);

            AssetDatabase.SaveAssets();
        }

        private static bool TryRepairOpenMainScene()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid() || activeScene.path != ScenePath)
            {
                return false;
            }

            WorldBootstrap bootstrap = Object.FindFirstObjectByType<WorldBootstrap>();
            WorldRenderer renderer = Object.FindFirstObjectByType<WorldRenderer>();
            WorldSimulation simulation = Object.FindFirstObjectByType<WorldSimulation>();
            CameraController2D cameraController = Object.FindFirstObjectByType<CameraController2D>();
            TileBrushController brush = Object.FindFirstObjectByType<TileBrushController>();
            UIDocument uiDoc = Object.FindFirstObjectByType<UIDocument>();
            WorldUIController uiController = Object.FindFirstObjectByType<WorldUIController>();

            if (bootstrap == null || renderer == null || simulation == null ||
                cameraController == null || brush == null || uiDoc == null || uiController == null)
            {
                return false;
            }

            if (renderer.GetComponent<EcosystemRenderer>() == null)
            {
                renderer.gameObject.AddComponent<EcosystemRenderer>();
            }
            if (renderer.GetComponent<EntityRenderer>() == null)
            {
                renderer.gameObject.AddComponent<EntityRenderer>();
            }

            BindAllSceneReferences(bootstrap, renderer, simulation, cameraController, brush, uiDoc, uiController);
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            Debug.Log("[NewWorld] Escena Main.unity actualizada con pestañas Terreno/Biomas y velocidades.");
            return true;
        }

        private static void BindAllSceneReferences(
            WorldBootstrap bootstrap,
            WorldRenderer renderer,
            WorldSimulation simulation,
            CameraController2D cameraController,
            TileBrushController brush,
            UIDocument uiDoc,
            WorldUIController uiController)
        {
            TilePalette palette = AssetDatabase.LoadAssetAtPath<TilePalette>(PalettePath);
            TileRuleSet ruleSet = AssetDatabase.LoadAssetAtPath<TileRuleSet>(RuleSetPath);
            PanelSettings panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            PixelArtUIGenerator.GeneratedUISprites uiSprites = PixelArtUIGenerator.LoadAllExisting();

            SerializedObject soUIDoc = new SerializedObject(uiDoc);
            soUIDoc.FindProperty("m_PanelSettings").objectReferenceValue = panelSettings;
            soUIDoc.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject soUI = new SerializedObject(uiController);
            soUI.FindProperty("panelSettings").objectReferenceValue = panelSettings;
            soUI.FindProperty("barFrameSprite").objectReferenceValue = uiSprites.barFrame;
            soUI.FindProperty("slotNormalSprite").objectReferenceValue = uiSprites.slotNormal;
            soUI.FindProperty("slotSelectedSprite").objectReferenceValue = uiSprites.slotSelected;
            soUI.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject soBootstrap = new SerializedObject(bootstrap);
            soBootstrap.FindProperty("tilePalette").objectReferenceValue = palette;
            soBootstrap.FindProperty("tileRuleSet").objectReferenceValue = ruleSet;
            soBootstrap.FindProperty("worldRenderer").objectReferenceValue = renderer;
            soBootstrap.FindProperty("worldSimulation").objectReferenceValue = simulation;
            soBootstrap.FindProperty("cameraController").objectReferenceValue = cameraController;
            soBootstrap.FindProperty("brushController").objectReferenceValue = brush;
            soBootstrap.FindProperty("uiController").objectReferenceValue = uiController;
            soBootstrap.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject soRenderer = new SerializedObject(renderer);
            soRenderer.FindProperty("palette").objectReferenceValue = palette;
            soRenderer.FindProperty("terrainMaterial").objectReferenceValue = PixelArtTerrainGenerator.LoadMaterial();
            soRenderer.FindProperty("detailAtlas").objectReferenceValue = PixelArtTerrainGenerator.LoadAtlas();
            soRenderer.ApplyModifiedPropertiesWithoutUndo();

            EntityRenderer entityRenderer = renderer.GetComponent<EntityRenderer>();
            if (entityRenderer != null)
            {
                SerializedObject soEntityRenderer = new SerializedObject(entityRenderer);
                soEntityRenderer.FindProperty("entityAtlas").objectReferenceValue = EntityPixelArtGenerator.LoadAtlas();
                soEntityRenderer.ApplyModifiedPropertiesWithoutUndo();
            }

            SerializedObject soSim = new SerializedObject(simulation);
            soSim.FindProperty("ruleSet").objectReferenceValue = ruleSet;
            soSim.ApplyModifiedPropertiesWithoutUndo();
        }

        private static T GetOrCreateAsset<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }
    }
}
