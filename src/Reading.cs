// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Threading.Tasks;
using System.Windows.Threading;
using P=System.IO.Path;

public partial class Viewer {
 bool smart;
 Dictionary<int,int> steps;
 string[] spreadFiles;
 static bool Portrait(BitmapSource b){return b!=null&&b.PixelHeight>b.PixelWidth;}
 void SmartSpread(){
  StopSlides();smart=!smart;pair=smart;
  steps=null;spreadFiles=null;
  spread.Foreground=pair?Paint(Lilac):Foreground;
  ApplyReading();if(album!=null)ShowPage();
 }
 void RecordSpan(Album book,int page,int span){
  if(spreadFiles!=book.files){steps=new Dictionary<int,int>();spreadFiles=book.files;}
  if(steps.Count>=512)steps.Clear();
  steps[page]=span;
 }
 int SmartStep(int page,int direction){
  int span;
  if(steps==null||spreadFiles!=album.files)return 1;
  if(direction>0)return steps.TryGetValue(page,out span)?span:1;
  return page>=2&&steps.TryGetValue(page-2,out span)&&span==2?2:1;
 }
 void ReadingMenu(ContextMenu menu){
  MenuItem smartItem=null,vertical=null,treeItem=null;
  menu.Opened+=(s,e)=>{
   if(treeItem==null){ManageMenu(menu);
    treeItem=Command(menu,Lang.T("フォルダーツリー","Folder tree"),"",ToggleTree);
    smartItem=Command(menu,Lang.T("スマート見開き","Smart spread"),"",SmartSpread);
    vertical=Command(menu,Lang.T("縦スクロールで読む…","Continuous reading…"),"",ReadVertical);
   }
   treeItem.IsChecked=treePanel!=null;smartItem.IsChecked=smart&&pair;
   vertical.IsEnabled=album!=null&&album.files.Length>0&&displayed==version;
  };
 }
 DockPanel treePanel;
 void ToggleTree(){
  var root=(DockPanel)Content;
  if(treePanel!=null){root.Children.Remove(treePanel);treePanel=null;area.Focus();return;}
  var panel=treePanel=new DockPanel{Width=224,Background=Paint("#1B1932")};
  DockPanel.SetDock(panel,Dock.Left);root.Children.Insert(root.Children.IndexOf(area),panel);
  var header=new DockPanel();
  DockPanel.SetDock(header,Dock.Top);panel.Children.Add(header);
  var close=Tool("×",ToggleTree);DockPanel.SetDock(close,Dock.Right);header.Children.Add(close);
  header.Children.Add(new TextBlock{Text=Lang.T("フォルダー","Folders"),Margin=new Thickness(12),Foreground=Brushes.White});
  var tree=new TreeView{Background=panel.Background,Foreground=Brushes.White,BorderThickness=new Thickness(0)};
  panel.Children.Add(tree);
  string current=Origin();
  if(current!=null){
   if(album.zip!=null)current=P.GetDirectoryName(current);
   if(!string.IsNullOrEmpty(current)){
    var node=FolderNode(current,current);tree.Items.Add(node);node.IsExpanded=true;
   }
  }
  foreach(string drive in Environment.GetLogicalDrives())tree.Items.Add(FolderNode(drive,drive));
  Action enter=()=>{
   var item=tree.SelectedItem as TreeViewItem;
   if(item==null||item.Tag==null)return;
   StopSlides();Open((string)item.Tag);item.IsExpanded=true;
  };
  tree.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;enter();}else if(e.Key==Key.Escape){e.Handled=true;ToggleTree();}};
  tree.MouseDoubleClick+=(s,e)=>{if(tree.SelectedItem is TreeViewItem){e.Handled=true;enter();}};
  var open=Tool(Lang.T("選択したフォルダーを開く","Open selected folder"),enter);
  DockPanel.SetDock(open,Dock.Bottom);panel.Children.Insert(1,open);
 }
 TreeViewItem FolderNode(string path,string title){
  var node=new TreeViewItem{Header=title,ToolTip=path,Tag=path,Foreground=Brushes.White};
  node.Items.Add("…");
  var panel=treePanel;
  int ticket=0;
  node.Collapsed+=(s,e)=>{if(e.OriginalSource!=node)return;++ticket;node.Items.Clear();node.Items.Add("…");};
  node.Expanded+=async(s,e)=>{
   if(e.OriginalSource!=node)return;
   int id=++ticket;
   try{
    var dirs=await Task.Run(()=>{
     var items=new List<string>();
     foreach(var d in new DirectoryInfo(path).EnumerateDirectories()){
      if(System.Threading.Volatile.Read(ref ticket)!=id)return null;
      if((d.Attributes&(FileAttributes.ReparsePoint|FileAttributes.System|FileAttributes.Hidden))==0)items.Add(d.Name);
     }
     items.Sort(StrCmpLogicalW);return items;
    });
    if(dirs==null||ticket!=id||panel!=treePanel||!node.IsExpanded)return;
    node.Items.Clear();
    AddBranch(node,path,dirs,0);
   }catch{if(id==ticket&&panel==treePanel){node.Items.Clear();node.Items.Add(Lang.T("読み込めません","Unavailable"));}}
  };
  return node;
 }
 void AddBranch(TreeViewItem node,string parent,List<string> dirs,int start){
  int end=Math.Min(start+100,dirs.Count);
  for(int j=start;j<end;j++)node.Items.Add(FolderNode(P.Combine(parent,dirs[j]),dirs[j]));
  if(end<dirs.Count){
   Button more=null;
   more=Tool(Lang.T("さらに表示","Show more"),()=>{node.Items.Remove(more);AddBranch(node,parent,dirs,end);});
   node.Items.Add(more);
  }
 }
 // Pixel scrolling keeps only the containers around the viewport alive.
 sealed class Pages:ListBox{
  public Action<ListBoxItem,int> Fill;
  protected override void PrepareContainerForItemOverride(DependencyObject element,object item){
   base.PrepareContainerForItemOverride(element,item);
   var row=(ListBoxItem)element;
   row.HorizontalContentAlignment=HorizontalAlignment.Stretch;
   row.Padding=new Thickness(0);row.Margin=new Thickness(0);
   row.BorderThickness=new Thickness(0);
   Fill(row,(int)item);
  }
  protected override void ClearContainerForItemOverride(DependencyObject element,object item){
   var row=(ListBoxItem)element;row.Tag=null;row.Content=null;
   base.ClearContainerForItemOverride(element,item);
  }
 }
 void ReadVertical(){
  if(album==null||album.files.Length==0||displayed!=version)return;
  StopSlides();HideThumbs();
  BuildReader().ShowDialog();
 }
 Window BuildReader(){
  var book=album;int start=index;int current=start;int session=version;
  var w=PanelWindow(Lang.T("縦スクロール","Continuous reading"),960,900);
  var dock=new DockPanel{Background=Paint("#17152A")};w.Content=dock;
  var barRow=new DockPanel();DockPanel.SetDock(barRow,Dock.Top);dock.Children.Add(barRow);
  var end=Tool(Lang.T("この位置で戻る","Return here"),()=>w.Close());DockPanel.SetDock(end,Dock.Right);barRow.Children.Add(end);
  var counterText=new TextBlock{Foreground=Brushes.White,Margin=new Thickness(12),VerticalAlignment=VerticalAlignment.Center};
  barRow.Children.Add(counterText);
  var list=new Pages{BorderThickness=new Thickness(0),Background=Paint("#101215")};dock.Children.Add(list);
  ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
  ScrollViewer.SetVerticalScrollBarVisibility(list,ScrollBarVisibility.Visible);
  ScrollViewer.SetCanContentScroll(list,true);
  VirtualizingPanel.SetIsVirtualizing(list,true);
  VirtualizingPanel.SetVirtualizationMode(list,VirtualizationMode.Recycling);
  VirtualizingPanel.SetScrollUnit(list,ScrollUnit.Pixel);
  VirtualizingPanel.SetCacheLength(list,new VirtualizationCacheLength(0.2));
  VirtualizingPanel.SetCacheLengthUnit(list,VirtualizationCacheLengthUnit.Page);
  var gate=new System.Threading.SemaphoreSlim(1,1);
  bool closed=false;
  var source=new Album{files=book.files,zip=book.zip,pdf=book.pdf,inner=book.inner,innerKey=book.innerKey,route=book.route,readerEdge=Pressure()?896:1600};
  Action label=()=>counterText.Text=(current+1)+" / "+source.files.Length+"    "+source.Label(current);
  label();
  list.Fill=async(row,page)=>{
   var key=new object();row.Tag=key;
   var text=new TextBlock{Text=(page+1)+" …",Foreground=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
   var box=new Grid{Height=Math.Max(240,list.ActualWidth*1.1),Background=list.Background};
   box.Children.Add(text);row.Content=box;
   await gate.WaitAsync();
   try{
    if(closed||row.Tag!=key||session!=version)return;
    var image=await Task.Run(()=>{
     using(new Request(()=>System.Threading.Volatile.Read(ref closed)||System.Threading.Volatile.Read(ref version)!=session,null,true))
      return source.DecodeAt(page,false);
    });
    if(closed||row.Tag!=key)return;
    var img=new Image{Source=image,Stretch=Stretch.Uniform,IsHitTestVisible=false};
    box.Children.Clear();box.Children.Add(img);
    Action resize=()=>box.Height=Math.Max(1,Math.Max(1,box.ActualWidth)*image.PixelHeight/image.PixelWidth);
    box.SizeChanged+=(s,e)=>{if(e.WidthChanged)resize();};resize();
   }catch(Exception ex){if(!closed&&row.Tag==key){box.Height=100;text.Text=(page+1)+"  "+(ReadFailure(ex)??Lang.T("表示できません","Unavailable"));}}
   finally{gate.Release();}
  };
  list.ItemsSource=Enumerable.Range(0,book.files.Length).ToList();
  list.AddHandler(ScrollViewer.ScrollChangedEvent,new ScrollChangedEventHandler((s,e)=>{
   var hit=list.InputHitTest(new Point(list.ActualWidth/2,list.ActualHeight*.35)) as DependencyObject;
   if(hit==null)return;
   var row=ItemsControl.ContainerFromElement(list,hit) as ListBoxItem;
   if(row!=null){int n=list.ItemContainerGenerator.IndexFromContainer(row);if(n>=0){current=n;label();}}
  }));
  w.Loaded+=(s,e)=>{list.ScrollIntoView(start);list.Focus();};
  w.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;w.Close();}};
  w.Closed+=(s,e)=>{
   System.Threading.Volatile.Write(ref closed,true);list.ItemsSource=null;
   if(IsVisible&&session==version&&album==book&&current!=index)JumpTile(current);
  };
  return w;
 }
}
