// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
[assembly:System.Reflection.AssemblyTitle("NASVIew")]
[assembly:System.Reflection.AssemblyProduct("NASVIew")]
[assembly:System.Reflection.AssemblyVersion("0.37.0.0")]

public partial class Viewer:Window {
 [STAThread] public static void Main(string[] args){
  if(!NativeSafety.Initialize()){MessageBox.Show(Lang.T("Windows の DLL 検索設定を初期化できません。","Could not initialize the Windows DLL search path."));return;}
  if(args.Length==1&&args[0]=="--pdf-render-36"){ServeDocument();return;}
  if(Array.IndexOf(args,"--portable")>=0)Profile.Portable=true;
  var app=new Application();
  int first=0;bool startPrivate=false;
  while(first<args.Length){
   if(args[first]=="--portable"||args[first]=="--new"){first++;continue;}
   if(args[first]=="--en")Lang.Set(2);
   else if(args[first]=="--ja")Lang.Set(1);
   else if(args[first]=="--private")startPrivate=true;
   else break;
   first++;
  }
  var v=new Viewer(true);
  if(v.reuseWindow&&!startPrivate&&Array.IndexOf(args,"--new")<0){
   string request=null;
   if(args.Length>first)try{request=System.IO.Path.GetFullPath(args[first]);}catch{return;}
   if(SingleWindow.Forward(request))return;
  }
  // Construct the visual tree only if no existing instance accepted the request.
  v.BuildWindow();
  if(startPrivate)v.TogglePrivate();
  AppDomain.CurrentDomain.UnhandledException+=(sender,error)=>{
   if(error.IsTerminating)v.RecordFailure(error.ExceptionObject as Exception);
  };
  // Startup runs on the UI dispatcher. Queue the normal scan and decode before
  // Show, so initial layout overlaps I/O. Consent callbacks run on this same
  // dispatcher after Show returns. No speculative access before forwarding.
  if(args.Length>first){
   app.Startup+=(s,e)=>{v.Open(args[first]);v.Show();};
   app.Run();return;
  }
  app.Run(v);
 }
 [DllImport("shlwapi.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int StrCmpLogicalW(string a,string b);
 static readonly HashSet<string> formats=new HashSet<string>(StringComparer.OrdinalIgnoreCase){".jpg",".jpeg",".jfif",".png",".gif",".tif",".tiff",".bmp",".webp",".heic",".heif",".avif",".jxl",".psd",".cr2",".cr3",".nef",".arw",".dng",".rw2",".orf",".raf",".ico"};
 static bool Picture(string p){
  int dot=p.LastIndexOf('.');
  return dot>=0&&p.Length-dot<=5&&formats.Contains(p.Substring(dot));
 }
 class AlbumLimitException:Exception{}
 class Album {
  public static Book OpenZip(string path){
   return Book.Read(path);
  }
  public int readerEdge;
  public bool remote;
  // A cache hit is revalidated on foreground Read; avoid duplicate network requests while prefetching.
  public bool Cached(int i){return cache.ContainsKey(i);}
  public PdfBook pdf;
  public string zip,innerKey;public string[] route;public ZipArchive inner;
  public string[] files;
  public int start;
  public bool favorites;
  public string root;
  // A vertical bar cannot occur in a Windows file path. Split only at the first one.
  public bool Archived(int i){return zip!=null||files[i].IndexOf('|')>=0;}
  public string Label(int i){
   string name=files[i];
   if(favorites)return "★  "+name.Replace("|","  /  ");
   if(zip!=null)return System.IO.Path.GetFileName(zip)+"  /  "+(route==null?"":string.Join("  /  ",route)+"  /  ")+name;
   if(root==null)return System.IO.Path.GetFileName(name);
   return name.Substring(root.Length).Replace("|","  /  ");
  }
  ArchiveIndex indexCache;
  ArchiveIndex DirectoryIndex {
   get{
    if(indexCache==null)System.Threading.Interlocked.CompareExchange(ref indexCache,new ArchiveIndex(),null);
    return indexCache;
   }
  }
  static string[] Names(string path,ArchiveIndex cache,Func<bool> cancelled){
   if(!External(path)){
    try{
     if(cache!=null)return cache.Access(path,z=>{var files=Entries(z,cancelled);if(files.Length==0&&z.Entries.Any(e=>Inner(e.FullName)))throw new BrowseInner();return files;});
     using(var z=CheckedZip(path))return Entries(z,cancelled);
    }catch(EncryptedBook){}
   }
   using(var book=Book.ExternalRead(path,cancelled))return book.Names();
  }
  static string[] Entries(ZipArchive z,Func<bool> cancelled){
   var names=new List<string>();
   {
    foreach(var entry in z.Entries){
     if(cancelled())throw new OperationCanceledException();
     string name=entry.FullName;
     if(!name.StartsWith("__MACOSX/")&&Picture(name))names.Add(name);
    }
   }
   return names.ToArray();
  }
  static readonly IComparer<string> natural=Comparer<string>.Create(StrCmpLogicalW);
  public static void NaturalSort(string[] names,string[] paths){
   for(int i=1;i<names.Length;i++){
    if(StrCmpLogicalW(names[i-1],names[i])<=0)continue;
    if(ReferenceEquals(names,paths))Array.Sort(names,natural);else Array.Sort(names,paths,natural);
    return;
   }
  }
  const int AlbumLimit=400000;
  static void AddPath(List<string> list,string path){
   if(list.Count>=AlbumLimit)throw new AlbumLimitException();
   list.Add(path);
  }
  static string[] Walk(string root,int limit,bool includeZip,Func<bool> cancelled){
   var pending=new Stack<Tuple<string,int>>();
   var found=new List<string>();
   pending.Push(Tuple.Create(root,0));
   while(pending.Count>0){
    if(cancelled())throw new OperationCanceledException();
    var node=pending.Pop();
    var children=new List<string>();
    var batch=new List<string>();
    try{
     foreach(var file in Directory.EnumerateFiles(node.Item1)){
      if(cancelled())throw new OperationCanceledException();
      if(Picture(file)||(includeZip&&ArchiveFile(file)))AddPath(batch,file);
     }
     if(limit<0||node.Item2<limit){
      foreach(var folder in new DirectoryInfo(node.Item1).EnumerateDirectories()){
       if(cancelled())throw new OperationCanceledException();
       if((folder.Attributes&FileAttributes.ReparsePoint)==0)children.Add(folder.FullName);
      }
     }
    }catch(UnauthorizedAccessException){if(node.Item2==0)throw;}
     catch(IOException){if(node.Item2==0)throw;}
    string[] paths=batch.ToArray();
    var names=Array.ConvertAll(paths,x=>x.Substring(x.LastIndexOf((char)92)+1));
    if(cancelled())throw new OperationCanceledException();
    NaturalSort(names,paths);
    foreach(string path in paths){
     if(cancelled())throw new OperationCanceledException();
     if(!ArchiveFile(path)){AddPath(found,path);continue;}
     try{
      string[] entries=Names(path,null,cancelled);
      NaturalSort(entries,entries);
      foreach(string name in entries)AddPath(found,path+"|"+name);
     }catch(InvalidDataException){}catch(IOException){}catch(UnauthorizedAccessException){}
      catch(ArgumentException){}catch(NotSupportedException){}
    }
    children.Sort(StrCmpLogicalW);
    for(int j=children.Count-1;j>=0;j--)pending.Push(Tuple.Create(children[j],node.Item2+1));
   }
   return found.ToArray();
  }
  public static Album Scan(string p,int limit,bool includeZip,Func<bool> cancelled){
   p=System.IO.Path.GetFullPath(p);
   var a=new Album{remote=NetworkPath(p)};
   bool dir=(File.GetAttributes(p)&FileAttributes.Directory)!=0;
   if(!dir&&IsPdf(p))return PdfBook.Open(p,cancelled);
   if(!dir&&ArchiveFile(p)){
    a.zip=p;
    a.files=Names(p,a.DirectoryIndex,cancelled);
   }else{
    if(!dir&&!Picture(p))throw new FileNotFoundException();
    if(dir){
     a.root=p.TrimEnd((char)92)+(char)92;
     a.files=Walk(p,limit,includeZip,cancelled);
     return a;
    }
    var list=new List<string>();
    foreach(string file in Directory.EnumerateFiles(System.IO.Path.GetDirectoryName(p))){
     if(cancelled())throw new OperationCanceledException();
     if(Picture(file))AddPath(list,file);
    }
    a.files=list.ToArray();
    if(a.files.Length>AlbumLimit)throw new AlbumLimitException();
   }
   if(a.files.Length==0)throw new InvalidDataException(Lang.T("対応する画像がありません。","No supported images found."));
   string[] names=a.zip==null?Array.ConvertAll(a.files,System.IO.Path.GetFileName):a.files;
   NaturalSort(names,a.files);
   if(a.zip==null){
    a.start=Array.FindIndex(a.files,x=>string.Equals(x,p,StringComparison.OrdinalIgnoreCase));
    if(a.start<0)throw new FileNotFoundException();
   }
   return a;
  }
  // Accessed only by the single decode worker.
  Dictionary<int,BitmapSource> cache=new Dictionary<int,BitmapSource>();
  long maxBytes=160L<<20;
  int slots=3;
  long cachedBytes,rawBudget;
  int neighbours=1;
  readonly BlockWindow window=new BlockWindow();
  bool solidPage;
  readonly HashSet<int> solidSlots=new HashSet<int>();
  public bool SolidPage{get{return solidPage;}}
  readonly Dictionary<int,long> touched=new Dictionary<int,long>();
  long clock;
  public void Configure(long budget,int distance,bool extended){
   neighbours=budget>0?distance:0;
   rawBudget=extended&&neighbours>0?Math.Min(16L<<20,budget/6):0;
   window.Trim(rawBudget);
   Trim(budget-rawBudget,extended?Math.Max(3,distance):distance);
  }
  void Evict(int i){
   BitmapSource old;
   if(cache.TryGetValue(i,out old)){long cost=Cost(old);cachedBytes-=cost;System.Threading.Interlocked.Add(ref discarded,cost);cache.Remove(i);touched.Remove(i);solidSlots.Remove(i);}
  }
  public void Trim(long limit,int distance){
   maxBytes=limit;slots=Math.Max(3,2*distance+1);
   while(cache.Count>slots||cachedBytes>limit)DropOldest();
   if(limit==0){rawBudget=0;window.Trim(0);stamps.Clear();imageBytes.Clear();}
  }
  void DropOldest(){
   int old=-1;long oldest=long.MaxValue;
   foreach(var p in touched)if(p.Value<oldest){old=p.Key;oldest=p.Value;}
   if(old<0)throw new InvalidOperationException();
   Evict(old);
  }
  Dictionary<int,string> stamps=new Dictionary<int,string>();
  public string StampAt(int i){string value;return stamps.TryGetValue(i,out value)?value:null;}
  BitmapSource primed;
  public void Prime(){primed=DecodeAt(0,false);}
  public void Seed(Album one){
   if(one.primed!=null&&start>=0&&start<files.Length&&one.files[0]==files[start]){
    primed=one.primed;one.primed=null;imageBytes[start]=one.ByteCount(0);stamps[start]=one.StampAt(0);
   }
  }
  public BitmapSource Read(int i){
   BitmapSource b;
   if(cache.TryGetValue(i,out b)){
    if(inner!=null||pdf!=null){touched[i]=++clock;return b;}
    string file=files[i];int marker=file.IndexOf('|');
    if(zip!=null)file=zip;else if(marker>=0)file=file.Substring(0,marker);
    using(var f=File.OpenRead(file))if(StampAt(i)==NativeSafety.Stamp(f)){touched[i]=++clock;solidPage=solidSlots.Contains(i);return b;}
    Evict(i);
   }
   if(imageBytes.Count>slots+3)foreach(int old in imageBytes.Keys.Where(x=>!cache.ContainsKey(x)).ToArray()){
    stamps.Remove(old);imageBytes.Remove(old);
   }
   b=null;
   solidPage=false;
   if(primed!=null){
    var ready=primed;primed=null;
    if(i==start)using(var file=File.OpenRead(files[i]))if(StampAt(i)==NativeSafety.Stamp(file))b=ready;
   }
   if(b==null)b=DecodeAt(i,false);
   long bytes=Cost(b);
   if(bytes<=maxBytes){
    while(cache.Count>=slots||cachedBytes+bytes>maxBytes)
    {
     DropOldest();
    }
    cache[i]=b;if(solidPage)solidSlots.Add(i);touched[i]=++clock;cachedBytes+=bytes;
   }
   return b;
  }
  static long Cost(BitmapSource b){Animation a;int frames=clips.TryGetValue(b,out a)?a.frames.Count:1;return frames* (long)b.PixelWidth*b.PixelHeight*Math.Max(4,(b.Format.BitsPerPixel+7)/8);}
  Dictionary<int,long> imageBytes=new Dictionary<int,long>();
  public long ByteCount(int i){long n;return imageBytes.TryGetValue(i,out n)?n:0;}
  public BitmapSource DecodeAt(int i,bool small){
   if(pdf!=null)return pdf.Render(files[i],small?288:readerEdge>0?readerEdge:2400);
   BitmapSource b;
   string archive=zip,name=files[i];
   int marker=name.IndexOf('|');
   if(archive==null&&marker>=0){
    archive=name.Substring(0,marker);name=name.Substring(marker+1);
   }
   if(!small)solidPage=false;
   if(archive==null){
    using(var f=new FileStream(files[i],FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan)){
     if(!small&&readerEdge==0){stamps[i]=NativeSafety.Stamp(f);imageBytes[i]=f.Length;}
     b=DecodeFile(f,small,name);
    }
   }else{
    using(var m=ReadPage(archive,name,i,small)){
     if(!small&&readerEdge==0)imageBytes[i]=m.Length;
     using(var view=new ReadView(m))b=DecodeFile(view,small,name);
     if(m is ZipScratch){
      var bytes=m.GetBuffer();
      m.SetLength(0);
      System.Threading.Interlocked.Exchange(ref scratch,new WeakReference(bytes));
     }else{m.SetLength(0);m.Capacity=0;}
    }
   }
   return b;
  }
  // Weak, album-local scratch. Each concurrent reader takes exclusive ownership.
  sealed class ReadView:Stream {
   Stream source;
   public ReadView(Stream data){source=data;}
   protected override void Dispose(bool disposing){source=null;base.Dispose(disposing);}
   public override bool CanRead{get{return source!=null;}}
   public override bool CanSeek{get{return source!=null;}}
   public override bool CanWrite{get{return false;}}
   public override long Length{get{return source.Length;}}
   public override long Position{get{return source.Position;}set{source.Position=value;}}
   public override int Read(byte[] b,int off,int n){return source.Read(b,off,n);}
   public override long Seek(long off,SeekOrigin origin){return source.Seek(off,origin);}
   public override void Flush(){}
   public override void Write(byte[] b,int off,int n){throw new NotSupportedException();}
   public override void SetLength(long n){throw new NotSupportedException();}
  }
  sealed class ZipScratch:MemoryStream {
   public ZipScratch(byte[] bytes,int size):base(bytes,0,size,true,true){}
  }
  WeakReference scratch;
  public MemoryStream ReadPage(string path,string name,int i,bool small){
   if(inner!=null)lock(inner){return Unpack(inner.GetEntry(name));}
   if(!External(path))try{
    return DirectoryIndex.Access(path,z=>{
     if(!small&&readerEdge==0)stamps[i]=DirectoryIndex.Identity;
     var entry=z.GetEntry(name);
     if(small||entry==null||entry.Length>MaxEntry||entry.Length<1||entry.Length>(1L<<20))return Unpack(entry);
     var prior=System.Threading.Interlocked.Exchange(ref scratch,null);
     var bytes=prior==null?null:prior.Target as byte[];
     if(bytes==null||bytes.Length<entry.Length)bytes=new byte[((int)entry.Length+65535)&~65535];
     int size=(int)entry.Length,offset=0;
     using(var input=entry.Open()){
      while(offset<size){
       int n=input.Read(bytes,offset,Math.Min(65536,size-offset));
       if(n==0)throw Limit();
       offset+=n;
      }
      if(input.ReadByte()!=-1)throw Limit();
     }
     return new ZipScratch(bytes,size);
    });
   }catch(EncryptedBook){}
   using(var book=Book.ExternalRead(path,()=>false)){
    if(!small&&readerEdge==0)stamps[i]=book.Stamp;
    var entry=book.GetEntry(name);
    if(!small)solidPage=entry!=null&&entry.Solid;
    return window.Read(book,path,entry,rawBudget,neighbours,small);
   }
  }
  public BitmapSource DecodeFile(Stream f,bool small,string name){
   if(!small&&readerEdge==0&&name.Length>5&&name[name.Length-5]=='.'&&f.Length<=128L<<20&&(name.EndsWith(".webp",StringComparison.OrdinalIgnoreCase)||name.EndsWith(".avif",StringComparison.OrdinalIgnoreCase))){
    try{bool webp=name.EndsWith(".webp",StringComparison.OrdinalIgnoreCase);
     if(Sequence.Animated(f,webp)){
      var motion=RuntimeMedia.Motion(f,webp);
      if(motion==null&&!webp)motion=Sequence.Independent(f);
      if(motion!=null)return motion;
     }
    }
    catch(OperationCanceledException){throw;}catch{}finally{f.Position=0;}
   }
   if(name.Length>=4&&name[name.Length-4]=='.'&&(name[name.Length-1]=='d'||name[name.Length-1]=='D')&&name.EndsWith(".psd",StringComparison.OrdinalIgnoreCase))return Psd(f,small?288:readerEdge);return Decode(f,small);}
  BitmapSource Decode(Stream f,bool small){
   if(f.Length<1||f.Length>MaxImage)throw new InvalidDataException(Lang.T("空の画像または256 MiBを超えるファイルです。別の画像を選んでください。","Empty image or file over 256 MiB. Choose another image."));
   var header=BitmapFrame.Create(f,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
   CheckImage(header.PixelWidth,header.PixelHeight,header.Format.BitsPerPixel);
   if(!small&&readerEdge==0&&header.Decoder is GifBitmapDecoder){
    try{var gif=Gif(f);if(gif!=null)return gif;}catch{}
   }
   int o=1;
   try{
    var meta=header.Metadata as BitmapMetadata;
    if(meta!=null)o=Convert.ToInt32(meta.GetQuery("/app1/ifd/{ushort=274}"));
   }catch{}
   if(!small&&operation!=null&&operation.PreviewOwner!=null&&!operation.Stop()){
    operation.PreviewOwner.Progressive(f,header,o,operation.PreviewToken);
    if(operation.Stop())throw new OperationCanceledException();
   }
   f.Position=0;
   var img=new BitmapImage();
   img.BeginInit();
   img.CacheOption=BitmapCacheOption.OnLoad;img.StreamSource=f;
   if(readerEdge>0&&Math.Max(header.PixelWidth,header.PixelHeight)>readerEdge){
    if(header.PixelWidth>=header.PixelHeight)img.DecodePixelWidth=readerEdge;else img.DecodePixelHeight=readerEdge;
   }else if(small&&Math.Max(header.PixelWidth,header.PixelHeight)>288){
    if(header.PixelWidth>=header.PixelHeight)img.DecodePixelWidth=288;else img.DecodePixelHeight=288;
   }
   img.EndInit();
   CheckImage(img.PixelWidth,img.PixelHeight,img.Format.BitsPerPixel);
   BitmapSource b=img;
   if(o>=2&&o<=8){
    var t=new TransformGroup();
    if(o==2||o==4||o==5||o==7)t.Children.Add(new ScaleTransform(-1,1));
    t.Children.Add(new RotateTransform(new[]{0,0,0,180,180,270,90,90,270}[o]));
    b=new TransformedBitmap(img,t);
   }
   if(small){
    var converted=new FormatConvertedBitmap(b,PixelFormats.Pbgra32,null,0);
    if(converted.PixelWidth>288||converted.PixelHeight>288)throw new InvalidDataException();
    int stride=converted.PixelWidth*4;
    byte[] pixels=new byte[stride*converted.PixelHeight];
    converted.CopyPixels(pixels,stride,0);
    b=BitmapSource.Create(converted.PixelWidth,converted.PixelHeight,96,96,PixelFormats.Pbgra32,null,pixels,stride);
   }
   b.Freeze();return b;
  }
 }
 static readonly Dictionary<string,Brush> paints=new Dictionary<string,Brush>();
 static Brush Paint(string c){
  Brush brush;
  if(!paints.TryGetValue(c,out brush)){
   brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(c));brush.Freeze();
   if(paints.Count<128)paints[c]=brush;
  }
  return brush;
 }
 Grid area=new Grid{Background=Paint("#101215"),ClipToBounds=true};
 StackPanel strip=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top};
 StackPanel bar=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
 Border footer=new Border{Background=Paint(Navy)};
 TextBlock status=new TextBlock{Margin=new Thickness(14,6,14,6),TextTrimming=TextTrimming.CharacterEllipsis};
 StackPanel welcome=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
 TextBlock notice=new TextBlock{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
 Image left=new Image(),right=new Image();
 TranslateTransform pos=new TranslateTransform();
 Button spread;
 Album album;
 int index,version;
 bool pair,full,fit=true;
 WindowState previous;
 double zoom=1;
 Point drag;
 Task worker=Task.FromResult(0);
 ControlTemplate sharedTemplate;
 static ControlTemplate MakeTemplate(){
  var border=new FrameworkElementFactory(typeof(Border));
  border.SetValue(Border.CornerRadiusProperty,new CornerRadius(5));
  border.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
  border.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Control.PaddingProperty));
  border.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
  return new ControlTemplate(typeof(Button)){VisualTree=border};
 }
 Button Add(Panel p,string title,string tip,Action act,bool primary=false){
  var b=new Button{Content=title,ToolTip=tip,Background=Brushes.Transparent,Foreground=Foreground,BorderThickness=new Thickness(0),Padding=new Thickness(12,7,12,7),Margin=new Thickness(2,4,2,4),Focusable=false,Cursor=Cursors.Hand};
  b.Template=sharedTemplate??(sharedTemplate=MakeTemplate());
  Brush normal=primary?Paint(Accent):Brushes.Transparent;
  b.Background=normal;
  if(primary)b.Foreground=Brushes.White;
  b.MouseEnter+=(s,e)=>b.Background=Paint(primary?"#620EC9":Hover);
  b.MouseLeave+=(s,e)=>b.Background=normal;
  b.Click+=(s,e)=>act();p.Children.Add(b);return b;
 }
 class NoticeVisibility:System.Windows.Data.IValueConverter{
  public object Convert(object v,Type t,object p,System.Globalization.CultureInfo c){return string.IsNullOrEmpty(v as string)?Visibility.Collapsed:Visibility.Visible;}
  public object ConvertBack(object v,Type t,object p,System.Globalization.CultureInfo c){throw new NotSupportedException();}
 }
 public Viewer():this(false){}
 Viewer(bool defer){
  RegisterInputs();ReadOptions();
  if(!defer)BuildWindow();
 }
 void BuildWindow(){
  UseLayoutRounding=true;TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
  MonitorEvents();
  Title="NASVIew";Width=1050;Height=720;MinWidth=640;MinHeight=320;
  WindowStartupLocation=WindowStartupLocation.CenterScreen;
  Background=Paint(Navy);Foreground=Paint("#E5EBF1");FontFamily=new FontFamily(Lang.English?"Segoe UI":"Yu Gothic UI");FontSize=14;
  var root=new DockPanel();Content=root;
  var toolbarHost=new Viewbox{Child=bar,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Center};
  DockPanel.SetDock(toolbarHost,Dock.Top);root.Children.Add(toolbarHost);
  footer.Child=status;status.FontSize=12;status.Foreground=Paint("#C0BDD7");
  DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);root.Children.Add(area);
  var openMenu=new ContextMenu{FontFamily=FontFamily,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
  var filesItem=new MenuItem{Header=Lang.T("画像・書庫・PDFを開く…","Open image, archive or PDF…"),InputGestureText="Ctrl+O"};
  var folderItem=new MenuItem{Header=Lang.T("フォルダーを開く…","Open folder…"),InputGestureText="Ctrl+F"};
  filesItem.Click+=(s,e)=>Choose();
  folderItem.Click+=(s,e)=>ChooseFolder();
  openMenu.Items.Add(filesItem);openMenu.Items.Add(folderItem);
  var openButton=Add(bar,Lang.T("開く ▾","Open ▾"),Lang.T("画像・書庫 またはフォルダーを選択","Choose an image, ZIP file or folder"),()=>openMenu.IsOpen=true,true);
  openButton.ContextMenu=openMenu;openMenu.PlacementTarget=openButton;
  Add(bar,"◀",Lang.T("前の画像  ←","Previous image  ←"),()=>Move(-1));Add(bar,"▶",Lang.T("次の画像  →","Next image  →"),()=>Move(1));
  Add(bar,"−",Lang.T("縮小","Zoom out"),()=>Scale(zoom/1.25,Center()));Add(bar,"＋",Lang.T("拡大","Zoom in"),()=>Scale(zoom*1.25,Center()));
  Add(bar,"100%",Lang.T("等倍  1","Actual size  1"),Actual);Add(bar,Lang.T("フィット","Fit"),Lang.T("画面に合わせる  0","Fit image  0"),Fit);
  spread=Add(bar,Lang.T("見開き","Spread"),Lang.T("左から右  D","Two-page view, left to right  D"),Pair);
  Add(bar,Lang.T("全画面","Full screen"),"F11",Full);
  var canvas=new Canvas();area.Children.Add(canvas);canvas.Children.Add(strip);strip.RenderTransform=pos;
  foreach(var im in new[]{left,right}){im.Stretch=Stretch.Fill;strip.Children.Add(im);}
  area.Children.Add(notice);area.Children.Add(new Border{Child=welcome,Padding=new Thickness(0,30,0,26),VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,CornerRadius=new CornerRadius(16),Background=Paint("#1C2144")});
  var welcomeFrame=(Border)area.Children[area.Children.Count-1];
  welcomeFrame.SetBinding(VisibilityProperty,new System.Windows.Data.Binding("Visibility"){Source=welcome});
  using(var logo=typeof(Viewer).Assembly.GetManifestResourceStream("NASIcon")){
   if(logo!=null){
    var decoder=new IconBitmapDecoder(logo,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
    Icon=decoder.Frames.First(x=>x.PixelWidth==32);
    welcome.Children.Add(new Image{Source=decoder.Frames.OrderByDescending(x=>x.PixelWidth).First(),Width=76,Height=76,Margin=new Thickness(0,0,0,8)});
   }
  }
  welcomeFrame.BorderBrush=Paint("#463B72");welcomeFrame.BorderThickness=new Thickness(1);welcome.Width=380;
  welcome.Children.Add(new TextBlock{Text="NASVIew",FontFamily=new FontFamily("Segoe UI"),FontSize=32,FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Center});
  welcome.Children.Add(new TextBlock{Text=Lang.T("画像・フォルダー・書庫をここにドロップ","Drop an image, folder or archive file here"),HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,12,0,18),Foreground=Paint("#C0BDD7")});
  var open=Add(welcome,Lang.T("画像・書庫・PDFを開く    Ctrl + O","Open image, archive or PDF    Ctrl + O"),Lang.T("ファイルを選択","Choose a file"),Choose,true);open.HorizontalAlignment=HorizontalAlignment.Center;
  Add(welcome,Lang.T("フォルダーを開く    Ctrl + F","Open folder    Ctrl + F"),Lang.T("フォルダーを選択","Choose a folder"),ChooseFolder).HorizontalAlignment=HorizontalAlignment.Center;
  status.Text=Lang.T("← →  画像の切り替え      ホイール  拡大・縮小      ドラッグ  移動      F11  全画面","← →  Navigate      Wheel  Zoom      Drag  Pan      F11  Full screen");
  notice.Background=Paint("#DE1C2025");notice.Padding=new Thickness(10);notice.TextWrapping=TextWrapping.Wrap;notice.SetBinding(VisibilityProperty,new System.Windows.Data.Binding("Text"){Source=notice,Converter=new NoticeVisibility()});
  SetupControls();
  AllowDrop=true;Drop+=(s,e)=>{if(exportDrag)return;var paths=e.Data.GetData(DataFormats.FileDrop) as string[];if(paths!=null&&paths.Length>0){if((e.KeyStates&DragDropKeyStates.ControlKey)!=0)AddTab(paths[0]);else Open(paths[0]);}};
  area.SizeChanged+=(s,e)=>Layout(true);
  area.MouseWheel+=(s,e)=>Wheel(e.Delta,e.GetPosition(area),Keyboard.Modifiers.HasFlag(ModifierKeys.Control));
  SetupEdges();SetupThumbs();MoreControls(area.ContextMenu,openMenu);ReleaseUI(area.ContextMenu);
  SetupNavigation();SetupRotation();UpdateInputHints();ApplyToolbar();SetupView(canvas);SetupExtras(openMenu);ReadingMenu(openMenu);QuickMenus(openMenu);
 }
 void Choose(){StopSlides();
  var d=new OpenFileDialog{Filter=Lang.T("画像・書庫・PDF|*.jpg;*.jpeg;*.jfif;*.png;*.bmp;*.gif;*.tif;*.tiff;*.ico;*.webp;*.heic;*.heif;*.avif;*.pdf;*.jxl;*.psd;*.cr2;*.cr3;*.nef;*.arw;*.dng;*.rw2;*.orf;*.raf;*.zip;*.cbz;*.7z;*.rar;*.cbr|書庫|*.zip;*.cbz;*.7z;*.rar;*.cbr|すべて|*.*","Images, archives and PDF|*.jpg;*.jpeg;*.jfif;*.png;*.bmp;*.gif;*.tif;*.tiff;*.ico;*.webp;*.heic;*.heif;*.avif;*.pdf;*.jxl;*.psd;*.cr2;*.cr3;*.nef;*.arw;*.dng;*.rw2;*.orf;*.raf;*.zip;*.cbz;*.7z;*.rar;*.cbr|Archives|*.zip;*.cbz;*.7z;*.rar;*.cbr|All files|*.*")};
  if(d.ShowDialog(this)==true)Open(d.FileName);
 }
 int depth;
 string folderSource,keepImage;
 void ChooseFolder(){StopSlides();
  using(var dlg=new System.Windows.Forms.FolderBrowserDialog{Description=Lang.T("画像フォルダーを選択","Choose an image folder"),ShowNewFolderButton=false}){
   if(dlg.ShowDialog()==System.Windows.Forms.DialogResult.OK)Open(dlg.SelectedPath);
  }
 }
 // Scan and decode overlap for a directly selected file. The single worker
 // serializes decodes; outdated opens stop before allocating another bitmap.

 Task<Album> BeginDirect(string path,int page){
  bool firstPreview=adaptive&&left.Source==null;
  var result=worker.ContinueWith(_=>{
   if(System.Threading.Volatile.Read(ref version)!=page)return null;
   try{
    var one=new Album{files=new[]{System.IO.Path.GetFullPath(path)}};
    using(var work=new Request(()=>System.Threading.Volatile.Read(ref version)!=page)){
     if(firstPreview)work.PreviewOwner=this;work.PreviewToken=page;one.Prime();
    }
    return one;
   }catch{return null;}
  },TaskScheduler.Default);
  worker=result.ContinueWith(t=>{},TaskScheduler.Default);
  return result;
 }
 void Open(string path){OpenPrepared(path,null);}
 async void OpenPrepared(string path,Album prepared){
  steps=null;spreadFiles=null;DismissAction();travel=streak=0;lastMove=0;savedView=null;
  EndPeek();bool hold=!privateMode&&left.Source!=null;
  EndLoad();ForgetZip();wheelRemainder=0;Unwatch();activeGroup=null;ResetSearch();StopSlides();SavePosition();lastW=lastH=0;int mode=order;int epoch=privacyEpoch;
  var route=nextRoute;nextRoute=null;if(active!=null){active.route=route;DrawTabs(path);}previousAlbum=null;folderSource=path;emptyDirect=false;
  string saved=keepImage;keepImage=null;
  int limit=depth;bool scanZip=includeZip;
  StopClip();int v=++version;album=null;SyncThumbs();RefreshStars();welcome.Visibility=Visibility.Collapsed;
  if(!hold){left.Source=right.Source=null;}
  notice.Text=hold?"":Lang.T("読み込み中…","Loading…");status.Text=path;Title="NASVIew";
  if(IsPdf(path)||ArchiveFile(path)||scanZip&&!Picture(path)||path.StartsWith(@"\\",StringComparison.Ordinal))BeginLoad(v);
  var opening=loading;
  try{

   var direct=prepared==null&&saved==null&&Picture(path)&&!pair&&!Pressure()?BeginDirect(path,v):null;
   var a=await Task.Run(()=>{using(new Request(()=>System.Threading.Volatile.Read(ref version)!=v,opening==null?null:new Action<int>(opening.Report))){if(System.Threading.Volatile.Read(ref version)!=v)throw new OperationCanceledException();var result=prepared??ScanWithConsent(path,limit,scanZip,()=>System.Threading.Volatile.Read(ref version)!=v,route);if(System.Threading.Volatile.Read(ref version)!=v)throw new OperationCanceledException();if(result.pdf==null&&(result.inner==null||mode<2||mode==4))SortFiles(result,mode);return result;}});
   if(v!=version)return;
   if(direct!=null&&a.root==null){
    var one=await direct;
    if(v!=version)return;
    if(one!=null)a.Seed(one);
   }
   if(epoch!=privacyEpoch)return;folderSource=a.root;
   if(a.files.Length==0){Watch();notice.Text=Lang.T("指定範囲に画像がありません。設定で階層や 書庫の検索を変更できます。","No images found. Check folder depth and archive options in Settings.");return;}
   album=a;index=ResumeIndex(a,saved);if(a.inner==null){AddHistory(path);Watch();}
   ShowPage();
  }catch(BrowseInner){if(v==version){notice.Text=Lang.T("書庫を選択","Select archive");BrowseBook(path);if(v==version){notice.Text="";welcome.Visibility=Visibility.Visible;}}}
   catch(FileNotFoundException){if(v==version)notice.Text=Lang.T("ファイルが見つかりません。移動または削除された可能性があります。","File not found. It may have been moved or deleted.");}
   catch(AlbumLimitException){if(v==version)notice.Text=Lang.T("画像数の上限（40万件）を超えています。検索範囲を狭めてください。","More than 400,000 images found. Try a smaller folder or reduce the search depth.");}
   catch(ZipSkipped ex){if(v==version)notice.Text=ex.Message;}
   catch(InvalidDataException ex){if(v==version)notice.Text=ex.Message;}
   catch(UnauthorizedAccessException){if(v==version)notice.Text=Lang.T("読み取り権限がありません。アクセス可能なフォルダーを選んでください。","Access denied. Choose a folder you can read.");}
   catch(DirectoryNotFoundException){if(v==version)notice.Text=Lang.T("フォルダーが見つかりません。ドライブの接続を確認してください。","Folder not found. Check the drive connection.");}
   catch(PathTooLongException){if(v==version)notice.Text=Lang.T("パスが長すぎます。上位フォルダーに移してお試しください。","Path too long. Try a shorter folder path.");}
   catch(IOException){if(v==version)notice.Text=Lang.T("読み取りに失敗しました。ほかのアプリの書き込みが終わってから開き直してください。","Read failed. Wait for other apps to finish writing, then reopen.");}
   catch(OutOfMemoryException){if(v==version)notice.Text=ReadFailure(new OutOfMemoryException());}
   catch{if(v==version)notice.Text=Lang.T("開けませんでした。画像の形式とアクセス権を確認してください。","Cannot open this item. Check the file format and access permissions.");}
   finally{if(version==v){EndLoad();left.Source=right.Source=null;}}
 }
 // A failed first decode leaves the second page unread.
 int ForwardStep {get{if(pair&&smart)return displayed==version&&right.Source!=null?2:1;return pair&&!(displayed==version&&left.Source==null)?2:1;}}
 void Move(int d){Advance(d,1);}
 void Pair(){StopSlides();smart=false;steps=null;spreadFiles=null;pair=!pair;spread.Foreground=pair?Paint(Lilac):Foreground;ApplyReading();if(album!=null)ShowPage();}
 string displayedStamp;
 // WIC surfaces outlive their small managed wrappers. Only request a background
 // collection after substantial eviction and a pause, never wait for finalizers.
 static long discarded;
 System.Windows.Threading.DispatcherTimer reclaim;
 void ScheduleReclaim(){
  if(reclaim==null){
   reclaim=new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.ApplicationIdle);
   reclaim.Interval=TimeSpan.FromMilliseconds(300);
   reclaim.Tick+=(s,e)=>{
    reclaim.Stop();
    if(!IsVisible||displayed!=version||System.Threading.Interlocked.Read(ref discarded)<(32L<<20))return;
    System.Threading.Interlocked.Exchange(ref discarded,0);
    GC.Collect(GC.MaxGeneration,GCCollectionMode.Forced,false);
   };
   Closed+=(s,e)=>reclaim.Stop();
  }
  reclaim.Stop();reclaim.Start();
 }
 void ShowPage(){
  if(peeking)EndPeek();
  if(settle!=null)settle.Stop();
  SyncThumbs();timer.Stop();StopClip();var a=album;int i=index,v=++version;bool two=pair&&i+1<a.files.Length;
  EndLoad();
  bool useSmart=pair&&smart;
  bool archived=a.Archived(i)||two&&a.Archived(i+1);
  if(archived||a.remote)BeginLoad(v);
  var job=loading;
  int direction=travel,run=streak;
  bool auto=adaptive,preview=adaptive&&!two&&left.Source==null;
  var started=System.Diagnostics.Stopwatch.GetTimestamp();
  RefreshStars();status.Text=Lang.T("読み込み中…","Loading…");notice.Text="";
  worker=worker.ContinueWith(_=>{
   if(System.Threading.Volatile.Read(ref version)!=v)return;
   long budget=Budget();int distance=budget==0?0:ahead;
   a.Configure(budget,distance,archived&&(a.zip==null||External(a.zip)));
   Func<bool> obsolete=()=>System.Threading.Volatile.Read(ref version)!=v;
   BitmapSource b=null,c=null;
   ZipQuestion pending=null;string zipError=null;
   bool solid=false;
   try{
    using(var request=new Request(obsolete,job==null?null:new Action<int>(job.Report))){
     if(preview){request.PreviewOwner=this;request.PreviewToken=v;}
     b=a.Read(i);solid=a.SolidPage;
     if(useSmart&&!Portrait(b))two=false;
     if(two&&!obsolete()){
      c=a.Read(i+1);solid|=a.SolidPage;
      if(useSmart&&!Portrait(c)){c=null;two=false;}
     }
    }
   }
   catch(OperationCanceledException){if(obsolete())return;zipError=Lang.T("読み込みを中止しました。","Cancelled.");}
   catch(ZipQuestion q){pending=q;}catch(ZipSkipped err){zipError=err.Message;}
   catch(InvalidDataException err){zipError=err.Message;}
   catch(Exception err){zipError=BadDecode(err)?Lang.T("破損または未対応の画像です。次の画像へ移動できます。","Damaged or unsupported image. You can move to the next image."):ReadFailure(err);}
   string currentStamp=a.StampAt(i);long length=a.ByteCount(i);
   Dispatcher.BeginInvoke(new Action(()=>{
    if(version!=v)return;
    EndLoad();
    if(pending!=null){
     var scope=choices;bool yes=AskZip(pending);
     if(version!=v||scope!=choices)return;
     scope[pending.Key]=yes;
     if(yes){ShowPage();return;}
     zipError=Lang.T("ZIP をスキップしました。","ZIP skipped.");
    }
    if(useSmart)RecordSpan(a,i,c==null?1:2);
    double oldW=lastW,oldH=lastH,oldX=pos.X,oldY=pos.Y;displayedBytes=length;
    orientation=Matrix.Identity;left.LayoutTransform=Transform.Identity;left.Source=b;right.Source=c;displayed=v;displayedStamp=currentStamp;RefreshStars();if(sliding)timer.Start();
    Title=(activeGroup==null?"":"["+activeGroup+"] ")+(search==""?"":"["+search+"] ")+a.Label(i)+"  —  NASVIew";
    if(b==null){notice.Text=zipError!=null?zipError:InFavorites?Lang.T("画像を開けません。★ または F でお気に入りから外せます。","Cannot open this image. Click ★ or press F to remove it from Favorites."):Lang.T("画像を表示できません。サイズ上限・破損・対応コーデックを確認してください。","Cannot display the image. Check its size, file integrity and codec support.");string hint="";try{hint=CodecHint(a.files[i]);}catch{}if(hint.Length>0)notice.Text+="\n"+hint;status.Text=a.files[i];return;}
    SchedulePosition();
    if(!a.remote&&run>=2&&nextList==null&&(direction>0?i>=a.files.Length-3:i<=2))WarmNeighbors();
    ScheduleReclaim();DefaultZoom();RememberPoint(oldW,oldH,oldX,oldY);RestorePoint();Play(b);MatchStar();RefreshHud();WakePointer();UpdateLens();
    if(two&&c==null)status.Text+=zipError!=null?"    "+zipError:Lang.T("    2枚目を表示できません","    Cannot display the second image");
   }));
   if(solid||obsolete()||b==null)return;
   if(archived&&a.zip!=null&&External(a.zip))distance=Math.Min(distance,1);
   if(distance==0)return;
   long size=(long)b.PixelWidth*b.PixelHeight*4;
   if(auto&&(size>budget/2||size>=64000000L))return;
   bool remote=auto&&a.remote;
   if(remote){
    double latency=(System.Diagnostics.Stopwatch.GetTimestamp()-started)*1000d/System.Diagnostics.Stopwatch.Frequency;
    if(latency>300||a.ByteCount(i)>(16L<<20))run=0;
    if(latency>300){for(int pause=0;pause<6;pause++){if(obsolete())return;System.Threading.Thread.Sleep(5);}}
   }
   foreach(int k in AheadOrder(i,two,auto?direction:1,auto?run:0,distance,remote,size)){
    if(System.Threading.Volatile.Read(ref version)!=v)return;
    if(k<0||k>=a.files.Length||(remote&&a.Cached(k))||a.files[k].EndsWith(".gif",StringComparison.OrdinalIgnoreCase))continue;

    if(Pressure()){a.Trim(0,0);return;}
    if(a.Archived(k)&&(!archived||a.zip==null))continue;
    try{using(new Request(obsolete,null,true))a.Read(k);}catch{}
   }
  },TaskScheduler.Default);
 }
 Point Center(){return new Point(area.ActualWidth/2,area.ActualHeight/2);}
 static string ReadFailure(Exception e){
  if(e is OutOfMemoryException)return Lang.T("メモリ不足です。設定の「性能」でキャッシュと先読みを減らしてください。","Low memory. Reduce the cache and preload count in Performance.");
  if(e is FileNotFoundException||e is DirectoryNotFoundException)return Lang.T("ファイルが見つかりません。保存場所を確認し、一覧を再読み込みしてください。","File missing. Check its location and refresh the list.");
  if(e is UnauthorizedAccessException)return Lang.T("読み取り権限を確認してください。","Check read permissions for this file.");
  if(e is NotSupportedException||e is FileFormatException)return Lang.T("未対応の形式または破損した画像です。ファイルと Windows のコーデックを確認してください。","Unsupported or damaged image. Check the file and installed Windows codecs.");
  if(e is IOException)return Lang.T("読み込めません。ファイルの使用状況とドライブの接続を確認してください。","Read failed. Check for a locked file or disconnected drive.");
  return null;
 }
 void Fit(){
  ChangeZoom(0);
  if(Ready)status.Text=Lang.T("フィット    ","Fit    ")+status.Text;
 }
 double Dpi(){var s=PresentationSource.FromVisual(this);return s==null?1:s.CompositionTarget.TransformToDevice.M11;}
 void Actual(){Scale(1/Dpi(),Center());Layout(true);}
 void Scale(double z,Point q){
  if(displayed!=version||left.Source==null||double.IsNaN(z)||double.IsInfinity(z))return;
  fit=false;z=Math.Max(.00001,Math.Min(Math.Max(32,zoom),z));
  pos.X=q.X-(q.X-pos.X)*z/zoom;pos.Y=q.Y-(q.Y-pos.Y)*z/zoom;zoom=z;if(wheelZoom)QueueLayout();else Layout(false);
 }
 void Layout(bool reset){
  var b=left.Source as BitmapSource;var c=right.Source as BitmapSource;
  if(displayed!=version||b==null||album==null||area.ActualWidth<=0||area.ActualHeight<=0)return;
  bool swap=Math.Abs(orientation.M12)>.5;
  double w=(swap?b.PixelHeight:b.PixelWidth)+(c==null?0:c.PixelWidth),h=Math.Max(swap?b.PixelWidth:b.PixelHeight,c==null?0:c.PixelHeight);
  if(fit)zoom=fitMode==1?area.ActualWidth/w:fitMode==2?area.ActualHeight/h:Math.Min(area.ActualWidth/w,area.ActualHeight/h);
  left.Width=b.PixelWidth*zoom;left.Height=b.PixelHeight*zoom;
  right.Width=c==null?0:c.PixelWidth*zoom;right.Height=c==null?0:c.PixelHeight*zoom;
  lastW=w*zoom;lastH=h*zoom;
  double x=area.ActualWidth-lastW,y=area.ActualHeight-lastH;
  pos.X=reset||x>=0?x/2:Math.Max(x,Math.Min(0,pos.X));
  pos.Y=reset||y>=0?y/2:Math.Max(y,Math.Min(0,pos.Y));
  RefreshHud();UpdateLens();
  status.Text=string.Format("{0}{1} / {2}      {3} × {4} px      {5:0.#}%      {6}",index+1,c==null?"":"–"+(index+2),album.files.Length,b.PixelWidth,b.PixelHeight,zoom*100*Dpi(),album.Label(index));
 }
 void Full(){
  ToggleMonitorFull();
  bar.Visibility=footer.Visibility=full?Visibility.Collapsed:Visibility.Visible;StyleButton(8);RefreshHud();WakePointer();
 }
}







