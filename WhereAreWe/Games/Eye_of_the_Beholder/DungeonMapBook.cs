using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace WhereAreWe.EyeOfTheBeholder
{
    internal sealed class DungeonMapBook
    {
        private readonly DungeonExploration exploration = new DungeonExploration();
        private readonly Dictionary<int, DungeonGeometry> levels = new Dictionary<int, DungeonGeometry>();

        internal DungeonPosition Current => exploration.Current;
        internal bool IsVisited(int level, Point tile) => exploration.IsVisited(level, tile);
        internal DungeonGeometry GetGeometry(int level) => levels.TryGetValue(level, out var geometry) ? geometry : null;

        internal bool Observe(DungeonPosition position, DungeonGeometry geometry)
        {
            var previous = Current;
            bool newTile = exploration.Observe(position.Level, position.Block, (int)position.Facing);
            bool geometryChanged = geometry != null && !geometry.SameMap(GetGeometry(position.Level));
            if (geometryChanged)
            {
                exploration.ImportVisited(position.Level, geometry);
                levels[position.Level] = geometry;
            }

            return newTile || geometryChanged || previous == null || previous.Level != position.Level
                || previous.Block != position.Block || previous.Facing != position.Facing;
        }

        internal MapBook CreateMapBook(Func<int, string> levelTitle)
        {
            var sheets = new List<MapSheet>();
            int size = DungeonPosition.GridSize;
            var wall = new MapLineInfo(Color.DimGray, DashStyle.Solid, 2);
            var door = new MapLineInfo(Color.SaddleBrown, DashStyle.Dash, 2);
            var open = new MapLineInfo(Color.Transparent, DashStyle.Solid, 0);
            var directions = new[] { Direction.Up, Direction.Right, Direction.Down, Direction.Left };
            for (int level = 1; level <= DungeonPosition.LevelCount; level++)
            {
                var geometry = GetGeometry(level);
                var sheet = new MapSheet(Global.DefaultGridLineInfo)
                {
                    Grid = new MapSquare[size, size],
                    GameMapIndex = level,
                    Title = levelTitle(level),
                    SortIndex = level
                };

                sheet.CreateGrid();
                bool hasVisitedTiles = false;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var tile = new Point(x, y);
                    var square = sheet.Grid[x, y];
                    bool visited = IsVisited(level, tile);
                    square.SetVisitedAndSeen(visited);
                    if (!visited)
                        continue;

                    hasVisitedTiles = true;
                    if (geometry == null)
                        continue;
                    for (int i = 0; i < directions.Length; i++)
                    {
                        var edge = geometry.EdgeAt(tile, (DungeonFacing)i);
                        square.Line(directions[i], edge == DungeonEdge.Wall ? wall : edge == DungeonEdge.Door ? door : open);
                    }
                }
                if (hasVisitedTiles)
                    sheets.Add(sheet);
                else
                    sheet.Dispose();
            }

            return new MapBook(sheets) { Title = "Eye of the Beholder I" };
        }
    }
}
