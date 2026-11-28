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
        private readonly DungeonMapBook mapBook = new DungeonMapBook();
        private readonly Label status = new Label { AutoSize = true };
        private readonly DungeonGrid grid;
        private readonly ComboBox levels = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 125 };
        private readonly Button export = new Button { AutoSize = true, Enabled = false };
        private readonly Timer liveTimer = new Timer { Interval = 100 };
        private ScummVmLivePosition live;
        private EobPartyForm partyForm;
        private EobEncounterForm encounterForm;
        private long nextPartyRead;
        private string bookPath;
        private bool notesChanged;
        private bool tracking;
        private bool connecting;
        private DateTime nextDiscovery;

        internal DungeonMapForm(bool german)
        {
            this.german = german;
            Text = "Eye of the Beholder I – Automapping";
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
            for (int level = 1; level <= DungeonPosition.LevelCount; level++)
                levels.Items.Add(LevelTitle(level));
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
            party.Click += ShowParty;
            toolbar.Controls.Add(party);
            var encounters = new Button { Text = Local("Begegnungen…", "Encounters…"), AutoSize = true };
            encounters.Click += ShowEncounters;
            toolbar.Controls.Add(encounters);
            liveTimer.Tick += (sender, args) => PollLive();
            status.Margin = new Padding(5, 8, 3, 3);
            status.Text = Local("Positionsimport aus ScummVM-Spielständen", "Position import from ScummVM saves");
            toolbar.Controls.Add(status);
            grid = new DungeonGrid(mapBook) { Dock = DockStyle.Fill };
            grid.NoteRequested += EditNote;
            FormClosing += (sender, args) => args.Cancel = !ConfirmNotes();
            Controls.Add(grid);
            Controls.Add(toolbar);
        }

        private string Local(string de, string en) => german ? de : en;

        private void OpenSave(object sender, EventArgs e)
        {
            using (var dialog = new OpenFileDialog
            {
                Title = Local("ScummVM-Spielstand für Eye of the Beholder I wählen", "Select an Eye of the Beholder I ScummVM save"),
                InitialDirectory = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ScummVM", "Saved games")
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                if (!ScummVmSavePosition.TryRead(dialog.FileName, out var position))
                {
                    status.Text = Local("Spielstand konnte nicht gelesen werden.", "Could not read the selected save.");
                    return;
                }

                StopLive();
                ShowPosition(position, null, false);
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
                var connection = await Task.Run(FindRunningGame);
                if (!tracking || IsDisposed)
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

        private static ScummVmLivePosition FindRunningGame()
        {
            var processes = Process.GetProcessesByName("scummvm");
            ScummVmLivePosition result = null;
            try
            {
                foreach (var process in processes)
                {
                    var candidate = ScummVmLivePosition.TryConnect(process);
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
            status.Text = Local("Warte auf die laufende Partie…", "Waiting for the running game…");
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
                mapBook.Dispose();
            }
            base.Dispose(disposing);
        }

        private void ShowParty(object sender, EventArgs e)
        {
            if (partyForm == null || partyForm.IsDisposed)
                partyForm = new EobPartyForm(german);
            if (!partyForm.Visible)
                partyForm.Show(this);
            nextPartyRead = 0;
            RefreshParty();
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

        private void ShowEncounters(object sender, EventArgs e)
        {
            if (encounterForm == null || encounterForm.IsDisposed)
                encounterForm = new EobEncounterForm(german);
            if (!encounterForm.Visible)
                encounterForm.Show(this);
            encounterForm.Activate();
        }

        private void RefreshEncounters(DungeonPosition position, DungeonGeometry geometry)
        {
            if (encounterForm == null || encounterForm.IsDisposed || !encounterForm.Visible)
                return;
            encounterForm.UpdateEncounters(position == null ? null : live?.ReadEncounters(position, geometry));
        }

        private string LevelTitle(int level) => string.Format(Local("Ebene {0}", "Level {0}"), level);

        private void ShowSelectedLevel()
        {
            grid.Level = levels.SelectedIndex;
            grid.Highlight = null;
            grid.Invalidate();
        }

        private string BookFilter => Local("WhereAreWe-Kartenbuch", "WhereAreWe map book") + "|*.waw";

        private bool ConfirmNotes()
        {
            if (!notesChanged)
                return true;
            var answer = MessageBox.Show(this, Local("Geänderte Kartennotizen speichern?", "Save changes to map notes?"),
                Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            return answer == DialogResult.No || (answer == DialogResult.Yes && SaveMapBook());
        }

        private void OpenMapBook(object sender, EventArgs e)
        {
            using (var dialog = new OpenFileDialog { Filter = BookFilter })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK || !ConfirmNotes())
                    return;
                MapBook book = null;
                try
                {
                    book = new Serializer().Load(dialog.FileName);
                    if (!mapBook.TryOpen(book))
                    {
                        MessageBox.Show(this, Local("Das ist kein EOB1-Kartenbuch.", "This is not an EOB1 map book."), Text);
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
                    MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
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
                FileName = bookPath ?? "Eye of the Beholder I.waw"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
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
                    MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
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
                if (dialog.ShowDialog(this) != DialogResult.OK)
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
                dialog.ShowDialog(this);
            }
        }

        private void ShowPosition(DungeonPosition position, DungeonGeometry geometry, bool isLive)
        {
            if (mapBook.Observe(position, geometry))
                grid.Invalidate();
            export.Enabled = true;
            string location = string.Format(Local("Ebene {0} · Feld {1}, {2}", "Level {0} · Tile {1}, {2}"),
                position.Level, position.Tile.X, position.Tile.Y);
            status.Text = (isLive ? "Live · " : "") + location;
        }

        private sealed class DungeonGrid : Control
        {
            private readonly DungeonMapBook mapBook;

            internal int Level { get; set; }
            internal Point? Highlight { get; set; }
            internal event Action<int, Point> NoteRequested;
            private int DisplayLevel => Level == 0 ? mapBook.Current?.Level ?? 0 : Level;

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                int size = DungeonPosition.GridSize;
                int cell = Math.Min(ClientSize.Width - 24, ClientSize.Height - 24) / size;
                if (e.Button != MouseButtons.Right || cell <= 0 || DisplayLevel == 0)
                    return;
                int x = e.X - (ClientSize.Width - cell * size) / 2;
                int y = e.Y - (ClientSize.Height - cell * size) / 2;
                if (x >= 0 && y >= 0 && x < cell * size && y < cell * size)
                    NoteRequested?.Invoke(DisplayLevel, new Point(x / cell, y / cell));
            }

            internal DungeonGrid(DungeonMapBook mapBook)
            {
                this.mapBook = mapBook;
                DoubleBuffered = true;
                ResizeRedraw = true;
                BackColor = Color.White;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                int size = DungeonPosition.GridSize;
                int cell = Math.Min(ClientSize.Width - 24, ClientSize.Height - 24) / size;
                if (cell <= 0)
                    return;
                int left = (ClientSize.Width - cell * size) / 2;
                int top = (ClientSize.Height - cell * size) / 2;

                var position = mapBook.Current;
                int displayLevel = DisplayLevel;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var tile = new Point(x, y);
                    var bounds = new Rectangle(left + x * cell, top + y * cell, cell, cell);
                    if (mapBook.IsVisited(displayLevel, tile))
                        e.Graphics.FillRectangle(Brushes.LightSteelBlue, bounds);
                    e.Graphics.DrawRectangle(Pens.Gainsboro, bounds);
                }

                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var tile = new Point(x, y);
                    var bounds = new Rectangle(left + x * cell, top + y * cell, cell, cell);
                    if (mapBook.IsVisited(displayLevel, tile))
                        DrawEdges(e.Graphics, displayLevel, tile, bounds.X, bounds.Y, cell);
                    if (Highlight == tile)
                        e.Graphics.DrawRectangle(Pens.DarkOrange, bounds);
                    var note = mapBook.NoteAt(displayLevel, tile);
                    if (note != null)
                        TextRenderer.DrawText(e.Graphics, string.IsNullOrEmpty(note.Symbol) ? "•" : note.Symbol,
                            Font, bounds, note.Color, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }

                if (position == null || position.Level != displayLevel)
                    return;

                var offset = new Point(left + position.Tile.X * cell, top + position.Tile.Y * cell);
                var triangle = new[] { new PointF(0, -0.36f), new PointF(-0.3f, 0.29f), new PointF(0.3f, 0.29f) };
                var state = e.Graphics.Save();
                e.Graphics.TranslateTransform(offset.X + cell / 2f, offset.Y + cell / 2f);
                e.Graphics.RotateTransform((int)position.Facing * 90);
                e.Graphics.ScaleTransform(cell, cell);
                e.Graphics.FillPolygon(Brushes.MidnightBlue, triangle);
                e.Graphics.Restore(state);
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

            private static void DrawEdge(Graphics graphics, DungeonEdge edge, int x1, int y1, int x2, int y2)
            {
                if (edge != DungeonEdge.Open)
                    graphics.DrawLine(edge == DungeonEdge.Door ? Pens.SaddleBrown : Pens.DimGray, x1, y1, x2, y2);
            }

        }
    }
}
