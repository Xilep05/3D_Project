using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GardenWise
{
    // owner 3 - the ONLY script that reads the keyboard and the mouse for the player
    // ZQSD or WASD or arrows: walk / mouse: look / 1-7 or wheel: tool / left click: use
    // Esc: pause menu / Tab: garden guide / H: today's tips
    // for the VR version this component is disabled and the XR rig calls the same ToolBelt and Interactor methods
    public class DesktopInput : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private ToolBelt toolBelt;
        [SerializeField] private Interactor interactor;
        [SerializeField] private Camera viewCamera;

        private bool cursorLocked;
        private bool wasPlaying;
        private bool typing;
        private bool lockedBeforeTyping;
        private bool reopenAfterMenu;
        private int lockFrame = -1;

        private void Awake()
        {
            if (player == null) player = GetComponent<PlayerController>();
            if (toolBelt == null) toolBelt = GetComponent<ToolBelt>();
            if (interactor == null) interactor = GetComponent<Interactor>();
            if (viewCamera == null) viewCamera = GetComponentInChildren<Camera>();
        }

        private void OnDisable()
        {
            SetCursorLocked(false);
        }

        private void Update()
        {
            // in the menus and on the results screen the mouse is free and the player does not move
            bool playing = IsPlaying();
            if (!playing)
            {
                if (cursorLocked) SetCursorLocked(false);
                interactor.ClearAim();
                player.Move(Vector2.zero);
                wasPlaying = false;
                return;
            }

            if (!wasPlaying) SetCursorLocked(true);
            wasPlaying = true;

            // typing in a text field of the UI (a question to Gaston): the keys go to the field, the player stands still
            if (IsTypingInUI())
            {
                if (!typing) lockedBeforeTyping = cursorLocked;
                typing = true;
                if (cursorLocked) SetCursorLocked(false);
                player.Move(Vector2.zero);
                interactor.ClearAim();
                return;
            }

            if (typing)
            {
                typing = false;
                if (lockedBeforeTyping) SetCursorLocked(true);
            }

            ReadMenuKeys();

            // pause menu, options or garden guide open: the mouse is free for the buttons, the player stands still
            if (GameUI.IsMenuOpen)
            {
                if (cursorLocked) SetCursorLocked(false);
                player.Move(Vector2.zero);
                interactor.ClearAim();
                reopenAfterMenu = true;
                return;
            }

            if (reopenAfterMenu)
            {
                reopenAfterMenu = false;
                SetCursorLocked(true);
            }

            if (!cursorLocked)
            {
                player.Move(Vector2.zero);
                interactor.ClearAim();
                // first click takes the mouse back, it does not use the tool (a click on the UI stays on the UI)
                if (Input.GetMouseButtonDown(0) && !IsPointerOverUI()) SetCursorLocked(true);
                return;
            }

            player.Move(ReadMove());
            player.Look(new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")));

            ReadToolKeys();

            if (viewCamera != null) interactor.Aim(viewCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)));
            // the click that started the level (Start button) or closed a menu must not plant a seed too
            if (Input.GetMouseButtonDown(0) && Time.frameCount != lockFrame) interactor.UseCurrentTool();
        }

        private void ReadToolKeys()
        {
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) toolBelt.Select(GardenTool.SeedBag);
            if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) toolBelt.Select(GardenTool.WateringCan);
            if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) toolBelt.Select(GardenTool.Mulch);
            if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)) toolBelt.Select(GardenTool.HarvestBasket);
            if (Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Keypad5)) toolBelt.Select(GardenTool.Compost);
            if (Input.GetKeyDown(KeyCode.Alpha6) || Input.GetKeyDown(KeyCode.Keypad6)) toolBelt.Select(GardenTool.FrostFleece);
            if (Input.GetKeyDown(KeyCode.Alpha7) || Input.GetKeyDown(KeyCode.Keypad7)) toolBelt.Select(GardenTool.DripKit);

            float wheel = Input.mouseScrollDelta.y;
            if (wheel > 0f) toolBelt.SelectNext(-1);
            else if (wheel < 0f) toolBelt.SelectNext(1);
        }

        // the menus decide themselves whether they open or close (Esc also closes the guide)
        private static void ReadMenuKeys()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) GameUI.RequestPause();
            if (Input.GetKeyDown(KeyCode.Tab)) GameUI.RequestGuide();
            if (Input.GetKeyDown(KeyCode.H) && !GameUI.IsMenuOpen) GameUI.RequestHints();
        }

        private static bool IsTypingInUI()
        {
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            TMP_InputField field = selected != null ? selected.GetComponent<TMP_InputField>() : null;
            return field != null && field.isFocused;
        }

        private static bool IsPointerOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        // AZERTY (ZQSD) and QWERTY (WASD) keyboards both work, arrows too
        private static Vector2 ReadMove()
        {
            float x = 0f;
            float y = 0f;

            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x += 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.Q) || Input.GetKey(KeyCode.LeftArrow)) x -= 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.Z) || Input.GetKey(KeyCode.UpArrow)) y += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) y -= 1f;

            return new Vector2(x, y);
        }

        private static bool IsPlaying()
        {
            GameManager game = GameManager.Instance;
            return game == null || game.IsPlaying;
        }

        private void SetCursorLocked(bool locked)
        {
            if (locked && !cursorLocked) lockFrame = Time.frameCount;
            cursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
