// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

public partial class Viewer {
 class BindingEntry {public string Title,Default;public Action Invoke;public bool Repeat;}
 readonly List<BindingEntry> shortcuts=new List<BindingEntry>();
 string[] bindings;
 int[] mouseActions={1,2,0,3};
 static string Stroke(KeyEventArgs e){
  Key k=e.Key==Key.System?e.SystemKey:e.Key;
  if(k==Key.None||k==Key.ImeProcessed||k==Key.LeftShift||k==Key.RightShift||k==Key.LeftCtrl||k==Key.RightCtrl||k==Key.LeftAlt||k==Key.RightAlt||k==Key.LWin||k==Key.RWin)return "";
  var mods=Keyboard.Modifiers;
  return ((mods&ModifierKeys.Control)!=0?"Ctrl+":"")+((mods&ModifierKeys.Alt)!=0?"Alt+":"")+((mods&ModifierKeys.Shift)!=0?"Shift+":"")+k;
 }
 string[] Defaults(){return shortcuts.Select(x=>x.Default).ToArray();}
 string[] ParseBindings(string raw){
  var a=raw.Split(';');
  if(a.Length==48){
   var extended=Defaults();
   Array.Copy(a,extended,48);
   for(int j=48;j<extended.Length;j++)if(a.Contains(extended[j]))extended[j]="";
   a=extended;
  }
  if(a.Length!=shortcuts.Count||a.Where(x=>x!="").Distinct().Count()!=a.Count(x=>x!=""))throw new InvalidDataException();
  foreach(var code in a){
   if(code.Length==0)continue;
   string key=code.Split('+').Last();
   if(!Enum.IsDefined(typeof(Key),key)||!System.Text.RegularExpressions.Regex.IsMatch(code,@"^(Ctrl\+)?(Alt\+)?(Shift\+)?[a-zA-Z0-9]+$")||code=="Alt+F4"||code=="Escape")throw new InvalidDataException();
  }
  return a;
 }
 void MouseCommand(int id){
  switch(id){
   case 1:Move(-1);break;case 2:Move(1);break;case 3:Full();break;
   case 4:ToggleStar();break;case 5:ToggleOverview();break;case 6:Actual();break;
   case 7:Neighbor(-1);break;case 8:Neighbor(1);break;
  }
 }
 void RegisterInputs(){
  Action<string,string,string,Action> add=(jp,en,key,fn)=>shortcuts.Add(new BindingEntry{Title=Lang.T(jp,en),Default=key,Invoke=fn});
  add("前の画像","Previous image","Left",()=>Move(-1));
  add("次の画像","Next image","Right",()=>Move(1));
  add("次の画像（予備）","Next image (alternate)","Space",()=>Move(1));
  add("先頭","First","Home",()=>Endpoint(false));
  add("末尾","Last","End",()=>Endpoint(true));
  add("ファイル名検索","Find by name","Ctrl+K",FindImage);
  add("画像番号へ移動","Go to number","Ctrl+G",JumpNumber);
  add("前のフォルダー・書庫","Previous folder or archive","Ctrl+Left",()=>Neighbor(-1));
  add("次のフォルダー・書庫","Next folder or archive","Ctrl+Right",()=>Neighbor(1));
  add("絞り込み解除","Clear filter","Ctrl+Shift+F",ClearFilter);
  add("グループ管理","Favorite groups","Ctrl+Shift+B",GroupDialog);
  add("開く","Open","Ctrl+O",Choose);
  add("フォルダーを開く","Open folder","Ctrl+F",ChooseFolder);
  add("設定","Settings","Ctrl+OemComma",Options);
  add("全画面","Full screen","F11",Full);
  add("スライドショー","Slideshow","F5",ToggleSlides);
  add("一覧","Grid","Tab",ToggleOverview);
  add("お気に入り登録・解除","Toggle favorite","F",ToggleStar);
  add("お気に入り閲覧","Browse favorites","Ctrl+B",ToggleCollection);
  add("見開き","Two-page view","D",Pair);
  add("等倍","Actual size","D1",Actual);
  add("フィット","Fit","D0",Fit);
  add("拡大","Zoom in","OemPlus",()=>Scale(zoom*1.25,Center()));
  add("縮小","Zoom out","OemMinus",()=>Scale(zoom/1.25,Center()));
  add("右回転","Rotate right","R",()=>TransformPage(1));
  add("左回転","Rotate left","Shift+R",()=>TransformPage(-1));
  add("画像情報","Image information","I",Info);
  add("ファイルの場所","Show in Explorer","Ctrl+E",Reveal);
  add("画像コピー","Copy image","Ctrl+C",CopyPicture);
  add("最前面","Always on top","Ctrl+T",()=>Topmost=!Topmost);
  add("名前変更","Rename","F2",()=>FileAction(0));
  add("ごみ箱へ","Recycle","Delete",DeleteCurrent);
  add("プライベート","Private mode","Ctrl+Shift+P",TogglePrivate);
  add("バージョン情報","About","F1",About);
  add("左右反転","Flip horizontally","",()=>TransformPage(2));
  add("上下反転","Flip vertically","",()=>TransformPage(3));
  add("向きを戻す","Reset orientation","",()=>TransformPage(0));
  add("幅に合わせる","Fit width","",()=>ChangeZoom(1));
  add("高さに合わせる","Fit height","",()=>ChangeZoom(2));
  add("ファイルコピー","Copy file","",()=>FileAction(1));
  add("ファイル移動","Move file","",()=>FileAction(2));
  add("再読み込み","Refresh","Ctrl+R",RefreshFolder);
  add("循環表示","Wrap navigation","",()=>{cycle=!cycle;UpdateHints();status.Text=cycle?Lang.T("循環表示オン","Wrap navigation on"):Lang.T("循環表示オフ","Wrap navigation off");});
  for(int j=0;j<orders.Length;j++){int mode=j;add("並び替え "+orders[j],"Sort "+orders[j],"",()=>ChangeSort(mode));}
  add("画像情報の表示","Image overlay","O",ToggleHud);
  add("虫眼鏡","Magnifier","M",ToggleLens);
  add("市松模様","Checkerboard","Ctrl+Shift+T",()=>{display.Checkers=!display.Checkers;SetBackground();});
  add("右開き","Right-to-left spread","Ctrl+D",FlipReading);
  add("キー操作一覧","Keyboard shortcuts","Ctrl+H",HelpKeys);
  add("アニメーション 一時停止・再開","Pause / resume animation","P",PauseGif);
  add("アニメーション 前のコマ","Previous animation frame","OemComma",()=>StepGif(-1));
  add("アニメーション 次のコマ","Next animation frame","OemPeriod",()=>StepGif(1));
  add("アニメーション 速度を下げる","Slower animation","Ctrl+Down",()=>SetSpeed(display.Speed-1));
  add("アニメーション 速度を上げる","Faster animation","Ctrl+Up",()=>SetSpeed(display.Speed+1));
  foreach(int j in new[]{0,1,2,22,23,54,55})shortcuts[j].Repeat=true;
  bindings=Defaults();
 }
 string Hint(int id){return bindings[id].Replace("OemComma",",").Replace("OemPeriod",".").Replace("OemPlus","+").Replace("OemMinus","-").Replace("D0","0").Replace("D1","1");}
 void LoadExtra(string[] data){
  if(data.Length<33){
   bindings=Defaults();bindings[0]=back.ToString();bindings[1]=next.ToString();
   for(int i=2;i<bindings.Length;i++)if(bindings[i]==bindings[0]||bindings[i]==bindings[1])bindings[i]="";
   return;
  }
  cycle=data[25]=="True";watchEnabled=data[26]!="False";reuseWindow=data[27]=="True";
  for(int i=0;i<4;i++)mouseActions[i]=Bound(data[28+i],0,8,mouseActions[i]);
  try{bindings=ParseBindings(data[32]);}catch{bindings=Defaults();}
 }
 void UpdateInputHints(){
  var buttons=toolbarButtons??bar.Children.Cast<Button>().ToArray();
  int[] map={11,0,1,23,22,20,21,19,14,13,17,18,15,16};
  for(int n=0;n<map.Length&&n<buttons.Length;n++){
   int id=map[n];if(id==17||id==18)continue;
   buttons[n].ToolTip=shortcuts[id].Title+"  "+Hint(id);
  }
  if(buttons.Length>16){buttons[15].ToolTip=shortcuts[25].Title+"  "+Hint(25);buttons[16].ToolTip=shortcuts[24].Title+"  "+Hint(24);}
  if(welcome.Children.Count>=5){
   ((Button)welcome.Children[3]).Content=Lang.T("画像・書庫を開く","Open image or archive")+"    "+Hint(11);
   ((Button)welcome.Children[4]).Content=Lang.T("フォルダーを開く","Open folder")+"    "+Hint(12);
  }
  if(buttons.Length>0){
   var open=buttons[0].ContextMenu;
   ((MenuItem)open.Items[0]).InputGestureText=Hint(11);
   ((MenuItem)open.Items[1]).InputGestureText=Hint(12);
  }
  if(privacyBadge!=null)privacyBadge.ToolTip=shortcuts[32].Title+"  "+Hint(32);
  foreach(var m in gestureItems)m.Key.InputGestureText=Hint(m.Value);
 }
 Dictionary<MenuItem,int> gestureItems=new Dictionary<MenuItem,int>();
 void RememberMenus(ItemsControl menu){
  foreach(var item in menu.Items.OfType<MenuItem>()){
   int id=shortcuts.FindIndex(s=>s.Default!=""&&s.Default==item.InputGestureText);
   if(id>=0)gestureItems[item]=id;
   RememberMenus(item);
  }
 }
 void SetupNavigation(){
  RememberMenus(area.ContextMenu);
  debounce.Tick+=(s,e)=>RefreshFolder();Closed+=(s,e)=>Unwatch();
  var nav=new MenuItem{Header=Lang.T("移動・検索","Navigate and find")};
  area.ContextMenu.Items.Insert(0,nav);
  foreach(int n in new[]{5,6,9,3,4,7,8,41,42}){
   int id=n;var item=Command(nav,shortcuts[id].Title,Hint(id),shortcuts[id].Invoke);
   nav.SubmenuOpened+=(s,e)=>{item.InputGestureText=Hint(id);if(id==42)item.IsChecked=cycle;};
  }
  var group=Command(area.ContextMenu,shortcuts[10].Title,Hint(10),GroupDialog);
  area.ContextMenu.Opened+=(s,e)=>{group.IsEnabled=!privateMode;group.InputGestureText=Hint(10);};
  var more=new ContextMenu{FontFamily=FontFamily,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
  var launcher=Add(bar,Lang.T("移動 ▾","Go ▾"),Lang.T("検索・移動・グループ","Find, navigate and group"),()=>more.IsOpen=true);
  more.PlacementTarget=launcher;
  foreach(int n in new[]{5,6,9,3,4,7,8,10,41,42}){
   int id=n;var item=Command(more,shortcuts[id].Title,Hint(id),shortcuts[id].Invoke);
   more.Opened+=(s,e)=>{item.InputGestureText=Hint(id);item.IsEnabled=id==10?!privateMode:album!=null||id==42;if(id==42)item.IsChecked=cycle;};
  }
  UpdateInputHints();
  area.MouseDown+=(s,e)=>{
   if(ShowingThumbs)return;
   int k=e.ChangedButton==MouseButton.XButton1?0:e.ChangedButton==MouseButton.XButton2?1:e.ChangedButton==MouseButton.Middle?2:-1;
   if(k>=0){e.Handled=true;MouseCommand(mouseActions[k]);}
  };
  PreviewKeyUp+=(s,e)=>{
   if(settle!=null&&settle.IsEnabled&&version==queuedToken&&album!=null){
    settle.Stop();ShowPage();
   }
  };
  PreviewKeyDown+=(s,e)=>{
   if(treePanel!=null&&treePanel.IsKeyboardFocusWithin)return;
   if(e.Key==Key.Escape){
    if(CancelVisible()){e.Handled=true;CancelLoad();return;}
    if(magnifier){ToggleLens();e.Handled=true;return;}
    if(ShowingThumbs)HideThumbs();else if(sliding)StopSlides();else if(full)Full();else if(unfiltered!=null)ClearFilter();else if(InFavorites)LeaveCollection();
    e.Handled=true;return;
   }
   string stroke=Stroke(e);if(stroke=="")return;
   int i=Array.IndexOf(bindings,stroke);
   if(i<0){if(!e.IsRepeat&&EaseKey(stroke))e.Handled=true;return;}
   e.Handled=true;if(!e.IsRepeat||shortcuts[i].Repeat)shortcuts[i].Invoke();
  };
 }
 Action InputEditor(StackPanel box,string[] codes,int[] buttons){
  var options=new[]{Lang.T("なし","None"),Lang.T("前へ","Previous"),Lang.T("次へ","Next"),Lang.T("全画面","Full screen"),Lang.T("お気に入り","Favorite"),Lang.T("一覧","Grid"),"100%",Lang.T("前のフォルダー","Previous folder"),Lang.T("次のフォルダー","Next folder")};
  var labels=new[]{Lang.T("戻るボタン","Back button"),Lang.T("進むボタン","Forward button"),Lang.T("中央ボタン","Middle button"),Lang.T("ダブルクリック","Double-click")};
  var selects=new List<ComboBox>();
  for(int j=0;j<4;j++){
   int k=j;var row=new DockPanel{Margin=new Thickness(0,4,0,4)};
   row.Children.Add(new Label{Content=labels[j],Width=205});
   var combo=new ComboBox{ItemsSource=options,SelectedIndex=buttons[k]};
   combo.SelectionChanged+=(s,e)=>buttons[k]=combo.SelectedIndex;row.Children.Add(combo);box.Children.Add(row);selects.Add(combo);
  }
  var reset=new Button{Content=Lang.T("キーとボタンを初期化","Reset keys and buttons"),Height=30,Margin=new Thickness(0,10,0,8)};
  box.Children.Add(reset);
  box.Children.Add(new TextBlock{Text=Lang.T("右の欄を選びキーを押します。Backspace で解除。Esc は固定です。","Select a field and press a shortcut. Backspace clears it. Esc is reserved."),TextWrapping=TextWrapping.Wrap});
  var fields=new List<TextBox>();
  for(int n=0;n<codes.Length;n++){
   int i=n;var row=new DockPanel{Margin=new Thickness(0,3,0,3)};
   var tb=new TextBox{IsReadOnly=true,Padding=new Thickness(5),Width=159,Text=codes[i]};
   fields.Add(tb);DockPanel.SetDock(tb,Dock.Right);row.Children.Add(tb);
   row.Children.Add(new TextBlock{Text=shortcuts[i].Title,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis});
   tb.PreviewKeyDown+=(s,e)=>{
    string code=Stroke(e);
    if(code=="Alt+F4"||code=="Escape")return;
    e.Handled=true;if(code=="")return;
    if(code=="Back")code="";
    int duplicate=Array.IndexOf(codes,code);
    if(code!=""&&duplicate>=0&&duplicate!=i){
     if(MessageBox.Show(Window.GetWindow(box),shortcuts[duplicate].Title+Lang.T(" の割り当てを外しますか？"," is already assigned. Replace it?"),code,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
     codes[duplicate]=fields[duplicate].Text="";
    }
    codes[i]=tb.Text=code;
   };
   box.Children.Add(row);
  }
  Action draw=()=>{for(int i=0;i<fields.Count;i++)fields[i].Text=codes[i];for(int i=0;i<4;i++)selects[i].SelectedIndex=buttons[i];};
  reset.Click+=(s,e)=>{Defaults().CopyTo(codes,0);new[]{1,2,0,3}.CopyTo(buttons,0);draw();};
  return draw;
 }
}

