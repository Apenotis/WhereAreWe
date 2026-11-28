using System;using System.Drawing;using System.IO;using System.Reflection;using System.Runtime.CompilerServices;using System.Windows.Forms;using WhereAreWe;
namespace WhereAreWe.Extended {public static partial class ScummVmBridge {
 public static bool CancelEmptyQuestMenu(TreeView tree,System.ComponentModel.CancelEventArgs e)
 {
  if(tree!=null&&tree.SelectedNode!=null)return false;
  e.Cancel=true;
  return true;
 }
 public static ListViewItem QuestTargetForAction(ListView list,object hacker,bool requireCurrentMap)
 {
  if(!IsScumm(hacker))return list.FocusedItem;
  if(list.SelectedItems.Count!=1)return null;
  var item=list.SelectedItems[0];
  var target=item.Tag as QuestLocation;
  if(target==null||target.MapIndex<0)return null;
  if(requireCurrentMap){
   var state=Current(hacker);
   if(state==null||target.MapIndex!=state.Map+256*state.Side)return null;
  }
  return item;
 }
 sealed class NativeViewState {public bool German,Busy;public Timer Timer;public ToolStripMenuItem Toggle;public MirrorTravelController Mirror;public Form CreationWindow;}
 static readonly ConditionalWeakTable<MainForm,NativeViewState> NativeViews=new ConditionalWeakTable<MainForm,NativeViewState>();
 static readonly BindingFlags ViewHidden=BindingFlags.Instance|BindingFlags.NonPublic;
 public static void EnsureBonusIslandSheet(object value,int mapIndex)
 {
  var main=value as MainForm;
  if(mapIndex!=255||main==null||!IsScumm(main.Hacker)||main.CurrentBook==null)return;
  var book=main.CurrentBook;
  foreach(var existing in book.Sheets)if(existing.GameMapIndex==mapIndex)return;
  var state=Current(main.Hacker);
  if(state==null||state.Side!=0||state.Map!=mapIndex)return;
  var data=main.Hacker.GetMapData(false,0);
  if(data==null||data.Index!=mapIndex||data.Width!=16||data.Height!=16)return;
  book.Sheets.Add(new MapSheet(book,data){
   GameMapIndex=mapIndex,Title="Isle of ScummVM",MenuPath="Cloudside",DefaultZoom=data.DefaultZoom
  });
  typeof(MainForm).GetField("m_bMapMenuDirty",ViewHidden).SetValue(main,true);
  main.SetTrackingDirtyUnsaved();
 }
 static string NativeCreationExplanation(bool german){return german?"Öffne in World of Xeen den Würfelbildschirm. Dort kannst du neu würfeln oder zwei unterschiedliche Werte tauschen.":"Open the World of Xeen roll screen to reroll or swap two different values.";}
 static void ApplyNativeCreationMenu(MainForm main,NativeViewState state){
  if(main.Hacker==null||!IsScumm(main.Hacker))return;var item=(ToolStripMenuItem)typeof(MainForm).GetField("miGameCreationAssistant",ViewHidden).GetValue(main);item.Enabled=true;item.ToolTipText=NativeCreationExplanation(state.German);
 }
 public static bool HandleNativeCreationAssistant(object value){
  var main=value as MainForm;
  NativeViewState state;
  if(main==null||!Properties.Settings.Default.UsesScummVm||!NativeViews.TryGetValue(main,out state))return false;
  int initialPhase,initialPid;
  int initialCandidates=FindNativeStartup(out initialPhase,out initialPid);
  if(!IsScumm(main.Hacker)&&(initialCandidates!=1||initialPhase!=3))return false;
  int targetPid=initialCandidates==1?initialPid:0;
  if(IsScumm(main.Hacker))
  {
   var attached=(System.Diagnostics.Process)Field("m_processGame").GetValue(main.Hacker);
   if(attached!=null)targetPid=attached.Id;
  }
  if(state.CreationWindow!=null&&!state.CreationWindow.IsDisposed)
  {
   state.CreationWindow.Activate();
   return true;
  }
  bool german=state.German;
  var window=new Form{Text=german?"Charaktererstellung":"Character creation",StartPosition=FormStartPosition.CenterParent,
      ShowInTaskbar=false,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink};
  var layout=new FlowLayoutPanel{AutoSize=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(12)};
  var display=new Label{Name="lblNativeCreationRoll",AutoSize=true,MaximumSize=new Size(425,0)};
  var refresh=new Button{Text=german?"Aktualisieren":"Refresh",AutoSize=true};
  var reroll=new Button{Text=german?"Neu würfeln":"Reroll",AutoSize=true};
  var swap=new Button{Text=german?"Werte tauschen":"Swap attributes",AutoSize=true};
  var swapControls=new FlowLayoutPanel{AutoSize=true,WrapContents=false};
  var source=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=120,AccessibleName=german?"Erstes Attribut":"First attribute"};
  var destination=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=120,AccessibleName=german?"Zweites Attribut":"Second attribute"};
  string[] attributes=german?new[]{"Kraft","Intellekt","Persönlichkeit","Ausdauer","Tempo","Genauigkeit","Glück"}:
      new[]{"Might","Intellect","Personality","Endurance","Speed","Accuracy","Luck"};
  source.Items.AddRange(attributes);destination.Items.AddRange(attributes);
  source.SelectedIndex=0;destination.SelectedIndex=1;
  swapControls.Controls.Add(source);swapControls.Controls.Add(destination);swapControls.Controls.Add(swap);
  var historyGroup=new GroupBox{Text=german?"Bisherige Würfe":"Previous rolls",Width=425,Height=120};
  var history=new ListView{Name="lvNativeCreationHistory",View=View.Details,FullRowSelect=true,MultiSelect=false,Dock=DockStyle.Fill};
  string[] headings=german?new[]{"Kraft","Intell.","Pers.","Ausd.","Tempo","Genau.","Glück"}:
      new[]{"Might","Intell.","Pers.","Endur.","Speed","Acc.","Luck"};
  for(int i=0;i<headings.Length;i++)history.Columns.Add(headings[i],57);
  historyGroup.Controls.Add(history);
  var restore=new Button{Name="btnNativeCreationRestore",Text=german?"Gewählten Wurf wiederherstellen":"Restore selected roll",AutoSize=true};
  var restoreStatus=new Label{Name="lblNativeCreationRestoreStatus",AutoSize=true,MaximumSize=new Size(425,0),AccessibleName=german?"Status der Wiederherstellung":"Restore status"};
  var editControls=new FlowLayoutPanel{AutoSize=true,WrapContents=false};
  var editAttribute=new ComboBox{Name="cbNativeCreationEditAttribute",DropDownStyle=ComboBoxStyle.DropDownList,
      Width=120,AccessibleName=german?"Attribut ändern":"Change attribute"};
  editAttribute.Items.AddRange(attributes);
  editAttribute.SelectedIndex=0;
  var decrease=new Button{Name="btnNativeCreationDecrease",Text="−",AutoSize=true,AccessibleName=german?"Attribut senken":"Decrease attribute"};
  var increase=new Button{Name="btnNativeCreationIncrease",Text="+",AutoSize=true,AccessibleName=german?"Attribut erhöhen":"Increase attribute"};
  var pointStatus=new Label{AutoSize=true,MaximumSize=new Size(425,0)};
  editControls.Controls.Add(editAttribute);
  editControls.Controls.Add(decrease);
  editControls.Controls.Add(increase);
  byte[] lastObservedRoll=null;
  byte[] displayedRoll=null;
  byte[] budgetEditResult=null;
  int? pointBudget=null;
  var timer=new Timer{Interval=900};
  int attempts=0;
  byte[] previousRoll=null,expectedSwap=null;
  int[] restorePlan=null;
  int restoreIndex=0;
  Func<int[]> selectedPlan=()=>history.SelectedItems.Count==1?NativeCreationRestorePlan(displayedRoll,history.SelectedItems[0].Tag as byte[]):null;
  Func<byte[]> selectedRoll=()=>history.SelectedItems.Count==1?history.SelectedItems[0].Tag as byte[]:null;
  System.Action updateEditor=()=>{
   int? used=NativeCreationWeightedTotal(displayedRoll);
   bool enabled=!timer.Enabled&&WritesEnabled()&&WhereAreWe.Global.Cheats&&used.HasValue&&pointBudget.HasValue;
   editAttribute.Enabled=enabled;
   decrease.Enabled=enabled&&NativeCreationEditPlan(displayedRoll,editAttribute.SelectedIndex,-1,pointBudget)!=null;
   increase.Enabled=enabled&&NativeCreationEditPlan(displayedRoll,editAttribute.SelectedIndex,1,pointBudget)!=null;
   if(displayedRoll==null||timer.Enabled)pointStatus.Text="";
   else if(!used.HasValue)pointStatus.Text=german?"Punkteverteilung ist für Würfe über 18 nicht verfügbar.":"Point allocation is unavailable for rolls above 18.";
   else if(!enabled)pointStatus.Text=german?"Punkteverteilung benötigt Spiel-Schreibzugriff und Cheats.":"Point allocation requires game write access and cheats.";
   else pointStatus.Text=(german?"Verfügbare Punkte: ":"Points available: ")+(pointBudget.Value-used.Value);
  };
  System.Action updateRestore=()=>{
   var plan=selectedPlan();
   bool canWrite=WritesEnabled()&&WhereAreWe.Global.Cheats;
   restore.Enabled=!timer.Enabled&&(plan!=null&&plan.Length>0||
      plan==null&&displayedRoll!=null&&selectedRoll()!=null&&canWrite);
   restoreStatus.Text="";
   updateEditor();
   if(!timer.Enabled&&displayedRoll!=null&&history.SelectedItems.Count==1)
   {
    if(plan==null)
     restoreStatus.Text=canWrite
       ?(german?"Der Wurf wird übernommen. Wähle die Klasse danach erneut.":"The roll will be applied. Select the class again afterward.")
       :(german?"Für andere Werte sind Spiel-Schreibzugriff und Cheats erforderlich.":"Different values require game write access and cheats.");
    else if(plan.Length==0)
     restoreStatus.Text=german?"Dieser Wurf ist bereits aktiv.":"This roll is already active.";
   }
  };
  EventHandler read=delegate
  {
   int phase,pid;
   int candidates=FindNativeStartup(out phase,out pid);
   displayedRoll=null;
   if(targetPid!=0&&candidates==1&&pid!=targetPid)
    display.Text=german?"Die Partie hat gewechselt. Öffne den Charaktererstellungsassistenten erneut.":"The game session changed. Reopen the character creation assistant.";
   else
   {
    byte[] observed;
    display.Text=DescribeNativeCreationSnapshot(candidates,phase,pid,german,out observed)??NativeCreationExplanation(german);
    if(pid==targetPid)displayedRoll=observed;
    if(displayedRoll!=null)
    {
     bool ownEdit=budgetEditResult!=null&&SameBytes(displayedRoll,budgetEditResult);
     if(!pointBudget.HasValue||!ownEdit&&NativeCreationRestorePlan(lastObservedRoll,displayedRoll)==null)
      pointBudget=NativeCreationWeightedTotal(displayedRoll);
     budgetEditResult=null;
    }
    if(pid==targetPid&&observed!=null&&(lastObservedRoll==null||!SameBytes(lastObservedRoll,observed))){
     var row=new ListViewItem(Array.ConvertAll(observed,n=>n.ToString())){Tag=(byte[])observed.Clone()};
     history.Items.Insert(0,row);
     lastObservedRoll=observed;
    }
   }
   reroll.Enabled=swapControls.Enabled=displayedRoll!=null;
   updateRestore();
  };
  refresh.Click+=read;
  Action<int,int> send=(first,second)=>
  {
   bool exchange=first>=0;
   bool sent=SendNativeCreationAction(targetPid,displayedRoll,first,second,out previousRoll);
   if(!sent)
   {
    restorePlan=null;
    refresh.Enabled=true;
    read(null,EventArgs.Empty);
    display.Text+=exchange?(german?"\r\n\r\nTausch nicht ausgeführt. Prüfe die Partie und wähle Attribute mit unterschiedlichen Werten.":"\r\n\r\nSwap skipped. Check the session and choose attributes with different values."):
     (german?"\r\n\r\nDer Neuwurf konnte nicht ausgelöst werden.":"\r\n\r\nCould not trigger a reroll.");
    return;
   }
   expectedSwap=null;
   if(exchange)
   {
    expectedSwap=(byte[])previousRoll.Clone();
    expectedSwap[first]=previousRoll[second];
    expectedSwap[second]=previousRoll[first];
   }
   attempts=0;
   reroll.Enabled=false;
   refresh.Enabled=false;
   swapControls.Enabled=false;
   display.Text=exchange?(german?"Warte auf den Attributtausch …":"Waiting for the attribute swap …"):
      (german?"Warte auf den Neuwurf in ScummVM …":"Waiting for ScummVM to reroll …");
   timer.Start();
   updateRestore();
  };
  reroll.Click+=delegate{send(-1,-1);};
  swap.Click+=delegate{if(source.SelectedIndex!=destination.SelectedIndex)send(source.SelectedIndex,destination.SelectedIndex);};
  history.SelectedIndexChanged+=delegate{updateRestore();};
  Action<byte[],bool> applyDraft=(target,keepBudget)=>{
    var before=displayedRoll;
    if(target==null||before==null||!WritesEnabled()||!WhereAreWe.Global.Cheats)return;
    int first=0,second=1;
    for(int i=1;i<target.Length;i++)
     if(target[i]==target[0]){second=i;break;}
    var prepared=(byte[])target.Clone();
    prepared[first]=target[second];prepared[second]=target[first];
    try
    {
     if(!SameBytes(before,prepared)&&!WriteNativeCreationDraft(targetPid,before,prepared))
     {
      read(null,EventArgs.Empty);
      restoreStatus.Text=german?"Der Würfeldialog konnte nicht sicher aktualisiert werden.":"The roll dialog could not be updated safely.";
      return;
     }
     if(!SendNativeCreationActionCore(targetPid,prepared,first,second,true,out previousRoll))
     {
      bool restored=SameBytes(before,prepared)||WriteNativeCreationDraft(targetPid,prepared,before);
      read(null,EventArgs.Empty);
      restoreStatus.Text=restored
       ?(german?"ScummVM hat die Anzeige nicht aktualisiert. Der ursprüngliche Wurf wurde wiederhergestellt.":"ScummVM did not refresh. The original roll was restored.")
       :(german?"Die Anzeige konnte nicht bestätigt werden. Prüfe den aktuellen Wurf im Spiel.":"Refresh could not be confirmed. Check the current roll in the game.");
      return;
     }
    }
    catch(InvalidOperationException)
    {
     read(null,EventArgs.Empty);
     restoreStatus.Text=german?"Die Wiederherstellung konnte nicht bestätigt werden. Prüfe den Wurf im Spiel.":"Restoration could not be confirmed. Check the roll in the game.";
     return;
    }
    expectedSwap=(byte[])target.Clone();
    if(keepBudget)budgetEditResult=expectedSwap;
    else pointBudget=null;
    attempts=0;
    reroll.Enabled=refresh.Enabled=swapControls.Enabled=false;
    display.Text=german?"Warte auf die Bestätigung in ScummVM …":"Waiting for ScummVM to confirm …";
    timer.Start();
    updateRestore();
  };
  editAttribute.SelectedIndexChanged+=delegate{updateEditor();};
  decrease.Click+=delegate{applyDraft(NativeCreationEditPlan(displayedRoll,editAttribute.SelectedIndex,-1,pointBudget),true);};
  increase.Click+=delegate{applyDraft(NativeCreationEditPlan(displayedRoll,editAttribute.SelectedIndex,1,pointBudget),true);};
  restore.Click+=delegate{
   var plan=selectedPlan();
   if(plan==null){applyDraft(selectedRoll(),false);return;}
   if(plan.Length==0)return;
   pointBudget=null;
   restorePlan=plan;
   restoreIndex=2;
   send(plan[0],plan[1]);
  };
  timer.Tick+=delegate
  {
   int phase,pid;
   int candidates=FindNativeStartup(out phase,out pid);
   bool sameDialog=candidates==1&&phase==3&&pid==targetPid;
   byte[] roll=sameDialog?NativeCreationRollForProcess(pid):null;
   bool changed=roll!=null&&(expectedSwap==null?!SameBytes(previousRoll,roll):SameBytes(expectedSwap,roll));
   if(sameDialog&&!changed&&++attempts<3)return;
   timer.Stop();
   if(changed&&restorePlan!=null&&restoreIndex<restorePlan.Length)
   {
    displayedRoll=roll;
    int next=restoreIndex;
    restoreIndex+=2;
    send(restorePlan[next],restorePlan[next+1]);
    return;
   }
   restorePlan=null;
   reroll.Enabled=true;
   refresh.Enabled=true;
   swapControls.Enabled=true;
   read(null,EventArgs.Empty);
   if(sameDialog&&!changed)
    display.Text+=expectedSwap==null?(german?"\r\n\r\nKein neuer Würfelsatz bestätigt.":"\r\n\r\nNo new roll was confirmed."):
      (german?"\r\n\r\nAttributtausch nicht bestätigt.":"\r\n\r\nAttribute swap was not confirmed.");
  };
  layout.Controls.Add(display);
  layout.Controls.Add(refresh);
  layout.Controls.Add(reroll);
  layout.Controls.Add(swapControls);
  layout.Controls.Add(editControls);
  layout.Controls.Add(pointStatus);
  layout.Controls.Add(historyGroup);
  layout.Controls.Add(restore);
  layout.Controls.Add(restoreStatus);
  window.Controls.Add(layout);
  window.Disposed+=delegate{timer.Dispose();state.CreationWindow=null;};
  state.CreationWindow=window;
  read(null,EventArgs.Empty);
  window.Show(main);
  return true;
 }
 static int NativeFitSquare(Size area,int columns,int rows){
  if(area.Width<=1||area.Height<=1||columns<=0||rows<=0)return 0;
  int n=Math.Min((area.Width-1)/columns,(area.Height-1)/rows);
  while(n>0&&(columns*(long)n+2*((n-1)/32)+1>area.Width||rows*(long)n+2*((n-1)/32)+1>area.Height))n--;
  return n;
 }
 static bool ApplyNativeMapFit(MapSheet sheet,Size area){
  int side=NativeFitSquare(area,sheet.GridWidth,sheet.GridHeight);
  if(side<=0)return false;
  var previous=sheet.SquareSize;
  var fitted=new Size(side,side);
  if(previous==fitted)return false;
  sheet.SetSquareSize(fitted);
  // The manual zoom minimum can be larger than the available space.
  if(sheet.SquareSize.Width>side)sheet.SquareSize=fitted;
  return previous!=sheet.SquareSize;
 }
 public static bool BuildNativeMapMenu(object value){
  var main=value as MainForm;if(main==null||main.Hacker==null||!IsScumm(main.Hacker))return false;
  if(main.IsDisposed||main.Disposing)return true;
  if(main.InvokeRequired){try{if(main.IsHandleCreated)main.BeginInvoke((MethodInvoker)delegate{BuildNativeMapMenu(main);});}catch(InvalidOperationException){}return true;}
  BuildNativeMapMenuCore(main);return true;
 }
 static void BuildNativeMapMenuCore(MainForm main){
  var menu=(ToolStripMenuItem)typeof(MainForm).GetField("menuMaps",ViewHidden).GetValue(main);var book=main.CurrentBook;if(menu==null||book==null)return;
  var strip=(MenuStrip)typeof(MainForm).GetField("menuStrip1",ViewHidden).GetValue(main);
  if(menu.Owner!=strip){foreach(ToolStripItem visible in strip.Items)if(visible.Name=="menuMaps"&&visible is ToolStripMenuItem){menu=(ToolStripMenuItem)visible;typeof(MainForm).GetField("menuMaps",ViewHidden).SetValue(main,menu);break;}}
  if(menu.DropDown.Visible){
   typeof(MainForm).GetField("m_bMapMenuDirty",ViewHidden).SetValue(main,true);
   return;
  }
  NativeViewState state;bool german=NativeViews.TryGetValue(main,out state)&&state.German;
  var staging=new ToolStripMenuItem();var click=(EventHandler)Delegate.CreateDelegate(typeof(EventHandler),main,typeof(MainForm).GetMethod("menuMapsItem_Click",ViewHidden));
  try{for(int i=0;i<book.Sheets.Count;i++){
   var sheet=book.Sheets[i];var parent=staging;
   foreach(string part in (sheet.MenuPath??"").Split(new[]{'\\'},StringSplitOptions.RemoveEmptyEntries)){
    ToolStripMenuItem next=null;foreach(ToolStripItem child in parent.DropDownItems)if(child.Name==part){next=child as ToolStripMenuItem;break;}
    if(next==null){next=new ToolStripMenuItem(german?GermanUi.Translate(part):part){Name=part};parent.DropDownItems.Add(next);}parent=next;
   }
   string title=String.IsNullOrWhiteSpace(sheet.Title)?(german?"Ohne Titel":"Untitled"):sheet.Title;
   var item=new ToolStripMenuItem(german?GermanUi.Translate(title):title){Tag=new SheetTag(i)};item.Click+=delegate(object sender,EventArgs args){
    var currentBook=main.CurrentBook;
    if(!Object.ReferenceEquals(book,currentBook))return;
    int index=currentBook.Sheets.IndexOf(sheet);
    if(index<0)return;
    item.Tag=new SheetTag(index);
    click(sender,args);
   };parent.DropDownItems.Add(item);
  }
  // Keep the actual menu-strip item and its opening handler. Never replace it
  // from a worker while the user is opening the menu.
  var old=new ToolStripItem[menu.DropDownItems.Count];menu.DropDownItems.CopyTo(old,0);menu.DropDownItems.Clear();foreach(var item in old)item.Dispose();
  while(staging.DropDownItems.Count>0){var item=staging.DropDownItems[0];staging.DropDownItems.RemoveAt(0);menu.DropDownItems.Add(item);}
  menu.Enabled=menu.DropDownItems.Count>0;typeof(MainForm).GetField("m_bMapMenuDirty",ViewHidden).SetValue(main,false);
  }finally{staging.Dispose();}
 }
 public static void SetNativeMapFitMode(object value,bool automatic){
  var main=value as MainForm;
  if(main==null||main.IsDisposed)return;
  NativeViewState state;
  if(NativeViews.TryGetValue(main,out state))state.Toggle.Checked=automatic;
 }

 static void AttachNativeView(MainForm main,bool german){
  if(main==null)return;NativeViewState state;if(NativeViews.TryGetValue(main,out state))return;
  state = new NativeViewState { German = german, Mirror = new MirrorTravelController(main, german) };
  NativeViews.Add(main,state);var window=(ToolStripMenuItem)typeof(MainForm).GetField("menuWindow",ViewHidden).GetValue(main);
  state.Toggle=new ToolStripMenuItem(german?"Kartengröße automatisch an Fenster anpassen":"Automatically fit map to window"){Name="miNativeAutoFit",CheckOnClick=true,Checked=Properties.Settings.Default.ScummVmAutoFitMap};
  state.Toggle.CheckedChanged+=delegate{Properties.Settings.Default.ScummVmAutoFitMap = state.Toggle.Checked;};window.DropDownItems.Add(new ToolStripSeparator());window.DropDownItems.Add(state.Toggle);
  var panel=(Control)typeof(MainForm).GetField("panelMain",ViewHidden).GetValue(main);
  state.Timer=new Timer{Interval=250};state.Timer.Tick+=delegate{
   if(state.Busy||main.IsDisposed)return;state.Busy=true;
   try{state.Mirror.Tick();
    bool nativeProfile=Properties.Settings.Default.UsesScummVm;
    state.Toggle.Visible=nativeProfile;
    if(!nativeProfile)
    {
     state.CreationWindow?.Dispose();
     return;
    }
    ApplyNativeCreationMenu(main,state);var menu=(ToolStripMenuItem)typeof(MainForm).GetField("menuMaps",ViewHidden).GetValue(main);
    if(main.Hacker!=null&&IsScumm(main.Hacker)&&(menu.Owner==null||(!menu.Enabled||menu.DropDownItems.Count==0)&&main.CurrentBook!=null&&main.CurrentBook.Sheets.Count>0||(bool)typeof(MainForm).GetField("m_bMapMenuDirty",ViewHidden).GetValue(main)))BuildNativeMapMenu(main);
    state.Toggle.Checked=Properties.Settings.Default.ScummVmAutoFitMap;
    if(!state.Toggle.Checked||main.WindowState==FormWindowState.Minimized)return;var sheet=main.CurrentSheet;if(sheet==null)return;
    if(!ApplyNativeMapFit(sheet,panel.ClientSize))return;
    sheet.ForceRefreshOnDisplay=true;typeof(MainForm).GetField("m_bDirty",ViewHidden).SetValue(main,true);panel.Invalidate();
   }finally{state.Busy=false;}
  };main.Shown+=delegate{state.Timer.Start();};main.Disposed+=delegate{state.Timer.Dispose();state.Mirror.Dispose();};
 }
}}
