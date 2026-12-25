// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Threading;

public partial class Viewer {
 class DisplayPrefs {
  public int Style=3,Hidden=0,Overlay=0,Corner=2,Size=15,Opacity=85,Seconds=3,Fields=63,Power=2,Speed=2;
  public bool Checkers,KeepPoint,Rtl,HidePointer=true;
  public DisplayPrefs Copy(){return (DisplayPrefs)MemberwiseClone();}
  public override string ToString(){
   return string.Join(",",new[]{Style,Hidden,Overlay,Corner,Size,Opacity,Seconds,Fields,Power,Speed,Checkers?1:0,KeepPoint?1:0,Rtl?1:0,HidePointer?1:0});
  }
  public static DisplayPrefs Parse(string text){
   if(text==null)return new DisplayPrefs();
   var parts=text.Split(',');
   int[] high={3,131071,2,3,36,100,60,63,5,4,1,1,1,1},low={0,0,0,0,10,20,0,0,2,0,0,0,0,0};
   if(parts.Length!=high.Length)throw new InvalidDataException();
   int[] n=new int[parts.Length];
   for(int i=0;i<n.Length;i++)if(!int.TryParse(parts[i],out n[i])||n[i]<low[i]||n[i]>high[i])throw new InvalidDataException();
   return new DisplayPrefs{Style=n[0],Hidden=n[1],Overlay=n[2],Corner=n[3],Size=n[4],Opacity=n[5],Seconds=n[6],Fields=n[7],Power=n[8],Speed=n[9],Checkers=n[10]!=0,KeepPoint=n[11]!=0,Rtl=n[12]!=0,HidePointer=n[13]!=0};
  }
 }
 DisplayPrefs display=new DisplayPrefs();
 readonly double[] speeds={0.25,0.5,1,1.5,2};
 static readonly string[] speedNames={"0.25×","0.5×","1×","1.5×","2×"};
 readonly DispatcherTimer fadeTimer=new DispatcherTimer(),cursorTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
 readonly TextBlock overlayText=new TextBlock{Foreground=Brushes.White,TextTrimming=TextTrimming.CharacterEllipsis};
 readonly Border hud=new Border{Background=Paint(Navy),CornerRadius=new CornerRadius(8),Padding=new Thickness(14,9,14,9),Margin=new Thickness(18),Visibility=Visibility.Collapsed,IsHitTestVisible=false};
 readonly System.Windows.Shapes.Ellipse lens=new System.Windows.Shapes.Ellipse{Width=210,Height=210,Stroke=Paint("#BE94FF"),StrokeThickness=3,Visibility=Visibility.Collapsed,IsHitTestVisible=false,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top};
 VisualBrush magnified;
 bool magnifier,pointerHidden;
 long displayedBytes;
 double lastW,lastH;
 bool RightFirst {get{return pair&&display.Rtl;}}
 readonly Button gifButton=new Button{Visibility=Visibility.Collapsed,Background=Paint(Hover),Foreground=Paint("#E5D8FF"),BorderThickness=new Thickness(0),Focusable=false,Cursor=Cursors.Hand,Margin=new Thickness(8,2,0,2),Padding=new Thickness(8,2,8,2)};
 void SetupGifButton(DockPanel line){
  gifButton.Click+=(s,e)=>PauseGif();
  DockPanel.SetDock(gifButton,Dock.Left);line.Children.Add(gifButton);
 }
 void UpdateGifButton(){
  gifButton.Visibility=play==null?Visibility.Collapsed:Visibility.Visible;
  if(play==null)return;
  gifButton.Content=(play.IsEnabled?"Ⅱ  ":"▶  ")+ClipFormat()+"   "+speedNames[display.Speed];
  gifButton.ToolTip=shortcuts[53].Title+"   "+Hint(53);
 }
 void ApplyReading(){
  bool reverse=RightFirst;
  if((strip.Children[0]==right)!=reverse){
   strip.Children.Clear();strip.Children.Add(reverse?right:left);strip.Children.Add(reverse?left:right);
  }
  spread.Content=smart&&pair?Lang.T("自動見開き","Smart"):Lang.T("見開き","Spread");
  spread.ToolTip=Lang.T("見開き","Spread")+"  "+(display.Rtl?"←":"→")+"  "+Hint(19);
  UpdateHints();
 }
 void SetBackground(){
  strip.Background=null;
  if(!display.Checkers)return;
  var drawing=new DrawingGroup();
  using(var dc=drawing.Open()){
   dc.DrawRectangle(Paint("#DADDE0"),null,new Rect(0,0,24,24));
   dc.DrawRectangle(Paint("#AFB5BB"),null,new Rect(0,0,12,12));
   dc.DrawRectangle(Paint("#AFB5BB"),null,new Rect(12,12,12,12));
  }
  var brush=new DrawingBrush(drawing){TileMode=TileMode.Tile,Viewport=new Rect(0,0,24,24),ViewportUnits=BrushMappingMode.Absolute};
  brush.Freeze();strip.Background=brush;
 }
 void ApplyView(){
  ApplyReading();SetBackground();RefreshHud();WakePointer();
  if(play!=null){SetDelay();UpdateGifButton();}
 }
 void RefreshHud(){
  fadeTimer.Stop();
  if(!Ready||display.Overlay==0||display.Overlay==1&&!full||display.Fields==0){hud.Visibility=Visibility.Collapsed;return;}
  var b=(BitmapSource)left.Source;int fields=display.Fields;
  var parts=new List<string>();
  if((fields&1)!=0)parts.Add((index+1)+(right.Source!=null?"–"+(index+2):"")+" / "+album.files.Length);
  if((fields&32)!=0&&starActive)parts.Add("★");
  if((fields&4)!=0)parts.Add(b.PixelWidth+" × "+b.PixelHeight);
  if((fields&8)!=0&&displayedBytes>0)parts.Add(displayedBytes>=1048576?(displayedBytes/1048576d).ToString("0.##")+" MiB":(displayedBytes/1024d).ToString("0.#")+" KiB");
  if((fields&16)!=0)parts.Add((zoom*Dpi()*100).ToString("0.#")+"%");
  string label=string.Join("    ",parts);
  if((fields&2)!=0)label=ShortName(album.files[index])+(label.Length==0?"":"\n"+label);
  overlayText.Text=label;overlayText.FontSize=display.Size;hud.Opacity=display.Opacity/100d;
  hud.MaxWidth=Math.Max(100,area.ActualWidth-40);
  hud.HorizontalAlignment=display.Corner%2==0?HorizontalAlignment.Left:HorizontalAlignment.Right;
  hud.VerticalAlignment=display.Corner<2?VerticalAlignment.Top:VerticalAlignment.Bottom;
  hud.Visibility=label.Length==0?Visibility.Collapsed:Visibility.Visible;
  if(display.Seconds>0){fadeTimer.Interval=TimeSpan.FromSeconds(display.Seconds);fadeTimer.Start();}
 }
 void ToggleHud(){
  display.Overlay=display.Overlay==2||display.Overlay==1&&full?0:2;
  RefreshHud();
 }
 void WakePointer(){
  cursorTimer.Stop();
  if(pointerHidden){pointerHidden=false;area.Cursor=null;UpdateHints();}
  if(display.HidePointer&&full&&Ready&&area.IsMouseOver&&!magnifier)cursorTimer.Start();
 }
 void UpdateLens(){
  if(!magnifier||!Ready||!area.IsMouseOver||ShowingThumbs||!IsActive){lens.Visibility=Visibility.Collapsed;return;}
  PositionLens(Mouse.GetPosition(area));
 }
 void PositionLens(Point p){
  if(p.X<pos.X||p.Y<pos.Y||p.X>pos.X+lastW||p.Y>pos.Y+lastH){lens.Visibility=Visibility.Collapsed;return;}
  double r=lens.Width/2,z=display.Power;
  magnified.Viewbox=new Rect(p.X-r/z,p.Y-r/z,2*r/z,2*r/z);
  lens.RenderTransform=new TranslateTransform(p.X-r,p.Y-r);
  lens.Visibility=Visibility.Visible;
 }
 void ToggleLens(){magnifier=!magnifier;WakePointer();UpdateLens();}
 void ClearView(){
  fadeTimer.Stop();cursorTimer.Stop();hud.Visibility=lens.Visibility=Visibility.Collapsed;
  if(pointerHidden){area.Cursor=null;pointerHidden=false;}
 }
 void SetupView(Canvas surface){
  magnified=new VisualBrush(surface){ViewboxUnits=BrushMappingMode.Absolute,Stretch=Stretch.Fill};
  lens.Fill=magnified;hud.Child=overlayText;
  Panel.SetZIndex(hud,10);Panel.SetZIndex(lens,20);area.Children.Add(hud);area.Children.Add(lens);
  fadeTimer.Tick+=(s,e)=>{fadeTimer.Stop();hud.Visibility=Visibility.Collapsed;};
  cursorTimer.Tick+=(s,e)=>{
   cursorTimer.Stop();
   if(IsActive&&full&&display.HidePointer&&Ready&&!ShowingThumbs&&!magnifier&&!area.IsMouseCaptured&&area.IsMouseOver&&!area.ContextMenu.IsOpen){
    pointerHidden=true;area.Cursor=Cursors.None;
   }
  };
  area.MouseMove+=(s,e)=>{WakePointer();UpdateLens();};
  area.MouseLeave+=(s,e)=>{WakePointer();UpdateLens();};
  area.PreviewMouseDown+=(s,e)=>WakePointer();
  Deactivated+=(s,e)=>{lens.Visibility=Visibility.Collapsed;WakePointer();};
  Activated+=(s,e)=>{WakePointer();UpdateLens();};
  Closed+=(s,e)=>ClearView();
  AddViewMenu();ApplyView();
 }
 void RememberPoint(double oldW,double oldH,double oldX,double oldY){
  if(!keepZoom||!display.KeepPoint||fit||oldW<=0||oldH<=0)return;
  var center=Center();
  pos.X=center.X-(center.X-oldX)/oldW*lastW;
  pos.Y=center.Y-(center.Y-oldY)/oldH*lastH;
  Layout(false);
 }
 Animation clip;
 int frameIndex;
 void StopClip(){
  if(play!=null){play.Stop();play=null;}
  clip=null;frameIndex=0;UpdateGifButton();ClearView();
 }
 void SetDelay(){
  play.Interval=TimeSpan.FromMilliseconds(Math.Max(10,clip.delays[frameIndex]/speeds[display.Speed]));
 }
 void Play(BitmapSource first){
  if(first==null||pair||!clips.TryGetValue(first,out clip))return;
  frameIndex=0;play=new DispatcherTimer();SetDelay();
  play.Tick+=(s,e)=>{if(s==play)ShowFrame(1);};play.Start();UpdateGifButton();
 }
 void ShowFrame(int direction){
  if(clip==null)return;
  frameIndex=(frameIndex+direction+clip.frames.Count)%clip.frames.Count;
  left.Source=clip.frames[frameIndex];SetDelay();
 }
 string ClipFormat(){return album==null?"":System.IO.Path.GetExtension(ShortName(album.files[index])).TrimStart('.').ToUpperInvariant();}
 void ClipInfo(){
  if(play==null)return;
  UpdateGifButton();
  status.Text=ClipFormat()+"    "+(play.IsEnabled?"▶":"Ⅱ")+"    "+(frameIndex+1)+" / "+clip.frames.Count+"    "+speedNames[display.Speed]+"    "+album.Label(index);
 }
 void PauseGif(){if(play==null)return;if(play.IsEnabled)play.Stop();else play.Start();ClipInfo();}
 void StepGif(int d){if(play==null)return;play.Stop();ShowFrame(d);ClipInfo();}
 void SetSpeed(int speed){
  display.Speed=Math.Max(0,Math.Min(4,speed));
  if(play!=null){SetDelay();ClipInfo();}
 }
 void FlipReading(){display.Rtl=!display.Rtl;if(!pair)Pair();ApplyReading();RefreshStars();}
 void AddViewMenu(){
  var extra=new MenuItem{Header=Lang.T("表示オプション","View options")};
  var gif=new MenuItem{Header=Lang.T("アニメーション操作","Animation playback")};
  area.ContextMenu.Items.Insert(1,extra);area.ContextMenu.Items.Insert(2,gif);
  var items=new Dictionary<int,MenuItem>();
  for(int n=48;n<shortcuts.Count;n++){
   int id=n;var cmd=shortcuts[id];
   items[id]=Command(n>=53&&n<=57?gif:extra,cmd.Title,Hint(n),cmd.Invoke);
   gestureItems[items[id]]=id;
  }
  var rates=new List<MenuItem>();
  for(int n=0;n<speeds.Length;n++){
   int k=n;rates.Add(Command(gif,speedNames[n],"",()=>SetSpeed(k)));
  }
  area.ContextMenu.Opened+=(s,e)=>{
   gif.IsEnabled=play!=null;
   items[48].IsChecked=display.Overlay==2||display.Overlay==1&&full;
   items[49].IsChecked=magnifier;items[50].IsChecked=display.Checkers;items[51].IsChecked=display.Rtl;
   items[53].Header=play!=null&&play.IsEnabled?Lang.T("一時停止","Pause"):Lang.T("再開","Resume");
   for(int i=0;i<rates.Count;i++)rates[i].IsChecked=i==display.Speed;
  };
 }
 void HelpKeys(){StopSlides();var w=BuildHelp();w.Owner=this;w.ShowDialog();}
 Window BuildHelp(){
  var root=new DockPanel{Margin=new Thickness(20)};
  var w=new Window{Title=Lang.T("キー操作一覧","Keyboard shortcuts"),Width=510,Height=Math.Min(640,SystemParameters.WorkArea.Height-24),WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=root,FontFamily=FontFamily,FontSize=14};
  var filter=new TextBox{Padding=new Thickness(6),Margin=new Thickness(0,6,0,10)};
  var head=new TextBlock{Text=Lang.T("操作名またはキーで検索  •  設定 → 操作で変更","Search by action or key  •  Edit in Settings → Controls")};
  var done=new Button{Content=Lang.T("閉じる","Close"),IsCancel=true,Height=32,Margin=new Thickness(0,10,0,0)};
  foreach(var el in new FrameworkElement[]{head,filter,done}){DockPanel.SetDock(el,el==done?Dock.Bottom:Dock.Top);root.Children.Add(el);}
  var list=new StackPanel();root.Children.Add(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  for(int n=0;n<=bindings.Length;n++){
   string name=n==bindings.Length?Lang.T("戻る・終了","Back / exit"):shortcuts[n].Title;
   string key=n==bindings.Length?"Esc":Hint(n);
   var row=new DockPanel{Tag=name+" "+key,Background=n%2==0?Paint("#F0EBFB"):Brushes.White,Height=32};
   var code=new TextBlock{Text=key==""?"—":key,FontWeight=FontWeights.SemiBold,Width=155,VerticalAlignment=VerticalAlignment.Center};
   DockPanel.SetDock(code,Dock.Right);row.Children.Add(code);row.Children.Add(new TextBlock{Text=name,Margin=new Thickness(10,0,0,0),VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis});list.Children.Add(row);
  }
  filter.TextChanged+=(s,e)=>{foreach(FrameworkElement row in list.Children)row.Visibility=row.Tag.ToString().IndexOf(filter.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0?Visibility.Visible:Visibility.Collapsed;};
  w.Loaded+=(s,e)=>filter.Focus();return w;
 }
}
