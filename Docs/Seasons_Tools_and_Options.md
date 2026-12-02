# Seasons, tools, crops and options (global pass, Oscar)

This pass adds what the Miro board planned for levels 2 to 5: seasons, frost, drip irrigation, companion planting,
6 new crops, 3 new tools, an options menu and a few helpers for the player. Everything is in English.

## After a pull

1. **GardenWise > Build Test_Garden Scene** (garden, tile and plant prefabs, Test_Garden scene)
2. **GardenWise > Build Main Scene** (crops, the 5 levels and the Main scene)

`Build Main Scene` calls `Build Crops and Levels` itself, so the level select always has the latest data.

## Levels (Data/Levels, built by `CropLibraryBuilder`)

| # | Level | Season | Days | Crops | Water | Supplies | Skill |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | First Sprouts | Spring | 8 | radish, lettuce | tap, 60 L | 2 compost | sowing, regular watering |
| 2 | Summer Duo | Summer | 10 | tomato, basil | tap, 60 L | 2 compost | companion planting, heat waves |
| 3 | Dry Spell | Summer | 12 | strawberry, zucchini, basil | rainwater only, 80 L | 2 compost, 3 drip kits | mulch, drip irrigation |
| 4 | Autumn Harvest | Autumn | 12 | pumpkin, carrot, lettuce | tap, 60 L | 2 compost, 1 drip kit, 4 fleeces | harvest timing, frost |
| 5 | Four Seasons | Spring, then every 4 days | 16 | all 8 crops | tap, 80 L | 4 compost, 3 drip kits, 4 fleeces | plan the garden over a year |

To change a level, edit `CropLibraryBuilder.cs` (not the asset): the builder writes the assets again each time.

## Seasons

- `LevelData.season` is the season of day 1. `LevelData.daysPerSeason` = 0 keeps it all level, otherwise the season moves on every N days (level 5).
- `GameManager.CurrentSeason` and the new event `GameEvents.SeasonChanged(Season)`.
- **Growth rule** (`SeasonRules.GrowthRate`): a crop grows at full speed in its season and the next one (sown in spring, picked in summer), half speed otherwise. In winter only frost-hardy crops grow, at half speed.
- **Frost night:** a tender crop (not `frostHardy`) without a fleece loses 1 health.
- **Look** (`Environment/SeasonVisuals.cs`, on the `Seasons` object of Main): sun height and colour, sky, fog, leaf and grass colours, falling petals / pollen / leaves / snow, snow on the lawn and no flowers or butterflies in winter. It works on runtime copies of the materials: the project assets never change. The look of each season can be tuned in the Inspector.

## Tools (keys 1 to 7, mouse wheel, or A on the VR controller)

| Key | Tool | What it does |
| --- | --- | --- |
| 1 | Seed bag | sow, press again for the next seed |
| 2 | Watering can | 2 L per pour, press again for barrel / tap |
| 3 | Mulch | soil dries half as fast, no evaporation in a heat wave |
| 4 | Harvest basket | pick a ripe crop or clear a dead plant |
| 5 | Compost | +50% growth and 1 health back until the next harvest (limited bags) |
| 6 | Frost fleece | covers a tile against frost, use again to take it off (the fleece goes back in the belt) |
| 7 | Drip kit | each night tops the tile up from the barrel to the middle of the ideal range, no waste (limited kits) |

Supplies come from `LevelData.compostBags`, `dripKits`, `frostFleeces`. The tile shows them: dark compost patch, white fleece tunnel, black drip pipe.

## Crops (Data/Crops)

| Crop | Family | Season | Frost | Moisture | Days | Friends |
| --- | --- | --- | --- | --- | --- | --- |
| Radish | vegetable | spring | hardy | 40-70 | 4 | carrot, lettuce |
| Lettuce | vegetable | spring | hardy | 50-80 | 7 | radish, strawberry, carrot |
| Carrot | vegetable | summer | hardy | 35-65 | 7 | radish, lettuce |
| Tomato | fruit | summer | tender | 45-75 | 7 | basil |
| Basil | herb | summer | tender | 40-70 | 5 | tomato, zucchini |
| Strawberry | fruit | spring | hardy | 45-75 | 8 | lettuce |
| Zucchini | vegetable | summer | tender | 50-80 | 7 | basil |
| Pumpkin | vegetable | summer | tender | 45-75 | 9 | - |

Radish and lettuce stay Margaux's assets: the builder only fills the new fields (family, season, frost, friends) and keeps her water and growth values.
Basil, strawberry and zucchini are not in the Quaternius pack: their 4 stage models are simple shapes made by the builder (`Art/Crops`).
**Companion planting:** a crop with a friend on a neighbouring tile (not diagonal) grows 25% faster.

The tiles now use `Prefabs/Plants/Plant.prefab` (Plant + Margaux's `PlantVisual`) instead of `Plant_Placeholder`.

## Player helpers

- **HUD:** day and season, barrel `40 / 100 L`, forecast of the next days under the top bar, hotbar of the 7 tools with what is left.
- **Tile info** (under the crosshair): moisture, mulch / compost / drip / fleece, crop stage and %, health, too dry / too wet, companion bonus, out of season, tender to frost.
- **Morning tips** (`UI/GardenHints.cs`): the 2 most useful tips of the day (frost tonight, heat wave, rain coming, too dry, too wet, ready to pick, new season...). H shows them again.
- **Garden guide** (Tab): one card per crop of the level and the list of tools.
- **Level intro:** skill, days, seeds and supplies under Gaston's text.

## Menus

- **Esc:** pause menu (Resume, Garden guide, Options, Restart level, Main menu).
- **Options** (also on the main menu): mouse sensitivity, invert look, field of view, morning tips on / off, quality, shadows, post-processing, fullscreen, volume. Saved with PlayerPrefs (`UI/GameSettings.cs`). On the Quest, post-processing stays off.
- **Change keys** (button in Options opened from the main menu only, not during a level, not on the Quest): click an action, then press its new key or mouse button, Esc cancels. Walk, use the tool, garden guide, tips and the 7 tools can be changed; a key already in use swaps with the old one. Esc, the mouse look, the wheel, the arrows and the keypad 1-7 stay fixed. Saved with PlayerPrefs (`UI/KeyBindings.cs`, screen in `UI/ControlsMenu.cs`); `DesktopInput`, the hotbar, the guide and the morning tips read the keys from there. Gaston's keys (T, V, G) are not in it yet.
- The menus are built in code (`UI/UIFactory.cs`) with the colours of the team UI, so nobody has to edit a prefab by hand.

## For the other owners

- **Felix (game flow):** `GameManager.RestartLevel()`, `CurrentSeason`, `GetGrowthRate(tile)`. `EndDay()` order: night weather, drip, growth, rain in the barrel.
- **Margaux (plants):** `Plant.GrowOneDay(moisture, rate)`, `TakeDamage`, `Heal`, `DaysGrown` / `Progress`. The old `GrowOneDay(moisture)` still works (rate 1).
- **Victor (garden):** `GardenTool` has 7 tools, `ToolBelt` holds the supplies, `Interactor` raises `Composted`, `Covered`, `DripInstalled`. For VR, `XRGardenInput` keeps working (A = next tool goes through all 7).
- **Esteban (Gaston):** the context now gives the current season. Gaston's prompt, voice and tips are still in French and only know tools 1 to 4: to translate and update on `feature/gardener-hud` (left untouched here to avoid conflicts with that branch).
- **Yann (UI):** `HudDisplay` and `MenuManager` got small changes (season, barrel capacity, level summary). The 5 level buttons of `UI_Canvas` are all used now.
