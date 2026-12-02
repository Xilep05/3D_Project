using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GardenWise
{
    // Tab during a level: one card per crop of the level (season, water, days, frost, companions, tip)
    // and the list of tools with their key. Outside a level it shows every crop of the game
    public class GardenGuide : MonoBehaviour
    {
        [Tooltip("Shown when no level is running")]
        [SerializeField] private CropData[] allCrops = new CropData[0];
        [SerializeField] private ToolBelt toolBelt;

        private GameObject screen;
        private RectTransform cropsPage;
        private RectTransform toolsPage;
        private TextMeshProUGUI subtitle;
        private Image cropsTab;
        private Image toolsTab;
        private readonly List<GameObject> cards = new List<GameObject>();

        public bool IsOpen
        {
            get { return screen != null && screen.activeSelf; }
        }

        private void Awake()
        {
            Build();
            screen.SetActive(false);
        }

        private void OnEnable()
        {
            GameUI.GuideRequested += Toggle;
            GameEvents.GameStateChanged += HandleGameStateChanged;
        }

        private void OnDisable()
        {
            GameUI.GuideRequested -= Toggle;
            GameEvents.GameStateChanged -= HandleGameStateChanged;
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Open()
        {
            if (IsOpen || GameUI.IsMenuOpen) return;
            FillCrops();
            FillTools();
            ShowPage(true);
            screen.SetActive(true);
            GameUI.MenuOpened();
        }

        public void Close()
        {
            if (!IsOpen) return;
            screen.SetActive(false);
            GameUI.MenuClosed();
        }

        private void HandleGameStateChanged(GameState state)
        {
            if (state != GameState.Playing) Close();
        }

        private void Build()
        {
            screen = UIFactory.CreateBlocker("GardenGuide", transform).gameObject;

            Image window = UIFactory.CreatePanel("Window", screen.transform, UIFactory.DarkGreen);
            UIFactory.Place(window.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1760f, 960f));

            TextMeshProUGUI title = UIFactory.CreateText("Title", window.transform, "Garden guide", 50f, TextAlignmentOptions.Left);
            UIFactory.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(40f, -24f), new Vector2(700f, 70f));
            title.color = UIFactory.Gold;
            title.fontStyle = FontStyles.Bold;

            subtitle = UIFactory.CreateText("Subtitle", window.transform, "", 24f, TextAlignmentOptions.Left);
            UIFactory.Place(subtitle.rectTransform, new Vector2(0f, 1f), new Vector2(40f, -92f), new Vector2(1100f, 40f));

            Button crops = UIFactory.CreateButton("CropsTab", window.transform, "Crops", new Vector2(220f, 64f), () => ShowPage(true));
            UIFactory.Place(crops.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-520f, -30f), new Vector2(220f, 64f));
            cropsTab = crops.GetComponent<Image>();

            Button tools = UIFactory.CreateButton("ToolsTab", window.transform, "Tools", new Vector2(220f, 64f), () => ShowPage(false));
            UIFactory.Place(tools.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-280f, -30f), new Vector2(220f, 64f));
            toolsTab = tools.GetComponent<Image>();

            Button close = UIFactory.CreateButton("Close", window.transform, "X", new Vector2(64f, 64f), Close);
            UIFactory.Place(close.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-30f, -30f), new Vector2(64f, 64f));
            close.GetComponent<Image>().color = UIFactory.ButtonDark;

            cropsPage = UIFactory.CreateRect("CropsPage", window.transform);
            UIFactory.Stretch(cropsPage);
            cropsPage.offsetMin = new Vector2(40f, 40f);
            cropsPage.offsetMax = new Vector2(-40f, -150f);
            GridLayoutGroup grid = cropsPage.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(405f, 375f);
            grid.spacing = new Vector2(20f, 20f);
            grid.childAlignment = TextAnchor.UpperCenter;

            toolsPage = UIFactory.CreateRect("ToolsPage", window.transform);
            UIFactory.Stretch(toolsPage);
            toolsPage.offsetMin = new Vector2(40f, 40f);
            toolsPage.offsetMax = new Vector2(-40f, -150f);
            UIFactory.AddColumn(toolsPage.gameObject, 10f, 0);
        }

        private void ShowPage(bool showCrops)
        {
            cropsPage.gameObject.SetActive(showCrops);
            toolsPage.gameObject.SetActive(!showCrops);
            cropsTab.color = showCrops ? UIFactory.ButtonGreen : UIFactory.ButtonDark;
            toolsTab.color = showCrops ? UIFactory.ButtonDark : UIFactory.ButtonGreen;
        }

        private void FillCrops()
        {
            foreach (GameObject card in cards)
            {
                card.SetActive(false);
                Destroy(card);
            }
            cards.Clear();

            GameManager game = GameManager.Instance;
            LevelData level = game != null ? game.CurrentLevel : null;
            CropData[] crops = level != null && level.allowedCrops != null && level.allowedCrops.Length > 0 ? level.allowedCrops : allCrops;
            Season season = level != null ? game.CurrentSeason : Season.Spring;

            subtitle.text = level != null
                ? level.levelName + "  -  " + SeasonRules.GetLabel(season) + "  -  " + level.skill
                : "Every crop of the game";

            foreach (CropData crop in crops)
            {
                if (crop != null) cards.Add(CreateCard(crop, season, level != null));
            }
        }

        private GameObject CreateCard(CropData crop, Season season, bool inLevel)
        {
            Image card = UIFactory.CreatePanel(crop.cropName, cropsPage, UIFactory.Card);

            TextMeshProUGUI name = UIFactory.CreateText("Name", card.transform, crop.cropName, 34f, TextAlignmentOptions.TopLeft);
            UIFactory.Stretch(name.rectTransform);
            name.rectTransform.offsetMin = new Vector2(20f, 0f);
            name.rectTransform.offsetMax = new Vector2(-20f, -14f);
            name.fontStyle = FontStyles.Bold;
            name.color = SeasonRules.GetColor(crop.season);

            float rate = SeasonRules.GrowthRate(crop, season);
            StringBuilder text = new StringBuilder();
            text.AppendLine("<size=20><alpha=#99>" + crop.family + "</size><alpha=#FF>");
            text.AppendLine("<b>Seasons:</b> " + SeasonRules.GetGrowingSeasons(crop));
            if (inLevel && rate < 1f)
            {
                text.AppendLine(rate <= 0f ? "<color=#FF8866>Does not grow now</color>" : "<color=#FFCC55>Grows slowly now</color>");
            }
            text.AppendLine("<b>Water:</b> moisture " + Mathf.RoundToInt(crop.idealMoistureMin) + " to " + Mathf.RoundToInt(crop.idealMoistureMax));
            text.AppendLine("<b>Ready in:</b> " + crop.daysToGrow + " good days");
            text.AppendLine("<b>Frost:</b> " + (crop.frostHardy ? "hardy" : "<color=#9FD3FF>tender, cover it</color>"));
            string companions = CompanionList(crop);
            if (companions.Length > 0) text.AppendLine("<b>Friends:</b> " + companions);
            text.Append("<i><alpha=#CC>" + crop.tip + "</i>");

            TextMeshProUGUI body = UIFactory.CreateText("Body", card.transform, text.ToString(), 22f, TextAlignmentOptions.TopLeft);
            UIFactory.Stretch(body.rectTransform);
            body.rectTransform.offsetMin = new Vector2(20f, 14f);
            body.rectTransform.offsetMax = new Vector2(-20f, -60f);
            body.lineSpacing = 6f;
            return card.gameObject;
        }

        private static string CompanionList(CropData crop)
        {
            if (crop.companions == null) return "";
            List<string> names = new List<string>();
            foreach (CropData companion in crop.companions)
            {
                if (companion != null) names.Add(companion.cropName);
            }
            return string.Join(", ", names);
        }

        private void FillTools()
        {
            for (int i = toolsPage.childCount - 1; i >= 0; i--)
            {
                GameObject old = toolsPage.GetChild(i).gameObject;
                old.SetActive(false);
                Destroy(old);
            }

            for (int i = 0; i < ToolBelt.ToolCount; i++)
            {
                GardenTool tool = (GardenTool)i;
                Image row = UIFactory.CreatePanel(tool.ToString(), toolsPage, UIFactory.Card);
                UIFactory.SetHeight(row, 78f);

                TextMeshProUGUI key = UIFactory.CreateText("Key", row.transform, KeyBindings.GetToolKey(tool), 40f, TextAlignmentOptions.Center);
                UIFactory.Place(key.rectTransform, new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(70f, 70f));
                key.color = UIFactory.Gold;
                key.fontStyle = FontStyles.Bold;
                key.enableAutoSizing = true;
                key.fontSizeMax = 40f;
                key.fontSizeMin = 14f;

                string name = toolBelt != null ? toolBelt.GetLabel(tool) : ToolBelt.GetShortName(tool);
                TextMeshProUGUI label = UIFactory.CreateText("Text", row.transform, "<b>" + name + "</b>   <alpha=#CC>" + ToolBelt.GetDescription(tool), 26f, TextAlignmentOptions.MidlineLeft);
                UIFactory.Stretch(label.rectTransform);
                label.rectTransform.offsetMin = new Vector2(100f, 0f);
                label.rectTransform.offsetMax = new Vector2(-20f, 0f);
            }

            TextMeshProUGUI controls = UIFactory.CreateText("Controls", toolsPage,
                "<alpha=#99>" + KeyBindings.GetMoveKeys() + ": walk   Mouse: look   " + KeyBindings.GetKeyName(GameAction.UseTool) +
                ": use the tool or ring the bell   Wheel: change tool   Esc: pause   " + KeyBindings.GetKeyName(GameAction.GardenGuide) +
                ": this guide   " + KeyBindings.GetKeyName(GameAction.Tips) + ": today's tips", 22f, TextAlignmentOptions.Center);
            UIFactory.SetHeight(controls, 60f);
        }
    }
}
