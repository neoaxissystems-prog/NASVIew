// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Threading.Tasks;
using Microsoft.Win32;
public partial class Viewer{
 string[] nextRoute;
 sealed class BrowseInner:Exception{}
 static Album InsideBook(string path,string[] route,Func<bool> cancelled){
  if(route.Length<1||route.Length>3)throw Limit();
  ZipArchive z=CheckedZip(path);
  try{
   foreach(string key in route){
    if(cancelled())throw new OperationCanceledException();
    var entry=z.GetEntry(key);
    if(entry==null||!Inner(key)||key.Any(char.IsControl))throw Limit();
    var child=ChildBook(entry);z.Dispose();z=child;
   }
   var names=z.Entries.Where(e=>Picture(e.FullName)&&!e.FullName.StartsWith("__MACOSX/")).Select(e=>e.FullName).ToArray();
   if(names.Length==0)throw new InvalidDataException(Lang.T("この書庫に画像がありません。","This archive contains no images."));
   Album.NaturalSort(names,names);
   var a=new Album{zip=path,route=route,inner=z,files=names,innerKey="|"+Convert.ToBase64String(Encoding.UTF8.GetBytes(string.Join("\n",route)))+"|"};
   z=null;return a;
  }finally{if(z!=null)z.Dispose();}
 }
 void Nested(){
  
  var d=new OpenFileDialog{Filter="ZIP / CBZ|*.zip;*.cbz"};
  if(d.ShowDialog(this)==true)BrowseBook(d.FileName,true);
 }
 void BrowseBook(string path,bool newTab=false){
  StopSlides();
  var w=PanelWindow(Lang.T("書庫と画像を選択","Choose archive or image"),640,475);
  var panel=new DockPanel();w.Content=panel;
  var list=new ListBox{DisplayMemberPath="FullName",Margin=new Thickness(8)};
  var stack=new Stack<ZipArchive>();var route=new List<string>();
  var top=new StackPanel{Orientation=Orientation.Horizontal};
  DockPanel.SetDock(top,Dock.Top);panel.Children.Add(top);panel.Children.Add(list);
  bool busy=false,accepted=false;string selected=null;
  Action refresh=()=>{
   list.ItemsSource=stack.Peek().Entries.Where(a=>Picture(a.FullName)||Inner(a.FullName)).ToList();
   w.Title="NASVIew   /   "+ShortName(path)+"   /   "+string.Join(" / ",route);
   list.SelectedIndex=0;list.Focus();
  };
  Func<ZipArchiveEntry,Task> enter=async entry=>{
   if(busy)return;
   if(stack.Count>=4){MessageBox.Show(w,Lang.T("最大4階層です","Maximum 4 levels"));return;}
   busy=true;panel.IsEnabled=false;
   try{
    var child=await Task.Run(()=>{
     var old=decideZip;
     try{decideZip=q=>Dispatcher.Invoke(new Func<bool>(()=>MessageBox.Show(w,q.Message,"NASVIew",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes));
      return entry==null?CheckedZip(path):ChildBook(entry);
     }finally{decideZip=old;}
    });
    stack.Push(child);if(entry!=null)route.Add(entry.FullName);refresh();
   }catch(Exception ex){MessageBox.Show(w,ex.Message);}
   finally{busy=false;panel.IsEnabled=true;list.Focus();}
  };
  Action choose=async()=>{
   var entry=list.SelectedItem as ZipArchiveEntry;if(entry==null||busy)return;
   if(Inner(entry.FullName)){await enter(entry);return;}
   selected=entry.FullName;accepted=true;w.Close();
  };
  top.Children.Add(Tool(Lang.T("↑ 戻る","↑ Back"),()=>{if(stack.Count>1){stack.Pop().Dispose();route.RemoveAt(route.Count-1);refresh();}}));
  top.Children.Add(Tool(Lang.T("選択を開く","Open selected"),choose));
  top.Children.Add(Tool(Lang.T("この階層を通常表示","View this level"),()=>{if(stack.Count>0&&stack.Peek().Entries.Any(x=>Picture(x.FullName))){accepted=true;w.Close();}}));
  list.MouseDoubleClick+=(s,e)=>choose();
  w.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;choose();}if(e.Key==Key.Escape)w.Close();};
  w.Closing+=(s,e)=>e.Cancel=busy;
  w.Loaded+=async(s,e)=>{await enter(null);if(stack.Count==0)w.Close();};
  try{w.ShowDialog();}finally{foreach(var z in stack)z.Dispose();}
  if(accepted){nextRoute=route.Count==0?null:route.ToArray();keepImage=selected;if(newTab)AddTab(path);else Open(path);}
 }
}

