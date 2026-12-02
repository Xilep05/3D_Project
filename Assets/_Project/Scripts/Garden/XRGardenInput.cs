using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#else
using UnityEngine.XR;
#endif

namespace GardenWise
{
    // owner 3 - Meta Quest controls, the VR counterpart of DesktopInput: it calls the same ToolBelt, Interactor and GameUI
    // right controller: point at a tile or the bell, trigger = use the tool, A = next tool, B = previous tool,
    // grip (side button) = tool option (next seed, barrel / tap)
    // left controller: menu button = pause menu, Y = garden guide, X = morning tips
    // walking and turning are done by the XR Origin of the XR Interaction Toolkit (teleport, snap turn);
    // its jump and grab-move are switched off: they used the same buttons as the tools
    // the buttons are read through the Input System, so the XR Device Simulator works too (test without a headset)
    public class XRGardenInput : MonoBehaviour
    {
        [SerializeField] private ToolBelt toolBelt;
        [SerializeField] private Interactor interactor;
        [SerializeField] private Transform rightController;
        [SerializeField] private Transform xrOrigin;

        [Header("Pointer line")]
        [SerializeField] private LineRenderer pointer;
        [SerializeField] private float pointerLength = 4f;
        [SerializeField] private Color pointerIdle = new Color(1f, 1f, 1f, 0.35f);
        [SerializeField] private Color pointerOnTarget = new Color(1f, 0.85f, 0.2f, 0.9f);

        private Vector3 startPosition;
        private Quaternion startRotation;

#if ENABLE_INPUT_SYSTEM
        private InputAction useTool;
        private InputAction nextTool;
        private InputAction previousTool;
        private InputAction toolOption;
        private InputAction pause;
        private InputAction guide;
        private InputAction hints;
#else
        private bool triggerWasDown, primaryWasDown, secondaryWasDown, gripWasDown, menuWasDown, guideWasDown, hintsWasDown;
#endif

        private void Awake()
        {
            if (xrOrigin != null)
            {
                startPosition = xrOrigin.position;
                startRotation = xrOrigin.rotation;
                DisableRigButtons(xrOrigin);
            }

#if ENABLE_INPUT_SYSTEM
            // bound by usage, so they match the Quest Touch controllers (OpenXR) and the simulated controllers alike
            useTool = Button("Use tool", "<XRController>{RightHand}/{TriggerButton}", "<XRController>{RightHand}/triggerPressed");
            nextTool = Button("Next tool", "<XRController>{RightHand}/{PrimaryButton}");
            previousTool = Button("Previous tool", "<XRController>{RightHand}/{SecondaryButton}");
            toolOption = Button("Tool option", "<XRController>{RightHand}/{GripButton}", "<XRController>{RightHand}/gripPressed");
            pause = Button("Pause", "<XRController>{LeftHand}/{MenuButton}", "<XRController>{LeftHand}/menu");
            guide = Button("Guide", "<XRController>{LeftHand}/{SecondaryButton}");
            hints = Button("Hints", "<XRController>{LeftHand}/{PrimaryButton}");
#endif
        }

        private void OnEnable()
        {
            GameEvents.GameStateChanged += HandleGameStateChanged;
#if ENABLE_INPUT_SYSTEM
            SetActions(true);
#endif
        }

        private void OnDisable()
        {
            GameEvents.GameStateChanged -= HandleGameStateChanged;
            if (pointer != null) pointer.enabled = false;
#if ENABLE_INPUT_SYSTEM
            SetActions(false);
#endif
        }

        private void OnDestroy()
        {
#if ENABLE_INPUT_SYSTEM
            foreach (InputAction action in AllActions())
            {
                if (action != null) action.Dispose();
            }
#endif
        }

        private void Update()
        {
            // the menus work whenever a level is running, even when a menu is already open (to close it)
            if (PressedPause()) GameUI.RequestPause();
            if (PressedGuide()) GameUI.RequestGuide();
            bool hintsPressed = PressedHints();

            GameManager game = GameManager.Instance;
            bool playing = game == null || game.IsPlaying;
            Ray ray = rightController != null ? new Ray(rightController.position, rightController.forward) : default;

            // menu open, intro / results screen, or the ray is on a button: the trigger clicks the UI, not the garden
            if (!playing || GameUI.IsMenuOpen || rightController == null || interactor == null || PointsAtButton(ray))
            {
                if (interactor != null) interactor.ClearAim();
                if (pointer != null) pointer.enabled = false;
                ConsumeGardenButtons();
                return;
            }

            if (hintsPressed) GameUI.RequestHints();

            interactor.Aim(ray);
            DrawPointer(ray);

            if (PressedUse()) interactor.UseCurrentTool();
            if (PressedNextTool()) toolBelt.SelectNext(1);
            if (PressedPreviousTool()) toolBelt.SelectNext(-1);
            if (PressedToolOption()) toolBelt.Select(toolBelt.CurrentTool);
        }

        // true when the right ray is on a button, slider or toggle of a floating panel
        private static bool PointsAtButton(Ray ray)
        {
            foreach (Selectable selectable in Selectable.allSelectablesArray)
            {
                if (selectable == null || !selectable.IsInteractable()) continue;
                RectTransform rect = selectable.transform as RectTransform;
                if (rect == null) continue;

                Plane plane = new Plane(rect.forward, rect.position);
                float distance;
                if (!plane.Raycast(ray, out distance) || distance > 10f) continue;

                Vector3 local = rect.InverseTransformPoint(ray.GetPoint(distance));
                if (rect.rect.Contains(new Vector2(local.x, local.y))) return true;
            }
            return false;
        }

        private void DrawPointer(Ray ray)
        {
            if (pointer == null) return;

            bool onTarget = interactor.TargetTile != null || interactor.TargetBell != null;
            float length = pointerLength;
            RaycastHit hit;
            if (Physics.Raycast(ray, out hit, pointerLength, ~0, QueryTriggerInteraction.Ignore)) length = hit.distance;

            pointer.enabled = true;
            pointer.positionCount = 2;
            pointer.SetPosition(0, ray.origin);
            pointer.SetPosition(1, ray.origin + ray.direction * length);
            Color color = onTarget ? pointerOnTarget : pointerIdle;
            pointer.startColor = color;
            pointer.endColor = new Color(color.r, color.g, color.b, color.a * 0.3f);
        }

        // each level starts from the same place, facing the garden (like PlayerController on desktop)
        private void HandleGameStateChanged(GameState state)
        {
            if (state != GameState.LevelIntro || xrOrigin == null) return;
            xrOrigin.SetPositionAndRotation(startPosition, startRotation);
        }

        // the starter rig of the XR Interaction Toolkit jumps on A and moves the world with the grip:
        // both clash with the tool buttons and are of no use in the garden
        private static void DisableRigButtons(Transform rig)
        {
            foreach (MonoBehaviour behaviour in rig.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour == null) continue;
                string type = behaviour.GetType().Name;
                if (type == "JumpProvider" || type == "GrabMoveProvider" || type == "TwoHandedGrabMoveProvider")
                {
                    behaviour.enabled = false;
                }
            }
        }

        // used by the scene builder: finds the right hand of an XR Origin (XR Interaction Toolkit starter rig)
        public static Transform FindRightController(Transform rig)
        {
            foreach (Transform child in rig.GetComponentsInChildren<Transform>(true))
            {
                if (child.name.Contains("Right") && child.name.Contains("Controller")) return child;
            }
            return null;
        }

#if ENABLE_INPUT_SYSTEM
        private static InputAction Button(string name, params string[] bindings)
        {
            InputAction action = new InputAction(name, InputActionType.Button);
            foreach (string binding in bindings) action.AddBinding(binding);
            return action;
        }

        private InputAction[] AllActions()
        {
            return new[] { useTool, nextTool, previousTool, toolOption, pause, guide, hints };
        }

        private void SetActions(bool on)
        {
            foreach (InputAction action in AllActions())
            {
                if (action == null) continue;
                if (on) action.Enable();
                else action.Disable();
            }
        }

        private bool PressedUse() { return useTool.WasPressedThisFrame(); }
        private bool PressedNextTool() { return nextTool.WasPressedThisFrame(); }
        private bool PressedPreviousTool() { return previousTool.WasPressedThisFrame(); }
        private bool PressedToolOption() { return toolOption.WasPressedThisFrame(); }
        private bool PressedPause() { return pause.WasPressedThisFrame(); }
        private bool PressedGuide() { return guide.WasPressedThisFrame(); }
        private bool PressedHints() { return hints.WasPressedThisFrame(); }
        private void ConsumeGardenButtons() { }
#else
        // Input System not active: the built-in XR API of Unity (headset only, the simulator is not seen)
        private static bool Pressed(XRNode node, InputFeatureUsage<bool> button, ref bool wasDown)
        {
            InputDevice device = InputDevices.GetDeviceAtXRNode(node);
            bool down;
            if (!device.isValid || !device.TryGetFeatureValue(button, out down)) down = false;
            bool pressed = down && !wasDown;
            wasDown = down;
            return pressed;
        }

        private bool PressedUse() { return Pressed(XRNode.RightHand, CommonUsages.triggerButton, ref triggerWasDown); }
        private bool PressedNextTool() { return Pressed(XRNode.RightHand, CommonUsages.primaryButton, ref primaryWasDown); }
        private bool PressedPreviousTool() { return Pressed(XRNode.RightHand, CommonUsages.secondaryButton, ref secondaryWasDown); }
        private bool PressedToolOption() { return Pressed(XRNode.RightHand, CommonUsages.gripButton, ref gripWasDown); }
        private bool PressedPause() { return Pressed(XRNode.LeftHand, CommonUsages.menuButton, ref menuWasDown); }
        private bool PressedGuide() { return Pressed(XRNode.LeftHand, CommonUsages.secondaryButton, ref guideWasDown); }
        private bool PressedHints() { return Pressed(XRNode.LeftHand, CommonUsages.primaryButton, ref hintsWasDown); }

        // keeps the "was down" states up to date while the garden buttons are ignored
        private void ConsumeGardenButtons()
        {
            PressedUse();
            PressedNextTool();
            PressedPreviousTool();
            PressedToolOption();
        }
#endif
    }
}
