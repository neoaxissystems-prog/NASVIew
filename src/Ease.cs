// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Threading.Tasks;
using P=System.IO.Path;
public partial class Viewer{
 Button[] stars;
 StackPanel ratingBar;
 string ItemKey(int i){return (album.zip==null?"":album.zip+"|"+album.innerKey)+album.files[i];}
 void RatingBar(DockPanel line){
  ratingBar=new StackPanel{Orientation=Orientation.Horizontal,Visibility=Visibility.Collapsed};
  DockPanel.SetDock(ratingBar,Dock.Right);line.Children.Add(ratingBar);
  stars=new Button[5];
  for(int i=0;i<5;i++){
   int n=i+1;
   var b=stars[i]=Tool("☆",()=>{if(Ready)ApplyScores(new[]{index},n,true);});
   b.Margin=new Thickness(0);b.Padding=new Thickness(3,0,3,0);b.Background=Brushes.Transparent;b.FontSize=16;
   b.ToolTip=Lang.T("評価 "+n+"  •  同じ星で解除","Rate "+n+" • Click again to clear");
   ratingBar.Children.Add(b);
  }
  var filter=Tool("▾",Rate);filter.ToolTip=Lang.T("星評価で絞り込み","Filter by stars");filter.Padding=new Thickness(5,0,5,0);filter.Margin=new Thickness(1);
  ratingBar.Children.Add(filter);
  ratingBar.MouseEnter+=(s,e)=>{if(scores==null)try{LoadScores();UpdateScore();}catch{NotifyAction(Lang.T("評価を読み込めません","Cannot load ratings"));}};
 }
 bool checkedRatings;
 async void RestoreRatings(){
  checkedRatings=true;int epoch=privacyEpoch;
  try{
   string path=Local("ratings.txt");
   var map=await Task.Run(()=>File.Exists(path)?ReadRatings(path):null);
   if(epoch==privacyEpoch&&!privateMode&&scores==null&&map!=null){scores=map;UpdateScore();}
  }catch{}
 }
 int lastRating=-1;
 void UpdateScore(){
  if(stars==null)return;
  if(album==null){ratingBar.Visibility=Visibility.Collapsed;return;}
  if(displayed!=version)return;
  if(ratingBar.Visibility!=Visibility.Visible)ratingBar.Visibility=Visibility.Visible;
  if(!checkedRatings&&scores==null&&!privateMode)RestoreRatings();
  int n=scores==null?0:Score(ItemKey(index));
  if(n==lastRating)return;
  lastRating=n;
  for(int i=0;i<5;i++){string icon=i<n?"★":"☆";if((string)stars[i].Content!=icon){stars[i].Content=icon;stars[i].Foreground=i<n?Paint("#FFD273"):Brushes.White;}}
 }
 void ApplyScores(int[] items,int n,bool toggle){
  if(album==null||items.Length==0)return;
  try{
   LoadScores();if(toggle&&Score(ItemKey(items[0]))==n)n=0;
   var copy=new Dictionary<string,int>(scores);
   foreach(int i in items){string id=ItemKey(i);if(n==0)copy.Remove(id);else copy[id]=n;}
   CommitScores(copy);UpdateScore();
   if(n<minimumStars&&unfiltered!=null){
    var subset=Rated(unfiltered,minimumStars);string current=album.files[index];
    HideThumbs();
    if(subset.Length==0)ClearFilter();
    else{album=Subset(subset);index=Math.Max(0,Array.IndexOf(subset,current));ShowPage();}
   }
   NotifyAction(items.Length+Lang.T("枚  •  "," images  •  ")+n+" ★");
  }catch{NotifyAction(Lang.T("評価を保存できません","Could not save ratings"));}
 }
 HashSet<int> picks;
 int anchor=-1;
 Button multi;
 void Pick(int i,ModifierKeys mods){
  if(!overview||(mods&(ModifierKeys.Control|ModifierKeys.Shift))==0){JumpTile(i);return;}
  if(picks==null)picks=new HashSet<int>();
  if((mods&ModifierKeys.Shift)!=0){
   if((mods&ModifierKeys.Control)==0)picks.Clear();
   if(anchor<0)anchor=index;
   for(int j=Math.Min(anchor,i);j<=Math.Max(anchor,i);j++)picks.Add(j);
  }else{anchor=i;if(!picks.Add(i))picks.Remove(i);}
  MarkTiles();
 }
 void MarkTiles(){
  multi.Content=Lang.T("選択 ","Selected ")+(picks==null?0:picks.Count)+" ▾";
  firstTile=-1;RenderTiles();
 }
 void MultiMenu(){
  var m=new ContextMenu{FontFamily=FontFamily,PlacementTarget=multi,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
  Command(m,Lang.T("すべて選択","Select all"),"Ctrl+A",()=>{picks=new HashSet<int>(Enumerable.Range(0,album.files.Length));MarkTiles();});
  Command(m,Lang.T("選択を解除","Clear selection"),"",()=>{picks=null;anchor=-1;MarkTiles();});
  if(picks!=null&&picks.Count>0){
   var ids=picks.OrderBy(i=>i).ToArray();var source=album;
   for(int i=5;i>=0;i--){
    int n=i;Command(m,n==0?Lang.T("評価を解除","Clear rating"):new string('★',n),"",()=>{if(album==source){ApplyScores(ids,n,false);if(overview){picks=null;MarkTiles();}}});
   }
   Command(m,Lang.T("選択した画像を一括変換…","Convert selected images…"),"",()=>{if(album==source)BatchSelection(ids);});
  }
  m.IsOpen=true;
 }
 void SwitchTab(TabPlace t){
  if(t==active&&!InFavorites)return;
  RememberTab();active=t;keepImage=t.page;nextRoute=t.route;Open(t.path);
 }
 void CloseTab(TabPlace t){
  if(places==null||!places.Contains(t))return;
  int i=places.IndexOf(t);places.Remove(t);
  if(places.Count==0){DropTabs();return;}
  if(t==active){active=null;SwitchTab(places[Math.Min(i,places.Count-1)]);}
  else DrawTabs(active.path);
 }
 bool EaseKey(string key){
  if(key=="Ctrl+A"&&overview){picks=new HashSet<int>(Enumerable.Range(0,album.files.Length));MarkTiles();return true;}
  if(key=="Ctrl+N"){ChooseTab(false);return true;}
  if(key=="Ctrl+Shift+N"){ChooseTab(true);return true;}
  if(places==null)return false;
  if(key=="Ctrl+W"){CloseTab(active);return true;}
  if(key!="Ctrl+Tab"&&key!="Ctrl+Shift+Tab")return false;
  SwitchTab(places[(places.IndexOf(active)+(key=="Ctrl+Tab"?1:places.Count-1))%places.Count]);return true;
 }
 void QuickMenus(ContextMenu open){
  var side=area.ContextMenu;
  var quick=new MenuItem{Header=Lang.T("選別・変換","Rate and convert")};
  side.Items.Insert(0,quick);
  var more=new MenuItem{Header=Lang.T("その他の操作","More actions")};
  foreach(var item in side.Items.OfType<MenuItem>().ToArray()){
   var label=item.Header as string;
   if(label!=null&&new[]{Lang.T("開く…","Open…"),Lang.T("フォルダーを開く…","Open folder…"),Lang.T("前の画像","Previous image"),Lang.T("次の画像","Next image"),Lang.T("設定…","Settings…")}.Contains(label)){
    side.Items.Remove(item);more.Items.Add(item);
   }
  }
  side.Items.Add(more);
  for(int i=side.Items.Count-1;i>0;i--)if(side.Items[i] is Separator&&side.Items[i-1] is Separator)side.Items.RemoveAt(i);
  Command(quick,Lang.T("星評価・絞り込み…","Rate and filter…"),"",Rate);
  Command(quick,Lang.T("一覧で複数選択","Select in grid"),"Tab",()=>ShowThumbs(true));
  Command(quick,Lang.T("一括変換…","Batch convert…"),"",Batch);
  var tab=Command(quick,Lang.T("現在の場所を新しいタブで開く","Duplicate tab"),"",()=>{
   if(album==null||InFavorites)return;
   string path=TabPath();keepImage=album.files[index];nextRoute=album.route;AddTab(path);
  });
  side.Opened+=(s,e)=>{quick.IsEnabled=Ready;tab.IsEnabled=Ready&&!InFavorites;};
  var tabs=new MenuItem{Header=Lang.T("新しいタブ","New tab")};open.Items.Insert(2,tabs);
  Command(tabs,Lang.T("画像・書庫…","Image or archive…"),"Ctrl+N",()=>ChooseTab(false));
  Command(tabs,Lang.T("フォルダー…","Folder…"),"Ctrl+Shift+N",()=>ChooseTab(true));
  Command(tabs,Lang.T("多重 ZIP…","Nested ZIP…"),"",Nested);
  var currentBook=Command(quick,Lang.T("書庫の中を選び直す…","Browse this archive…"),"",()=>{if(album!=null&&album.zip!=null)BrowseBook(album.zip);});
  side.Opened+=(s,e)=>currentBook.Visibility=album!=null&&album.zip!=null&&Inner(album.zip)?Visibility.Visible:Visibility.Collapsed;
  open.Items.Insert(3,new Separator());
  var hint=Lang.T("Ctrl を押してドロップすると新しいタブで開きます","Ctrl + drop to open a new tab");
  welcome.ToolTip=hint;
  var guide=new TextBlock{Text=Lang.T("左右の端で移動   •   Tab で一覧   •   F でお気に入り","Click edges to navigate  •  Tab for grid  •  F to favorite"),FontSize=12,HorizontalAlignment=HorizontalAlignment.Center,Foreground=Paint("#CEC4EE"),Margin=new Thickness(0,10,0,0)};
  welcome.Children.Add(guide);
 }
 string TabPath(){return album.zip??album.root??album.files[index];}
 static string CodecHint(string name){
  string ext=P.GetExtension(ShortName(name)).ToLowerInvariant();
  if(ext==".psd")return Lang.T("PSDは8ビットRGB・グレー合成画像（非圧縮/RLE）に対応します。","PSD requires 8-bit RGB or gray composite (raw/RLE).");
  if(!new[]{".jxl",".avif",".webp",".heic",".heif",".cr2",".cr3",".nef",".arw",".dng",".orf",".raf",".rw2"}.Contains(ext))return "";
  try{
   using(var k=Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(@"CLSID\{7ED96837-96F0-4812-B211-F13C24117ED3}\Instance")){
    if(k==null)return "";
    foreach(var id in k.GetSubKeyNames())using(var dec=Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(@"CLSID\"+id)){
     if(dec!=null&&Convert.ToString(dec.GetValue("FileExtensions")).Split(',',';').Any(x=>x.Trim().Equals(ext,StringComparison.OrdinalIgnoreCase)))return ext+Lang.T(" のデコーダー登録あり。破損や形式の互換性をご確認ください。"," decoder registered. Check file integrity and format compatibility.");
    }
    return ext+Lang.T(" のWIC登録を確認できません。対応するWindowsコーデックをご確認ください。"," WIC registration not found. Check Windows codec support.");
   }
  }catch{return "";}
 }
}


