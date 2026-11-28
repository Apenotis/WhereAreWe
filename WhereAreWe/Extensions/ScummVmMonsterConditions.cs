using System;using System.Drawing;using System.Reflection;using System.Runtime.CompilerServices;using System.Windows.Forms;using WhereAreWe;
namespace WhereAreWe.Extended {public static partial class ScummVmBridge {
 sealed class NativeConditionChoice {public int Value;public bool Preserve;public string Text;public override string ToString(){return Text;}}
 sealed class NativeConditionEditor {public Panel Panel;public ComboBox Choices;public NativeMonster Monster;public bool Updating;}
 static readonly ConditionalWeakTable<Form,NativeConditionEditor> NativeConditionEditors=new ConditionalWeakTable<Form,NativeConditionEditor>();
 static bool EditableNativeMonsterStatus(int value){return value==0||value==7||value==12||value==13||value==15;}
 static bool NativeMonsterRequestedCondition(int previous,MM45Monster monster,out int value){
  value=previous;var native=monster as NativeMonster;
  if(native!=null&&native.RequestedNativeStatus.HasValue){value=native.RequestedNativeStatus.Value;return native.NativeStatus==previous&&EditableNativeMonsterStatus(value);}
  // An untouched selector must preserve the fresh engine value even if the
  // monster woke up while the editor was open. Legacy API edits remain explicit.
  if(native!=null){if(monster.MM345Condition==NativeMonsterCondition(native.NativeStatus))return true;if(native.NativeStatus!=previous)return false;}
  return monster!=null&&NativeMonsterConditionValue(previous,monster.MM345Condition,out value);
 }
 static bool NativeMonsterStatusStillCurrent(CombatSnapshot snapshot,int index,int expected){var bytes=new byte[4];return snapshot!=null&&index>=0&&index<snapshot.MonsterCount&&Read(snapshot.PartyState.Handle,snapshot.MonsterArray+index*72+20,bytes)&&I(bytes,0)==expected;}
 static void ApplyNativeMonsterConditionPicker(MM345MonsterEditForm form,bool native){
  NativeConditionEditor editor;
  if(!native){if(NativeConditionEditors.TryGetValue(form,out editor)){editor.Monster=null;editor.Panel.Visible=false;}return;}
  var monster=form.GetMonsterInfo() as NativeMonster;if(monster==null){ApplyNativeMonsterConditionPicker(form,false);return;}
  var group=MonsterEditorControl(form,"rbGood").Parent;
  if(!NativeConditionEditors.TryGetValue(form,out editor)){
   editor=new NativeConditionEditor();var state=editor;
   editor.Panel=new Panel{Name="panelNativeMonsterCondition",BackColor=group.BackColor,Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right};
   editor.Choices=new ComboBox{Name="comboNativeMonsterCondition",DropDownStyle=ComboBoxStyle.DropDownList,Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right};editor.Panel.Controls.Add(editor.Choices);
   editor.Panel.Controls.Add(new Label{Name="labelNativeConditionHint",Text="Direkte Änderung.\r\nKein Zauber.\r\nErst OK übernimmt.",AutoSize=false,Location=new Point(0,32),Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right,Size=new Size(group.ClientSize.Width-16,62)});
   group.Controls.Add(editor.Panel);NativeConditionEditors.Add(form,state);
   editor.Choices.SelectedIndexChanged+=delegate{if(state.Updating||state.Monster==null)return;var choice=state.Choices.SelectedItem as NativeConditionChoice;if(choice!=null)state.Monster.RequestedNativeStatus=choice.Preserve?(int?)null:choice.Value;};
  }
  editor.Updating=true;
  try{
   editor.Monster=monster;editor.Panel.SetBounds(8,16,Math.Max(20,group.ClientSize.Width-16),126);editor.Choices.SetBounds(0,0,editor.Panel.ClientSize.Width,21);editor.Panel.Controls["labelNativeConditionHint"].SetBounds(0,32,editor.Panel.ClientSize.Width,62);editor.Choices.Items.Clear();int selected=0;int current=monster.RequestedNativeStatus??monster.NativeStatus;
   foreach(int value in new[]{0,7,12,13,15}){if(value==current)selected=editor.Choices.Items.Count;editor.Choices.Items.Add(new NativeConditionChoice{Value=value,Text=NativeMonsterStatusText(value,true)});}
   if(!EditableNativeMonsterStatus(monster.NativeStatus)){int index=editor.Choices.Items.Count;editor.Choices.Items.Add(new NativeConditionChoice{Value=monster.NativeStatus,Preserve=true,Text="Beibehalten: "+monster.NativeStatus});if(!monster.RequestedNativeStatus.HasValue)selected=index;}
   int width=editor.Choices.Width;foreach(var item in editor.Choices.Items)width=Math.Max(width,TextRenderer.MeasureText(item.ToString(),editor.Choices.Font).Width+24);editor.Choices.DropDownWidth=width;editor.Choices.SelectedIndex=selected;editor.Panel.Visible=true;editor.Panel.BringToFront();
  }finally{editor.Updating=false;}
 }
}}
