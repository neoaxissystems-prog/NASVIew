// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
class Measure {
 [STAThread] static int Main(string[] args){
  var home=AppDomain.CurrentDomain.BaseDirectory;
  if(!File.Exists(Path.Combine(home,"NASVIew.portable"))||Directory.Exists(Path.Combine(home,"NagiViewData")))return 2;
  var asm=Assembly.LoadFrom(Path.Combine(home,"NASVIew.exe"));
  var type=asm.GetType("Viewer");
  var flags=BindingFlags.Instance|BindingFlags.NonPublic;
  var move=type.GetMethod("Move",flags);
  int page=0;
  var time=Stopwatch.StartNew();
  var timeout=new DispatcherTimer{Interval=TimeSpan.FromSeconds(30)};
  timeout.Tick+=(s,e)=>{Console.Error.WriteLine("Timeout page "+page);Environment.Exit(3);};
  var property=System.ComponentModel.DependencyPropertyDescriptor.FromProperty(Window.TitleProperty,type);
  bool awaiting=true;
  EventHandler displayed=(s,e)=>{
   var w=(Window)s;
   if(!awaiting||!w.Title.Contains(page.ToString("D3")+".jpg"))return;
   if(((Image)type.GetField("left",flags).GetValue(w)).Source==null)return;
   awaiting=false;
   double elapsed=time.Elapsed.TotalMilliseconds;
   w.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{
    Console.WriteLine("{0},{1},{2}",page,(int)(elapsed*1000),Process.GetCurrentProcess().WorkingSet64);
    if(++page==31){timeout.Stop();w.Close();return;}
    var pause=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(70)};
    pause.Tick+=(a,b)=>{pause.Stop();awaiting=true;time.Restart();move.Invoke(w,new object[]{1});};
    pause.Start();
   }));
  };
  EventManager.RegisterClassHandler(type,FrameworkElement.LoadedEvent,new RoutedEventHandler((s,e)=>{
   var window=(Window)s;window.ShowInTaskbar=false;window.Opacity=0;
   property.AddValueChanged(window,displayed);
   displayed(window,EventArgs.Empty);
  }));
  timeout.Start();
  try{asm.EntryPoint.Invoke(null,new object[]{new[]{"--new","--private",args[0]}});}
  catch(Exception ex){for(;ex!=null;ex=ex.InnerException)Console.Error.WriteLine(ex.GetType().Name+" "+ex.Message);return 4;}
  return page==31?0:1;
 }
}
