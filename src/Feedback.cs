// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;

public partial class Viewer {
 const string FailureFile="last-failure.txt";
 // Called on a terminating thread. Never inspect the visual tree or serialize an exception.
 void RecordFailure(Exception error){
  if(privateMode||erased||error==null||error is OutOfMemoryException||error is StackOverflowException)return;
  try{
   AtomicText(Local(FailureFile),new[]{Build.ToString(3)+" 0x"+error.HResult.ToString("X8")});
  }catch{ /* Diagnosis must not interfere with termination. */ }
 }
 static string WindowsBuild(){
  try{
   int build;
   var value=Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion","CurrentBuildNumber",null) as string;
   if(int.TryParse(value,out build)&&build>0)return build.ToString();
  }catch(System.Security.SecurityException){}catch(IOException){}catch(UnauthorizedAccessException){}
  return "unknown";
 }
 string DiagnosticText(){
  var text=ReleaseName+" / x64 / "+(Profile.Portable?"portable":"standard")+
   " / "+(Lang.English?"en":"ja")+"\r\nWindows build "+WindowsBuild();
  if(privateMode||erased)return text;
  try{
   var path=Local(FailureFile);
   NoLink(System.IO.Path.GetDirectoryName(path));NoLink(path);
   if(!File.Exists(path)||new FileInfo(path).Length>96)return text;
   var lines=Profile.SmallFile(path);
   if(lines.Length==1&&System.Text.RegularExpressions.Regex.IsMatch(lines[0],@"\A[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5} 0x[0-9A-F]{8}\z"))
    text+="\r\nLast failure (version / HRESULT) "+lines[0];
  }catch(IOException){}catch(UnauthorizedAccessException){}
  return text;
 }
 void ShowFeedback(Window owner){
  var panel=new StackPanel{Margin=new Thickness(18)};
  var dialog=new Window{Title=Lang.T("不具合報告","Report a bug"),Owner=owner,FontFamily=FontFamily,
   WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=Math.Min(460,SystemParameters.WorkArea.Width-16),
   MaxHeight=SystemParameters.WorkArea.Height-16,SizeToContent=SizeToContent.Height,
   Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
  panel.Children.Add(new TextBlock{TextWrapping=TextWrapping.Wrap,Text=Lang.T(
   "下の情報と再現手順を添えてください。自動送信はありません。公開の報告には画像・パス・パスワードを含めないでください。",
   "Include the details below and steps to reproduce. Nothing is sent automatically. Keep images, paths and passwords out of public reports.")});
  var details=new TextBox{Text=DiagnosticText(),IsReadOnly=true,TextWrapping=TextWrapping.Wrap,Padding=new Thickness(8),Margin=new Thickness(0,12,0,8)};
  panel.Children.Add(details);
  var copy=new Button{Content=Lang.T("診断情報をコピー","Copy diagnostics"),Height=32};
  copy.Click+=(s,e)=>{
   try{Clipboard.SetText(details.Text);copy.Content=Lang.T("コピーしました","Copied");}
   catch(System.Runtime.InteropServices.ExternalException){details.Focus();details.SelectAll();copy.Content=Lang.T("Ctrl+C でコピー","Press Ctrl+C to copy");}
  };
  panel.Children.Add(copy);
  panel.Children.Add(new TextBlock{Margin=new Thickness(0,14,0,8),TextWrapping=TextWrapping.Wrap,
   Text=Lang.T("脆弱性はメールでのみご連絡ください。","Report security issues privately by email only.")+"\nneoaxis.systems@gmail.com"});
  var issue=new Button{Content=Lang.T("GitHub Issues をブラウザーで開く","Open GitHub Issues in browser"),Height=32};
  issue.Click+=(s,e)=>{
   const string url="https://github.com/neoaxissystems-prog/NASVIew/issues/new/choose";
   try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url){UseShellExecute=true});}
   catch(Exception){MessageBox.Show(dialog,url,"NASVIew");}
  };
  panel.Children.Add(issue);
  panel.Children.Add(new Button{Content=Lang.T("閉じる","Close"),IsCancel=true,Height=32,Margin=new Thickness(0,8,0,0)});
  dialog.ShowDialog();
 }
}
