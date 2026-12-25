// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

public partial class Viewer {
 bool railEnabled=true,gridEnabled=true,overview;
 int tileSize=168,thumbGeneration;
 Border tray;
 Canvas tiles;
 ScrollViewer viewport;
 StackPanel tools;
 TextBlock counter;
 Button overviewButton;
 int columns,firstTile=-1,lastTile=-1;
 double cellW,cellH;
 bool ShowingThumbs {get{return tray!=null&&tray.Visibility==Visibility.Visible;}}
 Task thumbWorker=Task.FromResult(0);
 Dictionary<int,BitmapSource> previews=new Dictionary<int,BitmapSource>();
 Queue<int> fifo=new Queue<int>();
 long previewBytes;
 Album previewAlbum;
 void SetupThumbs(){
  overviewButton=Add(bar,Lang.T("一覧","Grid"),Lang.T("サムネイル一覧  Tab","Thumbnail grid  Tab"),ToggleOverview);
  overviewButton.Visibility=gridEnabled?Visibility.Visible:Visibility.Collapsed;
  area.MouseMove+=(s,e)=>{
   if(album==null||overview||area.IsMouseCaptured||!railEnabled)return;
   double h=area.ActualHeight-e.GetPosition(area).Y;
   if(!ShowingThumbs&&h<=32)ShowThumbs(false);
   else if(ShowingThumbs&&h>tray.ActualHeight+4)HideThumbs();
  };
  area.MouseLeave+=(s,e)=>{if(!overview)HideThumbs();};
  area.SizeChanged+=(s,e)=>{if(ShowingThumbs)ArrangeTiles();};
 }
 DispatcherTimer trimPreviews;
 void TrimHiddenPreviews(){
  trimPreviews.Stop();
  if(ShowingThumbs||!adaptive)return;
  // Keep a small hot set for a quick return. Never evict the main page or its neighbours.
  long limit=Pressure()?0:4L<<20;
  while(previewBytes>limit&&fifo.Count!=0){
   int id=fifo.Dequeue();
   previewBytes-=PreviewCost(previews[id]);previews.Remove(id);
  }
 }
 void EnsureTray(){
  if(tray!=null)return;
  tray=new Border{Visibility=Visibility.Collapsed,Background=Paint("#FA121836")};
  tiles=new Canvas{ClipToBounds=true};
  viewport=new ScrollViewer{Focusable=false,CanContentScroll=false};
  tools=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
  counter=new TextBlock{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(16,0,16,0)};
  var host=new DockPanel();
  DockPanel.SetDock(tools,Dock.Top);
  host.Children.Add(tools);host.Children.Add(viewport);viewport.Content=tiles;
  tray.Child=host;Panel.SetZIndex(tray,50);area.Children.Add(tray);
  tools.Children.Add(counter);
  Button layout=null;
  layout=Add(tools,Lang.T("比率別","By ratio"),Lang.T("グリッドと比率別表示を切り替え","Toggle grid and aspect rows"),()=>{
   ratios=!ratios;layout.Content=ratios?Lang.T("グリッド","Grid"):Lang.T("比率別","By ratio");ArrangeTiles();
  });
  Add(tools,"−",Lang.T("縮小","Zoom out"),()=>ResizeTiles(-24));
  Add(tools,"＋",Lang.T("拡大","Zoom in"),()=>ResizeTiles(24));
  multi=Add(tools,Lang.T("選択 ▾","Select ▾"),Lang.T("Ctrl で追加、Shift で範囲選択","Ctrl to toggle, Shift for range"),MultiMenu);
  Add(tools,Lang.T("閉じる","Close"),"Tab / Esc",HideThumbs);
  tray.MouseLeftButtonDown+=(s,e)=>e.Handled=true;
  tray.MouseLeftButtonUp+=(s,e)=>e.Handled=true;
  tray.PreviewMouseWheel+=(s,e)=>{
   e.Handled=true;
   if(Keyboard.Modifiers==ModifierKeys.Control&&overview)ResizeTiles(Math.Sign(e.Delta)*24);
   else if(overview)viewport.ScrollToVerticalOffset(viewport.VerticalOffset-e.Delta*cellH/120);
   else viewport.ScrollToHorizontalOffset(viewport.HorizontalOffset-e.Delta*cellW/60);
  };
  viewport.ScrollChanged+=(s,e)=>RenderTiles();
  trimPreviews=new DispatcherTimer(DispatcherPriority.ApplicationIdle){Interval=TimeSpan.FromSeconds(15)};
  trimPreviews.Tick+=(s,e)=>TrimHiddenPreviews();
  Closed+=(s,e)=>{HideThumbs();trimPreviews.Stop();};
 }
 void ToggleOverview(){
  if(overview)HideThumbs();
  else if(gridEnabled&&album!=null)ShowThumbs(true);
 }
 void ResizeTiles(int by){
  tileSize=Math.Max(96,Math.Min(288,tileSize+by));
  ArrangeTiles();
 }
 void HideThumbs(){
  if(!ShowingThumbs)return;
  picks=null;anchor=-1;multi.Content=Lang.T("選択 ▾","Select ▾");++thumbGeneration;overview=false;tray.Visibility=Visibility.Collapsed;
  if(adaptive&&previewBytes>0)trimPreviews.Start();
  tiles.Children.Clear();firstTile=lastTile=-1;WakePointer();
  UpdateHints();
 }
 void SyncThumbs(){
  HideThumbs();
  if(previewAlbum!=album){
   previewAlbum=album;previews.Clear();fifo.Clear();previewBytes=0;
  }
  if(overviewButton!=null)StyleButton(13);
 }
 void ShowThumbs(bool grid){
  if(album==null)return;
  EnsureTray();trimPreviews.Stop();
  if(grid)StopSlides();
  overview=grid;tools.Visibility=grid?Visibility.Visible:Visibility.Collapsed;
  tray.Height=grid?double.NaN:132;
  tray.VerticalAlignment=grid?VerticalAlignment.Stretch:VerticalAlignment.Bottom;
  tray.Visibility=Visibility.Visible;UpdateLens();WakePointer();
  multi.Content=Lang.T("選択 ▾","Select ▾");counter.Text=string.Format(Lang.T("一覧    {0} / {1}","Thumbnails    {0} / {1}"),index+1,album.files.Length);
  ArrangeTiles();UpdateHints();
 }
 void ArrangeTiles(){
  if(album==null||!ShowingThumbs)return;
  int n=album.files.Length;
  double width=Math.Max(1,area.ActualWidth-SystemParameters.VerticalScrollBarWidth-2);
  columns=overview?Math.Max(1,(int)(width/tileSize)):n;
  cellW=overview?Math.Floor(width/columns):124;
  cellH=overview?Math.Round(cellW*.72)+34:110;
  viewport.HorizontalScrollBarVisibility=overview?ScrollBarVisibility.Disabled:ScrollBarVisibility.Auto;
  viewport.VerticalScrollBarVisibility=overview?ScrollBarVisibility.Visible:ScrollBarVisibility.Disabled;
  tiles.Width=columns*cellW;tiles.Height=Math.Ceiling((double)n/columns)*cellH;
  firstTile=lastTile=-1;++thumbGeneration;
  viewport.ScrollToHorizontalOffset(overview?0:Math.Max(0,(index+.5)*cellW-area.ActualWidth/2));
  viewport.ScrollToVerticalOffset(overview?Math.Max(0,(index/columns+.5)*cellH-(area.ActualHeight-46)/2):0);
  Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(RenderTiles));
 }
 void JumpTile(int i){
  if(album==null||i<0||i>=album.files.Length)return;
  StopSlides();HideThumbs();index=i;ShowPage();
 }
 bool ratios;
 void RatioRow(int page){
  if(!ratios||!overview||columns<1||firstTile<0)return;
  int start=page/columns*columns,first=start-firstTile;
  int count=Math.Min(columns,tiles.Children.Count-first);
  if(first<0||count<=0)return;
  var weights=new double[count];double total=0;
  for(int j=0;j<count;j++){
   var panel=(DockPanel)((Border)tiles.Children[first+j]).Child;
   var b=((Image)panel.Children[1]).Source as BitmapSource;
   weights[j]=b==null?1:Math.Max(.5,Math.Min(2.4,(double)b.PixelWidth/b.PixelHeight));total+=weights[j];
  }
  double x=0;
  for(int j=0;j<count;j++){
   var card=(Border)tiles.Children[first+j];
   double width=cellW*count*weights[j]/total;
   Canvas.SetLeft(card,x+4);card.Width=Math.Max(1,width-8);x+=width;
  }
 }
 void RenderTiles(){
  if(!ShowingThumbs||album==null||viewport.ViewportWidth<=0||viewport.ViewportHeight<=0||columns<=0||cellW<=0)return;
  int from=overview?(int)(viewport.VerticalOffset/cellH)*columns:(int)(viewport.HorizontalOffset/cellW);
  int end=overview?(int)Math.Ceiling((viewport.VerticalOffset+viewport.ViewportHeight)/cellH)*columns:
     (int)Math.Ceiling((viewport.HorizontalOffset+viewport.ViewportWidth)/cellW);
  end=Math.Min(album.files.Length,end);
  if(from==firstTile&&end==lastTile)return;
  firstTile=from;lastTile=end;
  int generation=++thumbGeneration;
  tiles.Children.Clear();
  var pending=new Dictionary<int,Image>();
  for(int n=from;n<end;n++){
   int i=n;
   string name=album.files[i];
   name=name.Substring(Math.Max(name.LastIndexOf('|'),Math.Max(name.LastIndexOf('/'),name.LastIndexOf((char)92)))+1);
   bool marked=picks!=null&&picks.Contains(i);if(marked)name="✓  "+name;
   bool selected=picks!=null&&picks.Count>0?picks.Contains(i):i==index;
   var card=new Border{Width=cellW-8,Height=cellH-8,Padding=new Thickness(4),CornerRadius=new CornerRadius(6),
    Background=Paint(selected?"#422765":"#222845"),BorderThickness=new Thickness(2),
    BorderBrush=selected?Paint("#BE94FF"):Brushes.Transparent,ToolTip=album.Label(i),Cursor=Cursors.Hand};
   var panel=new DockPanel();
   var caption=new TextBlock{Text=name,TextAlignment=TextAlignment.Center,FontSize=12,Height=20,
    Foreground=selected?Paint("#E2CEFF"):Paint("#D0D8E2"),TextTrimming=TextTrimming.CharacterEllipsis};
   DockPanel.SetDock(caption,Dock.Bottom);panel.Children.Add(caption);
   var image=new Image{Stretch=Stretch.Uniform};
   panel.Children.Add(image);card.Child=panel;
   Canvas.SetLeft(card,(i%columns)*cellW+4);Canvas.SetTop(card,(i/columns)*cellH+4);
   tiles.Children.Add(card);
   card.MouseEnter+=(s,e)=>card.Background=Paint("#44336D");
   card.MouseLeave+=(s,e)=>card.Background=Paint(selected?"#422765":"#222845");
   card.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;Pick(i,Keyboard.Modifiers);};
   BitmapSource cached;
   if(previews.TryGetValue(i,out cached))image.Source=cached;
   else pending[i]=image;
  }
  if(ratios&&overview)for(int page=from;page<end;page+=columns)RatioRow(page);
  // Score visible tiles by distance from the viewport centre; selected page first.
  double cx=viewport.HorizontalOffset+viewport.ViewportWidth/2;
  double cy=viewport.VerticalOffset+viewport.ViewportHeight/2;
  int selectedIndex=index;
  var visible=System.Linq.Enumerable.ToArray(System.Linq.Enumerable.OrderBy(pending,item=>{
   if(item.Key==selectedIndex)return -1d;
   double x=(item.Key%columns+.5)*cellW-cx,y=(item.Key/columns+.5)*cellH-cy;
   return x*x+y*y;
  }));
  var source=album;
  var main=worker;
  thumbWorker=thumbWorker.ContinueWith(async prior=>{
   if(Volatile.Read(ref thumbGeneration)!=generation)return;
   await main.ConfigureAwait(false);
   foreach(var item in visible){
    if(Volatile.Read(ref thumbGeneration)!=generation)return;
    BitmapSource preview;
    try{using(new Request(()=>Volatile.Read(ref thumbGeneration)!=generation,null,true))preview=source.DecodeAt(item.Key,true);}catch{continue;}
    await Dispatcher.InvokeAsync(()=>{
     if(thumbGeneration!=generation)return;
     item.Value.Source=preview;RatioRow(item.Key);
     long bytes=PreviewCost(preview);
     long cap=Pressure()?0:((long)thumbMB<<20);
     while(fifo.Count>0&&previewBytes+bytes>cap){
      int key=fifo.Dequeue();previewBytes-=PreviewCost(previews[key]);previews.Remove(key);
     }
     if(bytes>cap)return;
     previews[item.Key]=preview;fifo.Enqueue(item.Key);previewBytes+=bytes;
    },DispatcherPriority.Background).Task.ConfigureAwait(false);
   }
  },TaskScheduler.Default).Unwrap();
 }
 static long PreviewCost(BitmapSource b){return (long)b.PixelWidth*b.PixelHeight*4;}
}
