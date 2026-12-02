using System;
using System.Collections.Generic;
using UnityEngine;

namespace GardenWise
{
    // owner 5 - the tips of the day (UI/GardenHints, through GameEvents.TipsShown) for Gaston's bubble,
    // and the moment the player has done one: it looks at the garden itself (fleece on, plant picked, soil watered...),
    // so it works with the mouse, in VR, and whatever system made the change
    public class GardenerTips : MonoBehaviour
    {
        [Tooltip("The tips of the day open Gaston's bubble and he reads them out.")]
        [SerializeField] private bool readTips = true;
        [Tooltip("How often the garden is looked at, in seconds.")]
        [SerializeField] private float checkEvery = 0.2f;

        // new tips: the bubble shows them, one page each
        public event Action<IReadOnlyList<GardenTip>> TipsArrived;

        // the player did what this tip asked: Gaston congratulates and the bubble closes
        public event Action<GardenTip, string> TipDone;

        public IReadOnlyList<GardenTip> Current
        {
            get { return current; }
        }

        private class Progress
        {
            public GardenTip tip;
            public readonly HashSet<SoilTile> left = new HashSet<SoilTile>();
            public readonly Dictionary<SoilTile, float> moistureAtStart = new Dictionary<SoilTile, float>();
            public readonly HashSet<SoilTile> doneAtStart = new HashSet<SoilTile>();
        }

        private readonly List<GardenTip> current = new List<GardenTip>();
        private readonly List<Progress> watching = new List<Progress>();
        private GardenGrid garden;
        private float nextCheck;

        private void Awake()
        {
            garden = FindAnyObjectByType<GardenGrid>();
        }

        private void OnEnable()
        {
            GameEvents.TipsShown += HandleTipsShown;
            GameEvents.GameStateChanged += HandleGameStateChanged;
        }

        private void OnDisable()
        {
            GameEvents.TipsShown -= HandleTipsShown;
            GameEvents.GameStateChanged -= HandleGameStateChanged;
        }

        private void HandleGameStateChanged(GameState state)
        {
            if (state != GameState.Playing) Clear();
        }

        public void Clear()
        {
            current.Clear();
            watching.Clear();
        }

        private void HandleTipsShown(IReadOnlyList<GardenTip> tips)
        {
            if (!readTips || tips == null || tips.Count == 0) return;

            // the new tips replace the old ones (same garden, newer day)
            Clear();
            foreach (GardenTip tip in tips)
            {
                if (tip == null || string.IsNullOrWhiteSpace(tip.text)) continue;
                current.Add(tip);
                if (tip.asksForTool) watching.Add(StartWatching(tip));
            }

            if (current.Count > 0) TipsArrived?.Invoke(current);
        }

        private Progress StartWatching(GardenTip tip)
        {
            Progress progress = new Progress { tip = tip };
            foreach (SoilTile tile in tip.tiles)
            {
                if (tile != null) progress.left.Add(tile);
            }

            // "any tile will do": remember what the garden looked like, a new change is what counts
            IEnumerable<SoilTile> all = progress.left.Count > 0 ? (IEnumerable<SoilTile>)progress.left : AllTiles();
            foreach (SoilTile tile in all)
            {
                progress.moistureAtStart[tile] = tile.Moisture;
                if (IsDone(tip.tool, tile, progress)) progress.doneAtStart.Add(tile);
            }

            return progress;
        }

        private IEnumerable<SoilTile> AllTiles()
        {
            if (garden == null) garden = FindAnyObjectByType<GardenGrid>();
            return garden != null ? (IEnumerable<SoilTile>)garden.Tiles : new SoilTile[0];
        }

        private void Update()
        {
            if (watching.Count == 0 || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + checkEvery;
            CheckGarden();
        }

        // looks at the tiles of each tip still waiting (also called by the self-check)
        public void CheckGarden()
        {
            for (int i = watching.Count - 1; i >= 0; i--)
            {
                Progress progress = watching[i];
                bool done;

                if (progress.left.Count > 0)
                {
                    progress.left.RemoveWhere(tile => tile == null || IsDone(progress.tip.tool, tile, progress));
                    done = progress.left.Count == 0;
                }
                else
                {
                    done = false;
                    foreach (KeyValuePair<SoilTile, float> start in progress.moistureAtStart)
                    {
                        if (start.Key != null && !progress.doneAtStart.Contains(start.Key) && IsDone(progress.tip.tool, start.Key, progress)) done = true;
                    }
                }

                if (!done) continue;

                watching.RemoveAt(i);
                current.Remove(progress.tip);
                TipDone?.Invoke(progress.tip, Praise(progress.tip.tool));
            }
        }

        // the tile shows what the tool does
        private static bool IsDone(GardenTool tool, SoilTile tile, Progress progress)
        {
            switch (tool)
            {
                case GardenTool.SeedBag: return tile.CurrentPlant != null;
                case GardenTool.WateringCan:
                    float before;
                    return progress.moistureAtStart.TryGetValue(tile, out before) && tile.Moisture > before + 0.5f;
                case GardenTool.Mulch: return tile.HasMulch;
                case GardenTool.HarvestBasket: return tile.CurrentPlant == null || tile.CurrentPlant.IsHarvested;
                case GardenTool.Compost: return tile.HasCompost;
                case GardenTool.FrostFleece: return tile.HasFleece;
                default: return tile.HasDrip;
            }
        }

        private static string Praise(GardenTool tool)
        {
            switch (tool)
            {
                case GardenTool.SeedBag: return "Nicely sown!";
                case GardenTool.WateringCan: return "Nice watering!";
                case GardenTool.Mulch: return "Well mulched!";
                case GardenTool.HarvestBasket: return "Great picking!";
                case GardenTool.Compost: return "Good compost!";
                case GardenTool.FrostFleece: return "Well covered!";
                default: return "Drip line ready!";
            }
        }
    }
}
