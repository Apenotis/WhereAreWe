using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using System.Drawing;
using System.Text.RegularExpressions;

namespace WhereAreWe.Extended
{
    public static class GermanUi
    {
        static readonly Dictionary<string,string> Texts=Load("Deutsch.catalog");
        static readonly Dictionary<string,string> Fragments=new Dictionary<string,string>(Load("Deutsch.fragments"),StringComparer.OrdinalIgnoreCase);
        static readonly Regex FragmentPattern=BuildFragmentPattern();
        static readonly Regex ProtectedFragments=new Regex(@"(https?://\S+|\{[^{}]*\}|[A-Za-z]:[\\/][^\r\n""<>]*|\b[\w.-]+\.(?:exe|dll|waw|ini|sav|bin|json|xml|live)\b)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        static readonly Regex Arguments=new Regex(@"(?<!\{)\{(?<id>\d+)(?:,\s*-?\d+)?(?::[^{}]*)?\}(?!\})",RegexOptions.CultureInvariant);
        sealed class Template {public Regex Pattern;public string German,Fragment;public int LiteralLength,ArgumentCount;}
        static readonly List<Template> Templates=BuildTemplates();
        static readonly Dictionary<string,string> Rendered=new Dictionary<string,string>(StringComparer.Ordinal);
        sealed class Display { public string Original,Translated; }
        static readonly ConditionalWeakTable<object,Dictionary<string,Display>> Displays=new ConditionalWeakTable<object,Dictionary<string,Display>>();
        static readonly ConditionalWeakTable<ComboBox,object> Combos=new ConditionalWeakTable<ComboBox,object>();
        static readonly ConditionalWeakTable<Form,object> Layouts=new ConditionalWeakTable<Form,object>();
        sealed class CharacterActionLayout {public bool Busy;public Control Inventory,SkillsHeader,Skills,BeaconHeader,Beacon;public Panel SkillScroll;public SplitContainer Quickref;public FlowLayoutPanel Bar;public int Top,BottomGap,HeaderHeight;}
        static readonly ConditionalWeakTable<Control,CharacterActionLayout> CharacterActions=new ConditionalWeakTable<Control,CharacterActionLayout>();
        static void FitCharacterActions(Control root)
        {
            CharacterActionLayout state;if(!CharacterActions.TryGetValue(root,out state)||state.Busy)return;state.Busy=true;
            try{
                if(state.Skills!=null&&state.Quickref!=null){
                    state.SkillsHeader.Text="Fertigkeiten:";state.BeaconHeader.Text="Lloyds Signal:";
                    int valueLeft=Math.Max(state.SkillsHeader.Right,state.BeaconHeader.Right)+8;
                    int available=Math.Max(40,state.Quickref.Panel1.Width-valueLeft-6);
                    int maximum=3*state.Skills.Font.Height+6;
                    int contentHeight=Math.Max(root.Font.Height+3,TextRenderer.MeasureText(state.Skills.Text,state.Skills.Font,new Size(available,Int32.MaxValue),TextFormatFlags.WordBreak).Height+3);
                    int textWidth=contentHeight>maximum?Math.Max(20,available-SystemInformation.VerticalScrollBarWidth-2):available;
                    if(contentHeight>maximum)contentHeight=TextRenderer.MeasureText(state.Skills.Text,state.Skills.Font,new Size(textWidth,Int32.MaxValue),TextFormatFlags.WordBreak).Height+3;
                    int scrollY=-state.SkillScroll.AutoScrollPosition.Y;state.SkillScroll.AutoScrollPosition=Point.Empty;
                    state.SkillScroll.SetBounds(valueLeft,state.SkillsHeader.Top,available,Math.Min(maximum,contentHeight));
                    state.Skills.AutoSize=false;((Label)state.Skills).AutoEllipsis=false;state.Skills.SetBounds(0,0,textWidth,contentHeight);
                    state.SkillScroll.AutoScrollMinSize=new Size(0,contentHeight);state.SkillScroll.AutoScrollPosition=new Point(0,scrollY);
                    state.SkillScroll.BringToFront();
                    int beaconTop=state.SkillScroll.Bottom+3;state.BeaconHeader.Top=beaconTop;state.Beacon.SetBounds(valueLeft,beaconTop,available,Math.Max(root.Font.Height+3,state.Beacon.Height));
                    state.Quickref.Height=Math.Max(state.HeaderHeight,state.Beacon.Bottom+3);
                }
                int width=Math.Max(1,root.ClientSize.Width);
                state.Bar.Width=width;state.Bar.PerformLayout();
                int height=Math.Max(TextRenderer.MeasureText("Ag",root.Font).Height+8,state.Bar.GetPreferredSize(new Size(width,0)).Height);
                state.Bar.SetBounds(0,Math.Max(state.Top,state.Quickref==null?0:state.Quickref.Bottom+3),width,height);
                int top=state.Bar.Bottom+3;state.Inventory.SetBounds(state.Inventory.Left,top,state.Inventory.Width,Math.Max(0,root.ClientSize.Height-top-state.BottomGap));
                state.Bar.BringToFront();
            }finally{state.Busy=false;}
        }
        static void PrepareCharacterActions(Control root)
        {
            if(root==null||root.GetType().FullName!="WhereAreWe.MM45CharacterInfoControl")return;
            CharacterActionLayout state;if(CharacterActions.TryGetValue(root,out state)){FitCharacterActions(root);return;}
            var inventory=root.Controls.Find("scInventory",true);if(inventory.Length!=1)return;
            var links=new List<Control>();foreach(string name in new[]{"llAwards","llQuests","llCureAll"}){var found=root.Controls.Find(name,true);if(found.Length!=1||!(found[0] is LinkLabel))return;links.Add(found[0]);}
            var bar=new FlowLayoutPanel{Name="panelCharacterActions",WrapContents=true,AutoSize=false,Padding=new Padding(4,2,4,2),TabIndex=links[0].TabIndex};
            int top=inventory[0].Top;var quickref=root.Controls.Find("scCharQuickref",true);if(quickref.Length==1)top=Math.Max(top,quickref[0].Bottom+3);
            state=new CharacterActionLayout{Inventory=inventory[0],Bar=bar,Top=top,BottomGap=root.ClientSize.Height-inventory[0].Bottom};CharacterActions.Add(root,state);
            if(quickref.Length==1){state.Quickref=quickref[0] as SplitContainer;state.HeaderHeight=quickref[0].Height;}
            var skillHeaders=root.Controls.Find("label31",true);var skills=root.Controls.Find("labelSecondarySkills",true);var beaconHeaders=root.Controls.Find("label20",true);var beacons=root.Controls.Find("labelBeacon",true);
            if(skillHeaders.Length==1&&skills.Length==1&&beaconHeaders.Length==1&&beacons.Length==1){state.SkillsHeader=skillHeaders[0];state.Skills=skills[0];state.BeaconHeader=beaconHeaders[0];state.Beacon=beacons[0];state.SkillScroll=new Panel{Name="panelCharacterSkills",AutoScroll=true,TabStop=false};root.Controls.Add(state.SkillScroll);state.SkillScroll.Controls.Add(state.Skills);state.Skills.TextChanged+=delegate{FitCharacterActions(root);};if(state.Quickref!=null)state.Quickref.Panel1.SizeChanged+=delegate{FitCharacterActions(root);};}
            root.SuspendLayout();try{root.Controls.Add(bar);foreach(var link in links){link.Anchor=AnchorStyles.Top|AnchorStyles.Left;((LinkLabel)link).AutoSize=true;link.Margin=new Padding(0,2,16,2);bar.Controls.Add(link);link.TextChanged+=delegate{FitCharacterActions(root);};link.VisibleChanged+=delegate{FitCharacterActions(root);};}}finally{root.ResumeLayout(false);}
            root.SizeChanged+=delegate{FitCharacterActions(root);};root.FontChanged+=delegate{FitCharacterActions(root);};FitCharacterActions(root);
        }
        static readonly FieldInfo SubItemOwner=Array.Find(typeof(ListViewItem.ListViewSubItem).GetFields(BindingFlags.Instance|BindingFlags.NonPublic),delegate(FieldInfo field){return field.FieldType==typeof(ListViewItem);});
        static Dictionary<string,string> Load(string file)
        {
            var result=new Dictionary<string,string>(StringComparer.Ordinal);
            string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,file);
            if(!File.Exists(path))return result;
            foreach(string line in File.ReadAllLines(path,Encoding.UTF8))
            {
                var pair=line.Split('\t');if(pair.Length!=2)continue;
                try {result[Encoding.UTF8.GetString(Convert.FromBase64String(pair[0]))]=Encoding.UTF8.GetString(Convert.FromBase64String(pair[1]));}catch(FormatException) { }
            }
            return result;
        }
        static Regex BuildFragmentPattern()
        {
            if(Fragments.Count==0)return null;var keys=new List<string>(Fragments.Keys);keys.Sort(delegate(string left,string right){return right.Length.CompareTo(left.Length);});
            for(int i=0;i<keys.Count;i++)keys[i]=Regex.Escape(keys[i]);
            return new Regex(@"(?<![\p{L}\p{N}_])(?:"+String.Join("|",keys.ToArray())+@")(?![\p{L}\p{N}_])",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100));
        }
        static string TranslateFragments(string source)
        {
            if(FragmentPattern==null)return source;var pieces=ProtectedFragments.Split(source);
            try{for(int i=0;i<pieces.Length;i+=2)pieces[i]=FragmentPattern.Replace(pieces[i],delegate(Match match){return Fragments[match.Value];});}
            catch(RegexMatchTimeoutException){return source;}return String.Join("",pieces);
        }
        public static int IndexOfMapNote(string source,string query,int start,StringComparison comparison)
        {
            int index=source.IndexOf(query,start,comparison);
            return index>=0?index:Translate(source).IndexOf(query,start,comparison);
        }
        public static bool ContainsMapTitle(string source,string loweredQuery)
        {
            return source.ToLower().Contains(loweredQuery)||Translate(source).ToLower().Contains(loweredQuery);
        }
        public static string Translate(string source)
        {
            if(source==null)return null;
            if(Regex.IsMatch(source,@"^(?:[A-Za-z]:[\\/]|%[A-Za-z_]+%[\\/]|\^|\(\?[imsx-]+\))")||source.Contains("$|"))return source;
            string result;if(Texts.TryGetValue(source,out result))return result==source?TranslateFragments(result):result;
            if(Fragments.TryGetValue(source,out result))return result;
            lock(Rendered)if(Rendered.TryGetValue(source,out result))return result;
            foreach(var template in Templates)
            {
                if(source.IndexOf(template.Fragment,StringComparison.Ordinal)<0)continue;
                try
                {
                    var match=template.Pattern.Match(source);if(!match.Success)continue;
                    result=Arguments.Replace(template.German,delegate(Match token){string value=match.Groups["v"+token.Groups["id"].Value].Value;string translated;return Fragments.TryGetValue(value,out translated)||Texts.TryGetValue(value,out translated)?translated:TranslateFragments(value);});
                    lock(Rendered){if(Rendered.Count>8192)Rendered.Clear();Rendered[source]=result;}return result;
                }catch(RegexMatchTimeoutException){ }
            }
            if(source.IndexOf('\n')>=0)
            {
                var lines=source.Replace("\r\n","\n").Split('\n');
                for(int i=0;i<lines.Length;i++)lines[i]=Translate(lines[i]);
                result=String.Join(source.Contains("\r\n")?"\r\n":"\n",lines);
                lock(Rendered){if(Rendered.Count>8192)Rendered.Clear();Rendered[source]=result;}return result;
            }
            result=TranslateFragments(source);lock(Rendered){if(Rendered.Count>8192)Rendered.Clear();Rendered[source]=result;}
            return result;
        }
        static List<Template> BuildTemplates()
        {
            var result=new List<Template>();
            foreach(var pair in Texts)
            {
                var matches=Arguments.Matches(pair.Key);if(matches.Count==0||matches.Count>20)continue;
                var pattern=new StringBuilder("^\\A");var used=new HashSet<string>();int offset=0,literalLength=0;string fragment="";
                foreach(Match token in matches)
                {
                    string literal=pair.Key.Substring(offset,token.Index-offset).Replace("{{","{").Replace("}}","}");
                    literalLength+=literal.Length;if(literal.Length>fragment.Length)fragment=literal;
                    pattern.Append(Regex.Escape(literal));string id=token.Groups["id"].Value;
                    pattern.Append(used.Add(id)?"(?<v"+id+">.*?)":"\\k<v"+id+">");offset=token.Index+token.Length;
                }
                string tail=pair.Key.Substring(offset).Replace("{{","{").Replace("}}","}");literalLength+=tail.Length;if(tail.Length>fragment.Length)fragment=tail;
                if(fragment.Trim().Length<4)continue;
                pattern.Append(Regex.Escape(tail));pattern.Append("\\z");
                result.Add(new Template{Pattern=new Regex(pattern.ToString(),RegexOptions.Singleline|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(20)),German=pair.Value,Fragment=fragment,LiteralLength=literalLength,ArgumentCount=matches.Count});
            }
            // Prefer actual context, not regex bookkeeping: a generic expression
            // with more capture groups must not hide a reviewed specific action.
            result.Sort(delegate(Template left,Template right){int order=right.LiteralLength.CompareTo(left.LiteralLength);if(order!=0)return order;order=left.ArgumentCount.CompareTo(right.ArgumentCount);return order!=0?order:StringComparer.Ordinal.Compare(left.Pattern.ToString(),right.Pattern.ToString());});return result;
        }
        public static string[] TranslateArray(string[] source)
        {
            if(source==null)return null;var result=new string[source.Length];
            for(int i=0;i<source.Length;i++)result[i]=Translate(source[i]);return result;
        }
        static void Set(object target,string property,string original)
        {
            var info=target.GetType().GetProperty(property,BindingFlags.Public|BindingFlags.Instance);
            var control=target as Control;
            bool name=control!=null&&(control.Name=="tbName"||control.Name=="tbCharName"||control.Name=="tbCharacterName"||control.Name=="labelName"||control is TabPage&&control.Name.StartsWith("tpChar",StringComparison.Ordinal));
            var item=target as ListViewItem;
            if(item!=null&&item.ListView!=null&&item.ListView.Name=="lvCharacters")name=true;
            var subitem=target as ListViewItem.ListViewSubItem;
            var owner=subitem!=null&&SubItemOwner!=null?SubItemOwner.GetValue(subitem) as ListViewItem:null;
            if(owner!=null&&owner.ListView!=null)
            {int column=owner.SubItems.IndexOf(subitem);if(owner.ListView.Name=="lvCharacters"&&column==0||owner.ListView.Name=="lvQuickRef"&&column==1)name=true;}
            string translated=name?original:Translate(original);
            if(control!=null&&!name){
                string heading=null;switch(control.Name){case "labelHPHeader":heading="TP";break;case "labelSPHeader":heading="ZP";break;case "labelACHeader":heading="RK";break;case "labelExpHeader":heading="EP";break;case "labelMightHeader":heading="STÄ";break;case "labelEnduranceHeader":heading="AUS";break;case "labelSpeedHeader":heading="GES";break;case "labelAccuracyHeader":heading="GEN";break;case "labelLuckHeader":heading="GLÜ";break;}
                if(heading!=null)translated=heading;
                if(control.Name=="labelLevel"&&original!=null&&original.StartsWith("Level ",StringComparison.Ordinal))translated="Stufe "+Translate(original.Substring(6));
            }
            var values=Displays.GetOrCreateValue(target);values[property]=new Display {Original=original,Translated=translated};
            info.SetValue(target,translated,null);
        }
        static string Get(object target,string property)
        {
            var info=target.GetType().GetProperty(property,BindingFlags.Public|BindingFlags.Instance);
            string current=(string)info.GetValue(target,null);
            Dictionary<string,Display> values;Display display;
            if(Displays.TryGetValue(target,out values)&&values.TryGetValue(property,out display)&&current==display.Translated)return display.Original;
            var combo=target as ComboBox;
            if(property=="Text"&&combo!=null&&combo.DropDownStyle==ComboBoxStyle.DropDownList&&combo.SelectedItem!=null)return combo.SelectedItem.ToString();
            return current;
        }
        public static void SetText(object target,string text){Set(target,"Text",text);}
        public static string GetText(object target){return Get(target,"Text");}
        public static void SetHeaderText(object target,string text){Set(target,"HeaderText",text);}
        public static string GetHeaderText(object target){return Get(target,"HeaderText");}
        public static void SetToolTipText(object target,string text){Set(target,"ToolTipText",text);}
        static object SpellDisplayMember(object target,string name){if(target==null)return null;var type=target.GetType();var field=type.GetField(name,BindingFlags.Public|BindingFlags.Instance);if(field!=null)return field.GetValue(target);var property=type.GetProperty(name,BindingFlags.Public|BindingFlags.Instance);return property==null?null:property.GetValue(target,null);}
        static string WrapSpellDisplayText(string text){
            var result=new StringBuilder();int length=0;foreach(string word in text.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries)){if(length>0&&length+1+word.Length>80){result.Append("\r\n");length=0;}if(length>0){result.Append(' ');length++;}result.Append(word);length+=word.Length;}return result.ToString();
        }
        public static void SetSpellToolTipText(object target,string original){
            var item=target as ListViewItem;var spell=item==null?null:SpellDisplayMember(item.Tag,"Spell");var description=SpellDisplayMember(spell,"Description") as string;
            // A dedicated display sink translates the canonical paragraph once,
            // then wraps it. Translating wrapped German again would turn the
            // German word Wand into the English item type Zauberrute.
            if(description==null||!Texts.ContainsKey(description)){Set(target,"ToolTipText",original);return;}
            string translated=WrapSpellDisplayText(Translate(description));var learned=SpellDisplayMember(spell,"Learned") as string;if(!String.IsNullOrWhiteSpace(learned))translated=WrapSpellDisplayText(Translate("Learned: "+learned))+"\r\n"+translated;
            var values=Displays.GetOrCreateValue(target);values["ToolTipText"]=new Display{Original=original,Translated=translated};target.GetType().GetProperty("ToolTipText").SetValue(target,translated,null);
        }
        public static string GetToolTipText(object target){return Get(target,"ToolTipText");}
        public static void SetCaption(object target,string text){Set(target,"Caption",text);}
        public static string GetCaption(object target){return Get(target,"Caption");}
        sealed class ScriptFilterLayout {public bool Busy,Bound;public ToolTip Tip;}
        static readonly ConditionalWeakTable<Form,ScriptFilterLayout> ScriptFilterLayouts=new ConditionalWeakTable<Form,ScriptFilterLayout>();
        static void FitScriptFilters(Form form){
            var lists=form.Controls.Find("lvScripts",true);if(lists.Length!=1)return;var list=lists[0];var parent=list.Parent;if(parent==null)return;var state=ScriptFilterLayouts.GetValue(form,delegate(Form f){var item=new ScriptFilterLayout{Tip=new ToolTip{ShowAlways=true}};f.Disposed+=delegate{item.Tip.Dispose();};return item;});if(state.Busy)return;state.Busy=true;
            try{if(!state.Bound){state.Bound=true;parent.SizeChanged+=delegate{FitScriptFilters(form);};}
                var labels=form.Controls.Find("label1",true);if(labels.Length!=1)return;var label=labels[0];label.Text="Ausblenden:";label.AutoSize=false;
                int gap=8,rowHeight=Math.Max(23,TextRenderer.MeasureText("Ag",form.Font).Height+7),available=Math.Max(100,parent.ClientSize.Width-8),x=TextRenderer.MeasureText(label.Text,label.Font).Width+8,row=0;var boxes=new List<Control>();var points=new List<Point>();var widths=new List<int>();
                foreach(string name in new[]{"cbHideOffMapScripts","cbHideEmptyScripts","cbHideInlineSubscripts","cbHideEmptyLines","cbHideUnreachable","cbHideAddresses"}){var found=form.Controls.Find(name,true);if(found.Length!=1)continue;var box=found[0] as CheckBox;if(box==null)continue;if(name=="cbHideOffMapScripts")box.Text="Außerhalb der Karte";if(name=="cbHideInlineSubscripts"){box.Text="Unterskript-Auflösung";state.Tip.SetToolTip(box,"Ausgewählt: Unterskript-Aufrufe anzeigen, ohne die aufgerufenen Zeilen einzubetten.");}else state.Tip.SetToolTip(box,box.Text);
                    box.AutoSize=true;int width=Math.Min(available,Math.Max(box.PreferredSize.Width,TextRenderer.MeasureText(box.Text,box.Font).Width+25)+12);if(x+width>available&&x>0){row++;x=0;}boxes.Add(box);points.Add(new Point(x,row*rowHeight));widths.Add(width);x+=width+gap;
                }
                int top=Math.Max(0,parent.ClientSize.Height-(row+1)*rowHeight-4);label.Anchor=AnchorStyles.Left|AnchorStyles.Top;label.SetBounds(2,top+3,TextRenderer.MeasureText(label.Text,label.Font).Width+6,rowHeight-3);
                for(int i=0;i<boxes.Count;i++){var box=(CheckBox)boxes[i];box.AutoSize=false;box.AutoEllipsis=true;box.Anchor=AnchorStyles.Left|AnchorStyles.Top;box.SetBounds(points[i].X+2,top+points[i].Y,widths[i],rowHeight);}
                list.SetBounds(list.Left,list.Top,Math.Max(20,parent.ClientSize.Width-list.Left),Math.Max(35,top-list.Top-4));
            }finally{state.Busy=false;}
        }
        static void FitScriptColumns(Form form)
        {
            FitScriptFilters(form);
            foreach(string name in new[]{"lvScripts","lvSelectedScript"})
            {
                var controls=form.Controls.Find(name,true);if(controls.Length!=1)continue;
                var list=controls[0] as ListView;if(list==null||list.Columns.Count==0)continue;
                int remaining=list.ClientSize.Width-SystemInformation.VerticalScrollBarWidth-4;
                for(int i=0;i<list.Columns.Count-1;i++)
                {
                    var column=list.Columns[i];if(column.Width==0)continue;
                    int minimum=TextRenderer.MeasureText(column.Text,list.Font,Size.Empty,TextFormatFlags.SingleLine|TextFormatFlags.NoPadding).Width+20;
                    column.Width=Math.Max(column.Width,minimum);remaining-=column.Width;
                }
                var last=list.Columns[list.Columns.Count-1];
                int header=TextRenderer.MeasureText(last.Text,list.Font).Width+16;
                last.Width=Math.Max(header,remaining);
                list.ShowItemToolTips=true;
            }
        }
        static void FitEncounterColumn(ListView list,ColumnHeader column)
        {
            var original=GetText(column);
            if(column.Width<=0||(original!="Spd"&&original!="Acc"))return;
            int minimum=TextRenderer.MeasureText(column.Text,list.Font,Size.Empty,TextFormatFlags.NoPadding).Width+10;
            if(column.Width<minimum)column.Width=minimum;
        }
        internal static bool IsGerman
        {
            get { return System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de"; }
        }

        internal static string DisplayText(string source)
        {
            return IsGerman ? Translate(source) : source;
        }

        internal static void LocalizeControlTree(Control root)
        {
            if (!IsGerman)
                return;

            LocalizeControl(root);
        }

        private static void LocalizeControl(Control control)
        {
            if (!(control is TextBoxBase))
                LocalizeObject(control);
            var strip = control as ToolStrip;
            if (strip != null)
                LocalizeItems(strip.Items);
            if (control.ContextMenuStrip != null)
                LocalizeItems(control.ContextMenuStrip.Items);
            var list = control as ListView;
            if (list != null)
                foreach (ColumnHeader column in list.Columns)
                    SetText(column, column.Text);
            foreach (Control child in control.Controls)
                LocalizeControl(child);
        }

        private static void LocalizeItems(ToolStripItemCollection items)
        {
            foreach (ToolStripItem item in items)
            {
                LocalizeObject(item);
                var parent = item as ToolStripDropDownItem;
                if (parent != null && parent.HasDropDownItems)
                    LocalizeItems(parent.DropDownItems);
            }
        }

        public static void LocalizeObject(object target)
        {
            if(target==null)return;
            PrepareCharacterActions(target as Control);
            var form=target as Form;object layout;
            if(form!=null&&form.GetType().FullName=="WhereAreWe.OptionsForm"&&!Layouts.TryGetValue(form,out layout))
            {Layouts.Add(form,new object());form.Scale(new SizeF(1.6f,1f));}
            if(form!=null&&form.GetType().FullName=="WhereAreWe.MM345MonsterEditForm"&&!Layouts.TryGetValue(form,out layout))
            {Layouts.Add(form,new object());form.Scale(new SizeF(1.5f,1f));}
            if(form!=null&&form.GetType().FullName=="WhereAreWe.EncounterForm"&&!Layouts.TryGetValue(form,out layout))
            {
                Layouts.Add(form,new object());
                var lists=form.Controls.Find("lvMonsters",true);
                if(lists.Length==1&&lists[0] is ListView)
                {
                    var list=(ListView)lists[0];
                    foreach(ColumnHeader column in list.Columns)FitEncounterColumn(list,column);
                    list.ColumnWidthChanged+=delegate(object sender,ColumnWidthChangedEventArgs args){
                        if(args.ColumnIndex>=0&&args.ColumnIndex<list.Columns.Count)FitEncounterColumn(list,list.Columns[args.ColumnIndex]);
                    };
                }
            }
            if(form!=null&&form.GetType().FullName=="WhereAreWe.ScriptsForm"&&!Layouts.TryGetValue(form,out layout))
            {
                Layouts.Add(form,new object());
                form.Shown+=delegate{FitScriptColumns(form);};
                form.Resize+=delegate{FitScriptColumns(form);};
                form.FontChanged+=delegate{FitScriptColumns(form);};
            }
            var property=target.GetType().GetProperty("Text");
            if(property!=null&&property.PropertyType==typeof(string)&&property.CanRead&&property.CanWrite)Set(target,"Text",Get(target,"Text"));
            var item=target as ListViewItem;
            if(item!=null){for(int i=0;i<item.SubItems.Count;i++)Set(item.SubItems[i],"Text",i==0?Get(item,"Text"):Get(item.SubItems[i],"Text"));if(item.ListView!=null&&(item.ListView.Name=="lvScripts"||item.ListView.Name=="lvSelectedScript")){item.ListView.ShowItemToolTips=true;item.ToolTipText=item.SubItems[item.SubItems.Count-1].Text;}}
            var stripCombo=target as ToolStripComboBox;
            var combo=stripCombo==null?target as ComboBox:stripCombo.ComboBox;
            object unused;
            if(combo!=null&&!Combos.TryGetValue(combo,out unused))
            {
                Combos.Add(combo,new object());combo.FormattingEnabled=true;
                combo.Format+=delegate(object sender,ListControlConvertEventArgs e){if(e.Value!=null)e.Value=Translate(e.Value.ToString());};
            }
        }
        public static void DrawString(Graphics g,string text,Font font,Brush brush,float x,float y){g.DrawString(Translate(text),font,brush,x,y);}
        public static void DrawString(Graphics g,string text,Font font,Brush brush,float x,float y,StringFormat format){g.DrawString(Translate(text),font,brush,x,y,format);}
        public static void DrawString(Graphics g,string text,Font font,Brush brush,PointF point){g.DrawString(Translate(text),font,brush,point);}
        public static void DrawString(Graphics g,string text,Font font,Brush brush,PointF point,StringFormat format){g.DrawString(Translate(text),font,brush,point,format);}
        public static void DrawString(Graphics g,string text,Font font,Brush brush,RectangleF rect){g.DrawString(Translate(text),font,brush,rect);}
        public static void DrawString(Graphics g,string text,Font font,Brush brush,RectangleF rect,StringFormat format){g.DrawString(Translate(text),font,brush,rect,format);}
    }
}
