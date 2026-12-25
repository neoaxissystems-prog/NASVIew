// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Diagnostics;
using System.Threading.Tasks;
using System.IO;
using System.Linq;
using IOPath=System.IO.Path;

public partial class Viewer {
 // Navigation is logical immediately; only superseded display work is dropped.
 int travel,streak,queuedToken;
 long lastMove;
 DispatcherTimer settle;
 void Advance(int direction,int count){
  if(album==null||count==0)return;
  int original=index;
  for(int j=0;j<count;j++){
   int next=index+direction*(smart&&pair?SmartStep(index,direction):direction>0?(j==0?ForwardStep:(pair?2:1)):(pair?2:1));
   if(next>=album.files.Length||index==0&&next<0){
    if(!Wrap)break;
    next=direction>0?0:LastPage();
   }
   index=Math.Max(0,next);
   if(sliding&&randomSlides)ShufflePages();
  }
  if(index==original&&!sliding)return;
  savedView=null;
  long now=Stopwatch.GetTimestamp();
  double gap=(now-lastMove)*1000d/Stopwatch.Frequency;
  streak=travel==direction&&gap<1100?Math.Min(8,streak+count):count;
  travel=direction;lastMove=now;
  if(!sliding&&gap<65&&(displayed!=version||(gap<27&&streak>=3))){
   bool pending=settle!=null&&settle.IsEnabled;
   queuedToken=++version;if(!pending){EndLoad();StopClip();RefreshStars();}
   if(settle==null){
    settle=new DispatcherTimer(DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(32)};
    settle.Tick+=(s,e)=>{settle.Stop();if(version==queuedToken&&album!=null)ShowPage();};
    Closed+=(s,e)=>settle.Stop();
   }
   if(!pending)settle.Start();return;
  }
  ShowPage();
 }
 static bool NetworkPath(string path){
  try{
   if(string.IsNullOrEmpty(path))return false;
   if(path.StartsWith(@"\\",StringComparison.Ordinal))return true;
   return new DriveInfo(IOPath.GetPathRoot(path)).DriveType==DriveType.Network;
  }catch{return false;}
 }
 static int[] AheadOrder(int i,bool spread,int direction,int run,int distance,bool remote,long bytes){
  if(distance==0)return new int[0];
  int right=i+(spread?1:0);
  int forward=direction<0?-1:1;
  int count=distance,behind=distance;
  // Bound the directional window to the existing number of cache slots.
  if(run>=3&&!spread&&bytes<=4L*1024*1024){
   int shift=Math.Min(distance,2);
   count+=shift;behind-=shift;
  }
  if(remote){count=Math.Min(count,run>=3?2:1);behind=0;}
  var result=new int[count+behind];int at=0;
  for(int j=1;j<=count;j++){
   result[at++]=forward>0?right+j:i-j;
   if(j<=behind)result[at++]=forward>0?i-j:right+j;
  }
  return result;
 }
 // Preview lives outside the actionable image controls. Never export it.
 Border transit;
 void Interim(BitmapSource image,int token){
  if(version!=token||displayed==token||!IsVisible||!IsEnabled)return;
  if(transit==null){
   transit=new Border{IsHitTestVisible=false};
   Panel.SetZIndex(transit,2);area.Children.Add(transit);
  }
  transit.Background=area.Background;
  transit.Child=new Image{Source=image,Stretch=Stretch.Uniform};
  transit.Visibility=Visibility.Visible;
  notice.Text="";status.Text=Lang.T("プレビュー　原寸画像を読み込み中…","Preview · Loading full resolution…");
 }
 void ClearInterim(){
  if(transit==null)return;
  transit.Child=null;transit.Visibility=Visibility.Collapsed;
 }
 void Progressive(Stream input,BitmapFrame header,int rotation,int token){
  if(!(header.Decoder is JpegBitmapDecoder||header.Decoder is PngBitmapDecoder)||
     (long)header.PixelWidth*header.PixelHeight<16000000L||Pressure())return;
  try{
   input.Position=0;
   var low=new BitmapImage();low.BeginInit();low.CacheOption=BitmapCacheOption.OnLoad;
   low.StreamSource=input;
   if(header.PixelWidth>=header.PixelHeight)low.DecodePixelWidth=1280;else low.DecodePixelHeight=1280;
   low.EndInit();low.Freeze();
   BitmapSource preview=low;
   if(rotation>=2&&rotation<=8){
    var transform=new TransformGroup();
    if(rotation==2||rotation==4||rotation==5||rotation==7)transform.Children.Add(new ScaleTransform(-1,1));
    transform.Children.Add(new RotateTransform(new[]{0,0,0,180,180,270,90,90,270}[rotation]));
    preview=new TransformedBitmap(low,transform);preview.Freeze();
   }
   Dispatcher.BeginInvoke(DispatcherPriority.Render,new Action(()=>Interim(preview,token)));
  }catch{}
 }
 // Save dimension-checked coordinates, not physical screen pixels.
 string[] savedView;
 string[] PositionLines(){
  var b=left.Source as BitmapSource;
  string id=album.files[index];
  if(b==null||pair||!orientation.IsIdentity||lastW<=0||lastH<=0||fit&&fitMode==0)return new[]{id};
  var c=Center();
  return new[]{id,string.Format(System.Globalization.CultureInfo.InvariantCulture,
   "view1 {0} {1} {2} {3:R} {4:R} {5:R}",b.PixelWidth,b.PixelHeight,fit?fitMode:3,zoom*Dpi(),(c.X-pos.X)/lastW,(c.Y-pos.Y)/lastH)};
 }
 void RestorePoint(){
  var lines=savedView;savedView=null;
  if(lines==null||lines.Length!=2||pair||privateMode||!resume||album.files[index]!=lines[0])return;
  var b=left.Source as BitmapSource;var x=lines[1].Split(' ');
  if(b==null||x.Length!=7||x[0]!="view1"||x[1]!=b.PixelWidth.ToString()||x[2]!=b.PixelHeight.ToString())return;
  double[] v=new double[3];
  for(int j=0;j<3;j++)if(!double.TryParse(x[j+4],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out v[j])||double.IsNaN(v[j])||double.IsInfinity(v[j]))return;
  if(v[0]<=0||v[0]>128||v[1]<0||v[1]>1||v[2]<0||v[2]>1)return;
  if(x[3]=="3")Scale(v[0]/Dpi(),Center());
  else if(x[3]=="1"||x[3]=="2")ChangeZoom(x[3]=="1"?1:2);else return;
  var c=Center();pos.X=c.X-lastW*v[1];pos.Y=c.Y-lastH*v[2];Layout(false);
 }
 DispatcherTimer toastTimer;
 TextBlock toast;
 void NotifyAction(string text){
  if(toast==null){
   toast=new TextBlock{Foreground=Brushes.White,Background=Paint("#EA542791"),Padding=new Thickness(14,7,14,7),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(10,10,10,26),IsHitTestVisible=false};
   Panel.SetZIndex(toast,1100);area.Children.Add(toast);
   toastTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(1200)};
   toastTimer.Tick+=(s,e)=>DismissAction();Closed+=(s,e)=>DismissAction();
  }
  toast.Text=text;toast.Visibility=Visibility.Visible;toastTimer.Stop();toastTimer.Start();
 }
 void DismissAction(){if(toast!=null){toastTimer.Stop();toast.Visibility=Visibility.Collapsed;}}
 bool layoutQueued;
 void QueueLayout(){
  if(layoutQueued)return;
  layoutQueued=true;int token=version;
  Dispatcher.BeginInvoke(DispatcherPriority.Render,new Action(()=>{
   layoutQueued=false;if(version==token&&displayed==version)Layout(false);
  }));
 }
}
