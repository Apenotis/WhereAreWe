using System;
using System.Drawing;

namespace WhereAreWe.EyeOfTheBeholder
{
    internal sealed class DungeonViewport
    {
        internal Rectangle Tiles { get; }
        internal int Cell { get; }
        private readonly Point origin;

        internal DungeonViewport(Rectangle tiles, Size client)
        {
            Tiles = tiles;
            Cell = Math.Max(0, Math.Min((client.Width - 24) / tiles.Width, (client.Height - 24) / tiles.Height));
            origin = new Point((client.Width - Cell * tiles.Width) / 2, (client.Height - Cell * tiles.Height) / 2);
        }

        internal Point OriginOf(Point tile) =>
            new Point(origin.X + (tile.X - Tiles.X) * Cell, origin.Y + (tile.Y - Tiles.Y) * Cell);

        internal bool TryTileAt(Point pixel, out Point tile)
        {
            tile = Point.Empty;
            if (Cell == 0 || pixel.X < origin.X || pixel.Y < origin.Y)
                return false;

            tile = new Point(Tiles.X + (pixel.X - origin.X) / Cell, Tiles.Y + (pixel.Y - origin.Y) / Cell);
            return Tiles.Contains(tile);
        }

        internal static Rectangle FitExplored(Rectangle explored, Rectangle level)
        {
            if (explored.IsEmpty)
                return level;

            explored.Inflate(2, 2);
            int width = Math.Min(level.Width, Math.Max(9, explored.Width));
            int height = Math.Min(level.Height, Math.Max(9, explored.Height));
            int left = Math.Max(level.Left, Math.Min(level.Right - width, explored.Left - (width - explored.Width) / 2));
            int top = Math.Max(level.Top, Math.Min(level.Bottom - height, explored.Top - (height - explored.Height) / 2));
            return new Rectangle(left, top, width, height);
        }
    }
}
