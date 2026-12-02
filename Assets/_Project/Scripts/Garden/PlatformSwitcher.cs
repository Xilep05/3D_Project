using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR;

namespace GardenWise
{
    // owner 3 - one Main scene for both platforms:
    // - no headset (editor, desktop build): the desktop Player is used, the XR Origin is switched off
    // - headset running (Quest build): the XR Origin is used, the desktop camera, body and keys are switched off,
    //   the screen canvases become panels floating in front of the player, and the UI listens to the controllers
    // The ToolBelt, Interactor and effects stay on the desktop Player object and are shared by both.
    public class PlatformSwitcher : MonoBehaviour
    {
        [Header("Desktop")]
        [SerializeField] private GameObject desktopCamera;
        [SerializeField] private Behaviour[] desktopOnly = new Behaviour[0];
        [SerializeField] private CharacterController desktopBody;

        [Header("VR")]
        [SerializeField] private GameObject xrOrigin;
        [SerializeField] private Transform xrHead;

        [Header("Screen canvases shown as floating panels in VR")]
        [SerializeField] private float panelDistance = 1.8f;
        [SerializeField] private float panelScale = 0.0011f;
        [SerializeField] private float panelHeightOffset = -0.15f;
        [Tooltip("The panels start following when the head turns more than this (degrees); smaller = follows sooner")]
        [SerializeField] private float followDeadZone = 12f;
        [Tooltip("How fast the panels glide back in front of the eyes")]
        [SerializeField] private float followSpeed = 5f;

        private Canvas[] panels = new Canvas[0];
        private readonly Dictionary<Transform, Pose> targets = new Dictionary<Transform, Pose>();

        public bool IsVR { get; private set; }

        // menu GardenWise > VR > Simulate VR in Play Mode: VR without a headset, with the XR Device Simulator
        public const string SimulateVRPref = "GardenWise.SimulateVR";

        private void Awake()
        {
            IsVR = XRSettings.isDeviceActive;
#if UNITY_EDITOR
            if (!IsVR && UnityEditor.EditorPrefs.GetBool(SimulateVRPref, false))
            {
                IsVR = true;
                SpawnDeviceSimulator();
            }
#endif

            if (xrOrigin != null) xrOrigin.SetActive(IsVR);
            if (desktopCamera != null) desktopCamera.SetActive(!IsVR);
            if (desktopBody != null) desktopBody.enabled = !IsVR;
            foreach (Behaviour behaviour in desktopOnly)
            {
                if (behaviour != null) behaviour.enabled = !IsVR;
            }

            if (IsVR) SetupWorldSpaceUI();
        }

        // the panels glide after the head: a small turn is ignored (no jitter), a bigger one brings them
        // smoothly back in front, at eye height, so the HUD and the tool bar always stay in view
        private void LateUpdate()
        {
            if (!IsVR || xrHead == null) return;
            Vector3 flatForward = Vector3.ProjectOnPlane(xrHead.forward, Vector3.up);
            if (flatForward.sqrMagnitude < 0.01f) return;
            flatForward.Normalize();
            float blend = 1f - Mathf.Exp(-followSpeed * Time.unscaledDeltaTime);

            foreach (Canvas canvas in panels)
            {
                if (canvas == null) continue;
                Transform panel = canvas.transform;

                Pose target;
                if (!targets.TryGetValue(panel, out target)) target = InFront();
                Vector3 toTarget = Vector3.ProjectOnPlane(target.position - xrHead.position, Vector3.up);
                bool turnedAway = Vector3.Angle(toTarget, flatForward) > followDeadZone;
                bool movedAway = Mathf.Abs(toTarget.magnitude - panelDistance) > 0.35f
                    || Mathf.Abs(target.position.y - (xrHead.position.y + panelHeightOffset)) > 0.25f;
                if (turnedAway || movedAway) target = InFront();
                targets[panel] = target;

                // after a teleport or a long walk: jump straight there instead of crossing the garden
                if (Vector3.Distance(panel.position, target.position) > panelDistance * 2f)
                {
                    panel.SetPositionAndRotation(target.position, target.rotation);
                    continue;
                }
                panel.SetPositionAndRotation(
                    Vector3.Lerp(panel.position, target.position, blend),
                    Quaternion.Slerp(panel.rotation, target.rotation, blend));
            }
        }

        // the overlay canvases cannot be seen in a headset: they become world-space panels
        private void SetupWorldSpaceUI()
        {
            Camera eyes = xrHead != null ? xrHead.GetComponent<Camera>() : Camera.main;
            Type raycaster = Type.GetType("UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster, Unity.XR.Interaction.Toolkit");
            Type xrModule = Type.GetType("UnityEngine.XR.Interaction.Toolkit.UI.XRUIInputModule, Unity.XR.Interaction.Toolkit");

            List<Canvas> found = new List<Canvas>();
            foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Include))
            {
                if (!canvas.isRootCanvas || canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;

                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = eyes;
                RectTransform rect = (RectTransform)canvas.transform;
                rect.sizeDelta = new Vector2(1920f, 1080f);
                rect.localScale = Vector3.one * panelScale;
                PlaceInFront(rect);

                // the controller rays of the XR Interaction Toolkit can click the buttons
                if (raycaster != null && canvas.GetComponent(raycaster) == null) canvas.gameObject.AddComponent(raycaster);
                found.Add(canvas);
            }
            panels = found.ToArray();

            EventSystem events = FindAnyObjectByType<EventSystem>();
            if (events != null && xrModule != null && events.GetComponent(xrModule) == null)
            {
                StandaloneInputModule standalone = events.GetComponent<StandaloneInputModule>();
                if (standalone != null) standalone.enabled = false;
                events.gameObject.AddComponent(xrModule);
            }
        }

#if UNITY_EDITOR
        // the XR Device Simulator of the XR Interaction Toolkit samples plays the headset and the two controllers
        // with the keyboard and mouse; it is added for the Play session only, the scene does not change
        private static void SpawnDeviceSimulator()
        {
            Type simulator = Type.GetType("UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation.XRDeviceSimulator, Unity.XR.Interaction.Toolkit");
            if (simulator != null && FindAnyObjectByType(simulator) != null) return;

            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("\"XR Device Simulator\" t:Prefab"))
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith("/XR Device Simulator.prefab")) continue;
                GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab != null)
                {
                    Instantiate(prefab).name = "XR Device Simulator";
                    Debug.Log("VR simulated: the XR Device Simulator plays the headset and the controllers (see its help panel for the keys).");
                    return;
                }
            }
            Debug.LogWarning("VR simulated but the XR Device Simulator was not found: import it from Package Manager > XR Interaction Toolkit > Samples.");
        }
#endif

        private Pose InFront()
        {
            Vector3 forward = Vector3.ProjectOnPlane(xrHead.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            return new Pose(xrHead.position + forward * panelDistance + Vector3.up * panelHeightOffset,
                Quaternion.LookRotation(forward, Vector3.up));
        }

        private void PlaceInFront(Transform panel)
        {
            if (xrHead == null) return;
            Pose pose = InFront();
            panel.SetPositionAndRotation(pose.position, pose.rotation);
            targets[panel] = pose;
        }
    }
}
