using System;using System.IO;using System.Text;using System.Security.Cryptography;using System.Collections.Generic;using System.Drawing;using System.Windows.Forms;using WhereAreWe;
namespace WhereAreWe.Extended {public static partial class ScummVmBridge {
 internal sealed class MirrorTarget {
  internal int Side,Map,X,Y,Direction;internal string Name,Description,Category;internal string[] Inputs;
  internal MirrorTarget(int side,int map,int x,int y,int direction,string name,string description,string category,string[] inputs){Side=side;Map=map;X=x;Y=y;Direction=direction;Name=name;Description=description;Category=category;Inputs=inputs;}
  internal string Arrival {get{return X==0&&Y==0?"Karten-Ankunftspunkt":X+", "+Y;}}
 }
 sealed class MirrorCatalog
 {
  internal readonly bool English;
  internal readonly MirrorTarget[] Targets;
  internal MirrorCatalog(bool english,MirrorTarget[] targets){English=english;Targets=targets;}
 }
 static readonly object MirrorCatalogLock=new object();
 static string mirrorVerifiedPath;
 static long mirrorVerifiedLength,mirrorVerifiedTime;
 static MirrorCatalog mirrorVerified;
 static bool? MirrorGameLanguage(string title)
 {
  if(title!=null&&title.IndexOf("/German)",StringComparison.OrdinalIgnoreCase)>=0)return false;
  if(title!=null&&title.IndexOf("/English)",StringComparison.OrdinalIgnoreCase)>=0)return true;
  return null;
 }
 static bool? MirrorGameLanguage(object hacker)
 {
  if(!IsScumm(hacker))return null;
  try{var p=(System.Diagnostics.Process)Field("m_processGame").GetValue(hacker);p.Refresh();return MirrorGameLanguage(p.MainWindowTitle);}
  catch(InvalidOperationException){return null;}
 }
 static MirrorCatalog GetMirrorCatalog(bool english)
 {
  lock(MirrorCatalogLock)try
  {
   string root=ResolveXeenDataDirectory(AppDomain.CurrentDomain.BaseDirectory,english);
   if(root==null)return null;
   string path=Path.Combine(root,"DARK.CC");var file=new FileInfo(path);
   if(!file.Exists||file.Length<2||file.Length>268435456)return null;
   long length=file.Length,time=file.LastWriteTimeUtc.Ticks;
   if(path!=mirrorVerifiedPath||length!=mirrorVerifiedLength||time!=mirrorVerifiedTime)
   {
    byte[] bytes=File.ReadAllBytes(path);
    string hash;using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
    var targets=hash=="7cbaffab761e54c3f31a994ce25a6795f92dbc696181a5c74cc318bba688bf0e"?ReadEnglishMirrorTargets(bytes):null;
    mirrorVerified=hash==MirrorArchiveSha256?new MirrorCatalog(false,ReviewedMirrorTargets):
     targets==null?null:new MirrorCatalog(true,targets);
    mirrorVerifiedPath=path;mirrorVerifiedLength=length;mirrorVerifiedTime=time;
   }
   return mirrorVerified!=null&&mirrorVerified.English==english?mirrorVerified:null;
  }
  catch(IOException){return null;}
  catch(UnauthorizedAccessException){return null;}
 }
 static string MirrorWords(MirrorTarget target){return DecodeNativeGermanText(String.Join(" / ",target.Inputs));}
 static string FoldMirrorSearch(string text){
  return text.ToLowerInvariant().Replace("ä","ae").Replace("ö","oe").Replace("ü","ue").Replace("ß","ss").Replace("ẞ","ss");
 }
 static MirrorTarget[] MirrorTargetsForSide(int side){var result=new List<MirrorTarget>();foreach(var item in ReviewedMirrorTargets)if(item.Side==side)result.Add(item);return result.ToArray();}
 sealed class MirrorTravelForm:Form {
  readonly bool german;
  readonly TextBox search=new TextBox();readonly ListView list=new ListView();readonly Label description=new Label();readonly Label note=new Label();readonly Button travel=new Button();internal volatile Func<MirrorTarget,Func<bool>,string> TravelAction;int promptGeneration;bool busy;MirrorTarget[] targets=new MirrorTarget[0];bool shutdown;
  protected override bool ShowWithoutActivation {get{return true;}}
  internal MirrorTravelForm():this(true){}
  internal MirrorTravelForm(bool german){
   this.german=german;
   Text=Local("Reisespiegel – Ziele","Travel mirror – Destinations");Name="MirrorTravelForm";StartPosition=FormStartPosition.Manual;MinimumSize=new Size(600,420);ClientSize=new Size(760,520);Font=SystemFonts.MessageBoxFont;
   var label=new Label{Text=Local("Ziel suchen:","Find destination:"),AutoSize=true,Location=new Point(12,15)};search.Name="tbMirrorSearch";search.SetBounds(120,12,628,24);search.Anchor=AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Right;
   list.Name="lvMirrorTargets";list.View=View.Details;list.FullRowSelect=true;list.MultiSelect=false;list.HideSelection=false;list.ShowItemToolTips=true;list.Columns.Add(Local("Reiseziel","Destination"),210);list.Columns.Add(Local("Art","Type"),110);list.Columns.Add(Local("Eingabe im Spiel","In-game input"),240);list.Columns.Add(Local("Ankunft","Arrival"),150);list.SetBounds(12,46,736,310);list.Anchor=AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Right|AnchorStyles.Bottom;
   description.Name="labelMirrorDescription";description.AutoEllipsis=true;description.SetBounds(12,368,736,82);description.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Bottom;
   note.Text=Local("Ein Klick zeigt Details. Doppelklick oder „Reisen“ überträgt und bestätigt das Ziel.","Select a destination for details. Double-click it or choose Travel to enter and confirm it.");
   note.AutoEllipsis=true;note.SetBounds(12,452,736,24);note.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Bottom;
   travel.Name="btnMirrorTravel";travel.Text=Local("Reisen","Travel");travel.SetBounds(580,482,168,30);travel.Anchor=AnchorStyles.Right|AnchorStyles.Bottom;travel.Enabled=false;
   Controls.AddRange(new Control[]{label,search,list,description,note,travel});travel.Click+=delegate{TravelSelected();};search.TextChanged+=delegate{Fill();};list.SelectedIndexChanged+=delegate{Details();};list.DoubleClick+=delegate{TravelSelected();};list.Resize+=delegate{FitColumns();};FitColumns();
   FormClosing+=delegate(object sender,FormClosingEventArgs e){if(!shutdown&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;ClosePrompt();}};
  }
  string Local(string de,string en){return german?de:en;}
  string Arrival(MirrorTarget target){return !german&&target.X==0&&target.Y==0?"Map entry point":target.Arrival;}
  string Category(MirrorTarget target){
   if(german)return target.Category;
   switch(target.Category){case "Außenwelt":return "Outdoors";case "Stadt":return "Town";case "Ort":return "Location";case "Höhle":return "Cave";case "Burg":return "Castle";case "Zusatzkarte":return "Bonus map";default:return target.Category;}
  }
  string Description(MirrorTarget target){
   if(german)return target.Description;
   if(target.Map==255)return "Hidden bonus island. Save separately before travelling. ScummVM 2026.4.0 can crash when started directly with an island save. Start a normal game first and load the island save from the game menu.";
   switch(target.Description){
    case "Beim Kampfmeister wählst du die Stufe und Anzahl der Gegner.":return "Choose the enemy level and count with the arena master.";
    case "Tiefe Mine auf der Cloudside.":return "Deep mine on Cloudside.";
    case "Ziel in der Drachenhöhle auf der Cloudside.":return "Destination in the Dragon Cave on Cloudside.";
    default:return Category(target)+" destination on "+(target.Side==0?"Cloudside.":"Darkside.");
   }
  }
  internal void SetTargets(int side){SetCatalogTargets(side,MirrorTargetsForSide(side));}
  internal void SetCatalogTargets(int side,MirrorTarget[] available){InvalidatePrompt();search.Enabled=list.Enabled=note.Visible=true;targets=Array.FindAll(available,target=>target.Side==side);Text=Local("Reisespiegel – ","Travel mirror – ")+(side==0?"Cloudside":"Darkside");search.Clear();Fill();}
  internal void SetCatalogUnavailable(bool missingFolder)
  {
   InvalidatePrompt();
   TravelAction=null;
   targets=new MirrorTarget[0];
   search.Clear();
   Fill();
   search.Enabled=list.Enabled=note.Visible=false;
   Text=Local("Reisespiegel – Spieldaten","Travel mirror – Game data");
   description.Text=missingFolder?
    Local("Wähle unter Hilfe → ScummVM → Xeen-Spielordner wählen den Ordner mit XEEN.CC und DARK.CC.","In Help → ScummVM, select the Xeen game folder containing XEEN.CC and DARK.CC."):
    Local("Die Spielarchive passen nicht zum geprüften Zielkatalog für diese Spielsprache. Prüfe den Xeen-Spielordner. Du kannst das Ziel im Spiel eingeben.","The game archives do not match the verified destination catalog for this game language. Check the Xeen game folder or enter the destination in-game.");
  }
  internal void SetGameLanguageUnavailable()
  {
   SetCatalogUnavailable(false);
   description.Text=Local("Für die Sprache der laufenden Partie ist kein geprüfter Zielkatalog verfügbar. Gib das Ziel direkt im Spiel ein.",
    "No verified destination catalog is available for the running game's language. Enter the destination in-game.");
  }
  void FitColumns(){int width=Math.Max(400,list.ClientSize.Width-SystemInformation.VerticalScrollBarWidth-4);list.Columns[0].Width=Math.Max(130,width*28/100);list.Columns[1].Width=90;list.Columns[3].Width=140;list.Columns[2].Width=Math.Max(80,width-list.Columns[0].Width-230);}
  void Fill(){
   string query=search.Text.Trim();
   string foldedQuery=FoldMirrorSearch(query);
   list.BeginUpdate();
   try{
    list.Items.Clear();
    foreach(var target in targets){
     string words=MirrorWords(target);
     string searchable=target.Name+" "+Description(target)+" "+words+" "+String.Join(" ",target.Inputs);
     if(query.Length>0&&searchable.IndexOf(query,StringComparison.CurrentCultureIgnoreCase)<0&&
        FoldMirrorSearch(searchable).IndexOf(foldedQuery,StringComparison.Ordinal)<0)continue;
     var row=new ListViewItem(target.Name){Tag=target,ToolTipText=target.Name+"\r\n"+Description(target)+"\r\n"+words};
     row.SubItems.Add(Category(target));
     row.SubItems.Add(words);
     row.SubItems.Add(Arrival(target));
     list.Items.Add(row);
    }
   }finally{list.EndUpdate();}
   Details();
  }
  void Details(){bool selected=!busy&&list.SelectedItems.Count==1;travel.Enabled=selected&&TravelAction!=null;if(!selected){description.Text=list.Items.Count==0&&search.Text.Trim().Length>0?Local("Kein Reiseziel gefunden.","No destination found."):Local("Ein Reiseziel auswählen, um die Beschreibung und seine Eingabewörter zu sehen.","Select a destination to see its description and input words.");return;}var t=(MirrorTarget)list.SelectedItems[0].Tag;description.Text=t.Name+"\r\n"+Description(t)+Local("\r\nEingabe: ","\r\nInput: ")+MirrorWords(t)+Local(" · Ankunft: "," · Arrival: ")+Arrival(t);}
  void InvalidatePrompt(){System.Threading.Interlocked.Increment(ref promptGeneration);}
  internal void ShowAboveWindows()
  {
   Show();
   const uint noSize=0x0001,noMove=0x0002,noActivate=0x0010;
   RaiseMirrorWithoutActivation(Handle,IntPtr.Zero,0,0,0,0,noSize|noMove|noActivate);
  }
  // HWND_TOP, without changing size, position or active window.
  [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SetWindowPos")]
  static extern bool RaiseMirrorWithoutActivation(IntPtr window,IntPtr insertAfter,int x,int y,int width,int height,uint flags);
  internal void ClosePrompt(){InvalidatePrompt();TravelAction=null;Hide();}
  void TravelSelected()
  {
   if(busy||TravelAction==null||list.SelectedItems.Count!=1)return;
   var target=(MirrorTarget)list.SelectedItems[0].Tag;
   var action=TravelAction;
   int generation=System.Threading.Volatile.Read(ref promptGeneration);
   Func<bool> cancelled=()=>System.Threading.Volatile.Read(ref promptGeneration)!=generation;
   busy=true;
   travel.Enabled=list.Enabled=search.Enabled=false;
   description.Text=Local("Reiseziel wird übertragen …","Entering destination …");

   var worker=new System.Threading.Thread(delegate()
   {
    string error;
    try{error=action(target,cancelled);}
    catch(Exception){error=Local("Die Reise konnte nicht bestätigt werden. Bitte die Eingabe im Spiel prüfen.","Travel could not be confirmed. Check the input in-game.");}
    if(IsDisposed||!IsHandleCreated)return;
    try{BeginInvoke((MethodInvoker)delegate
    {
     busy=false;
     if(TravelAction==null)return;
     list.Enabled=search.Enabled=true;
     Details();
     if(cancelled())return;
     if(error==null)ClosePrompt();
     else description.Text=error;
    });}
    catch(InvalidOperationException){}
   });
   worker.IsBackground=false;
   worker.Name="Xeen mirror travel";
   worker.Start();
  }
  internal void Shutdown(){InvalidatePrompt();shutdown=true;Close();Dispose();}
 }
 sealed class MirrorTravelController:IDisposable {
  readonly MainForm main;readonly bool german;MirrorTravelForm form;string seen;long lastPoll;int missedPrompts;CatalogState lastCatalogState;
  enum CatalogState { Missing, Incompatible, GameLanguageUnavailable, Verified }
  internal MirrorTravelController(MainForm value,bool german){main=value;this.german=german;}
  internal void Tick(){
   if(Environment.TickCount-lastPoll<500&&Environment.TickCount>=lastPoll)return;lastPoll=Environment.TickCount;
   var hacker=main.Hacker;
   if(hacker==null||!IsScumm(hacker)){ClosePrompt();return;}
   var ui=ReadNativeUiSelection(hacker);
   if(ui!=null&&!ui.InputActive){ClosePrompt();return;}
   var context=ui==null?null:ReadNativeMirrorInput(hacker);
   if(context==null)
   {
    if(seen!=null&&++missedPrompts>=2)ClosePrompt();
    return;
   }
   missedPrompts=0;
   string token=context.Token;
   bool? english=MirrorGameLanguage(hacker);
   var available=english.HasValue?GetMirrorCatalog(english.Value):null;
   CatalogState catalog=!english.HasValue?CatalogState.GameLanguageUnavailable:available!=null?CatalogState.Verified:
    ResolveXeenDataDirectory(AppDomain.CurrentDomain.BaseDirectory,english.GetValueOrDefault())==null?CatalogState.Missing:CatalogState.Incompatible;
   if(seen==token&&lastCatalogState==catalog)return;
   seen=token;
   lastCatalogState=catalog;
   if(form==null||form.IsDisposed)form=new MirrorTravelForm(german);
   if(catalog==CatalogState.Verified)
   {
    var owner=form;
    Func<MirrorTarget,Func<bool>,string> action=null;
    action=(target,cancel)=>TransferMirrorTargetLocalized(hacker,target,token,
      ()=>cancel()||!Object.ReferenceEquals(owner.TravelAction,action),german);
    owner.TravelAction=action;
    form.SetCatalogTargets(context.Side,available.Targets);
   }
   else if(catalog==CatalogState.GameLanguageUnavailable)form.SetGameLanguageUnavailable();
   else form.SetCatalogUnavailable(catalog==CatalogState.Missing);
   var area=Screen.FromControl(main).WorkingArea;form.Location=new Point(area.Left+Math.Max(0,(area.Width-form.Width)/2),area.Top+Math.Max(0,(area.Height-form.Height)/2));form.ShowAboveWindows();
  }
  void ClosePrompt(){if(seen!=null&&form!=null)form.ClosePrompt();seen=null;missedPrompts=0;}
  public void Dispose(){if(form!=null){form.Shutdown();form=null;}}
 }
}}
