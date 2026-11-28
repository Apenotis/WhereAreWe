using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace WhereAreWe.EyeOfTheBeholder
{
    internal sealed class DungeonMapBook : IDisposable
    {
        private DungeonExploration exploration;
        private readonly int levelCount;
        private readonly string title;
        private const int NeutralLeverMarkerBase = 65536;
        private readonly Dictionary<int, DungeonGeometry> levels = new Dictionary<int, DungeonGeometry>();

        private readonly Dictionary<int, Dictionary<int, DungeonWallFeature>> wallMarkers =
            new Dictionary<int, Dictionary<int, DungeonWallFeature>>();
        private readonly Dictionary<int, MapSheet> savedSheets = new Dictionary<int, MapSheet>();
        internal DungeonMapBook(string title = "Eye of the Beholder I", int levelCount = DungeonPosition.LevelCount)
        {
            this.title = title;
            this.levelCount = levelCount;
            exploration = new DungeonExploration(levelCount);
        }

        internal int FirstSavedLevel => System.Linq.Enumerable.Min(savedSheets.Keys);
        internal DungeonPosition Current => exploration.Current;
        internal bool IsVisited(int level, Point tile) => exploration.IsVisited(level, tile)
            || (savedSheets.TryGetValue(level, out var sheet) && sheet.Grid[tile.X, tile.Y].Visited);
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

            bool markerChanged = RememberFacedFeature(position, geometry);
            return newTile || geometryChanged || markerChanged || previous == null || previous.Level != position.Level
                || previous.Block != position.Block || previous.Facing != position.Facing;
        }

        private static int MarkerKey(Point tile, DungeonFacing facing) =>
            (tile.Y * DungeonPosition.GridSize + tile.X) * 4 + (int)facing;

        private bool RememberFacedFeature(DungeonPosition position, DungeonGeometry geometry)
        {
            var feature = geometry?.FeatureAt(position.Tile, position.Facing) ?? DungeonWallFeature.None;
            if (feature == DungeonWallFeature.None)
                return false;

            if (!wallMarkers.TryGetValue(position.Level, out var markers))
                wallMarkers.Add(position.Level, markers = new Dictionary<int, DungeonWallFeature>());
            int key = MarkerKey(position.Tile, position.Facing);
            if (markers.TryGetValue(key, out var existing) && existing == feature)
                return false;
            markers[key] = feature;
            return true;
        }

        internal DungeonWallFeature WallFeatureAt(int level, Point tile, DungeonFacing facing) =>
            wallMarkers.TryGetValue(level, out var markers)
            && markers.TryGetValue(MarkerKey(tile, facing), out var feature) ? feature : DungeonWallFeature.None;

        internal MapNote NoteAt(int level, Point tile) =>
            savedSheets.TryGetValue(level, out var sheet) ? sheet.NoteAtPoint(tile) : null;

        internal void SetNote(int level, Point tile, string text, string symbol, Func<int, string> levelTitle)
        {
            if (!savedSheets.TryGetValue(level, out var sheet))
            {
                sheet = CreateSheet(level, levelTitle);
                savedSheets.Add(level, sheet);
            }

            if (string.IsNullOrWhiteSpace(text) && string.IsNullOrWhiteSpace(symbol))
                sheet.Grid[tile.X, tile.Y].Note = null;
            else
                sheet.SetNote(new MapNote(text, Color.DarkSlateBlue, symbol, tile));
        }

        internal IEnumerable<(int Level, MapNote Note)> FindNotes(string query)
        {
            foreach (var entry in savedSheets)
            foreach (var note in entry.Value.GetAllNotes())
            {
                if ((note.Text ?? "").IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0
                    || (note.Symbol ?? "").IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0)
                    yield return (entry.Key, note);
            }
        }

        internal bool TryOpen(MapBook book)
        {
            if (book == null || book.Title != title || book.Sheets.Count == 0)
                return false;
            var replacement = new Dictionary<int, MapSheet>();
            foreach (var sheet in book.Sheets)
            {
                int level = sheet.GameMapIndex;
                if (level < 1 || level > levelCount || replacement.ContainsKey(level)
                    || sheet.GridWidth != DungeonPosition.GridSize || sheet.GridHeight != DungeonPosition.GridSize)
                    return false;
                replacement.Add(level, sheet);
            }
            Dispose();
            exploration = new DungeonExploration(levelCount);
            levels.Clear();
            foreach (var entry in replacement)
            {
                savedSheets.Add(entry.Key, entry.Value);
                var markers = new Dictionary<int, DungeonWallFeature>();
                foreach (string value in (entry.Value.EobWallMarkers ?? "").Split(','))
                {
                    if (!int.TryParse(value, out int packed))
                        continue;
                    if (packed >= NeutralLeverMarkerBase && packed < NeutralLeverMarkerBase + 32 * 32 * 4)
                        markers[packed - NeutralLeverMarkerBase] = DungeonWallFeature.Lever;
                    else if (packed > 0 && packed < 32 * 32 * 16 && (packed & 3) != 0)
                        markers[packed / 4] = (DungeonWallFeature)(packed & 3);
                }
                if (markers.Count > 0)
                    wallMarkers.Add(entry.Key, markers);
            }
            return true;
        }

        public void Dispose()
        {
            foreach (var sheet in savedSheets.Values)
                sheet.Dispose();
            savedSheets.Clear();
            wallMarkers.Clear();
        }

        internal DungeonEdge EdgeAt(int level, Point tile, DungeonFacing direction)
        {
            var geometry = GetGeometry(level);
            if (geometry != null)
                return geometry.EdgeAt(tile, direction);
            if (!savedSheets.TryGetValue(level, out var sheet) || !sheet.Grid[tile.X, tile.Y].Visited)
                return DungeonEdge.Open;

            var line = sheet.Grid[tile.X, tile.Y].LineInfo(Directions[(int)direction]);
            if (line.Width > 0 && line.Color.ToArgb() == Color.SaddleBrown.ToArgb())
                return DungeonEdge.Door;
            if (line.Width > 0 && line.Color.ToArgb() == Color.Peru.ToArgb())
                return DungeonEdge.DoorOpen;
            return line.Width > 0 && line.Color.ToArgb() == Color.DimGray.ToArgb() ? DungeonEdge.Wall : DungeonEdge.Open;
        }

        private static readonly Direction[] Directions = { Direction.Up, Direction.Right, Direction.Down, Direction.Left };

        private static MapSheet CreateSheet(int level, Func<int, string> levelTitle)
        {
            int size = DungeonPosition.GridSize;
            var sheet = new MapSheet(Global.DefaultGridLineInfo)
            {
                Grid = new MapSquare[size, size],
                GameMapIndex = level,
                Title = levelTitle(level),
                SortIndex = level
            };
            sheet.CreateGrid();
            foreach (var square in sheet.Grid)
                square.SetVisitedAndSeen(false);
            return sheet;
        }

        internal MapBook CreateMapBook(Func<int, string> levelTitle)
        {
            var sheets = new List<MapSheet>();
            int size = DungeonPosition.GridSize;
            var wall = new MapLineInfo(Color.DimGray, DashStyle.Solid, 2);
            var door = new MapLineInfo(Color.SaddleBrown, DashStyle.Dash, 2);
            var openDoor = new MapLineInfo(Color.Peru, DashStyle.Dash, 2);
            var open = new MapLineInfo(Color.Transparent, DashStyle.Solid, 0);
            for (int level = 1; level <= levelCount; level++)
            {
                var geometry = GetGeometry(level);
                var sheet = savedSheets.TryGetValue(level, out var saved)
                    ? new MapSheet(saved) : CreateSheet(level, levelTitle);
                sheet.GameMapIndex = level;
                sheet.SortIndex = level;
                sheet.GridStreamChanged = true;
                if (wallMarkers.TryGetValue(level, out var markers))
                    sheet.EobWallMarkers = string.Join(",", System.Linq.Enumerable.Select(markers,
                        marker => marker.Value == DungeonWallFeature.Lever ? NeutralLeverMarkerBase + marker.Key
                            : marker.Key * 4 + (int)marker.Value));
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
                    for (int i = 0; i < Directions.Length; i++)
                    {
                        var edge = geometry.EdgeAt(tile, (DungeonFacing)i);
                        square.Line(Directions[i], edge == DungeonEdge.Wall ? wall : edge == DungeonEdge.Door ? door
                            : edge == DungeonEdge.DoorOpen ? openDoor : open);
                    }
                }
                if (hasVisitedTiles || sheet.GetAllNotes().Length > 0)
                    sheets.Add(sheet);
                else
                    sheet.Dispose();
            }

            return new MapBook(sheets) { Title = title };
        }
    }
}
