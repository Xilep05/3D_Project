using UnityEngine;

namespace GardenWise
{
    // one asset per crop (Create > GardenWise > Crop Data), saved in Data/Crops
    [CreateAssetMenu(fileName = "NewCrop", menuName = "GardenWise/Crop Data")]
    public class CropData : ScriptableObject
    {
        public string cropName = "Radish";
        public CropFamily family = CropFamily.Vegetable;

        [Header("Season")]
        [Tooltip("Main growing season. The crop also grows at full speed in the next season (sown in spring, picked in summer)")]
        public Season season = Season.Spring;
        [Tooltip("Survives frost nights without a fleece and keeps growing slowly in winter")]
        public bool frostHardy;

        [Header("Water")]
        [Range(0, 100)] public float idealMoistureMin = 40f;
        [Range(0, 100)] public float idealMoistureMax = 70f;

        [Header("Growth")]
        public int daysToGrow = 6;
        public int maxHealth = 3;
        [Tooltip("Crops that grow faster on a neighbouring tile (companion planting)")]
        public CropData[] companions = new CropData[0];

        [Header("Visuals: one model per stage (Seed, Sprout, Young, Mature, Ready)")]
        public GameObject[] stageModels = new GameObject[5];

        [Header("Education")]
        [TextArea] public string tip = "Radishes like regular watering and grow fast.";

        public bool IsCompanionOf(CropData other)
        {
            if (other == null || companions == null) return false;
            foreach (CropData companion in companions)
            {
                if (companion == other) return true;
            }
            return false;
        }
    }
}
