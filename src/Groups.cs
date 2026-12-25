// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

public partial class Viewer {
 string activeGroup;
 Dictionary<string,List<string>> groups=new Dictionary<string,List<string>>(StringComparer.OrdinalIgnoreCase);
 static string Encode(string x){return Convert.ToBase64String(Encoding.UTF8.GetBytes(x));}
 static string DecodeText(string x){return Encoding.UTF8.GetString(Convert.FromBase64String(x));}
 void LoadGroups(){
  var data=new Dictionary<string,List<string>>(StringComparer.OrdinalIgnoreCase);
  string file=Local("groups.txt");
  if(File.Exists(file)){
   if(new FileInfo(file).Length>33554432)throw new InvalidDataException();
   foreach(string line in File.ReadLines(file)){
    var parts=line.Split('\t');string label=DecodeText(parts[0]);
    data.Add(label,parts.Skip(1).Select(DecodeText).ToList());
   }
  }
  groups=data;
 }
 void ChangeGroups(Action change){
  if(privateMode||erased)return;
  using(var mutex=new System.Threading.Mutex(false,"Local\\NagiViewGroups")){
   try{if(!mutex.WaitOne(1500))throw new IOException();}catch(System.Threading.AbandonedMutexException){}
   try{
    LoadGroups();change();
    var lines=groups.Select(g=>string.Join("\t",new[]{Encode(g.Key)}.Concat(g.Value.Select(Encode)))).ToArray();
    AtomicText(Local("groups.txt"),lines);
   }finally{mutex.ReleaseMutex();}
  }
 }
 void RelinkGroup(string oldId,string newId){
  if(privateMode||!File.Exists(Local("groups.txt")))return;
  try{ChangeGroups(()=>{
   foreach(var members in groups.Values){
    int i=members.FindIndex(x=>SameId(x,oldId));if(i<0)continue;
    if(newId==null)members.RemoveAt(i);else members[i]=newId;
   }
  });}catch{status.Text=Lang.T("グループを更新できません。","Could not update groups.");}
 }
 string[] GroupItems(string name){
  if(name==null)return favorites.ToArray();
  List<string> members;
  if(!groups.TryGetValue(name,out members))return new string[0];
  var set=new HashSet<string>(members,StringComparer.Ordinal);
  return favorites.Where(s=>set.Contains(s)).ToArray();
 }
 void OpenGroup(string name){
  if(privateMode)return;
  var items=GroupItems(name);
  if(items.Length==0){NotifyAction(Lang.T("このグループには画像がありません。","This group is empty."));return;}
  StopSlides();SavePosition();Unwatch();ClearFilter();
  if(!InFavorites){
   previousAlbum=album;previousIndex=index;previousPair=pair;previousFolder=folderSource;
  }
  activeGroup=name;folderSource=null;pair=false;ApplyReading();spread.Foreground=Foreground;
  welcome.Visibility=Visibility.Collapsed;
  album=new Album{files=items,favorites=true};index=0;ShowPage();
 }
 void GroupDialog(){
  if(privateMode)return;
  StopSlides();HideThumbs();
  try{favorites=ReadStars();LoadGroups();}catch{MessageBox.Show(this,Lang.T("グループを読み込めません。","Could not load groups."));return;}
  string id=CurrentId();
  var panel=new DockPanel{Margin=new Thickness(18)};
  var win=new Window{Title=Lang.T("お気に入りグループ","Favorite groups"),Owner=this,Content=panel,Width=510,Height=440,FontFamily=FontFamily,FontSize=14,WindowStartupLocation=WindowStartupLocation.CenterOwner};
  var header=new TextBlock{Text=id==null?Lang.T("グループを選択してください。","Select a group."):Lang.T("チェックしたグループに現在の画像を登録します。","Check groups to add the current image to them."),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,12)};
  var list=new ListBox{HorizontalContentAlignment=HorizontalAlignment.Stretch};
  var actions=new WrapPanel{Margin=new Thickness(0,12,0,0)};
  DockPanel.SetDock(header,Dock.Top);panel.Children.Add(header);DockPanel.SetDock(actions,Dock.Bottom);panel.Children.Add(actions);panel.Children.Add(list);
  Action<string> rebuild=null;
  Action error=()=>MessageBox.Show(win,Lang.T("変更できません。名前の重複や保存先を確認してください。","Could not save. Check for duplicate names or a storage error."));
  rebuild=selected=>{
   list.Items.Clear();
   list.Items.Add(new ListBoxItem{Content=Lang.T("すべてのお気に入り","All favorites")+"  ("+favorites.Count+")",Padding=new Thickness(10)});
   list.SelectedIndex=0;
   foreach(var name in groups.Keys.OrderBy(x=>x)){
    string key=name;
    var cb=new CheckBox{IsEnabled=Ready,IsChecked=id!=null&&groups[key].Any(x=>SameId(id,x)),Content=new TextBlock{Text=key+"  ("+GroupItems(key).Length+")"}};
    var title=(TextBlock)cb.Content;cb.Content=null;cb.Margin=new Thickness(0,0,14,0);
    var body=new DockPanel();body.Children.Add(cb);body.Children.Add(title);
    var row=new ListBoxItem{Content=body,Tag=key,Padding=new Thickness(10)};
    row.MouseDoubleClick+=(sender,args)=>{if(!cb.IsMouseOver&&GroupItems(key).Length>0){win.Close();OpenGroup(key);}};
    cb.Click+=(s,e)=>{
     try{
      bool add=cb.IsChecked==true;
      if(add&&!favorites.Any(x=>SameId(x,id))&&!SaveStar(id,true)){cb.IsChecked=false;return;}
      string actual=favorites.FirstOrDefault(x=>SameId(x,id))??id;
      ChangeGroups(()=>{groups[key].RemoveAll(x=>SameId(x,id));if(add)groups[key].Add(actual);});
      RefreshStars();rebuild(key);
     }catch{error();}
    };
    list.Items.Add(row);if(key==selected)list.SelectedItem=row;
   }
  };
  Func<string> current=()=>list.SelectedItem==null?null:(string)((ListBoxItem)list.SelectedItem).Tag;
  Action<string,Action> addButton=(caption,act)=>{
   var btn=new Button{Content=caption,Padding=new Thickness(12,6,12,6),Margin=new Thickness(3)};
   btn.Click+=(s,e)=>{try{act();}catch{error();}};actions.Children.Add(btn);
  };
  Func<string,string> prompt=old=>{
   var text=new TextBox{Text=old??"",MaxLength=64,Padding=new Thickness(5)};
   var pane=new StackPanel{Margin=new Thickness(18)};
   var dialog=new Window{FontFamily=FontFamily,Owner=win,Title=Lang.T("グループ名","Group name"),Width=360,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=pane};
   var ok=new Button{Content="OK",Height=30,IsDefault=true,Margin=new Thickness(0,10,0,0)};
   pane.Children.Add(text);pane.Children.Add(ok);ok.Click+=(s,e)=>dialog.DialogResult=true;
   dialog.Loaded+=(s,e)=>{text.Focus();text.SelectAll();};
   return dialog.ShowDialog()==true?text.Text.Trim():null;
  };
  addButton(Lang.T("新規","New"),()=>{string key=prompt(null);if(!string.IsNullOrEmpty(key)){ChangeGroups(()=>groups.Add(key,new List<string>()));rebuild(key);}});
  addButton(Lang.T("名前変更","Rename"),()=>{
   string key=current();if(key==null)return;string name=prompt(key);if(string.IsNullOrEmpty(name))return;
   ChangeGroups(()=>{var members=groups[key];groups.Remove(key);groups.Add(name,members);});
   if(activeGroup==key)activeGroup=name;rebuild(name);
  });
  addButton(Lang.T("削除","Delete group"),()=>{
   string key=current();if(key==null)return;
   if(MessageBox.Show(win,Lang.T("グループのみ削除しますか？画像とお気に入りは残ります。","Delete only this group? Images and favorites will be kept.")+"\n"+key,"NASVIew",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   ChangeGroups(()=>groups.Remove(key));if(activeGroup==key)activeGroup=null;rebuild(null);
  });
  Action browse=()=>{var key=current();if(GroupItems(key).Length==0){win.Title=Lang.T("画像がありません。","No images.");return;}win.Close();OpenGroup(key);};
  addButton(Lang.T("開く","Open"),browse);
  addButton(Lang.T("閉じる","Close"),()=>win.Close());
  rebuild(activeGroup);win.ShowDialog();
  if(InFavorites){
   if(unfiltered!=null)ClearFilter();
   var items=GroupItems(activeGroup);
   if(items.Length==0)LeaveCollection();
   else if(!items.SequenceEqual(album.files)&&unfiltered==null){
    string selected=album.files[index];album=Subset(items);index=Math.Max(0,Array.IndexOf(items,selected));ShowPage();
   }
  }
 }
}
