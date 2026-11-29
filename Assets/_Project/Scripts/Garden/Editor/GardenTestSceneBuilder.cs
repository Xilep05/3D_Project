using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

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

        private const float TileSize = 1.2f;
        private const float TileGap = 0.4f;
        private const float SoilHeight = 0.2f;
        private const float FrameHeight = 0.28f;
        private const float PlankThickness = 0.08f;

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
            CreatePlantPlaceholderPrefab();
            Plant plantPrefab = CreatePlantPrefab();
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
                EnvironmentArt.DressBarrel(barrel);
            }

            GameObject rain = InstantiatePrefab(RainPrefabPath);
            if (rain != null) rain.transform.position = new Vector3(0f, 6f, 4f);
        }

        // ---------- prefabs of owner 3 ----------

        private static Plant CreatePlantPlaceholderPrefab()
        {
            GameObject root = new GameObject("Plant_Placeholder");
            root.AddComponent<Plant>();
            PlantPlaceholderView view = root.AddComponent<PlantPlaceholderView>();

            GameObject shape = CreatePart(PrimitiveType.Cylinder, "Shape", root.transform, Vector3.zero, new Vector3(0.12f, 0.025f, 0.12f), GetMaterial("Mat_PlantPlaceholder", new Color(0.3f, 0.7f, 0.25f)));
            SetReference(view, "shape", shape.transform);
            SetReference(view, "shapeRenderer", shape.GetComponent<Renderer>());

            string path = PrefabFolder + "/Plant_Placeholder.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);

            return AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<Plant>();
        }

        // the plant used by the tiles: Plant + PlantVisual, which shows the models of each CropData stage
        private static Plant CreatePlantPrefab()
        {
            CreateFolder("Assets/_Project/Prefabs", "Plants");

            GameObject root = new GameObject("Plant");
            root.AddComponent<Plant>();
            PlantVisual view = root.AddComponent<PlantVisual>();

            GameObject shape = CreatePart(PrimitiveType.Sphere, "Mound", root.transform, Vector3.zero, new Vector3(0.12f, 0.05f, 0.12f), GetMaterial("Mat_PlantPlaceholder", new Color(0.3f, 0.7f, 0.25f)));
            SetReference(view, "shape", shape.transform);
            SetReference(view, "shapeRenderer", shape.GetComponent<Renderer>());

            string path = "Assets/_Project/Prefabs/Plants/Plant.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);

            return AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<Plant>();
        }

        private static GardenGrid CreateGarden(Plant plantPrefab)
        {
            GameObject root = new GameObject("Garden_3x3");
            root.transform.position = new Vector3(0f, 0f, 4f);
            GardenGrid grid = root.AddComponent<GardenGrid>();

            Material soil = EnvironmentArt.SoilMaterial();
            Material wood = EnvironmentArt.WoodMaterial();
            Material highlight = EnvironmentArt.HighlightMaterial();
            Material mulch = EnvironmentArt.MulchMaterial();
            float step = TileSize + TileGap;

            for (int row = 0; row < 3; row++)
            {
                for (int column = 0; column < 3; column++)
                {
                    Vector3 position = new Vector3((column - 1) * step, 0f, (1 - row) * step);
                    CreateTile("SoilTile " + (row * 3 + column + 1), root.transform, position, plantPrefab, soil, wood, highlight, mulch);
                }
            }

            SavePrefab(root, "Garden_3x3");
            return grid;
        }

        // the tile root is not scaled, so the plants that grow on it are not squashed
        // each tile is a small raised bed: soil inside a wooden frame a bit higher than the soil
        private static void CreateTile(string name, Transform parent, Vector3 position, Plant plantPrefab, Material soil, Material wood, Material highlight, Material mulch)
        {
            GameObject tile = new GameObject(name);
            tile.transform.SetParent(parent, false);
            tile.transform.localPosition = position;

            float outer = TileSize + 2f * PlankThickness;
            BoxCollider box = tile.AddComponent<BoxCollider>();
            box.size = new Vector3(outer, FrameHeight, outer);
            box.center = new Vector3(0f, FrameHeight / 2f, 0f);

            GameObject soilPart = CreatePart(PrimitiveType.Cube, "Soil", tile.transform, new Vector3(0f, SoilHeight / 2f, 0f), new Vector3(TileSize, SoilHeight, TileSize), soil);
            CreateFrame("Frame", tile.transform, 0f, wood);

            // the highlight is a yellow frame slightly bigger than the wooden one, shown on top of it
            GameObject rim = CreateFrame("Highlight", tile.transform, 0.015f, highlight);
            GameObject mulchPart = CreatePart(PrimitiveType.Cube, "Mulch", tile.transform, new Vector3(0f, SoilHeight + 0.015f, 0f), new Vector3(TileSize - 0.02f, 0.03f, TileSize - 0.02f), mulch);
            GameObject compostPart = CreatePart(PrimitiveType.Cube, "Compost", tile.transform, new Vector3(0f, SoilHeight + 0.006f, 0f), new Vector3(TileSize * 0.6f, 0.012f, TileSize * 0.6f), CompostMaterial());
            GameObject fleecePart = CreateFleece(tile.transform);
            GameObject dripPart = CreateDripLine(tile.transform);
            rim.SetActive(false);
            mulchPart.SetActive(false);
            compostPart.SetActive(false);
            fleecePart.SetActive(false);
            dripPart.SetActive(false);

            GameObject plantPoint = new GameObject("PlantPoint");
            plantPoint.transform.SetParent(tile.transform, false);
            plantPoint.transform.localPosition = new Vector3(0f, SoilHeight, 0f);

            SoilTile soilTile = tile.AddComponent<SoilTile>();
            SetReference(soilTile, "plantPrefab", plantPrefab);
            SetReference(soilTile, "plantPoint", plantPoint.transform);
            SetReference(soilTile, "highlight", rim);
            SetReference(soilTile, "mulchVisual", mulchPart);
            SetReference(soilTile, "compostVisual", compostPart);
            SetReference(soilTile, "fleeceVisual", fleecePart);
            SetReference(soilTile, "dripVisual", dripPart);

            // colour from dry to wet, from owner 4
            MoistureTint tint = tile.AddComponent<MoistureTint>();
            SetReference(tint, "soilRenderer", soilPart.GetComponent<Renderer>());
        }

        // a white tunnel of fleece on three wire hoops, over the whole raised bed
        private static GameObject CreateFleece(Transform tile)
        {
            GameObject fleece = new GameObject("Fleece");
            fleece.transform.SetParent(tile, false);

            Material cloth = FleeceMaterial();
            Material wire = EnvironmentArt.Plain("Mat_Garden_Wire", new Color(0.55f, 0.57f, 0.6f), 0.6f);
            float halfWidth = TileSize / 2f;
            float height = 0.55f;

            // the tunnel: 7 flat strips along an arch, like a half cylinder
            int strips = 7;
            for (int i = 0; i < strips; i++)
            {
                float a0 = Mathf.PI * i / strips;
                float a1 = Mathf.PI * (i + 1) / strips;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * halfWidth, SoilHeight + Mathf.Sin(a0) * height, 0f);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * halfWidth, SoilHeight + Mathf.Sin(a1) * height, 0f);
                Vector3 middle = (p0 + p1) / 2f;
                float length = Vector3.Distance(p0, p1) + 0.01f;
                float angle = Mathf.Atan2(p1.y - p0.y, p1.x - p0.x) * Mathf.Rad2Deg;

                GameObject strip = CreatePart(PrimitiveType.Cube, "Cloth", fleece.transform, middle, new Vector3(length, 0.01f, TileSize), cloth);
                strip.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
                strip.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            for (int h = -1; h <= 1; h++)
            {
                for (int i = 0; i < strips; i++)
                {
                    float a = Mathf.PI * (i + 0.5f) / strips;
                    Vector3 point = new Vector3(Mathf.Cos(a) * (halfWidth + 0.01f), SoilHeight + Mathf.Sin(a) * (height + 0.01f), h * (TileSize / 2f - 0.05f));
                    GameObject piece = CreatePart(PrimitiveType.Cylinder, "Hoop", fleece.transform, point, new Vector3(0.015f, Mathf.PI * height / strips / 2f + 0.01f, 0.015f), wire);
                    piece.transform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
                }
            }
            return fleece;
        }

        // a black pipe across the bed with small drippers, fed from the side of the frame
        private static GameObject CreateDripLine(Transform tile)
        {
            GameObject drip = new GameObject("DripLine");
            drip.transform.SetParent(tile, false);

            Material pipe = EnvironmentArt.Plain("Mat_Garden_DripPipe", new Color(0.08f, 0.08f, 0.08f), 0.35f);
            Material dripper = EnvironmentArt.Plain("Mat_Garden_Dripper", new Color(0.15f, 0.45f, 0.85f), 0.5f);
            float y = SoilHeight + 0.025f;

            GameObject main = CreatePart(PrimitiveType.Cylinder, "Pipe", drip.transform, new Vector3(0f, y, -0.22f), new Vector3(0.035f, TileSize / 2f, 0.035f), pipe);
            main.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            GameObject feed = CreatePart(PrimitiveType.Cylinder, "Feed", drip.transform, new Vector3(-TileSize / 2f - 0.1f, FrameHeight / 2f + 0.05f, -0.22f), new Vector3(0.035f, 0.18f, 0.035f), pipe);
            feed.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);

            for (int i = -1; i <= 1; i++)
            {
                CreatePart(PrimitiveType.Sphere, "Dripper", drip.transform, new Vector3(i * 0.32f, y + 0.02f, -0.22f), new Vector3(0.05f, 0.05f, 0.05f), dripper);
            }
            return drip;
        }

        private static Material CompostMaterial()
        {
            return EnvironmentArt.Plain("Mat_Garden_Compost", new Color(0.17f, 0.11f, 0.07f), 0.05f);
        }

        // white, a little see-through, so the plant under it is still visible
        private static Material FleeceMaterial()
        {
            string path = ArtFolder + "/Mat_Garden_Fleece.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(EnvironmentArt.LitShader());
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = EnvironmentArt.LitShader();
            Color white = new Color(0.97f, 0.97f, 0.95f, 0.55f);
            material.color = white;

            if (material.shader.name.Contains("Universal"))
            {
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_Blend", 0f);
                material.SetFloat("_Cull", 0f);
                material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            else
            {
                material.SetFloat("_Mode", 3f);
                material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetInt("_ZWrite", 0);
                material.EnableKeyword("_ALPHABLEND_ON");
            }
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        // 4 planks around the soil; grow > 0 makes a frame slightly bigger (used for the highlight)
        private static GameObject CreateFrame(string name, Transform parent, float grow, Material material)
        {
            GameObject frame = new GameObject(name);
            frame.transform.SetParent(parent, false);

            float thickness = PlankThickness + 2f * grow;
            float height = FrameHeight + grow;
            float length = TileSize + 2f * PlankThickness + 2f * grow;
            float offset = TileSize / 2f + PlankThickness / 2f;
            float y = height / 2f;

            CreatePart(PrimitiveType.Cube, "Plank", frame.transform, new Vector3(0f, y, offset), new Vector3(length, height, thickness), material);
            CreatePart(PrimitiveType.Cube, "Plank", frame.transform, new Vector3(0f, y, -offset), new Vector3(length, height, thickness), material);
            CreatePart(PrimitiveType.Cube, "Plank", frame.transform, new Vector3(offset, y, 0f), new Vector3(thickness, height, TileSize), material);
            CreatePart(PrimitiveType.Cube, "Plank", frame.transform, new Vector3(-offset, y, 0f), new Vector3(thickness, height, TileSize), material);
            return frame;
        }

        private static void CreateBell()
        {
            GameObject root = new GameObject("DayBell");
            root.transform.position = new Vector3(3.2f, 0f, 2.5f);
            DayBell bell = root.AddComponent<DayBell>();

            Material wood = EnvironmentArt.DarkWoodMaterial();
            Material brass = EnvironmentArt.Plain("Mat_Env_Brass", new Color(0.88f, 0.68f, 0.25f), 0.75f);
            brass.SetFloat("_Metallic", 0.6f);

            CreatePart(PrimitiveType.Cylinder, "Post", root.transform, new Vector3(0f, 0.75f, 0f), new Vector3(0.1f, 0.75f, 0.1f), wood);
            CreatePart(PrimitiveType.Cube, "Arm", root.transform, new Vector3(0.2f, 1.5f, 0f), new Vector3(0.5f, 0.06f, 0.06f), wood);

            GameObject pivot = new GameObject("SwingPivot");
            pivot.transform.SetParent(root.transform, false);
            pivot.transform.localPosition = new Vector3(0.4f, 1.47f, 0f);
            CreatePart(PrimitiveType.Sphere, "Bell", pivot.transform, new Vector3(0f, -0.15f, 0f), new Vector3(0.3f, 0.3f, 0.3f), brass);

            SetReference(bell, "swingPart", pivot.transform);
            SavePrefab(root, "DayBell");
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

        private static void CreateFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }

        private static void SetReference(Object target, string field, Object value)
        {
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
