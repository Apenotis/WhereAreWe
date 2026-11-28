using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace WhereAreWe
{
    internal sealed class GameProfileForm : Form
    {
        private readonly ComboBox games = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
        private readonly ComboBox emulators = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
        private readonly Button confirm = new Button { AutoSize = true, Enabled = false };
        private readonly Label hint = new Label { AutoSize = true, MaximumSize = new Size(390, 0), Margin = new Padding(0, 12, 0, 12) };
        private readonly bool german;

        public GameNames Game { get { return games.SelectedIndex < 0 ? GameNames.None : (GameNames)games.SelectedItem; } }
        public string Emulator { get { return emulators.SelectedItem as string; } }

        internal GameProfileForm(bool german, bool scummVmAvailable, GameNames currentGame, string currentEmulator)
        {
            this.german = german;
            Text = TextFor("Spielprofil einrichten", "Set up game profile");
            Font = SystemFonts.MessageBoxFont;
            AutoScaleMode = AutoScaleMode.Font;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ClientSize = new Size(440, 260);

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1, AutoSize = true };
            layout.Controls.Add(new Label { Text = TextFor("Spiel", "Game"), AutoSize = true });
            layout.Controls.Add(games);
            layout.Controls.Add(new Label { Text = TextFor("Emulator", "Emulator"), AutoSize = true, Margin = new Padding(3, 12, 3, 0) });
            layout.Controls.Add(emulators);
            layout.Controls.Add(hint);

            var cancel = new Button { Text = TextFor("Abbrechen", "Cancel"), AutoSize = true, DialogResult = DialogResult.Cancel };
            confirm.Text = TextFor("Profil verwenden", "Use profile");
            confirm.DialogResult = DialogResult.OK;
            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, AutoSize = true };
            buttons.Controls.Add(confirm);
            buttons.Controls.Add(cancel);
            layout.Controls.Add(buttons);
            Controls.Add(layout);
            AcceptButton = confirm;
            CancelButton = cancel;

            games.FormattingEnabled = true;
            games.Format += (sender, args) => args.Value = Games.Name((GameNames)args.ListItem);
            games.Items.AddRange(Games.ImplementedGames.Where(game => game != GameNames.DOSBox).Cast<object>().ToArray());
            if (scummVmAvailable)
            {
                games.Items.Add(GameNames.EyeOfTheBeholder1);
                games.Items.Add(GameNames.EyeOfTheBeholder2);
                games.Items.Add(GameNames.EyeOfTheBeholder3);
            }
            games.SelectedIndexChanged += (sender, args) => RefreshEmulators(scummVmAvailable);
            emulators.SelectedIndexChanged += (sender, args) => RefreshHint();
            games.SelectedItem = currentGame;
            RefreshEmulators(scummVmAvailable);
            if (currentEmulator != null && emulators.Items.Contains(currentEmulator))
                emulators.SelectedItem = currentEmulator;
        }

        private string TextFor(string germanText, string englishText)
        {
            return german ? germanText : englishText;
        }

        private void RefreshEmulators(bool scummVmAvailable)
        {
            emulators.Items.Clear();
            emulators.Enabled = Game != GameNames.None;
            if (emulators.Enabled)
            {
                emulators.Items.Add("DOSBox");
                if (scummVmAvailable && (Game == GameNames.MightAndMagic45 || Game == GameNames.EyeOfTheBeholder1 || Game == GameNames.EyeOfTheBeholder2))
                    emulators.Items.Add("ScummVM");
                if (emulators.Items.Count == 1)
                    emulators.SelectedIndex = 0;
            }
            RefreshHint();
        }

        private void RefreshHint()
        {
            confirm.Enabled = Emulator != null;
            hint.Text = Game == GameNames.None ? TextFor("Wähle zuerst ein Spiel aus.", "Choose a game first.")
                : Emulator == null ? TextFor("Wähle einen Emulator für dieses Spiel.", "Choose an emulator for this game.")
                : Game == GameNames.EyeOfTheBeholder1 && Emulator == "DOSBox" ? TextFor(
                    "Lade eine Partie in DOSBox 0.74-3 (deutsche DOS-Ausgabe 1.4 oder englische GOG-Ausgabe 1.7). Die Live-Karte verbindet sich automatisch.",
                    "Load a game in DOSBox 0.74-3 (German DOS 1.4 or English GOG 1.7). The live map connects automatically.")
                : Game == GameNames.EyeOfTheBeholder3 ? TextFor(
                    "Lade eine Partie in DOSBox 0.74-3 für die Live-Karte oder öffne einen DOS-Spielstand (ITEMS_*.BIN).",
                    "Load a game in DOSBox 0.74-3 for live mapping, or open a DOS save (ITEMS_*.BIN).")
                : Game == GameNames.EyeOfTheBeholder2 && Emulator == "DOSBox" ? TextFor(
                    "Lade eine Partie der deutschen DOS-Ausgabe 1.6 oder der englischen Ausgabe 1.0 in DOSBox 0.74-3.",
                    "Load a game in German DOS 1.6 or English DOS 1.0 using DOSBox 0.74-3.")
                : Games.IsEyeOfTheBeholder(Game) ? TextFor(
                    "Lade eine Partie in ScummVM 2026.4.0 (Windows x64). Die Live-Karte öffnet sich beim Profilwechsel.",
                    "Load a game in ScummVM 2026.4.0 (Windows x64). The live map opens when you select this profile.")
                : Emulator == "ScummVM" ? TextFor(
                    "Starte World of Xeen in der unterstützten ScummVM-Version 2026.4.0 (64 Bit) und lade eine Partie. Der Mapper verbindet sich automatisch.",
                    "Start World of Xeen in the supported ScummVM 2026.4.0 (64-bit) build and load a game. The mapper connects automatically.")
                : Game == GameNames.MightAndMagic45 ? TextFor(
                    "DOSBox unterstützt die englische Xeen-Ausgabe. Die getestete deutsche Ausgabe bietet Gruppenanzeige und Kartierung.",
                    "DOSBox supports English Xeen. The tested German edition provides party information and mapping.")
                : TextFor("Falls nötig, folgt die DOSBox-Pfadeinrichtung.", "DOSBox setup follows if a path is needed.");
        }
    }
}
