// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Media;
using System.Collections.Generic;

public partial class Viewer {
 // The delegate belongs to the synchronous worker only, never to a cached archive.
 [ThreadStatic] static Request operation;
 sealed class Request : IDisposable {
  readonly Request parent;
  public Viewer PreviewOwner;public int PreviewToken;
  public readonly Func<bool> Stop;
  public readonly Action<int> Progress;
  public readonly bool Background;
  public Request(Func<bool> stop, Action<int> progress=null,bool background=false){
   parent=operation;Stop=stop;Progress=progress;Background=background;operation=this;
  }
  public void Dispose(){operation=parent;}
 }
 sealed class Loading {
  public int Token,Percent=-1;
  public readonly Stopwatch Clock=Stopwatch.StartNew();
  public void Report(int percent){Interlocked.Exchange(ref Percent,percent);}
 }
 Loading loading;
 Border loadPanel;
 TextBlock loadLabel;
 ProgressBar loadGauge;
 DispatcherTimer loadTimer;
 void BeginLoad(int token){
  EndLoad();
  loading=new Loading{Token=token};
  if(loadTimer==null){
   loadTimer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(150)};
   loadTimer.Tick+=(s,e)=>UpdateLoad();
   Closed+=(s,e)=>EndLoad();
  }
  loadTimer.Start();
 }
 void EndLoad(){
  ClearInterim();
  loading=null;
  if(loadTimer!=null)loadTimer.Stop();
  if(loadPanel!=null)loadPanel.Visibility=Visibility.Collapsed;
 }
 void UpdateLoad(){
  var job=loading;
  if(job==null||job.Token!=version){EndLoad();return;}
  if(job.Clock.ElapsedMilliseconds<400||!IsEnabled)return;
  if(loadPanel==null){
   loadLabel=new TextBlock{Foreground=Brushes.White,Margin=new Thickness(0,2,12,8)};
   loadGauge=new ProgressBar{Height=5,Maximum=100,Foreground=Paint("#AC88FF"),Background=Paint("#393852")};
   var lines=new StackPanel{Width=210,VerticalAlignment=VerticalAlignment.Center};
   lines.Children.Add(loadLabel);lines.Children.Add(loadGauge);
   var row=new StackPanel{Orientation=Orientation.Horizontal};row.Children.Add(lines);
   row.Children.Add(Tool(Lang.T("中止","Cancel"),CancelLoad));
   loadPanel=new Border{Background=Paint("#F01C2144"),CornerRadius=new CornerRadius(10),Padding=new Thickness(16,10,10,10),
    Child=row,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,28)};
   Panel.SetZIndex(loadPanel,999);area.Children.Add(loadPanel);
  }
  int percent=Volatile.Read(ref job.Percent);
  loadLabel.Text=(album==null?Lang.T("目次を確認中","Reading index"):Lang.T("画像を展開中","Loading image"))+
   (percent>0?"   "+percent+"%":"")+"   "+job.Clock.Elapsed.TotalSeconds.ToString("0.0")+" s";
  loadGauge.IsIndeterminate=percent<=0;loadGauge.Value=Math.Max(0,percent);
  loadPanel.Visibility=Visibility.Visible;
 }
 bool CancelVisible(){return loading!=null&&loading.Token==version&&loadPanel!=null&&loadPanel.Visibility==Visibility.Visible;}
 void CancelLoad(){
  if(!CancelVisible())return;
  ++version;EndLoad();StopSlides();StopClip();HideThumbs();
  left.Source=right.Source=null;displayedStamp=null;RefreshStars();
  notice.Text=Lang.T("読み込みを中止しました。","Loading cancelled.");
  status.Text=album==null?Lang.T("開くから選び直してください。","Choose another item from Open."):Lang.T("← → で別の画像へ移動できます。","Use the arrow keys to change images.");
  if(album==null){ForgetZip();folderSource=null;Unwatch();}
 }

 // Keep one compact window of original image bytes. A replacement releases the old window.
 sealed class BlockWindow {
  readonly object gate=new object();
  object generation;
  string stamp,source;
  Dictionary<string,ArraySegment<byte>> entries=new Dictionary<string,ArraySegment<byte>>();
  public void Trim(long cap){
   lock(gate){
    if(entries.Count>0&&(generation!=choices||entries.First().Value.Array.Length>cap)){entries.Clear();source=stamp=null;}
   }
  }
  public MemoryStream Find(string path,string identity,string name){
   lock(gate){
    ArraySegment<byte> bytes;
    if(generation!=choices||source!=path||stamp!=identity||!entries.TryGetValue(name,out bytes))return null;
    return Copy(bytes.Array,bytes.Offset,bytes.Count);
   }
  }
  static MemoryStream Copy(byte[] bytes,int position,int length){
   var m=new MemoryStream(length);m.Write(bytes,position,length);m.Position=0;return m;
  }
  public MemoryStream Read(Book book,string path,PageEntry current,long cap,int ahead,bool small){
   var request=operation;
   var scope=choices;
   if(current==null)throw Limit();
   if(!current.Solid||cap==0||current.Length>cap)return Unpack(current);
   var hit=Find(path,book.Stamp,current.Name);
   if(hit!=null)return hit;
   if(ahead<=0||current.Length<=0)return Unpack(current);
   // A solid reader passes the preceding pages anyway. Only select contiguous
   // neighbours inside this block, in archive order, with a bounded command line.
   int radius=small?4:Math.Min(4,ahead+(current.Depth>=64?2:1));
   int lo=current.Ordinal,hi=lo;
   long total=current.Length;
   int chars=path.Length+current.Name.Length+180;
   for(int offset=1;offset<=radius;offset++){
    foreach(int step in new[]{-offset,offset}){
     int i=current.Ordinal+step;
     if(i<0||i>=book.Order.Count||i<lo-1||i>hi+1)continue;
     var page=book.Order[i];
     if(page.Block!=current.Block||page.Length<1||page.Length>cap-total||page.Length>MaxEntry||
        page.Encrypted!=current.Encrypted||page.Name.Length+chars>28000)continue;
     if(step>0&&page.Depth-current.Depth>8)continue;
     lo=Math.Min(lo,i);hi=Math.Max(hi,i);total+=page.Length;chars+=page.Name.Length+3;
    }
   }
   if(lo==hi)return Unpack(current);
   var selected=book.Order.GetRange(lo,hi-lo+1);
   try{
    using(var raw=Engine.Run(path,selected[0].Name,book.Password,total,()=>false,selected.Skip(1).Select(x=>x.Name).ToArray())){
     if(raw.Length!=total)throw Limit();
     var saved=new Dictionary<string,ArraySegment<byte>>(StringComparer.Ordinal);
     int at=0,position=0;
     foreach(var page in selected){
      int length=(int)page.Length;
      if(page==current)position=at;
      saved.Add(page.Name,new ArraySegment<byte>(raw.GetBuffer(),at,length));at+=length;
     }
     if(scope!=choices||request!=null&&request.Stop())throw new OperationCanceledException();
     lock(gate){generation=scope;source=path;stamp=book.Stamp;entries=saved;}
     return Copy(raw.GetBuffer(),position,(int)current.Length);
    }
   }catch(InvalidDataException ex){if(ex.InnerException is TimeoutException)throw;return Unpack(current);}
    catch(EncryptedBook){return Unpack(current);}
  }
 }
}

