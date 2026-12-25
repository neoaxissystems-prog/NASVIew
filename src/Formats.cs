// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using P=System.IO.Path;
public partial class Viewer{
 static int Big(BinaryReader r,int n){int a=0;while(n-->0)a=checked(a*256+r.ReadByte());return a;}
 static void ReadRow(BinaryReader input,byte[] row,int at,int remaining){
  while(remaining>0){int n=input.Read(row,at,remaining);if(n<=0)throw Limit();remaining-=n;at+=n;}
 }
 static BitmapSource Psd(Stream f,int edge){
  if(f.Length>MaxImage)throw Limit();
  var r=new BinaryReader(f);
  if(Big(r,4)!=0x38425053||Big(r,2)!=1)throw Limit();
  f.Position+=6;
  int planes=Big(r,2),h=Big(r,4),w=Big(r,4),bits=Big(r,2),mode=Big(r,2);
  CheckImage(w,h,32);
  if(planes>56||planes<1||bits!=8||(mode!=1&&(mode!=3||planes<3)))throw new InvalidDataException("PSD: 8-bit RGB / Grayscale");
  bool alpha=false;
  for(int j=0;j<3;j++){
   int size=Big(r,4);long end=f.Position+size;if(end>f.Length)throw Limit();
   if(j==2&&size>=6&&Big(r,4)>=2)alpha=Big(r,2)>32767;
   f.Position=end;
  }
  int pack=Big(r,2);if(pack>1)throw Limit();
  long table=f.Position,data=table+pack*2L*h*planes;
  int step=edge>0?Math.Max(1,(Math.Max(w,h)+edge-1)/edge):1;
  int dw=(w+step-1)/step,dh=(h+step-1)/step;
  var pixels=new byte[dw*dh*4];var row=new byte[w];
  int colors=mode==1?1:3;
  for(int c=0;c<Math.Min(planes,colors+(alpha?1:0));c++)
   for(int y=0;y<h;y++){
    int len=w;
    if(pack==1){f.Position=table;len=Big(r,2);table+=2;}
    f.Position=data;data+=len;if(data>f.Length)throw Limit();
    if(y%step!=0)continue;
    if(pack==0){ReadRow(r,row,0,w);}
    else{
     int x=0;
     while(f.Position<data){
      int tag=r.ReadByte();if(tag==128)continue;
      int n=tag<128?tag+1:257-tag;if(n>w-x)throw Limit();
      if(tag<128){ReadRow(r,row,x,n);}
      else{byte v=r.ReadByte();for(int k=0;k<n;k++)row[x+k]=v;}
      x+=n;
     }
     if(x!=w||f.Position!=data)throw Limit();
    }
    for(int x=0,i=y/step*dw*4;x<w;x+=step,i+=4){
     if(c==0)pixels[i+3]=255;
     if(c==colors)pixels[i+3]=row[x];
     else if(mode==1)pixels[i]=pixels[i+1]=pixels[i+2]=row[x];
     else pixels[i+2-c]=row[x];
    }
   }
  var b=BitmapSource.Create(dw,dh,96,96,PixelFormats.Bgra32,null,pixels,dw*4);b.Freeze();return b;
 }
 static bool Inner(string name){return name.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)||name.EndsWith(".cbz",StringComparison.OrdinalIgnoreCase);}
 static ZipArchive ChildBook(ZipArchiveEntry entry){
  if(entry.Length>64L<<20)throw Limit();
  var stream=Unpack(entry);
  try{
   long offset;int count=InspectDirectory(stream,out offset);if(count>50000)throw Limit();
   stream.Position=0;var book=new ZipArchive(stream,ZipArchiveMode.Read,false,System.Text.Encoding.GetEncoding(932));
   ValidateZip(book,count,stream);return book;
  }catch{stream.Dispose();throw;}
 }
}
