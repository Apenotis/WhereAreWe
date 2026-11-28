using System;
using System.Drawing;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WhereAreWe.EyeOfTheBeholder
{
    internal sealed class DungeonMapForm : Form
    {
        private readonly bool german;
        private readonly DungeonExploration exploration = new DungeonExploration();
        private readonly Label status = new Label { AutoSize = true };
        private readonly DungeonGrid grid;
        private readonly Timer liveTimer = new Timer { Interval = 100 };
        private ScummVmLivePosition live;

        internal DungeonMapForm(bool german)
        {
            this.german = german;
            Text = Local("Eye of the Beholder I – Kartenprobe", "Eye of the Beholder I – Map preview");
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(560, 610);
            MinimumSize = new Size(420, 460);
            var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(6) };
            var open = new Button { Text = Local("Spielstand öffnen…", "Open save…"), AutoSize = true };
            open.Click += OpenSave;
            toolbar.Controls.Add(open);
            var connect = new Button { Text = Local("Live verbinden", "Connect live"), AutoSize = true };
            connect.Click += ConnectLive;
            toolbar.Controls.Add(connect);
            liveTimer.Tick += (sender, args) => PollLive();
            status.Margin = new Padding(5, 8, 3, 3);
            status.Text = Local("Positionsimport aus ScummVM-Spielständen", "Position import from ScummVM saves");
            toolbar.Controls.Add(status);
            grid = new DungeonGrid(exploration) { Dock = DockStyle.Fill };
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
                grid.Geometry = null;
                ShowPosition(position, false);
            }
        }

        private async void ConnectLive(object sender, EventArgs e)
        {
            var button = (Button)sender;
            button.Enabled = false;
            status.Text = Local("Suche laufende Partie…", "Looking for a running game…");
            var connection = await Task.Run(FindRunningGame);
            if (IsDisposed)
            {
                connection?.Dispose();
                return;
            }
            button.Enabled = true;
            if (connection == null)
            {
                status.Text = Local("Keine passende laufende Partie gefunden.", "No matching running game found.");
                return;
            }
            StopLive();
            live = connection;
            PollLive();
            liveTimer.Start();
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
                exploration.ImportVisited(position.Level, geometry);
                grid.Geometry = geometry;
                ShowPosition(position, true);
                grid.Invalidate();
                return;
            }
            status.Text = Local("Warte auf die laufende Partie…", "Waiting for the running game…");
        }

        private void StopLive()
        {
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

        private void ShowPosition(DungeonPosition position, bool isLive)
        {
            var previous = exploration.Current;
            exploration.Observe(position.Level, position.Block, (int)position.Facing);
            if (previous == null || position.Level != previous.Level || position.Block != previous.Block || position.Facing != previous.Facing)
                grid.Invalidate();
            string location = string.Format(Local("Ebene {0} · Feld {1}, {2}", "Level {0} · Tile {1}, {2}"),
                position.Level, position.Tile.X, position.Tile.Y);
            status.Text = (isLive ? "Live · " : "") + location;
        }


        private sealed class DungeonGrid : Control
        {
            private readonly DungeonExploration exploration;

            internal DungeonGeometry Geometry { get; set; }

            internal DungeonGrid(DungeonExploration exploration)
            {
                this.exploration = exploration;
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

                var position = exploration.Current;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var tile = new Point(x, y);
                    var bounds = new Rectangle(left + x * cell, top + y * cell, cell, cell);
                    if (position != null && exploration.IsVisited(position.Level, tile))
                        e.Graphics.FillRectangle(Brushes.LightSteelBlue, bounds);
                    e.Graphics.DrawRectangle(Pens.Gainsboro, bounds);
                }

                if (position != null && Geometry != null)
                {
                    for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        var tile = new Point(x, y);
                        if (exploration.IsVisited(position.Level, tile))
                            DrawEdges(e.Graphics, tile, left + x * cell, top + y * cell, cell);
                    }
                }

                if (position == null)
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

            private void DrawEdges(Graphics graphics, Point tile, int x, int y, int size)
            {
                int right = x + size;
                int bottom = y + size;
                DrawEdge(graphics, Geometry.EdgeAt(tile, DungeonFacing.North), x, y, right, y);
                DrawEdge(graphics, Geometry.EdgeAt(tile, DungeonFacing.East), right, y, right, bottom);
                DrawEdge(graphics, Geometry.EdgeAt(tile, DungeonFacing.South), x, bottom, right, bottom);
                DrawEdge(graphics, Geometry.EdgeAt(tile, DungeonFacing.West), x, y, x, bottom);
            }

            private static void DrawEdge(Graphics graphics, DungeonEdge edge, int x1, int y1, int x2, int y2)
            {
                if (edge != DungeonEdge.Open)
                    graphics.DrawLine(edge == DungeonEdge.Door ? Pens.SaddleBrown : Pens.DimGray, x1, y1, x2, y2);
            }

        }
    }
}
