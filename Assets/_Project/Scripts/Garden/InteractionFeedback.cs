using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GardenWise
{
    // owner 3 - in the HUD: what the player is aiming at, and the result of the last action
    // ("Planted Radish", "The rain barrel is empty"...). Lives under the HUD panel of owner 6
    public class InteractionFeedback : MonoBehaviour
    {
        [SerializeField] private Interactor interactor;
        [SerializeField] private TMP_Text targetText;
        [SerializeField] private TMP_Text messageText;
        [SerializeField] private float messageDuration = 3f;

        private float messageTimeLeft;
        private Image targetBackdrop;
        private Image messageBackdrop;

        private void Awake()
        {
            if (interactor == null) interactor = FindAnyObjectByType<Interactor>();
            targetBackdrop = UIFactory.CreateBackdrop(targetText);
            messageBackdrop = UIFactory.CreateBackdrop(messageText);
        }

        private void OnEnable()
        {
            if (interactor != null) interactor.Message += Show;
            if (messageText != null) messageText.text = "";
        }

        private void OnDisable()
        {
            if (interactor != null) interactor.Message -= Show;
        }

        private void Update()
        {
            if (messageTimeLeft > 0f)
            {
                messageTimeLeft -= Time.deltaTime;
                if (messageTimeLeft <= 0f && messageText != null) messageText.text = "";
            }

            if (targetText != null) targetText.text = DescribeTarget();
            UIFactory.FitBackdrop(targetBackdrop, targetText);
            UIFactory.FitBackdrop(messageBackdrop, messageText);
        }

        private string DescribeTarget()
        {
            if (interactor == null) return "";
            if (interactor.TargetBell != null) return "Bell: click to end the day";

            SoilTile tile = interactor.TargetTile;
            if (tile == null) return "";

            string text = DescribeSoil(tile);
            Plant plant = tile.CurrentPlant;
            if (plant == null || plant.Data == null) return text;

            text += "\n" + DescribePlant(tile, plant);
            string notes = GrowthNotes(tile, plant);
            if (notes.Length > 0) text += "\n" + notes;
            return text;
        }

        private static string DescribeSoil(SoilTile tile)
        {
            string text = "Moisture " + Mathf.RoundToInt(tile.Moisture) + " / 100";
            if (tile.HasMulch) text += ", mulch";
            if (tile.HasCompost) text += ", compost";
            if (tile.HasDrip) text += ", drip line";
            if (tile.HasFleece) text += ", fleece";
            return text;
        }

        private static string DescribePlant(SoilTile tile, Plant plant)
        {
            CropData crop = plant.Data;
            if (plant.IsDead) return "<color=#C08A5A>" + crop.cropName + " is dead: clear it with the basket</color>";

            string state = plant.IsReady ? "<color=#FFCC33>ready to pick</color>" : plant.Stage + ", " + Mathf.RoundToInt(plant.Progress * 100f) + " %";
            string text = crop.cropName + " (" + state + "), health " + plant.Health + "/" + crop.maxHealth +
                          ", likes " + Mathf.RoundToInt(crop.idealMoistureMin) + " to " + Mathf.RoundToInt(crop.idealMoistureMax);

            if (tile.Moisture < crop.idealMoistureMin) text += "  <color=#FFB060>too dry</color>";
            else if (tile.Moisture > crop.idealMoistureMax) text += "  <color=#8EC9FF>too wet</color>";
            return text;
        }

        // companion bonus, season and frost: what speeds up, slows down or threatens this plant
        private static string GrowthNotes(SoilTile tile, Plant plant)
        {
            if (plant.IsDead) return "";

            CropData crop = plant.Data;
            string notes = "";
            GardenGrid grid = tile.GetComponentInParent<GardenGrid>();
            if (grid != null && grid.HasCompanionNear(tile)) notes += "<color=#9CE07A>companion bonus</color>  ";

            GameManager game = GameManager.Instance;
            if (game != null && game.CurrentLevel != null && !plant.IsReady)
            {
                float rate = SeasonRules.GrowthRate(crop, game.CurrentSeason);
                if (rate <= 0f) notes += "<color=#9FD3FF>no growth in " + SeasonRules.GetLabel(game.CurrentSeason).ToLower() + "</color>  ";
                else if (rate < 1f) notes += "<color=#FFCC55>out of season, grows slowly</color>  ";
            }
            if (!crop.frostHardy && !tile.HasFleece) notes += "<alpha=#AA>tender to frost";
            return notes;
        }

        private void Show(string message)
        {
            if (messageText == null) return;
            messageText.text = message;
            messageTimeLeft = messageDuration;
        }
    }
}
