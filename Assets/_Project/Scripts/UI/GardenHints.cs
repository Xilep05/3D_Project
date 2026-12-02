using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GardenWise
{
    // every morning, the two most useful tips for today: frost or heat wave coming, rain on its way,
    // plants too dry, too wet or ready to pick, a new season... (H shows them again, Options can turn them off)
    public class GardenHints : MonoBehaviour
    {
        [SerializeField] private GardenGrid garden;
        [SerializeField] private WeatherSystem weather;
        [SerializeField] private WaterManager water;
        [SerializeField] private float showDuration = 14f;
        [SerializeField] private int maxHints = 2;
        [Tooltip("Same free column as the forecast line, between Gaston and today's weather")]
        [SerializeField] private float columnX = 130f;
        [SerializeField] private float columnWidth = 740f;

        private Image banner;
        private TextMeshProUGUI text;
        private CanvasGroup group;
        private float timeLeft;
        private Season? announcedSeason;

        private void Awake()
        {
            if (garden == null) garden = FindAnyObjectByType<GardenGrid>();
            if (weather == null) weather = FindAnyObjectByType<WeatherSystem>();
            if (water == null) water = FindAnyObjectByType<WaterManager>();
            Build();
        }

        private void OnEnable()
        {
            GameEvents.DayStarted += HandleDayStarted;
            GameEvents.SeasonChanged += HandleSeasonChanged;
            GameEvents.GameStateChanged += HandleGameStateChanged;
            GameUI.HintsRequested += ShowNow;
        }

        private void OnDisable()
        {
            GameEvents.DayStarted -= HandleDayStarted;
            GameEvents.SeasonChanged -= HandleSeasonChanged;
            GameEvents.GameStateChanged -= HandleGameStateChanged;
            GameUI.HintsRequested -= ShowNow;
        }

        private void Update()
        {
            if (timeLeft <= 0f) return;

            timeLeft -= Time.deltaTime;
            group.alpha = Mathf.Clamp01(timeLeft / 1.5f);
            if (timeLeft <= 0f) banner.gameObject.SetActive(false);
        }

        private void Build()
        {
            banner = UIFactory.CreatePanel("HintBanner", transform, new Color(0.11f, 0.24f, 0.17f, 0.85f));
            UIFactory.Place(banner.rectTransform, new Vector2(0.5f, 1f), new Vector2(columnX, -162f), new Vector2(columnWidth, 104f));
            banner.raycastTarget = false;
            group = banner.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;

            text = UIFactory.CreateText("Text", banner.transform, "", 24f, TextAlignmentOptions.Center);
            UIFactory.Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(24f, 6f);
            text.rectTransform.offsetMax = new Vector2(-24f, -6f);
            text.enableAutoSizing = true;
            text.fontSizeMin = 16f;
            text.fontSizeMax = 24f;

            banner.gameObject.SetActive(false);
        }

        private void HandleDayStarted(int day)
        {
            if (GameSettings.ShowHints) ShowNow();
        }

        private void HandleSeasonChanged(Season season)
        {
            // the first season of a level is in the intro, only the changes are announced
            GameManager game = GameManager.Instance;
            if (game != null && game.CurrentDay > 1) announcedSeason = season;
        }

        private void HandleGameStateChanged(GameState state)
        {
            if (state == GameState.Playing) return;
            timeLeft = 0f;
            banner.gameObject.SetActive(false);
            announcedSeason = null;
        }

        public void ShowNow()
        {
            GameManager game = GameManager.Instance;
            if (game == null || !game.IsPlaying) return;

            List<GardenTip> hints = BuildHints(game);
            if (hints.Count == 0) hints.Add(new GardenTip("All is well in the garden. Check the forecast before you water."));
            List<GardenTip> shown = hints.GetRange(0, Mathf.Min(maxHints, hints.Count));

            // Gaston reads them out in his bubble when he is in the scene, and sees when the player has done them:
            // the banner is only the fallback
            if (GameEvents.RaiseTipsShown(shown))
            {
                timeLeft = 0f;
                banner.gameObject.SetActive(false);
                return;
            }

            List<string> lines = new List<string>();
            foreach (GardenTip tip in shown) lines.Add(tip.text);
            text.text = string.Join("\n", lines);
            banner.gameObject.SetActive(true);
            group.alpha = 1f;
            timeLeft = showDuration;
        }

        // most urgent first; a tip that asks for a tool knows the tiles it is about (Gaston closes it once done)
        private List<GardenTip> BuildHints(GameManager game)
        {
            List<GardenTip> hints = new List<GardenTip>();

            if (announcedSeason.HasValue)
            {
                hints.Add(new GardenTip("<color=#" + ColorUtility.ToHtmlStringRGB(SeasonRules.GetColor(announcedSeason.Value)) + ">" +
                                        SeasonRules.GetChangeMessage(announcedSeason.Value) + "</color>"));
                announcedSeason = null;
            }

            List<SoilTile> dry = new List<SoilTile>();
            List<SoilTile> wet = new List<SoilTile>();
            List<SoilTile> ready = new List<SoilTile>();
            List<SoilTile> atRisk = new List<SoilTile>();
            List<SoilTile> dead = new List<SoilTile>();
            int unmulched = 0;

            if (garden != null)
            {
                foreach (SoilTile tile in garden.Tiles)
                {
                    Plant plant = tile.CurrentPlant;
                    if (plant == null || plant.Data == null) continue;
                    if (plant.IsDead) { dead.Add(tile); continue; }

                    if (plant.IsReady) ready.Add(tile);
                    else if (tile.Moisture < plant.Data.idealMoistureMin && !tile.HasDrip) dry.Add(tile);
                    else if (tile.Moisture > plant.Data.idealMoistureMax) wet.Add(tile);

                    if (WeatherSystem.IsAtRiskOfFrost(tile)) atRisk.Add(tile);
                    if (!tile.HasMulch) unmulched++;
                }
            }

            WeatherType today = weather != null ? weather.Today : WeatherType.Sunny;
            WeatherType tomorrow = weather != null ? weather.Tomorrow : WeatherType.Sunny;

            if (today == WeatherType.Frost && atRisk.Count > 0)
                hints.Add(new GardenTip("<color=#9FD3FF>Frost tonight!</color> Cover " + Names(atRisk) + " with a frost fleece (" + KeyBindings.GetToolKey(GardenTool.FrostFleece) + ").",
                    GardenTool.FrostFleece, atRisk));
            if (ready.Count > 0)
                hints.Add(new GardenTip(NamesAre(ready) + " ready: pick with the basket (" + KeyBindings.GetToolKey(GardenTool.HarvestBasket) + ") before it is too late.",
                    GardenTool.HarvestBasket, ready));
            if (today == WeatherType.HeatWave && unmulched > 0)
                hints.Add(new GardenTip("<color=#FFB060>Heat wave:</color> without mulch (" + KeyBindings.GetToolKey(GardenTool.Mulch) + ") half of each pour evaporates and the soil dries twice as fast.",
                    GardenTool.Mulch, null));
            if (today == WeatherType.Rainy)
                hints.Add(new GardenTip("<color=#8EC9FF>Rain tonight:</color> it will water the garden and fill the barrel. Save your water today."));
            if (dry.Count > 0 && today != WeatherType.Rainy)
                hints.Add(new GardenTip(NamesAre(dry) + " too dry: water now (" + KeyBindings.GetToolKey(GardenTool.WateringCan) + ").",
                    GardenTool.WateringCan, dry));
            if (wet.Count > 0)
                hints.Add(new GardenTip(NamesAre(wet) + " too wet: stop watering, roots can rot."));
            if (tomorrow == WeatherType.Frost && atRisk.Count > 0 && today != WeatherType.Frost)
                hints.Add(new GardenTip("Frost is forecast tomorrow: keep a fleece ready for " + Names(atRisk) + "."));
            if (water != null && water.BarrelLitres < water.LitresPerPour && !water.TapAllowed)
                hints.Add(new GardenTip("The barrel is empty and the tap is closed: mulch and drip lines make every drop count."));
            if (dead.Count > 0)
                hints.Add(new GardenTip("Clear dead plants with the basket (" + KeyBindings.GetToolKey(GardenTool.HarvestBasket) + ") to free the tile.",
                    GardenTool.HarvestBasket, dead));
            if (garden != null && CountEmpty() == garden.Tiles.Count && game.CurrentDay <= 2)
                hints.Add(new GardenTip("Start by sowing (" + KeyBindings.GetToolKey(GardenTool.SeedBag) + "). Plant friends side by side: they grow faster. " +
                                        KeyBindings.GetKeyName(GameAction.GardenGuide) + " opens the garden guide.", GardenTool.SeedBag, null));

            return hints;
        }

        private int CountEmpty()
        {
            int empty = 0;
            foreach (SoilTile tile in garden.Tiles)
            {
                if (tile.CurrentPlant == null) empty++;
            }
            return empty;
        }

        // "Tomato, Basil and Lettuce" (each name once)
        private static string Names(List<SoilTile> tiles)
        {
            List<string> unique = Unique(tiles);
            if (unique.Count == 1) return unique[0];
            return string.Join(", ", unique.GetRange(0, unique.Count - 1)) + " and " + unique[unique.Count - 1];
        }

        // "Tomato is" / "Tomato and Basil are"
        private static string NamesAre(List<SoilTile> tiles)
        {
            return Names(tiles) + (Unique(tiles).Count > 1 ? " are" : " is");
        }

        private static List<string> Unique(List<SoilTile> tiles)
        {
            List<string> unique = new List<string>();
            foreach (SoilTile tile in tiles)
            {
                string name = tile.CurrentPlant.Data.cropName;
                if (!unique.Contains(name)) unique.Add(name);
            }
            return unique;
        }
    }
}
