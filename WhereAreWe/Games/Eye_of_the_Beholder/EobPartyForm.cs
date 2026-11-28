using System;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace WhereAreWe.EyeOfTheBeholder
{
    internal sealed class EobPartyForm : Form
    {
        private readonly bool german;
        private readonly ListView characters = new ListView
        {
            Dock = DockStyle.Top, Height = 155, View = View.Details, FullRowSelect = true,
            MultiSelect = false, HideSelection = false
        };
        private readonly TabControl tabs = new TabControl { Dock = DockStyle.Fill };
        private readonly ListView inventory = CreateDetailsList();
        private readonly ListView spells = CreateDetailsList();

        internal int SelectedSlot => characters.SelectedItems.Count == 0 ? -1 : (int)characters.SelectedItems[0].Tag;

        private readonly Label status = new Label { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(6) };
        private readonly string[][] values = new string[EobCharacter.Count][];

        internal EobPartyForm(bool german, string gameTitle = "Eye of the Beholder I")
        {
            this.german = german;
            Text = gameTitle + (german ? " – Gruppe" : " – Party");
            ClientSize = new Size(690, 440);
            MinimumSize = new Size(520, 310);
            StartPosition = FormStartPosition.CenterParent;
            characters.Columns.Add("Name", 135);
            characters.Columns.Add(german ? "Klasse" : "Class", 190);
            characters.Columns.Add(german ? "Stufe" : "Level", 54);
            characters.Columns.Add(german ? "TP" : "HP", 67);
            characters.Columns.Add(german ? "RK" : "AC", 50);
            characters.Columns.Add(german ? "Zustand" : "Condition", 170);
            inventory.Columns.Add(german ? "Platz" : "Slot", 145);
            inventory.Columns.Add(german ? "Gegenstand" : "Item", 350);
            spells.Columns.Add(german ? "Grad" : "Level", 55);
            spells.Columns.Add(german ? "Magie" : "School", 100);
            spells.Columns.Add(german ? "Zauber" : "Spell", 250);
            spells.Columns.Add(german ? "Zustand" : "Status", 125);
            var carried = new TabPage(german ? "Inventar" : "Inventory");
            carried.Controls.Add(inventory);
            tabs.TabPages.Add(carried);
            var prepared = new TabPage(german ? "Vorbereitete Zauber" : "Prepared spells");
            prepared.Controls.Add(spells);
            tabs.TabPages.Add(prepared);
            Controls.Add(tabs);
            Controls.Add(characters);
            Controls.Add(status);
            UpdateParty(null);
        }

        internal void SelectDetailsTab(int index)
        {
            if (index >= 0 && index < tabs.TabCount)
                tabs.SelectedIndex = index;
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
                        member.ArmorClass?.ToString() ?? "—", member.Condition(german) };
                }
            }

            bool changed = false;
            for (int slot = 0; slot < next.Length; slot++)
                changed |= !SameValues(values[slot], next[slot]);
            if (!changed)
                return;

            int selected = SelectedSlot;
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
            if (characters.SelectedItems.Count == 0 && characters.Items.Count > 0)
                characters.Items[0].Selected = true;
        }

        internal void UpdateDetails(EobPartyDetails details)
        {
            SetRows(inventory, details?.Inventory.Select(item => new[] { item.SlotName(german), item.Name }));
            SetRows(spells, details?.Spells.Select(spell => new[] { spell.Level.ToString(),
                spell.IsCleric ? (german ? "Kleriker" : "Cleric") : (german ? "Magier" : "Mage"),
                spell.Name, spell.IsReady ? (german ? "Bereit" : "Ready") : (german ? "Verbraucht" : "Spent") }));
        }

        private static ListView CreateDetailsList() => new ListView
        {
            Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false
        };

        private static void SetRows(ListView list, IEnumerable<string[]> rows)
        {
            var next = rows?.ToArray() ?? Array.Empty<string[]>();
            if (list.Items.Count == next.Length && next.Select((row, index) =>
                SameValues(row, list.Items[index].SubItems.Cast<ListViewItem.ListViewSubItem>()
                    .Select(cell => cell.Text).ToArray())).All(equal => equal))
                return;
            list.BeginUpdate();
            try
            {
                list.Items.Clear();
                list.Items.AddRange(next.Select(row => new ListViewItem(row)).ToArray());
            }
            finally { list.EndUpdate(); }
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
