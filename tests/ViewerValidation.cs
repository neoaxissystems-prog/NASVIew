// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Windows.Threading;
using System.Threading;
using System.Reflection;
using System.Windows.Controls;
class Check{
[STAThread] static void Main(string[] paths){
var safety=typeof(Viewer).Assembly.GetType("NativeSafety");
if(!(bool)safety.GetMethod("Initialize").Invoke(null,null))throw new Exception("dll");
var lang=typeof(Viewer).Assembly.GetType("Lang");
var setLanguage=lang.GetMethod("Set");
setLanguage.Invoke(null,new object[]{2});
var asm=typeof(Viewer).Assembly;
if(!System.IO.File.Exists(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"NASVIew.portable")))throw new Exception("Test in a fresh isolated portable folder.");
var profile=asm.GetType("Profile");var fstatic=BindingFlags.NonPublic|BindingFlags.Static;
var forward=asm.GetType("SingleWindow").GetMethod("Forward",fstatic);
if(paths.Length>0){
 bool ok=(bool)forward.Invoke(null,new object[]{paths[0]});
 Environment.ExitCode=ok?0:1;return;
}
var app=new System.Windows.Application();
var v=new Viewer{ShowInTaskbar=false,ShowActivated=false,Opacity=0};
SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
var f=BindingFlags.NonPublic|BindingFlags.Instance;
Action<string,object[]> call=(n,a)=>typeof(Viewer).GetMethod(n,f).Invoke(v,a);
Func<string,bool> loaded=n=>((Image)typeof(Viewer).GetField(n,f).GetValue(v)).Source!=null;
Action<string> wait=n=>{
for(int i=0;i<300;i++){
var frame=new DispatcherFrame();
v.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>frame.Continue=false));
Dispatcher.PushFrame(frame);
if((int)typeof(Viewer).GetField("version",f).GetValue(v)==(int)typeof(Viewer).GetField("displayed",f).GetValue(v)&&v.Title.Contains(n)&&loaded("left")&&(n!="pair" )){Console.WriteLine(v.Title);return;}
if(n=="pair"&&loaded("right"))return;
Thread.Sleep(10);
}
throw new Exception(n+" "+v.Title);
};
try{

string dir=System.IO.Directory.CreateDirectory(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-profile")).FullName;
Action<string,object> set=(name,val)=>typeof(Viewer).GetField(name,f).SetValue(v,val);
Func<string,object> get=name=>typeof(Viewer).GetField(name,f).GetValue(v);
if(v.Title!="NASVIew"||v.Icon==null)throw new Exception("title");Console.WriteLine("Brand PASS");set("prefs",dir+"/settings.txt");
set("order",0);set("resume",true);set("remember",true);
set("seconds",1);set("repeat",false);set("randomSlides",false);

var area=(Grid)get("area");
area.Measure(new System.Windows.Size(1000,720));area.Arrange(new System.Windows.Rect(0,0,1000,720));
set("recordHistory",true);set("adaptive",false);


Action<bool,string> assert=(ok,n)=>{if(!ok)throw new Exception(n);Console.WriteLine("PASS "+n);};
Func<string> diagnostic=()=> (string)typeof(Viewer).GetMethod("DiagnosticText",f).Invoke(v,null);
string failure=dir+"/last-failure.txt";
Action fault=()=>call("RecordFailure",new object[]{new System.IO.IOException("PRIVATE_PATH secret.jpg")});
assert(!diagnostic().Contains("Last failure")&&!System.IO.File.Exists(failure),"no report created on read");
set("privateMode",true);fault();
assert(!System.IO.File.Exists(failure),"private mode no crash record");
set("privateMode",false);fault();fault();
assert(System.IO.File.ReadAllLines(failure).Length==1&&diagnostic().Contains("Last failure")&&!diagnostic().Contains("secret")&&!diagnostic().Contains(dir),"one redacted record");
set("privateMode",true);assert(!diagnostic().Contains("Last failure"),"private mode hides earlier failure");
set("privateMode",false);
foreach(string invalid in new[]{"secret.jpg","0.37.0 0x80004005\nPRIVATE_PATH",new string('9',70000)}){
 System.IO.File.WriteAllText(failure,invalid);
 assert(!diagnostic().Contains("Last failure"),"reject untrusted report");
}
assert(get("tray")==null,"lazy thumbnail tray");
call("EnsureTray",null);
var tray=get("tray");call("EnsureTray",null);
assert(tray!=null&&ReferenceEquals(tray,get("tray")),"single tray");
var fifo=(System.Collections.Generic.Queue<int>)get("fifo");
var previews=(System.Collections.IDictionary)get("previews");
for(int i=0;i<96;i++){
 var bitmap=System.Windows.Media.Imaging.BitmapSource.Create(256,256,96,96,System.Windows.Media.PixelFormats.Bgra32,null,new byte[262144],1024);
 previews.Add(i,bitmap);fifo.Enqueue(i);
}
set("previewBytes",24L<<20);call("TrimHiddenPreviews",null);
assert(previews.Count==96,"manual thumbnail budget");
set("adaptive",true);call("TrimHiddenPreviews",null);
assert(previews.Count<=16&&fifo.Count==previews.Count&&(long)get("previewBytes")<=4194304,"hidden thumbnails 24 to <=4 MiB");
set("adaptive",false);previews.Clear();fifo.Clear();set("previewBytes",0L);
var fs=BindingFlags.Static|BindingFlags.NonPublic;
var bound=typeof(Viewer).GetMethod("Constrain",fs);
foreach(double dpi in new[]{1,1.25,1.5,2}){
 foreach(var screen in new[]{new System.Windows.Rect(-1920,0,1920,1040),new System.Windows.Rect(1920,-300,2560,1440),new System.Windows.Rect(0,0,1366,728)}){
 var actual=(System.Windows.Rect)bound.Invoke(null,new object[]{new System.Windows.Rect(4000,-2200,2000,1520),screen,640*dpi,320*dpi});
 if(!screen.Contains(actual)||actual.Width<640*dpi||actual.Height<320*dpi)throw new Exception("bounds");
 }}
assert(true,"12 display bounds");
var wheelSteps=typeof(Viewer).GetMethod("WheelSteps",fs);
object[] wheel={0,30};
for(int i=0;i<4;i++)if((int)wheelSteps.Invoke(null,wheel)!=(i==3?1:0))throw new Exception("wheel");
wheel[1]=-240;assert((int)wheelSteps.Invoke(null,wheel)==-2,"wheel accumulator");
set("cacheMB",222);set("seconds",27);set("recordHistory",false);set("tileSize",240);set("includeZip",true);set("wheelPages",true);set("zoomMode",3);
Func<System.Windows.Window> build=()=>(System.Windows.Window)typeof(Viewer).GetMethod("BuildOptions",f).Invoke(v,null);
var win=build();
Action<int> reset=i=>{
var panel=(DockPanel)win.Content;((ListBox)panel.Children[1]).SelectedIndex=i;
var page=(StackPanel)((ScrollViewer)panel.Children[2]).Content;
((Button)((DockPanel)page.Children[0]).Children[0]).RaiseEvent(new System.Windows.RoutedEventArgs(Button.ClickEvent));};
reset(6);win.Close();
assert((int)get("cacheMB")==222&&!System.IO.File.Exists(dir+"/settings.txt"),"cancel reset");
win=build();reset(6);
((Button)((DockPanel)win.Content).Children[0]).RaiseEvent(new System.Windows.RoutedEventArgs(Button.ClickEvent));
assert((int)get("cacheMB")==160&&(int)get("seconds")==27&&!(bool)get("recordHistory"),"one section only");
System.IO.File.WriteAllText(dir+"/favorites.txt","");System.IO.File.WriteAllText(dir+"/recent.txt","keep");
win=build();
for(int i=0;i<7;i++)reset(i);
((Button)((DockPanel)win.Content).Children[0]).RaiseEvent(new System.Windows.RoutedEventArgs(Button.ClickEvent));
var cfg=System.IO.File.ReadAllLines(dir+"/settings.txt");
assert(cfg.Length==37&&cfg[24]=="system"&&cfg[20]=="160"&&cfg[14]=="168"&&cfg[9]=="5"&&cfg[19]=="True"&&cfg[6]=="False"&&cfg[1]=="False"&&cfg[15]=="0"&&cfg[36]=="32,64,200000,128,500","7 section defaults");
assert(System.IO.File.ReadAllText(dir+"/recent.txt")=="keep"&&System.IO.File.Exists(dir+"/favorites.txt"),"history and favorites kept");
var tooLarge=dir+"/large.nagi";
System.IO.File.WriteAllText(tooLarge,new string('x',65537));
try{call("ImportFrom",new object[]{tooLarge});throw new Exception("oversized settings");}
catch(TargetInvocationException e){assert(e.InnerException is System.IO.InvalidDataException,"oversized import blocked");}
foreach(var ex in new Exception[]{new System.IO.FileNotFoundException(),new System.IO.IOException(),new UnauthorizedAccessException(),new OutOfMemoryException(),new NotSupportedException()}){
 if(string.IsNullOrEmpty((string)typeof(Viewer).GetMethod("ReadFailure",fs).Invoke(null,new object[]{ex})))throw new Exception("error message");
}
assert(true,"5 error paths");
call("ClearData",null);fault();
assert(!System.IO.File.Exists(failure)&&System.IO.File.Exists(tooLarge),"clear removes diagnostics only with owned data");
if(paths.Length==0&&Environment.GetEnvironmentVariable("SHOW24")=="1"){
 v.Show();v.UpdateLayout();
 System.Windows.EventManager.RegisterClassHandler(typeof(System.Windows.Window),System.Windows.FrameworkElement.LoadedEvent,
  new System.Windows.RoutedEventHandler((s,e)=>{var w=(System.Windows.Window)s;w.Opacity=0;w.ShowInTaskbar=false;}));
 foreach(int language in new[]{1,2}){
  setLanguage.Invoke(null,new object[]{language});
  bool verified=false;
  v.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{
   var about=v.OwnedWindows[0];
   var menu=(StackPanel)((ScrollViewer)about.Content).Content;
   foreach(var child in menu.Children){
    var button=child as Button;
    if(button==null||!button.Content.ToString().Contains(language==1?"診断情報":"Diagnostics"))continue;
    v.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{
     var dialog=about.OwnedWindows[0];
     var panel=(StackPanel)((ScrollViewer)dialog.Content).Content;
     var box=(TextBox)panel.Children[1];
     verified=box.IsReadOnly&&box.Text==diagnostic()&&box.Text.Contains(language==1?"/ ja":"/ en")
      &&((Button)panel.Children[2]).Content.ToString().Contains(language==1?"コピー":"Copy");
     dialog.Close();
    }));
    button.RaiseEvent(new System.Windows.RoutedEventArgs(Button.ClickEvent));
    break;
   }
   about.Close();
  }));
  call("About",null);
  assert(verified,"F1 diagnostics language "+language);
 }
 var rect=v.RestoreBounds;call("Full",null);v.UpdateLayout();
 assert((bool)get("full")&&v.WindowStyle==System.Windows.WindowStyle.None,"full");
 call("Full",null);v.UpdateLayout();
 assert(!(bool)get("full")&&v.WindowStyle==System.Windows.WindowStyle.SingleBorderWindow,"restore");
 Console.WriteLine(rect+" => "+v.RestoreBounds);
 v.Close();
}
}catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}
}}
