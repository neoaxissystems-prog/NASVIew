// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Windows.Media.Imaging;

public partial class Viewer{
 // A single reader is shared across thumbnail, page and comparison requests.
 // Only this process owns the input file. The child receives bytes over anonymous pipes.
 sealed class PdfBook {
  static readonly object gate=new object();
  static Process child;
  static BinaryReader reply;
  static BinaryWriter request;
  static PdfBook current;
  static Timer idle;
  static long last;
  readonly string path;
  string identity;
  PdfBook(string file){path=file;}
  static void Release(){
   var proc=child;child=null;current=null;
   if(proc==null)return;
   try{request.Close();}catch{}
   try{if(!proc.WaitForExit(300)&&!proc.HasExited)proc.Kill();}catch{}
   try{reply.Close();}catch{}
   proc.Dispose();request=null;reply=null;
  }
  static void TimeoutChild(object state){
   var p=(Process)state;
   try{if(!p.HasExited)p.Kill();}catch{}
  }
  static void Arm(){
   last=Stopwatch.GetTimestamp();
   if(idle==null){
    idle=new Timer(_=>{lock(gate){if(Stopwatch.GetTimestamp()-last>=14L*Stopwatch.Frequency)Release();}},null,15000,Timeout.Infinite);
    AppDomain.CurrentDomain.ProcessExit+=(s,e)=>{if(Monitor.TryEnter(gate,100))try{Release();}finally{Monitor.Exit(gate);}};
   }else idle.Change(15000,Timeout.Infinite);
  }
  int Start(Func<bool> stop){
   Release();
   using(var f=File.OpenRead(path)){
    if(f.Length<1||f.Length>128L<<20)throw new InvalidDataException(Lang.T("PDFは128 MiBまでです。","PDF limit is 128 MiB."));
    string stamp=NativeSafety.Stamp(f);
    if(identity!=null&&stamp!=identity)throw new IOException();
    identity=stamp;
    var psi=new ProcessStartInfo(typeof(Viewer).Assembly.Location,"--pdf-render-36"){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,RedirectStandardInput=true,RedirectStandardOutput=true};
    child=Process.Start(psi);
    using(var timeout=new Timer(TimeoutChild,child,35000,Timeout.Infinite)){
     request=new BinaryWriter(child.StandardInput.BaseStream);
     reply=new BinaryReader(child.StandardOutput.BaseStream);
     request.Write((int)f.Length);
     var block=new byte[65536];int n;
     while((n=f.Read(block,0,block.Length))>0){if(stop!=null&&stop())throw new OperationCanceledException();request.Write(block,0,n);}
     request.Flush();int count=reply.ReadInt32();
     if(count<1||count>50000)throw new IOException();
     current=this;Arm();return count;
    }
   }
  }
  public static Album Open(string path,Func<bool> stop){
   lock(gate)try{
    var book=new PdfBook(path);int count=book.Start(stop);
    var names=new string[count];for(int i=0;i<count;i++)names[i]="Page "+(i+1).ToString("D5");
    return new Album{zip=path,files=names,remote=NetworkPath(path),pdf=book};
   }catch(OperationCanceledException){Release();throw;}catch(InvalidDataException){Release();throw;}
   catch{Release();throw new InvalidDataException(Lang.T("PDFを開けません。破損やパスワード保護を確認してください。","Cannot open PDF. Check file integrity or password protection."));}
  }
  public BitmapSource Render(string name,int edge){
   lock(gate)try{
    if(current!=this||child.HasExited)Start(null);
    using(var timer=new Timer(TimeoutChild,child,35000,Timeout.Infinite)){
     request.Write(int.Parse(name.Substring(5)));request.Write(edge);request.Flush();
     int len=reply.ReadInt32();if(len<1||len>64<<20)throw Limit();
     var bytes=reply.ReadBytes(len);if(bytes.Length!=len)throw new EndOfStreamException();
     Arm();
     using(var data=new MemoryStream(bytes,false)){
      var bitmap=BitmapFrame.Create(data,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);bitmap.Freeze();return bitmap;
     }
    }
   }catch{Release();throw;}
  }
 }
 static void ServeDocument(){
  try{
   using(var reader=new BinaryReader(Console.OpenStandardInput()))
   using(var output=new BinaryWriter(Console.OpenStandardOutput())){
    int len=reader.ReadInt32();if(len<1||len>128<<20)return;
    int count;
    var book=RuntimeMedia.LoadPdf(reader,len,out count);
    output.Write(count);output.Flush();
    for(;;){
     int number=reader.ReadInt32(),edge=reader.ReadInt32();
     if(number<1||number>count||edge<1||edge>2400)return;
     var b=book.Render(number,edge);output.Write(b.Length);output.Write(b);output.Flush();
    }
   }
  }catch{}
 }
}
