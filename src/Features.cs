// SPDX-License-Identifier: GPL-3.0-only
using System.Linq;
using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using IOPath=System.IO.Path;

public partial class Viewer {
 class Animation {
  public List<BitmapSource> frames=new List<BitmapSource>();
  public List<int> delays=new List<int>();
 }
 static ConditionalWeakTable<BitmapSource,Animation> clips=new ConditionalWeakTable<BitmapSource,Animation>();
 static BitmapSource Gif(Stream stream){
  stream.Position=0;
  using(var img=System.Drawing.Image.FromStream(stream)){
   var dim=System.Drawing.Imaging.FrameDimension.Time;
   int count=img.GetFrameCount(dim);
   CheckImage(img.Width,img.Height,32);
   if(count<2||count>1000||(long)img.Width*img.Height*count>24000000)return null;
   var anim=new Animation();
   byte[] times=null;try{times=img.GetPropertyItem(0x5100).Value;}catch(ArgumentException){}
   for(int i=0;i<count;i++){
    img.SelectActiveFrame(dim,i);
    using(var bmp=new System.Drawing.Bitmap(img.Width,img.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb)){
     using(var g=System.Drawing.Graphics.FromImage(bmp))g.DrawImageUnscaled(img,0,0);
     var data=bmp.LockBits(new System.Drawing.Rectangle(0,0,img.Width,img.Height),System.Drawing.Imaging.ImageLockMode.ReadOnly,bmp.PixelFormat);
     try{
      var frame=BitmapSource.Create(img.Width,img.Height,96,96,PixelFormats.Pbgra32,null,data.Scan0,data.Stride*img.Height,data.Stride);
      frame.Freeze();anim.frames.Add(frame);
     }finally{bmp.UnlockBits(data);}
    }
    int delay=times!=null&&times.Length>=i*4+4?BitConverter.ToInt32(times,i*4):10;
    anim.delays.Add(Math.Max(2,Math.Min(60000,delay))*10);
   }
   clips.Add(anim.frames[0],anim);return anim.frames[0];
  }
 }
 DispatcherTimer play;
 bool autoHide,wheelPages,includeZip;
 Key back=Key.Left,next=Key.Right;
 static readonly Key[] keys={Key.Left,Key.Right,Key.Up,Key.Down,Key.PageUp,Key.PageDown,Key.A,Key.S,Key.J,Key.K};
 string prefs=Profile.Settings;
 string[] ReadProfile(string file){
  var data=Profile.SmallFile(file);
  if(data.Length>=34){ValidateSettings(data);ParseBindings(data[32]);}
  else if(data.Length<4||data.Length>25||File.Exists(file+".bak")||
    (data[0]!="True"&&data[0]!="False")||(data[1]!="True"&&data[1]!="False")||
    !Array.Exists(keys,k=>k.ToString()==data[2])||!Array.Exists(keys,k=>k.ToString()==data[3])||data[2]==data[3])
   throw new InvalidDataException();
  return data;
 }
 void ReadOptions(){
  int mode;
  try{if(int.TryParse(Profile.SmallFile(Local("order.txt"))[0].Trim(),out mode)&&mode>=0&&mode<orders.Length)order=mode;}catch{}
  try{
   string[] lines;
   lines=RecoverOptions();
   var l=(Key)Enum.Parse(typeof(Key),lines[2]);var r=(Key)Enum.Parse(typeof(Key),lines[3]);
   if(Array.IndexOf(keys,l)<0||Array.IndexOf(keys,r)<0||l==r)return;
   var caps=ParseZip(lines.Length>36?lines[36]:ZipDefaults);
   if(!zipLimits.SequenceEqual(caps)){zipLimits=caps;ForgetZip();}
   LoadExtra(lines);
   try{display=DisplayPrefs.Parse(lines.Length>35?lines[35]:null);}catch{display=new DisplayPrefs();}
   toolbarOrder=ReadToolbar(lines.Length>34?lines[34]:null)??ReadToolbar(null);
   int value;
   if(lines.Length>=23){
    zoomMode=Bound(lines[15],0,3,0);keepZoom=lines[16]=="True";
    if(System.Text.RegularExpressions.Regex.IsMatch(lines[17],"^#[0-9A-Fa-f]{6}$"))backdrop=lines[17];
    Topmost=lines[18]=="True";recordHistory=lines[19]=="True";
    cacheMB=Bound(lines[20],16,2048,160);thumbMB=Bound(lines[21],4,512,32);ahead=Bound(lines[22],0,12,1);
    adaptive=lines.Length<24||lines[23]=="True";
    area.Background=Paint(backdrop);
   }

   railEnabled=lines.Length<13||lines[12]!="False";
   gridEnabled=lines.Length<14||lines[13]!="False";
   if(lines.Length>14&&int.TryParse(lines[14],out value)&&value>=96&&value<=288)tileSize=value;
   resume=lines.Length<8||lines[7]!="False";
   remember=lines.Length<9||lines[8]!="False";
   if(lines.Length>9&&int.TryParse(lines[9],out value)&&value>=1&&value<=3600)seconds=value;
   repeat=lines.Length<11||lines[10]!="False";randomSlides=lines.Length>11&&lines[11]=="True";
   includeZip=lines.Length>6&&lines[6]=="True";
   depth=lines.Length>5&&int.TryParse(lines[5],out value)&&value>=-1?value:0;
   confirmDelete=lines.Length<5||lines[4]!="False";
   autoHide=lines[0]=="True";wheelPages=lines[1]=="True";back=l;next=r;
  }catch{}
 }
 static int Bound(string text,int low,int high,int fallback){
  int n;return int.TryParse(text,out n)&&n>=low&&n<=high?n:fallback;
 }
 void Options(){StopSlides();var dialog=BuildOptions();dialog.Owner=this;dialog.ShowDialog();}
 Window BuildOptions(){
  string[] names={Lang.T("一般","General"),Lang.T("表示","Display"),Lang.T("操作","Controls"),Lang.T("サムネイル","Thumbnails"),Lang.T("スライドショー","Slideshow"),Lang.T("ファイル","Files"),Lang.T("性能","Performance"),Lang.T("関連付け","File associations"),Lang.T("プライバシー","Privacy")};
  var pages=new StackPanel[names.Length];
  var resets=new Button[7];
  var nav=new ListBox{Width=184,Background=Paint(Navy),BorderThickness=new Thickness(0),Padding=new Thickness(8,16,8,8)};
  for(int n=0;n<names.Length;n++){
   var cell=new FrameworkElementFactory(typeof(Border));
   cell.SetValue(Border.CornerRadiusProperty,new CornerRadius(5));
   cell.SetValue(Border.PaddingProperty,new Thickness(14,12,6,12));
   cell.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=System.Windows.Data.RelativeSource.TemplatedParent});
   cell.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
   nav.Items.Add(new ListBoxItem{Content=names[n],Cursor=Cursors.Hand,Margin=new Thickness(0,1,0,1),Template=new ControlTemplate(typeof(ListBoxItem)){VisualTree=cell}});
   pages[n]=new StackPanel{Margin=new Thickness(26,20,26,18)};
   var title=new DockPanel{Margin=new Thickness(0,0,0,12)};
   if(n<resets.Length){
    var reset=new Button{Content=Lang.T("このカテゴリを初期化","Reset section"),Padding=new Thickness(10,4,10,4),VerticalAlignment=VerticalAlignment.Center};
    resets[n]=reset;DockPanel.SetDock(reset,Dock.Right);title.Children.Add(reset);
   }
   title.Children.Add(new TextBlock{Text=names[n],FontWeight=FontWeights.SemiBold,FontSize=21,VerticalAlignment=VerticalAlignment.Center,Foreground=Paint("#38235C")});
   pages[n].Children.Add(title);
  }
  var box=pages[1];
  var panel=new DockPanel();
  var win=new Window{Title=Lang.T("NASVIew  設定","NASVIew Settings"),Content=panel,UseLayoutRounding=true,Height=Math.Min(626,SystemParameters.WorkArea.Height-20),Width=Math.Min(754,SystemParameters.WorkArea.Width-12),Background=Paint("#F7F5FD"),ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,FontFamily=FontFamily,FontSize=15};
  var hide=new CheckBox{Content=Lang.T("ツールバーを自動的に隠す","Auto-hide the toolbar"),IsChecked=autoHide};
  var wheel=new CheckBox{Content=Lang.T("ホイールで画像を切り替える","Use the mouse wheel to change images"),IsChecked=wheelPages,Margin=new Thickness(0,14,0,0)};
  box.Children.Add(hide);box=pages[2];box.Children.Add(wheel);
  box.Children.Add(new TextBlock{Text=Lang.T("Ctrl + ホイールで常に拡大・縮小","Ctrl + wheel always zooms"),Foreground=Brushes.DimGray,Margin=new Thickness(20,4,0,6)});
  var ask=new CheckBox{Content=Lang.T("削除前に確認画面を表示する","Ask before deleting files"),IsChecked=confirmDelete,Margin=new Thickness(0,12,0,4)};
  box=pages[5];box.Children.Add(ask);
  box.Children.Add(new TextBlock{Text=Lang.T("見開きでは先に読むページが削除対象です。","In a spread, Delete affects the first page in reading order."),FontSize=13,Foreground=Brushes.DimGray,Margin=new Thickness(20,0,0,8)});
  box.Children.Add(new Label{Content=Lang.T("フォルダーを開いたときの検索範囲","When opening a folder")});
  var scope=new ComboBox{ItemsSource=new[]{Lang.T("直下のみ","This folder only"),Lang.T("指定した階層まで","Include subfolders up to a depth"),Lang.T("全階層","All subfolders")},SelectedIndex=depth<0?2:depth==0?0:1};
  box.Children.Add(scope);
  var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,8,0,4)};
  var count=new TextBox{Text=Math.Max(1,depth).ToString(),Width=60,Padding=new Thickness(4,2,4,2)};
  row.Children.Add(count);row.Children.Add(new Label{Content=Lang.T("階層まで（直下の子フォルダーが 1）","levels (1 includes immediate subfolders)"),FontSize=13});
  row.Visibility=scope.SelectedIndex==1?Visibility.Visible:Visibility.Collapsed;
  scope.SelectionChanged+=(sender,args)=>row.Visibility=scope.SelectedIndex==1?Visibility.Visible:Visibility.Collapsed;
  box.Children.Add(row);
  var archives=new CheckBox{Content=Lang.T("書庫内の画像も表示する（ZIP・CBZ・7Z・RAR・CBR）","Include archives (ZIP, CBZ, 7Z, RAR, CBR)"),IsChecked=includeZip,Margin=new Thickness(0,10,0,6)};
  box.Children.Add(archives);
  Func<string,bool,CheckBox> check=(text,state)=>{
   var cb=new CheckBox{Content=text,IsChecked=state,Margin=new Thickness(0,7,0,4)};
   box.Children.Add(cb);return cb;
  };
  box=pages[3];
  var useRail=check(Lang.T("画面下端にサムネイルバーを表示","Show the thumbnail strip at the bottom"),railEnabled);
  var useGrid=check(Lang.T("サムネイル一覧を使用","Enable thumbnail grid"),gridEnabled);
  box.Children.Add(new Label{Content=Lang.T("一覧のサムネイルサイズ（小 ～ 大）","Thumbnail size (small to large)")});
  var sizeSlider=new Slider{Minimum=96,Maximum=288,TickFrequency=24,IsSnapToTickEnabled=true,Value=tileSize};
  box.Children.Add(sizeSlider);
  box=pages[0];
  box.Children.Add(new Label{Content=Lang.T("言語 / Language","Language / 言語")});
  var language=new ComboBox{ItemsSource=new[]{Lang.T("Windows の設定","System default"),"日本語","English"},SelectedIndex=Lang.Mode,Margin=new Thickness(0,0,0,10)};
  box.Children.Add(language);
  var logging=check(Lang.T("最近開いた項目を記録する（最大 30 件）","Remember up to 30 recent items"),recordHistory);
  var history=check(Lang.T("フォルダー・書庫 ごとに続きから開く","Resume each folder or archive where I left off"),resume);
  var bounds=check(Lang.T("ウィンドウの位置とサイズを記憶","Remember window size and position"),remember);
  box.Children.Add(new Label{Content=Lang.T("並び替え（お気に入りを除く）","Sort order (except Favorites)")});
  var sortChoice=new ComboBox{ItemsSource=orders,SelectedIndex=order};box.Children.Add(sortChoice);
  var wrapOption=check(Lang.T("先頭と末尾を循環する","Wrap at both ends"),cycle);
  var monitor=check(Lang.T("フォルダーの変更を自動反映","Monitor folder changes"),watchEnabled);
  var single=check(Lang.T("既存ウィンドウで開く（次回起動から）","Reuse window (from next launch)"),reuseWindow);
  box.Children.Add(new TextBlock{Text=(Profile.Portable?Lang.T("ポータブル","Portable"):Lang.T("通常保存","Standard storage"))+"   "+System.IO.Path.GetDirectoryName(prefs),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,8)});
  var transfer=new WrapPanel{Orientation=Orientation.Horizontal};
  var export=new Button{Content=Lang.T("設定を書き出す…","Export settings…"),Padding=new Thickness(10,6,10,6)};
  var import=new Button{Content=Lang.T("設定を読み込む…","Import settings…"),Padding=export.Padding,Margin=new Thickness(10,0,0,0)};
  transfer.Children.Add(export);transfer.Children.Add(import);box.Children.Add(transfer);
  box=pages[1];
  var pin=check(Lang.T("常に最前面に表示","Always on top"),Topmost);
  box.Children.Add(new Label{Content=Lang.T("画像を開いたときの表示倍率","Default zoom")});
  var sizing=new ComboBox{ItemsSource=zoomNames,SelectedIndex=zoomMode};box.Children.Add(sizing);
  var preserve=check(Lang.T("手動で変更した倍率を次の画像でも維持","Keep manual zoom when changing images"),keepZoom);
  box.Children.Add(new Label{Content=Lang.T("背景色","Background color")});
  string color=backdrop;
  var colors=new StackPanel{Orientation=Orientation.Horizontal};box.Children.Add(colors);
  var sample=new Border{Background=Paint(color),Width=54,Height=32,Margin=new Thickness(0,0,10,0)};
  colors.Children.Add(sample);
  foreach(string swatch in new[]{"#101215","#000000","#808080","#FFFFFF","custom"}){
   string hex=swatch;
   var button=new Button{Content=hex=="custom"?Lang.T("選択…","Custom…"):"",Width=hex=="custom"?76:34,Margin=new Thickness(3),Height=30};
   if(hex!="custom")button.Background=Paint(hex);
   button.Click+=(s,e)=>{
    if(hex=="custom"){
     using(var picker=new System.Windows.Forms.ColorDialog{FullOpen=true,Color=System.Drawing.ColorTranslator.FromHtml(color)}){
      if(picker.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
      color="#"+(picker.Color.ToArgb()&0xffffff).ToString("X6");
     }
    }else color=hex;
    sample.Background=Paint(color);
   };colors.Children.Add(button);
  }
  var draftOrder=(int[])toolbarOrder.Clone();
  var draftView=display.Copy();
  var paintOptions=ViewEditor(box,draftView);
  var setToolbar=EditToolbar(box,draftOrder,draftView);
  box=pages[6];
  Func<string,int,TextBox> number=(label,val)=>{
   box.Children.Add(new Label{Content=label});
   var field=new TextBox{Text=val.ToString(),Padding=new Thickness(6,4,6,4),Margin=new Thickness(0,0,0,8)};
   box.Children.Add(field);return field;
  };
  var memory=number(Lang.T("画像キャッシュ上限（16～2048 MB）","Image cache limit (16–2048 MB)"),cacheMB);
  var thumbs=number(Lang.T("サムネイルキャッシュ上限（4～512 MB）","Thumbnail cache limit (4–512 MB)"),thumbMB);
  var prefetch=number(Lang.T("前後それぞれの先読み枚数（0～12）","Preload images in each direction (0–12)"),ahead);
  var balance=check(Lang.T("メモリが不足したら先読みとキャッシュを抑える","Reduce caching and preloading when memory is low"),adaptive);
  box.Children.Add(new TextBlock{Text=Lang.T("0 枚で先読みを停止します。表示中の画像や展開中のデータは上限に含みません。","Set to 0 to disable preloading. Cache limits exclude images on screen and data being decoded."),TextWrapping=TextWrapping.Wrap,Foreground=Brushes.DimGray,Margin=new Thickness(0,12,0,0)});
  box.Children.Add(new TextBlock{Text=Lang.T("書庫の確認上限","Archive warning thresholds"),FontWeight=FontWeights.Bold,Margin=new Thickness(0,18,0,4)});
  box.Children.Add(new TextBlock{Text=Lang.T("超えた場合は今回だけ開くか確認します。目次は64 MiBまで。展開比率は1 MiB超の画像が対象です。","Choose whether to open once above these limits. Directory ceiling 64 MiB. Ratio applies to images over 1 MiB."),TextWrapping=TextWrapping.Wrap});
  var capsFields=new[]{
   number(Lang.T("ZIP 容量","Archive size")+" (1–1048576 GiB)",zipLimits[0]),
   number(Lang.T("展開後の合計","Total unpacked")+" (1–1048576 GiB)",zipLimits[1]),
   number(Lang.T("項目数","Entries")+" (1–400000)",zipLimits[2]),
   number(Lang.T("画像1枚","Single image")+" (1–256 MiB)",zipLimits[3]),
   number(Lang.T("展開比率","Expansion ratio")+" (1–100000×)",zipLimits[4])};
  box=pages[4];
  box.Children.Add(new Label{Content=Lang.T("スライドショーの間隔（1～3600 秒）","Seconds per slide (1–3600)")});
  var interval=new TextBox{Text=seconds.ToString(),Padding=new Thickness(4)};box.Children.Add(interval);
  var loop=check(Lang.T("最後まで再生したら繰り返す","Repeat after the last slide"),repeat);
  var shuffle=check(Lang.T("ランダムに再生する","Shuffle slides"),randomSlides);
  var defaults=new Button{Content=Lang.T("Windows の既定のアプリ設定を開く","Open Windows default apps"),Margin=new Thickness(0,10,0,6),Height=32};
  defaults.Click+=(s,e)=>{
   try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:defaultapps"){UseShellExecute=true});}
   catch{MessageBox.Show(win,Lang.T("Windows の設定から「アプリ」→「既定のアプリ」を開いてください。","In Windows Settings, open Apps → Default apps."));}
  };
  PrivacyPage(pages[8],win);
  box=pages[7];
  box.Children.Add(new TextBlock{Text=Lang.T("インストーラーで登録した NASVIew を選択し、画像の拡張子ごとに既定のアプリを指定します。","After installing NASVIew, select it in Windows Settings and choose which file types it should open by default."),TextWrapping=TextWrapping.Wrap});
  box.Children.Add(defaults);
  box=pages[2];
  var codes=(string[])bindings.Clone();var buttons=(int[])mouseActions.Clone();
  var drawInputs=InputEditor(box,codes,buttons);
  var save=new Button{Content=Lang.T("設定を保存","Save settings"),Background=Paint(Accent),Foreground=Brushes.White,BorderThickness=new Thickness(0),Margin=new Thickness(24,10,24,14),Height=38,IsDefault=true};
  SettingsTheme(win,save);
  var resetAll=new Button{Content=Lang.T("全設定を初期化…","Reset all settings…"),Margin=new Thickness(9,0,0,0),Padding=new Thickness(9,5,9,5)};
  transfer.Children.Add(resetAll);
  Action<int> resetSection=section=>{
   switch(section){
    case 0: language.SelectedIndex=0;logging.IsChecked=history.IsChecked=bounds.IsChecked=monitor.IsChecked=true;
     sortChoice.SelectedIndex=0;wrapOption.IsChecked=single.IsChecked=false;break;
    case 1: hide.IsChecked=pin.IsChecked=preserve.IsChecked=false;sizing.SelectedIndex=0;color="#101215";sample.Background=Paint(color);
     var fresh=new DisplayPrefs();
     foreach(var field in typeof(DisplayPrefs).GetFields())field.SetValue(draftView,field.GetValue(fresh));
     paintOptions();setToolbar(ReadToolbar(null));break;
    case 2: wheel.IsChecked=false;Defaults().CopyTo(codes,0);new[]{1,2,0,3}.CopyTo(buttons,0);drawInputs();break;
    case 3: useRail.IsChecked=useGrid.IsChecked=true;sizeSlider.Value=168;break;
    case 4: interval.Text="5";loop.IsChecked=true;shuffle.IsChecked=false;break;
    case 5: ask.IsChecked=true;scope.SelectedIndex=0;count.Text="1";archives.IsChecked=false;break;
    case 6: memory.Text="160";thumbs.Text="32";prefetch.Text="1";balance.IsChecked=true;
     var caps=ZipDefaults.Split(',');for(int j=0;j<caps.Length;j++)capsFields[j].Text=caps[j];break;
   }
  };
  for(int j=0;j<resets.Length;j++){
   int section=j;
   resets[j].ToolTip=Lang.T("保存するまで反映されません。","Changes apply when saved.");
   resets[j].Click+=(s,e)=>resetSection(section);
  }
  Action resetEverything=()=>{for(int j=0;j<resets.Length;j++)resetSection(j);};
  resetAll.Click+=(s,e)=>{
   if(MessageBox.Show(win,Lang.T("全設定を初期値に戻しますか？ 履歴・お気に入り・画像・Windows の関連付けは変更しません。保存せずに閉じると取り消せます。","Reset all preferences? History, Favorites, images and Windows associations will stay intact. Close without saving to cancel."),"NASVIew",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   resetEverything();
  };
  DockPanel.SetDock(save,Dock.Bottom);panel.Children.Add(save);
  DockPanel.SetDock(nav,Dock.Left);panel.Children.Add(nav);
  var page=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto};panel.Children.Add(page);
  nav.SelectionChanged+=(s,e)=>{
   for(int n=0;n<pages.Length;n++){
    var option=(ListBoxItem)nav.Items[n];option.Foreground=n==nav.SelectedIndex?Paint("#FFFFFF"):Paint("#E9E6FA");
    option.Background=n==nav.SelectedIndex?Paint(Accent):Brushes.Transparent;
    option.FontWeight=n==nav.SelectedIndex?FontWeights.Bold:FontWeights.Normal;
   }
   if(nav.SelectedIndex>=0)page.Content=pages[nav.SelectedIndex];page.ScrollToHome();
  };
  nav.SelectedIndex=toolbarFocus?1:0;if(toolbarFocus)win.Loaded+=(s,e)=>page.ScrollToEnd();
  Func<string[]> pack=()=>{
   int limit=scope.SelectedIndex==2?-1:scope.SelectedIndex==0?0:Bound(count.Text,1,int.MaxValue,-2);
   int delay=Bound(interval.Text,1,3600,-2);
   return new[]{hide.IsChecked.ToString(),wheel.IsChecked.ToString(),"Left","Right",ask.IsChecked.ToString(),limit.ToString(),archives.IsChecked.ToString(),history.IsChecked.ToString(),bounds.IsChecked.ToString(),delay.ToString(),loop.IsChecked.ToString(),shuffle.IsChecked.ToString(),useRail.IsChecked.ToString(),useGrid.IsChecked.ToString(),((int)sizeSlider.Value).ToString(),sizing.SelectedIndex.ToString(),preserve.IsChecked.ToString(),color,pin.IsChecked.ToString(),logging.IsChecked.ToString(),memory.Text,thumbs.Text,prefetch.Text,balance.IsChecked.ToString(),Lang.Code(language.SelectedIndex),wrapOption.IsChecked.ToString(),monitor.IsChecked.ToString(),single.IsChecked.ToString(),buttons[0].ToString(),buttons[1].ToString(),buttons[2].ToString(),buttons[3].ToString(),string.Join(";",codes),sortChoice.SelectedIndex.ToString(),string.Join(",",draftOrder),draftView.ToString(),string.Join(",",capsFields.Select(x=>x.Text))};
  };
  export.Click+=(s,e)=>{
   var dlg=new Microsoft.Win32.SaveFileDialog{Filter="NASVIew (*.nagi)|*.nagi",FileName="NASVIew.nagi",AddExtension=true,OverwritePrompt=true};
   if(dlg.ShowDialog(win)!=true)return;
   try{if(!dlg.FileName.EndsWith(".nagi",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();ExportTo(dlg.FileName,pack());}
   catch{MessageBox.Show(win,Lang.T("設定値と保存先を確認してください。","Check the settings and destination."));}
  };
  import.Click+=(s,e)=>{
   var dlg=new Microsoft.Win32.OpenFileDialog{Filter="NASVIew (*.nagi)|*.nagi"};
   if(dlg.ShowDialog(win)!=true)return;
   try{
    var a=ImportFrom(dlg.FileName);
    hide.IsChecked=a[0]=="True";wheel.IsChecked=a[1]=="True";ask.IsChecked=a[4]=="True";
    scope.SelectedIndex=a[5]=="-1"?2:a[5]=="0"?0:1;count.Text=scope.SelectedIndex==1?a[5]:"1";
    archives.IsChecked=a[6]=="True";history.IsChecked=a[7]=="True";bounds.IsChecked=a[8]=="True";interval.Text=a[9];
    loop.IsChecked=a[10]=="True";shuffle.IsChecked=a[11]=="True";useRail.IsChecked=a[12]=="True";useGrid.IsChecked=a[13]=="True";
    sizeSlider.Value=int.Parse(a[14]);sizing.SelectedIndex=int.Parse(a[15]);preserve.IsChecked=a[16]=="True";
    color=a[17];sample.Background=Paint(color);pin.IsChecked=a[18]=="True";logging.IsChecked=a[19]=="True";
    memory.Text=a[20];thumbs.Text=a[21];prefetch.Text=a[22];balance.IsChecked=a[23]=="True";
    language.SelectedIndex=a[24]=="ja"?1:a[24]=="en"?2:0;
    wrapOption.IsChecked=a[25]=="True";monitor.IsChecked=a[26]=="True";single.IsChecked=a[27]=="True";
    for(int j=0;j<4;j++)buttons[j]=int.Parse(a[28+j]);
    ParseBindings(a[32]).CopyTo(codes,0);drawInputs();sortChoice.SelectedIndex=int.Parse(a[33]);var imported=DisplayPrefs.Parse(a.Length>35?a[35]:null);
    foreach(var field in typeof(DisplayPrefs).GetFields())field.SetValue(draftView,field.GetValue(imported));
    var importedLimits=ParseZip(a.Length>36?a[36]:ZipDefaults);
    for(int j=0;j<5;j++)capsFields[j].Text=importedLimits[j].ToString();
    paintOptions();setToolbar(ReadToolbar(a.Length>34?a[34]:null));
    MessageBox.Show(win,Lang.T("読み込みました。削除確認とキー設定を確認して保存してください。","Loaded. Review deletion prompts and shortcuts before saving."));
   }catch{MessageBox.Show(win,Lang.T("設定ファイルを読み込めません。","Invalid settings file."));}
  };
  save.Click+=(s,e)=>{
   if(capsFields.Where((x,j)=>Bound(x.Text,1,ZipMax[j],-1)<0).Any()||Bound(memory.Text,16,2048,-1)<0||Bound(thumbs.Text,4,512,-1)<0||Bound(prefetch.Text,0,12,-1)<0){
    nav.SelectedIndex=6;MessageBox.Show(win,Lang.T("性能の各項目に範囲内の整数を入力してください。","Enter a whole number within the range shown for each performance setting."));return;
   }
   int delay;
   if(!int.TryParse(interval.Text,out delay)||delay<1||delay>3600){MessageBox.Show(win,Lang.T("間隔は 1～3600 秒で指定してください。","Enter a slide interval between 1 and 3600 seconds."));return;}
   int priorOrder=order;
   int limit=scope.SelectedIndex==2?-1:0;
   if(scope.SelectedIndex==1&&(!int.TryParse(count.Text,out limit)||limit<1)){
    MessageBox.Show(win,Lang.T("階層数は 1 以上の整数で指定してください。","Enter a folder depth of at least 1."));count.Focus();return;
   }
   var oldCaps=zipLimits;int oldDepth=depth;bool oldZip=includeZip;
   if(draftView.Overlay!=0&&draftView.Fields==0){nav.SelectedIndex=1;MessageBox.Show(win,Lang.T("オーバーレイの表示項目を選択してください。","Select at least one overlay field."));return;}
   try{
    Directory.CreateDirectory(IOPath.GetDirectoryName(prefs));
    var values=pack();ValidateSettings(values);AtomicText(prefs,values);
    AtomicText(prefs+".bak",values);
    AtomicText(Local("order.txt"),new[]{sortChoice.SelectedIndex.ToString()});
    bool switchLanguage=Lang.Set(language.SelectedIndex);
    ReadOptions();ApplyToolbar();Watch();previewAlbum=null;SyncThumbs();RefreshHints();RefreshStars();ApplyView();win.Close();
    if(switchLanguage&&IsVisible){
     bool rescan=(oldDepth!=depth||oldZip!=includeZip)&&folderSource!=null||oldCaps!=zipLimits;
     Dispatcher.BeginInvoke(new Action(()=>RebuildLanguage(rescan,order!=priorOrder)));
     return;
    }
    if(oldCaps!=zipLimits&&album!=null&&album.zip!=null){keepImage=album.files[index];Open(album.zip);return;}
    if(Ready)ChangeZoom(zoomMode);
    var current=album;
    if(current!=null)worker=worker.ContinueWith(t=>current.Trim(Budget(),ahead),System.Threading.Tasks.TaskScheduler.Default);
    if((oldDepth!=depth||oldZip!=includeZip||oldCaps!=zipLimits)&&folderSource!=null&&Directory.Exists(folderSource)){
     if(album!=null)keepImage=album.files[index];
     Open(folderSource);
    }else if(order!=priorOrder&&!InFavorites)ChangeSort(order);
   }catch{MessageBox.Show(win,Lang.T("設定を保存できませんでした。","Could not save settings."));}
  };
  return win;
 }
 void RefreshHints(){
  if(album==null)status.Text=Hint(0)+" / "+Hint(1)+Lang.T("  画像の切り替え      Ctrl + ホイール  拡大・縮小      "+Hint(14)+"  全画面","  Navigate      Ctrl + wheel  Zoom      "+Hint(14)+"  Full screen");
  if(!full)bar.Visibility=Visibility.Visible;
  UpdateInputHints();
 }
 void SetupControls(){
  RefreshHints();
  Add(bar,Lang.T("設定","Settings"),Lang.T("設定  Ctrl + ,","Settings  Ctrl + ,"),Options);
  var menu=new ContextMenu{FontFamily=FontFamily};
  Action<string,Action> item=(label,action)=>{
   var m=new MenuItem{Header=label};m.Click+=(s,e)=>action();menu.Items.Add(m);
  };
  item(Lang.T("開く…","Open…"),Choose);item(Lang.T("フォルダーを開く…","Open folder…"),ChooseFolder);item(Lang.T("前の画像","Previous image"),()=>Move(-1));item(Lang.T("次の画像","Next image"),()=>Move(1));
  menu.Items.Add(new Separator());item(Lang.T("等倍","Actual size"),Actual);item(Lang.T("画面に合わせる","Fit image"),Fit);item(Lang.T("見開き","Two-page view"),Pair);item(Lang.T("全画面","Full screen"),Full);
  menu.Items.Add(new Separator());item(Lang.T("設定…","Settings…"),Options);
  SetupStars(menu);ConfigureViewer(menu);
  var del=new MenuItem{InputGestureText="Delete"};
  del.Click+=(s,e)=>DeleteCurrent();
  menu.Items.Add(del);
  menu.Opened+=(s,e)=>{
   del.IsEnabled=CanDelete();
   del.Header=InFavorites?Lang.T("お気に入りでは削除不可","Cannot delete in Favorites"):album!=null&&album.Archived(index)?Lang.T("書庫内は削除不可","Cannot delete inside archives"):pair&&right.Source!=null?(RightFirst?Lang.T("右の画像をごみ箱へ","Move right image to Recycle Bin"):Lang.T("左の画像をごみ箱へ","Move left image to Recycle Bin")):Lang.T("ごみ箱へ移動","Move to Recycle Bin");
  };
  area.ContextMenu=menu;
  MouseMove+=(s,e)=>{
   if(!autoHide||full||album==null||area.IsMouseCaptured)return;
   double y=e.GetPosition(this).Y;
   if(y<12)bar.Visibility=Visibility.Visible;
   else if(y>70)bar.Visibility=Visibility.Collapsed;
  };
  Closed+=(s,e)=>{++version;++privacyEpoch;StopClip();};
 }
}