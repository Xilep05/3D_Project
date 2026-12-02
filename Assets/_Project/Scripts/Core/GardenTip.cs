using System.Collections.Generic;

namespace GardenWise
{
    // one tip of the day (UI/GardenHints): its text and, when it asks for a tool, that tool and the tiles it is about,
    // so Gaston can tell when the player has done it
    public class GardenTip
    {
        public readonly string text;
        public readonly bool asksForTool;
        public readonly GardenTool tool;

        // the tiles the tip is about (empty = any tile will do)
        public readonly List<SoilTile> tiles = new List<SoilTile>();

        // a tip to read only (rain coming, new season...)
        public GardenTip(string text)
        {
            this.text = text;
        }

        // a tip done once the player has used this tool on each of these tiles
        public GardenTip(string text, GardenTool tool, IEnumerable<SoilTile> tiles)
        {
            this.text = text;
            this.tool = tool;
            asksForTool = true;
            if (tiles != null) this.tiles.AddRange(tiles);
        }
    }
}
