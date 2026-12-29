// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using IOPath=System.IO.Path;

public partial class Viewer {
 static readonly Version Build=typeof(Viewer).Assembly.GetName().Version;
 static readonly string ReleaseName="NASVIew "+Build.ToString(3)+" "+Edition.Label;
 static void AtomicText(string path,string[] lines){
  Directory.CreateDirectory(IOPath.GetDirectoryName(path));
  NoLink(IOPath.GetDirectoryName(path));NoLink(path);
  var temp=IOPath.Combine(IOPath.GetDirectoryName(path),"NASVIew-"+Guid.NewGuid().ToString("N")+".tmp");
  try{
   File.WriteAllLines(temp,lines);
   if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 void About(){
  StopSlides();
  var pane=new StackPanel{Margin=new Thickness(28)};
  var win=new Window{Title=Lang.T("NASVIew について","About NASVIew"),Owner=this,Content=new ScrollViewer{Content=pane,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},MaxHeight=SystemParameters.WorkArea.Height-20,Width=410,SizeToContent=SizeToContent.Height,
   ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Paint("#1C2144"),Foreground=Brushes.White,FontFamily=FontFamily};
  pane.Children.Add(new TextBlock{Text=ReleaseName,TextWrapping=TextWrapping.Wrap,FontFamily=new FontFamily("Segoe UI"),FontSize=21,FontWeight=FontWeights.SemiBold});
  pane.Children.Add(new TextBlock{Text=Lang.T("Windows x64   /   未署名","Windows x64   /   Unsigned"),Foreground=Paint(Lilac),Margin=new Thickness(0,6,0,18)});
  pane.Children.Add(new TextBlock{Text=Hint(33)+"  "+shortcuts[33].Title+"    "+Hint(16)+"  "+shortcuts[16].Title+"\n"+Hint(15)+"  "+shortcuts[15].Title+"    "+Hint(14)+"  "+shortcuts[14].Title+"\n"+Hint(13)+"  "+shortcuts[13].Title+"    "+Hint(26)+"  "+shortcuts[26].Title,TextWrapping=TextWrapping.Wrap,LineHeight=25,FontSize=14});
  pane.Children.Add(new TextBlock{Text=Lang.T("自動更新・利用状況の送信機能はありません。\n" + Hint(32)+"    プライベートモード","No automatic updates or usage reporting.\n" + Hint(32)+"    Private mode"),Foreground=Paint("#C0BDD7"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,16,0,0)});
  pane.Children.Add(new TextBlock{Text="© 2026 Neo Axis Systems",Foreground=Paint(Lilac),Margin=new Thickness(0,12,0,4)});
  var feedback=new Button{Content=Lang.T("不具合報告・診断情報","Report a bug / Diagnostics"),Height=32,Margin=new Thickness(0,12,0,0)};
  feedback.Click+=(s,e)=>ShowFeedback(win);
  pane.Children.Add(feedback);
  var terms=new Button{Content=Lang.T("利用規約・使用許諾","Terms and license"),Height=32,Margin=new Thickness(0,12,0,0)};
  terms.Click+=(s,e)=>{
   var view=new TextBox{Text=Terms.Read(Lang.English),IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(16),Background=Brushes.White,Foreground=Brushes.Black};
   new Window{Owner=win,Title=terms.Content.ToString(),Width=Math.Min(610,SystemParameters.WorkArea.Width-20),Height=Math.Min(510,SystemParameters.WorkArea.Height-24),WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=view,FontFamily=FontFamily,FontSize=15}.ShowDialog();
  };
  pane.Children.Add(terms);
  var help=new Button{Content=Lang.T("キー操作一覧","Keyboard shortcuts")+"    "+Hint(52),Height=32,Margin=new Thickness(0,14,0,0)};
  help.Click+=(s,e)=>{win.Close();HelpKeys();};pane.Children.Add(help);
  var close=new Button{Content=Lang.T("閉じる","Close"),Height=32,IsCancel=true,Margin=new Thickness(0,16,0,0)};
  pane.Children.Add(close);win.ShowDialog();
 }
 void ReleaseUI(ContextMenu menu){
  Command(menu,Lang.T("NASVIew について","About NASVIew"),"F1",About);
  var badge=new TextBlock{Text=Edition.Label,FontSize=11,Cursor=Cursors.Hand,ToolTip=ReleaseName,
   Foreground=Paint(Lilac),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,14,0)};
  badge.MouseLeftButtonUp+=(s,e)=>About();
  var line=new DockPanel();footer.Child=null;DockPanel.SetDock(badge,Dock.Right);line.Children.Add(badge);PrivacyControls(line);SetupGifButton(line);RatingBar(line);line.Children.Add(status);footer.Child=line;

 }
}

