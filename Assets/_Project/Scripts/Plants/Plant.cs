using UnityEngine;

namespace GardenWise
{
    // owner 2 - a growing plant: stage, health and growth each night
    public class Plant : MonoBehaviour
    {
        public CropData Data { get; private set; }
        public GrowthStage Stage { get; private set; } = GrowthStage.Seed;
        public int Health { get; private set; }

        // true once the plant has been harvested: it can't be harvested (or grow) again
        public bool IsHarvested { get; private set; }

        // days of growth, can go up by less than 1 per night (out of season) or more (compost, companion)
        public float DaysGrown { get; private set; }

        public bool IsReady
        {
            get { return Stage == GrowthStage.Ready; }
        }

        public bool IsDead
        {
            get { return Stage == GrowthStage.Dead; }
        }

        // 0 to 1, used by the HUD and the garden guide
        public float Progress
        {
            get { return Data == null || Data.daysToGrow <= 0 ? 0f : Mathf.Clamp01(DaysGrown / Data.daysToGrow); }
        }

        public void Setup(CropData crop)
        {
            Data = crop;
            Health = crop.maxHealth;
            DaysGrown = 0f;
            Stage = GrowthStage.Seed;
            IsHarvested = false;
        }

        public void GrowOneDay(float moisture)
        {
            GrowOneDay(moisture, 1f);
        }

        // called by the GameManager once per night. growthRate comes from the season, compost and companions
        public void GrowOneDay(float moisture, float growthRate)
        {
            if (Data == null || IsDead || IsReady || IsHarvested) return;

            bool goodWater = moisture >= Data.idealMoistureMin && moisture <= Data.idealMoistureMax;
            if (!goodWater)
            {
                TakeDamage(1);
                return;
            }

            DaysGrown += Mathf.Max(0f, growthRate);
            UpdateStage();
        }

        // too dry, too wet or frozen
        public void TakeDamage(int amount)
        {
            if (Data == null || IsDead || IsHarvested || amount <= 0) return;

            Health -= amount;
            if (Health > 0) return;

            Health = 0;
            Stage = GrowthStage.Dead;
            GameEvents.RaisePlantDied(this);
        }

        // compost gives back one health point
        public void Heal(int amount)
        {
            if (Data == null || IsDead || IsHarvested) return;
            Health = Mathf.Min(Health + amount, Data.maxHealth);
        }

        // returns the quality between 0 and 1
        // FIX double harvest: before, IsReady stayed true after a harvest, so a second call
        // raised the event again and the harvest was counted twice.
        public float Harvest()
        {
            if (!IsReady || IsHarvested) return 0f;

            IsHarvested = true;
            float quality = (float)Health / Data.maxHealth;
            GameEvents.RaisePlantHarvested(this, quality);
            return quality;
        }

        private void UpdateStage()
        {
            float progress = Progress;

            if (progress >= 1f) Stage = GrowthStage.Ready;
            else if (progress >= 0.66f) Stage = GrowthStage.Mature;
            else if (progress >= 0.33f) Stage = GrowthStage.Young;
            else if (progress > 0f) Stage = GrowthStage.Sprout;
        }
    }
}
