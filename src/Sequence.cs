// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Media.Imaging;
public partial class Viewer{
 // Single-track AVIF with self-contained sync samples. Never present inter frames as key frames.
 static class Sequence{
  struct Box{
   public int start,end;
   public bool valid{get{return end>start;}}
   public int Read(byte[] b,int n){
    if(n<0||n>end-start-4)throw Limit();
    return checked((int)(((uint)b[start+n]<<24)|((uint)b[start+n+1]<<16)|((uint)b[start+n+2]<<8)|b[start+n+3]));
   }
   public Box Child(byte[] b,string type,int skip=0){
    int i=start+skip;Box found=new Box();
    int boxes=0;while(i+8<=end){if(++boxes>8192)throw Limit();
     int size=Read(b,i-start);
     if(size<8||size>end-i)throw Limit();
     if(b[i+4]==type[0]&&b[i+5]==type[1]&&b[i+6]==type[2]&&b[i+7]==type[3]){
      if(found.valid)throw Limit();
      found=new Box{start=i+8,end=i+size};
     }
     i+=size;
    }
    return found;
   }
  }
  static void Put(byte[] b,int i,int v){
   b[i]=(byte)(v>>24);b[i+1]=(byte)(v>>16);b[i+2]=(byte)(v>>8);b[i+3]=(byte)v;
  }
  internal static bool Animated(Stream f,bool webp){
   if(f.Length<24||f.Length>128L<<20)return false;
   f.Position=0;var h=new byte[24];int n=f.Read(h,0,h.Length);f.Position=0;
   if(n<24)return false;
   return webp?BitConverter.ToUInt32(h,12)==0x58385056&&(h[20]&2)!=0:Encoding.ASCII.GetString(h,8,16).Contains("avis");
  }
  internal static BitmapSource Independent(Stream input){
   if(input.Length>48L<<20)return null;
   input.Position=0;var b=new BinaryReader(input).ReadBytes((int)input.Length);
   var root=new Box{end=b.Length};
   var type=root.Child(b,"ftyp");if(!type.valid||type.end>4096)return null;
   var meta=root.Child(b,"meta");var loc=meta.Child(b,"iloc",4);
   var data=root.Child(b,"mdat");var media=root.Child(b,"moov").Child(b,"trak").Child(b,"mdia");
   var head=media.Child(b,"mdhd");
   var table=media.Child(b,"minf").Child(b,"stbl");
   var timing=table.Child(b,"stts");var sizes=table.Child(b,"stsz");
   var chunks=table.Child(b,"stco");var sync=table.Child(b,"stss");
   int count=sizes.Read(b,8),scale=head.Read(b,b[head.start]==1?20:12);
   if(count<2||count>500||scale<=0||!data.valid||meta.end>1048576||loc.end-loc.start!=22||
      loc.Read(b,0)!=0||loc.Read(b,4)!=0x44000001||chunks.Read(b,4)!=1||sync.valid&&sync.Read(b,4)!=count)return null;
   int pos=chunks.Read(b,8),constant=sizes.Read(b,4);
   if(pos<data.start||pos!=loc.Read(b,14)||pos>=data.end)return null;
   var anim=new Animation();int runs=timing.Read(b,4);
   if(runs<1||runs>count)return null;
   for(int j=0;j<runs;j++){
    int n=timing.Read(b,8+j*8);int ms=(int)Math.Min(60000,Math.Max(20,Math.Round(1000d*timing.Read(b,12+j*8)/scale)));
    if(n>count-anim.delays.Count)return null;
    for(int k=0;k<n;k++)anim.delays.Add(ms);
   }
   if(anim.delays.Count!=count)return null;
   for(int j=0;j<count;j++){
    if(operation!=null&&operation.Stop())throw new OperationCanceledException();
    if(sync.valid&&sync.Read(b,8+j*4)!=j+1)return null;
    int length=constant==0?sizes.Read(b,12+j*4):constant;
    if(length<=0||length>data.end-pos||length>16<<20)return null;
    int at=meta.end;
    var img=new byte[at+8+length];
    Buffer.BlockCopy(b,0,img,0,at);
    for(int k=8;k+4<=type.end;k+=4)if(Encoding.ASCII.GetString(img,k,4)=="avis")img[k+3]=(byte)'f';
    Put(img,loc.start+14,at+8);Put(img,loc.start+18,length);
    Put(img,at,length+8);Put(img,at+4,0x6d646174);
    Buffer.BlockCopy(b,pos,img,at+8,length);pos+=length;
    using(var mem=new MemoryStream(img,false)){
     var header=BitmapFrame.Create(mem,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
     CheckImage(header.PixelWidth,header.PixelHeight,header.Format.BitsPerPixel);
     if((long)header.PixelWidth*header.PixelHeight*count>24000000||j>0&&(header.PixelWidth!=anim.frames[0].PixelWidth||header.PixelHeight!=anim.frames[0].PixelHeight))return null;
     mem.Position=0;
     var frame=BitmapFrame.Create(mem,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);frame.Freeze();
     anim.frames.Add(frame);
    }
   }
   clips.Add(anim.frames[0],anim);return anim.frames[0];
  }
 }
}
