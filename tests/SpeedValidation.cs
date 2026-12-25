// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Reflection;
using System.Linq;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using System.Collections;
using System.Diagnostics;
using System.IO.Compression;
class SpeedValidation {
 static BindingFlags inst=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
 static BindingFlags stat=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
 static object Get(object o,string key){return o.GetType().GetField(key,inst).GetValue(o);}
 static object Call(object o,string key,params object[] args){return o.GetType().GetMethod(key,inst).Invoke(o,args);}
 static void Check(bool ok,string test){if(!ok)throw new Exception(test);Console.WriteLine("PASS "+test);}
 static void Make(string name,string flags){
  string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"7-Zip","7z.exe");
  using(var proc=Process.Start(new ProcessStartInfo(path,"a "+flags+" -mqs=off "+name+" *.bmp"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true})){
   proc.StandardOutput.ReadToEnd();proc.WaitForExit();if(proc.ExitCode!=0)throw new Exception("Fixture creation");
  }
 }
 static void Pixel(object album,int n){
  var image=(BitmapSource)Call(album,"Read",n);
  byte[] bytes=new byte[image.PixelWidth*image.PixelHeight*3];
  new FormatConvertedBitmap(image,PixelFormats.Bgr24,null,0).CopyPixels(bytes,image.PixelWidth*3,0);
  if(bytes[0]!=n||image.PixelWidth!=90+n)throw new Exception("Page "+n);
 }
 static int Count(object album){return ((IDictionary)Get(Get(album,"window"),"entries")).Count;}
 [STAThread] static int Main(string[] args){
  try{
   var lib=Assembly.LoadFile(Path.GetFullPath(args[0]));
   var type=lib.GetType("Viewer");
   var scan=type.GetNestedType("Album",BindingFlags.NonPublic).GetMethod("Scan",stat);
   string temp=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"NASVIew-Cache-"+Guid.NewGuid().ToString("N"))).FullName;
   Directory.SetCurrentDirectory(temp);
   Console.WriteLine(temp);
   for(int i=0;i<12;i++){
    int w=90+i;
    byte[] pixels=Enumerable.Repeat((byte)i,w*64*3).ToArray();
    var b=BitmapSource.Create(w,64,96,96,PixelFormats.Bgr24,null,pixels,w*3);
    var enc=new BmpBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(b));
    using(var file=File.Create("image "+i+".bmp"))enc.Save(file);
   }
   
   Func<string,object> open=name=>scan.Invoke(null,new object[]{name,0,false,new Func<bool>(()=>false)});
   using(var z=ZipFile.Open("scratch.zip",ZipArchiveMode.Create)){
    for(int i=0;i<12;i++)z.CreateEntryFromFile("image "+i+".bmp","image "+i+".bmp");
   }
   var zip=open("scratch.zip");
   Call(zip,"Configure",160L<<20,1,false);
   var held=(BitmapSource)Call(zip,"Read",11);
   var weak=(WeakReference)Get(zip,"scratch");object buffer=weak.Target;
   Pixel(zip,0);
   Check(buffer!=null&&ReferenceEquals(buffer,((WeakReference)Get(zip,"scratch")).Target),"ZIP scratch reuse");
   foreach(int k in new[]{2,5,1,6,10,8,9,0,7,4})Pixel(zip,k);
   byte[] test=new byte[held.PixelWidth*held.PixelHeight*3];
   new FormatConvertedBitmap(held,PixelFormats.Bgr24,null,0).CopyPixels(test,held.PixelWidth*3,0);
   Check(test[0]==11,"original pixels after reuse and eviction");
   if(!File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"7-Zip","7z.exe"))){Console.WriteLine("SKIP optional 7-Zip tests");return 0;}Make("solid.7z","-ms=on");Make("separate.7z","-ms=off");var a=open("solid.7z");
   Call(a,"Configure",160L<<20,1,true);Pixel(a,5);
   Check(Count(a)>1&&Count(a)<=5,"solid window");
   foreach(int i in new[]{4,6,3,7,1,10,2,8,0,9,11})Pixel(a,i);
   Check(((IDictionary)Get(a,"cache")).Count<=7,"decoded slots");
   Check((long)Get(a,"cachedBytes")+(long)Get(a,"rawBudget")<=160L<<20,"combined budget");
   Call(a,"Configure",0L,1,true);Pixel(a,3);
   Check(Count(a)==0&&((IDictionary)Get(a,"cache")).Count==0,"zero memory budget");
   Call(a,"Configure",16L<<20,0,true);Pixel(a,4);
   Check(Count(a)==0,"manual preload off");
   var other=open("separate.7z");Call(other,"Configure",160L<<20,1,true);Pixel(other,3);
   Check(Count(other)==0,"non-solid single page");
   Call(a,"Configure",160L<<20,1,true);Pixel(a,7);
   Check(Count(a)>1,"cache before replacement");
   File.Replace("separate.7z","solid.7z",null);Pixel(a,7);
   Check(!(bool)Get(a,"solidPage"),"file replacement invalidation");
   return 0;
  }catch(Exception ex){Console.WriteLine(ex);return 1;}
 }
}

