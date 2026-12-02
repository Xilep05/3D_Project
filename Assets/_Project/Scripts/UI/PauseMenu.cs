using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace GardenWise
{
    // Esc during a level: Resume / Garden guide / Options / Restart level / Main menu
    // the Options screen is also reachable from the main menu (button added next to Play and Quit)
    // from the main menu only, Options also opens Controls to change the keys (ControlsMenu), not during a level
    public class PauseMenu : MonoBehaviour
    {
        [Tooltip("Main menu panel of the team UI: an Options button is added to it")]
        [SerializeField] private GameObject mainMenuPanel;
        [SerializeField] private GardenGuide guide;

        private GameObject pauseScreen;
        private GameObject optionsScreen;
        private TextMeshProUGUI levelLine;
        private TextMeshProUGUI guideLabel;
        private Button controlsButton;
        private ControlsMenu controls;

        private TextMeshProUGUI sensitivityValue;
        private TextMeshProUGUI invertValue;
        private TextMeshProUGUI fovValue;
        private TextMeshProUGUI hintsValue;
        private TextMeshProUGUI qualityValue;
        private TextMeshProUGUI shadowsValue;
        private TextMeshProUGUI postValue;
        private TextMeshProUGUI volumeValue;
        private TextMeshProUGUI fullscreenValue;

        private bool openedFromPause;

        public bool IsOpen
        {
            get { return pauseScreen.activeSelf || optionsScreen.activeSelf || (controls != null && controls.IsOpen); }
        }

        private void Awake()
        {
            BuildPauseScreen();
            BuildOptionsScreen();
            AddMainMenuButton();
            controls = gameObject.AddComponent<ControlsMenu>();
            controls.Closed += ShowOptionsAgain;
            pauseScreen.SetActive(false);
            optionsScreen.SetActive(false);
        }

        private void Start()
        {
            GameSettings.ApplyGlobal();
        }

        private void OnEnable()
        {
            GameUI.PauseRequested += Toggle;
            GameEvents.GameStateChanged += HandleGameStateChanged;
        }

        private void OnDisable()
        {
            GameUI.PauseRequested -= Toggle;
            GameEvents.GameStateChanged -= HandleGameStateChanged;
        }

        public void Toggle()
        {
            if (guide != null && guide.IsOpen)
            {
                guide.Close();
                return;
            }

            if (optionsScreen.activeSelf)
            {
                CloseOptions();
                return;
            }

            if (pauseScreen.activeSelf) Resume();
            else Open();
        }

        public void Open()
        {
            GameManager game = GameManager.Instance;
            if (game == null || !game.IsPlaying || pauseScreen.activeSelf) return;

            levelLine.text = game.CurrentLevel.levelName + "  -  Day " + game.CurrentDay + " / " + game.CurrentLevel.numberOfDays +
                             "  -  " + SeasonRules.GetLabel(game.CurrentSeason);
            guideLabel.text = "Garden guide (" + KeyBindings.GetKeyName(GameAction.GardenGuide) + ")";
            pauseScreen.SetActive(true);
            GameUI.MenuOpened();
        }

        public void Resume()
        {
            if (!pauseScreen.activeSelf) return;
            pauseScreen.SetActive(false);
            GameUI.MenuClosed();
        }

        public void OpenOptions(bool fromPause)
        {
            openedFromPause = fromPause;
            if (fromPause) pauseScreen.SetActive(false);
            else GameUI.MenuOpened();

            // the keys are changed on the main menu only, never in the middle of a level (and not in the headset)
            controlsButton.gameObject.SetActive(!fromPause && !Application.isMobilePlatform);

            RefreshOptions();
            optionsScreen.SetActive(true);
        }

        private void OpenControls()
        {
            optionsScreen.SetActive(false);
            controls.Open();
        }

        private void ShowOptionsAgain()
        {
            RefreshOptions();
            optionsScreen.SetActive(true);
        }

        private void CloseOptions()
        {
            optionsScreen.SetActive(false);
            if (openedFromPause) pauseScreen.SetActive(true);
            else GameUI.MenuClosed();
        }

        private void OpenGuide()
        {
            Resume();
            if (guide != null) guide.Open();
        }

        private void Restart()
        {
            Resume();
            if (GameManager.Instance != null) GameManager.Instance.RestartLevel();
        }

        private void QuitToMenu()
        {
            Resume();
            if (GameManager.Instance != null) GameManager.Instance.BackToMenu();
        }

        // leaving the level by any way closes the menus
        private void HandleGameStateChanged(GameState state)
        {
            if (state == GameState.Playing) return;
            if (pauseScreen.activeSelf) Resume();
        }

        // ---------- screens ----------

        private void BuildPauseScreen()
        {
            pauseScreen = UIFactory.CreateBlocker("PauseScreen", transform).gameObject;

            Image window = UIFactory.CreatePanel("Window", pauseScreen.transform, UIFactory.DarkGreen);
            UIFactory.Place(window.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 720f));
            UIFactory.AddColumn(window.gameObject, 18f, 36);

            TextMeshProUGUI title = UIFactory.CreateText("Title", window.transform, "Paused", 56f, TextAlignmentOptions.Center);
            title.color = UIFactory.Gold;
            title.fontStyle = FontStyles.Bold;
            UIFactory.SetHeight(title, 70f);

            levelLine = UIFactory.CreateText("Level", window.transform, "", 24f, TextAlignmentOptions.Center);
            UIFactory.SetHeight(levelLine, 40f);

            AddMenuButton(window.transform, "Resume", Resume);
            guideLabel = AddMenuButton(window.transform, "Garden guide (Tab)", OpenGuide).GetComponentInChildren<TextMeshProUGUI>();
            AddMenuButton(window.transform, "Options", () => OpenOptions(true));
            AddMenuButton(window.transform, "Restart level", Restart);
            AddMenuButton(window.transform, "Main menu", QuitToMenu);
        }

        private void BuildOptionsScreen()
        {
            optionsScreen = UIFactory.CreateBlocker("OptionsScreen", transform).gameObject;

            Image window = UIFactory.CreatePanel("Window", optionsScreen.transform, UIFactory.DarkGreen);
            UIFactory.Place(window.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 990f));
            UIFactory.AddColumn(window.gameObject, 6f, 32);

            TextMeshProUGUI title = UIFactory.CreateText("Title", window.transform, "Options", 52f, TextAlignmentOptions.Center);
            title.color = UIFactory.Gold;
            title.fontStyle = FontStyles.Bold;
            UIFactory.SetHeight(title, 70f);

            AddSection(window.transform, "Controls");
            sensitivityValue = UIFactory.CreateStepper(window.transform, "Mouse sensitivity", step => GameSettings.MouseSensitivity = Round(GameSettings.MouseSensitivity + step * 0.25f));
            invertValue = UIFactory.CreateStepper(window.transform, "Invert vertical look", step => GameSettings.InvertY = !GameSettings.InvertY);
            fovValue = UIFactory.CreateStepper(window.transform, "Field of view", step => GameSettings.FieldOfView += step * 5f);

            AddSection(window.transform, "Gameplay");
            hintsValue = UIFactory.CreateStepper(window.transform, "Morning tips", step => GameSettings.ShowHints = !GameSettings.ShowHints);

            AddSection(window.transform, "Graphics and sound");
            qualityValue = UIFactory.CreateStepper(window.transform, "Quality", step => GameSettings.Quality = Wrap(GameSettings.Quality + step, GameSettings.QualityNames.Length));
            shadowsValue = UIFactory.CreateStepper(window.transform, "Shadows", step => GameSettings.Shadows = !GameSettings.Shadows);
            postValue = UIFactory.CreateStepper(window.transform, "Post-processing", step => GameSettings.PostProcessing = !GameSettings.PostProcessing);
            fullscreenValue = UIFactory.CreateStepper(window.transform, "Fullscreen", step => GameSettings.Fullscreen = !GameSettings.Fullscreen);
            volumeValue = UIFactory.CreateStepper(window.transform, "Volume", step => GameSettings.MasterVolume = Round(GameSettings.MasterVolume + step * 0.1f));

            RectTransform buttons = UIFactory.CreateRect("Buttons", window.transform);
            UIFactory.SetHeight(buttons, 90f);
            Button reset = UIFactory.CreateButton("Reset", buttons, "Default settings", new Vector2(260f, 72f), () => GameSettings.ResetToDefaults());
            UIFactory.Place(reset.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(260f, 72f));
            reset.GetComponent<Image>().color = UIFactory.ButtonDark;
            controlsButton = UIFactory.CreateButton("Controls", buttons, "Change keys", new Vector2(260f, 72f), OpenControls);
            UIFactory.Place(controlsButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(260f, 72f));
            Button back = UIFactory.CreateButton("Back", buttons, "Back", new Vector2(260f, 72f), CloseOptions);
            UIFactory.Place(back.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(260f, 72f));

            GameSettings.Changed += RefreshOptions;
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= RefreshOptions;
        }

        private void RefreshOptions()
        {
            if (sensitivityValue == null) return;
            sensitivityValue.text = GameSettings.MouseSensitivity.ToString("0.00");
            invertValue.text = OnOff(GameSettings.InvertY);
            fovValue.text = Mathf.RoundToInt(GameSettings.FieldOfView) + "°";
            hintsValue.text = OnOff(GameSettings.ShowHints);
            qualityValue.text = GameSettings.QualityNames[GameSettings.Quality];
            shadowsValue.text = OnOff(GameSettings.Shadows);
            postValue.text = OnOff(GameSettings.PostProcessing);
            fullscreenValue.text = OnOff(GameSettings.Fullscreen);
            volumeValue.text = Mathf.RoundToInt(GameSettings.MasterVolume * 100f) + " %";
        }

        // a copy of the Play button of the team UI, so it has exactly the same look
        private void AddMainMenuButton()
        {
            if (mainMenuPanel == null) return;

            Transform play = mainMenuPanel.transform.Find("PlayButton");
            Transform quit = mainMenuPanel.transform.Find("QuitButton");
            if (play == null || mainMenuPanel.transform.Find("OptionsButton") != null) return;

            GameObject copy = Instantiate(play.gameObject, mainMenuPanel.transform);
            copy.name = "OptionsButton";
            RectTransform rect = (RectTransform)copy.transform;
            RectTransform playRect = (RectTransform)play;
            rect.anchoredPosition = playRect.anchoredPosition + new Vector2(0f, -130f);
            if (quit != null) ((RectTransform)quit).anchoredPosition = playRect.anchoredPosition + new Vector2(0f, -260f);

            TMP_Text label = copy.GetComponentInChildren<TMP_Text>();
            if (label != null) label.text = "Options";

            Button button = copy.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(() => OpenOptions(false));
        }

        private static Button AddMenuButton(Transform parent, string text, UnityAction action)
        {
            Button button = UIFactory.CreateButton(text, parent, text, new Vector2(500f, 84f), action);
            UIFactory.SetHeight(button, 84f);
            return button;
        }

        private static void AddSection(Transform parent, string text)
        {
            TextMeshProUGUI section = UIFactory.CreateText(text, parent, text.ToUpper(), 22f, TextAlignmentOptions.BottomLeft);
            section.color = new Color(1f, 1f, 1f, 0.6f);
            section.characterSpacing = 4f;
            UIFactory.SetHeight(section, 40f);
        }

        private static string OnOff(bool value)
        {
            return value ? "On" : "Off";
        }

        private static float Round(float value)
        {
            return Mathf.Round(value * 100f) / 100f;
        }

        private static int Wrap(int value, int count)
        {
            return ((value % count) + count) % count;
        }
    }
}
