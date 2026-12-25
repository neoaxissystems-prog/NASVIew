// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using IOPath=System.IO.Path;

public partial class Viewer {
 [System.Runtime.InteropServices.DllImport("kernel32.dll")]
 static extern bool GlobalMemoryStatusEx([System.Runtime.InteropServices.In, System.Runtime.InteropServices.Out] byte[] data);
 bool Pressure(){
  if(!adaptive)return false;
  byte[] data=new byte[64];data[0]=64;
  return GlobalMemoryStatusEx(data)&&(BitConverter.ToUInt32(data,4)>=90||BitConverter.ToUInt64(data,16)<536870912UL);
 }
 long Budget(){return Pressure()?0:((long)cacheMB<<20);}
 Matrix orientation=Matrix.Identity;
 int zoomMode,fitMode;
 bool keepZoom,recordHistory=true,adaptive=true;
 int cacheMB=160,thumbMB=32,ahead=1;
 string backdrop="#101215";
 List<string> recent=new List<string>();
 readonly string[] zoomNames={Lang.T("フィット","Fit image"),Lang.T("幅に合わせる","Fit width"),Lang.T("高さに合わせる","Fit height"),Lang.T("等倍","Actual size")};
 bool Ready {get{return !overview&&CurrentId()!=null&&left.Source!=null;}}
 void DefaultZoom(){
  if(keepZoom&&!fit){Layout(true);return;}
  ChangeZoom(zoomMode);
 }
 void ChangeZoom(int mode){
  fitMode=mode;
  if(mode==3)Actual();else{fit=true;Layout(true);}
 }
 BitmapSource Oriented(BitmapSource source){
  if(source==null||orientation.IsIdentity)return source;
  var transformed=new TransformedBitmap(source,new MatrixTransform(orientation));
  transformed.Freeze();return transformed;
 }
 void TransformPage(int action){
  if(!Ready)return;
  if(action==0)orientation=Matrix.Identity;
  else if(Math.Abs(action)==1)orientation.Rotate(90*action);
  else orientation.Scale(action==2?-1:1,action==3?-1:1);
  left.LayoutTransform=new MatrixTransform(orientation);Layout(true);
 }
 string Physical(){
  var id=CurrentId();if(id==null)return null;
  int split=id.IndexOf('|');return split<0?id:id.Substring(0,split);
 }
 void CopyPicture(){
  if(!Ready)return;
  try{Clipboard.SetImage(Oriented((BitmapSource)left.Source));NotifyAction(Lang.T("画像をコピーしました","Image copied"));status.Text=Lang.T("画像をクリップボードにコピーしました。","Image copied to the clipboard.");}
  catch(Exception e){MessageBox.Show(this,e.Message,Lang.T("コピーできませんでした","Could not copy image"));}
 }
 void Reveal(){
  if(!Ready)return;
  try{System.Diagnostics.Process.Start(IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"/select,\""+Physical()+"\"");}
  catch(Exception e){MessageBox.Show(this,e.Message,Lang.T("エクスプローラー","File Explorer"));}
 }
 void AddHistory(string path){
  if(privateMode||!recordHistory)return;
  try{
   path=IOPath.GetFullPath(path);
   recent.RemoveAll(x=>string.Equals(x,path,StringComparison.OrdinalIgnoreCase));
   recent.Insert(0,path);if(recent.Count>30)recent.RemoveRange(30,recent.Count-30);
   StoreHistory();
  }catch{}
 }
 void StoreHistory(){
  Directory.CreateDirectory(IOPath.GetDirectoryName(prefs));
  AtomicText(Local("recent.txt"),recent.ToArray());
 }
 void HistoryMenu(MenuItem menu){
  menu.Items.Clear();if(privateMode){menu.Items.Add(new MenuItem{Header=Lang.T("プライベートモード","Private mode"),IsEnabled=false});return;}
  foreach(string p in recent){
   string path=p;
   var link=new MenuItem{Header=new TextBlock{Text=path,MaxWidth=510,TextTrimming=TextTrimming.CharacterEllipsis},ToolTip=path};
   link.Click+=(s,e)=>Open(path);menu.Items.Add(link);
  }
  if(recent.Count==0){menu.Items.Add(new MenuItem{Header=Lang.T("履歴はありません","No recent items"),IsEnabled=false});return;}
  menu.Items.Add(new Separator());
  var clear=new MenuItem{Header=Lang.T("履歴を消去","Clear history")};
  clear.Click+=(s,e)=>{try{recent.Clear();StoreHistory();}catch{MessageBox.Show(this,Lang.T("履歴を消去できませんでした。","Could not clear history."));}};
  menu.Items.Add(clear);
 }
 static void Transfer(string source,string dest,bool copy){
  if(!string.Equals(IOPath.GetExtension(source),IOPath.GetExtension(dest),StringComparison.OrdinalIgnoreCase))
   throw new IOException(Lang.T("拡張子は変更できません。","The file extension cannot be changed."));
  if(copy)File.Copy(source,dest,false);else File.Move(source,dest);
 }
 void FileAction(int mode){
  if(!Ready||album.Archived(index)||(InFavorites&&mode!=1))return;
  StopSlides();
  string src=Physical(),dest=null;int opened=version;
  try{
   if(mode==0){
    var input=new TextBox{Text=IOPath.GetFileNameWithoutExtension(src),Padding=new Thickness(6)};
    var content=new StackPanel{Margin=new Thickness(18)};
    var dialog=new Window{FontFamily=FontFamily,Title=Lang.T("名前の変更  ","Rename  ")+IOPath.GetExtension(src),Owner=this,Content=content,Width=460,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize};
    var ok=new Button{IsDefault=true,Content=Lang.T("変更","Rename"),Height=32,Margin=new Thickness(0,12,0,0)};
    content.Children.Add(input);content.Children.Add(ok);
    ok.Click+=(s,e)=>dialog.DialogResult=true;dialog.Loaded+=(s,e)=>{input.Focus();input.SelectAll();};
    if(dialog.ShowDialog()!=true)return;
    string name=input.Text.Trim();
    if(name.Length==0||name.IndexOfAny(IOPath.GetInvalidFileNameChars())>=0)throw new IOException(Lang.T("使用できないファイル名です。","This file name is not valid."));
    dest=IOPath.Combine(IOPath.GetDirectoryName(src),name+IOPath.GetExtension(src));
   }else{
    using(var dlg=new System.Windows.Forms.FolderBrowserDialog{Description=mode==1?Lang.T("コピー先を選択","Choose a destination for the copy"):Lang.T("移動先を選択","Choose where to move the file")}){
     if(dlg.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
     dest=IOPath.Combine(dlg.SelectedPath,IOPath.GetFileName(src));
    }
   }
   if(src==dest)return;
   if(opened!=version)return;
   NativeSafety.CheckSource(src,displayedStamp);
   if((File.GetAttributes(IOPath.GetDirectoryName(dest))&FileAttributes.ReparsePoint)!=0)throw new IOException(Lang.T("リンク先への操作はできません。","The destination cannot be a link."));
   Transfer(src,dest,mode==1);
  }catch(Exception e){MessageBox.Show(this,e.Message,Lang.T("ファイル操作に失敗しました","File operation failed"));return;}
  if(mode==1){NotifyAction(Lang.T("ファイルをコピーしました","File copied"));status.Text=Lang.T("コピーしました    ","Copied to    ")+dest;return;}
  try{
   if(!privateMode&&favorites.Any(s=>SameId(s,src)))UpdateStars((list,map)=>{
    int k=list.FindIndex(x=>SameId(x,src));if(k<0)return false;
    string hash;if(map.TryGetValue(list[k],out hash))map[dest]=hash;
    list[k]=dest;return true;
   });
  }catch{MessageBox.Show(this,Lang.T("ファイルを移動しましたが、お気に入りを更新できませんでした。","The file was moved, but Favorites could not be updated."));}
  if(!privateMode)RelinkGroup(src,dest);
  if(!privateMode)recent.RemoveAll(x=>SameId(x,src));
  if(mode==0&&album.root!=null){keepImage=dest;Open(album.root);}else Open(dest);
 }
 static string Exif(Stream stream){
  try{
   var frame=BitmapFrame.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
   var m=frame.Metadata as BitmapMetadata;if(m==null)return "";
   string info="";
   try{if(!string.IsNullOrEmpty(m.DateTaken))info+=Lang.T("\n撮影日時    ","\nDate taken    ")+m.DateTaken;}catch{}
   try{if(!string.IsNullOrEmpty(m.CameraManufacturer))info+=Lang.T("\nメーカー    ","\nManufacturer    ")+m.CameraManufacturer;}catch{}
   try{if(!string.IsNullOrEmpty(m.CameraModel))info+=Lang.T("\nカメラ    ","\nCamera    ")+m.CameraModel;}catch{}
   return info;
  }catch{return "";}
 }
 string Details(){
  var b=(BitmapSource)left.Source;string id=CurrentId(),path=Physical();
  string value=id.Replace("|","  /  ")+Lang.T("\n\n解像度    ","\n\nDimensions    ")+b.PixelWidth+" × "+b.PixelHeight+" px";
  long length;DateTime date;string meta;
  if(album.Archived(index)){
   using(var z=Album.OpenZip(path)){
    var ent=z.GetEntry(id.Substring(id.IndexOf('|')+1));
    length=ent.Length;date=ent.LastWriteTime.LocalDateTime;
    using(var data=Unpack(ent))meta=Exif(data);
   }
  }else{
   var f=new FileInfo(path);length=f.Length;date=f.LastWriteTime;
   using(var file=File.OpenRead(path))meta=Exif(file);
  }
  return value+Lang.T("\nサイズ    ","\nSize    ")+length.ToString("N0")+Lang.T(" バイト\n更新日時    "," bytes\nModified    ")+date+meta;
 }
 void Info(){
  if(!Ready)return;StopSlides();
  try{MessageBox.Show(this,Details(),Lang.T("画像情報","Image information"));}catch(Exception e){MessageBox.Show(this,e.Message,Lang.T("画像情報","Image information"));}
 }
 static MenuItem Command(ItemsControl parent,string label,string hint,Action action){
  var item=new MenuItem{Header=label,InputGestureText=hint};
  item.Click+=(s,e)=>action();parent.Items.Add(item);return item;
 }
 void MoreControls(ContextMenu menu,ContextMenu openMenu){
  try{recent=Profile.SmallFile(Local("recent.txt")).Take(30).ToList();}catch{}
  var history=new MenuItem{Header=Lang.T("最近開いた項目","Recent items")};
  openMenu.Items.Add(history);openMenu.Opened+=(s,e)=>HistoryMenu(history);
  PreviewQueue previews=null;
  history.SubmenuOpened+=(s,e)=>{
   if(privateMode)return;
   var queue=previews=new PreviewQueue();
   foreach(var row in history.Items.OfType<MenuItem>()){
    var link=row;string path=link.ToolTip as string;if(path==null)continue;
    var image=new Image{Width=26,Height=26,Stretch=System.Windows.Media.Stretch.Uniform};
    link.Icon=image;
    image.IsVisibleChanged+=(a,b)=>{if(image.IsVisible)queue.Load(path,image);};
    if(image.IsVisible)queue.Load(path,image);
   }
  };
  history.SubmenuClosed+=(s,e)=>{
   if(previews!=null)previews.closed=true;
   foreach(var row in history.Items.OfType<MenuItem>())row.Icon=null;
  };
  var edit=new MenuItem{Header=Lang.T("回転・反転","Rotate and flip")};menu.Items.Insert(4,edit);
  Command(edit,Lang.T("右に 90°","Rotate right 90°"),"R",()=>TransformPage(1));Command(edit,Lang.T("左に 90°","Rotate left 90°"),"Shift+R",()=>TransformPage(-1));
  Command(edit,Lang.T("左右反転","Flip horizontally"),"",()=>TransformPage(2));Command(edit,Lang.T("上下反転","Flip vertically"),"",()=>TransformPage(3));
  Command(edit,Lang.T("元に戻す","Reset orientation"),"",()=>TransformPage(0));
  var files=new MenuItem{Header=Lang.T("画像・ファイル操作","Image and file actions")};menu.Items.Insert(5,files);
  Command(files,Lang.T("画像をコピー","Copy image"),"Ctrl+C",CopyPicture);
  Command(files,Lang.T("画像情報","Image information"),"I",Info);Command(files,Lang.T("エクスプローラーで表示","Show in File Explorer"),"Ctrl+E",Reveal);
  var rename=Command(files,Lang.T("名前の変更…","Rename…"),"F2",()=>FileAction(0));
  var copy=Command(files,Lang.T("コピー先を選択…","Copy to…"),"",()=>FileAction(1));
  var move=Command(files,Lang.T("移動先を選択…","Move to…"),"",()=>FileAction(2));
  var sizing=new MenuItem{Header=Lang.T("表示倍率","Zoom")};menu.Items.Insert(6,sizing);
  for(int i=0;i<zoomNames.Length;i++){int mode=i;Command(sizing,zoomNames[i],"",()=>ChangeZoom(mode));}
  var pin=Command(menu,Lang.T("常に最前面","Always on top"),"Ctrl+T",()=>Topmost=!Topmost);
  menu.Opened+=(s,e)=>{
   edit.IsEnabled=files.IsEnabled=sizing.IsEnabled=Ready;
   copy.IsEnabled=Ready&&!album.Archived(index);rename.IsEnabled=move.IsEnabled=copy.IsEnabled&&!InFavorites;
   pin.IsChecked=Topmost;
  };
 }
}
