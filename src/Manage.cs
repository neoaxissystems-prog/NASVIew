// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading.Tasks;
using Microsoft.Win32;
using P=System.IO.Path;
public partial class Viewer{
 class TabPlace{public string path,page;public string[] route;}
 List<TabPlace> places;
 TabPlace active;
 ScrollViewer tabStrip;
 void DropTabs(){
  if(tabStrip!=null)((DockPanel)Content).Children.Remove(tabStrip);
  tabStrip=null;places=null;active=null;
 }
 void RememberTab(){
  if(active!=null&&album!=null&&!InFavorites&&index>=0&&index<album.files.Length)active.page=album.files[index];
 }
 void AddTab(string path){
  if(places==null){
   places=new List<TabPlace>();
   tabStrip=new ScrollViewer{HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,MaxHeight=68};
   DockPanel.SetDock(tabStrip,Dock.Top);((DockPanel)Content).Children.Insert(1,tabStrip);
   if(album!=null&&!InFavorites)places.Add(active=new TabPlace{path=TabPath(),route=album.route});
  }
  RememberTab();places.Add(active=new TabPlace{path=path});Open(path);tabStrip.ScrollToRightEnd();
 }
 void DrawTabs(string path){
  if(active==null)return;
  active.path=path;
  var row=new StackPanel{Orientation=Orientation.Horizontal};tabStrip.Content=row;
  if(places.Count>TabWindow){
   Button all=null;all=Tool((places.IndexOf(active)+1)+" / "+places.Count+" ▾",()=>TabPicker(all));row.Children.Add(all);
  }
  foreach(var t in places.Skip(TabStart()).Take(TabWindow)){
   var b=Tool(ShortName(t.path.TrimEnd('\\')),()=>SwitchTab(t));
   if(string.IsNullOrEmpty((string)b.Content))b.Content=t.path;if(t.route!=null)b.Content=ShortName(t.route.Last());b.MaxWidth=205;b.ToolTip=t.path;if(t!=active)b.Background=Paint("#383449");
   b.MouseDown+=(s,e)=>{if(e.ChangedButton==System.Windows.Input.MouseButton.Middle){e.Handled=true;CloseTab(t);}};row.Children.Add(b);if(t==active)b.Loaded+=(s,e)=>b.BringIntoView();
   row.Children.Add(Tool("×",()=>CloseTab(t)));
  }
  row.Children.Add(Tool(Lang.T("＋ ファイル","＋ File"),()=>ChooseTab(false)));
  row.Children.Add(Tool(Lang.T("＋ フォルダー","＋ Folder"),()=>ChooseTab(true)));
  tabStrip.PreviewMouseWheel-=TabWheel;tabStrip.PreviewMouseWheel+=TabWheel;
 }
 int tabDelta;
 void TabWheel(object sender,System.Windows.Input.MouseWheelEventArgs e){
  if(places==null||places.Count<2)return;
  e.Handled=true;int count=WheelSteps(ref tabDelta,e.Delta);if(count==0)return;EaseKey(count>0?"Ctrl+Shift+Tab":"Ctrl+Tab");
 }
 void ChooseTab(bool folder){
  StopSlides();
  if(folder){using(var d=new System.Windows.Forms.FolderBrowserDialog{ShowNewFolderButton=false})
   if(d.ShowDialog()==System.Windows.Forms.DialogResult.OK)AddTab(d.SelectedPath);}
  else{var d=new OpenFileDialog();if(d.ShowDialog(this)==true)AddTab(d.FileName);}
 }
 Dictionary<string,int> scores;
 void LoadScores(){
  if(scores!=null)return;
  scores=ReadRatings(privateMode?null:Local("ratings.txt"));
 }
 static Dictionary<string,int> ReadRatings(string file){
  var map=new Dictionary<string,int>(StringComparer.Ordinal);
  if(file!=null&&File.Exists(file)){
   if(new FileInfo(file).Length>16777216)throw new IOException();
   foreach(var line in File.ReadLines(file))if(line.Length>2&&line[1]=='\t'&&line[0]>='1'&&line[0]<='5')map[line.Substring(2)]=line[0]-48;
  }
  return map;
 }
 int Score(string id){int n;return scores.TryGetValue(id,out n)?n:0;}
 void SetScore(string id,int n){
  var copy=new Dictionary<string,int>(scores);
  if(n==0)copy.Remove(id);else copy[id]=n;
  CommitScores(copy);
 }
 void CommitScores(Dictionary<string,int> copy){
  if(!privateMode){
   var lines=copy.Select(x=>x.Value+"\t"+x.Key).ToArray();
   if(lines.Sum(x=>(long)System.Text.Encoding.UTF8.GetByteCount(x)+2)>16777210)throw new IOException();
   AtomicText(Local("ratings.txt"),lines);
  }
  scores=copy;
 }
 int minimumStars;
 string[] Rated(string[] all,int n){return n==0?all:all.Where(x=>Score(album.zip==null?x:album.zip+"|"+album.innerKey+x)>=n).ToArray();}
 void Rate(){
  var id=CurrentId();if(id==null)return;StopSlides();
  try{LoadScores();}catch{NotifyAction(Lang.T("評価を読めません","Cannot read ratings"));return;}
  var w=PanelWindow(Lang.T("星評価","Ratings"),490,245);
  var box=new StackPanel{Margin=new Thickness(18)};w.Content=box;
  box.Children.Add(new TextBlock{Text=ShortName(id)+(privateMode?"  •  Private":""),TextTrimming=TextTrimming.CharacterEllipsis});
  for(int mode=0;mode<2;mode++){
   bool filter=mode==1;
   if(filter)box.Children.Add(new TextBlock{Text=Lang.T("指定した星以上で絞り込み","Filter by minimum rating"),Margin=new Thickness(0,14,0,0)});
   var row=new StackPanel{Orientation=Orientation.Horizontal};box.Children.Add(row);
   for(int i=0;i<=5;i++){
    int n=i;var b=Tool(n==0?(filter?Lang.T("全件","All"):Lang.T("解除","Clear")):n+"★",()=>{
     if(CurrentId()!=id){w.Close();return;}
     if(!filter){
      try{SetScore(ItemKey(index),n);UpdateScore();if(minimumStars>n&&unfiltered!=null){var subsetNow=Rated(unfiltered,minimumStars);if(subsetNow.Length==0)ClearFilter();else{album=Subset(subsetNow);index=Math.Min(index,subsetNow.Length-1);ShowPage();}}w.Close();NotifyAction(n+" ★");}catch{MessageBox.Show(w,Lang.T("保存できません","Save failed"));}return;
     }
     var all=unfiltered??album.files;
     var subset=Rated(all,n);
     if(subset.Length==0){w.Title=Lang.T("該当なし","No matches");return;}
     string selected=album.files[index];ResetSearch();minimumStars=n;if(n!=0)unfiltered=all;
     album=Subset(subset);index=Math.Max(0,Array.IndexOf(subset,selected));w.Close();ShowPage();
    });
    if(!filter&&Score(ItemKey(index))==i)b.Background=Paint("#A34311");row.Children.Add(b);
   }
  }
  w.ShowDialog();
 }
 void ManageMenu(ContextMenu menu){
  var m=new MenuItem{Header=Lang.T("選別・変換","Rate and convert")};menu.Items.Add(m);
  Command(m,Lang.T("一覧で複数選択","Select in grid"),"Tab",()=>ShowThumbs(true));
  Command(m,Lang.T("一括変換…","Batch convert…"),"",Batch);
  var rating=Command(m,Lang.T("星評価・絞り込み…","Rate and filter…"),"",Rate);
  var dupe=Command(m,Lang.T("重複画像を探す…","Find duplicates…"),"",()=>Discover(false));
  var similar=Command(m,Lang.T("この画像に似た画像…","Find similar images…"),"",()=>Discover(true));
  m.SubmenuOpened+=(s,e)=>{rating.IsEnabled=CurrentId()!=null;dupe.IsEnabled=similar.IsEnabled=Ready&&album.pdf==null;};
 }
}

