using System;using System.Diagnostics;using System.Drawing;using System.IO;using System.Windows.Forms;
namespace WhereAreWe.Extended {
 public static class ReleaseInfo {
  public const string Version="1.1.3-fork.dev";
  public const string OriginalVersion="1.1.3.0";
  public static void ApplyAbout(object value,bool german){
   var form=value as Form;if(form==null)return;
   form.SuspendLayout();form.ClientSize=new Size(480,265);form.Text=german?"Über WhereAreWe":"About WhereAreWe";
   var versions=form.Controls.Find("labelVersion",true);if(versions.Length==1){versions[0].Text=(german?"Entwicklungsbuild ":"Development build ")+Version;versions[0].Font=new Font(form.Font.FontFamily,10f);}
   var original=form.Controls["label3"];if(original!=null)original.Location=new Point(12,112);
   var address=form.Controls["tbAddress"];if(address!=null){address.Location=new Point(12,140);address.Width=form.ClientSize.Width-24;}
   var close=form.Controls["btnOK"];if(close!=null)close.Location=new Point(form.ClientSize.Width-close.Width-12,form.ClientSize.Height-close.Height-12);
   if(!form.Controls.ContainsKey("labelOriginalVersion"))form.Controls.Add(new Label{Name="labelOriginalVersion",AutoSize=true,Location=new Point(12,82),Text=(german?"Originalprogramm: ":"Original program: ")+"WhereAreWe "+OriginalVersion+" · Eric VanHeest (EDV Software)"});
   if(!form.Controls.ContainsKey("linkChangelog")){
    var link=new LinkLabel{Name="linkChangelog",AutoSize=true,Location=new Point(12,180),Text=german?"Änderungsprotokoll öffnen":"Open changelog",TabIndex=4};
    link.LinkClicked+=delegate{var path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,german?"Aenderungen.de.html":"Changes.en.html");if(File.Exists(path))Process.Start(new ProcessStartInfo(path){UseShellExecute=true});else MessageBox.Show(form,german?"Das Änderungsprotokoll fehlt im Programmordner.":"The changelog is missing from the program folder.","WhereAreWe",MessageBoxButtons.OK,MessageBoxIcon.Information);};form.Controls.Add(link);
    form.Controls.Add(new Label{Name="labelAdaptation",AutoSize=true,Location=new Point(12,205),Text=german?"DOSBox und ScummVM für World of Xeen":"DOSBox and ScummVM for World of Xeen"});
   }
   form.ResumeLayout(true);
  }
 }
}
