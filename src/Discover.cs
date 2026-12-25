// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

public partial class Viewer{
 DispatcherTimer loupeDelay;
 bool peeking;
 double peekX,peekY,peekZoom;
 bool peekFit;
 void ArmPeek(){
  if(pressedEdge!=0||dragOut||!Ready||ShowingThumbs||magnifier||zoom>=1/Dpi())return;
  if(loupeDelay==null){
   loupeDelay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(380)};
   loupeDelay.Tick+=(s,e)=>{loupeDelay.Stop();if(area.IsMouseCaptured&&Mouse.LeftButton==MouseButtonState.Pressed&&!dragging&&version==pressVersion)PeekAt(pressPoint);};
   Closed+=(s,e)=>loupeDelay.Stop();
  }
  loupeDelay.Start();
 }
 void PeekAt(Point at){
  if(!Ready||peeking||zoom>=1/Dpi())return;
  peekFit=fit;peekZoom=zoom;peekX=pos.X;peekY=pos.Y;peeking=true;
  Scale(1/Dpi(),at);
 }
 void EndPeek(){
  if(loupeDelay!=null)loupeDelay.Stop();
  if(!peeking)return;
  peeking=false;fit=peekFit;zoom=peekZoom;pos.X=peekX;pos.Y=peekY;
  if(displayed==version)Layout(false);
 }
 sealed class PreviewQueue {
  readonly SemaphoreSlim gate=new SemaphoreSlim(1,1);
  public volatile bool closed;
  internal async void Load(string path,Image target){
   if(closed||target.Source!=null||!target.IsVisible)return;
   await gate.WaitAsync();
   try{
    if(closed||!target.IsVisible||target.Source!=null)return;
    var frame=await Task.Run(()=>Cover(path,()=>closed));
    if(!closed&&target.IsVisible)target.Source=frame;
   }catch{}finally{gate.Release();}
  }
 }
 static BitmapSource Cover(string path,Func<bool> stop){
  if(stop()||string.IsNullOrEmpty(path)||NetworkPath(path))return null;
  if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return null;
  if(Directory.Exists(path)){
   path=Directory.EnumerateFiles(path).Take(2000).Where(x=>Picture(x)||ArchiveFile(x)||IsPdf(x)).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).FirstOrDefault();
   if(path==null)return null;
  }
  if(stop()||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return null;
  using(var req=new Request(stop,null,true)){
   var a=Picture(path)?new Album{files=new[]{path}}:Album.Scan(path,0,false,stop);
   if(stop()||a.files.Length==0)return null;
   return a.DecodeAt(0,true);
  }
 }
 static StackPanel ShelfRow(PreviewQueue queue,string path,StackPanel text,bool preview){
  if(!preview)return text;
  var row=new StackPanel{Orientation=Orientation.Horizontal};
  var img=new Image{Width=68,Height=58,Margin=new Thickness(6,3,5,3),Stretch=Stretch.Uniform};
  img.IsVisibleChanged+=(s,e)=>{if(img.IsVisible)queue.Load(path,img);};
  img.Unloaded+=(s,e)=>img.Source=null;
  row.Children.Add(img);text.Width=495;row.Children.Add(text);
  return row;
 }
 static ulong DifferenceHash(BitmapSource b){
  var gray=new FormatConvertedBitmap(b,PixelFormats.Gray8,null,0);
  int w=gray.PixelWidth,h=gray.PixelHeight;
  var data=new byte[w*h];gray.CopyPixels(data,w,0);
  var cells=new long[72];var counts=new int[72];
  for(int y=0;y<h;y++)for(int x=0;x<w;x++){
   int k=y*8/h*9+x*9/w;counts[k]++;cells[k]+=data[y*w+x];
  }
  for(int k=0;k<72;k++)cells[k]=counts[k]>0?cells[k]/counts[k]:data[(k/9*h/8)*w+k%9*w/9];
  ulong hash=0;
  for(int y=0;y<8;y++)for(int x=0;x<8;x++){
   int k=y*9+x;if(cells[k]>cells[k+1]+2)hash|=1UL<<(y*8+x);
  }
  return hash;
 }
 static int[] Tint(BitmapSource b){
  var rgb=new FormatConvertedBitmap(b,PixelFormats.Bgra32,null,0);
  int w=rgb.PixelWidth,h=rgb.PixelHeight;
  var bytes=new byte[w*h*4];rgb.CopyPixels(bytes,w*4,0);
  var mean=new int[3];int count=0;
  for(int y=0;y<h;y+=Math.Max(1,h/24))for(int x=0;x<w;x+=Math.Max(1,w/24)){
   int start=(y*w+x)*4;for(int i=0;i<3;i++)mean[i]+=bytes[start+i];count++;
  }
  for(int i=0;i<3;i++)mean[i]/=count;return mean;
 }
 static int Diff(ulong a,ulong b){int n=0;for(ulong v=a^b;v!=0;v&=v-1)n++;return n;}
 sealed class Hit{public int item,group;public string label{get;set;}public override string ToString(){return label;}}
 static List<Hit> FindMatches(Album a,int current,bool similar,Func<bool> stop,Action<int> progress,out int skipped){
  skipped=0;var hits=new List<Hit>();var seen=new Dictionary<string,int>();var first=new Dictionary<int,int>();int groups=0;
  bool mixed=a.zip==null&&a.files.Any(x=>x.IndexOf('|')>=0);var bySize=new Dictionary<long,int>();long[] lengths=similar||mixed||a.zip!=null?null:new long[a.files.Length];
  using(var request=new Request(stop,null,true)){
   BitmapSource reference=similar?a.DecodeAt(current,true):null;
   ulong key=similar?DifferenceHash(reference):0;
   int[] tint=similar?Tint(reference):null;
   if(lengths!=null)for(int z=0;z<a.files.Length;z++){
    string path=a.files[z];if(z%128==0)progress(z);
    if(stop())throw new OperationCanceledException();
    if(path.IndexOf('|')>=0)continue;
    try{long size=lengths[z]=new FileInfo(path).Length;int n;bySize.TryGetValue(size,out n);bySize[size]=n+1;}catch{}
   }
   for(int i=0;i<a.files.Length;i++){
    if(stop())throw new OperationCanceledException();
    if(i%16==0)progress(i);
    try{
     if(similar){
      if(i==current)continue;
      var sample=a.DecodeAt(i,true);
      int distance=Diff(key,DifferenceHash(sample));
      if(distance>10)continue;
      var color=Tint(sample);if(Math.Abs(tint[0]-color[0])+Math.Abs(tint[1]-color[1])+Math.Abs(tint[2]-color[2])>150)continue;
      if(distance<=10)hits.Add(new Hit{item=i,group=distance,label=distance+" / 64    "+a.Label(i)});
     }else{
      string path=a.files[i],hash;
      if(a.zip==null&&path.IndexOf('|')<0){
       int count;if(lengths!=null&&lengths[i]>0&&bySize.TryGetValue(lengths[i],out count)&&count==1)continue;
       using(var f=File.OpenRead(path)){
        hash=Digest(f,f.Length,false);
       }
      }else{
       string archive=a.zip,name=path;
       if(archive==null){int k=path.IndexOf('|');archive=path.Substring(0,k);name=path.Substring(k+1);}
       using(var m=a.ReadPage(archive,name,i,true))hash=Digest(m,m.Length,true);
      }
      if(hash==null){skipped++;continue;}
      int prior;if(!seen.TryGetValue(hash,out prior)){seen.Add(hash,i);continue;}
      int group;if(!first.TryGetValue(prior,out group)){
       first[prior]=group=++groups;hits.Add(new Hit{item=prior,group=group,label="#"+group+"    "+a.Label(prior)});
      }
      hits.Add(new Hit{item=i,group=group,label="#"+group+"    "+a.Label(i)});
     }
    }catch(OperationCanceledException){throw;}catch(OutOfMemoryException){throw;}catch{skipped++;}
   }
  }
  return hits.OrderBy(x=>x.group).ThenBy(x=>x.item).ToList();
 }
 void Discover(bool similar){
  if(!Ready||album.pdf!=null)return;
  StopSlides();
  var original=album;var source=Subset(album.files);int start=index;
  var w=PanelWindow(similar?Lang.T("この画像に似た画像","Similar images"):Lang.T("重複画像","Duplicate images"),820,530);
  var root=new DockPanel{Margin=new Thickness(15)};w.Content=root;
  var msg=new TextBlock{Text=Lang.T("検索中…","Searching…"),Margin=new Thickness(6),TextWrapping=TextWrapping.Wrap};
  var list=new ListBox{DisplayMemberPath="label"};
  var buttons=new WrapPanel();
  DockPanel.SetDock(msg,Dock.Top);DockPanel.SetDock(buttons,Dock.Bottom);root.Children.Add(msg);root.Children.Add(buttons);
  var picture=new Image{Width=220,Stretch=Stretch.Uniform,Margin=new Thickness(8)};
  DockPanel.SetDock(picture,Dock.Right);root.Children.Add(picture);root.Children.Add(list);
  var cancel=new CancellationTokenSource();var token=cancel.Token;
  int selected=0;var gate=new SemaphoreSlim(1,1);
  list.SelectionChanged+=async(s,e)=>{
   var hit=list.SelectedItem as Hit;int ticket=++selected;picture.Source=null;if(hit==null)return;
   await gate.WaitAsync();
   try{
    if(ticket!=selected||token.IsCancellationRequested)return;
    var b=await Task.Run(()=>source.DecodeAt(hit.item,true));
    if(ticket==selected&&!token.IsCancellationRequested)picture.Source=b;
   }catch{}finally{gate.Release();}
  };
  Action jump=()=>{var hit=list.SelectedItem as Hit;if(hit!=null&&album==original){w.Close();JumpTile(hit.item);}};
  buttons.Children.Add(Tool(Lang.T("選択した画像を開く","Open selected"),jump));
  buttons.Children.Add(Tool(Lang.T("中止・閉じる","Cancel / Close"),w.Close));
  w.Closed+=(s,e)=>cancel.Cancel();
  list.MouseDoubleClick+=(s,e)=>jump();
  w.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)w.Close();else if(e.Key==Key.Enter)jump();};
  w.Loaded+=async(s,e)=>{
   int skipped=0;var clock=System.Diagnostics.Stopwatch.StartNew();
   try{
    var hits=await Task.Run(()=>FindMatches(source,start,similar,()=>token.IsCancellationRequested,i=>{
     if(clock.ElapsedMilliseconds<180)return;clock.Restart();Dispatcher.BeginInvoke(new Action(()=>{if(!token.IsCancellationRequested)msg.Text=i+" / "+source.files.Length;}));
    },out skipped));
    if(token.IsCancellationRequested)return;
    msg.Text=(similar?Lang.T("差が小さい順（目安）","Lowest visual distance first"):Lang.T("同じ番号は内容が一致","Matching contents by group"))+"   •   "+hits.Count+Lang.T("件   スキップ "," results   Skipped ")+skipped;
    list.ItemsSource=hits;if(hits.Count>0)list.SelectedIndex=0;
   }catch(OperationCanceledException){}catch{msg.Text=Lang.T("検索できませんでした","Search failed");}
  };
  w.ShowDialog();
 }
}
