using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static GardenWise.BuilderTools;

namespace GardenWise
{
    // owner 3 - menu "GardenWise > Build Test_Garden Scene": builds the test scene and the garden / player prefabs
    // run it again at any time to rebuild the scene from scratch
    public static class GardenTestSceneBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/Tests/Test_Garden.unity";
        private const string LevelPath = "Assets/_Project/Data/Levels/Test_Garden_Level.asset";
        private const string PrefabFolder = "Assets/_Project/Prefabs/Garden";
        private const string ArtFolder = "Assets/_Project/Art/Garden";

        // prefabs of owner 4, used when they exist in the project
        private const string WaterPrefabPath = "Assets/_Project/Prefabs/Water/WaterAndWeather.prefab";
        private const string BarrelPrefabPath = "Assets/_Project/Prefabs/Water/RainBarrel.prefab";
        private const string RainPrefabPath = "Assets/_Project/Prefabs/Water/Rain.prefab";


        [MenuItem("GardenWise/Build Test_Garden Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            CreateFolder("Assets/_Project/Art", "Garden");
            CreateFolder("Assets/_Project/Prefabs", "Garden");
            CreateFolder("Assets/_Project/Data", "Crops");
            CreateFolder("Assets/_Project/Data", "Levels");

            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // the player brings its own camera
            if (Camera.main != null) Object.DestroyImmediate(Camera.main.gameObject);

            // every crop of the game (Data/Crops), so all the tools and crops can be tried in this scene
            CropData[] seeds = CropLibraryBuilder.Build();
            LevelData level = GetTestLevel(seeds);

            // decor, light, sky and fog shared with the Main scene
            EnvironmentArt.CreateEnvironment();
            EnvironmentArt.ApplyLighting();

            // water and weather of owner 4
            WaterManager water;
            WeatherSystem weather;
            CreateWaterAndWeather(out water, out weather);

            // other systems needed to run the day loop in this test scene
            GameObject managers = new GameObject("TestManagers");
            GameManager game = managers.AddComponent<GameManager>();
            ScoreManager score = managers.AddComponent<ScoreManager>();

            // prefabs: plant (owner 2's PlantVisual), 3x3 garden, bell, player
            CreateFolder("Assets/_Project/Prefabs", "Plants");
            CreatePlantPrefab("Plant_Placeholder", PrimitiveType.Cylinder, new Vector3(0.12f, 0.025f, 0.12f), PrefabFolder + "/Plant_Placeholder.prefab");
            Plant plantPrefab = CreatePlantPrefab("Plant", PrimitiveType.Sphere, new Vector3(0.12f, 0.05f, 0.12f), "Assets/_Project/Prefabs/Plants/Plant.prefab");
            GardenGrid garden = CreateGarden(plantPrefab);
            CreateBell();
            GameObject player = CreatePlayer(seeds);

            // UI of the test scene
            Transform canvas = CreateCanvas();
            CreateText("Crosshair", canvas, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60f, 60f), 40f, TextAlignmentOptions.Center).text = "+";
            TextMeshProUGUI target = CreateText("Target", canvas, new Vector2(0.5f, 0.5f), new Vector2(0f, -110f), new Vector2(700f, 120f), 24f, TextAlignmentOptions.Top);
            TextMeshProUGUI tool = CreatePanelText("Tool", canvas, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(560f, 60f), 28f);
            tool.alignment = TextAlignmentOptions.Center;
            TextMeshProUGUI message = CreateText("Message", canvas, new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(1400f, 50f), 26f, TextAlignmentOptions.Center);
            TextMeshProUGUI stats = CreatePanelText("Stats", canvas, new Vector2(0f, 1f), new Vector2(30f, -30f), new Vector2(720f, 300f), 22f);
            target.text = "";
            message.text = "";

            GardenTestControls controls = managers.AddComponent<GardenTestControls>();
            SetReference(controls, "toolBelt", player.GetComponent<ToolBelt>());
            SetReference(controls, "interactor", player.GetComponent<Interactor>());
            SetReference(controls, "water", water);
            SetReference(controls, "weather", weather);
            SetReference(controls, "score", score);
            SetReference(controls, "toolText", tool);
            SetReference(controls, "targetText", target);
            SetReference(controls, "statsText", stats);
            SetReference(controls, "messageText", message);

            // the GameManager starts the test level directly (no menu in this scene)
            SetReference(game, "garden", garden);
            SetReference(game, "weather", weather);
            SetReference(game, "water", water);
            SetReference(game, "testLevel", level);
            SetBool(game, "startTestLevelOnPlay", true);

            EnvironmentArt.FinishScene();
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("Test_Garden scene built: " + ScenePath);
        }

        // ---------- data ----------

        private static LevelData GetTestLevel(CropData[] seeds)
        {
            LevelData level = AssetDatabase.LoadAssetAtPath<LevelData>(LevelPath);
            if (level == null)
            {
                level = ScriptableObject.CreateInstance<LevelData>();
                AssetDatabase.CreateAsset(level, LevelPath);
            }

            level.levelName = "Test Garden";
            level.season = Season.Spring;
            level.allowedCrops = seeds;
            level.numberOfDays = 8;
            level.barrelLitresAtStart = 60f;
            level.tapAllowed = true;
            level.weatherPerDay = new WeatherType[]
            {
                WeatherType.Sunny, WeatherType.Sunny, WeatherType.Rainy, WeatherType.Sunny,
                WeatherType.HeatWave, WeatherType.Frost, WeatherType.Rainy, WeatherType.Sunny
            };
            level.compostBags = 3;
            level.dripKits = 3;
            level.frostFleeces = 3;
            level.introText = "Test level for the garden and the player interaction.";
            EditorUtility.SetDirty(level);
            return level;
        }

        // ---------- scene ----------

        private static void CreateWaterAndWeather(out WaterManager water, out WeatherSystem weather)
        {
            GameObject systems = InstantiatePrefab(WaterPrefabPath);
            if (systems == null)
            {
                systems = new GameObject("WaterAndWeather");
                systems.AddComponent<WeatherSystem>();
                systems.AddComponent<WaterManager>();
            }

            water = systems.GetComponentInChildren<WaterManager>();
            weather = systems.GetComponentInChildren<WeatherSystem>();
            if (water == null) water = systems.AddComponent<WaterManager>();
            if (weather == null) weather = systems.AddComponent<WeatherSystem>();
            SetReference(water, "weather", weather);

            GameObject barrel = InstantiatePrefab(BarrelPrefabPath);
            if (barrel != null)
            {
                barrel.transform.position = new Vector3(-3f, 0f, 4f);
                RainBarrel gauge = barrel.GetComponent<RainBarrel>();
                if (gauge != null) SetReference(gauge, "water", water);
            }

            GameObject rain = InstantiatePrefab(RainPrefabPath);
            if (rain != null) rain.transform.position = new Vector3(0f, 6f, 4f);
        }

        // ---------- prefabs of owner 3 ----------

        // Plant + PlantVisual, which shows the models of each CropData stage (or the fallback shape)
        // "Plant" is used by the tiles; "Plant_Placeholder", a plain cylinder, by the Test_plant scene
        private static Plant CreatePlantPrefab(string name, PrimitiveType fallbackShape, Vector3 shapeScale, string path)
        {
            GameObject root = new GameObject(name);
            root.AddComponent<Plant>();
            PlantVisual view = root.AddComponent<PlantVisual>();

            GameObject shape = CreatePart(fallbackShape, "Shape", root.transform, Vector3.zero, shapeScale, GetMaterial("Mat_PlantPlaceholder", new Color(0.3f, 0.7f, 0.25f)));
            SetReference(view, "shape", shape.transform);
            SetReference(view, "shapeRenderer", shape.GetComponent<Renderer>());

            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);

            return AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<Plant>();
        }

        // the 3x3 garden is a prefab made by hand (Prefabs/Garden/Garden_3x3): on each tile a Poly Haven planter box,
        // the soil, the highlight, mulch, compost, fleece and drip line. The builder only places it
        private static GardenGrid CreateGarden(Plant plantPrefab)
        {
            GameObject garden = InstantiatePrefab(PrefabFolder + "/Garden_3x3.prefab");
            if (garden == null)
            {
                Debug.LogError("Prefabs/Garden/Garden_3x3.prefab is missing");
                return null;
            }
            garden.transform.position = new Vector3(0f, 0f, 4f);
            return garden.GetComponent<GardenGrid>();
        }

        // the day bell is a prefab made by hand (Prefabs/Garden/DayBell): a wooden post and the brass bell of Quaternius
        private static void CreateBell()
        {
            GameObject bell = InstantiatePrefab(PrefabFolder + "/DayBell.prefab");
            if (bell != null) bell.transform.position = new Vector3(3.2f, 0f, 2.5f);
        }

        private static GameObject CreatePlayer(CropData[] seeds)
        {
            GameObject root = new GameObject("Player");
            root.transform.position = new Vector3(0f, 0.05f, 0f);

            CharacterController body = root.AddComponent<CharacterController>();
            body.height = 1.8f;
            body.radius = 0.3f;
            body.center = new Vector3(0f, 0.9f, 0f);

            GameObject pivot = new GameObject("CameraPivot");
            pivot.transform.SetParent(root.transform, false);
            pivot.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            pivot.transform.localRotation = Quaternion.Euler(30f, 0f, 0f);

            Camera cam = pivot.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.clearFlags = CameraClearFlags.Skybox;
            pivot.AddComponent<AudioListener>();
            pivot.tag = "MainCamera";

            PlayerController controller = root.AddComponent<PlayerController>();
            ToolBelt toolBelt = root.AddComponent<ToolBelt>();
            Interactor interactor = root.AddComponent<Interactor>();
            DesktopInput input = root.AddComponent<DesktopInput>();
            InteractionEffects effects = root.AddComponent<InteractionEffects>();
            SetReference(effects, "interactor", interactor);
            SetReference(effects, "particleMaterial", EnvironmentArt.ParticleMaterial());

            SetReference(controller, "cameraPivot", pivot.transform);
            SetObjectArray(toolBelt, "fallbackSeeds", seeds);
            SetReference(interactor, "toolBelt", toolBelt);
            SetReference(input, "player", controller);
            SetReference(input, "toolBelt", toolBelt);
            SetReference(input, "interactor", interactor);
            SetReference(input, "viewCamera", cam);

            SavePrefab(root, "Player");
            return root;
        }

        // ---------- UI ----------

        private static Transform CreateCanvas()
        {
            GameObject canvasObject = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            return canvasObject.transform;
        }

        // a dark panel with a text inside
        private static TextMeshProUGUI CreatePanelText(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, float fontSize)
        {
            GameObject panel = new GameObject(name + " Panel", typeof(RectTransform), typeof(Image));
            Place(panel, parent, anchor, position, size);
            panel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);

            TextMeshProUGUI text = CreateText(name, panel.transform, new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(30f, 20f), fontSize, TextAlignmentOptions.TopLeft);
            return text;
        }

        private static TextMeshProUGUI CreateText(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, float fontSize, TextAlignmentOptions alignment)
        {
            GameObject textObject = new GameObject(name, typeof(RectTransform));
            Place(textObject, parent, anchor, position, size);

            TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = name;
            return text;
        }

        private static void Place(GameObject uiObject, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            RectTransform rect = (RectTransform)uiObject.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        // ---------- helpers ----------

        // a primitive without collider (only the tile, the bell and the ground are hit by the ray)
        private static GameObject CreatePart(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 localScale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;
            part.GetComponent<Renderer>().sharedMaterial = material;

            // the bell keeps its colliders so the player can click it
            if (parent.GetComponentInParent<DayBell>() == null) Object.DestroyImmediate(part.GetComponent<Collider>());
            return part;
        }

        private static GameObject InstantiatePrefab(string path)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return null;
            return (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        }

        private static Material GetMaterial(string name, Color color)
        {
            string path = ArtFolder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(EnvironmentArt.LitShader());
                AssetDatabase.CreateAsset(material, path);
            }
            material.color = color;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void SavePrefab(GameObject sceneObject, string name)
        {
            PrefabUtility.SaveAsPrefabAssetAndConnect(sceneObject, PrefabFolder + "/" + name + ".prefab", InteractionMode.AutomatedAction);
        }
    }
}
