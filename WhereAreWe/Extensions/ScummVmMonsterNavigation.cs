using System;using System.Windows.Forms;using WhereAreWe;
namespace WhereAreWe.Extended {public static partial class ScummVmBridge {
 static void BindNativeMonsterOrigin(NativeMonster monster,CombatSnapshot snapshot,int index)
 {
     monster.NativeOrigin=snapshot.PartyState;
     monster.NativeOriginArray=snapshot.MonsterArray;
     monster.NativeOriginCount=snapshot.MonsterCount;
     monster.NativeOriginIndex=index;
     monster.NativeOriginRow=NativeTypeSlot(snapshot,index);
 }
 static bool NativeMonsterOriginMatches(MM45Monster monster,State state,long array,int count){var native=monster as NativeMonster;return native==null||native.NativeOrigin!=null&&SameReadContext(native.NativeOrigin,state,false)&&native.NativeOriginArray==array&&native.NativeOriginCount==count&&native.NativeOriginIndex==monster.EncounterIndex;}
 static bool NativeMonsterSlotMatches(MM45Monster monster,CombatSnapshot snapshot)
 {
     if(!NativeMonsterOriginMatches(monster,snapshot.PartyState,snapshot.MonsterArray,snapshot.MonsterCount))return false;
     var native=monster as NativeMonster;
     if(native==null)return true;
     var current=NativeTypeSlot(snapshot,monster.EncounterIndex);
     return native.NativeOriginRow!=null&&current!=null&&MonsterIdentityMatches(native.NativeOriginRow,0,current,0);
 }
 static bool NativeMonsterSearchMatch(MM45Monster monster,string query){return monster!=null&&(String.IsNullOrWhiteSpace(query)||monster.Index.ToString()==query.Trim()||monster.Name!=null&&monster.Name.IndexOf(query.Trim(),StringComparison.InvariantCultureIgnoreCase)>=0);}
 static MM45Monster NativeMonsterSearchChoice(object[] choices,int current,string query,bool forward,bool first){
  if(choices==null)return null;MM45Monster selected=null,wrapped=null;
  foreach(var item in choices){var choice=item as MM45Monster;if(choice==null||choice.Index==current||!NativeMonsterSearchMatch(choice,query))continue;
   if(wrapped==null||forward&&choice.Index<wrapped.Index||!forward&&choice.Index>wrapped.Index)wrapped=choice;
   if(first)continue;
   if(forward&&choice.Index>current&&(selected==null||choice.Index<selected.Index)||!forward&&choice.Index<current&&(selected==null||choice.Index>selected.Index))selected=choice;
  }return selected??wrapped;
 }
 public static bool NavigateNativeMonsterType(object value,bool forward){return NativeMonsterSearch(value,forward,false);}
 public static bool HandleNativeMonsterSearch(object value){return NativeMonsterSearch(value,true,true);}
 static bool NativeMonsterSearch(object value,bool forward,bool first){
  var form=value as MM345MonsterEditForm;if(form==null||!IsNativeMonsterEditor(form))return false;
  var updating=form.GetType().GetField("m_bUpdatingUI",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);if(updating!=null&&(bool)updating.GetValue(form))return false;
  var source=form.GetMonsterInfo() as MM45Monster;var hacker=NativeMonsterEditorHacker(form);if(source==null||hacker==null)return false;
  var query=MonsterEditorControl(form,"tbSearch").Text;if(first&&NativeMonsterSearchMatch(source,query))return false;
  var selected=NativeMonsterSearchChoice(NativeMonsterTypeChoices(hacker,source),source.Index,query,forward,first);if(selected==null)return false;var draft=PrepareNativeMonsterType(hacker,source,selected.Index) as MM345Monster;if(draft==null)return false;form.SetMonsterInfo(draft);return true;
 }

 static NativeMonster NativeDefaultsModel(NativeMonster source,byte[] packed){
  if(source==null||packed==null||packed.Length!=60)return null;
  var result=new NativeMonster(source.Index,(byte[])packed.Clone(),source.Side){German=source.German,NativeStatus=source.NativeStatus,RequestedNativeStatus=source.RequestedNativeStatus,NativeOrigin=source.NativeOrigin,NativeOriginArray=source.NativeOriginArray,NativeOriginCount=source.NativeOriginCount,NativeOriginIndex=source.NativeOriginIndex,NativeOriginRow=source.NativeOriginRow,EncounterIndex=source.EncounterIndex,Position=source.Position,CurrentHP=source.CurrentHP,Active=source.Active,Killed=source.Killed,Melee=source.Melee,NPC=source.NPC,MM345Condition=source.MM345Condition};
  if(result.German)result.Name=DecodeNativeGermanText(result.Name);CopyNativeMonsterTypeDraft(source,result);return result;
 }
 public static object PrepareNativeMonsterDefaults(object hacker,object value){
  var source=value as NativeMonster;if(source==null||!IsScumm(hacker)||!WritesEnabled())return null;
  var snapshot=ReadCombat(hacker);if(!NativeTypeContext(hacker,snapshot)||!NativeMonsterSlotMatches(source,snapshot))return null;
  NativeMonsterTypeDraft draft;if(MonsterTypeDrafts.TryGetValue(source,out draft)&&(!NativeMonsterDraftMatches(hacker,source,draft)||!SameNativeTypeSlot(draft.Original,NativeTypeSlot(snapshot,source.EncounterIndex))))return null;
  try{string path=ResolveXeenDataDirectory(AppDomain.CurrentDomain.BaseDirectory,MirrorGameLanguage(hacker).GetValueOrDefault());if(path==null)return null;
   // World of Xeen loads both descriptor tables from DARK.CC; the monster
   // side, rather than the surface/map side, selects xeen.mon or dark.mon.
   string archivePath=System.IO.Path.Combine(path,"DARK.CC");var info=new System.IO.FileInfo(archivePath);if(!info.Exists||info.Length<2||info.Length>268435456)return null;
   var bytes=CcEntryBytes(System.IO.File.ReadAllBytes(archivePath),CcResourceId(source.Side==MM45Side.Clouds?"xeen.mon":"dark.mon"),true);
   if(bytes==null||bytes.Length%60!=0||bytes.Length>256*60||source.Index<0||source.Index>=bytes.Length/60)return null;var packed=new byte[60];Buffer.BlockCopy(bytes,source.Index*60,packed,0,60);return NativeDefaultsModel(source,packed);
  }catch(System.IO.IOException){return null;}catch(UnauthorizedAccessException){return null;}catch(ArgumentException){return null;}
 }
 public static void ResetNativeMonsterEditor(object value){
  var form=value as MM345MonsterEditForm;if(form==null)return;var hacker=NativeMonsterEditorHacker(form);var source=form.GetMonsterInfo();
  bool german = GermanUi.IsGerman;
  string title = german ? "Artwerte zurücksetzen" : "Reset monster type stats";
  if(MessageBox.Show(form,german
    ? "Artwerte aus den installierten Spieldaten wiederherstellen? Position, aktuelle TP und Zustand bleiben erhalten. Erst OK im Gegnereditor übernimmt die Änderung."
    : "Restore the monster type stats from the installed game data? Position, current HP, and status are preserved. Select OK in the monster editor to apply the changes.",
    title,MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK)return;
  var reset=PrepareNativeMonsterDefaults(hacker,source) as MM345Monster;
  if(reset==null){MessageBox.Show(form,german
    ? "Die passenden Originaldaten sind nicht sicher verfügbar. Es wurden keine Spieldaten geändert."
    : "The matching original game data could not be verified. No game data was changed.",
    title,MessageBoxButtons.OK,MessageBoxIcon.Information);return;}form.SetMonsterInfo(reset);
 }
 static void NativeMonsterEditorSummary(MM345MonsterEditForm form,NativeMonster monster){
  MonsterEditorOriginal original;if(!MonsterEditorOriginals.TryGetValue(form,out original)||original.SummaryLayoutBusy)return;original.SummaryLayoutBusy=true;try{
  var combo=MonsterEditorControl(form,"comboIndex");var label=form.Controls["labelNativeTypeSummary"] as Label;if(label==null){label=new Label{Name="labelNativeTypeSummary",AutoEllipsis=true,BorderStyle=BorderStyle.Fixed3D};form.Controls.Add(label);}label.Bounds=combo.Bounds;label.Anchor=combo.Anchor;label.Text=monster.Index+": "+monster.Name+(GermanUi.IsGerman ? " – Artwerte für alle Gegner dieser Art" : " – Stats shared by this monster type");label.Visible=true;label.BringToFront();
  var x=MonsterEditorControl(form,"nudLocationX");var y=MonsterEditorControl(form,"nudLocationY");var removed=form.Controls["labelNativeRemovedPosition"] as Label;if(removed==null){removed=new Label{Name="labelNativeRemovedPosition",AutoEllipsis=true,BorderStyle=BorderStyle.Fixed3D};form.Controls.Add(removed);}removed.SetBounds(x.Left,x.Top,y.Right-x.Left,x.Height);removed.Text=ScriptedMonsterReserve(monster.Position)?String.Format(GermanUi.IsGerman ? "Außerhalb der Karte ({0} / {1})" : "Off map ({0} / {1})",monster.Position.X,monster.Position.Y):(GermanUi.IsGerman ? "Entfernt (−128 / −128)" : "Removed (−128 / −128)");removed.Visible=((CheckBox)MonsterEditorControl(form,"cbKilled")).Checked&&RemovedMonsterPosition(monster.Position);if(removed.Visible)removed.BringToFront();
  }finally{original.SummaryLayoutBusy=false;}
 }
}}
