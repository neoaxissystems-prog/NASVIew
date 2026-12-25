// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;

public partial class Viewer {
 readonly string[] symbols={"\uE8E5","\uE76B","\uE76C","\uE71F","\uE8A3","\uE9A6","\uE740","\uE89F","\uE740","\uE713","\uE734","\uE728","\uE768","\uE80A","\uE721","↶","↷"};
 string[] ToolbarLabels(){
  return new[]{Lang.T("開く","Open"),Lang.T("前へ","Prev"),Lang.T("次へ","Next"),Lang.T("縮小","Out"),Lang.T("拡大","In"),"100%",Lang.T("フィット","Fit"),Lang.T("見開き","Spread"),Lang.T("全画面","Full screen"),Lang.T("設定","Settings"),starActive?Lang.T("解除","Unstar"):Lang.T("登録","Star"),InFavorites?Lang.T("戻る","Back"):Lang.T("お気に入り","Favorites"),sliding?Lang.T("停止","Stop"):Lang.T("再生","Play"),Lang.T("一覧","Grid"),Lang.T("移動","Go"),Lang.T("左回転","Rotate left"),Lang.T("右回転","Rotate right")};
 }
 readonly int[] buttonStates=new int[17];
 void StyleButton(int id){
  if(toolbarButtons==null)return;
  int state=1+display.Style+(starActive&&id==10?4:0)+(InFavorites&&id==11?8:0)+(sliding&&id==12?16:0)+(full&&id==8?32:0)+((display.Hidden&(1<<id))!=0||id==13&&!gridEnabled?64:0)+(Lang.English?128:0);
  if(buttonStates[id]==state)return;
  buttonStates[id]=state;
  var b=toolbarButtons[id];
  var icon=symbols[id];
  if(id==10&&starActive)icon="\uE735";
  if(id==11&&InFavorites)icon="\uE72B";
  if(id==12&&sliding)icon="\uE71A";
  if(id==8&&full)icon="\uE73F";
  if(id==6)icon="\uE9A6";
  string title=ToolbarLabels()[id];bool dropdown=id==0||id==14;
  System.Windows.Automation.AutomationProperties.SetName(b,title);
  b.FontSize=14;b.MinHeight=34;b.MinWidth=34;
  b.Visibility=(display.Hidden&(1<<id))!=0||id==13&&!gridEnabled?Visibility.Collapsed:Visibility.Visible;
  b.Padding=new Thickness(display.Style==2?8:10,7,display.Style==2?8:10,7);
  if(id>=15){
   if(display.Style==0){b.Content=title;return;}
   var box=new StackPanel{Orientation=Orientation.Horizontal};
   box.Children.Add(new TextBlock{Text=icon,FontFamily=new FontFamily("Segoe UI Symbol"),FontSize=19,VerticalAlignment=VerticalAlignment.Center});
   if(display.Style==2)box.Children.Add(new TextBlock{Text=title,Margin=new Thickness(4,0,0,0),VerticalAlignment=VerticalAlignment.Center});
   b.Padding=new Thickness(8,3,8,3);b.Content=box;return;
  }
  if(display.Style==3){
   string[] classic={title+" ▾","◀","▶","−","＋","100%",title,title,title,title,starActive?"★":"☆",title,title,title,title+" ▾"};
   b.Content=classic[id];return;
  }
  if(display.Style==0){b.Content=title+(dropdown?" ▾":"");return;}
  var row=new StackPanel{Orientation=Orientation.Horizontal};
  if(id==7){
   var book=new Grid{Width=17,Height=14,VerticalAlignment=VerticalAlignment.Center};
   for(int n=0;n<2;n++){
    var leaf=new Border{Width=8,HorizontalAlignment=n==0?HorizontalAlignment.Left:HorizontalAlignment.Right,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(1)};
    leaf.SetBinding(Border.BorderBrushProperty,new System.Windows.Data.Binding("Foreground"){Source=b});book.Children.Add(leaf);
   }
   row.Children.Add(book);
  }else if(id!=5||display.Style==1)row.Children.Add(new TextBlock{Text=id==5?"1:1":icon,FontFamily=new FontFamily(id==5?"Segoe UI":"Segoe MDL2 Assets"),FontSize=15,VerticalAlignment=VerticalAlignment.Center});
  if(display.Style==2||dropdown)row.Children.Add(new TextBlock{Text=(display.Style==2?title:"")+(dropdown?" ▾":""),Margin=new Thickness(display.Style==2&&id!=5?5:0,0,0,0),VerticalAlignment=VerticalAlignment.Center});
  b.Content=row;
 }
 Action ViewEditor(StackPanel page,DisplayPrefs draft){
  var draw=new List<Action>();
  Action<string> section=title=>page.Children.Add(new TextBlock{Text=title,Margin=new Thickness(0,14,0,6),FontWeight=FontWeights.SemiBold,FontSize=16});
  Action<string,Func<bool>,Action<bool>> option=(label,read,write)=>{
   var box=new CheckBox{Content=label,Margin=new Thickness(0,4,0,5)};
   box.Click+=(s,e)=>write(box.IsChecked==true);page.Children.Add(box);draw.Add(()=>box.IsChecked=read());
  };
  Action<string,string[],Func<int>,Action<int>> select=(label,values,read,write)=>{
   var row=new DockPanel{Margin=new Thickness(0,3,0,4)};
   row.Children.Add(new Label{Content=label,Width=200});
   var box=new ComboBox{ItemsSource=values,VerticalContentAlignment=VerticalAlignment.Center};
   box.SelectionChanged+=(s,e)=>{if(box.SelectedIndex>=0)write(box.SelectedIndex);};
   row.Children.Add(box);page.Children.Add(row);draw.Add(()=>box.SelectedIndex=read());
  };
  Action<string,int,int,Func<int>,Action<int>> slide=(label,min,max,read,write)=>{
   var row=new DockPanel{Margin=new Thickness(0,5,0,5)};
   var value=new TextBlock{Width=38,TextAlignment=TextAlignment.Right};
   DockPanel.SetDock(value,Dock.Right);row.Children.Add(value);
   row.Children.Add(new TextBlock{Text=label,Width=188});
   var slider=new Slider{Minimum=min,Maximum=max,TickFrequency=1,IsSnapToTickEnabled=true};
   slider.ValueChanged+=(s,e)=>{write((int)slider.Value);value.Text=slider.Value.ToString("0");};
   row.Children.Add(slider);page.Children.Add(row);
   draw.Add(()=>{slider.Value=read();value.Text=read().ToString();});
  };
  section(Lang.T("閲覧","Viewing"));
  option(Lang.T("透明部分を市松模様で表示","Checkerboard behind transparent images"),()=>draft.Checkers,x=>draft.Checkers=x);
  option(Lang.T("手動倍率の維持時に拡大位置も保持","Keep the focus point when keeping manual zoom"),()=>draft.KeepPoint,x=>draft.KeepPoint=x);
  option(Lang.T("見開きは右から左に読む","Read spreads from right to left"),()=>draft.Rtl,x=>draft.Rtl=x);
  option(Lang.T("全画面で3秒後にポインターを隠す","Hide pointer after 3 seconds in full screen"),()=>draft.HidePointer,x=>draft.HidePointer=x);
  select(Lang.T("虫眼鏡の倍率","Magnifier"),new[]{"2×","3×","4×","5×"},()=>draft.Power-2,x=>draft.Power=x+2);
  select(Lang.T("GIF 再生速度","GIF playback speed"),speedNames,()=>draft.Speed,x=>draft.Speed=x);
  section(Lang.T("画像情報のオーバーレイ","Image information overlay"));
  select(Lang.T("表示条件","Show"),new[]{Lang.T("オフ","Off"),Lang.T("全画面のみ","Full screen only"),Lang.T("通常・全画面","All views")},()=>draft.Overlay,x=>draft.Overlay=x);
  select(Lang.T("表示位置","Position"),new[]{Lang.T("左上","Top left"),Lang.T("右上","Top right"),Lang.T("左下","Bottom left"),Lang.T("右下","Bottom right")},()=>draft.Corner,x=>draft.Corner=x);
  slide(Lang.T("文字サイズ","Font size"),10,36,()=>draft.Size,x=>draft.Size=x);
  slide(Lang.T("不透明度（%）","Opacity (%)"),20,100,()=>draft.Opacity,x=>draft.Opacity=x);
  slide(Lang.T("秒数（0 は常時表示）","Seconds (0 = always)"),0,60,()=>draft.Seconds,x=>draft.Seconds=x);
  var names=new[]{Lang.T("画像番号と総数","Image number and count"),Lang.T("ファイル名","File name"),Lang.T("解像度","Dimensions"),Lang.T("ファイルサイズ","File size"),Lang.T("表示倍率","Zoom"),Lang.T("お気に入りマーク","Favorite indicator")};
  for(int n=0;n<names.Length;n++){
   int bit=1<<n;option(names[n],()=>(draft.Fields&bit)!=0,on=>draft.Fields=on?draft.Fields|bit:draft.Fields&~bit);
  }
  section(Lang.T("ツールバー","Toolbar"));
  select(Lang.T("ボタンの表示形式","Button style"),new[]{Lang.T("文字のみ","Text only"),Lang.T("アイコンのみ","Icons only"),Lang.T("アイコンと文字","Icons and text"),Lang.T("従来の表示","Classic")},()=>draft.Style,x=>draft.Style=x);
  Action refresh=()=>{foreach(var paint in draw)paint();};refresh();return refresh;
 }
}
