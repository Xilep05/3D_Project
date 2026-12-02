using TMPro;
using UnityEngine;

namespace GardenWise
{
    // owner 6 - HUD shown while playing: day, water left in the barrel and current tool
    public class HudDisplay : MonoBehaviour
    {
        [SerializeField] private TMP_Text dayText;
        [SerializeField] private TMP_Text waterText;
        [SerializeField] private TMP_Text toolText;

        [Header("Scene references (owners 3 and 4), the tool belt is found automatically if empty")]
        [SerializeField] private WaterManager water;
        [SerializeField] private ToolBelt toolBelt;

        private void Awake()
        {
            if (toolBelt == null) toolBelt = FindAnyObjectByType<ToolBelt>();
        }

        private void OnEnable()
        {
            GameEvents.DayStarted += HandleDayStarted;
            GameEvents.WaterUsed += HandleWaterUsed;
            if (toolBelt == null) return;
            toolBelt.Changed += HandleToolChanged;
            HandleToolChanged(toolBelt);
        }

        private void OnDisable()
        {
            GameEvents.DayStarted -= HandleDayStarted;
            GameEvents.WaterUsed -= HandleWaterUsed;
            if (toolBelt != null) toolBelt.Changed -= HandleToolChanged;
        }

        private void HandleDayStarted(int day)
        {
            GameManager game = GameManager.Instance;
            dayText.text = "Day " + day + " / " + game.CurrentLevel.numberOfDays + "  <color=#" +
                           ColorUtility.ToHtmlStringRGB(SeasonRules.GetColor(game.CurrentSeason)) + ">" + SeasonRules.GetLabel(game.CurrentSeason) + "</color>";

            // the rain can fill the barrel during the night
            ShowWater();
        }

        private void HandleWaterUsed(float litres, WaterSource source, bool wasted)
        {
            ShowWater();
        }

        private void ShowWater()
        {
            if (water == null) return;
            waterText.text = "Barrel: " + Mathf.RoundToInt(water.BarrelLitres) + " / " + Mathf.RoundToInt(water.BarrelCapacity) + " L";
        }

        private void HandleToolChanged(ToolBelt belt)
        {
            ShowTool(belt.GetLabel());
        }

        public void ShowTool(string toolName)
        {
            if (toolText != null) toolText.text = "Tool: " + toolName;
        }
    }
}
