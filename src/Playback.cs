// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using IOPath=System.IO.Path;

public partial class Viewer {
 readonly string[] orders={Lang.T("標準（フォルダー順）","Default (folder order)"),Lang.T("名前順","Name"),Lang.T("更新日時順（新しい順）","Date modified (newest first)"),Lang.T("サイズ順（大きい順）","Size (largest first)"),Lang.T("ランダム","Random")};
 int order,seconds=5;
 bool resume=true,remember=true,repeat=true,randomSlides,sliding;
 DispatcherTimer timer=new DispatcherTimer();
 Random rng=new Random();
 Queue<int> queue=new Queue<int>();
 Button slideButton;
 string Local(string file){return IOPath.Combine(IOPath.GetDirectoryName(prefs),file);}
 static void SortFiles(Album a,int mode){
  if(a.pdf!=null)return;
  if(mode==0||a.files.Length<2)return;
  string current=a.root==null&&a.zip==null?a.files[a.start]:null;
  var values=new Dictionary<string,long>();
  var archives=new Dictionary<string,List<string>>();
  if(mode==2||mode==3){
   foreach(string s in a.files){
    int sep=s.IndexOf('|');
    string path=a.zip??(sep<0?null:s.Substring(0,sep));
    if(path!=null){
     if(!archives.ContainsKey(path))archives[path]=new List<string>();
     archives[path].Add(s);
    }else try{
     var info=new FileInfo(s);values[s]=mode==2?info.LastWriteTimeUtc.Ticks:info.Length;
    }catch{}
   }
   foreach(var group in archives)try{
    using(var z=Album.OpenZip(group.Key)){
     foreach(string s in group.Value)try{
      var entry=z.GetEntry(a.zip!=null?s:s.Substring(group.Key.Length+1));
      values[s]=mode==2?entry.LastWriteTime.UtcTicks:entry.Length;
     }catch{}
    }
   }catch{}
  }
  if(mode==4){
   var rand=new Random();
   for(int j=a.files.Length-1;j>0;j--){int k=rand.Next(j+1);string tmp=a.files[k];a.files[k]=a.files[j];a.files[j]=tmp;}
  }else{
   var names=new Dictionary<string,string>();
   foreach(string s in a.files)names[s]=s.Substring(Math.Max(s.LastIndexOf('|'),Math.Max(s.LastIndexOf('/'),s.LastIndexOf((char)92)))+1);
   Array.Sort(a.files,(x,y)=>{
    long l,r;values.TryGetValue(x,out l);values.TryGetValue(y,out r);
    int cmp=r.CompareTo(l);if(cmp!=0)return cmp;
    cmp=StrCmpLogicalW(names[x],names[y]);return cmp==0?StrCmpLogicalW(x,y):cmp;
   });
  }
  if(current!=null)a.start=Array.IndexOf(a.files,current);
 }
 string PositionFile(Album a){
  string key=a.inner!=null?a.zip+a.innerKey:a.zip??a.root;
  if(key==null)return null;
  using(var sha=System.Security.Cryptography.SHA256.Create())
   {
    var digest=sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(key.ToUpperInvariant()));
    var legacy=Local("positions/"+BitConverter.ToString(digest)+".txt");
    if(legacy.Length<256||File.Exists(legacy))return legacy;
    return Local("positions/"+BitConverter.ToString(digest).Replace("-","")+".txt");
   }
 }
 void SavePosition(){
  if(privateMode||!resume||album==null||album.favorites||album.files.Length==0||displayed!=version||left.Source==null)return;
  try{
   var path=PositionFile(album);if(path==null)return;
   Directory.CreateDirectory(IOPath.GetDirectoryName(path));
   AtomicText(path,PositionLines());
  }catch{}
 }
 int ResumeIndex(Album a,string saved){
  try{
   if(saved==null&&resume&&!privateMode){
    var path=PositionFile(a);
    if(path!=null&&File.Exists(path)){savedView=Profile.SmallFile(path);saved=savedView.FirstOrDefault();}
   }
   if(saved!=null){int i=Array.IndexOf(a.files,saved);if(i>=0)return i;}
  }catch{}
  return a.start;
 }
 Rect normal;
 void RestoreWindow(){
  if(!remember)return;
  try{
   string[] parts=Profile.SmallFile(Local("window.txt"));
   if((parts.Length!=2&&parts.Length!=3)||(parts[1]!="True"&&parts[1]!="False"))return;
   var r=Rect.Parse(parts[0]);
   if(r.IsEmpty||double.IsNaN(r.Width)||double.IsNaN(r.Height))return;
   if(double.IsInfinity(r.Width)||double.IsInfinity(r.Height)||double.IsNaN(r.X)||double.IsNaN(r.Y)||double.IsInfinity(r.X)||double.IsInfinity(r.Y))return;
   if(parts.Length==3){
    Rect pixels=Rect.Parse(parts[2]);
    if(!pixels.IsEmpty&&pixels.Width>0&&pixels.Width<100000&&pixels.Height>0&&pixels.Height<100000&&Math.Abs(pixels.X)<100000&&Math.Abs(pixels.Y)<100000){
     var monitor=System.Windows.Forms.Screen.FromRectangle(new System.Drawing.Rectangle((int)pixels.X,(int)pixels.Y,(int)pixels.Width,(int)pixels.Height));
     var target=Constrain(pixels,Work(monitor),MinWidth,MinHeight);
     SourceInitialized+=(s,e)=>Place(new System.Windows.Interop.WindowInteropHelper(this).Handle,target);
    }
   }
   r=Constrain(r,new Rect(SystemParameters.VirtualScreenLeft,SystemParameters.VirtualScreenTop,SystemParameters.VirtualScreenWidth,SystemParameters.VirtualScreenHeight),MinWidth,MinHeight);
   WindowStartupLocation=WindowStartupLocation.Manual;normal=r;Left=r.X;Top=r.Y;Width=r.Width;Height=r.Height;
   if(parts[1]=="True")WindowState=WindowState.Maximized;
  }catch{}
 }
 void SaveWindow(){
  if(privateMode||!remember)return;
  try{
   var r=full?normal:RestoreBounds;
   if(r.IsEmpty||r.Width<MinWidth)return;
   Directory.CreateDirectory(IOPath.GetDirectoryName(prefs));
   TrackBounds();
   var lines=new List<string>{r.ToString(System.Globalization.CultureInfo.InvariantCulture),((full?previous:WindowState)==WindowState.Maximized).ToString()};
   if(!lastWindow.IsEmpty)lines.Add(lastWindow.ToString(System.Globalization.CultureInfo.InvariantCulture));
   AtomicText(Local("window.txt"),lines.ToArray());
  }catch{}
 }
 void StopSlides(){
  timer.Stop();sliding=false;queue.Clear();
  if(slideButton!=null){StyleButton(12);slideButton.ToolTip=Lang.T("スライドショー","Slideshow")+"  "+Hint(15);}
 }
 void ShufflePages(){
  var pages=new List<int>();
  int step=pair&&!smart?2:1;
  for(int i=0;i<album.files.Length;i+=step)if(i/step!=index/step)pages.Add(i);
  queue=new Queue<int>(pages.OrderBy(x=>rng.Next()));
 }
 void ToggleSlides(){
  HideThumbs();
  if(sliding){StopSlides();return;}
  if(album==null||album.files.Length<=ForwardStep){status.Text=Lang.T("スライドショーには 2 ページ以上の画像が必要です。","A slideshow needs at least two pages.");return;}
  sliding=true;StyleButton(12);slideButton.ToolTip=Lang.T("スライドショー停止","Stop slideshow")+"  "+Hint(15);
  timer.Interval=TimeSpan.FromSeconds(seconds);
  if(randomSlides)ShufflePages();
  timer.Start();
 }
 void Advance(){
  if(ShowingThumbs||!sliding||album==null||displayed!=version||area.IsMouseCaptured||area.ContextMenu.IsOpen)return;
  int step=ForwardStep;
  if(randomSlides&&pair&&!smart&&ForwardStep==1&&index+1<album.files.Length){
   index++;
  }else if(randomSlides){
   if(queue.Count==0&&repeat)ShufflePages();
   if(queue.Count==0){StopSlides();return;}
   index=queue.Dequeue();
  }else{
   if(index+step>=album.files.Length&&!repeat){StopSlides();return;}
   index=index+step>=album.files.Length?0:index+step;
  }
  ShowPage();
 }
 void ConfigureViewer(ContextMenu menu){
  RestoreWindow();
  Closing+=(s,e)=>{StopSlides();SavePosition();SaveWindow();};
  timer.Tick+=(s,e)=>Advance();
  slideButton=Add(bar,Lang.T("再生","Play"),Lang.T("スライドショー","Slideshow")+"  "+Hint(15),ToggleSlides);
  var playItem=new MenuItem{InputGestureText="F5"};
  playItem.Click+=(s,e)=>ToggleSlides();
  menu.Items.Add(playItem);
  var sort=new MenuItem{Header=Lang.T("並び替え","Sort by")};
  for(int n=0;n<orders.Length;n++){
   int mode=n;
   var choice=new MenuItem{Header=orders[n]};
   choice.Click+=(s,e)=>ChangeSort(mode);
   sort.Items.Add(choice);
  }
  menu.Items.Add(sort);
  menu.Opened+=(s,e)=>{
   playItem.Header=sliding?Lang.T("スライドショーを停止","Stop slideshow"):Lang.T("スライドショーを開始","Start slideshow");
   sort.IsEnabled=album!=null&&!InFavorites;
   for(int n=0;n<orders.Length;n++)((MenuItem)sort.Items[n]).IsChecked=n==order;
  };
 }
 void ChangeSort(int mode){
  if(album==null||InFavorites)return;
  order=mode;
  if(!privateMode)try{Directory.CreateDirectory(IOPath.GetDirectoryName(prefs));AtomicText(Local("order.txt"),new[]{mode.ToString()});}catch{}
  keepImage=album.files[index];Open(album.root??album.zip??keepImage);
 }
}

