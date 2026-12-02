using UnityEditor;
using UnityEngine;

namespace GardenWise
{
    // owner 3 - test the VR version in the editor without a headset
    // when ticked, Play mode uses the XR Origin and the floating panels, and adds the XR Device Simulator
    // (keyboard and mouse play the headset and the controllers); the setting is per computer, nothing is saved in the scene
    public static class VRSimulationMenu
    {
        private const string MenuPath = "GardenWise/VR/Simulate VR in Play Mode";

        [MenuItem(MenuPath, false, 200)]
        private static void Toggle()
        {
            bool on = !EditorPrefs.GetBool(PlatformSwitcher.SimulateVRPref, false);
            EditorPrefs.SetBool(PlatformSwitcher.SimulateVRPref, on);
            Debug.Log(on
                ? "VR simulation ON: press Play in the Main scene to test the VR controls with the XR Device Simulator."
                : "VR simulation OFF: Play mode uses the desktop player again.");
        }

        [MenuItem(MenuPath, true)]
        private static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, EditorPrefs.GetBool(PlatformSwitcher.SimulateVRPref, false));
            return !EditorApplication.isPlaying;
        }
    }
}
