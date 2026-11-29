using UnityEngine;

namespace GardenWise
{
    // one asset per level (Create > GardenWise > Level Data), saved in Data/Levels
    [CreateAssetMenu(fileName = "NewLevel", menuName = "GardenWise/Level Data")]
    public class LevelData : ScriptableObject
    {
        public string levelName = "First Sprouts";
        public CropData[] allowedCrops;
        public int numberOfDays = 8;

        [Header("Seasons")]
        [Tooltip("Season of the first day")]
        public Season season = Season.Spring;
        [Tooltip("0 = the whole level stays in the same season. Otherwise the season moves on every N days")]
        public int daysPerSeason;

        [Header("Water")]
        public float barrelLitresAtStart = 60f;
        public bool tapAllowed = true;

        [Header("Garden supplies given at the start")]
        public int compostBags = 2;
        public int dripKits;
        public int frostFleeces;

        [Header("Weather, one entry per day")]
        public WeatherType[] weatherPerDay;

        [Header("Stars (in %)")]
        public float harvestFor2Stars = 60f;
        public float waterFor2Stars = 50f;
        public float harvestFor3Stars = 80f;
        public float waterFor3Stars = 75f;

        [Header("Intro")]
        [TextArea] public string introText = "Welcome! Let's grow radishes and lettuce this spring.";
        [Tooltip("The gardening skill this level teaches, shown on the intro panel")]
        public string skill = "Sowing and regular watering";

        public Season GetSeason(int day)
        {
            if (daysPerSeason <= 0) return season;
            int steps = Mathf.Max(0, day - 1) / daysPerSeason;
            return (Season)(((int)season + steps) % 4);
        }
    }
}
