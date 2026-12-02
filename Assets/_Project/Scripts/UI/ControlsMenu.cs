using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GardenWise
{
    // Options > Change keys, only from the main menu: click an action, then press its new key or mouse button
    // built in code by PauseMenu like the options screen; Esc cancels a change, or goes back to the options
    public class ControlsMenu : MonoBehaviour
    {
        private const string DefaultHelp = "Click an action, then press its new key or mouse button.";

        public event Action Closed;

        private static KeyCode[] candidates;

        private GameObject screen;
        private TextMeshProUGUI help;
        private Button resetButton;
        private Button backButton;
        private readonly Dictionary<GameAction, Button> buttons = new Dictionary<GameAction, Button>();
        private readonly Dictionary<GameAction, TextMeshProUGUI> values = new Dictionary<GameAction, TextMeshProUGUI>();

        private bool listening;
        private bool interactable = true;
        private GameAction waitingFor;
        private int listenFrame;

        public bool IsOpen
        {
            get { return screen != null && screen.activeSelf; }
        }

        private void Awake()
        {
            Build();
            screen.SetActive(false);
            KeyBindings.Changed += Refresh;
        }

        private void OnDestroy()
        {
            KeyBindings.Changed -= Refresh;
        }

        public void Open()
        {
            listening = false;
            SetInteractable(true);
            Refresh();
            help.text = DefaultHelp;
            screen.SetActive(true);
        }

        public void Close()
        {
            listening = false;
            screen.SetActive(false);
            Closed?.Invoke();
        }

        private void Update()
        {
            if (!IsOpen) return;

            // the buttons come back once the key or the click of the change is released,
            // otherwise releasing a click over a row would start a new change at once
            if (!listening && !interactable && !Input.anyKey) SetInteractable(true);

            if (!listening)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) Close();
                return;
            }

            // the click on the row that started the change is not the new key
            if (Time.frameCount == listenFrame) return;

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                listening = false;
                Refresh();
                help.text = DefaultHelp;
                return;
            }

            foreach (KeyCode key in GetCandidates())
            {
                if (!Input.GetKeyDown(key)) continue;
                Assign(waitingFor, key);
                return;
            }
        }

        private void StartListening(GameAction action)
        {
            if (listening) return;

            listening = true;
            waitingFor = action;
            listenFrame = Time.frameCount;
            SetInteractable(false);
            values[action].text = "<color=#FFCC33>Press a key...</color>";
            help.text = "New key for <color=#FFCC33>" + KeyBindings.GetLabel(action) + "</color>  (Esc cancels)";
        }

        private void Assign(GameAction action, KeyCode key)
        {
            listening = false;
            GameAction? swapped = KeyBindings.Set(action, key);

            if (swapped.HasValue)
            {
                help.text = KeyBindings.Describe(key) + " was on " + KeyBindings.GetLabel(swapped.Value) + ", which now uses " +
                            "<color=#FFCC33>" + KeyBindings.GetKeyName(swapped.Value) + "</color>.";
            }
            else
            {
                help.text = KeyBindings.GetLabel(action) + ": <color=#FFCC33>" + KeyBindings.Describe(key) + "</color>";
            }
        }

        private void ResetKeys()
        {
            KeyBindings.ResetToDefaults();
            help.text = "Default keys are back.";
        }

        private void Refresh()
        {
            foreach (KeyValuePair<GameAction, TextMeshProUGUI> pair in values)
            {
                pair.Value.text = KeyBindings.GetKeyName(pair.Key);
            }
        }

        private void SetInteractable(bool on)
        {
            interactable = on;
            foreach (Button button in buttons.Values)
            {
                button.interactable = on;
            }
            if (resetButton != null) resetButton.interactable = on;
            if (backButton != null) backButton.interactable = on;
        }

        // every key of the keyboard and every mouse button that KeyBindings accepts
        private static KeyCode[] GetCandidates()
        {
            if (candidates != null) return candidates;

            List<KeyCode> list = new List<KeyCode>();
            foreach (KeyCode key in Enum.GetValues(typeof(KeyCode)))
            {
                if (KeyBindings.CanBind(key) && !list.Contains(key)) list.Add(key);
            }
            candidates = list.ToArray();
            return candidates;
        }

        // ---------- screen ----------

        private void Build()
        {
            screen = UIFactory.CreateBlocker("ControlsScreen", transform).gameObject;

            Image window = UIFactory.CreatePanel("Window", screen.transform, UIFactory.DarkGreen);
            UIFactory.Place(window.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300f, 880f));
            UIFactory.AddColumn(window.gameObject, 6f, 32);

            TextMeshProUGUI title = UIFactory.CreateText("Title", window.transform, "Controls", 52f, TextAlignmentOptions.Center);
            title.color = UIFactory.Gold;
            title.fontStyle = FontStyles.Bold;
            UIFactory.SetHeight(title, 70f);

            help = UIFactory.CreateText("Help", window.transform, DefaultHelp, 26f, TextAlignmentOptions.Center);
            UIFactory.SetHeight(help, 44f);

            RectTransform columns = UIFactory.CreateRect("Columns", window.transform);
            UIFactory.SetHeight(columns, 540f);

            Transform left = CreateColumn("Left", columns, 0f, 0.5f);
            AddSection(left, "Move and act");
            for (GameAction action = GameAction.MoveForward; action <= GameAction.Tips; action++)
            {
                AddRow(left, action);
            }

            Transform right = CreateColumn("Right", columns, 0.5f, 1f);
            AddSection(right, "Tools");
            for (GameAction action = GameAction.Tool1; action <= GameAction.Tool7; action++)
            {
                AddRow(right, action);
            }

            TextMeshProUGUI fixedKeys = UIFactory.CreateText("Fixed", window.transform,
                "<alpha=#99>Always: Esc pause   Mouse look   Wheel change tool   Arrows walk   Keypad 1-7 tools", 22f, TextAlignmentOptions.Center);
            UIFactory.SetHeight(fixedKeys, 40f);

            RectTransform row = UIFactory.CreateRect("Buttons", window.transform);
            UIFactory.SetHeight(row, 90f);
            resetButton = UIFactory.CreateButton("Reset", row, "Default keys", new Vector2(330f, 72f), ResetKeys);
            UIFactory.Place(resetButton.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(330f, 72f));
            resetButton.GetComponent<Image>().color = UIFactory.ButtonDark;
            backButton = UIFactory.CreateButton("Back", row, "Back", new Vector2(330f, 72f), Close);
            UIFactory.Place(backButton.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(330f, 72f));
        }

        private static Transform CreateColumn(string name, RectTransform parent, float from, float to)
        {
            RectTransform column = UIFactory.CreateRect(name, parent);
            column.anchorMin = new Vector2(from, 0f);
            column.anchorMax = new Vector2(to, 1f);
            column.offsetMin = Vector2.zero;
            column.offsetMax = Vector2.zero;
            UIFactory.AddColumn(column.gameObject, 6f, 10);
            return column;
        }

        // "Walk forward      [ Z / W ]": a click on the key starts the change
        private void AddRow(Transform parent, GameAction action)
        {
            RectTransform row = UIFactory.CreateRect(action.ToString(), parent);
            UIFactory.SetHeight(row, 62f);

            TextMeshProUGUI name = UIFactory.CreateText("Name", row, KeyBindings.GetLabel(action), 28f, TextAlignmentOptions.MidlineLeft);
            name.rectTransform.anchorMin = new Vector2(0f, 0f);
            name.rectTransform.anchorMax = new Vector2(0.55f, 1f);
            name.rectTransform.offsetMin = new Vector2(10f, 0f);
            name.rectTransform.offsetMax = Vector2.zero;

            Button button = UIFactory.CreateButton("Key", row, KeyBindings.GetKeyName(action), Vector2.zero, () => StartListening(action));
            RectTransform rect = button.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.57f, 0.06f);
            rect.anchorMax = new Vector2(1f, 0.94f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = new Vector2(-6f, 0f);

            TextMeshProUGUI value = button.GetComponentInChildren<TextMeshProUGUI>();
            value.fontSize = 26f;
            value.enableAutoSizing = true;
            value.fontSizeMax = 26f;
            value.fontSizeMin = 14f;

            buttons[action] = button;
            values[action] = value;
        }

        private static void AddSection(Transform parent, string text)
        {
            TextMeshProUGUI section = UIFactory.CreateText(text, parent, text.ToUpper(), 22f, TextAlignmentOptions.BottomLeft);
            section.color = new Color(1f, 1f, 1f, 0.6f);
            section.characterSpacing = 4f;
            UIFactory.SetHeight(section, 40f);
        }
    }
}
