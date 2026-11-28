using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace WhereAreWe.EyeOfTheBeholder
{
    internal sealed class EobEncounterForm : Form
    {
        private readonly bool german;
        private readonly bool showNames;
        private readonly ListView enemies = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true };
        private readonly Label status = new Label { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(6) };
        private string[] display = Array.Empty<string>();

        internal EobEncounterForm(bool german, string gameTitle = "Eye of the Beholder I", bool showNames = false)
        {
            this.german = german;
            this.showNames = showNames;
            Text = gameTitle + (german ? " – Begegnungen" : " – Encounters");
            ClientSize = new Size(showNames ? 560 : 450, 250);
            MinimumSize = new Size(340, 180);
            StartPosition = FormStartPosition.CenterParent;
            enemies.Columns.Add(german ? "Entfernung" : "Distance", 100);
            enemies.Columns.Add(german ? "Richtung" : "Direction", 130);
            if (showNames)
                enemies.Columns.Add(german ? "Gegner" : "Enemy", 150);
            enemies.Columns.Add(german ? "Trefferpunkte" : "Hit points", 155);
            Controls.Add(enemies);
            Controls.Add(status);
            UpdateEncounters(null);
        }

        internal void UpdateEncounters(EobEncounter[] encounters)
        {
            status.Text = encounters == null ? (german ? "Warte auf die laufende Partie…" : "Waiting for the running game…")
                : encounters.Length == 0 ? (german ? "Keine Gegner in Sicht." : "No enemies in sight.") : "";
            var rows = encounters?.OrderBy(enemy => enemy.Distance).ThenBy(enemy => enemy.Lateral)
                .Select(enemy =>
                {
                    string direction = enemy.Lateral < 0 ? (german ? "Links" : "Left") :
                        enemy.Lateral > 0 ? (german ? "Rechts" : "Right") : (german ? "Voraus" : "Ahead");
                    string hp = enemy.MaxHitPoints.HasValue
                        ? string.Format("{0}/{1}", enemy.HitPoints, enemy.MaxHitPoints)
                        : enemy.HitPoints?.ToString() ?? "—";
                    return showNames ? new[] { enemy.Distance.ToString(), direction, enemy.Name, hp }
                        : new[] { enemy.Distance.ToString(), direction, hp };
                }).ToArray() ?? Array.Empty<string[]>();
            var values = rows.SelectMany(row => row).ToArray();
            if (display.SequenceEqual(values))
                return;

            display = values;
            enemies.BeginUpdate();
            try
            {
                enemies.Items.Clear();
                enemies.Items.AddRange(rows.Select(row => new ListViewItem(row)).ToArray());
            }
            finally { enemies.EndUpdate(); }
        }
    }
}
