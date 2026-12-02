using System;
using System.Collections.Generic;
using UnityEngine;

namespace GardenWise
{
    // what the player can do with the keyboard and the mouse on PC
    public enum GameAction
    {
        MoveForward,
        MoveBack,
        MoveLeft,
        MoveRight,
        UseTool,
        GardenGuide,
        Tips,
        Tool1,
        Tool2,
        Tool3,
        Tool4,
        Tool5,
        Tool6,
        Tool7
    }

    // the keys of each action, changed in Options > Change keys on the main menu and saved with PlayerPrefs like GameSettings
    // Esc (pause) and the wheel (change tool) stay fixed, the arrows always walk and the keypad 1-7 always picks a tool
    public static class KeyBindings
    {
        public static readonly GameAction[] Actions = (GameAction[])Enum.GetValues(typeof(GameAction));

        public static event Action Changed;

        private const string Prefix = "gw_key_";
        private static Dictionary<GameAction, KeyCode[]> keys;

        public static GameAction ToolAction(GardenTool tool)
        {
            return GameAction.Tool1 + (int)tool;
        }

        public static string GetLabel(GameAction action)
        {
            switch (action)
            {
                case GameAction.MoveForward: return "Walk forward";
                case GameAction.MoveBack: return "Walk back";
                case GameAction.MoveLeft: return "Walk left";
                case GameAction.MoveRight: return "Walk right";
                case GameAction.UseTool: return "Use the tool / bell";
                case GameAction.GardenGuide: return "Garden guide";
                case GameAction.Tips: return "Today's tips";
                default: return ToolBelt.GetShortName((GardenTool)(action - GameAction.Tool1));
            }
        }

        public static KeyCode[] GetKeys(GameAction action)
        {
            Load();
            return keys[action];
        }

        public static bool IsHeld(GameAction action)
        {
            foreach (KeyCode key in GetKeys(action))
            {
                if (Input.GetKey(key)) return true;
            }
            return false;
        }

        public static bool WasPressed(GameAction action)
        {
            foreach (KeyCode key in GetKeys(action))
            {
                if (Input.GetKeyDown(key)) return true;
            }
            return false;
        }

        // "Z / W", "Left click", "Tab"
        public static string GetKeyName(GameAction action)
        {
            KeyCode[] list = GetKeys(action);
            string[] names = new string[list.Length];
            for (int i = 0; i < list.Length; i++)
            {
                names[i] = Describe(list[i]);
            }
            return string.Join(" / ", names);
        }

        public static string GetToolKey(GardenTool tool)
        {
            return GetKeyName(ToolAction(tool));
        }

        // "ZQSD / WASD" with the default keys, otherwise the four keys in the order forward, left, back, right
        public static string GetMoveKeys()
        {
            GameAction[] move = { GameAction.MoveForward, GameAction.MoveLeft, GameAction.MoveBack, GameAction.MoveRight };
            bool defaults = true;
            foreach (GameAction action in move)
            {
                if (!SameKeys(GetKeys(action), GetDefault(action))) defaults = false;
            }
            if (defaults) return "ZQSD / WASD";

            string[] names = new string[move.Length];
            bool compact = true;
            for (int i = 0; i < move.Length; i++)
            {
                names[i] = Describe(GetKeys(move[i])[0]);
                if (names[i].Length > 1) compact = false;
            }
            return string.Join(compact ? "" : " ", names);
        }

        public static string Describe(KeyCode key)
        {
            if (key >= KeyCode.Alpha0 && key <= KeyCode.Alpha9) return (key - KeyCode.Alpha0).ToString();
            if (key >= KeyCode.Keypad0 && key <= KeyCode.Keypad9) return "Num " + (key - KeyCode.Keypad0);

            switch (key)
            {
                case KeyCode.Mouse0: return "Left click";
                case KeyCode.Mouse1: return "Right click";
                case KeyCode.Mouse2: return "Middle click";
                case KeyCode.Mouse3: return "Mouse 4";
                case KeyCode.Mouse4: return "Mouse 5";
                case KeyCode.Mouse5: return "Mouse 6";
                case KeyCode.Mouse6: return "Mouse 7";
                case KeyCode.Return: return "Enter";
                case KeyCode.KeypadEnter: return "Num Enter";
                case KeyCode.LeftShift: return "Left Shift";
                case KeyCode.RightShift: return "Right Shift";
                case KeyCode.LeftControl: return "Left Ctrl";
                case KeyCode.RightControl: return "Right Ctrl";
                case KeyCode.LeftAlt: return "Left Alt";
                case KeyCode.RightAlt: return "Alt Gr";
                case KeyCode.UpArrow: return "Up";
                case KeyCode.DownArrow: return "Down";
                case KeyCode.LeftArrow: return "Left";
                case KeyCode.RightArrow: return "Right";
                default: return key.ToString();
            }
        }

        // the whole keyboard and the mouse buttons, but not Esc (pause and back) nor the gamepads
        public static bool CanBind(KeyCode key)
        {
            return key != KeyCode.None && key != KeyCode.Escape && key < KeyCode.JoystickButton0;
        }

        // gives the key to the action; the action that had this key before gets the old keys of this one (they swap)
        // returns that other action, if there was one
        public static GameAction? Set(GameAction action, KeyCode key)
        {
            if (!CanBind(key)) return null;
            Load();

            KeyCode[] old = keys[action];
            GameAction? swapped = null;

            foreach (GameAction other in Actions)
            {
                if (other == action || Array.IndexOf(keys[other], key) < 0) continue;

                List<KeyCode> rest = new List<KeyCode>(keys[other]);
                rest.Remove(key);
                if (rest.Count == 0)
                {
                    foreach (KeyCode oldKey in old)
                    {
                        if (oldKey != key) rest.Add(oldKey);
                    }
                }
                keys[other] = rest.ToArray();
                SaveOne(other);
                swapped = other;
            }

            keys[action] = new[] { key };
            SaveOne(action);
            PlayerPrefs.Save();
            Changed?.Invoke();
            return swapped;
        }

        public static void ResetToDefaults()
        {
            foreach (GameAction action in Actions)
            {
                PlayerPrefs.DeleteKey(Prefix + action);
            }
            PlayerPrefs.Save();
            keys = null;
            Changed?.Invoke();
        }

        // ZQSD and WASD both work by default, for AZERTY and QWERTY keyboards
        private static KeyCode[] GetDefault(GameAction action)
        {
            switch (action)
            {
                case GameAction.MoveForward: return new[] { KeyCode.Z, KeyCode.W };
                case GameAction.MoveBack: return new[] { KeyCode.S };
                case GameAction.MoveLeft: return new[] { KeyCode.Q, KeyCode.A };
                case GameAction.MoveRight: return new[] { KeyCode.D };
                case GameAction.UseTool: return new[] { KeyCode.Mouse0 };
                case GameAction.GardenGuide: return new[] { KeyCode.Tab };
                case GameAction.Tips: return new[] { KeyCode.H };
                default: return new[] { KeyCode.Alpha1 + (action - GameAction.Tool1) };
            }
        }

        private static void Load()
        {
            if (keys != null) return;

            keys = new Dictionary<GameAction, KeyCode[]>();
            foreach (GameAction action in Actions)
            {
                keys[action] = Parse(PlayerPrefs.GetString(Prefix + action, "")) ?? GetDefault(action);
            }
        }

        // saved as key codes separated by commas: "121" for Y
        private static KeyCode[] Parse(string saved)
        {
            if (string.IsNullOrEmpty(saved)) return null;

            List<KeyCode> list = new List<KeyCode>();
            foreach (string part in saved.Split(','))
            {
                if (int.TryParse(part, out int code) && Enum.IsDefined(typeof(KeyCode), code) && CanBind((KeyCode)code))
                {
                    list.Add((KeyCode)code);
                }
            }
            return list.Count > 0 ? list.ToArray() : null;
        }

        private static void SaveOne(GameAction action)
        {
            KeyCode[] list = keys[action];
            string[] parts = new string[list.Length];
            for (int i = 0; i < list.Length; i++)
            {
                parts[i] = ((int)list[i]).ToString();
            }
            PlayerPrefs.SetString(Prefix + action, string.Join(",", parts));
        }

        private static bool SameKeys(KeyCode[] a, KeyCode[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i]) return false;
            }
            return true;
        }
    }
}
