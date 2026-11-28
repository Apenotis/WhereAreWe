using System;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WhereAreWe.EyeOfTheBeholder
{
    internal sealed class DungeonMapForm : Form
    {
        private readonly bool german;
        private readonly DungeonMapBook mapBook;
        private readonly GameNames game;
        private string GameTitle => Games.Name(game);
        private bool IsAesop => game == GameNames.EyeOfTheBeholder3;
        private readonly Label status = new Label { AutoSize = true };
        private readonly DungeonGrid grid;
        private readonly ComboBox levels = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 125 };
        private readonly Button export = new Button { AutoSize = true, Enabled = false };
        private readonly Timer liveTimer = new Timer { Interval = 100 };
        private IEobLiveSession live;
        private EobPartyForm partyForm;
        private EobEncounterForm encounterForm;
        private long nextPartyRead;
        private string bookPath;
        private bool notesChanged;
        private bool useDosBox;
        private bool tracking;
        private bool connecting;
        private DateTime nextDiscovery;

        internal DungeonMapForm(bool german, GameNames game = GameNames.EyeOfTheBeholder1)
        {
            this.german = german;
            this.game = game;
            int levelCount = IsAesop ? AesopSaveMap.LevelCount
                : game == GameNames.EyeOfTheBeholder2 ? ScummVmLivePosition.DarkMoonLevelCount : DungeonPosition.LevelCount;
            mapBook = new DungeonMapBook(GameTitle, levelCount);
            Text = GameTitle + " – Automapping";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(560, 610);
            MinimumSize = new Size(420, 460);
            var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(6) };
            var open = new Button { Text = Local("Spielstand öffnen…", "Open save…"), AutoSize = true };
            open.Click += OpenSave;
            toolbar.Controls.Add(open);
            var connect = new Button { Text = Local("Live verbinden", "Connect live"), AutoSize = true };
            connect.Click += (sender, args) => StartLive();
            Shown += (sender, args) => StartLive();
            toolbar.Controls.Add(connect);
            levels.Items.Add(Local("Aktuelle Ebene", "Current level"));
            for (int level = 1; level <= levelCount; level++)
                levels.Items.Add(LevelDisplayTitle(level));
            if (game == GameNames.EyeOfTheBeholder1)
                levels.DropDownWidth = levels.Items.Cast<string>().Max(item => TextRenderer.MeasureText(item, levels.Font).Width)
                    + SystemInformation.VerticalScrollBarWidth + 12;
            levels.SelectedIndex = 0;
            levels.SelectedIndexChanged += (sender, args) => ShowSelectedLevel();
            toolbar.Controls.Add(levels);
            export.Text = Local("Kartenbuch speichern…", "Save map book…");
            export.Click += SaveMapBook;
            toolbar.Controls.Add(export);
            var openBook = new Button { Text = Local("Kartenbuch öffnen…", "Open map book…"), AutoSize = true };
            openBook.Click += OpenMapBook;
            toolbar.Controls.Add(openBook);
            var search = new Button { Text = Local("Notizen suchen…", "Find notes…"), AutoSize = true };
            search.Click += FindNotes;
            toolbar.Controls.Add(search);
            var party = new Button { Text = Local("Gruppe…", "Party…"), AutoSize = true };
            party.Click += (sender, args) => ShowParty();
            toolbar.Controls.Add(party);
            var encountersButton = new Button { Text = Local("Begegnungen…", "Encounters…"), AutoSize = true };
            encountersButton.Click += (sender, args) => ShowEncounters();
            toolbar.Controls.Add(encountersButton);
            liveTimer.Tick += (sender, args) => PollLive();
            status.Margin = new Padding(5, 8, 3, 3);
            status.Text = IsAesop ? Local("Warte auf DOSBox oder einen Spielstand…", "Waiting for DOSBox or a save…")
                : Local("Warte auf die laufende Partie…", "Waiting for the running game…");
            toolbar.Controls.Add(status);
            grid = new DungeonGrid(mapBook, german) { Dock = DockStyle.Fill };
            grid.NoteRequested += EditNote;
            var mapView = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 202 };
            mapView.Items.Add(Local("Erkundeten Bereich einpassen", "Fit explored area"));
            mapView.Items.Add(Local("Ganze Ebene", "Entire level"));
            mapView.SelectedIndex = 0;
            mapView.SelectedIndexChanged += (sender, args) =>
            {
                grid.FitExplored = mapView.SelectedIndex == 0;
                grid.Invalidate();
            };
            toolbar.Controls.Add(mapView);
            FormClosing += (sender, args) => args.Cancel = !ConfirmNotes();
            var legend = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(6, 2, 6, 2) };
            legend.Controls.Add(CreateLegendEntry(Local("Tür", "Door"),
                (graphics, x, y) => DungeonGrid.DrawEdge(graphics, DungeonEdge.Door, x - 6, y, x + 6, y)));
            if (IsAesop)
                legend.Controls.Add(CreateLegendEntry(Local("Offene Tür", "Open door"),
                    (graphics, x, y) => DungeonGrid.DrawEdge(graphics, DungeonEdge.DoorOpen, x - 6, y, x + 6, y)));
            legend.Controls.Add(CreateLegendEntry(Local("Türknopf", "Door button"),
                (graphics, x, y) => DungeonGrid.DrawWallMarker(graphics, DungeonWallFeature.DoorButton, new Point(x, y), 4)));
            legend.Controls.Add(CreateLegendEntry(Local("Hebel", "Lever"),
                (graphics, x, y) => DungeonGrid.DrawWallMarker(graphics, DungeonWallFeature.Lever, new Point(x, y), 4)));
            if (!IsAesop)
            {
                legend.Controls.Add(CreateLegendEntry(Local("Wandobjekt", "Wall object"),
                    (graphics, x, y) => DungeonGrid.DrawWallMarker(graphics, DungeonWallFeature.InteractiveObject, new Point(x, y), 4)));
                legend.Controls.Add(CreateLegendEntry(Local("Wandnische", "Wall niche"),
                    (graphics, x, y) => DungeonGrid.DrawWallMarker(graphics, DungeonWallFeature.Niche, new Point(x, y), 4)));
            }
            foreach (DungeonTileFeature feature in Enum.GetValues(typeof(DungeonTileFeature)))
            {
                if (feature == DungeonTileFeature.None
                    || (IsAesop && feature == DungeonTileFeature.Teleporter)
                    || (feature == DungeonTileFeature.WallOfForce && game != GameNames.EyeOfTheBeholder2))
                    continue;
                legend.Controls.Add(CreateLegendEntry(DungeonGrid.TileFeatureName(feature, german),
                    (graphics, x, y) => DungeonGrid.DrawTileFeature(graphics, feature, new Point(x, y), 4)));
            }
            Controls.Add(grid);
            Controls.Add(legend);
            Controls.Add(toolbar);
        }

        private Control CreateLegendEntry(string text, Action<Graphics, int, int> drawSymbol)
        {
            var label = new Label
            {
                Text = text,
                AutoSize = true,
                Padding = new Padding(17, 2, 0, 2),
                Margin = new Padding(0, 0, 10, 0)
            };
            label.Paint += (sender, args) => drawSymbol(args.Graphics, 7, label.Height / 2);
            return label;
        }

        private Form WindowOwner => TopLevel ? this : Parent?.FindForm();

        private string Local(string de, string en) => german ? de : en;

        private void OpenSave(object sender, EventArgs e)
        {
            using (var dialog = new OpenFileDialog
            {
                Title = IsAesop ? Local("EOB-III-DOS-Spielstand wählen", "Select an EOB III DOS save")
                    : string.Format(Local("ScummVM-Spielstand für {0} wählen", "Select a ScummVM save for {0}"), GameTitle),
                Filter = IsAesop ? "Eye of the Beholder III|ITEMS_*.BIN;ITEMS.TMP" : Local("Alle Dateien", "All files") + "|*.*",
                InitialDirectory = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ScummVM", "Saved games")
            })
            {
                if (dialog.ShowDialog(WindowOwner) != DialogResult.OK)
                    return;
                DungeonGeometry geometry = null;
                DungeonPosition position;
                bool read = IsAesop ? AesopSaveMap.TryRead(dialog.FileName, out position, out geometry)
                    : ScummVmSavePosition.TryRead(dialog.FileName, game, out position);
                if (!read)
                {
                    status.Text = Local("Spielstand konnte nicht gelesen werden.", "Could not read the selected save.");
                    return;
                }

                StopLive();
                ShowPosition(position, geometry, false);
            }
        }

        private void StartLive()
        {
            tracking = true;
            nextDiscovery = DateTime.MinValue;
            liveTimer.Start();
            PollLive();
        }

        private async void DiscoverLive()
        {
            connecting = true;
            try
            {
                bool requestedDosBox = useDosBox;
                var connection = await Task.Run(() => FindRunningGame(requestedDosBox));
                if (!tracking || IsDisposed || requestedDosBox != useDosBox)
                {
                    connection?.Dispose();
                    return;
                }
                live = connection;
            }
            finally
            {
                connecting = false;
                nextDiscovery = DateTime.UtcNow.AddSeconds(2);
            }
        }

        internal void SetEmulator(bool dosBox)
        {
            if (useDosBox == dosBox)
                return;
            StopLive();
            useDosBox = dosBox;
            encounterForm?.Close();
            partyForm?.Close();
            StartLive();
        }

        private IEobLiveSession FindRunningGame(bool dosBox)
        {
            var processes = Process.GetProcessesByName(dosBox || IsAesop ? "dosbox" : "scummvm");
            IEobLiveSession result = null;
            try
            {
                foreach (var process in processes)
                {
                    IEobLiveSession candidate = IsAesop ? (IEobLiveSession)DosBoxEobSession.TryConnectAesop(process)
                        : dosBox ? (IEobLiveSession)(game == GameNames.EyeOfTheBeholder2
                            ? DosBoxEobSession.TryConnectDarkMoon(process) : DosBoxEobSession.TryConnect(process))
                        : game == GameNames.EyeOfTheBeholder2 ? ScummVmLivePosition.TryConnectDarkMoon(process)
                        : ScummVmLivePosition.TryConnect(process);
                    if (candidate == null)
                        continue;
                    if (!candidate.TryRead(out _))
                    {
                        candidate.Dispose();
                        continue;
                    }
                    if (result != null)
                    {
                        result.Dispose();
                        candidate.Dispose();
                        return null;
                    }
                    result = candidate;
                }
                return result;
            }
            finally
            {
                foreach (var process in processes)
                    process.Dispose();
            }
        }

        private void PollLive()
        {
            if (live != null && live.TryReadMap(out var position, out var geometry))
            {
                ShowPosition(position, geometry, true);
                RefreshParty();
                RefreshEncounters(position, geometry);
                return;
            }
            live?.Dispose();
            live = null;
            RefreshParty();
            RefreshEncounters(null, null);
            status.Text = IsAesop ? Local("Warte auf DOSBox oder einen Spielstand…", "Waiting for DOSBox or a save…")
                : Local("Warte auf die laufende Partie…", "Waiting for the running game…");
            if (tracking && !connecting && DateTime.UtcNow >= nextDiscovery)
                DiscoverLive();
        }

        private void StopLive()
        {
            tracking = false;
            liveTimer.Stop();
            live?.Dispose();
            live = null;
            RefreshParty();
            RefreshEncounters(null, null);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                StopLive();
                liveTimer.Dispose();
                partyForm?.Dispose();
                encounterForm?.Dispose();
                mapBook.Dispose();
            }
            base.Dispose(disposing);
        }

        internal void ShowParty(int detailsTab = -1)
        {
            if (partyForm == null || partyForm.IsDisposed)
                partyForm = new EobPartyForm(german, GameTitle);
            if (!partyForm.Visible)
                partyForm.Show(WindowOwner);
            nextPartyRead = 0;
            RefreshParty();
            partyForm.SelectDetailsTab(detailsTab);
            partyForm.Activate();
        }

        private void RefreshParty()
        {
            if (partyForm == null || partyForm.IsDisposed || !partyForm.Visible)
                return;
            long now = Stopwatch.GetTimestamp();
            if (live != null && now < nextPartyRead)
                return;
            nextPartyRead = now + Stopwatch.Frequency / 3;
            var party = live?.ReadParty();
            partyForm.UpdateParty(party);
            var selected = party?.FirstOrDefault(member => member.Slot == partyForm.SelectedSlot);
            partyForm.UpdateDetails(live?.ReadPartyDetails(selected));
        }

        internal void ShowEncounters()
        {
            if (encounterForm == null || encounterForm.IsDisposed)
                encounterForm = new EobEncounterForm(german, GameTitle, IsAesop);
            if (!encounterForm.Visible)
                encounterForm.Show(WindowOwner);
            encounterForm.Activate();
        }

        private void RefreshEncounters(DungeonPosition position, DungeonGeometry geometry)
        {
            if (encounterForm == null || encounterForm.IsDisposed || !encounterForm.Visible)
                return;
            encounterForm.UpdateEncounters(position == null ? null : live?.ReadEncounters(position, geometry));
        }

        private string LevelTitle(int level) => string.Format(Local("Ebene {0}", "Level {0}"), level);

        private string LevelDisplayTitle(int level)
        {
            string title = LevelTitle(level);
            if (game != GameNames.EyeOfTheBeholder1)
                return title;

            string region;
            if (level <= 3)
                region = Local("Abwasserkanäle", "Sewers");
            else if (level <= 6)
                region = Local("Zwergenruinen", "Dwarven Ruins");
            else if (level <= 9)
                region = Local("Dunkelelfenreich", "Drow Realm");
            else
                region = Local("Xanathars Heiligtum", "Xanathar’s Sanctuary");

            return title + " – " + region;
        }

        private void ShowSelectedLevel()
        {
            grid.Level = levels.SelectedIndex;
            grid.Highlight = null;
            grid.Invalidate();
        }

        private string BookFilter => Local("WhereAreWe-Kartenbuch", "WhereAreWe map book") + "|*.waw";

        internal bool ConfirmNotes()
        {
            if (!notesChanged)
                return true;
            var answer = MessageBox.Show(WindowOwner, Local("Geänderte Kartennotizen speichern?", "Save changes to map notes?"),
                Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            return answer == DialogResult.No || (answer == DialogResult.Yes && SaveMapBook());
        }

        private void OpenMapBook(object sender, EventArgs e)
        {
            using (var dialog = new OpenFileDialog { Filter = BookFilter })
            {
                if (dialog.ShowDialog(WindowOwner) != DialogResult.OK || !ConfirmNotes())
                    return;
                MapBook book = null;
                try
                {
                    book = new Serializer().Load(dialog.FileName);
                    if (!mapBook.TryOpen(book))
                    {
                        MessageBox.Show(WindowOwner, Local("Das ist kein EOB1-Kartenbuch.", "This is not an EOB1 map book."), Text);
                        return;
                    }
                    book = null; // The map now owns these sheets.
                    bookPath = dialog.FileName;
                    notesChanged = false;
                    export.Enabled = true;
                    if (mapBook.Current == null)
                        levels.SelectedIndex = mapBook.FirstSavedLevel;
                    grid.Invalidate();
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Xml.XmlException || ex is FormatException)
                {
                    MessageBox.Show(WindowOwner, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally
                {
                    if (book != null)
                        foreach (var sheet in book.Sheets)
                            sheet.Dispose();
                }
            }
        }

        private void SaveMapBook(object sender, EventArgs e) => SaveMapBook();

        private bool SaveMapBook()
        {
            using (var dialog = new SaveFileDialog
            {
                Filter = BookFilter,
                FileName = bookPath ?? GameTitle + ".waw"
            })
            {
                if (dialog.ShowDialog(WindowOwner) != DialogResult.OK)
                    return false;

                var book = mapBook.CreateMapBook(LevelTitle);
                try
                {
                    SaveBookFile(book, dialog.FileName);
                    bookPath = dialog.FileName;
                    notesChanged = false;
                    return true;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    MessageBox.Show(WindowOwner, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return false;
                }
                finally
                {
                    foreach (MapSheet sheet in book.Sheets)
                        sheet.Dispose();
                }
            }
        }

        private static void SaveBookFile(MapBook book, string path)
        {
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                new Serializer().Save(book, temporary);
                if (File.Exists(path))
                    File.Replace(temporary, path, null);
                else
                    File.Move(temporary, path);
            }
            finally
            {
                File.Delete(temporary);
            }
        }

        private void EditNote(int level, Point tile)
        {
            var old = mapBook.NoteAt(level, tile);
            using (var dialog = new Form { Text = Local("Kartennotiz", "Map note"), ClientSize = new Size(420, 235),
                StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false })
            {
                var symbol = new TextBox { Text = old?.Symbol ?? "", Dock = DockStyle.Top, MaxLength = 4 };
                var note = new TextBox { Text = old?.Text ?? "", Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical };
                var header = new Label { Dock = DockStyle.Top, AutoSize = true, Text = Local("Symbol (optional)", "Symbol (optional)") };
                var save = new Button { Text = Local("Übernehmen", "Apply"), AutoSize = true, DialogResult = DialogResult.OK };
                var cancel = new Button { Text = Local("Abbrechen", "Cancel"), AutoSize = true, DialogResult = DialogResult.Cancel };
                var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
                buttons.Controls.Add(cancel);
                buttons.Controls.Add(save);
                dialog.Controls.Add(note);
                dialog.Controls.Add(buttons);
                dialog.Controls.Add(symbol);
                dialog.Controls.Add(header);
                dialog.CancelButton = cancel;
                dialog.ActiveControl = note;
                if (dialog.ShowDialog(WindowOwner) != DialogResult.OK)
                    return;
                mapBook.SetNote(level, tile, note.Text, symbol.Text, LevelTitle);
                notesChanged = true;
                export.Enabled = true;
                grid.Invalidate();
            }
        }

        private void FindNotes(object sender, EventArgs e)
        {
            using (var dialog = new Form { Text = Local("Notizen suchen", "Find notes"), ClientSize = new Size(460, 300),
                StartPosition = FormStartPosition.CenterParent })
            {
                var query = new TextBox { Dock = DockStyle.Top };
                var matches = new ListBox { Dock = DockStyle.Fill };
                System.Action refresh = () =>
                {
                    matches.Items.Clear();
                    foreach (var match in mapBook.FindNotes(query.Text))
                        matches.Items.Add(Tuple.Create(match.Level, match.Note));
                };
                matches.Format += (source, args) =>
                {
                    var match = (Tuple<int, MapNote>)args.ListItem;
                    var pt = match.Item2.Location;
                    args.Value = string.Format("{0} ({1}, {2})  {3} {4}", LevelTitle(match.Item1), pt.X, pt.Y,
                        match.Item2.Symbol, (match.Item2.Text ?? "").Replace('\r', ' ').Replace('\n', ' '));
                };
                matches.FormattingEnabled = true;
                matches.DoubleClick += (source, args) =>
                {
                    if (!(matches.SelectedItem is Tuple<int, MapNote> match))
                        return;
                    levels.SelectedIndex = match.Item1;
                    grid.Highlight = match.Item2.Location;
                    grid.Invalidate();
                    dialog.Close();
                };
                query.TextChanged += (source, args) => refresh();
                dialog.Controls.Add(matches);
                dialog.Controls.Add(query);
                refresh();
                dialog.ShowDialog(WindowOwner);
            }
        }

        private void ShowPosition(DungeonPosition position, DungeonGeometry geometry, bool isLive)
        {
            if (mapBook.Observe(position, geometry))
                grid.Invalidate();
            export.Enabled = true;
            string location = string.Format(Local("{0} · Feld {1}, {2}", "{0} · Tile {1}, {2}"),
                LevelDisplayTitle(position.Level), position.Tile.X, position.Tile.Y);
            status.Text = (isLive ? "Live · " : "") + location;
        }

        private sealed class DungeonGrid : Control
        {
            private readonly DungeonMapBook mapBook;
            private readonly bool german;
            private readonly ToolTip wallTip = new ToolTip();
            private string wallTipText = "";

            internal int Level { get; set; }
            internal Point? Highlight { get; set; }
            internal event Action<int, Point> NoteRequested;
            private int DisplayLevel => Level == 0 ? mapBook.Current?.Level ?? 0 : Level;

            internal bool FitExplored { get; set; } = true;

            private DungeonViewport GetViewport(int level)
            {
                int size = DungeonPosition.GridSize;
                var whole = new Rectangle(0, 0, size, size);
                if (!FitExplored)
                    return new DungeonViewport(whole, ClientSize);

                Rectangle explored = Rectangle.Empty;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    if (!mapBook.IsVisited(level, new Point(x, y)))
                        continue;

                    var tile = new Rectangle(x, y, 1, 1);
                    explored = explored.IsEmpty ? tile : Rectangle.Union(explored, tile);
                }
                if (Highlight is Point highlighted)
                {
                    var tile = new Rectangle(highlighted, new Size(1, 1));
                    explored = explored.IsEmpty ? tile : Rectangle.Union(explored, tile);
                }
                return new DungeonViewport(DungeonViewport.FitExplored(explored, whole), ClientSize);
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                int level = DisplayLevel;
                if (e.Button == MouseButtons.Right && level != 0 && GetViewport(level).TryTileAt(e.Location, out var tile))
                    NoteRequested?.Invoke(level, tile);
            }

            internal DungeonGrid(DungeonMapBook mapBook, bool german)
            {
                this.mapBook = mapBook;
                this.german = german;
                DoubleBuffered = true;
                ResizeRedraw = true;
                BackColor = Color.White;
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                    wallTip.Dispose();
                base.Dispose(disposing);
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                var viewport = GetViewport(DisplayLevel);
                string text = "";
                if (viewport.TryTileAt(e.Location, out var tile))
                {
                    string coordinates = string.Format(german ? "Feld {0}, {1}" : "Tile {0}, {1}", tile.X, tile.Y);
                    var note = mapBook.NoteAt(DisplayLevel, tile);
                    text = note == null ? coordinates : coordinates + Environment.NewLine + note.Text;
                    var bounds = new Rectangle(viewport.OriginOf(tile), new Size(viewport.Cell, viewport.Cell));
                    var tileFeature = mapBook.TileFeatureAt(DisplayLevel, tile);
                    if (tileFeature != DungeonTileFeature.None)
                        text += Environment.NewLine + TileFeatureName(tileFeature, german);
                    int radius = Math.Max(4, viewport.Cell / 5);
                    for (int direction = 0; direction < 4; direction++)
                    {
                        var feature = mapBook.WallFeatureAt(DisplayLevel, tile, (DungeonFacing)direction);
                        if (feature == DungeonWallFeature.None)
                            continue;

                        Point center = WallMarkerPoint(bounds, (DungeonFacing)direction);
                        if (Math.Abs(e.X - center.X) <= radius && Math.Abs(e.Y - center.Y) <= radius)
                        {
                            string marker = feature == DungeonWallFeature.DoorButton ? (german ? "Türknopf" : "Door button")
                                : feature == DungeonWallFeature.InteractiveObject ? (german ? "Wandobjekt · im Spiel untersuchen" : "Wall object · examine in game")
                                : feature == DungeonWallFeature.Niche ? (german ? "Wandnische" : "Wall niche")
                                : feature == DungeonWallFeature.Lever ? (german ? "Hebel" : "Lever")
                                : feature == DungeonWallFeature.LeverOn ? (german ? "Hebel · Stellung 1" : "Lever · position 1")
                                : (german ? "Hebel · Stellung 2" : "Lever · position 2");
                            text += Environment.NewLine + marker;
                            break;
                        }
                    }
                }
                if (text != wallTipText)
                {
                    wallTipText = text;
                    wallTip.SetToolTip(this, text);
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                var position = mapBook.Current;
                int displayLevel = DisplayLevel;
                var viewport = GetViewport(displayLevel);
                int cell = viewport.Cell;
                if (cell <= 0)
                    return;
                var visible = viewport.Tiles;

                for (int y = visible.Top; y < visible.Bottom; y++)
                for (int x = visible.Left; x < visible.Right; x++)
                {
                    var tile = new Point(x, y);
                    var bounds = new Rectangle(viewport.OriginOf(tile), new Size(cell, cell));
                    if (mapBook.IsVisited(displayLevel, tile))
                        e.Graphics.FillRectangle(Brushes.LightSteelBlue, bounds);
                    e.Graphics.DrawRectangle(Pens.Gainsboro, bounds);
                }

                for (int y = visible.Top; y < visible.Bottom; y++)
                for (int x = visible.Left; x < visible.Right; x++)
                {
                    var tile = new Point(x, y);
                    var bounds = new Rectangle(viewport.OriginOf(tile), new Size(cell, cell));
                    if (mapBook.IsVisited(displayLevel, tile))
                        DrawEdges(e.Graphics, displayLevel, tile, bounds.X, bounds.Y, cell);
                    DrawTileFeature(e.Graphics, mapBook.TileFeatureAt(displayLevel, tile),
                        new Point(bounds.X + cell / 2, bounds.Y + cell / 2), Math.Max(1, Math.Min(6, cell / 4)));
                    DrawWallMarkers(e.Graphics, displayLevel, tile, bounds);
                    if (Highlight == tile)
                        e.Graphics.DrawRectangle(Pens.DarkOrange, bounds);
                    var note = mapBook.NoteAt(displayLevel, tile);
                    if (note != null)
                        TextRenderer.DrawText(e.Graphics, string.IsNullOrEmpty(note.Symbol) ? "•" : note.Symbol,
                            Font, bounds, note.Color, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }

                if (position == null || position.Level != displayLevel)
                    return;

                var offset = viewport.OriginOf(position.Tile);
                var triangle = new[] { new PointF(0, -0.36f), new PointF(-0.3f, 0.29f), new PointF(0.3f, 0.29f) };
                var state = e.Graphics.Save();
                e.Graphics.TranslateTransform(offset.X + cell / 2f, offset.Y + cell / 2f);
                e.Graphics.RotateTransform((int)position.Facing * 90);
                e.Graphics.ScaleTransform(cell, cell);
                e.Graphics.FillPolygon(Brushes.MidnightBlue, triangle);
                e.Graphics.Restore(state);
            }

            internal static string TileFeatureName(DungeonTileFeature feature, bool german)
            {
                switch (feature)
                {
                    case DungeonTileFeature.StairsUp: return german ? "Treppe nach oben" : "Stairs up";
                    case DungeonTileFeature.StairsDown: return german ? "Treppe nach unten" : "Stairs down";
                    case DungeonTileFeature.Pit: return german ? "Fallgrube" : "Pit";
                    case DungeonTileFeature.PressurePlate: return german ? "Druckplatte" : "Pressure plate";
                    case DungeonTileFeature.Teleporter: return "Teleporter";
                    case DungeonTileFeature.WallOfForce: return german ? "Kraftwand" : "Wall of force";
                    default: return "";
                }
            }

            internal static void DrawTileFeature(Graphics graphics, DungeonTileFeature feature, Point center, int radius)
            {
                int x = center.X;
                int y = center.Y;
                var bounds = new Rectangle(x - radius, y - radius, radius * 2, radius * 2);
                switch (feature)
                {
                    case DungeonTileFeature.WallOfForce:
                        graphics.DrawRectangle(Pens.SeaGreen, bounds);
                        graphics.DrawLine(Pens.SeaGreen, bounds.Left, bounds.Bottom, bounds.Right, bounds.Top);
                        break;
                    case DungeonTileFeature.Pit:
                        graphics.FillEllipse(Brushes.DarkSlateGray, bounds);
                        break;
                    case DungeonTileFeature.Teleporter:
                        graphics.DrawPolygon(Pens.RoyalBlue, new[]
                        {
                            new Point(x, bounds.Top), new Point(bounds.Right, y),
                            new Point(x, bounds.Bottom), new Point(bounds.Left, y)
                        });
                        break;
                    case DungeonTileFeature.PressurePlate:
                        graphics.DrawRectangle(Pens.DarkMagenta, bounds);
                        graphics.DrawLine(Pens.DarkMagenta, bounds.Left, y, bounds.Right, y);
                        break;
                    case DungeonTileFeature.StairsUp:
                    case DungeonTileFeature.StairsDown:
                        int tip = feature == DungeonTileFeature.StairsUp ? y - radius : y + radius;
                        int baseY = 2 * y - tip;
                        graphics.FillPolygon(Brushes.DarkGreen, new[]
                        {
                            new Point(x, tip), new Point(x - radius, baseY), new Point(x + radius, baseY)
                        });
                        break;
                }
            }

            private static Point WallMarkerPoint(Rectangle tile, DungeonFacing direction)
            {
                int inset = Math.Max(1, Math.Min(5, tile.Width / 8));
                int x = tile.X + tile.Width / 2;
                int y = tile.Y + tile.Height / 2;
                switch (direction)
                {
                    case DungeonFacing.North: return new Point(x, tile.Top + inset);
                    case DungeonFacing.East: return new Point(tile.Right - inset, y);
                    case DungeonFacing.South: return new Point(x, tile.Bottom - inset);
                    default: return new Point(tile.Left + inset, y);
                }
            }

            private void DrawWallMarkers(Graphics graphics, int level, Point tile, Rectangle bounds)
            {
                int radius = Math.Max(1, Math.Min(4, bounds.Width / 6));
                for (int direction = 0; direction < 4; direction++)
                {
                    var feature = mapBook.WallFeatureAt(level, tile, (DungeonFacing)direction);
                    if (feature == DungeonWallFeature.None)
                        continue;

                    Point center = WallMarkerPoint(bounds, (DungeonFacing)direction);
                    DrawWallMarker(graphics, feature, center, radius);
                }
            }

            internal static void DrawWallMarker(Graphics graphics, DungeonWallFeature feature, Point center, int radius)
            {
                var symbol = new Rectangle(center.X - radius, center.Y - radius, radius * 2, radius * 2);
                if (feature == DungeonWallFeature.DoorButton)
                {
                    graphics.FillEllipse(Brushes.DarkGoldenrod, symbol);
                    return;
                }

                if (feature == DungeonWallFeature.InteractiveObject)
                {
                    graphics.FillRectangle(Brushes.DarkViolet, symbol);
                    return;
                }

                if (feature == DungeonWallFeature.Niche)
                {
                    graphics.DrawRectangle(Pens.DarkViolet, symbol);
                    graphics.DrawLine(Pens.DarkViolet, symbol.Left, center.Y, symbol.Right, center.Y);
                    return;
                }

                graphics.FillRectangle(Brushes.DarkCyan, symbol);
                int handle = feature == DungeonWallFeature.Lever ? center.X
                    : feature == DungeonWallFeature.LeverOn ? symbol.Right : symbol.Left;
                graphics.DrawLine(Pens.White, center.X, symbol.Bottom, handle, symbol.Top);
            }

            private void DrawEdges(Graphics graphics, int level, Point tile, int x, int y, int size)
            {
                int right = x + size;
                int bottom = y + size;
                DrawEdge(graphics, mapBook.EdgeAt(level, tile, DungeonFacing.North), x, y, right, y);
                DrawEdge(graphics, mapBook.EdgeAt(level, tile, DungeonFacing.East), right, y, right, bottom);
                DrawEdge(graphics, mapBook.EdgeAt(level, tile, DungeonFacing.South), x, bottom, right, bottom);
                DrawEdge(graphics, mapBook.EdgeAt(level, tile, DungeonFacing.West), x, y, x, bottom);
            }

            internal static void DrawEdge(Graphics graphics, DungeonEdge edge, int x1, int y1, int x2, int y2)
            {
                if (edge == DungeonEdge.Open)
                    return;
                if (edge == DungeonEdge.Wall)
                {
                    int length = Math.Max(Math.Abs(x2 - x1), Math.Abs(y2 - y1));
                    int width = Math.Max(2, Math.Min(6, length / 6));
                    using (var pen = new Pen(Color.FromArgb(43, 37, 30), width))
                        graphics.DrawLine(pen, x1, y1, x2, y2);
                    return;
                }

                int thickness = Math.Max(1, Math.Min(3, Math.Max(Math.Abs(x2 - x1), Math.Abs(y2 - y1)) / 4));
                using (var pen = new Pen(edge == DungeonEdge.DoorOpen ? Color.Peru : Color.SaddleBrown, thickness))
                {
                    if (edge == DungeonEdge.DoorOpen)
                        pen.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash;
                    graphics.DrawLine(pen, x1, y1, x2, y2);
                }
            }

        }
    }
}
