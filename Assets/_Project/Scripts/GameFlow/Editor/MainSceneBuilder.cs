using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using Object = UnityEngine.Object;

namespace GardenWise
{
    // owner 1 (integration) - menu "GardenWise > Build Main Scene": assembles Main.unity from the prefabs of every owner
    // and links them together. Run it again whenever a prefab changes: the scene is rebuilt from scratch.
    public static class MainSceneBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/Main.unity";

        private const string GameFlowPrefab = "Assets/_Project/Prefabs/GameFlow/GameFlow.prefab";
        private const string UIPrefab = "Assets/_Project/Prefabs/UI/UI_Canvas.prefab";
        private const string WaterPrefab = "Assets/_Project/Prefabs/Water/WaterAndWeather.prefab";
        private const string RainPrefab = "Assets/_Project/Prefabs/Water/Rain.prefab";
        private const string BarrelPrefab = "Assets/_Project/Prefabs/Water/RainBarrel.prefab";
        private const string BoardPrefab = "Assets/_Project/Prefabs/Water/WeatherBoard.prefab";
        private const string GardenPrefab = "Assets/_Project/Prefabs/Garden/Garden_3x3.prefab";
        private const string BellPrefab = "Assets/_Project/Prefabs/Garden/DayBell.prefab";
        private const string PlayerPrefab = "Assets/_Project/Prefabs/Garden/Player.prefab";
        private const string GastonPrefab = "Assets/_Project/Prefabs/Gardener/Gaston_Dialogue.prefab";

        // free column of the HUD under the top bar, between Gaston's panel and the "Today" panel
        public const float HudColumnX = 130f;
        public const float HudColumnWidth = 740f;


        [MenuItem("GardenWise/Build Main Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            List<string> missing = new List<string>();

            // crops and the 5 levels are (re)built first, so the level select always has the latest data
            CropData[] allCrops = CropLibraryBuilder.Build();

            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // the player brings its own camera
            if (Camera.main != null) Object.DestroyImmediate(Camera.main.gameObject);

            // decor, light, sky and fog shared with the test scenes
            GameObject environment = EnvironmentArt.CreateEnvironment();
            EnvironmentArt.ApplyLighting();
            AddSeasons(environment);

            // ---- systems ----
            GameObject flow = Place(GameFlowPrefab, Vector3.zero, missing);
            GameObject waterAndWeather = Place(WaterPrefab, Vector3.zero, missing);
            Place(RainPrefab, new Vector3(0f, 6f, 4f), missing);
            GameObject barrel = Place(BarrelPrefab, new Vector3(-3f, 0f, 4f), missing);

            // ---- garden and player (owner 3) ----
            GameObject garden = Place(GardenPrefab, new Vector3(0f, 0f, 4f), missing);
            Place(BellPrefab, new Vector3(3.2f, 0f, 2.5f), missing);
            GameObject player = Place(PlayerPrefab, new Vector3(0f, 0.05f, 0f), missing);

            // ---- UI (owner 6) ----
            GameObject ui = Place(UIPrefab, Vector3.zero, missing);

            GameManager game = Find<GameManager>(flow);
            WaterManager water = Find<WaterManager>(waterAndWeather);
            WeatherSystem weather = Find<WeatherSystem>(waterAndWeather);
            GardenGrid grid = Find<GardenGrid>(garden);
            ToolBelt toolBelt = Find<ToolBelt>(player);
            Interactor interactor = Find<Interactor>(player);
            MenuManager menu = Find<MenuManager>(ui);
            HudDisplay hud = Find<HudDisplay>(ui);

            // ---- links between the systems ----
            if (game != null)
            {
                SetReference(game, "garden", grid);
                SetReference(game, "weather", weather);
                SetReference(game, "water", water);
                SetBool(game, "startTestLevelOnPlay", false);
            }

            if (water != null) SetReference(water, "weather", weather);
            if (barrel != null) SetReference(Find<RainBarrel>(barrel), "water", water);
            EnvironmentArt.DressBarrel(barrel);
            if (hud != null) SetReference(hud, "water", water);
            if (toolBelt != null) SetReference(toolBelt, "hud", hud);
            if (interactor != null) SetReference(interactor, "water", water);

            if (menu != null) SetObjectArray(menu, "levels", LoadLevels(missing));

            // HUD extras: weather board (owner 4), crosshair and interaction feedback (owner 3)
            GameObject hudPanel = menu != null ? GetObjectField(menu, "hudPanel") as GameObject : null;
            if (hudPanel != null)
            {
                AddWeatherBoard(hudPanel.transform, weather, missing);
                AddInteractionFeedback(hudPanel.transform, interactor);
                AddHotbarAndHints(hudPanel.transform, toolBelt, grid, weather, water);
            }
            else
            {
                missing.Add("HudPanel of the MenuManager");
            }

            // ---- Gaston (owner 5) ----
            AddGaston(ui, grid, weather, water, missing);

            // ---- pause menu, options and garden guide: last children of the canvas, drawn on top of everything ----
            if (ui != null && menu != null) AddOverlayMenus(ui.transform, menu, toolBelt, allCrops);

            // ---- VR: XR Origin of the XR Interaction Toolkit, used instead of the desktop player on the Quest ----
            AddVR(player, environment, missing);

            if (Object.FindFirstObjectByType<EventSystem>() == null)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            }

            EnvironmentArt.FinishScene();
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
            AddToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();

            if (missing.Count == 0) Debug.Log("Main scene built: " + ScenePath);
            else Debug.LogWarning("Main scene built, but missing: " + string.Join(", ", missing));
        }

        // ---------- pieces ----------

        private static LevelData[] LoadLevels(List<string> missing)
        {
            List<LevelData> levels = new List<LevelData>();
            foreach (string path in CropLibraryBuilder.LevelPaths)
            {
                LevelData level = AssetDatabase.LoadAssetAtPath<LevelData>(path);
                if (level != null) levels.Add(level);
                else missing.Add(path);
            }
            return levels.ToArray();
        }

        // the weather board is a screen panel: it goes in the HUD, so it is only visible while playing
        private static void AddWeatherBoard(Transform hudPanel, WeatherSystem weather, List<string> missing)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BoardPrefab);
            if (prefab == null)
            {
                missing.Add(BoardPrefab);
                return;
            }

            GameObject board = (GameObject)PrefabUtility.InstantiatePrefab(prefab, hudPanel);
            SetReference(Find<WeatherBoard>(board), "weather", weather);

            // "Today" panel moved under the HUD top bar (90 px) so it does not cover the tool name
            Transform today = board.transform.Find("Today Panel");
            if (today != null) ((RectTransform)today).anchoredPosition = new Vector2(-30f, -120f);

            // forecast line under the top bar, between Gaston (left) and today's weather (right):
            // the bottom of the screen is for the tool hotbar
            RectTransform forecast = board.transform.Find("Forecast Panel") as RectTransform;
            if (forecast != null)
            {
                forecast.anchorMin = forecast.anchorMax = forecast.pivot = new Vector2(0.5f, 1f);
                forecast.anchoredPosition = new Vector2(HudColumnX, -100f);
                forecast.sizeDelta = new Vector2(HudColumnWidth, 52f);
                RectTransform line = forecast.Find("Forecast") as RectTransform;
                if (line != null) line.sizeDelta = new Vector2(HudColumnWidth - 24f, 40f);
                TMP_Text lineText = line != null ? line.GetComponent<TMP_Text>() : null;
                if (lineText != null)
                {
                    lineText.enableAutoSizing = true;
                    lineText.fontSizeMin = 14f;
                    lineText.fontSizeMax = 24f;
                }
            }
        }

        // seasons: light, sky, colours of the decor, falling petals / leaves / snow
        private static void AddSeasons(GameObject environment)
        {
            GameObject seasons = new GameObject("Seasons");
            SeasonVisuals visuals = seasons.AddComponent<SeasonVisuals>();
            if (environment != null) SetReference(visuals, "environmentRoot", environment.transform);
            SetReference(visuals, "particleMaterial", EnvironmentArt.ParticleMaterial());
        }

        private static void AddHotbarAndHints(Transform hudPanel, ToolBelt toolBelt, GardenGrid grid, WeatherSystem weather, WaterManager water)
        {
            RectTransform hotbar = FullScreenChild("ToolHotbar", hudPanel);
            SetReference(hotbar.gameObject.AddComponent<ToolHotbar>(), "toolBelt", toolBelt);

            RectTransform hints = FullScreenChild("GardenHints", hudPanel);
            GardenHints garden = hints.gameObject.AddComponent<GardenHints>();
            SetReference(garden, "garden", grid);
            SetReference(garden, "weather", weather);
            SetReference(garden, "water", water);
        }

        private static void AddOverlayMenus(Transform canvas, MenuManager menu, ToolBelt toolBelt, CropData[] allCrops)
        {
            RectTransform guideRoot = FullScreenChild("GardenGuide", canvas);
            GardenGuide guide = guideRoot.gameObject.AddComponent<GardenGuide>();
            SetReference(guide, "toolBelt", toolBelt);
            SetObjectArray(guide, "allCrops", allCrops);

            RectTransform pauseRoot = FullScreenChild("PauseMenu", canvas);
            PauseMenu pause = pauseRoot.gameObject.AddComponent<PauseMenu>();
            SetReference(pause, "mainMenuPanel", GetObjectField(menu, "mainMenuPanel"));
            SetReference(pause, "guide", guide);
        }

        private static RectTransform FullScreenChild(string name, Transform parent)
        {
            GameObject child = new GameObject(name, typeof(RectTransform));
            RectTransform rect = (RectTransform)child.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static void AddInteractionFeedback(Transform hudPanel, Interactor interactor)
        {
            GameObject root = new GameObject("InteractionFeedback", typeof(RectTransform));
            RectTransform rect = (RectTransform)root.transform;
            rect.SetParent(hudPanel, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            CreateText("Crosshair", root.transform, new Vector2(0f, 0f), new Vector2(60f, 60f), 40f, TextAlignmentOptions.Center).text = "+";
            TextMeshProUGUI target = CreateText("TargetText", root.transform, new Vector2(0f, -100f), new Vector2(800f, 90f), 24f, TextAlignmentOptions.Top);
            TextMeshProUGUI message = CreateText("MessageText", root.transform, new Vector2(0f, -330f), new Vector2(1400f, 60f), 28f, TextAlignmentOptions.Center);
            target.text = "";
            message.text = "";

            InteractionFeedback feedback = root.AddComponent<InteractionFeedback>();
            SetReference(feedback, "interactor", interactor);
            SetReference(feedback, "targetText", target);
            SetReference(feedback, "messageText", message);
        }

        private static TextMeshProUGUI CreateText(string name, Transform parent, Vector2 position, Vector2 size, float fontSize, TextAlignmentOptions alignment)
        {
            GameObject textObject = new GameObject(name, typeof(RectTransform));
            RectTransform rect = (RectTransform)textObject.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;

            TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        private static void AddToBuildSettings(string scenePath)
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(scene => scene.path == scenePath);
            scenes.Insert(0, new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // Gaston goes under the canvas, not in the HUD panel that is switched off outside the levels: he hides himself
        // there but keeps loading his models, and says the intro of each level. Top left, under the HUD bar
        // (the weather of the day is on the right)
        // the same Main scene runs on desktop and on the Quest: PlatformSwitcher picks the player at start
        private static void AddVR(GameObject player, GameObject environment, List<string> missing)
        {
            GameObject rigPrefab = FindXRRig();
            if (rigPrefab == null || player == null)
            {
                missing.Add("XR Origin (XR Rig): import the Starter Assets sample of the XR Interaction Toolkit");
                return;
            }

            GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab);
            // feet on the ground where the desktop player starts, looking the same way
            Vector3 start = player.transform.position;
            rig.transform.SetPositionAndRotation(new Vector3(start.x, 0f, start.z), Quaternion.Euler(0f, player.transform.eulerAngles.y, 0f));
            Camera head = rig.GetComponentInChildren<Camera>(true);

            // a thin line from the right controller, yellow on a tile or the bell
            GameObject pointerObject = new GameObject("Garden Pointer");
            pointerObject.transform.SetParent(rig.transform, false);
            LineRenderer line = pointerObject.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.widthMultiplier = 0.006f;
            line.numCapVertices = 2;
            line.sharedMaterial = PointerMaterial();
            line.enabled = false;

            XRGardenInput input = rig.AddComponent<XRGardenInput>();
            SetReference(input, "toolBelt", player.GetComponent<ToolBelt>());
            SetReference(input, "interactor", player.GetComponent<Interactor>());
            SetReference(input, "rightController", XRGardenInput.FindRightController(rig.transform));
            SetReference(input, "xrOrigin", rig.transform);
            SetReference(input, "pointer", line);

            // teleport anywhere on the ground (XR Interaction Toolkit 3, or 2 as a fallback)
            Transform ground = environment != null ? environment.transform.Find("Ground") : null;
            Type area = Type.GetType("UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationArea, Unity.XR.Interaction.Toolkit")
                        ?? Type.GetType("UnityEngine.XR.Interaction.Toolkit.TeleportationArea, Unity.XR.Interaction.Toolkit");
            if (ground != null && area != null && ground.GetComponent(area) == null) ground.gameObject.AddComponent(area);

            PlatformSwitcher switcher = new GameObject("PlatformSwitcher").AddComponent<PlatformSwitcher>();
            Camera desktopCamera = player.GetComponentInChildren<Camera>(true);
            SetReference(switcher, "desktopCamera", desktopCamera != null ? desktopCamera.gameObject : null);
            SetReference(switcher, "desktopBody", player.GetComponent<CharacterController>());
            SetObjectArray(switcher, "desktopOnly", new Object[] { player.GetComponent<DesktopInput>(), player.GetComponent<PlayerController>() });
            SetReference(switcher, "xrOrigin", rig);
            SetReference(switcher, "xrHead", head != null ? head.transform : null);

            // saved switched off: PlatformSwitcher turns it on when a headset is running
            rig.SetActive(false);
        }

        private static GameObject FindXRRig()
        {
            foreach (string guid in AssetDatabase.FindAssets("XR Origin (XR Rig) t:Prefab"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Contains("Starter Assets")) return AssetDatabase.LoadAssetAtPath<GameObject>(path);
            }
            return null;
        }

        private static Material PointerMaterial()
        {
            const string path = "Assets/_Project/Art/Garden/Mat_VRPointer.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Sprites/Default"));
                AssetDatabase.CreateAsset(material, path);
            }
            return material;
        }

        private static void AddGaston(GameObject ui, GardenGrid grid, WeatherSystem weather, WaterManager water, List<string> missing)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GastonPrefab);
            if (prefab == null || ui == null)
            {
                missing.Add(GastonPrefab);
                return;
            }

            GameObject gaston = (GameObject)PrefabUtility.InstantiatePrefab(prefab, ui.transform);
            RectTransform rect = (RectTransform)gaston.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(24f, -108f);

            GardenContextBuilder context = gaston.GetComponent<GardenContextBuilder>();
            SetReference(context, "garden", grid);
            SetReference(context, "weather", weather);
            SetReference(context, "water", water);
            SetBool(context, "useTestGarden", false);

            // folded at start (T or the header opens it), and the player walks again after Enter
            GardenerPanel panel = gaston.GetComponent<GardenerPanel>();
            SetBool(panel, "openAtStart", false);
            SetBool(panel, "keepTypingAfterSend", false);
        }

        // ---------- helpers ----------

        private static GameObject Place(string path, Vector3 position, List<string> missing)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                missing.Add(path);
                return null;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.position = position;
            return instance;
        }

        private static T Find<T>(GameObject root) where T : Component
        {
            return root != null ? root.GetComponentInChildren<T>(true) : null;
        }

        private static void SetReference(Object target, string field, Object value)
        {
            if (target == null) return;

            SerializedObject serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null)
            {
                Debug.LogWarning("Field '" + field + "' not found on " + target.GetType().Name);
                return;
            }
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Object GetObjectField(Object target, string field)
        {
            SerializedProperty property = new SerializedObject(target).FindProperty(field);
            return property != null ? property.objectReferenceValue : null;
        }

        private static void SetBool(Object target, string field, bool value)
        {
            SerializedObject serialized = new SerializedObject(target);
            serialized.FindProperty(field).boolValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetObjectArray(Object target, string field, Object[] values)
        {
            SerializedObject serialized = new SerializedObject(target);
            SerializedProperty list = serialized.FindProperty(field);
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
