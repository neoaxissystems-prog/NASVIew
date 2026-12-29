// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Security.Cryptography;
using Microsoft.Win32;

sealed class Deployment {
 internal const int Start=1,Desktop=2,Types=4,Menus=8;
 internal readonly string Dir,Target,Helper,StartLink,DeskLink,Source;
 readonly RegistryKey root;
 internal static readonly Version Build=typeof(Deployment).Assembly.GetName().Version;
 internal static string Release {get{return Build.ToString(3);}}
 internal Deployment(RegistryKey hive,string dir,string start,string desktop,string source){
  root=hive;Dir=dir;Target=Path.Combine(dir,"NASVIew.exe");Helper=Path.Combine(dir,"NASVIew-Setup.exe");
  StartLink=Path.Combine(start,"NASVIew.lnk");DeskLink=Path.Combine(desktop,"NASVIew.lnk");Source=source;
 }
 internal static Deployment Current(){
  Func<Environment.SpecialFolder,string> known=id=>{
   string path=Environment.GetFolderPath(id);
   if(string.IsNullOrEmpty(path)||!Path.IsPathRooted(path))throw new DirectoryNotFoundException(id.ToString());
   return path;
  };
  string programs=Path.Combine(known(Environment.SpecialFolder.LocalApplicationData),"Programs");
  string legacy=Path.Combine(programs,"NagiView");
  bool upgrade=Same(Integration.Get(Registry.CurrentUser,Integration.Entry,"InstallLocation") as string,legacy)||
    (Integration.Get(Registry.CurrentUser,Integration.Entry,"InstallLocation")==null&&File.Exists(Path.Combine(legacy,"NagiView.exe")));
  return new Deployment(Registry.CurrentUser,upgrade?legacy:Path.Combine(programs,"NASVIew"),
   known(Environment.SpecialFolder.Programs),known(Environment.SpecialFolder.DesktopDirectory),Assembly.GetExecutingAssembly().Location);
 }
 string OldTarget {get{return Path.Combine(Dir,"NagiView.exe");}}
 string OldHelper {get{return Path.Combine(Dir,"NagiView-Setup.exe");}}
 bool Legacy {get{return Same(Stored("UninstallString") as string,"\""+OldHelper+"\" --uninstall")||
   (Stored("UninstallString")==null&&File.Exists(OldTarget)&&!File.Exists(Target));}}
 internal bool Present {get{return Legacy||File.Exists(Target)||File.Exists(Helper)||Stored("UninstallString")!=null;}}
 object Stored(string name){return Integration.Get(root,Integration.Entry,name);}
 internal void NotifyShell(){if(root==Registry.CurrentUser)Integration.Notify();}
 internal int Defaults {
  get{
   object flags=Stored("NagiViewOptions");
   if(flags is int)return (int)flags&15;
   return Start|Types|Menus;
  }
 }
 internal string Installed {
  get{
   string current=Legacy?OldTarget:Target;
   if(!File.Exists(current))return Stored("DisplayVersion") as string;
   try{return AssemblyName.GetAssemblyName(current).Version.ToString(3);}catch{return "?";}
  }
 }
 internal static string Hash(string path){
  using(var f=File.OpenRead(path))using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");
 }
 static void Plain(string path){
  try{if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException(Lang.T("リンク先への変更はできません。\n","Cannot modify a reparse point.\n")+path);}
  catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
 }
 static void CheckFolder(string path){
  Plain(path);
  if(File.Exists(path))throw new IOException(path);
 }
 static void MakeDir(Changes tx,string path){
  CheckFolder(path);
  if(Directory.Exists(path))return;
  Directory.CreateDirectory(path);
  tx.Track(()=>{if(Directory.Exists(path)&&Directory.GetFileSystemEntries(path).Length==0)Directory.Delete(path);});
 }
 static Exception Foreign(string path){
  return new IOException(Lang.T("所有元を確認できないため変更を中止しました。ファイルを確認してください。\n","Ownership could not be verified. No replacement is allowed. Check this file.\n")+path);
 }
 static bool Same(string a,string b){return string.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 void Verify(string file,string name,string key,bool remove){
  Plain(file);
  if(Directory.Exists(file))throw Foreign(file);
  if(!File.Exists(file))return;
  string hash=Stored(key) as string;
  if(hash!=null&&!Same(hash,Hash(file)))throw Foreign(file);
  AssemblyName a;
  try{a=AssemblyName.GetAssemblyName(file);}catch{throw Foreign(file);}
  if(!Same(a.Name,name)||hash==null&&(name!="NagiView"||a.Version.Major!=0||a.Version.Minor>22))throw Foreign(file);
  if(!remove&&a.Version>Build)throw new IOException(Lang.T("新しい版が導入されています。新しいセットアップを使用してください。","A newer version is installed. Use the newer installer."));
  if(!Same(Source,file)){
   try{using(var test=File.Open(file,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}}
   catch(IOException){throw new IOException(Lang.T("NASVIew と他のセットアップを終了してから、もう一度お試しください。\n","Close NASVIew and any other installers, then try again.\n")+file);}
  }
 }
 static string Temporary(string path,string suffix){return Path.Combine(Path.GetDirectoryName(path),".NagiView-"+Guid.NewGuid().ToString("N")+suffix);}
 static void Stage(Changes tx,string dest,string next){
  string backup=null;
  if(File.Exists(dest)){
   backup=Temporary(dest,".bak");
   if(next==null)File.Move(dest,backup);else File.Replace(next,dest,backup);
  }else if(next!=null)File.Move(next,dest);
  else return;
  tx.Track(()=>{
   if(next!=null&&backup!=null)File.Replace(backup,dest,null);
   else if(next!=null)File.Delete(dest);
   else if(backup!=null)File.Move(backup,dest);
  });
  if(backup!=null)tx.After(()=>File.Delete(backup));
 }
 static void Unpack(string file){
  using(var resource=typeof(Deployment).Assembly.GetManifestResourceStream("Viewer"))
  using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write))resource.CopyTo(output);
  if(Hash(file)!=Payload.Sha256)throw new InvalidDataException(Lang.T("本体の整合性を確認できません。配布元でハッシュ値を確認してください。","Embedded viewer checksum mismatch. Verify your download."));
  var a=AssemblyName.GetAssemblyName(file);
  if(a.Name!="NASVIew"||a.Version!=Build)throw new InvalidDataException(Lang.T("同梱ファイルの版が一致しません。","Embedded viewer version mismatch."));
 }
 // IShellLinkW keeps paths in Unicode even on non-Japanese Windows.
 [ComImport,Guid("000214F9-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IShellLinkW {
  void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder path,int count,IntPtr data,uint flags);
  void GetIDList(out IntPtr id);
  void SetIDList(IntPtr id);
  void GetDescription([Out,MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder value,int count);
  void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string value);
  void GetWorkingDirectory([Out,MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder value,int count);
  void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string value);
  void GetArguments([Out,MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder value,int count);
  void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string value);
  void GetHotkey(out short key);
  void SetHotkey(short key);
  void GetShowCmd(out int command);
  void SetShowCmd(int command);
  void GetIconLocation([Out,MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder path,int count,out int index);
  void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path,int index);
  void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path,uint reserved);
  void Resolve(IntPtr owner,uint flags);
  void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
 }
 static bool Shortcut(string path,string target,bool create){
  object shell=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-C000-000000000046")));
  try{
   var link=(IShellLinkW)shell;
   var file=(System.Runtime.InteropServices.ComTypes.IPersistFile)shell;
   if(create){
    link.SetPath(target);
    link.SetWorkingDirectory(Path.GetDirectoryName(target));
    link.SetDescription("NASVIew");
    file.Save(path,true);
    return File.Exists(path);
   }
   file.Load(path,0);
   var value=new System.Text.StringBuilder(32768);
   link.GetPath(value,value.Capacity,IntPtr.Zero,4); // SLGP_RAWPATH
   if(!Same(value.ToString(),target))return false;
   value.Length=0;
   link.GetArguments(value,value.Capacity);
   return value.Length==0;
  }finally{Marshal.FinalReleaseComObject(shell);}
 }
 void Link(Changes tx,string path,bool want,bool managed){
  if(!want&&!managed)return;
  CheckFolder(Path.GetDirectoryName(path));
  Plain(path);
  if(Directory.Exists(path))throw Foreign(path);
  if(File.Exists(path)&&!Shortcut(path,Target,false)){
   if(want)throw Foreign(path);
   return;
  }
  if(!want){Stage(tx,path,null);return;}
  MakeDir(tx,Path.GetDirectoryName(path));
  string temp=Temporary(path,".lnk");
  try{
   if(!Shortcut(temp,Target,true)||!Shortcut(temp,Target,false))throw new IOException(path);
   Stage(tx,path,temp);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 internal bool Execute(int flags,bool remove){
  bool wasInstalled=Present;
  int was=wasInstalled?Defaults:0;
  if(remove&&!wasInstalled)throw new IOException(Lang.T("導入状態が変わりました。セットアップを再実行してください。","The installation has changed. Reopen Setup."));
  Version current;
  if(!remove&&Version.TryParse(Stored("DisplayVersion") as string,out current)&&current>Build)
   throw new IOException(Lang.T("新しい版が導入されています。","A newer version is installed."));
  if(remove)flags=0;
  CheckFolder(Path.GetDirectoryName(Dir));CheckFolder(Dir);
  if(File.Exists(Path.Combine(Dir,"NASVIew.portable"))||File.Exists(Path.Combine(Dir,"NagiView.portable")))throw Foreign(Dir);
  bool legacy=Legacy;
  if(legacy){
   Verify(OldTarget,"NagiView","ViewerSHA256",remove);
   Verify(OldHelper,"NagiView-Setup","SetupSHA256",remove);
   if(File.Exists(Target)||File.Exists(Helper))throw Foreign(Dir);
  }else{
   Verify(Target,"NASVIew","ViewerSHA256",remove);
   Verify(Helper,"NASVIew-Setup","SetupSHA256",remove);
  }
  string tmp=Temporary(Target,".exe"),copy=Temporary(Helper,".exe");
  var tx=new Changes();
  try{
   using(tx){
    if(!legacy&&Same(Stored("DisplayName") as string,"NAS View")&&Same(Stored("UninstallString") as string,"\""+Helper+"\" --uninstall")){
     Integration.ApplyTo(root,tx,Target,Helper,Release,null,null,0,true,true);
     foreach(string link in new[]{StartLink,DeskLink}){
      string oldLink=Path.Combine(Path.GetDirectoryName(link),"NAS View.lnk");
      if(!File.Exists(oldLink))continue;
      Plain(oldLink);
      if(Shortcut(oldLink,Target,false))Stage(tx,oldLink,null);
     }
     was=0;
    }
    if(legacy){
     Integration.ApplyTo(root,tx,OldTarget,OldHelper,Release,null,null,0,true);
     foreach(string link in new[]{StartLink,DeskLink}){
      string prior=Path.Combine(Path.GetDirectoryName(link),"NagiView.lnk");
      if(!File.Exists(prior))continue;
      Plain(prior);
      if(Shortcut(prior,OldTarget,false))Stage(tx,prior,null);
     }
     Stage(tx,OldTarget,null);Stage(tx,OldHelper,null);
     if(remove){
      tx.After(()=>{if(Directory.Exists(Dir)&&Directory.GetFileSystemEntries(Dir).Length==0)Directory.Delete(Dir);});
      tx.Commit();return !tx.Residue;
     }
     was=0;
    }
    string hash=null,setupHash=null;
    if(!remove){
     MakeDir(tx,Dir);
     Unpack(tmp);hash=Hash(tmp);
     setupHash=Hash(Source);
     if(!Same(Source,Helper)){
      File.Copy(Source,copy,false);
      if(Hash(copy)!=setupHash)throw new InvalidDataException();
      Stage(tx,Helper,copy);
     }
    }
    Stage(tx,Target,remove?null:tmp);
    Link(tx,StartLink,(flags&Start)!=0,(was&Start)!=0);
    Link(tx,DeskLink,(flags&Desktop)!=0,(was&Desktop)!=0);
    Integration.ApplyTo(root,tx,Target,Helper,Release,hash,setupHash,flags,remove);
    if(remove){
     Stage(tx,Helper,null);
     tx.After(()=>{if(Directory.Exists(Dir)&&Directory.GetFileSystemEntries(Dir).Length==0)Directory.Delete(Dir);});
    }
    tx.Commit();
   }
   return !tx.Residue;
  }catch(Exception ex){
   if(tx.Incomplete)throw new IOException(Lang.T("元に戻せなかった項目があります。再実行前に保存先を確認してください。\n","Some changes could not be reversed. Check the install directory before retrying.\n")+ex.Message,ex);
   throw;
  }finally{
   if(File.Exists(tmp))File.Delete(tmp);
   if(File.Exists(copy))File.Delete(copy);
  }
 }
}
