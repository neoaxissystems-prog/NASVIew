// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Collections.Generic;
using Microsoft.Win32;
using System.Runtime.InteropServices;

// One operation journal for files, shortcuts and HKCU. Never delete a registry tree.
sealed class Changes:IDisposable {
 readonly Stack<Action> undo=new Stack<Action>();
 readonly List<Action> finish=new List<Action>();
 internal bool Incomplete,Residue;
 internal void Track(Action restore){undo.Push(restore);}
 internal void After(Action cleanup){finish.Add(cleanup);}
 internal void Commit(){
  undo.Clear();
  foreach(var a in finish)try{a();}catch{Residue=true;}
 }
 public void Dispose(){
  while(undo.Count>0)try{undo.Pop()();}catch{Incomplete=true;}
 }
}
static class Integration {
 const string classes=@"Software\Classes\",cap=@"Software\NagiView\Capabilities";
 internal const string Entry=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\NagiView";
 const string registered=@"Software\RegisteredApplications";
 [DllImport("shell32.dll")] static extern void SHChangeNotify(int evt,uint flags,IntPtr a,IntPtr b);
 internal static void Notify(){SHChangeNotify(0x08000000,0,IntPtr.Zero,IntPtr.Zero);}
 internal static object Get(RegistryKey root,string path,string name){
  using(var k=root.OpenSubKey(path))return k==null?null:k.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
 }
 static void Prune(RegistryKey root,string path){
  using(var k=root.OpenSubKey(path))if(k==null||k.ValueCount!=0||k.SubKeyCount!=0)return;
  root.DeleteSubKey(path,false);
 }
 static void Set(RegistryKey root,Changes tx,string path,string name,object value){
  object old=null;
  RegistryValueKind kind=RegistryValueKind.Unknown;
  using(var k=root.OpenSubKey(path)){
   if(k!=null){
    old=k.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
    if(old!=null)kind=k.GetValueKind(name);
   }
  }
  if(object.Equals(old,value))return;
  if(value!=null&&old==null){
   string part="";
   foreach(var segment in path.Split('\\')){
    part=part.Length==0?segment:part+"\\"+segment;
    string created=part;
    using(var k=root.OpenSubKey(created))if(k==null)tx.Track(()=>Prune(root,created));
   }
  }
  using(var k=value==null?root.OpenSubKey(path,true):root.CreateSubKey(path)){
   if(k==null)throw new IOException(path);
   if(value==null)k.DeleteValue(name,false);else k.SetValue(name,value);
  }
  tx.Track(()=>{
   if(!object.Equals(Get(root,path,name),value))return;
   using(var k=root.CreateSubKey(path)){
    if(old==null)k.DeleteValue(name,false);else k.SetValue(name,old,kind);
   }
  });
  if(value==null)tx.After(()=>Prune(root,path));
 }
 static bool Same(object a,string b){return string.Equals(a as string,b,StringComparison.OrdinalIgnoreCase);}
 static void Conflict(string path){throw new IOException(Lang.T("他の登録と競合しています。","Registration conflict. ")+path);}
 internal static void ApplyTo(RegistryKey root,Changes tx,string target,string helper,string version,string hash,string setupHash,int flags,bool remove,bool oldName=false){
  string brand=Same(Path.GetFileName(target),"NagiView.exe")?"NagiView":oldName?"NAS View":"NASVIew";
  string exe="\""+target+"\"",command=exe+" \"%1\"",icon=exe+",0",uninstall="\""+helper+"\" --uninstall";
  object owner=Get(root,Entry,"InstallLocation"),prior=Get(root,Entry,"UninstallString");
  if(owner==null&&prior==null&&Get(root,Entry,"DisplayName")!=null)Conflict(Entry);
  if((owner!=null&&!Same(owner,Path.GetDirectoryName(target)))||(prior!=null&&!Same(prior,uninstall)))Conflict(Entry);
  bool assoc=!remove&&(flags&4)!=0,menus=!remove&&(flags&8)!=0;
  Action<string,string,object> set=(path,name,value)=>Set(root,tx,path,name,value);
  Action<string> prune=path=>tx.After(()=>Prune(root,path));
  Action<string> verb=path=>{
   string action=path+@"\command";
   object existing=Get(root,action,"");
   if(!Same(existing,command)){
    if(!menus)return;
    if(existing!=null||Get(root,path,"")!=null||Get(root,path,"Icon")!=null)Conflict(path);
   }
   set(action,"",menus?command:null);
   if(menus||Same(Get(root,path,"Icon"),icon))set(path,"Icon",menus?icon:null);
   object caption=Get(root,path,"");
   if(menus||Same(caption,brand+" で開く")||Same(caption,"Open with "+brand))
    set(path,"",menus?Lang.T(brand+" で開く","Open with "+brand):null);
   if(!menus)prune(path);
  };
  object previousIcon=Get(root,cap,"ApplicationIcon");
  bool ownsCap=Same(previousIcon,icon);
  object reg=Get(root,registered,brand);
  if(assoc&&((previousIcon!=null&&!ownsCap)||(reg!=null&&!Same(reg,cap))))Conflict(cap);
  verb(classes+@"Directory\shell\NagiView");
  foreach(string ext in ".jpg .jpeg .jfif .png .bmp .gif .ico .tif .tiff .webp .avif .heic .heif .zip .cbz .rar .cbr .7z".Split(' ')){
   string prog="NagiView"+ext,path=classes+prog,open=classes+ext+@"\OpenWithProgids",action=path+@"\shell\open\command";
   verb(classes+@"SystemFileAssociations\"+ext+@"\shell\NagiView");
   object old=Get(root,action,"");
   bool ours=Same(old,command);
   if(assoc&&!ours&&(old!=null||Get(root,path,"")!=null||Get(root,path+@"\DefaultIcon","")!=null))Conflict(path);
   if(assoc||ours){
    string label=brand+" "+ext.Substring(1).ToUpperInvariant();
    set(action,"",assoc?command:null);
    if(assoc||Same(Get(root,path,""),label))set(path,"",assoc?label:null);
    if(assoc||Same(Get(root,path+@"\DefaultIcon",""),icon))set(path+@"\DefaultIcon","",assoc?icon:null);
    object marker=Get(root,open,prog);
    if(assoc&&marker!=null&&!Same(marker,""))Conflict(open);
    if(assoc||Same(marker,""))set(open,prog,assoc?"":null);
    if(!assoc){prune(path+@"\shell\open");prune(path+@"\shell");prune(path);}
   }
   string fileTypes=cap+@"\FileAssociations";
   object previous=Get(root,fileTypes,ext);
   if(assoc&&previous!=null&&!Same(previous,prog))Conflict(fileTypes);
   if(assoc||(ownsCap&&Same(previous,prog)))set(fileTypes,ext,assoc?prog:null);
  }
  if(assoc||ownsCap){
   if(assoc||Same(Get(root,cap,"ApplicationName"),brand))set(cap,"ApplicationName",assoc?brand:null);
   object description=Get(root,cap,"ApplicationDescription");
   if(assoc||Same(description,"画像と ZIP を閲覧する軽量ビューア")||Same(description,"A lightweight viewer for images and ZIP files"))
    set(cap,"ApplicationDescription",assoc?Lang.T("画像と ZIP を閲覧する軽量ビューア","A lightweight viewer for images and ZIP files"):null);
   set(cap,"ApplicationIcon",assoc?icon:null);
   if(assoc||Same(reg,cap))set(registered,brand,assoc?cap:null);
   if(!assoc)prune(cap);
  }
  if(remove&&owner==null&&prior==null)return;
  Action<string,object> entry=(name,value)=>set(Entry,name,remove?null:value);
  entry("DisplayName",brand);if(!remove||Same(Get(root,Entry,"Publisher"),"Neo Axis Systems"))entry("Publisher","Neo Axis Systems");entry("DisplayVersion",version);
  entry("DisplayIcon",icon);entry("InstallLocation",Path.GetDirectoryName(target));
  entry("UninstallString",uninstall);entry("NoModify",1);entry("NoRepair",1);
  entry("NagiViewOptions",flags);entry("ViewerSHA256",hash);entry("SetupSHA256",setupHash);
  if(remove)prune(Entry);
 }
}
