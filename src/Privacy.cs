// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using IOPath=System.IO.Path;

public partial class Viewer {
 volatile bool privateMode,erased;
 TextBlock privacyBadge;
 int privacyEpoch;
 void TogglePrivate(){DropTabs();scores=null;checkedRatings=false;
  if(treePanel!=null)ToggleTree();steps=null;spreadFiles=null;DismissAction();savedView=null;ClearInterim();ClearNeighbors();
  if(erased)return;
  ForgetZip();StopSlides();StopClip();++version;++privacyEpoch;
  Unwatch();ResetSearch();activeGroup=null;groups.Clear();privateMode=!privateMode;if(welcome.Children.Count>5)welcome.Children[5].IsEnabled=!privateMode;
  album=previousAlbum=null;folderSource=keepImage=null;index=0;
  left.Source=right.Source=null;notice.Text="";Title="NASVIew";
  SyncThumbs();RefreshStars();RefreshHints();welcome.Visibility=Visibility.Visible;
  privacyBadge.Text=privateMode?Lang.T("● プライベート","● Private"):Lang.T("通常モード","Standard");
  privacyBadge.Foreground=Paint(privateMode?"#FFC66A":"#C0BDD7");
  if(privateMode)status.Text=Lang.T("履歴・閲覧位置・お気に入りの記録を停止中    "+Hint(32)+" で終了","History, positions and Favorites are paused.    "+Hint(32)+" to exit");
 }
 void PrivacyControls(DockPanel line){
  privacyBadge=new TextBlock{Margin=new Thickness(8,0,8,0),VerticalAlignment=VerticalAlignment.Center,Cursor=Cursors.Hand,ToolTip=Lang.T("プライベートモードを切り替え  Ctrl + Shift + P","Toggle private mode  Ctrl + Shift + P"),Text=Lang.T("通常モード","Standard"),Foreground=Paint("#C0BDD7")};
  privacyBadge.MouseLeftButtonUp+=(s,e)=>TogglePrivate();
  DockPanel.SetDock(privacyBadge,Dock.Right);line.Children.Add(privacyBadge);
 }
 void PrivacyPage(StackPanel page,Window win){
  var toggle=new Button{Content=privateMode?Lang.T("通常モードに戻る","Exit private mode"):Lang.T("プライベートモードを開始","Start private mode"),Height=36,Margin=new Thickness(0,8,0,10)};
  toggle.Click+=(s,e)=>{win.Close();TogglePrivate();};
  page.Children.Add(toggle);
  page.Children.Add(new TextBlock{Text=Lang.T("設定から切り替えられます。切り替えると画像を閉じます。起動時は通常モードです。\n\nプライベート中は履歴・閲覧位置・ウィンドウ位置を保存せず、お気に入りを停止します。手動の設定保存や OS の履歴は対象外です。","Switch modes here. Switching closes the current image. NASVIew normally starts in standard mode.\n\nPrivate mode pauses history, reading positions, window placement and Favorites. Settings you save manually and Windows history are unaffected."),TextWrapping=TextWrapping.Wrap,LineHeight=23});
  var erase=new Button{Content=Lang.T("保存データを一括消去…","Clear saved data…"),Height=36,Margin=new Thickness(0,26,0,10),Foreground=Brushes.DarkRed};
  erase.Click+=(s,e)=>{
   if(MessageBox.Show(win,Lang.T("設定・履歴・閲覧位置・お気に入りを消去し、アプリを終了します。元画像と ZIP は残ります。\nほかの NASVIew は先に終了してください。取り消せません。","Clear settings, history, reading positions and Favorites, then quit? Original images and ZIP files will be kept.\nClose other NASVIew windows first. This cannot be undone."),Lang.T("保存データの消去","Clear saved data"),MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   try{
    ClearData();win.Close();Close();
   }catch(Exception ex){MessageBox.Show(win,Lang.T("一部のデータを削除できませんでした。アプリを終了します。\n","Some data could not be removed. NASVIew will close.\n")+ex.Message);win.Close();Close();}
  };
  page.Children.Add(erase);
  page.Children.Add(new TextBlock{Text=Lang.T("対象はこのユーザーの NASVIew の設定、閲覧履歴、位置情報、お気に入りです。","This clears this user's NASVIew settings, history, reading positions and Favorites."),TextWrapping=TextWrapping.Wrap,Foreground=Brushes.DimGray});
 }
 static void NoLink(string path){
  try{if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException(Lang.T("リンクを含む保存先では消去できません。","Data cannot be cleared through a link."));}
  catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
 }
 void ClearData(){
  EndLoad();if(treePanel!=null)ToggleTree();steps=null;spreadFiles=null;DismissAction();savedView=null;ClearNeighbors();
  ForgetZip();erased=true;privateMode=true;++version;++privacyEpoch;StopSlides();StopClip();
  var root=IOPath.GetDirectoryName(prefs);
  NoLink(root);
  string pos=Local("positions"),updates=Local("updates");
  NoLink(pos);NoLink(updates);
  var targets=new System.Collections.Generic.List<string>();
  foreach(string name in new[]{"ratings.txt","settings.txt","settings.txt.bak","shelf.txt","groups.txt","recent.txt","order.txt","favorites.txt","window.txt","last-check.txt",FailureFile})targets.Add(Local(name));
  if(Directory.Exists(pos))foreach(var file in Directory.EnumerateFiles(pos))
   if(Regex.IsMatch(IOPath.GetFileName(file),@"\A(?:(?:(?:[0-9A-F]{2}-){31}[0-9A-F]{2}|[0-9A-F]{64})\.txt(?:\.[0-9a-f]{32}\.tmp)?|NASVIew-[a-f0-9]{32}\.tmp)\z"))targets.Add(file);
  if(Directory.Exists(updates))foreach(var file in Directory.EnumerateFiles(updates))
   if(Regex.IsMatch(IOPath.GetFileName(file),@"\ANagiView-[0-9.]+-[a-f0-9]{32}\.exe\z"))targets.Add(file);
  if(Directory.Exists(root))foreach(var file in Directory.EnumerateFiles(root))
   if(Regex.IsMatch(IOPath.GetFileName(file),@"\A(?:(?:settings|groups|recent|favorites|last-check|window|order|ratings|shelf)\.txt(?:\.bak)?\.|NASVIew-)[a-f0-9]{32}\.tmp\z"))targets.Add(file);
  foreach(var file in targets)NoLink(file);
  foreach(var file in targets)if(File.Exists(file))File.Delete(file);
  recent.Clear();favorites.Clear();hashes.Clear();
 }
}
