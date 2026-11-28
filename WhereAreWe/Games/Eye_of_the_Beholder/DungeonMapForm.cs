using System;
using System.Drawing;
using System.Diagnostics;
using System.IO;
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
            liveTimer.Tick += (sender, args) => PollLive();
            status.Margin = new Padding(5, 8, 3, 3);
            status.Text = Local("Positionsimport aus ScummVM-Spielständen", "Position import from ScummVM saves");
            toolbar.Controls.Add(status);
            grid = new DungeonGrid(mapBook) { Dock = DockStyle.Fill };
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
                return;
            }
            live?.Dispose();
            live = null;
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
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                StopLive();
                liveTimer.Dispose();
            }
            base.Dispose(disposing);
        }

        private string LevelTitle(int level) => string.Format(Local("Ebene {0}", "Level {0}"), level);

        private void ShowSelectedLevel()
        {
            grid.Level = levels.SelectedIndex;
            grid.Invalidate();
        }

        private void SaveMapBook(object sender, EventArgs e)
        {
            using (var dialog = new SaveFileDialog
            {
                Filter = Local("WhereAreWe-Kartenbuch", "WhereAreWe map book") + "|*.waw",
                FileName = "Eye of the Beholder I.waw"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;

                var book = mapBook.CreateMapBook(LevelTitle);
                try
                {
                    new Serializer().Save(book, dialog.FileName);
                }
                catch (IOException ex)
                {
                    MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                catch (UnauthorizedAccessException ex)
                {
                    MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally
                {
                    foreach (MapSheet sheet in book.Sheets)
                        sheet.Dispose();
                }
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
                int displayLevel = Level == 0 ? position?.Level ?? 0 : Level;
                var geometry = mapBook.GetGeometry(displayLevel);
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var tile = new Point(x, y);
                    var bounds = new Rectangle(left + x * cell, top + y * cell, cell, cell);
                    if (mapBook.IsVisited(displayLevel, tile))
                        e.Graphics.FillRectangle(Brushes.LightSteelBlue, bounds);
                    e.Graphics.DrawRectangle(Pens.Gainsboro, bounds);
                }

                if (geometry != null)
                {
                    for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        var tile = new Point(x, y);
                        if (mapBook.IsVisited(displayLevel, tile))
                            DrawEdges(e.Graphics, geometry, tile, left + x * cell, top + y * cell, cell);
                    }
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

            private static void DrawEdges(Graphics graphics, DungeonGeometry geometry, Point tile, int x, int y, int size)
            {
                int right = x + size;
                int bottom = y + size;
                DrawEdge(graphics, geometry.EdgeAt(tile, DungeonFacing.North), x, y, right, y);
                DrawEdge(graphics, geometry.EdgeAt(tile, DungeonFacing.East), right, y, right, bottom);
                DrawEdge(graphics, geometry.EdgeAt(tile, DungeonFacing.South), x, bottom, right, bottom);
                DrawEdge(graphics, geometry.EdgeAt(tile, DungeonFacing.West), x, y, x, bottom);
            }

            private static void DrawEdge(Graphics graphics, DungeonEdge edge, int x1, int y1, int x2, int y2)
            {
                if (edge != DungeonEdge.Open)
                    graphics.DrawLine(edge == DungeonEdge.Door ? Pens.SaddleBrown : Pens.DimGray, x1, y1, x2, y2);
            }

        }
    }
}
