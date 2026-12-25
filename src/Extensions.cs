// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using P=System.IO.Path;
public partial class Viewer {
 Window PanelWindow(string title,int w,int h){
  return new Window{Owner=IsVisible?this:null,Title=title+"   ·   NASVIew",Width=Math.Min(w,SystemParameters.WorkArea.Width),Height=Math.Min(h,SystemParameters.WorkArea.Height),MinWidth=350,MinHeight=180,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Paint("#F7F6FC"),Foreground=Paint("#211C40"),FontSize=14,FontFamily=FontFamily};
 }
 Button Tool(string text,Action act){
  var b=new Button{Content=text,Padding=new Thickness(14,7,14,7),Margin=new Thickness(4),Background=Paint("#6630B7"),Foreground=Brushes.White,BorderThickness=new Thickness(0),Cursor=Cursors.Hand};
  b.IsEnabledChanged+=(s,e)=>b.Foreground=b.IsEnabled?Brushes.White:Brushes.DimGray;
  b.Click+=(s,e)=>act();return b;
 }
 void SetupExtras(ContextMenu open){
  var startShelf=Add(welcome,Lang.T("本棚・最近の項目","Library and recent items"),Lang.T("フォルダーや書庫を固定","Pin folders and archives"),Shelf);
  startShelf.HorizontalAlignment=HorizontalAlignment.Center;
  startShelf.IsVisibleChanged+=(s,e)=>startShelf.IsEnabled=!privateMode;
  var shelf=Command(open,Lang.T("本棚・最近の項目…","Library and recent items…"),"",Shelf);
  var backup=Command(open,Lang.T("お気に入りを書き出す…","Export favorites…"),"",BackupFavorites);
  open.Opened+=(s,e)=>shelf.IsEnabled=backup.IsEnabled=!privateMode;
  var menu=area.ContextMenu;
  var compare=Command(menu,Lang.T("画像を比較…","Compare images…"),"",CompareImages);
  var edit=Command(menu,Lang.T("切り抜き・形式変換…","Crop and convert…"),"",Crop);
  menu.Items.Remove(compare);menu.Items.Remove(edit);
  menu.Items.Insert(0,compare);menu.Items.Insert(1,edit);
  menu.Opened+=(s,e)=>{compare.IsEnabled=edit.IsEnabled=Ready;};
  var tools=new MenuItem{Header=Lang.T("画像ツール","Image tools")};
  open.Items.Add(tools);
  Command(tools,(string)compare.Header,"",CompareImages);Command(tools,(string)edit.Header,"",Crop);
  open.Opened+=(s,e)=>tools.IsEnabled=Ready;
  var config=new ContextMenu{FontFamily=FontFamily};
  Command(config,Lang.T("ツールバーを編集…","Edit toolbar…"),"",()=>{
   toolbarFocus=true;try{Options();}finally{toolbarFocus=false;}
  });
  bar.ContextMenu=config;
  var help=new MenuItem{IsEnabled=false,Header=Lang.T("右ドラッグ   ← 前   → 次   ↑ フィット   ↓ 一覧","Right drag   ← Prev   → Next   ↑ Fit   ↓ Grid")};
  menu.Items.Add(help);
  Point? start=null;
  area.PreviewMouseRightButtonDown+=(s,e)=>{start=Ready&&!ShowingThumbs?e.GetPosition(area):(Point?)null;};
  area.MouseLeave+=(s,e)=>start=null;
  area.PreviewMouseRightButtonUp+=(s,e)=>{
   if(!start.HasValue)return;
   var delta=e.GetPosition(area)-start.Value;start=null;
   int direction=Gesture(delta,RightFirst);if(!Ready||direction==0)return;
   e.Handled=true;StopSlides();
   if(Math.Abs(direction)==1)Move(direction);else if(direction==-2)Fit();else ShowThumbs(true);
  };
 }
 static int Gesture(Vector delta,bool rtl){
  if(Math.Max(Math.Abs(delta.X),Math.Abs(delta.Y))<52)return 0;
  if(Math.Abs(delta.X)>Math.Abs(delta.Y))return (delta.X>0?1:-1)*(rtl?-1:1);
  return delta.Y<0?-2:2;
 }
 bool toolbarFocus;
 void BackupFavorites(){
  if(privateMode||erased)return;
  StopSlides();
  var d=new SaveFileDialog{OverwritePrompt=false,Title=Lang.T("パス・グループ・照合情報を保存（画像は含みません）","Export paths, groups and hashes without images"),Filter="ZIP|*.zip",FileName="NASVIew-favorites-"+DateTime.Now.ToString("yyyyMMdd")+".zip"};
  if(d.ShowDialog(this)!=true)return;
  try{
   if(!d.FileName.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)||File.Exists(d.FileName))throw new IOException(Lang.T("新しい ZIP ファイル名を指定してください。","Choose a new ZIP file name."));
   int count=WriteFavorites(d.FileName);
   status.Text=Lang.T("お気に入りを書き出しました  ","Favorites exported  ")+count;
  }catch(Exception ex){MessageBox.Show(this,ex.Message,"NASVIew");}
 }
 int WriteFavorites(string fileName){
  if(privateMode||erased)throw new InvalidOperationException();
   Dictionary<string,string> map;var ids=LoadRecords(out map);LoadGroups();
   using(var buffer=new MemoryStream()){
    using(var z=new ZipArchive(buffer,ZipArchiveMode.Create,true)){
     foreach(string name in new[]{"favorites.txt","groups.txt"}){
      var path=Local(name);
      using(var output=z.CreateEntry(name).Open())if(File.Exists(path))using(var f=File.OpenRead(path))f.CopyTo(output);
     }
     using(var w=new StreamWriter(z.CreateEntry("index.tsv").Open(),System.Text.Encoding.UTF8)){
      w.WriteLine("Path\tBytes\tSHA256\tGroups");
      var tags=groups.SelectMany(g=>g.Value.Select(x=>new {Id=x,Name=g.Key})).ToLookup(x=>x.Id,x=>x.Name);
      foreach(string id in ids){
       string hash;map.TryGetValue(id,out hash);
       w.WriteLine(id.Replace('\t',' ')+"\t"+(hash??"\t")+"\t"+string.Join(", ",tags[id].Select(x=>x.Replace('\t',' '))));
      }
     }
    }
    buffer.Position=0;using(var outFile=new FileStream(fileName,FileMode.CreateNew,FileAccess.Write))buffer.CopyTo(outFile);
   }
   return ids.Count;
 }
 void Shelf(){
  if(privateMode)return;
  StopSlides();
  var w=PanelWindow(Lang.T("本棚","Library"),750,560);
  var root=new DockPanel{Margin=new Thickness(18),Background=w.Background};w.Content=root;
  var top=new WrapPanel();DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
  var hint=new TextBlock{Text=Lang.T("本棚を検索","Search library"),Margin=new Thickness(5,10,5,0),Foreground=Paint("#513985")};
  DockPanel.SetDock(hint,Dock.Top);root.Children.Add(hint);
  var searchBox=new TextBox{Padding=new Thickness(9),Margin=new Thickness(4,10,4,12),ToolTip=Lang.T("名前で検索","Filter by name")};
  DockPanel.SetDock(searchBox,Dock.Top);root.Children.Add(searchBox);
  var list=new ListBox{Margin=new Thickness(4),BorderThickness=new Thickness(0),Background=Brushes.White};ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);VirtualizingPanel.SetCacheLength(list,new VirtualizationCacheLength(0));root.Children.Add(list);
  ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
  var covers=new PreviewQueue();w.Closed+=(s,e)=>covers.closed=true;
  var pins=new List<string>();
  try{LoadGroups();if(File.Exists(Local("shelf.txt")))pins=Profile.SmallFile(Local("shelf.txt")).Take(200).ToList();}
  catch(Exception ex){MessageBox.Show(this,ex.Message);return;}
  Action refresh=()=>{
   list.Items.Clear();
   Action<string,string,Action> row=(label,text,action)=>{
    if(text.IndexOf(searchBox.Text,StringComparison.CurrentCultureIgnoreCase)<0)return;
    var panel=new StackPanel{Margin=new Thickness(9,5,9,6)};
    panel.Children.Add(new TextBlock{Text=label,Foreground=Paint("#6B28BD"),FontSize=12});
    panel.Children.Add(new TextBlock{Text=text,TextTrimming=TextTrimming.CharacterEllipsis,ToolTip=text,FontSize=15});
    list.Items.Add(new ListBoxItem{Content=ShelfRow(covers,text,panel,!label.StartsWith("★")),Tag=action,ToolTip=text,Uid=label.StartsWith("◆")?"pin":""});
   };
   foreach(string p in pins)row("◆   "+Lang.T("固定","Pinned"),p,()=>Open(p));
   foreach(var group in groups.Keys)row("★   "+Lang.T("お気に入り","Favorites"),group,()=>OpenGroup(group));
   foreach(string p in recent.Except(pins,StringComparer.OrdinalIgnoreCase))row(Lang.T("最近開いた項目","Recent"),p,()=>Open(p));
   if(list.Items.Count==0)list.Items.Add(new ListBoxItem{Content=Lang.T("フォルダーや書庫を追加すると、ここから開けます。","Pin folders and archives here for quick access."),IsEnabled=false,Padding=new Thickness(12)});
   else list.SelectedIndex=0;
  };
  Action launch=()=>{var item=list.SelectedItem as ListBoxItem;if(item!=null&&item.Tag is Action){w.Close();((Action)item.Tag)();}};
  Action<string,bool> pin=(p,remove)=>{
   var copy=pins.ToList();copy.RemoveAll(x=>SameId(x,p));if(!remove)copy.Insert(0,p);
   if(copy.Count>200){MessageBox.Show(w,Lang.T("固定は200件までです。","Limit of 200 pins."));return;}
   try{AtomicText(Local("shelf.txt"),copy.ToArray());pins=copy;searchBox.Clear();refresh();}catch(Exception ex){MessageBox.Show(w,ex.Message);}
  };
  top.Children.Add(Tool(Lang.T("＋ フォルダー","＋ Folder"),()=>{
   using(var dlg=new System.Windows.Forms.FolderBrowserDialog{ShowNewFolderButton=false})if(dlg.ShowDialog()==System.Windows.Forms.DialogResult.OK)pin(dlg.SelectedPath,false);
  }));
  top.Children.Add(Tool(Lang.T("＋ 書庫","＋ Archive"),()=>{
   var dlg=new OpenFileDialog{Filter="ZIP / CBZ / 7Z / RAR / CBR / PDF|*.zip;*.cbz;*.7z;*.rar;*.cbr;*.pdf"};if(dlg.ShowDialog(w)==true)pin(dlg.FileName,false);
  }));
  var unpin=Tool(Lang.T("固定解除","Unpin"),()=>{
   var item=list.SelectedItem as ListBoxItem;
   if(item==null||item.Uid!="pin"||!(item.Content is StackPanel))return;
   string text=(string)item.ToolTip;if(pins.Contains(text))pin(text,true);
  });top.Children.Add(unpin);list.SelectionChanged+=(s,e)=>unpin.IsEnabled=list.SelectedItem!=null&&((ListBoxItem)list.SelectedItem).Uid=="pin";unpin.IsEnabled=false;
  top.Children.Add(Tool(Lang.T("開く","Open"),launch));
  list.MouseDoubleClick+=(s,e)=>{if(e.OriginalSource is DependencyObject&&ItemsControl.ContainerFromElement(list,e.OriginalSource as DependencyObject)!=null)launch();};
  w.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter&&!(e.OriginalSource is Button)){e.Handled=true;launch();}else if(e.Key==Key.Escape)w.Close();};
  searchBox.TextChanged+=(s,e)=>refresh();refresh();w.ShowDialog();
 }

 void CompareImages(){
  if(!Ready)return;
  StopSlides();
  BuildComparison().ShowDialog();
 }
 Window BuildComparison(){
  var source=Oriented((BitmapSource)left.Source);
  var w=PanelWindow(Lang.T("画像を比較","Compare images"),1120,720);
  var root=new DockPanel{Background=w.Background};w.Content=root;
  var tools=new WrapPanel{Margin=new Thickness(8)};DockPanel.SetDock(tools,Dock.Top);root.Children.Add(tools);
  var columns=new Grid{Background=Paint("#15162A")};root.Children.Add(columns);
  var images=new Image[2];var labels=new TextBlock[2];
  var zooms=new ScaleTransform[2];
  var pans=new TranslateTransform[2];var boxes=new Grid[2];
  double factor=1,px=0,py=0;
  Action sync=()=>{
   double limit=(factor-1)*.5;
   px=Math.Max(-limit,Math.Min(limit,px));py=Math.Max(-limit,Math.Min(limit,py));
   for(int k=0;k<2;k++)if(boxes[k]!=null){
    zooms[k].ScaleX=zooms[k].ScaleY=factor;
    pans[k].X=px*boxes[k].ActualWidth;pans[k].Y=py*boxes[k].ActualHeight;
   }
  };
  for(int n=0;n<2;n++){
   columns.ColumnDefinitions.Add(new ColumnDefinition());
   var panel=new DockPanel{Margin=new Thickness(1),Background=Paint("#101215")};Grid.SetColumn(panel,n);columns.Children.Add(panel);
   labels[n]=new TextBlock{Foreground=Brushes.White,Margin=new Thickness(12),TextTrimming=TextTrimming.CharacterEllipsis};
   DockPanel.SetDock(labels[n],Dock.Bottom);panel.Children.Add(labels[n]);
   var box=boxes[n]=new Grid{ClipToBounds=true,Background=Brushes.Transparent};panel.Children.Add(box);
   images[n]=new Image{Stretch=Stretch.Uniform,RenderTransformOrigin=new Point(.5,.5),RenderTransform=zooms[n]=new ScaleTransform(1,1)};
   var transform=new TransformGroup();transform.Children.Add(zooms[n]);transform.Children.Add(pans[n]=new TranslateTransform());
   images[n].RenderTransform=transform;box.Children.Add(images[n]);box.SizeChanged+=(s,e)=>sync();
   Point anchor=new Point();
   box.MouseLeftButtonDown+=(s,e)=>{
    if(e.ClickCount==2){factor=1;sync();return;}
    anchor=e.GetPosition(box);box.CaptureMouse();box.Cursor=Cursors.SizeAll;
   };
   box.MouseLeftButtonUp+=(s,e)=>box.ReleaseMouseCapture();
   box.LostMouseCapture+=(s,e)=>box.Cursor=null;
   box.MouseWheel+=(s,e)=>{
    var p=e.GetPosition(box);double old=factor;
    factor=Math.Max(1,Math.Min(16,factor*Math.Pow(1.2,e.Delta/120.0)));
    px+=(p.X/box.ActualWidth-.5-px)*(1-factor/old);
    py+=(p.Y/box.ActualHeight-.5-py)*(1-factor/old);sync();e.Handled=true;
   };
   box.MouseMove+=(s,e)=>{
    if(!box.IsMouseCaptured)return;
    var p=e.GetPosition(box);px+=(p.X-anchor.X)/box.ActualWidth;py+=(p.Y-anchor.Y)/box.ActualHeight;anchor=p;sync();
   };
  }
  images[0].Source=source;labels[0].Text="A    "+album.Label(index);
  Action<double> zoomTo=n=>{factor=Math.Max(1,Math.Min(16,n));sync();};
  w.MouseWheel+=(s,e)=>zoomTo(factor*Math.Pow(1.2,e.Delta/120.0));
  int token=0;var queue=new System.Threading.SemaphoreSlim(1,1);
  Action<Album,int> load=async (a,i)=>{
   int ticket=++token;labels[1].Text=Lang.T("読み込み中…","Loading…");images[1].Source=null;
   try{
    await queue.WaitAsync();
    BitmapSource b;
    try{
     if(ticket!=token||!w.IsVisible)return;
     b=await System.Threading.Tasks.Task.Run(()=>{using(new Request(()=>System.Threading.Volatile.Read(ref token)!=ticket))return a.DecodeAt(i,false);});
    }finally{queue.Release();}
    if(ticket!=token||!w.IsVisible)return;
    images[1].Source=b;labels[1].Text="B    "+a.Label(i);
   }catch(Exception ex){if(ticket==token)labels[1].Text=ReadFailure(ex)??ex.Message;}
  };
  var current=album;int other=index;
  Action<int> step=delta=>{other=(other+delta+current.files.Length)%current.files.Length;load(new Album{zip=current.zip,pdf=current.pdf,inner=current.inner,innerKey=current.innerKey,route=current.route,files=new[]{current.files[other]}},0);};
  tools.Children.Add(Tool(Lang.T("比較画像を選ぶ…","Choose B…"),()=>{
   var d=new OpenFileDialog{Filter="Images|*.jpg;*.jpeg;*.jfif;*.png;*.bmp;*.gif;*.tif;*.tiff;*.ico;*.webp;*.heic;*.heif;*.avif;*.psd;*.jxl;*.cr2;*.cr3;*.dng;*.nef;*.arw;*.raf;*.rw2;*.orf"};
   if(d.ShowDialog(w)==true)load(new Album{files=new[]{d.FileName}},0);
  }));
  tools.Children.Add(Tool("◀ B",()=>step(-1)));tools.Children.Add(Tool("B ▶",()=>step(1)));
  tools.Children.Add(Tool(Lang.T("フィット","Fit"),()=>zoomTo(1)));
  tools.Children.Add(new TextBlock{Text=Lang.T("ホイールで拡大・ドラッグで同期移動  /  ← → で B を変更","Wheel to zoom · Drag to pan both · ← → to change B"),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8)});
  w.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)w.Close();if(e.Key==Key.Left||e.Key==Key.Right){e.Handled=true;step(e.Key==Key.Left?-1:1);}};
  w.Closed+=(s,e)=>++token;
  w.Loaded+=(s,e)=>{if(current.files.Length>1)step(1);else labels[1].Text=Lang.T("比較画像を選んでください","Choose image B");};
  return w;
 }
 static Int32Rect Pixels(Rect pick,double w,double h,int x,int y){
  int l=Math.Max(0,Math.Min(x-1,(int)Math.Floor(pick.Left*x/w))),t=Math.Max(0,Math.Min(y-1,(int)Math.Floor(pick.Top*y/h)));
  return new Int32Rect(l,t,Math.Max(1,Math.Min(x,(int)Math.Ceiling(pick.Right*x/w))-l),Math.Max(1,Math.Min(y,(int)Math.Ceiling(pick.Bottom*y/h))-t));
 }
 static void EncodeCopy(BitmapSource image,Int32Rect rect,string file){
  string ext=P.GetExtension(file).ToLowerInvariant();
  BitmapEncoder encoder;
  if(ext==".png")encoder=new PngBitmapEncoder();
  else if(ext==".jpg"||ext==".jpeg")encoder=new JpegBitmapEncoder{QualityLevel=94};
  else if(ext==".bmp")encoder=new BmpBitmapEncoder();else throw new InvalidDataException();
  encoder.Frames.Add(BitmapFrame.Create(new CroppedBitmap(image,rect)));
  using(var f=new FileStream(file,FileMode.CreateNew,FileAccess.Write))encoder.Save(f);
 }
 void Crop(){
  if(!Ready)return;
  StopSlides();
  var b=Oriented((BitmapSource)left.Source);
  var w=PanelWindow(Lang.T("切り抜き・形式変換","Crop and convert"),980,700);
  var root=new DockPanel{Background=w.Background};w.Content=root;
  var actions=new WrapPanel{Margin=new Thickness(10)};DockPanel.SetDock(actions,Dock.Top);root.Children.Add(actions);
  var board=new Grid{Background=Paint("#111322")};root.Children.Add(board);
  var frame=new Grid{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Cursor=Cursors.Cross};
  board.Children.Add(frame);frame.Children.Add(new Image{Source=b,Stretch=Stretch.Fill});
  var overlay=new Canvas{Background=Brushes.Transparent,ClipToBounds=true};frame.Children.Add(overlay);
  var outline=new Border{BorderBrush=Brushes.White,BorderThickness=new Thickness(2),Background=Paint("#347A32FF")};overlay.Children.Add(outline);
  var size=new TextBlock{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8)};
  var box=new Int32Rect(0,0,b.PixelWidth,b.PixelHeight);
  Action render=()=>{
   outline.Visibility=box.Width==b.PixelWidth&&box.Height==b.PixelHeight?Visibility.Hidden:Visibility.Visible;
   size.Text=box.Width+" × "+box.Height+" px";
   if(double.IsNaN(frame.Width))return;
   Canvas.SetLeft(outline,box.X*frame.Width/b.PixelWidth);Canvas.SetTop(outline,box.Y*frame.Height/b.PixelHeight);
   outline.Width=box.Width*frame.Width/b.PixelWidth;outline.Height=box.Height*frame.Height/b.PixelHeight;
  };
  board.SizeChanged+=(s,e)=>{double scale=Math.Min(board.ActualWidth/b.PixelWidth,board.ActualHeight/b.PixelHeight);frame.Width=scale*b.PixelWidth;frame.Height=scale*b.PixelHeight;render();};
  Point start=new Point();
  overlay.MouseLeftButtonDown+=(s,e)=>{start=e.GetPosition(overlay);overlay.CaptureMouse();};
  overlay.MouseMove+=(s,e)=>{if(overlay.IsMouseCaptured&&frame.Width>0&&frame.Height>0){box=Pixels(new Rect(start,e.GetPosition(overlay)),frame.Width,frame.Height,b.PixelWidth,b.PixelHeight);render();}};
  overlay.MouseLeftButtonUp+=(s,e)=>overlay.ReleaseMouseCapture();
  actions.Children.Add(Tool(Lang.T("コピーを保存…","Save copy…"),()=>{
   var d=new SaveFileDialog{Filter="PNG|*.png|JPEG|*.jpg|BMP|*.bmp",FileName="NASVIew-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"),OverwritePrompt=false};
   if(d.ShowDialog(w)!=true)return;
   try{if(File.Exists(d.FileName))throw new IOException(Lang.T("上書きできません。別の名前を指定してください。","Choose a new name. Overwriting is disabled."));EncodeCopy(b,box,d.FileName);w.Close();status.Text=d.FileName;}
   catch(Exception ex){MessageBox.Show(w,ex.Message,"NASVIew");}
  }));
  actions.Children.Add(Tool(Lang.T("選択解除","Reset"),()=>{box=new Int32Rect(0,0,b.PixelWidth,b.PixelHeight);render();}));
  actions.Children.Add(size);actions.Children.Add(new TextBlock{Text=Lang.T("ドラッグで範囲選択。未選択なら画像全体を保存","Drag to crop, or save the whole image."),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(6)});
  w.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)w.Close();};w.ShowDialog();
 }
}


