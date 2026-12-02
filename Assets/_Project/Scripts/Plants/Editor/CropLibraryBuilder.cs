using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static GardenWise.BuilderTools;

namespace GardenWise
{
    // menu "GardenWise > Build Crops and Levels": every crop of the game (Data/Crops) and the 5 levels (Data/Levels).
    // Crops use the models of the Quaternius crops pack (strawberry = berry bush, zucchini = watermelon vine);
    // basil uses the Art/Crops/Basil_1-4 prefabs (Quaternius Plant_3 at 4 sizes, edited by hand)
    // (Art/Crops). Run again at any time: existing assets are updated, never duplicated.
    // Also called by "Build Main Scene", so the Main scene always has the latest levels.
    public static class CropLibraryBuilder
    {
        private const string CropFolder = "Assets/_Project/Data/Crops";
        private const string LevelFolder = "Assets/_Project/Data/Levels";
        private const string PackModels = "Assets/_Project/Art/ThirdParty/Quaternius_Crops/Models";
        private const string ModelFolder = "Assets/_Project/Art/Crops";

        public static readonly string[] LevelPaths =
        {
            LevelFolder + "/Level_FirstSprouts.asset",
            LevelFolder + "/Level_SummerDuo.asset",
            LevelFolder + "/Level_DrySpell.asset",
            LevelFolder + "/Level_AutumnHarvest.asset",
            LevelFolder + "/Level_FourSeasons.asset"
        };

        private const WeatherType S = WeatherType.Sunny;
        private const WeatherType R = WeatherType.Rainy;
        private const WeatherType H = WeatherType.HeatWave;
        private const WeatherType F = WeatherType.Frost;

        [MenuItem("GardenWise/Build Crops and Levels")]
        public static void BuildFromMenu()
        {
            Build();
            Debug.Log("Crops and levels built: " + CropFolder + ", " + LevelFolder);
        }

        // returns every crop, in the order of the garden guide
        public static CropData[] Build()
        {
            CreateFolder("Assets/_Project/Data", "Crops");
            CreateFolder("Assets/_Project/Data", "Levels");
            CreateFolder("Assets/_Project/Art", "Crops");

            // radish and lettuce are owner 2's assets: only the new fields are filled, her water and growth values stay
            CropData radish = Crop("Radishes", "Radish", CropFamily.Vegetable, Season.Spring, true, 40f, 70f, 4, PackStages("Beet"),
                                   "Radishes grow fast and like regular watering.", keepValues: true);
            CropData lettuce = Crop("Lettuce", "Lettuce", CropFamily.Vegetable, Season.Spring, true, 50f, 80f, 7, PackStages("Lettuce"),
                                    "Lettuce likes a soil that stays a bit wet.", keepValues: true);
            CropData carrot = Crop("Carrot", "Carrot", CropFamily.Vegetable, Season.Summer, true, 35f, 65f, 7, PackStages("Carrot"),
                                   "Carrots like a light soil that is never soaked. Sown in summer, picked in autumn: a little frost makes them sweeter.");
            CropData tomato = Crop("Tomato", "Tomato", CropFamily.Fruit, Season.Summer, false, 45f, 75f, 7, PackStages("Tomato"),
                                   "Water tomatoes at the foot, never on the leaves, and mulch them when it is hot.");
            CropData pumpkin = Crop("Pumpkin", "Pumpkin", CropFamily.Vegetable, Season.Summer, false, 45f, 75f, 9, PackStages("Pumpkin"),
                                    "Pumpkins grow all summer long and must be picked in autumn, before the frost.");
            CropData basil = Crop("Basil", "Basil", CropFamily.Herb, Season.Summer, false, 40f, 70f, 5, BasilStages(),
                                  "Basil loves the heat but not wet feet: let the top of the soil dry between two waterings.");
            CropData strawberry = Crop("Strawberry", "Strawberry", CropFamily.Fruit, Season.Spring, true, 45f, 75f, 8, PackStages("BushBerries"),
                                       "Strawberries need steady water while the fruits swell. Straw mulch keeps the berries clean and the soil moist.");
            CropData zucchini = Crop("Zucchini", "Zucchini", CropFamily.Vegetable, Season.Summer, false, 50f, 80f, 7, PackStages("Watermelon"),
                                     "Zucchini is very thirsty: a drip line at its feet saves a lot of water.");

            // companion planting: crops that help each other when they grow side by side
            Friends(tomato, basil);
            Friends(radish, carrot, lettuce);
            Friends(lettuce, radish, strawberry, carrot);
            Friends(carrot, radish, lettuce);
            Friends(basil, tomato, zucchini);
            Friends(strawberry, lettuce);
            Friends(zucchini, basil);
            Friends(pumpkin);

            CropData[] all = { radish, lettuce, carrot, tomato, basil, strawberry, zucchini, pumpkin };

            Level(LevelPaths[0], "First Sprouts", Season.Spring, 0, new[] { radish, lettuce },
                  new[] { S, S, R, S, S, R, S, S }, 60f, true, 2, 0, 0,
                  "Sowing and regular watering",
                  "Welcome to your first garden! It is spring: sow radishes and lettuce, keep their soil in the right moisture range " +
                  "and ring the bell to end the day. Radishes are quick, lettuce is thirsty.");

            Level(LevelPaths[1], "Summer Duo", Season.Summer, 0, new[] { tomato, basil },
                  new[] { S, S, R, S, H, H, S, R, S, S }, 60f, true, 2, 0, 0,
                  "Companion planting and heat waves",
                  "Summer is here. Tomatoes and basil are best friends: plant them side by side and both grow faster. " +
                  "A heat wave is coming: mulch before it hits, or half of your water will evaporate.");

            Level(LevelPaths[2], "Dry Spell", Season.Summer, 0, new[] { strawberry, zucchini, basil },
                  new[] { S, H, S, S, R, H, H, S, S, R, H, S }, 80f, false, 2, 3, 0,
                  "Mulch and drip irrigation",
                  "No tap this time: rainwater only. Strawberries and zucchini are thirsty, so make every drop count. " +
                  "Mulch the soil and install drip lines: they water at the roots, with no waste.");

            Level(LevelPaths[3], "Autumn Harvest", Season.Autumn, 0, new[] { pumpkin, carrot, lettuce },
                  new[] { R, S, R, S, S, R, S, F, S, R, F, S }, 60f, true, 2, 1, 4,
                  "Harvest timing and frost",
                  "Autumn: the rain is back, store it in the barrel. Pumpkins hate frost, carrots do not mind. " +
                  "Watch the forecast, cover tender crops with a frost fleece on frost nights and pick before it is too late!");

            Level(LevelPaths[4], "Four Seasons", Season.Spring, 4, all,
                  new[] { S, R, S, S, H, S, R, H, R, S, F, R, F, S, F, S }, 80f, true, 4, 3, 4,
                  "Plan your garden through the year",
                  "A whole year in 16 days: the season changes every 4 days. Sow what fits each season, protect tender crops " +
                  "when winter comes and keep your water score high. Everything is unlocked.");

            AssetDatabase.SaveAssets();
            return all;
        }

        public static LevelData[] LoadLevels()
        {
            List<LevelData> levels = new List<LevelData>();
            foreach (string path in LevelPaths)
            {
                LevelData level = AssetDatabase.LoadAssetAtPath<LevelData>(path);
                if (level != null) levels.Add(level);
            }
            return levels.ToArray();
        }

        // ---------- assets ----------

        private static CropData Crop(string fileName, string cropName, CropFamily family, Season season, bool frostHardy,
                                     float idealMin, float idealMax, int days, GameObject[] models, string tip, bool keepValues = false)
        {
            string path = CropFolder + "/" + fileName + ".asset";
            CropData crop = AssetDatabase.LoadAssetAtPath<CropData>(path);
            bool isNew = crop == null;
            if (isNew)
            {
                crop = ScriptableObject.CreateInstance<CropData>();
                AssetDatabase.CreateAsset(crop, path);
            }

            crop.cropName = cropName;
            crop.family = family;
            crop.season = season;
            crop.frostHardy = frostHardy;

            if (isNew || !keepValues)
            {
                crop.idealMoistureMin = idealMin;
                crop.idealMoistureMax = idealMax;
                crop.daysToGrow = days;
                crop.maxHealth = 3;
                crop.tip = tip;
            }

            if (isNew || !keepValues || !HasModels(crop)) crop.stageModels = models;
            EditorUtility.SetDirty(crop);
            return crop;
        }

        private static bool HasModels(CropData crop)
        {
            if (crop.stageModels == null) return false;
            foreach (GameObject model in crop.stageModels)
            {
                if (model != null) return true;
            }
            return false;
        }

        private static void Friends(CropData crop, params CropData[] companions)
        {
            crop.companions = companions;
            EditorUtility.SetDirty(crop);
        }

        private static void Level(string path, string levelName, Season season, int daysPerSeason, CropData[] crops,
                                  WeatherType[] weather, float barrel, bool tap, int compost, int drip, int fleece, string skill, string intro)
        {
            LevelData level = AssetDatabase.LoadAssetAtPath<LevelData>(path);
            if (level == null)
            {
                level = ScriptableObject.CreateInstance<LevelData>();
                AssetDatabase.CreateAsset(level, path);
            }

            level.levelName = levelName;
            level.season = season;
            level.daysPerSeason = daysPerSeason;
            level.allowedCrops = crops;
            level.numberOfDays = weather.Length;
            level.weatherPerDay = weather;
            level.barrelLitresAtStart = barrel;
            level.tapAllowed = tap;
            level.compostBags = compost;
            level.dripKits = drip;
            level.frostFleeces = fleece;
            level.skill = skill;
            level.introText = intro;
            EditorUtility.SetDirty(level);
        }

        // Seed has no model (a small mound is shown), then the 4 growth models of the pack: _1 to _4
        private static GameObject[] PackStages(string modelName)
        {
            GameObject[] models = new GameObject[5];
            for (int stage = 1; stage <= 4; stage++)
            {
                models[stage] = AssetDatabase.LoadAssetAtPath<GameObject>(PackModels + "/" + modelName + "_" + stage + ".fbx");
            }
            return models;
        }

        // basil: 4 prefabs made by hand from the Quaternius Plant_3 model (Art/Crops/Basil_1 to Basil_4)
        private static GameObject[] BasilStages()
        {
            GameObject[] models = new GameObject[5];
            for (int stage = 1; stage <= 4; stage++)
            {
                models[stage] = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFolder + "/Basil_" + stage + ".prefab");
            }
            return models;
        }
    }
}
