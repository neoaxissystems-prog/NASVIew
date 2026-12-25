// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Data.Pdf;
using Windows.Storage.Streams;
using Windows.Foundation;
using Imaging=Windows.Graphics.Imaging;

public partial class Viewer{
 static bool IsPdf(string path){return path!=null&&path.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase);}
 // Called exclusively on worker threads. WinRT types stay behind these entry points.
 static class RuntimeMedia {
  static void Finish(IAsyncInfo op){
   var timer=System.Diagnostics.Stopwatch.StartNew();
   while(op.Status==AsyncStatus.Started){
    if(timer.ElapsedMilliseconds>30000){op.Cancel();throw new TimeoutException();}
    Thread.Sleep(1);
   }
   if(op.Status==AsyncStatus.Error)throw op.ErrorCode;
   if(op.Status==AsyncStatus.Canceled)throw new OperationCanceledException();
  }
  static InMemoryRandomAccessStream Input(Stream f,Func<bool> stop){
   if(f.Length<1||f.Length>128L<<20)throw new InvalidDataException(Lang.T("ファイルは128 MiBまでです。","File limit is 128 MiB."));
   var r=new InMemoryRandomAccessStream();
   try{
    f.Position=0;
    using(var w=new DataWriter(r)){
     var block=new byte[(int)Math.Min(f.Length,1048576)];
     while(f.Position<f.Length){
      if(stop!=null&&stop())throw new OperationCanceledException();
      int n=f.Read(block,0,block.Length);if(n==0)throw new EndOfStreamException();
      w.WriteBytes(n==block.Length?block:block.Take(n).ToArray());
      var save=w.StoreAsync();Finish(save);if(save.GetResults()!=n)throw new IOException();
     }
     w.DetachStream();
    }
    r.Seek(0);return r;
   }catch{r.Dispose();throw;}
  }
  internal static PdfSource LoadPdf(BinaryReader reader,int length,out int count){
   var input=new InMemoryRandomAccessStream();
   using(var writer=new DataWriter(input)){
    while(length>0){
     int n=Math.Min(length,1048576);var bytes=reader.ReadBytes(n);if(bytes.Length!=n)throw new EndOfStreamException();
     writer.WriteBytes(bytes);var save=writer.StoreAsync();Finish(save);if(save.GetResults()!=n)throw new IOException();length-=n;
    }
    writer.DetachStream();
   }
   input.Seek(0);var load=PdfDocument.LoadFromStreamAsync(input);Finish(load);var doc=load.GetResults();
   if(doc.PageCount<1||doc.PageCount>50000)throw Limit();
   count=(int)doc.PageCount;return new PdfSource(doc,input);
  }
  internal sealed class PdfSource{
   readonly PdfDocument document;
   readonly InMemoryRandomAccessStream stream;
   public PdfSource(PdfDocument d,InMemoryRandomAccessStream data){document=d;stream=data;}
   public byte[] Render(int page,int edge){
    lock(this)using(var pg=document.GetPage((uint)(page-1)))using(var dest=new InMemoryRandomAccessStream()){
     double w=pg.Size.Width,h=pg.Size.Height;
     if(!(w>0&&h>0)||double.IsInfinity(w+h))throw Limit();
     double scale=edge/Math.Max(w,h);
     var opts=new PdfPageRenderOptions{DestinationWidth=(uint)Math.Max(1,Math.Round(w*scale)),DestinationHeight=(uint)Math.Max(1,Math.Round(h*scale))};
     var render=pg.RenderToStreamAsync(dest,opts);Finish(render);render.GetResults();
     if(dest.Size<1||dest.Size>64UL<<20)throw Limit();
     dest.Seek(0);using(var reader=new DataReader(dest)){
      var load=reader.LoadAsync((uint)dest.Size);Finish(load);var bytes=new byte[load.GetResults()];reader.ReadBytes(bytes);
      GC.KeepAlive(stream);return bytes;
     }
    }
   }
  }
  static int U24(byte[] data,int at){return data[at]|data[at+1]<<8|data[at+2]<<16;}
  static int[] Timing(Stream f,int count,bool webp){
   var result=Enumerable.Repeat(100,count).ToArray();
   if(!webp)return result;
   f.Position=12;var buf=new byte[24];int i=0;
   while(i<count&&f.Position+24<=f.Length){
    long pos=f.Position;if(f.Read(buf,0,24)!=24)break;
    uint len=BitConverter.ToUInt32(buf,4);
    if(BitConverter.ToUInt32(buf,0)==0x464D4E41&&len>=16)result[i++]=Math.Max(20,Math.Min(60000,U24(buf,20)));
    long next=pos+8+len+(len&1);if(next>f.Length)break;f.Position=next;
   }
   return result;
  }
  internal static BitmapSource Motion(Stream f,bool webp){
   using(var input=Input(f,null)){
    var op=Imaging.BitmapDecoder.CreateAsync(input);Finish(op);var decoder=op.GetResults();
    int count=(int)decoder.FrameCount;
    if(count<2||count>1000)return null;
    int[] delays=Timing(f,count,webp);
    var anim=new Animation();long pixels=0;
    for(int i=0;i<count;i++){
     if(operation!=null&&operation.Stop())throw new OperationCanceledException();
     var get=decoder.GetFrameAsync((uint)i);Finish(get);var frame=get.GetResults();
     int w=(int)frame.PixelWidth,h=(int)frame.PixelHeight;CheckImage(w,h,32);
     pixels+=(long)w*h;if(pixels>24000000||i>0&&(w!=anim.frames[0].PixelWidth||h!=anim.frames[0].PixelHeight))return null;
     var read=frame.GetPixelDataAsync(Imaging.BitmapPixelFormat.Bgra8,Imaging.BitmapAlphaMode.Straight,new Imaging.BitmapTransform(),Imaging.ExifOrientationMode.IgnoreExifOrientation,Imaging.ColorManagementMode.DoNotColorManage);
     Finish(read);var data=read.GetResults().DetachPixelData();
     var b=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,data,w*4);b.Freeze();anim.frames.Add(b);anim.delays.Add(delays[i]);
    }
    clips.Add(anim.frames[0],anim);return anim.frames[0];
   }
  }
 }
}
