// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Text;
using System.Threading;

public partial class Viewer {
 Button star,collection;
 List<string> favorites=new List<string>();
 Album previousAlbum;
 int previousIndex;
 bool previousPair;
 string previousFolder;
 string FavoritesPath {get{return System.IO.Path.Combine(System.IO.Path.GetDirectoryName(prefs),"favorites.txt");}}
 bool InFavorites {get{return album!=null&&album.favorites;}}
 string CurrentId(){
  if(album==null||version!=displayed)return null;
  return album.zip==null?album.files[index]:album.zip+"|"+album.files[index];
 }
 static bool SameId(string a,string b){
  if(a==null||b==null)return false;
  int x=a.IndexOf('|'),y=b.IndexOf('|');
  if(x!=y)return false;
  if(x<0)return string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
  return string.Compare(a,0,b,0,x,StringComparison.OrdinalIgnoreCase)==0&&a.Substring(x)==b.Substring(y);
 }
 bool starActive;
 void RefreshStars(){UpdateScore();
  UpdateHints();
  string id=CurrentId();
  bool active=!privateMode&&id!=null&&album.pdf==null&&album.inner==null&&favorites.Any(s=>SameId(s,id));
  collection.IsEnabled=!privateMode;
  star.IsEnabled=!privateMode&&id!=null&&album.pdf==null&&album.inner==null&&(active||left.Source!=null);
  starActive=active;StyleButton(10);
  star.Foreground=active?Paint("#FFCE65"):Foreground;
  star.Opacity=star.IsEnabled?1:.45;
  star.ToolTip=(pair&&right.Source!=null?(RightFirst?Lang.T("右の画像を","Right image — "):Lang.T("左の画像を","Left image — ")):"")+(active?Lang.T("お気に入りから外す","Remove from Favorites"):Lang.T("お気に入りに追加","Add to Favorites"))+"  "+Hint(17);
  StyleButton(11);
  collection.Foreground=InFavorites?Paint("#FFCE65"):Foreground;
  collection.ToolTip=privateMode?Lang.T("プライベート中は使用できません","Unavailable in private mode"):(InFavorites?Lang.T("元の表示に戻る","Return to previous view"):Lang.T("お気に入りを表示","Show Favorites"))+"  ("+favorites.Count+")  "+Hint(18);
 }
 void SetupStars(ContextMenu menu){
  try{favorites=ReadStars();}catch{status.Text=Lang.T("お気に入りを読み込めませんでした。","Could not load Favorites.");}
  Loaded+=(s,e)=>MigrateStars();
  star=Add(bar,"☆","",ToggleStar);
  star.FontSize=18;star.Padding=new Thickness(9,3,9,3);
  collection=Add(bar,Lang.T("お気に入り","Favorites"),"",ToggleCollection);
  var mark=new MenuItem{InputGestureText="F"};
  var view=new MenuItem{InputGestureText="Ctrl+B"};
  mark.Click+=(s,e)=>ToggleStar();view.Click+=(s,e)=>ToggleCollection();
  menu.Items.Add(mark);menu.Items.Add(view);
  menu.Opened+=(s,e)=>{
   mark.IsEnabled=star.IsEnabled;
   mark.Header=star.ToolTip.ToString().Split(new[]{"  "},StringSplitOptions.None)[0];
   view.IsEnabled=!privateMode;view.Header=InFavorites?Lang.T("元に戻る","Back"):Lang.T("お気に入り","Favorites");
  };
  RefreshStars();
 }
 void ToggleStar(){
  string id=CurrentId();
  if(id==null||!star.IsEnabled)return;
  bool adding=!favorites.Any(s=>SameId(s,id));
  if(!SaveStar(id,adding))return;
  NotifyAction(adding?Lang.T("★ お気に入りに追加","★ Added to Favorites"):Lang.T("お気に入りから削除","Removed from Favorites"));
  if(InFavorites&&!adding){
   StopSlides();
   var remaining=GroupItems(activeGroup);ResetSearch();
   if(remaining.Length==0){LeaveCollection();return;}
   album=new Album{files=remaining,favorites=true};
   index=Math.Min(index,album.files.Length-1);ShowPage();
  }else{
   RefreshStars();RefreshHud();
   status.Text=(adding?Lang.T("★ お気に入りに追加しました     ","★ Added to Favorites     "):Lang.T("お気に入りから外しました     ","Removed from Favorites     "))+album.Label(index);
  }
 }
 void ToggleCollection(){
  if(privateMode)return;
  StopSlides();SavePosition();
  if(InFavorites){LeaveCollection();return;}
  try{favorites=ReadStars();}catch{MessageBox.Show(this,Lang.T("お気に入りを読み込めませんでした。","Could not load Favorites."));return;}
  if(favorites.Count==0){NotifyAction(Lang.T("画像を開き、☆ または F で登録","Open an image and press F to add it"));return;}
  OpenGroup(null);
 }
 void LeaveCollection(){
  StopSlides();
  StopClip();++version;
  activeGroup=null;ResetSearch();album=previousAlbum;SyncThumbs();previousAlbum=null;index=previousIndex;folderSource=previousFolder;Watch();
  pair=previousPair;ApplyReading();spread.Foreground=pair?Paint(Lilac):Foreground;
  if(album!=null){ShowPage();return;}
  left.Source=right.Source=null;Title="NASVIew";notice.Text="";
  welcome.Visibility=Visibility.Visible;RefreshHints();RefreshStars();
 }
}
