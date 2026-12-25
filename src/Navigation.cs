// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using System.Threading.Tasks;
using IOPath=System.IO.Path;

public partial class Viewer {
 bool cycle,watchEnabled=true;
 string search="";
 string[] unfiltered;
 FileSystemWatcher watcher;
 DispatcherTimer debounce=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};
 int refreshId;
 static string ShortName(string s){
  return s.Substring(Math.Max(s.LastIndexOf('|'),Math.Max(s.LastIndexOf('/'),s.LastIndexOf((char)92)))+1);
 }
 static string[] Matches(string[] names,string term){
  if(string.IsNullOrWhiteSpace(term))return names;
  return names.Where(s=>ShortName(s).IndexOf(term.Trim(),StringComparison.OrdinalIgnoreCase)>=0).ToArray();
 }
 Album Subset(string[] files){
  return new Album{root=album.root,remote=album.remote,zip=album.zip,pdf=album.pdf,inner=album.inner,innerKey=album.innerKey,route=album.route,files=files,favorites=InFavorites};
 }
 void Filter(string term,string selected){
  if(album==null)return;
  var all=unfiltered??album.files;
  var matches=Matches(all,term);if(matches.Length==0)return;
  StopSlides();minimumStars=0;unfiltered=matches==all?null:all;search=term.Trim();
  album=Subset(matches);index=Math.Max(0,Array.IndexOf(matches,selected));ShowPage();
 }
 void ClearFilter(){
  if(unfiltered!=null&&album!=null)Filter("",album.files[index]);
 }
 void ResetSearch(){minimumStars=0;search="";unfiltered=null;}
 void FindImage(){
  if(album==null)return;
  StopSlides();HideThumbs();
  var source=album;
  var all=unfiltered??source.files;
  string[] results=all;
  var panel=new DockPanel{Margin=new Thickness(18)};
  var win=new Window{Title=Lang.T("ファイル名で検索","Find by file name"),Owner=this,Width=580,Height=470,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=panel,FontFamily=FontFamily,FontSize=14};
  var input=new TextBox{Text=search,Padding=new Thickness(8)};
  var count=new TextBlock{Margin=new Thickness(0,8,0,8)};
  var list=new ListBox{HorizontalContentAlignment=HorizontalAlignment.Stretch};
  var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,12,0,0)};
  foreach(var child in new FrameworkElement[]{input,count,buttons}){DockPanel.SetDock(child,child==buttons?Dock.Bottom:Dock.Top);panel.Children.Add(child);}
  panel.Children.Add(list);
  Action update=()=>{
   results=Matches(all,input.Text);
   list.ItemsSource=results.Select(x=>ShortName(x)+"     ·     "+(source.root!=null?x.Substring(source.root.Length):x).Replace("|"," / ")).ToArray();
   count.Text=results.Length+" / "+all.Length;
   if(results.Length>0){list.SelectedIndex=Math.Max(0,Array.IndexOf(results,source.files[index]));list.ScrollIntoView(list.SelectedItem);}
  };
  Action<bool> choose=limit=>{
   if(album!=source||list.SelectedIndex<0)return;
   string name=results[list.SelectedIndex];win.Close();Filter(limit?input.Text:"",name);
  };
  var go=new Button{Content=Lang.T("選択画像へ","Go to image"),IsDefault=true,Padding=new Thickness(12,6,12,6)};
  var narrow=new Button{Content=Lang.T("絞り込む","Filter"),Padding=go.Padding,Margin=new Thickness(10,0,0,0)};
  var reset=new Button{Content=Lang.T("解除","Clear filter"),Padding=go.Padding,Margin=narrow.Margin};
  buttons.Children.Add(go);buttons.Children.Add(narrow);buttons.Children.Add(reset);
  go.Click+=(s,e)=>choose(false);narrow.Click+=(s,e)=>choose(true);reset.Click+=(s,e)=>{win.Close();ClearFilter();};
  list.MouseDoubleClick+=(s,e)=>choose(false);
  input.TextChanged+=(s,e)=>update();win.Loaded+=(s,e)=>{input.Focus();input.SelectAll();};
  win.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)win.Close();};
  update();win.ShowDialog();
 }
 string Ask(string label,string value){
  var panel=new StackPanel{Margin=new Thickness(20)};
  var win=new Window{Title=label,Owner=this,Width=400,SizeToContent=SizeToContent.Height,Content=panel,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,FontFamily=FontFamily,FontSize=15};
  var entry=new TextBox{Text=value,Padding=new Thickness(7),MaxLength=80};
  var ok=new Button{Content="OK",Height=32,IsDefault=true,Margin=new Thickness(0,12,0,0)};
  panel.Children.Add(entry);panel.Children.Add(ok);
  ok.Click+=(s,e)=>win.DialogResult=true;win.Loaded+=(s,e)=>{entry.Focus();entry.SelectAll();};
  win.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)win.Close();};
  return win.ShowDialog()==true?entry.Text.Trim():null;
 }
 void JumpNumber(){
  if(album==null)return;StopSlides();
  string text=Ask(Lang.T("画像番号","Image number")+" (1–"+album.files.Length+")",(index+1).ToString());int n;
  if(text==null)return;
  if(int.TryParse(text,out n)&&n>0&&n<=album.files.Length)JumpTile(n-1);
  else MessageBox.Show(this,Lang.T("範囲内の画像番号を指定してください。","Enter a number within the displayed range."));
 }
 int LastPage(){if(pair&&smart)return album.files.Length-SmartStep(album.files.Length,-1);return album.files.Length-1-(pair&&album.files.Length%2==0?1:0);}
 void Endpoint(bool end){if(album!=null)JumpTile(end?LastPage():0);}
 bool Wrap {get{return cycle&&album!=null&&album.files.Length>(pair&&!smart?2:1);}}
 string Origin(){
  if(album==null||InFavorites)return null;
  return album.zip??album.root??IOPath.GetDirectoryName(album.files[index]);
 }
 sealed class Siblings {
  public string Parent;public DateTime Modified;public string[] Paths;
 }
 Siblings nextList;
 int neighborGeneration;
 bool warming;
 void ClearNeighbors(){++neighborGeneration;nextList=null;}
 static Siblings ReadSiblings(string origin,Siblings cached,bool speculative){
  var path=origin.TrimEnd(IOPath.DirectorySeparatorChar);
  if(path.Length<=2)return null;
  string parent=IOPath.GetDirectoryName(path);
  if(string.IsNullOrEmpty(parent))return null;
  var dir=new DirectoryInfo(parent);
  if(speculative&&(dir.Parent==null||NetworkPath(parent)||new DriveInfo(dir.Root.FullName).DriveType!=DriveType.Fixed))return null;
  var modified=dir.LastWriteTimeUtc;
  if(cached!=null&&cached.Parent==parent&&cached.Modified==modified)return cached;
  var list=new System.Collections.Generic.List<string>();int count=0;
  foreach(var item in dir.EnumerateFileSystemInfos()){
   if(speculative&&++count>512)return null;
   if((item.Attributes&FileAttributes.ReparsePoint)!=0)continue;
   if((item.Attributes&FileAttributes.Directory)!=0||ArchiveFile(item.Name))list.Add(item.FullName);
  }
  var paths=list.ToArray();Array.Sort(paths,StrCmpLogicalW);
  return new Siblings{Parent=parent,Modified=modified,Paths=paths};
 }
 async void WarmNeighbors(){
  if(warming||!adaptive||ahead<=0||privateMode||InFavorites||album==null||album.remote||Pressure())return;
  string origin=Origin();if(origin==null)return;
  int generation=neighborGeneration;warming=true;
  try{
   var list=await Task.Run(()=>ReadSiblings(origin,null,true));
   if(generation==neighborGeneration&&origin==Origin()&&!privateMode)nextList=list;
  }catch{}finally{warming=false;}
 }
 async void Neighbor(int direction){
  string origin=Origin();if(origin==null)return;
  Album prepared=null;var cached=nextList;StopSlides();int page=version;int limit=depth;bool include=includeZip,loop=cycle;
  try{
   var target=await Task.Run(()=>{
    var listing=ReadSiblings(origin,cached,false);if(listing==null)return null;
    var files=listing.Paths;
    int at=Array.FindIndex(files,p=>string.Equals(p,origin.TrimEnd(IOPath.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase));
    if(at<0)return null;
    for(int k=1;k<files.Length;k++){
     if(System.Threading.Volatile.Read(ref version)!=page)return null;
     int j=at+direction*k;
     if(!loop&&(j<0||j>=files.Length))break;
     string item=files[(j+files.Length)%files.Length];
     try{
      if((File.GetAttributes(item)&FileAttributes.ReparsePoint)!=0)continue;
      var candidate=Album.Scan(item,limit,include,()=>System.Threading.Volatile.Read(ref version)!=page);
      if(candidate.files.Length==0)continue;
      // Only reuse plain directory scans. Archive opens always recheck limits and approval.
      if(candidate.root!=null&&!include)prepared=candidate;
      return item;
     }catch(ZipQuestion){return item;}catch{}
    }
    return null;
   });
   if(page!=version)return;
   if(target!=null){OpenPrepared(target,depth==limit&&include==includeZip?prepared:null);return;}
  }catch{}
  status.Text=Lang.T("移動できるフォルダー・書庫 がありません。","No other folder or archive with images found.");
 }
 void Unwatch(){
  ClearNeighbors();++refreshId;refreshFailures=0;debounce.Stop();
  if(watcher!=null){watcher.Dispose();watcher=null;}
 }
 async void Watch(){
  Unwatch();
  if((album!=null&&album.inner!=null)||!watchEnabled||!IsVisible||InFavorites)return;
  var source=Origin()??folderSource;
  if(string.IsNullOrEmpty(source))return;
  int ticket=refreshId;bool recursive=folderSource!=null&&depth!=0;
  bool archive=album!=null&&album.zip!=null;
  FileSystemWatcher w=null;
  try{
   w=await Task.Run(()=>{
    bool zip=archive||ArchiveFile(source)&&!Directory.Exists(source);
    string dir=zip?IOPath.GetDirectoryName(source):source;
    var monitor=new FileSystemWatcher(dir,zip?IOPath.GetFileName(source):"*");
    try{
     monitor.IncludeSubdirectories=!zip&&recursive;
     monitor.NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.LastWrite|NotifyFilters.Size;
     FileSystemEventHandler changed=(s,e)=>{if(Picture(e.FullPath)||ArchiveFile(e.FullPath)||e.ChangeType!=WatcherChangeTypes.Changed)QueueRefresh(monitor);};
     monitor.Created+=changed;monitor.Deleted+=changed;monitor.Changed+=changed;monitor.Renamed+=(s,e)=>QueueRefresh(monitor);monitor.Error+=(s,e)=>QueueRefresh(monitor);
     monitor.EnableRaisingEvents=true;return monitor;
    }catch{monitor.Dispose();throw;}
   });
   if(ticket!=refreshId||!IsVisible||!watchEnabled){w.Dispose();return;}
   debounce.Interval=TimeSpan.FromMilliseconds(album!=null&&album.remote?950:500);watcher=w;
  }catch{if(ticket==refreshId)status.Text=Lang.T("自動更新を開始できません。","Folder monitoring is unavailable.");}
 }
 int changeQueued;
 void QueueRefresh(FileSystemWatcher w){
  if(Dispatcher.HasShutdownStarted||w!=watcher||System.Threading.Interlocked.Exchange(ref changeQueued,1)!=0)return;
  Dispatcher.BeginInvoke(new Action(()=>{System.Threading.Interlocked.Exchange(ref changeQueued,0);if(w!=watcher)return;debounce.Stop();debounce.Start();}));
 }
 int refreshFailures;
 bool emptyDirect;
 void ClearLocation(string source,bool direct,string message){
  EndLoad();
  StopSlides();StopClip();++version;album=null;folderSource=source;emptyDirect=direct;
  index=0;ResetSearch();SyncThumbs();RefreshStars();
  left.Source=right.Source=null;Title="NASVIew";status.Text=source;notice.Text=message;
  welcome.Visibility=Visibility.Collapsed;
 }
 async void RefreshFolder(){
  if(album!=null&&album.inner!=null){nextRoute=album.route;keepImage=album.files[index];Open(album.zip);return;}
  debounce.Stop();
  if(!IsEnabled||deleting||area.IsMouseCaptured||area.ContextMenu.IsOpen){debounce.Start();return;}
  string source=Origin()??folderSource;
  if(source==null||InFavorites)return;
  int ticket=++refreshId;
  bool direct=album==null?emptyDirect:album.root==null&&album.zip==null;
  bool zip=album!=null?album.zip!=null:!direct&&ArchiveFile(source);
  int limit=direct?0:depth;bool include=!direct&&includeZip;int mode=order;
  try{
   var fresh=await Task.Run(()=>{
    var a=ScanWithConsent(source,limit,include,()=>System.Threading.Volatile.Read(ref refreshId)!=ticket);
    if(direct)a.root=null;
    if(a.files.Length>0)SortFiles(a,mode);return a;
   });
   if(ticket!=refreshId||InFavorites)return;
   if(!IsEnabled||area.IsMouseCaptured||deleting){debounce.Start();return;}
   refreshFailures=0;welcome.Visibility=Visibility.Collapsed;
   string current=album==null?null:album.files[index];
   if(mode==4&&album!=null){
    var rest=new System.Collections.Generic.HashSet<string>(fresh.files);
    var kept=(unfiltered??album.files).Where(x=>rest.Remove(x)).ToList();
    kept.AddRange(fresh.files.Where(rest.Contains));fresh.files=kept.ToArray();
   }
   var all=fresh.files;var matches=minimumStars==0?Matches(all,search):Rated(all,minimumStars);
   if(matches.Length==0){ResetSearch();matches=all;}
   if(matches.Length==0){
    ClearLocation(source,direct,Lang.T("画像がありません。","No images found."));return;
   }
   unfiltered=matches==all?null:all;fresh.files=matches;
   int nextIndex=Array.IndexOf(matches,current);
   index=nextIndex<0?Math.Min(index,matches.Length-1):nextIndex;
   bool grid=overview;album=fresh;
   if(sliding&&randomSlides)ShufflePages();
   ShowPage();if(grid)ShowThumbs(true);
  }catch(OperationCanceledException){}catch(Exception error){
   if(ticket!=refreshId||InFavorites)return;
   if(zip&&!(error is ZipSkipped)&&++refreshFailures<=2){debounce.Start();return;}
   refreshFailures=0;
   if(zip)ClearLocation(source,false,error is ZipSkipped||error is InvalidDataException?error.Message:Lang.T("ZIP を読み込めません。","Cannot read this ZIP."));
   else status.Text=Lang.T("再読み込みできません。","Could not refresh this location.");
  }
 }
}
