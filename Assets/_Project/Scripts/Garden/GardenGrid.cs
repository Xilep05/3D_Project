using System.Collections.Generic;
using UnityEngine;

namespace GardenWise
{
    // owner 3 - finds every SoilTile placed under this object, and gives them fresh soil at the start of each level
    public class GardenGrid : MonoBehaviour
    {
        [SerializeField] private float startMoisture = 50f;
        [Tooltip("Two tiles closer than this (centre to centre) are neighbours, for companion planting")]
        [SerializeField] private float neighbourDistance = 1.7f;

        public List<SoilTile> Tiles { get; } = new List<SoilTile>();

        private void Awake()
        {
            Tiles.AddRange(GetComponentsInChildren<SoilTile>());
        }

        private void OnEnable()
        {
            GameEvents.GameStateChanged += HandleGameStateChanged;
        }

        private void OnDisable()
        {
            GameEvents.GameStateChanged -= HandleGameStateChanged;
        }

        // tiles next to this one (not diagonal: the grid step is 1.6 m, a diagonal is 2.26 m)
        public List<SoilTile> GetNeighbours(SoilTile tile)
        {
            List<SoilTile> neighbours = new List<SoilTile>();
            if (tile == null) return neighbours;

            foreach (SoilTile other in Tiles)
            {
                if (other == tile) continue;
                if (Vector3.Distance(other.transform.position, tile.transform.position) <= neighbourDistance) neighbours.Add(other);
            }
            return neighbours;
        }

        // a living companion crop on a neighbouring tile (basil next to a tomato...)
        public bool HasCompanionNear(SoilTile tile)
        {
            Plant plant = tile != null ? tile.CurrentPlant : null;
            if (plant == null || plant.Data == null) return false;

            foreach (SoilTile other in GetNeighbours(tile))
            {
                Plant neighbour = other.CurrentPlant;
                if (neighbour == null || neighbour.IsDead || neighbour.Data == null) continue;
                if (plant.Data.IsCompanionOf(neighbour.Data) || neighbour.Data.IsCompanionOf(plant.Data)) return true;
            }
            return false;
        }

        // without this, the plants of the previous level would still be there when the next one starts
        private void HandleGameStateChanged(GameState state)
        {
            if (state != GameState.LevelIntro) return;

            foreach (SoilTile tile in Tiles)
            {
                tile.ResetTile(startMoisture);
            }
        }
    }
}
