using System;using System.Collections.Generic;using System.Drawing;using System.Reflection;using System.Runtime.CompilerServices;using System.Windows.Forms;using WhereAreWe;
namespace WhereAreWe.Extended {public static partial class ScummVmBridge {
 sealed class NativeMonsterTypeDraft {public object Hacker;public CombatSnapshot Snapshot;public byte[] Original,Donor,Descriptor,PreviewBytes;public int DonorIndex,SourceIndex;public MM45Side Side;public bool Consumed;public NativeCachedMonsterType Cached;}
 sealed class NativeMonsterCandidate {public MM45Monster Model;public byte[] Row;public int DonorIndex;public NativeCachedMonsterType Cached;}
 static List<NativeMonsterCandidate> NativeMonsterCandidates(CombatSnapshot snapshot){
  var result=new List<NativeMonsterCandidate>();var seen=new HashSet<int>();var cached=ReadNativeMonsterCache(snapshot);
  if(cached!=null){foreach(var entry in cached)if(seen.Add(entry.Type))result.Add(new NativeMonsterCandidate{Model=entry.Model,Row=entry.Row,DonorIndex=-1,Cached=entry});}
  else{var monsters=ConvertNativeMonsters(snapshot);if(monsters==null)return result;foreach(var pair in monsters.Monsters){var model=pair.Value as MM45Monster;var row=NativeTypeSlot(snapshot,pair.Key);if(model!=null&&seen.Add(model.Index)&&ValidNativeTypeResources(row))result.Add(new NativeMonsterCandidate{Model=model,Row=row,DonorIndex=pair.Key});}}
  result.Sort(delegate(NativeMonsterCandidate a,NativeMonsterCandidate b){return a.Model.Index.CompareTo(b.Model.Index);});return result;
 }
 static readonly ConditionalWeakTable<MM45Monster,NativeMonsterTypeDraft> MonsterTypeDrafts=new ConditionalWeakTable<MM45Monster,NativeMonsterTypeDraft>();
 static void CopyNativeMonsterTypeDraft(MM45Monster source,MM45Monster copy){NativeMonsterTypeDraft draft;if(MonsterTypeDrafts.TryGetValue(source,out draft))MonsterTypeDrafts.Add(copy,draft);}
 // Keep spent tokens on their objects and clones: otherwise a consumed draft
 // could re-enter the ordinary same-type editor path as an untracked object.
 static bool NativeMonsterDraftMatches(object hacker,MM45Monster monster,NativeMonsterTypeDraft draft){return !draft.Consumed&&ReferenceEquals(draft.Hacker,hacker)&&monster.EncounterIndex==draft.SourceIndex&&monster.Side==draft.Side;}
 static bool NativeMonsterDraftAllowed(object hacker,MM45Monster monster,int currentType){NativeMonsterTypeDraft draft;return !MonsterTypeDrafts.TryGetValue(monster,out draft)||(monster.Index!=currentType&&NativeMonsterDraftMatches(hacker,monster,draft));}
 static bool RemovedNativeTypeSlot(byte[] row){if(row==null||row.Length!=72)return false;int x=BitConverter.ToInt16(row,0),y=BitConverter.ToInt16(row,2),hp=I(row,32);return x==y&&(x==-128||x==128)&&hp>=0&&hp<=65535&&row[16]==0;}
 static bool ValidNativeTypeResources(byte[] row){if(row==null||row.Length!=72||I(row,8)<0||I(row,8)>15||I(row,12)<0||I(row,12)>255)return false;foreach(int at in new[]{48,56,64}){long pointer=BitConverter.ToInt64(row,at);if(pointer<=0||pointer%8!=0)return false;}return true;}
 static byte[] NativeTypeRow(byte[] source,byte[] donor,int effect){
  if(!RemovedNativeTypeSlot(source)||!ValidNativeTypeResources(donor)||effect<0||effect>255)return null;
  var row=(byte[])source.Clone();Buffer.BlockCopy(donor,8,row,8,8);Buffer.BlockCopy(donor,48,row,48,24);
  foreach(int offset in new[]{4,24,28,44})Buffer.BlockCopy(new byte[4],0,row,offset,4);
  foreach(int offset in new[]{36,40})Buffer.BlockCopy(BitConverter.GetBytes(effect),0,row,offset,4);return row;
 }
 static byte[] NativeTypeSlot(CombatSnapshot snapshot,int index){if(snapshot==null||index<0||index>=snapshot.MonsterCount)return null;var row=new byte[72];Buffer.BlockCopy(snapshot.MonsterData,index*72,row,0,72);return row;}
 static bool SameNativeTypeSlot(byte[] first,byte[] last){if(first==null||last==null||first.Length!=72||last.Length!=72)return false;for(int i=0;i<72;i++)if(!(i>=4&&i<8)&&!(i>=24&&i<28)&&first[i]!=last[i])return false;return true;}
 static bool NativeTypeContext(object hacker,CombatSnapshot snapshot){
  var ui=ReadNativeUiSelection(hacker);if(snapshot==null||snapshot.Mode!=1||snapshot.GameMode!=0||!NativeRefreshUiReady(ui,false)||!NativeRefreshWindows(hacker,false))return false;
  foreach(int attacker in snapshot.Attackers)if(attacker!=-1)return false;return true;
 }
 static MM45Monster CurrentNativeTypeSource(object hacker,object value,out CombatSnapshot snapshot){
  snapshot=ReadCombat(hacker);var source=value as NativeMonster;if(source==null||!NativeTypeContext(hacker,snapshot)||source.Side!=(MM45Side)snapshot.MonsterSide)return null;
  var row=NativeTypeSlot(snapshot,source.EncounterIndex);if(!RemovedNativeTypeSlot(row)||!NativeMonsterSlotMatches(source,snapshot))return null;
  NativeMonsterTypeDraft preview;if(MonsterTypeDrafts.TryGetValue(source,out preview)){if(!NativeMonsterDraftMatches(hacker,source,preview)||!SameReadContext(preview.Snapshot.PartyState,snapshot.PartyState,true)||!SameNativeTypeSlot(preview.Original,row))return null;}else if(I(row,12)!=source.Index)return null;
  var current=ConvertNativeMonsters(snapshot);return current==null?null:current.Monsters[source.EncounterIndex] as MM45Monster;
 }
 public static object[] NativeMonsterTypeChoices(object hacker,object value){
  if(!IsScumm(hacker)||!WritesEnabled())return new object[0];CombatSnapshot snapshot;var source=CurrentNativeTypeSource(hacker,value,out snapshot);if(source==null)return new object[0];
  var choices=new List<object>();var preview=value as MM45Monster;foreach(var candidate in NativeMonsterCandidates(snapshot))if(candidate.Model.Index!=(preview==null?source.Index:preview.Index))choices.Add(candidate.Model.Clone());
  return choices.ToArray();
 }
 public static object PrepareNativeMonsterType(object hacker,object value,int type){
  if(!IsScumm(hacker)||!WritesEnabled())return null;CombatSnapshot snapshot;var current=CurrentNativeTypeSource(hacker,value,out snapshot);var source=value as MM45Monster;
  if(current==null||source==null||source.Position!=current.Position||source.CurrentHP!=current.CurrentHP)return null;
  NativeMonsterTypeDraft previous;bool replacing=MonsterTypeDrafts.TryGetValue(source,out previous);
  if(replacing&&previous.PreviewBytes==null||!SameBytes(source.GetBytes(),replacing?previous.PreviewBytes:current.GetBytes()))return null;
  if(type==current.Index){if(!replacing)return null;var restored=(NativeMonster)current.Clone();restored.RequestedNativeStatus=((NativeMonster)source).RequestedNativeStatus;previous.Consumed=true;return restored;}
  foreach(var candidate in NativeMonsterCandidates(snapshot)){var donor=candidate.Model;if(donor.Index!=type)continue;var donorRow=candidate.Row;if(!ValidNativeTypeResources(donorRow))continue;
   string ignored;var descriptor=NativeMonsterDescriptor(snapshot.PartyState,BitConverter.ToInt64(donorRow,64),out ignored);if(descriptor==null)return null;
   var draft=donor.Clone() as MM45Monster;if(draft==null)return null;draft.EncounterIndex=current.EncounterIndex;draft.Position=current.Position;draft.CurrentHP=current.CurrentHP;draft.Active=current.Active;draft.Killed=current.Killed;draft.Melee=current.Melee;draft.NPC=current.NPC;draft.MM345Condition=current.MM345Condition;
   var nativeDraft=draft as NativeMonster;var nativeCurrent=current as NativeMonster;var nativeSource=source as NativeMonster;if(nativeDraft!=null&&nativeCurrent!=null){nativeDraft.NativeStatus=nativeCurrent.NativeStatus;nativeDraft.RequestedNativeStatus=nativeSource==null?null:nativeSource.RequestedNativeStatus;BindNativeMonsterOrigin(nativeDraft,snapshot,current.EncounterIndex);}
   MonsterTypeDrafts.Add(draft,new NativeMonsterTypeDraft{Hacker=hacker,Snapshot=snapshot,Original=NativeTypeSlot(snapshot,current.EncounterIndex),Donor=donorRow,Descriptor=descriptor,PreviewBytes=draft.GetBytes(),DonorIndex=candidate.DonorIndex,Cached=candidate.Cached,SourceIndex=current.EncounterIndex,Side=current.Side});if(replacing)previous.Consumed=true;return draft;
  }return null;
 }
 static bool NativePlacementFree(CombatSnapshot snapshot,Point position)
 {
  if(position.X==snapshot.PartyState.X&&position.Y==snapshot.PartyState.Y)return false;
  for(int index=0;index<snapshot.MonsterCount;index++)
  {
   int start=index*72;
   if(I(snapshot.MonsterData,start+32)>0&&BitConverter.ToInt16(snapshot.MonsterData,start)==position.X&&
      BitConverter.ToInt16(snapshot.MonsterData,start+2)==position.Y)return false;
  }
  return true;
 }
 static string NativePlacementError(CombatSnapshot snapshot,MM345Monster monster)
 {
  if(monster.CurrentHP<1||monster.CurrentHP>65535)return "Zum Aufstellen muss der Gegner mindestens 1 TP haben.";
  var grid=ReadMapGrid(snapshot.PartyState);
  if(grid==null)return "Die Kartengrenzen konnten nicht gelesen werden.";
  var position=monster.Position;
  if(position.X<0||position.Y<0||position.X>=grid.Size.Width||position.Y>=grid.Size.Height)
   return "Wähle ein Feld innerhalb der aktuellen Karte.";
  if(!NativePlacementFree(snapshot,position))return "Auf diesem Feld steht bereits die Gruppe oder ein Gegner.";
  return null;
 }
 public static bool BlockInvalidNativeMonsterPlacement(object value)
 {
  var form=value as MM345MonsterEditForm;
  if(form==null)return false;
  var warning=form.Controls["labelNativePlacementWarning"] as Label;
  var source=form.GetMonsterInfo() as MM45Monster;
  NativeMonsterTypeDraft draft;
  if(source==null||!MonsterTypeDrafts.TryGetValue(source,out draft))
  {
   if(warning!=null)warning.Visible=false;
   return false;
  }
  var proposed=form.GetMonsterFromUI();
  bool place=!RemovedMonsterPosition(proposed.Position);
  var hacker=NativeMonsterEditorHacker(form);
  var snapshot=hacker==null?null:ReadCombat(hacker);
  string error;
  if(!WritesEnabled())error="Der Schreibzugriff auf den Spielspeicher ist deaktiviert.";
  else if(snapshot==null||!NativeMonsterDraftMatches(hacker,source,draft)||
     !SameReadContext(draft.Snapshot.PartyState,snapshot.PartyState,true)||
     !NativeMonsterSlotMatches(source,snapshot)||!SameNativeTypeSlot(draft.Original,NativeTypeSlot(snapshot,source.EncounterIndex)))
   error="Das Spiel hat sich seit der Artwahl geändert. Öffne den Gegnereditor erneut.";
  else if(!NativeTypeContext(hacker,snapshot))error="Warte, bis die Gruppe wieder frei auf der Karte steht.";
  else if(place)error=NativePlacementError(snapshot,proposed);
  else if(proposed.CurrentHP!=I(draft.Original,32))error="Wenn der Gegner entfernt bleibt, behält er seine bisherigen TP.";
  else error=null;
  if(error==null)
  {
   if(warning!=null)warning.Visible=false;
   return false;
  }
  if(warning==null)
  {
   var ok=MonsterEditorControl(form,"btnOK");
   int margin=ok.Height/2;
   warning=new Label{
    Name="labelNativePlacementWarning",AutoEllipsis=true,
    Anchor=AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right,
    ForeColor=Color.DarkRed
   };
   warning.SetBounds(margin,ok.Top-margin,Math.Max(1,ok.Left-2*margin),ok.Height+margin);
   form.Controls.Add(warning);
  }
  warning.Text=error;
  warning.Visible=true;
  return true;
 }
 static bool SetPreparedNativeMonsterType(object hacker,MM45Monster monster,CombatSnapshot current){
  NativeMonsterTypeDraft draft;if(monster==null||!MonsterTypeDrafts.TryGetValue(monster,out draft)||!NativeMonsterDraftMatches(hacker,monster,draft)||!SameReadContext(draft.Snapshot.PartyState,current.PartyState,true)||!NativeTypeContext(hacker,current)||!SameNativeTypeSlot(draft.Original,NativeTypeSlot(current,monster.EncounterIndex))||!SameMonsterLayout(draft.Snapshot.MonsterData,current.MonsterData,current.MonsterCount))return false;
  var donor=draft.Cached==null?NativeTypeSlot(current,draft.DonorIndex):draft.Cached.Row;if(draft.Cached!=null&&!NativeCachedMonsterStillCurrent(draft.Cached)||!SameMonsterLayout(draft.Donor,donor,1)||I(donor,12)!=monster.Index||monster.Active)return false;
  bool place=!RemovedMonsterPosition(monster.Position);
  if(place)
  {
   if(NativePlacementError(current,monster)!=null)return false;
  }
  else if(monster.CurrentHP!=I(draft.Original,32))return false;
  long descriptor=BitConverter.ToInt64(donor,64);string ignored;var before=NativeMonsterDescriptor(current.PartyState,descriptor,out ignored);if(before==null||!SameBytes(before,draft.Descriptor))return false;
  byte[] after;try{after=monster.GetBytes();}catch{return false;}if(after==null||after.Length!=60||BitConverter.ToUInt32(after,16)>int.MaxValue||after[29]>6||after[30]>22||after[33]>6||after[45]>20)return false;
  if(monster.LoopAnimation==(before[48]!=0))after[48]=before[48];
  var changes=new List<Change>();if(!PlanMonsterString(current.PartyState,descriptor,monster.Name,15,changes,true)||!PlanMonsterString(current.PartyState,descriptor+160,monster.AttackVoc,9,changes))return false;
  if(!ChangesForFields(before,after,MonsterDescriptorFields(descriptor),new bool[60],changes))return false;
  var row=NativeTypeRow(draft.Original,donor,after[49]);if(row==null)return false;
  int condition;if(!NativeMonsterRequestedCondition(I(draft.Original,20),monster,out condition))return false;Buffer.BlockCopy(BitConverter.GetBytes(condition),0,row,20,4);
  // Publish resources while the target is removed, and position only after
  // the complete new row has been checked.
  if(place)Buffer.BlockCopy(BitConverter.GetBytes(monster.CurrentHP),0,row,32,4);
  var body=new byte[68];Buffer.BlockCopy(row,4,body,0,68);
  long address=current.MonsterArray+monster.EncounterIndex*72;
  int bodyStep=changes.Count;
  changes.Add(new Change(address+4,body));
  var replacements=new Dictionary<int,byte[]>{{monster.EncounterIndex,row}};
  if(place)
  {
   var position=new byte[4];
   Buffer.BlockCopy(BitConverter.GetBytes((short)monster.Position.X),0,position,0,2);
   Buffer.BlockCopy(BitConverter.GetBytes((short)monster.Position.Y),0,position,2,2);
   changes.Add(new Change(address,position));
  }
  bool result=CommitWithStepGuard(hacker,current.PartyState,"ChangeRemovedMonsterType-"+monster.EncounterIndex,changes,step=>{
   bool bodyWritten=step>bodyStep;
   var observed=new byte[72];
   if(!CheckMonsterLayout(current,false,bodyWritten?replacements:null)||
      !NativeMonsterOriginMatches(monster,Current(hacker),current.MonsterArray,current.MonsterCount)||
      !NativeTypeContext(hacker,current)||(draft.Cached!=null&&!NativeCachedMonsterStillCurrent(draft.Cached))||
      !Read(current.PartyState.Handle,address,observed)||!SameNativeTypeSlot(bodyWritten?row:draft.Original,observed))return false;
   if(!place||!bodyWritten)return true;
   var live=ReadCombat(hacker);
   return live!=null&&SameReadContext(current.PartyState,live.PartyState,true)&&NativeTypeContext(hacker,live)&&NativePlacementFree(live,monster.Position);
  });
  if(result)draft.Consumed=true;return result;
 }
 sealed class NativeTypeEditor {public bool Native;public string Text;}
 sealed class NativeTypeChoice {public MM45Monster Monster;public override string ToString(){return Monster.Index+": "+Monster.Name;}}
 static readonly ConditionalWeakTable<Form,NativeTypeEditor> NativeTypeEditors=new ConditionalWeakTable<Form,NativeTypeEditor>();
 static object NativeMonsterEditorHacker(Form form){var main=typeof(HackerBasedForm).GetField("m_main",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form) as IMain;return main==null?null:main.Hacker;}
 static void ApplyNativeMonsterTypePicker(MM345MonsterEditForm form,bool native){
  var button=MonsterEditorControl(form,"btnNext") as Button;if(button==null)return;NativeTypeEditor state;
  if(!NativeTypeEditors.TryGetValue(form,out state)){if(!native)return;state=new NativeTypeEditor{Text=button.Text};NativeTypeEditors.Add(form,state);button.Click+=delegate{if(!state.Native)return;var hacker=NativeMonsterEditorHacker(form);var source=form.GetMonsterInfo();var choices=NativeMonsterTypeChoices(hacker,source);if(choices.Length==0)return;
    using(var dialog=new Form{Text="Geladene Gegnerart wählen",ClientSize=new Size(520,338),FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent,MinimizeBox=false,MaximizeBox=false,ShowInTaskbar=false}){
     dialog.Controls.Add(new Label{Text="Nur geladene Arten. Die Platzierung erfolgt im Gegnereditor.\r\nErst OK im Gegnereditor schreibt die Änderung.",AutoSize=false,Location=new Point(12,10),Size=new Size(496,36)});
     dialog.Controls.Add(new Label{Text="Suchen:",AutoSize=true,Location=new Point(12,56)});var query=new TextBox{Name="tbNativeTypeFilter",Location=new Point(80,52),Width=428};dialog.Controls.Add(query);
     var list=new ListBox{Name="listNativeTypes",Location=new Point(12,82),Size=new Size(496,174),HorizontalScrollbar=true};dialog.Controls.Add(list);
     var info=new Label{Name="labelNativeTypeCount",AutoEllipsis=true,Location=new Point(12,264),Size=new Size(496,20)};dialog.Controls.Add(info);
     var previous=new Button{Text="Zurück",Location=new Point(12,298),Size=new Size(80,26)};var next=new Button{Text="Weiter",Location=new Point(100,298),Size=new Size(80,26)};var ok=new Button{Text="Übernehmen",DialogResult=DialogResult.OK,Location=new Point(324,298),Size=new Size(90,26)};var cancel=new Button{Text="Abbrechen",DialogResult=DialogResult.Cancel,Location=new Point(422,298),Size=new Size(86,26)};dialog.Controls.AddRange(new Control[]{previous,next,ok,cancel});dialog.AcceptButton=ok;dialog.CancelButton=cancel;
     System.Action filter=delegate{var selectedBefore=list.SelectedItem as NativeTypeChoice;int id=selectedBefore==null?-1:selectedBefore.Monster.Index;list.BeginUpdate();try{list.Items.Clear();int preserve=-1;foreach(var item in choices){var monster=item as MM45Monster;if(!NativeMonsterSearchMatch(monster,query.Text))continue;if(monster.Index==id)preserve=list.Items.Count;list.Items.Add(new NativeTypeChoice{Monster=monster});}if(list.Items.Count>0)list.SelectedIndex=preserve>=0?preserve:0;ok.Enabled=previous.Enabled=next.Enabled=list.Items.Count>0;info.Text=list.Items.Count==0?"Keine passende geladene Art.":list.Items.Count+" von "+choices.Length+" geladenen Arten";}finally{list.EndUpdate();}};
     query.TextChanged+=delegate{filter();};previous.Click+=delegate{if(list.Items.Count>0)list.SelectedIndex=(list.SelectedIndex-1+list.Items.Count)%list.Items.Count;};next.Click+=delegate{if(list.Items.Count>0)list.SelectedIndex=(list.SelectedIndex+1)%list.Items.Count;};filter();
     if(dialog.ShowDialog(form)!=DialogResult.OK)return;var selected=list.SelectedItem as NativeTypeChoice;var value=selected==null?null:PrepareNativeMonsterType(hacker,source,selected.Monster.Index) as MM345Monster;
     if(value==null){MessageBox.Show(form,"Die Auswahl ist nicht mehr gültig. Es wurden keine Spieldaten geändert.","ScummVM: Gegnerart",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}form.SetMonsterInfo(value);
    }
   };}
  state.Native=native;if(!native){button.Text=state.Text;return;}button.Text="Art…";button.Enabled=NativeMonsterTypeChoices(NativeMonsterEditorHacker(form),form.GetMonsterInfo()).Length>0;MonsterEditorControl(form,"tbSearch").Enabled=button.Enabled;
  ToolTip tip;if(OptionsTips.TryGetValue(form,out tip)){tip.SetToolTip(button,"Gegnerart wählen: nur für bereits entfernte, inaktive Gegner und bereits auf dieser Karte geladene Grafikressourcen. Solange „Getötet“ gewählt ist, bleiben TP und entfernte Position erhalten. Erst OK schreibt die Änderung; Abbrechen verwirft sie. Neue Grafikressourcen werden noch nicht geladen.");tip.SetToolTip(MonsterEditorControl(form,"tbSearch"),"Geladene Gegnerarten nach deutschem Namen oder Nummer suchen. Weiter/Zurück blättert passende Arten. Die Auswahl bleibt bis OK ein Entwurf.");}
 }
}}
