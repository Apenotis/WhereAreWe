using System;
using System.Drawing;
using System.Windows.Forms;

namespace WhereAreWe.EyeOfTheBeholder
{
    internal sealed class EobPartyForm : Form
    {
        private readonly bool german;
        private readonly ListView characters = new ListView
        {
            Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true,
            MultiSelect = false, HideSelection = false
        };
        private readonly Label status = new Label { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(6) };
        private readonly string[][] values = new string[EobCharacter.Count][];

        internal EobPartyForm(bool german)
        {
            this.german = german;
            Text = german ? "Eye of the Beholder I – Gruppe" : "Eye of the Beholder I – Party";
            ClientSize = new Size(690, 230);
            MinimumSize = new Size(520, 190);
            StartPosition = FormStartPosition.CenterParent;
            characters.Columns.Add("Name", 135);
            characters.Columns.Add(german ? "Klasse" : "Class", 190);
            characters.Columns.Add(german ? "Stufe" : "Level", 54);
            characters.Columns.Add(german ? "TP" : "HP", 67);
            characters.Columns.Add(german ? "RK" : "AC", 50);
            characters.Columns.Add(german ? "Zustand" : "Condition", 170);
            Controls.Add(characters);
            Controls.Add(status);
            UpdateParty(null);
        }

        internal void UpdateParty(EobCharacter[] party)
        {
            status.Text = party == null ? (german ? "Warte auf die laufende Partie…" : "Waiting for the running game…") : "";
            var next = new string[EobCharacter.Count][];
            if (party != null)
            {
                foreach (var member in party)
                {
                    next[member.Slot] = new[] { member.Name, member.ClassName(german), member.Levels,
                        string.Format("{0}/{1}", member.HitPoints, member.MaxHitPoints),
                        member.ArmorClass.ToString(), member.Condition(german) };
                }
            }

            bool changed = false;
            for (int slot = 0; slot < next.Length; slot++)
                changed |= !SameValues(values[slot], next[slot]);
            if (!changed)
                return;

            int selected = characters.SelectedItems.Count == 0 ? -1 : (int)characters.SelectedItems[0].Tag;
            characters.BeginUpdate();
            try
            {
                characters.Items.Clear();
                for (int slot = 0; slot < next.Length; slot++)
                {
                    values[slot] = next[slot];
                    if (next[slot] == null)
                        continue;
                    var item = new ListViewItem(next[slot]) { Tag = slot };
                    characters.Items.Add(item);
                    item.Selected = slot == selected;
                }
            }
            finally { characters.EndUpdate(); }
        }

        private static bool SameValues(string[] left, string[] right)
        {
            if (left == null || right == null)
                return left == right;
            for (int i = 0; i < left.Length; i++)
                if (!string.Equals(left[i], right[i], StringComparison.Ordinal))
                    return false;
            return true;
        }
    }
}
