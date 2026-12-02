# VR on the Meta Quest 3S

The **Main** scene runs on both platforms: `PlatformSwitcher` uses the desktop Player when no headset runs (editor, Mac/PC build) and the **XR Origin** of the XR Interaction Toolkit on the Quest. The ToolBelt, Interactor, effects, HUD and Gaston are shared.

Quest Link does not exist on macOS: on a Mac the game is tested in the editor (desktop or XR Device Simulator) and **built as an Android app installed on the headset over USB-C**.

## Once per computer

1. Unity Hub > Installs > 6000.6.0f1 > ⚙ > Add modules > **Android Build Support** (with OpenJDK and Android SDK & NDK Tools).
2. Headset holder: create a developer organisation on developers.meta.com (free), then turn on **developer mode** (Meta Horizon app on the phone > Devices > Headset settings > Developer mode) and restart the headset. Plug it in with a USB-C **data** cable and accept **Allow USB debugging** inside the headset.
3. Check: `"/Applications/Unity/Hub/Editor/6000.6.0f1/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb" devices` must list the headset as `device` (empty list: developer mode or cable; `unauthorized`: accept the prompt in the headset). Meta Quest Developer Hub (Mac) shows the same and can record the headset screen.

Do **not** install the Meta XR All-in-One SDK: Unity OpenXR + Meta Quest Support is enough, and the Meta SDK adds files that break the build (Assets/Oculus, Assets/Plugins/Android/AndroidManifest.xml).

## Once for the project (then commit Packages, ProjectSettings and Assets/Samples)

1. Window > Package Manager > Unity Registry > **XR Interaction Toolkit** > Install. In its **Samples** tab: import **Starter Assets** and **XR Device Simulator**.
2. Edit > Project Settings > **XR Plug-in Management** > Install, then in the **Android** tab tick **OpenXR**. In **OpenXR** (Android tab): Feature Groups > tick **Meta Quest Support**; Enabled Interaction Profiles > + **Oculus Touch Controller Profile** and + **Meta Quest Touch Plus Controller Profile**.
3. Project Settings > Player > Other Settings > **Active Input Handling = Both** (Unity restarts). The desktop scripts use the old input, the XR Interaction Toolkit the new one.
4. File > Build Profiles > **Android** > Switch Platform (long the first time).
5. Project Settings > XR Plug-in Management > **Project Validation** > **Fix All** (IL2CPP, ARM64, minimum API level, Vulkan...).
6. Player > Other Settings (Android): Package Name `com.isep.gardenwise`, Minimum API Level **32**, Application Entry Point **GameActivity** only, IL2CPP + ARM64.
7. **GardenWise > Build Main Scene**: adds the XR Origin, the controller pointer, teleport on the ground and the PlatformSwitcher.

## Controls in the headset

| Controller | Action |
| --- | --- |
| Right stick forward, release | teleport (aim the arc at the ground) |
| Right stick left / right | snap turn |
| Left stick | walk |
| Right pointer | aims at a tile (yellow line) or the bell |
| Right trigger | use the tool / ring the bell |
| A | next tool (7 tools) |
| B | previous tool |
| Right grip (side button) | tool option: next seed, or barrel / tap |
| Left menu button (≡) | pause menu (resume, options, restart, main menu) |
| Y | garden guide (crop cards and tools) |
| X | morning tips |
| Point at a panel + trigger | menu buttons (the screen UI floats in front of you); the tool is not used while the ray is on a button or a menu is open |

## Build and run

File > Build Profiles > Android: scene list with **Main** first, Run Device = the Quest (plugged in) > **Build And Run**. The app then appears in the headset under Library > Unknown sources.

## Test in the editor without the headset

Menu **GardenWise > VR > Simulate VR in Play Mode** (ticked), open Main and press Play: the XR Origin and the floating panels are used, and the **XR Device Simulator** is added for the session (nothing is saved in the scene). The keyboard and mouse play the headset and the controllers, and the simulator's help panel (bottom left of the Game view) lists the keys. The garden buttons are read through the Input System, so trigger, A, B, grip, X, Y and menu work in the simulator as on the Quest. Untick the menu to go back to the desktop player.

## Troubleshooting the Quest build

- **Build fails in 1 second with a NullReferenceException in OpenXRFeatureBuildHooks**: the OpenXR settings still list features of the Meta XR SDK. Delete Assets/XR/Settings/OpenXR Package Settings, untick and tick OpenXR again (Android tab), then tick Meta Quest Support and add the two controller profiles.
- **Black screen in the headset, log full of "Blitter is already initialized"**: a renderer feature whose shaders were stripped (SSAO). GardenWise > Build Main Scene with the Android platform active removes SSAO from the renderer; check that only "On Tile Post Process" is left in New Universal Render Pipeline Asset_Renderer.
- **Headset not listed by adb**: turn off Settings > Development > Automatic connection to Link in the headset (Link is Windows only), restart it, plug in and accept "Allow USB debugging".
- **Read the headset log**: `adb logcat -c`, launch the game, then `adb logcat -d -v time > quest_log.txt`.

## Next steps

- Rendering on the Quest: when the project targets Android, the URP setup (GardenWise > Build Main Scene) turns off SSAO, HDR and post-processing, shortens the shadows and turns on the renderer's Tile-Only Mode; switching back to macOS and rebuilding the scene brings the full look back.
- Grabbing the watering can and the seed bag (XR Grab Interactable), quick-question menu for Gaston.

The jump and grab-move of the XR Interaction Toolkit rig are switched off by `XRGardenInput`: they used A and the grip, the same buttons as the tools.
