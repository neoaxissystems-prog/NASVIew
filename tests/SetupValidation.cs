// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Reflection;
using System.IO;
using Microsoft.Win32;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Drawing;
class Validation {
 const BindingFlags instance=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance;
 const BindingFlags stat=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
 static RegistryKey root;
 static string folder,dir,start,desktop,target,helper,link,desk;
 const string entry=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\NagiView";
 const string registered=@"Software\RegisteredApplications";
 const string classes=@"Software\Classes\";
 const string menu=classes+@"Directory\shell\NagiView";
 const string conflict=classes+@"NagiView.zip\shell\open\command";
 static Type deployment;
 static object app;
 static Assembly asm;
 static string path;
 static object Read(string key,string name){
  using(var k=root.OpenSubKey(key))return k==null?null:k.GetValue(name);
 }
 static void Put(string key,string name,object value){
  using(var k=root.CreateSubKey(key))if(value==null)k.DeleteValue(name,false);else k.SetValue(name,value);
 }
 static void Check(bool ok,string text){if(!ok)throw new Exception(text);Console.WriteLine("PASS "+text);}
 static bool Eq(string a,string b){return File.ReadAllBytes(a).SequenceEqual(File.ReadAllBytes(b));}
 static void Run(int flags,bool remove){
  if(!(bool)deployment.GetMethod("Execute",instance).Invoke(app,new object[]{flags,remove}))throw new Exception("incomplete");
 }
 static void Fail(int flags,bool remove){
  try{Run(flags,remove);throw new Exception("unexpected success");}
  catch(TargetInvocationException e){if(!(e.InnerException is IOException))throw;}
 }
 static void Draw(string lang,bool uninstall,string which){
  asm.GetType("Lang").GetMethod("Set",stat).Invoke(null,new object[]{lang=="ja"?1:2});
  using(var form=(Form)Activator.CreateInstance(asm.GetType("Setup"),instance,null,new object[]{app,uninstall},null)){
   form.ShowInTaskbar=false;
   form.Opacity=0;
   form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-10000,-10000);form.Show();Application.DoEvents();
   form.PerformLayout();
   using(var b=new Bitmap(form.Width,form.Height)){
    form.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));
    b.Save(Path.Combine(folder,"setup-"+which+"-"+lang+".png"),System.Drawing.Imaging.ImageFormat.Png);
   }
  }
 }

 static void ExerciseForm(bool install,string which){
  asm.GetType("Lang").GetMethod("Set",stat).Invoke(null,new object[]{1});
  using(var form=(Form)Activator.CreateInstance(asm.GetType("Setup"),instance,null,new object[]{app,false},null)){
   form.ShowInTaskbar=false;form.Opacity=0;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-10000,-10000);
   form.Show();Application.DoEvents();
   Func<string,object> field=n=>form.GetType().GetField(n,instance).GetValue(form);
   var options=(CheckBox[])field("options");
   foreach(var option in options){
    bool original=option.Checked;
    using(var bmp=new Bitmap(option.Width,option.Height))
    using(var g=Graphics.FromImage(bmp)){
     for(int i=0;i<6;i++){
      option.Checked=i%2==0?!original:original;
      g.Clear(Color.Magenta);
      option.GetType().GetMethod("OnPaint",instance).Invoke(option,new object[]{new PaintEventArgs(g,option.ClientRectangle)});
      if(bmp.GetPixel(option.Width-3,option.Height-3).ToArgb()!=Color.White.ToArgb())throw new Exception("stale background");
     }
    }
    option.Refresh();
   }
   using(var image=new Bitmap(form.Width,form.Height)){
    form.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));
    image.Save(Path.Combine(folder,which+".png"));
    if(install){
     ((Button)field("apply")).PerformClick();Application.DoEvents();
     if(!(bool)field("finished")||((Button)field("cancel")).Text!="閉じる")throw new Exception("finish");
     form.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));
     image.Save(Path.Combine(folder,which+"-done.png"));
    }
   }
   ((Button)field("cancel")).PerformClick();Application.DoEvents();
   Check(form.IsDisposed,which+" paint + "+(install?"close":"cancel"));
  }
 }
 static void NewApp(){
  app=Activator.CreateInstance(deployment,instance,null,new object[]{root,dir,start,desktop,path},null);
 }
 static string Snapshot(RegistryKey k){
  var values=k.GetValueNames().OrderBy(s=>s).Select(n=>n+"="+k.GetValue(n)+"<"+k.GetValueKind(n)+">").ToList();
  foreach(var s in k.GetSubKeyNames().OrderBy(x=>x))using(var sub=k.OpenSubKey(s))values.Add(s+"{"+Snapshot(sub)+"}");
  return string.Join(";",values);
 }
 static void CheckTransitions(string viewer){
  Put(classes+@".jpg","","Other.Picture");Put(registered,"OtherApp","OtherApp");
  string foreign="\""+Path.Combine(folder,"other.exe")+"\" \"%1\"";
  string[] exts=".jpg .jpeg .jfif .png .bmp .gif .ico .tif .tiff .webp .avif .heic .heif .zip".Split(' ');
  var clock=System.Diagnostics.Stopwatch.StartNew();

  int cases=0;
  string log=Path.Combine(folder,"transitions.csv");
  File.WriteAllText(log,"from,to,verifiedExtensions,elapsedSeconds\n");
  for(int previous=0;previous<16;previous++){
   asm.GetType("Lang").GetMethod("Set",stat).Invoke(null,new object[]{previous%2+1});
   Run(previous,false);
   // Sequence on the complete directed graph visits every ordered pair.
   for(int next=previous;next<16;next++){
    foreach(int f in next==previous?new[]{next}:new[]{next,previous}){
     NewApp();
     int from=(int)deployment.GetProperty("Defaults",instance).GetValue(app,null);
     if(from!=(f==previous?next:previous))throw new Exception("origin "+from);
     asm.GetType("Lang").GetMethod("Set",stat).Invoke(null,new object[]{f%2+1});
     Run(f,false);
     NewApp();
     if((int)deployment.GetProperty("Defaults",instance).GetValue(app,null)!=f||File.Exists(link)!=((f&1)!=0)||File.Exists(desk)!=((f&2)!=0))throw new Exception("shortcut "+from+" "+f);
     if(!Eq(target,viewer)||!Eq(helper,path)||Read(entry,"UninstallString")==null)throw new Exception("file");
     foreach(string ext in exts){
      string prog="NagiView"+ext;
      string actual=(string)Read(classes+prog+@"\shell\open\command","");
      string right=(string)Read(classes+@"SystemFileAssociations\"+ext+@"\shell\NagiView\command","");
      string expected="\""+target+"\" \"%1\"";
      if(actual!=((f&4)!=0?expected:null)||right!=((f&8)!=0?expected:null))throw new Exception(ext);
      if((Read(classes+ext+@"\OpenWithProgids",prog)!=null)!=((f&4)!=0))throw new Exception("marker");
      if((string)Read(@"Software\NagiView\Capabilities\FileAssociations",ext)!=((f&4)!=0?prog:null))throw new Exception("capabilities");
     }
     if((string)Read(classes+@".jpg","")!="Other.Picture"||(string)Read(registered,"OtherApp")!="OtherApp")throw new Exception("other values");
     if((Read(menu,"Icon")!=null)!=((f&8)!=0)||(Read(registered,"NASVIew")!=null)!=((f&4)!=0))throw new Exception("shell entries");
     File.AppendAllText(log,from+","+f+","+exts.Length+","+(int)clock.Elapsed.TotalSeconds+"\n");
     cases++;
    }
   }
  }
  Check(cases==256,"all 256 transitions");
  Run(15,false);
  Put(classes+@"NagiView.gif\shell\open\command","",foreign);
  Run(0,true);
  Check((string)Read(classes+@"NagiView.gif\shell\open\command","")==foreign,"foreign override");
 }
 static void Tests(bool all,string previous){
  Application.EnableVisualStyles();
  asm=Assembly.LoadFile(path);
  if(!(bool)asm.GetType("NativeSafety").GetMethod("Initialize",stat).Invoke(null,null))throw new Exception();
  deployment=asm.GetType("Deployment");
  string viewer=Path.GetFullPath("NASVIew.exe");
  dir=Path.Combine(folder,"日本語 テスト","NASVIew");
  start=Directory.CreateDirectory(Path.Combine(folder,"Start")).FullName;
  desktop=Directory.CreateDirectory(Path.Combine(folder,"Desktop")).FullName;
  target=Path.Combine(dir,"NASVIew.exe");helper=Path.Combine(dir,"NASVIew-Setup.exe");
  link=Path.Combine(start,"NASVIew.lnk");desk=Path.Combine(desktop,"NASVIew.lnk");
  NewApp();
  if(previous!=null){
   var prior=Assembly.LoadFile(previous);
   if(prior.GetName().Name!="NASVIew-Setup"||prior.GetName().Version>=asm.GetName().Version)throw new Exception("Expected older setup");
   var oldType=prior.GetType("Deployment");
   var old=Activator.CreateInstance(oldType,instance,null,new object[]{root,dir,start,desktop,previous},null);
   Check((bool)oldType.GetMethod("Execute",instance).Invoke(old,new object[]{15,false})&&Eq(helper,previous),"install previous build");
   var sentinelFile=Path.Combine(dir,"unmanaged.txt");
   File.WriteAllText(sentinelFile,"retain");
   Run(15,false);
   Check(Eq(target,viewer)&&Eq(helper,path)&&Read(entry,"DisplayVersion").Equals(asm.GetName().Version.ToString(3)),"upgrade to candidate");
   Run(0,true);
   Check(!File.Exists(target)&&!File.Exists(helper)&&!File.Exists(link)&&!File.Exists(desk)&&File.ReadAllText(sentinelFile)=="retain","remove after upgrade, preserve unrelated data");
   return;
  }
  if(all){CheckTransitions(viewer);return;}
  ExerciseForm(false,"before-install");
  Draw("ja",false,"new");Draw("en",false,"new");
  Draw("ja",true,"remove");
  string sentinel=classes+@".jpg";
  Put(sentinel,"","Other.Image");Put(registered,"Other","OtherReg");Put(conflict,"","OtherZip");
  string baseline=Snapshot(root);
  Fail(15,false);
  Check(!File.Exists(target)&&!File.Exists(helper)&&!File.Exists(link)&&!File.Exists(desk)&&baseline==Snapshot(root),"registry conflict late rollback exact values, keys and files");
  Put(conflict,"",null);
  Directory.CreateDirectory(dir);
  File.WriteAllText(target,"not ours");
  Fail(15,false);Check(File.ReadAllText(target)=="not ours","foreign executable retained");
  File.Move(target,Path.Combine(dir,"other.txt"));
  ExerciseForm(true,"first-install");
  ExerciseForm(true,"repair");
  Run(15,false);
  Put(conflict,"","ThirdParty");
  string before=Snapshot(root);
  Fail(15,false);
  Check(Eq(target,viewer)&&File.Exists(helper)&&File.Exists(link)&&before==Snapshot(root),"in-place update rollback");
  Put(conflict,"","\""+target+"\" \"%1\"");
  string oldState=Snapshot(root);
  using(var f=File.Open(target,FileMode.Open,FileAccess.Read,FileShare.None)){Fail(15,false);}
  Check(Eq(target,viewer)&&oldState==Snapshot(root),"locked update leaves old version");
  Run(15,false);
  Check(Eq(target,viewer)&&Eq(helper,path)&&File.Exists(link)&&File.Exists(desk),"install + both shortcuts");
  Check((string)Read(entry,"DisplayVersion")==asm.GetName().Version.ToString(3)&&(string)Read(entry,"UninstallString")=="\""+helper+"\" --uninstall","Windows uninstall command");
  Check((string)Read(sentinel,"")=="Other.Image"&&(string)Read(registered,"Other")=="OtherReg","previous defaults preserved");
  Draw("en",false,"repair");Draw("ja",true,"remove");
  for(int f=0;f<=15;f++){
   Run(f,false);
   if(File.Exists(link)!=((f&1)!=0)||File.Exists(desk)!=((f&2)!=0)||
      (Read(registered,"NASVIew")!=null)!=((f&4)!=0)||(Read(menu,"Icon")!=null)!=((f&8)!=0)||
      (int)deployment.GetProperty("Defaults",instance).GetValue(app,null)!=f)throw new Exception("choice "+f);
  }
  Check(true,"16 installation combinations and option recall");
  File.Move(target,Path.Combine(folder,"missing.exe"));Run(15,false);
  Check(Eq(target,viewer),"missing viewer repaired");
  File.Move(helper,Path.Combine(folder,"missingSetup.exe"));Run(15,false);
  Check(Eq(helper,path),"missing maintenance setup repaired");
  Put(entry,"DisplayVersion","9.0.0");
  Fail(0,false);
  Check((string)Read(entry,"DisplayVersion")=="9.0.0","downgrade refused");
  Put(entry,"DisplayVersion",asm.GetName().Version.ToString(3));
  Put(entry,"ViewerSHA256","wrong hash");Fail(15,false);Fail(0,true);
  Check(Eq(target,viewer)&&File.Exists(link),"hash mismatch prevents update and deletion");
  Put(entry,"ViewerSHA256",deployment.GetMethod("Hash",stat).Invoke(null,new object[]{target}));
  string marker=Path.Combine(dir,"NASVIew.portable");File.WriteAllText(marker,"test");
  Fail(0,false);Check(File.Exists(marker)&&Eq(viewer,target),"portable collision refused");
  File.Move(marker,Path.Combine(folder,"test.marker"));
  string unowned=Path.Combine(dir,"other.txt");
  Put(menu,"ThirdParty","keep");Put(classes+@"NagiView.png\custom","Foreign","keep");
  Put(classes+@"NagiView.gif\shell\open\command","","AnotherApp");Put(entry,"Custom","keep");
  using(var f=File.Open(helper,FileMode.Open,FileAccess.Read,FileShare.None)){Fail(15,true);}
  Check(File.Exists(target)&&File.Exists(link)&&Read(entry,"DisplayName")!=null,"locked uninstall leaves install intact");
  Run(0,true);
  Check(!File.Exists(target)&&!File.Exists(helper)&&!File.Exists(link)&&!File.Exists(desk)&&File.Exists(unowned),"uninstall only managed files");
  Check(Read(registered,"NASVIew")==null&&Read(entry,"DisplayName")==null&&Read(menu,"Icon")==null,"managed registry values removed");
  Check((string)Read(menu,"ThirdParty")=="keep"&&(string)Read(classes+@"NagiView.png\custom","Foreign")=="keep"&&(string)Read(classes+@"NagiView.gif\shell\open\command","")=="AnotherApp"&&(string)Read(entry,"Custom")=="keep","foreign values preserved");
 }
 [STAThread] static int Main(string[] args){
  string id=Guid.NewGuid().ToString("N");
  string test=@"Software\NagiView-Setup-Test-"+id;
  folder=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"NagiView-QA-"+id)).FullName;
  Console.WriteLine(folder);
  path=Path.GetFullPath("NASVIew-Setup.exe");
  bool created=false;
  try{
   using(var existing=Registry.CurrentUser.OpenSubKey(test))if(existing!=null)return 2;
   using(root=Registry.CurrentUser.CreateSubKey(test)){
    created=true;Tests(args.Contains("--transitions"),args.Length==2&&args[0]=="--upgrade"?args[1]:null);
   }
   return 0;
  }catch(Exception e){Console.WriteLine(e);return 1;}
  finally{if(created&&test==@"Software\NagiView-Setup-Test-"+id&&id.Length==32)Registry.CurrentUser.DeleteSubKeyTree(test,false);}
 }
}
