// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using P=System.IO.Path;
public partial class Viewer{
 // VP8L literal-only fixed codes, no transforms or color cache.
 static void WebLossless(Stream output,BitmapSource source){
  int w=source.PixelWidth,h=source.PixelHeight;if(w>16384||h>16384)throw Limit();
  var b=new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0);
  var bw=new BinaryWriter(output);
  bw.Write(0x46464952);bw.Write(0);bw.Write(0x50424557);bw.Write(0x4c385056);bw.Write(0);bw.Write((byte)47);
  uint pending=0;int used=0;
  Action<int,int> put=(n,len)=>{pending|=(uint)n<<used;used+=len;while(used>=8){bw.Write((byte)pending);pending>>=8;used-=8;}};
  put(w-1,14);put(h-1,14);put(1,1);put(0,3);put(0,3);
  for(int c=0;c<4;c++){
   put(0,1);put(8,4);
   for(int k=0;k<12;k++)put(k==2||k==11?1:0,3);
   put(0,1);for(int j=0;j<256;j++)put(1,1);if(c==0)put(0,24);
  }
  put(1,1);put(0,3);
  byte[] rev=new byte[256],row=new byte[w*4];
  for(int j=0;j<256;j++)for(int k=0;k<8;k++)rev[j]=(byte)(rev[j]*2+((j>>k)&1));
  for(int y=0;y<h;y++){
   b.CopyPixels(new Int32Rect(0,y,w,1),row,row.Length,0);
   for(int x=0;x<row.Length;x+=4){put(rev[row[x+1]],8);put(rev[row[x+2]],8);put(rev[row[x]],8);put(rev[row[x+3]],8);}
  }
  if(used>0)bw.Write((byte)pending);
  int size=(int)output.Position-20;if((size&1)!=0)bw.Write((byte)0);
  long end=output.Position;output.Position=4;bw.Write((int)end-8);output.Position=16;bw.Write(size);output.Position=end;
 }
 static void ConvertOne(string path,string folder,string ext){
  SaveConverted(new Album{files=new[]{path}}.DecodeAt(0,false),path,folder,ext);
 }
 static void SaveConverted(BitmapSource bitmap,string path,string folder,string ext){
  string stem=P.GetFileNameWithoutExtension(path);
  if(string.IsNullOrWhiteSpace(stem)||stem.IndexOfAny(P.GetInvalidFileNameChars())>=0||stem=="."||stem=="..")throw new InvalidDataException();
  string dest=P.Combine(folder,stem+"."+ext);
  bool mine=false;
  try{
   using(var stream=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    mine=true;
    if(ext=="webp")WebLossless(stream,bitmap);
    else{
     BitmapEncoder enc=ext=="jpg"?(BitmapEncoder)new JpegBitmapEncoder{QualityLevel=92}:new PngBitmapEncoder();
     enc.Frames.Add(BitmapFrame.Create(bitmap));enc.Save(stream);
    }
   }
  }catch{if(mine)try{File.Delete(dest);}catch{}throw;}
 }
 void Batch(){
  StopSlides();
  var d=new OpenFileDialog{Multiselect=true,Filter=Lang.T("画像","Images")+"|"+string.Join(";",formats.Select(x=>"*"+x))};
  if(d.ShowDialog(this)!=true)return;
  ConvertList(d.FileNames,null,null);
 }
 void BatchSelection(int[] ids){
  var book=Subset(album.files);ConvertList(ids.Select(i=>ShortName(book.files[i])).ToArray(),book,ids);
 }
 void ConvertList(string[] files,Album book,int[] ids){
  using(var f=new System.Windows.Forms.FolderBrowserDialog{Description=Lang.T("保存先","Output folder")}){
   if(f.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
   string folder=f.SelectedPath;
   var w=PanelWindow(Lang.T("一括変換","Batch convert"),520,355);
   var box=new StackPanel{Margin=new Thickness(16)};w.Content=box;
   var label=new TextBlock{Text=files.Length+" → "+folder,TextTrimming=TextTrimming.CharacterEllipsis};
   box.Children.Add(label);
   var combo=new ComboBox{ItemsSource=new[]{"JPEG 92%","PNG","WebP • "+Lang.T("可逆・容量大","Lossless, large files")},SelectedIndex=0,Margin=new Thickness(0,10,0,8)};
   box.Children.Add(combo);
   box.Children.Add(new TextBlock{Text=Lang.T("同名ファイルはスキップします。静止画のみ。","Existing files are skipped. Still images only.")});
   bool busy=false,cancel=false;
   var start=Tool(Lang.T("開始","Start"),()=>{});box.Children.Add(start);
   var errors=new ListBox{Height=94};box.Children.Add(errors);
   w.Closing+=(s,e)=>{if(busy){cancel=true;e.Cancel=true;}};
   start.Click+=async(s,e)=>{
    if(busy){cancel=true;return;}
    busy=true;combo.IsEnabled=false;start.Content=Lang.T("中止","Cancel");
    string ext=new[]{"jpg","png","webp"}[combo.SelectedIndex];
    int ok=0;
    for(int j=0;j<files.Length;j++){
     string file=files[j];
     if(cancel)break;
     label.Text=(ok+errors.Items.Count+1)+" / "+files.Length+"   "+P.GetFileName(file);
     try{int pos=j;await Task.Run(()=>{if(book==null)ConvertOne(file,folder,ext);else SaveConverted(book.DecodeAt(ids[pos],false),file,folder,ext);});ok++;}
     catch(Exception ex){errors.Items.Add(P.GetFileName(file)+"  "+ex.Message);}
    }
    busy=false;label.Text=Lang.T("保存済み ","Saved ")+ok+" / "+files.Length;start.Visibility=Visibility.Collapsed;
   };
   w.ShowDialog();
  }
 }
}
