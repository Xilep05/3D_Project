using UnityEngine;

namespace GardenWise
{
    // shared garden rules about seasons, used by the GameManager, the hints and the garden guide
    public static class SeasonRules
    {
        public const float OutOfSeasonRate = 0.5f;
        public const float WinterHardyRate = 0.5f;
        public const float CompanionBonus = 1.25f;
        public const float CompostBonus = 1.5f;

        public static Season Next(Season season)
        {
            return Advance(season, 1);
        }

        public static Season Advance(Season season, int steps)
        {
            return (Season)(((int)season + steps) % 4);
        }

        // 1 = one day of growth per good night
        public static float GrowthRate(CropData crop, Season current)
        {
            if (crop == null) return 1f;
            if (current == Season.Winter) return crop.frostHardy ? WinterHardyRate : 0f;
            if (current == crop.season || current == Next(crop.season)) return 1f;
            return OutOfSeasonRate;
        }

        public static string GetLabel(Season season)
        {
            switch (season)
            {
                case Season.Summer: return "Summer";
                case Season.Autumn: return "Autumn";
                case Season.Winter: return "Winter";
                default: return "Spring";
            }
        }

        public static Color GetColor(Season season)
        {
            switch (season)
            {
                case Season.Summer: return new Color(1f, 0.8f, 0.2f);
                case Season.Autumn: return new Color(0.95f, 0.5f, 0.2f);
                case Season.Winter: return new Color(0.7f, 0.85f, 1f);
                default: return new Color(0.55f, 0.85f, 0.45f);
            }
        }

        // "Spring and summer", used by the garden guide
        public static string GetGrowingSeasons(CropData crop)
        {
            if (crop == null) return "";
            return GetLabel(crop.season) + " and " + GetLabel(Next(crop.season)).ToLower();
        }

        public static string GetChangeMessage(Season season)
        {
            switch (season)
            {
                case Season.Summer: return "Summer is here: long sunny days, watch out for heat waves.";
                case Season.Autumn: return "Autumn begins: more rain to store, and the first frosts are coming.";
                case Season.Winter: return "Winter: only frost-hardy crops keep growing, slowly. Cover the others.";
                default: return "Spring is back: the best time to sow!";
            }
        }
    }
}
