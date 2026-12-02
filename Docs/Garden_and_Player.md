# Garden and player interaction (owner 3: Victor)

Scripts: `Assets/_Project/Scripts/Garden/`. Prefabs: `Assets/_Project/Prefabs/Garden/`.

## Test scene

Menu **GardenWise > Build Test_Garden Scene** builds `Scenes/Tests/Test_Garden.unity`, the test level `Data/Levels/Test_Garden_Level.asset` (8 days: sun, sun, rain, sun, heat wave, frost, rain, sun, with every crop and 3 of each supply), every crop of the game (`Build Crops and Levels`) and the prefabs `Player`, `Garden_3x3`, `DayBell`, `Plants/Plant` and `Plant_Placeholder`.
It also places the `WaterAndWeather`, `RainBarrel` and `Rain` prefabs of owner 4 when they are in the project.

In Play mode:

| Input | Action |
| --- | --- |
| ZQSD / WASD / arrows | walk |
| Mouse | look around |
| 1 to 7 or mouse wheel | seed bag / watering can / mulch / harvest basket / compost / frost fleece / drip kit |
| 1 again | next seed |
| 2 again | water source: rain barrel or tap |
| Left click | use the tool on the tile in the crosshair, or ring the bell |
| Space | end the day (same as the bell) |
| Esc / Tab / H (Main scene) | pause menu / garden guide / today's tips |

Demo for 18 Nov (2 min): plant a radish and a lettuce, water them from the barrel, add mulch on one tile, ring the bell a few times (the soil dries, the rain fills the barrel, the plants grow), water from the tap, harvest the fully grown radish, show that a second click on the empty tile does nothing.

## How it is built

| Script | Role |
| --- | --- |
| `PlayerController` | first-person body: `Move(Vector2)` and `Look(Vector2)`, reads no key |
| `ToolBelt` | the tool in hand, the selected seed (from `LevelData.allowedCrops`), the water source and the supplies left (compost, drip kits, fleeces) |
| `Interactor` | `Aim(Ray)` finds the tile or the bell, `UseCurrentTool()` / `UseTool(tool, tile)` does the action |
| `DesktopInput` | the only script that reads the keyboard and the mouse |
| `SoilTile`, `GardenGrid` | one soil square (moisture, mulch, compost, fleece, drip, plant, highlight) and the 3x3 grid (neighbours for companion planting) |
| `DayBell` | rings and calls `GameManager.EndDay()` |
| `GardenTool` | enum of the 7 tools |
| `XRGardenInput`, `PlatformSwitcher` | Meta Quest controls and the desktop / VR switch (see `Docs/VR_Setup.md`) |
| `GardenTestControls` | test only |

**Input separate from interaction:** in VR, `DesktopInput` and `PlayerController` are replaced by the XR Origin (teleport for Léa, who gets motion sick) and `XRGardenInput` calls the same methods: `interactor.Aim(controllerRay)` and `interactor.UseCurrentTool()`, or `interactor.UseTool(GardenTool.WateringCan, tile)` when a grabbed can is poured on a tile. `ToolBelt`, `Interactor` and `SoilTile` do not change.

**New level, fresh garden:** on `LevelIntro`, `GardenGrid` resets every tile (no plant, no mulch, compost, fleece or drip, moisture 50) and `PlayerController` goes back to its start position. `InteractionFeedback` shows the crosshair, the tile aimed at and the last action in the HUD of the Main scene.

**Harvest counted once:** the `Interactor` removes the plant right after `plant.Harvest()`, so the same plant can never send `PlantHarvested` twice. A dead plant is removed with the basket, without score.

## How the other systems use it

- **Game flow (owner 1):** in the Main scene, drag `Player`, `Garden_3x3` and `DayBell`, and assign `Garden_3x3` to the GameManager's `garden` field. The bell calls `GameManager.Instance.EndDay()`. The player only moves and acts while the state is `Playing`; in the menus and on the results screen the mouse is free.
- **Plants (owner 2):** the 9 tiles of `Garden_3x3` use `Prefabs/Plants/Plant.prefab` (`Plant` + `PlantVisual`). `Prefabs/Garden/Plant_Placeholder.prefab` has the same components with a plain cylinder and is only used by the `Test_plant` scene. The seeds come from `LevelData.allowedCrops`.
- **Water (owner 4):** one click with the can = `water.WaterTile(tile, source)`. This branch is built on `feature/water`: **merge PR #1 first**. The tiles use `MoistureTint`.
- **UI (owner 6):** `HudDisplay`, `ToolHotbar` and `GardenGuide` listen to `ToolBelt.Changed` (the HUD finds the `ToolBelt` itself, or set its `toolBelt` field). The garden code never calls the UI.
- **Gaston (owner 5):** `interactor.TargetTile` gives the tile the player looks at, if Gaston should talk about it.

New tools, crops and seasons: see `Docs/Seasons_Tools_and_Options.md`.
