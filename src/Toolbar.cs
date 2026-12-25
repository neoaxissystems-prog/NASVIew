// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Collections.ObjectModel;

public partial class Viewer {
 // IDs follow creation order, independent of labels and current visual order.
 static readonly int[] DefaultToolbar={0,14,1,2,15,16,3,4,5,6,13,7,12,8,10,11,9};
 int[] toolbarOrder=(int[])DefaultToolbar.Clone();
 Button[] toolbarButtons;
 static int[] ReadToolbar(string value){
  if(value==null||value=="0,14,1,2,15,16,3,4,5,6,7,8,13,10,11,12,9")return (int[])DefaultToolbar.Clone();
  var parts=value.Split(',');
  if(parts.Length!=DefaultToolbar.Length&&parts.Length!=15)return null;
  int[] ids=new int[parts.Length];
  for(int i=0;i<ids.Length;i++){
   if(!int.TryParse(parts[i],out ids[i])||ids[i]<0||ids[i]>=ids.Length)return null;
  }
  if(ids.Distinct().Count()!=ids.Length)return null;
  if(ids.Length==15){
   var old=ids.ToList();old.InsertRange(old.IndexOf(2)+1,new[]{15,16});return old.ToArray();
  }
  return ids;
 }
 void SetupRotation(){
  Add(bar,Lang.T("左回転","Left"),shortcuts[25].Title,()=>TransformPage(-1));
  Add(bar,Lang.T("右回転","Right"),shortcuts[24].Title,()=>TransformPage(1));
 }
 void ApplyToolbar(){
  if(toolbarButtons==null)toolbarButtons=bar.Children.Cast<Button>().ToArray();
  int[] group={0,1,1,2,2,2,2,2,2,4,3,3,2,2,0,5,5};
  bar.Children.Clear();
  int last=-1;
  foreach(int id in toolbarOrder){
   var btn=toolbarButtons[id];
   btn.Margin=new Thickness(last<0||last==group[id]?2:11,4,2,4);
   StyleButton(id);bar.Children.Add(btn);if(btn.Visibility==Visibility.Visible)last=group[id];
  }
 }
 Action<int[]> EditToolbar(StackPanel parent,int[] draft,DisplayPrefs prefsDraft){
  var names=new[]{Lang.T("開く","Open"),Lang.T("◀  前の画像","◀  Previous"),Lang.T("▶  次の画像","▶  Next"),
   Lang.T("−  縮小","−  Zoom out"),Lang.T("＋  拡大","＋  Zoom in"),"100%",Lang.T("フィット","Fit"),
   Lang.T("見開き","Spread"),Lang.T("全画面","Full screen"),Lang.T("設定","Settings"),Lang.T("☆  登録・解除","☆  Toggle favorite"),
   Lang.T("お気に入り","Favorites"),Lang.T("再生","Play"),Lang.T("一覧","Grid"),Lang.T("移動","Go"),Lang.T("左回転","Rotate left"),Lang.T("右回転","Rotate right")};
  parent.Children.Add(new TextBlock{Text=Lang.T("上部メニューの並び順","Toolbar order"),Margin=new Thickness(0,16,0,4),FontWeight=FontWeights.SemiBold});
  parent.Children.Add(new TextBlock{Text=Lang.T("チェックを外すと非表示。上の項目ほど左に表示されます。","Uncheck to hide. Items at the top appear on the left."),Margin=new Thickness(0,0,0,8)});
  var body=new DockPanel();
  var controls=new StackPanel{Width=135,Margin=new Thickness(10,0,0,0)};
  DockPanel.SetDock(controls,Dock.Right);body.Children.Add(controls);
  var rows=new ObservableCollection<CheckBox>();
  var list=new ListBox{Height=168,ItemsSource=rows};
  body.Children.Add(list);parent.Children.Add(body);
  Func<string,Button> make=text=>{
   var button=new Button{Content=text,Height=33,Margin=new Thickness(0,0,0,7)};
   controls.Children.Add(button);return button;
  };
  var up=make(Lang.T("↑ 左へ","↑ Move left"));
  var down=make(Lang.T("↓ 右へ","↓ Move right"));
  var simple=make(Lang.T("基本だけ表示","Essentials"));
  var reset=make(Lang.T("順序・表示を戻す","Reset toolbar"));
  list.SelectionChanged+=(s,e)=>{up.IsEnabled=list.SelectedIndex>0;down.IsEnabled=list.SelectedIndex>=0&&list.SelectedIndex<draft.Length-1;};
  Action<int[]> load=ids=>{
   ids.CopyTo(draft,0);rows.Clear();
   foreach(int id in draft){
    int bit=1<<id;
    var cb=new CheckBox{Content=names[id],IsChecked=(prefsDraft.Hidden&bit)==0,Margin=new Thickness(2)};
    cb.Click+=(s,e)=>{list.SelectedItem=cb;if(cb.IsChecked==true)prefsDraft.Hidden&=~bit;else prefsDraft.Hidden|=bit;};
    rows.Add(cb);
   }
   list.SelectedIndex=0;list.ScrollIntoView(list.SelectedItem);
  };
  Action<int> shift=delta=>{
   int i=list.SelectedIndex,j=i+delta;if(i<0||j<0||j>=draft.Length)return;
   int tmp=draft[i];draft[i]=draft[j];draft[j]=tmp;
   rows.Move(i,j);list.SelectedIndex=j;list.ScrollIntoView(list.SelectedItem);
  };
  simple.Click+=(s,e)=>{
   prefsDraft.Hidden=0;foreach(int id in new[]{7,10,11,12,14})prefsDraft.Hidden|=1<<id;
   load(DefaultToolbar);
  };
  up.Click+=(s,e)=>shift(-1);down.Click+=(s,e)=>shift(1);reset.Click+=(s,e)=>{prefsDraft.Hidden=0;load(DefaultToolbar);};
  load(draft);return load;
 }
}
