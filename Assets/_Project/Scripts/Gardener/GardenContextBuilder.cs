using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GardenWise
{
    // owner 5 - describes the garden to Gaston: reads the real game systems,
    // or a test garden edited in the Inspector when those systems are not in the scene
    public class GardenContextBuilder : MonoBehaviour
    {
        [Header("Real game systems (found in the scene when left empty)")]
        [SerializeField] private GardenGrid garden;
        [SerializeField] private WeatherSystem weather;
        [SerializeField] private WaterManager water;

        [Header("Test garden (for a scene without the other systems)")]
        [SerializeField] private bool useTestGarden;
        [SerializeField] private GardenSnapshot testGarden = new GardenSnapshot
        {
            levelName = "First Sprouts",
            season = Season.Spring,
            day = 2,
            numberOfDays = 8,
            weatherToday = WeatherType.Sunny,
            weatherTomorrow = WeatherType.HeatWave,
            barrelLitres = 42f,
            tapAllowed = true,
            plants = new List<PlantSnapshot>
            {
                new PlantSnapshot
                {
                    cropName = "Radish", stage = GrowthStage.Sprout, health = 3, maxHealth = 3,
                    moisture = 55f, idealMoistureMin = 40f, idealMoistureMax = 70f
                },
                new PlantSnapshot
                {
                    cropName = "Lettuce", stage = GrowthStage.Young, health = 2, maxHealth = 3,
                    moisture = 22f, idealMoistureMin = 50f, idealMoistureMax = 80f
                },
                new PlantSnapshot
                {
                    cropName = "Carrot", stage = GrowthStage.Seed, health = 3, maxHealth = 3,
                    moisture = 90f, idealMoistureMin = 40f, idealMoistureMax = 65f, mulched = true
                }
            }
        };

        // so the prefab works in the game with nothing to plug in
        private void Awake()
        {
            if (useTestGarden) return;

            if (garden == null) garden = FindAnyObjectByType<GardenGrid>();
            if (weather == null) weather = FindAnyObjectByType<WeatherSystem>();
            if (water == null) water = FindAnyObjectByType<WaterManager>();
        }

        // the text given to the model with every question
        public string Describe()
        {
            return Capture().Describe();
        }

        public GardenSnapshot Capture()
        {
            if (useTestGarden) return testGarden;

            GardenSnapshot snapshot = new GardenSnapshot();
            GameManager game = GameManager.Instance;

            if (game != null && game.CurrentLevel != null)
            {
                snapshot.levelName = game.CurrentLevel.levelName;
                snapshot.skill = game.CurrentLevel.skill;
                snapshot.season = game.CurrentSeason;
                snapshot.day = game.CurrentDay;
                snapshot.numberOfDays = game.CurrentLevel.numberOfDays;
            }

            snapshot.weatherKnown = weather != null;
            if (weather != null)
            {
                snapshot.weatherToday = weather.Today;
                snapshot.weatherTomorrow = weather.Tomorrow;
            }

            snapshot.waterKnown = water != null;
            if (water != null)
            {
                snapshot.barrelLitres = water.BarrelLitres;
                snapshot.tapAllowed = water.TapAllowed;
            }

            if (garden == null) return snapshot;

            foreach (SoilTile tile in garden.Tiles)
            {
                Plant plant = tile.CurrentPlant;
                if (plant == null || plant.Data == null) continue;

                snapshot.plants.Add(new PlantSnapshot
                {
                    cropName = plant.Data.cropName,
                    stage = plant.Stage,
                    health = plant.Health,
                    maxHealth = plant.Data.maxHealth,
                    moisture = tile.Moisture,
                    idealMoistureMin = plant.Data.idealMoistureMin,
                    idealMoistureMax = plant.Data.idealMoistureMax,
                    mulched = tile.HasMulch,
                    composted = tile.HasCompost,
                    fleece = tile.HasFleece,
                    drip = tile.HasDrip,
                    frostTender = !plant.Data.frostHardy,
                    growthRate = SeasonRules.GrowthRate(plant.Data, snapshot.season),
                    companionNear = garden.HasCompanionNear(tile),
                    growth = plant.Progress,
                    daysToGrow = plant.Data.daysToGrow
                });
            }

            return snapshot;
        }
    }

    // plain picture of the garden at one moment: the only thing Gaston knows about the game
    [Serializable]
    public class GardenSnapshot
    {
        [Header("Level")]
        public string levelName = "";
        public string skill = "";
        public Season season = Season.Spring;
        public int day = 1;
        public int numberOfDays = 8;

        [Header("Weather")]
        public bool weatherKnown = true;
        public WeatherType weatherToday = WeatherType.Sunny;
        public WeatherType weatherTomorrow = WeatherType.Sunny;

        [Header("Water")]
        public bool waterKnown = true;
        public float barrelLitres = 60f;
        public bool tapAllowed = true;

        [Header("Plants")]
        public List<PlantSnapshot> plants = new List<PlantSnapshot>();

        // with the conclusion already drawn for each plant ("too dry, water it"): a small model is bad at comparing numbers by itself
        public string Describe()
        {
            StringBuilder text = new StringBuilder();
            text.AppendLine("Garden state:");

            if (!string.IsNullOrEmpty(levelName))
            {
                int daysLeft = Mathf.Max(numberOfDays - day, 0);
                if (!string.IsNullOrEmpty(skill)) text.AppendLine("Skill this level teaches: " + skill + ".");
                text.AppendLine("Level \"" + levelName + "\", " + SeasonRules.GetLabel(season).ToLowerInvariant() + ", day " + day + " of " + numberOfDays +
                                " (" + daysLeft + (daysLeft == 1 ? " day" : " days") + " left after today).");
            }

            if (weatherKnown)
            {
                text.AppendLine("Weather: today " + Today(weatherToday) + ". Tomorrow " + Tomorrow(weatherTomorrow) + ".");
            }

            if (waterKnown)
            {
                text.AppendLine("Water: " + Mathf.RoundToInt(barrelLitres) + " L in the rain barrel. " +
                                (tapAllowed ? "Tap allowed, keep it as a last resort." : "No tap in this level."));
            }

            text.AppendLine("Controls (the player's keys): " + Controls() + ".");

            if (plants == null || plants.Count == 0)
            {
                text.AppendLine("Plants: no plant yet.");
                return text.ToString();
            }

            text.AppendLine("Plants (one line per plant of the garden):");
            foreach (PlantSnapshot plant in plants)
            {
                string ideal = " (" + Mathf.RoundToInt(plant.moisture) + ", ideal " + Mathf.RoundToInt(plant.idealMoistureMin) +
                               " to " + Mathf.RoundToInt(plant.idealMoistureMax) + ")";

                if (plant.stage == GrowthStage.Dead)
                {
                    text.AppendLine("- " + plant.cropName + ": dead plant. To do: clear it with the harvest basket to free the tile.");
                    continue;
                }

                if (plant.stage == GrowthStage.Ready)
                {
                    text.AppendLine("- " + plant.cropName + ": ripe, health " + plant.health + "/" + plant.maxHealth + ". To do: harvest it now.");
                    continue;
                }

                string soil;
                List<string> toDo = new List<string>();
                if (plant.moisture < plant.idealMoistureMin && !plant.drip)
                {
                    soil = "soil too dry" + ideal;
                    toDo.Add("water it");
                }
                else if (plant.moisture > plant.idealMoistureMax)
                {
                    soil = "soil too wet" + ideal;
                    toDo.Add("stop watering it and wait for the soil to dry");
                }
                else
                {
                    soil = plant.moisture < plant.idealMoistureMin ? "soil a little dry, the drip line tops it up tonight" + ideal : "soil nicely moist" + ideal;
                }

                bool frostTonight = weatherToday == WeatherType.Frost;
                bool frostTomorrow = weatherTomorrow == WeatherType.Frost;
                if (plant.frostTender && !plant.fleece && frostTonight) toDo.Add("cover it with a frost fleece before night");
                else if (plant.frostTender && !plant.fleece && frostTomorrow) toDo.Add("keep a frost fleece ready for tomorrow");

                List<string> extras = new List<string>();
                if (plant.mulched) extras.Add("mulched");
                if (plant.composted) extras.Add("composted");
                if (plant.fleece) extras.Add("under a frost fleece");
                if (plant.drip) extras.Add("drip line");
                if (plant.companionNear) extras.Add("a friend crop next to it (grows 25% faster)");
                if (plant.growthRate <= 0f) extras.Add("does not grow in this season");
                else if (plant.growthRate < 1f) extras.Add("out of season, grows slowly");
                extras.Add(plant.frostTender ? "tender to frost" : "frost-hardy");

                string growing = plant.daysToGrow > 0
                    ? ", grown " + Mathf.RoundToInt(plant.growth * 100f) + "% (about " + Mathf.CeilToInt((1f - plant.growth) * plant.daysToGrow) + " good nights left)"
                    : "";
                text.AppendLine("- " + plant.cropName + ": " + Name(plant.stage) + growing + ", health " + plant.health + "/" + plant.maxHealth +
                                ", " + soil + ", " + string.Join(", ", extras) + ". To do: " +
                                (toDo.Count > 0 ? string.Join(", and ", toDo) : "nothing, all is well") + ".");
            }

            return text.ToString();
        }

        // the keys the player really has (they can be changed in the options)
        private static string Controls()
        {
            return "walk " + KeyBindings.GetMoveKeys() +
                   ", use the tool " + KeyBindings.GetKeyName(GameAction.UseTool) +
                   ", seed bag " + KeyBindings.GetToolKey(GardenTool.SeedBag) +
                   ", watering can " + KeyBindings.GetToolKey(GardenTool.WateringCan) +
                   ", mulch " + KeyBindings.GetToolKey(GardenTool.Mulch) +
                   ", harvest basket " + KeyBindings.GetToolKey(GardenTool.HarvestBasket) +
                   ", compost " + KeyBindings.GetToolKey(GardenTool.Compost) +
                   ", frost fleece " + KeyBindings.GetToolKey(GardenTool.FrostFleece) +
                   ", drip kit " + KeyBindings.GetToolKey(GardenTool.DripKit) +
                   ", garden guide " + KeyBindings.GetKeyName(GameAction.GardenGuide) +
                   ", today's tips " + KeyBindings.GetKeyName(GameAction.Tips) +
                   ", end the day: ring the bell";
        }

        // whole clauses, ready to be reused by the model
        private static string Today(WeatherType value)
        {
            switch (value)
            {
                case WeatherType.Rainy: return "it rains (the rain waters the garden tonight and fills the barrel)";
                case WeatherType.HeatWave: return "there is a heat wave (the soil dries very fast)";
                case WeatherType.Frost: return "frost tonight (tender crops without a fleece get hurt)";
                default: return "it is sunny";
            }
        }

        // with what tomorrow's weather will do to the soil, so the model does not have to guess
        private static string Tomorrow(WeatherType value)
        {
            switch (value)
            {
                case WeatherType.Rainy: return "it will rain (the rain will water the garden and fill the barrel)";
                case WeatherType.HeatWave: return "there will be a heat wave (the soil will dry very fast)";
                case WeatherType.Frost: return "there will be frost (very cold night)";
                default: return "it will be sunny";
            }
        }

        private static string Name(GrowthStage value)
        {
            switch (value)
            {
                case GrowthStage.Seed: return "seed";
                case GrowthStage.Sprout: return "sprout";
                case GrowthStage.Young: return "young plant";
                default: return "grown plant";
            }
        }
    }

    [Serializable]
    public class PlantSnapshot
    {
        public string cropName = "Radish";
        public GrowthStage stage = GrowthStage.Seed;
        public int health = 3;
        public int maxHealth = 3;
        [Range(0, 100)] public float moisture = 50f;
        [Range(0, 100)] public float idealMoistureMin = 40f;
        [Range(0, 100)] public float idealMoistureMax = 70f;
        public bool mulched;
        public bool composted;
        public bool fleece;
        public bool drip;
        public bool frostTender;
        [Tooltip("1 = full speed (its season), 0.5 = out of season, 0 = does not grow (winter)")]
        public float growthRate = 1f;
        public bool companionNear;
        [Range(0, 1)] public float growth;
        [Tooltip("0 = unknown")]
        public int daysToGrow;
    }
}
