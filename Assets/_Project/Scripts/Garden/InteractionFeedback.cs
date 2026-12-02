using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GardenWise
{
    // owner 3 - in the HUD: what the player is aiming at, and the result of the last action
    // ("Planted Radish", "The rain barrel is empty"...). Lives under the HUD panel of owner 6.
    // A soil tile shows a small card under the crosshair (PlantCard): its water with the ideal zone of the plant,
    // how far the plant has grown, its health, and what covers the soil
    public class InteractionFeedback : MonoBehaviour
    {
        [SerializeField] private Interactor interactor;
        [SerializeField] private TMP_Text targetText;
        [SerializeField] private TMP_Text messageText;
        [SerializeField] private float messageDuration = 3f;

        private float messageTimeLeft;
        private Image targetBackdrop;
        private Image messageBackdrop;
        private PlantCard card;

        public PlantCard Card
        {
            get { return card; }
        }

        private void Awake()
        {
            if (interactor == null) interactor = FindAnyObjectByType<Interactor>();
            targetBackdrop = UIFactory.CreateBackdrop(targetText);
            messageBackdrop = UIFactory.CreateBackdrop(messageText);
            if (targetText != null) card = PlantCard.Create(targetText.rectTransform);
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
            if (card != null) card.Show(interactor != null && interactor.TargetBell == null ? interactor.TargetTile : null);
            UIFactory.FitBackdrop(targetBackdrop, targetText);
            UIFactory.FitBackdrop(messageBackdrop, messageText);
        }

        // the bell keeps its line of text; a soil tile gets the card with its bars
        private string DescribeTarget()
        {
            if (interactor == null) return "";
            if (interactor.TargetBell != null) return "Bell: click to end the day";
            return "";
        }

        private void Show(string message)
        {
            if (messageText == null) return;
            messageText.text = message;
            messageTimeLeft = messageDuration;
        }
    }
    // the card of the soil tile the player aims at, built from code where the target line was (no scene change):
    //   Tomato · sprout                    ■ ■ □   (health)
    //   Water   [====|■■■■■■ ideal ■|-----]  Good 62
    //   Growth  [■■■■■□□□□□]                  48 %
    //   Mulch · Tender to frost · about 3 good days to go
    // the water bar shows the plant's ideal zone, so "too dry" is seen before it is read
    public class PlantCard
    {
        // the colours of Gaston's words: water blue, frost, heat orange, leaves, gold for what is ready
        private static readonly Color Water = new Color32(0x7C, 0xC8, 0xF2, 0xFF);
        private static readonly Color Dry = new Color32(0xFF, 0xB0, 0x60, 0xFF);
        private static readonly Color Soggy = new Color32(0x6E, 0x8E, 0xFF, 0xFF);
        private static readonly Color Leaf = new Color32(0xB5, 0xE4, 0x8C, 0xFF);
        private static readonly Color Ripe = new Color32(0xFF, 0xCC, 0x33, 0xFF);
        private static readonly Color Danger = new Color32(0xFF, 0x9E, 0x8F, 0xFF);
        private static readonly Color Cream = new Color32(0xE3, 0xE0, 0xBF, 0xFF);
        private static readonly Color Track = new Color(0f, 0f, 0f, 0.45f);
        private static readonly Color Muted = new Color(1f, 1f, 1f, 0.6f);
        private const string FrostHex = "CFEFFF";
        private const string ToolHex = "E3B587";

        private const float Width = 520f;
        private const float Pad = 16f;
        private const float LabelWidth = 84f;
        private const float BarWidth = 300f;
        private const float BarHeight = 12f;
        private const int Segments = 10;
        private const int MaxPips = 6;

        public GameObject Root { get; private set; }
        public string Title { get { return title.text; } }
        public string WaterState { get { return waterState.text; } }
        public string GrowthState { get { return growthState.text; } }
        public string Notes { get { return notes.text; } }
        // 0 to 1, as drawn
        public float WaterShown { get; private set; }
        public int SegmentsFilled { get; private set; }
        public int PipsFilled { get; private set; }
        public bool IdealZoneShown { get { return idealBand.gameObject.activeSelf; } }
        public bool GrowthShown { get { return growthRow.gameObject.activeSelf; } }

        private RectTransform rect;
        private TextMeshProUGUI title;
        private TextMeshProUGUI waterState;
        private TextMeshProUGUI growthState;
        private TextMeshProUGUI notes;
        private RectTransform waterRow;
        private RectTransform growthRow;
        private RectTransform idealBand;
        private RectTransform waterFill;
        private Image waterFillImage;
        private readonly Image[] segments = new Image[Segments];
        private readonly Image[] pips = new Image[MaxPips];

        public static PlantCard Create(RectTransform where)
        {
            PlantCard card = new PlantCard();
            card.Build(where);
            return card;
        }

        private void Build(RectTransform where)
        {
            rect = UIFactory.CreateRect("PlantCard", where.parent);
            rect.anchorMin = rect.anchorMax = where.anchorMin;
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = where.anchoredPosition + new Vector2(0f, where.rect.height / 2f);
            rect.sizeDelta = new Vector2(Width, 150f);
            Root = rect.gameObject;

            Image background = Root.AddComponent<Image>();
            background.color = new Color(0.11f, 0.24f, 0.17f, 0.92f);
            background.raycastTarget = false;
            Outline line = Root.AddComponent<Outline>();
            line.effectColor = new Color(Cream.r, Cream.g, Cream.b, 0.35f);
            line.effectDistance = new Vector2(1.5f, -1.5f);

            title = Label("Title", rect, Pad, Pad, Width - 2f * Pad - MaxPips * 20f, 30f, 22f, TextAlignmentOptions.MidlineLeft);
            title.fontStyle = FontStyles.Bold;
            for (int i = 0; i < MaxPips; i++)
            {
                pips[i] = Box("Health" + (i + 1), rect, Width - Pad - (MaxPips - i) * 20f + 6f, Pad + 8f, 14f, 14f, Leaf);
            }

            waterRow = Row("Water", 0f);
            RectTransform waterTrack = Box("Track", waterRow, LabelWidth, 10f, BarWidth, BarHeight, Track).rectTransform;
            idealBand = Box("IdealZone", waterTrack, 0f, -3f, 0f, BarHeight + 6f, new Color(Water.r, Water.g, Water.b, 0.28f)).rectTransform;
            waterFillImage = Box("Level", waterTrack, 0f, 0f, 0f, BarHeight, Water);
            waterFill = waterFillImage.rectTransform;
            waterState = Label("State", waterRow, LabelWidth + BarWidth + 12f, 0f, Width - 2f * Pad - LabelWidth - BarWidth - 12f, 32f, 18f, TextAlignmentOptions.MidlineLeft);

            growthRow = Row("Growth", 0f);
            float segment = (BarWidth - (Segments - 1) * 4f) / Segments;
            for (int i = 0; i < Segments; i++) segments[i] = Box("Segment" + (i + 1), growthRow, LabelWidth + i * (segment + 4f), 10f, segment, BarHeight, Track);
            growthState = Label("State", growthRow, LabelWidth + BarWidth + 12f, 0f, Width - 2f * Pad - LabelWidth - BarWidth - 12f, 32f, 18f, TextAlignmentOptions.MidlineLeft);

            notes = Label("Notes", rect, Pad, 0f, Width - 2f * Pad, 26f, 17f, TextAlignmentOptions.TopLeft);
            notes.color = Muted;

            Root.SetActive(false);
        }

        private RectTransform Row(string label, float y)
        {
            RectTransform row = UIFactory.CreateRect(label + "Row", rect);
            Top(row, Pad, y, Width - 2f * Pad, 32f);
            TextMeshProUGUI name = Label("Label", row, 0f, 0f, LabelWidth, 32f, 18f, TextAlignmentOptions.MidlineLeft);
            name.text = label;
            name.color = Muted;
            return row;
        }

        // shows the tile, or hides the card (nothing aimed at, or the bell)
        public void Show(SoilTile tile)
        {
            if (tile == null)
            {
                if (Root.activeSelf) Root.SetActive(false);
                return;
            }

            if (!Root.activeSelf) Root.SetActive(true);

            Plant plant = tile.CurrentPlant;
            CropData crop = plant != null && !plant.IsHarvested ? plant.Data : null;
            bool dead = crop != null && plant.IsDead;

            ShowTitle(plant, crop, dead);
            ShowWater(tile.Moisture, crop);
            ShowGrowth(plant, crop, dead);
            notes.text = DescribeNotes(tile, plant, crop, dead);

            // the rows one under the other, the card as high as what it shows
            float y = Pad + 34f;
            Top(waterRow, Pad, y, Width - 2f * Pad, 32f);
            y += 32f;
            if (growthRow.gameObject.activeSelf)
            {
                Top(growthRow, Pad, y, Width - 2f * Pad, 32f);
                y += 32f;
            }

            bool hasNotes = notes.text.Length > 0;
            if (notes.gameObject.activeSelf != hasNotes) notes.gameObject.SetActive(hasNotes);
            if (hasNotes)
            {
                float height = notes.GetPreferredValues(notes.text, Width - 2f * Pad, 0f).y;
                Top(notes.rectTransform, Pad, y + 4f, Width - 2f * Pad, height);
                y += height + 4f;
            }

            rect.sizeDelta = new Vector2(Width, y + Pad);
        }

        private void ShowTitle(Plant plant, CropData crop, bool dead)
        {
            int health = 0;
            int maxHealth = 0;
            if (crop == null)
            {
                title.text = "Empty soil";
                title.color = Cream;
            }
            else if (dead)
            {
                title.text = crop.cropName + " · dead";
                title.color = Danger;
                maxHealth = crop.maxHealth;
            }
            else
            {
                title.text = crop.cropName + " · " + (plant.IsReady ? "ripe" : plant.Stage.ToString().ToLower());
                title.color = plant.IsReady ? Ripe : Color.white;
                health = plant.Health;
                maxHealth = crop.maxHealth;
            }

            // health: one pip each, red when one is left
            maxHealth = Mathf.Min(maxHealth, MaxPips);
            PipsFilled = Mathf.Clamp(health, 0, maxHealth);
            for (int i = 0; i < MaxPips; i++)
            {
                int fromRight = MaxPips - 1 - i;
                bool used = fromRight < maxHealth;
                if (pips[i].gameObject.activeSelf != used) pips[i].gameObject.SetActive(used);
                if (!used) continue;

                bool full = maxHealth - 1 - fromRight < PipsFilled;
                pips[i].color = !full ? Track : PipsFilled <= 1 ? Danger : Leaf;
            }
        }

        private void ShowWater(float moisture, CropData crop)
        {
            WaterShown = Mathf.Clamp01(moisture / 100f);
            waterFill.sizeDelta = new Vector2(BarWidth * WaterShown, BarHeight);

            bool band = crop != null;
            if (idealBand.gameObject.activeSelf != band) idealBand.gameObject.SetActive(band);
            string amount = " <alpha=#99>" + Mathf.RoundToInt(moisture);
            if (!band)
            {
                waterFillImage.color = Water;
                waterState.text = "<color=#" + ColorUtility.ToHtmlStringRGB(Water) + ">" + Mathf.RoundToInt(moisture) + " / 100</color>";
                return;
            }

            idealBand.anchoredPosition = new Vector2(BarWidth * crop.idealMoistureMin / 100f, 3f);
            idealBand.sizeDelta = new Vector2(BarWidth * (crop.idealMoistureMax - crop.idealMoistureMin) / 100f, BarHeight + 6f);

            Color colour = Water;
            string word = "Good";
            if (moisture < crop.idealMoistureMin)
            {
                colour = Dry;
                word = "Too dry";
            }
            else if (moisture > crop.idealMoistureMax)
            {
                colour = Soggy;
                word = "Too wet";
            }

            waterFillImage.color = colour;
            waterState.text = "<color=#" + ColorUtility.ToHtmlStringRGB(colour) + ">" + word + "</color>" + amount;
        }

        private void ShowGrowth(Plant plant, CropData crop, bool dead)
        {
            bool shown = crop != null && !dead;
            if (growthRow.gameObject.activeSelf != shown) growthRow.gameObject.SetActive(shown);
            if (!shown)
            {
                SegmentsFilled = 0;
                return;
            }

            bool ripe = plant.IsReady;
            SegmentsFilled = ripe ? Segments : Mathf.Clamp(Mathf.FloorToInt(plant.Progress * Segments), 0, Segments);
            for (int i = 0; i < Segments; i++) segments[i].color = i < SegmentsFilled ? (ripe ? Ripe : Leaf) : Track;

            growthState.text = ripe
                ? "<color=#" + ColorUtility.ToHtmlStringRGB(Ripe) + ">Ripe!</color>"
                : Mathf.RoundToInt(plant.Progress * 100f) + " %";
        }

        // what covers the soil, and what the season and the neighbours do to the plant
        private static string DescribeNotes(SoilTile tile, Plant plant, CropData crop, bool dead)
        {
            List<string> parts = new List<string>();
            if (tile.HasMulch) parts.Add(Tint("Mulch", ToolHex));
            if (tile.HasCompost) parts.Add(Tint("Compost", ToolHex));
            if (tile.HasDrip) parts.Add(Tint("Drip line", ToolHex));
            if (tile.HasFleece) parts.Add(Tint("Fleece", ToolHex));

            if (dead)
            {
                parts.Add(Tint("Clear it with the basket", ColorUtility.ToHtmlStringRGB(Danger)));
                return string.Join("  ·  ", parts);
            }

            if (crop == null) return string.Join("  ·  ", parts);

            GardenGrid grid = tile.GetComponentInParent<GardenGrid>();
            if (grid != null && grid.HasCompanionNear(tile)) parts.Add(Tint("Companion bonus", ColorUtility.ToHtmlStringRGB(Leaf)));

            GameManager game = GameManager.Instance;
            if (game != null && game.CurrentLevel != null && !plant.IsReady)
            {
                float rate = SeasonRules.GrowthRate(crop, game.CurrentSeason);
                if (rate <= 0f) parts.Add(Tint("No growth in " + SeasonRules.GetLabel(game.CurrentSeason).ToLower(), FrostHex));
                else if (rate < 1f) parts.Add(Tint("Out of season, grows slowly", "FFCC55"));
            }

            if (!crop.frostHardy && !tile.HasFleece) parts.Add(Tint("Tender to frost", FrostHex));
            if (!plant.IsReady && crop.daysToGrow > 0)
            {
                int days = Mathf.Max(1, Mathf.CeilToInt((1f - plant.Progress) * crop.daysToGrow));
                parts.Add("about " + days + (days == 1 ? " good day" : " good days") + " to go");
            }

            return string.Join("  ·  ", parts);
        }

        private static string Tint(string text, string hex)
        {
            return "<color=#" + hex + ">" + text + "</color>";
        }

        // placed from the top-left corner of its parent
        private static void Top(RectTransform target, float x, float y, float width, float height)
        {
            target.anchorMin = target.anchorMax = target.pivot = new Vector2(0f, 1f);
            target.anchoredPosition = new Vector2(x, -y);
            target.sizeDelta = new Vector2(width, height);
        }

        private static Image Box(string name, RectTransform parent, float x, float y, float width, float height, Color colour)
        {
            Image box = UIFactory.CreatePanel(name, parent, colour);
            box.raycastTarget = false;
            Top(box.rectTransform, x, y, width, height);
            return box;
        }

        private static TextMeshProUGUI Label(string name, RectTransform parent, float x, float y, float width, float height, float size, TextAlignmentOptions alignment)
        {
            TextMeshProUGUI text = UIFactory.CreateText(name, parent, "", size, alignment);
            text.textWrappingMode = TextWrappingModes.Normal;
            Top(text.rectTransform, x, y, width, height);
            return text;
        }
    }
}
