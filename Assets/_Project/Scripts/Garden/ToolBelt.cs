using System;
using UnityEngine;

namespace GardenWise
{
    // owner 3 - remembers the tool in the player's hand, the seed in the seed bag, the water source of the can
    // and the garden supplies left (compost bags, drip kits, frost fleeces) for the current level
    // it only stores choices: the desktop keys (DesktopInput) or the VR controllers call Select / NextSeed / ToggleWaterSource
    public class ToolBelt : MonoBehaviour
    {
        [Header("Seeds and supplies used when no level is running (test scene)")]
        [SerializeField] private CropData[] fallbackSeeds = new CropData[0];
        [SerializeField] private int fallbackCompost = 3;
        [SerializeField] private int fallbackDripKits = 3;
        [SerializeField] private int fallbackFleeces = 3;

        [Header("Optional: HUD of owner 6, shows the tool name")]
        [SerializeField] private HudDisplay hud;

        private CropData[] seeds = new CropData[0];
        private int seedIndex;

        public GardenTool CurrentTool { get; private set; } = GardenTool.SeedBag;
        public WaterSource CurrentWaterSource { get; private set; } = WaterSource.RainBarrel;

        public int CompostLeft { get; private set; }
        public int DripKitsLeft { get; private set; }
        // fleeces are not used up: they go back in the belt when taken off a tile
        public int FleecesLeft { get; private set; }

        public CropData SelectedSeed
        {
            get { return seeds.Length == 0 ? null : seeds[seedIndex]; }
        }

        public CropData[] Seeds
        {
            get { return seeds; }
        }

        public static int ToolCount
        {
            get { return Enum.GetValues(typeof(GardenTool)).Length; }
        }

        // raised every time the tool, the seed, the water source or a supply count changes
        public event Action<ToolBelt> Changed;

        private void OnEnable()
        {
            GameEvents.GameStateChanged += HandleGameStateChanged;
        }

        private void OnDisable()
        {
            GameEvents.GameStateChanged -= HandleGameStateChanged;
        }

        private void Start()
        {
            RefreshForLevel();
            Notify();
        }

        // pressing the key of the tool already in hand changes its option (next seed, or barrel / tap)
        public void Select(GardenTool tool)
        {
            if (tool == CurrentTool)
            {
                if (tool == GardenTool.SeedBag) NextSeed();
                else if (tool == GardenTool.WateringCan) ToggleWaterSource();
                return;
            }

            CurrentTool = tool;
            Notify();
        }

        // +1 or -1, used by the mouse wheel and the VR controllers
        public void SelectNext(int direction)
        {
            int count = ToolCount;
            int index = ((int)CurrentTool + direction) % count;
            if (index < 0) index += count;

            CurrentTool = (GardenTool)index;
            Notify();
        }

        public void NextSeed()
        {
            if (seeds.Length == 0) return;
            seedIndex = (seedIndex + 1) % seeds.Length;
            Notify();
        }

        public void ToggleWaterSource()
        {
            CurrentWaterSource = CurrentWaterSource == WaterSource.Tap ? WaterSource.RainBarrel : WaterSource.Tap;
            Notify();
        }

        public bool UseCompost()
        {
            if (CompostLeft <= 0) return false;
            CompostLeft--;
            Notify();
            return true;
        }

        public bool UseDripKit()
        {
            if (DripKitsLeft <= 0) return false;
            DripKitsLeft--;
            Notify();
            return true;
        }

        public bool TakeFleece()
        {
            if (FleecesLeft <= 0) return false;
            FleecesLeft--;
            Notify();
            return true;
        }

        public void ReturnFleece()
        {
            FleecesLeft++;
            Notify();
        }

        public string GetLabel()
        {
            return GetLabel(CurrentTool);
        }

        public string GetLabel(GardenTool tool)
        {
            switch (tool)
            {
                case GardenTool.SeedBag:
                    return "Seed bag (" + (SelectedSeed != null ? SelectedSeed.cropName : "empty") + ")";
                case GardenTool.WateringCan:
                    return "Watering can (" + (CurrentWaterSource == WaterSource.Tap ? "tap" : "rain barrel") + ")";
                case GardenTool.Mulch:
                    return "Mulch";
                case GardenTool.HarvestBasket:
                    return "Harvest basket";
                case GardenTool.Compost:
                    return "Compost (" + CompostLeft + " left)";
                case GardenTool.FrostFleece:
                    return "Frost fleece (" + FleecesLeft + " left)";
                default:
                    return "Drip kit (" + DripKitsLeft + " left)";
            }
        }

        public static string GetShortName(GardenTool tool)
        {
            switch (tool)
            {
                case GardenTool.SeedBag: return "Seeds";
                case GardenTool.WateringCan: return "Water";
                case GardenTool.Mulch: return "Mulch";
                case GardenTool.HarvestBasket: return "Harvest";
                case GardenTool.Compost: return "Compost";
                case GardenTool.FrostFleece: return "Fleece";
                default: return "Drip";
            }
        }

        // what each tool is for, shown by the garden guide
        public static string GetDescription(GardenTool tool)
        {
            switch (tool)
            {
                case GardenTool.SeedBag: return "Sow the selected seed on an empty tile. Press again to change seed.";
                case GardenTool.WateringCan: return "2 L per pour. Press again to switch between the rain barrel and the tap (counts double).";
                case GardenTool.Mulch: return "Straw on the soil: it dries half as fast and a heat wave no longer steals your water.";
                case GardenTool.HarvestBasket: return "Pick a ripe crop, or clear a dead plant.";
                case GardenTool.Compost: return "Feeds the soil until the next harvest: +50% growth and one health point back.";
                case GardenTool.FrostFleece: return "Covers a tile so frost does not hurt tender crops. Use again to take it off.";
                default: return "Waters the plant from the barrel each night, just enough, with no waste. Stays all level.";
            }
        }

        // -1 when the tool has no limited supply
        public int GetSupply(GardenTool tool)
        {
            switch (tool)
            {
                case GardenTool.Compost: return CompostLeft;
                case GardenTool.FrostFleece: return FleecesLeft;
                case GardenTool.DripKit: return DripKitsLeft;
                default: return -1;
            }
        }

        // a new level gives new seeds and new supplies, taken from its LevelData
        private void HandleGameStateChanged(GameState state)
        {
            if (state != GameState.LevelIntro) return;
            RefreshForLevel();
            Notify();
        }

        private void RefreshForLevel()
        {
            GameManager game = GameManager.Instance;
            LevelData level = game != null ? game.CurrentLevel : null;

            CropData[] levelSeeds = level != null ? level.allowedCrops : null;
            if (levelSeeds != null && levelSeeds.Length > 0) seeds = levelSeeds;
            else seeds = fallbackSeeds != null ? fallbackSeeds : new CropData[0];
            seedIndex = 0;

            CompostLeft = level != null ? level.compostBags : fallbackCompost;
            DripKitsLeft = level != null ? level.dripKits : fallbackDripKits;
            FleecesLeft = level != null ? level.frostFleeces : fallbackFleeces;

            CurrentTool = GardenTool.SeedBag;
            CurrentWaterSource = WaterSource.RainBarrel;
        }

        private void Notify()
        {
            if (hud != null) hud.ShowTool(GetLabel());
            if (Changed != null) Changed(this);
        }
    }
}
