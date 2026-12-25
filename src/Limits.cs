// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Windows;

public partial class Viewer {
 const long MaxEntry=256L<<20,MaxImage=256L<<20;
 const int MaxEntries=400000;
 static InvalidDataException Limit(){
  return new InvalidDataException(Lang.T("ZIP の目次またはデータが不正です。分割 ZIP には対応していません。","Invalid ZIP directory or data. Split archives are unsupported."));
 }
 static InvalidDataException Guard(string ja,string en){return new InvalidDataException(Lang.T(ja,en));}
 const string ZipDefaults="32,64,200000,128,500";
 static readonly int[] ZipMax={1048576,1048576,MaxEntries,256,100000};
 static volatile int[] zipLimits=ParseZip(ZipDefaults);
 static int[] ParseZip(string raw){
  var fields=raw.Split(',');
  if(fields.Length!=ZipMax.Length)throw new InvalidDataException();
  var values=new int[fields.Length];
  for(int i=0;i<values.Length;i++)
   if(!int.TryParse(fields[i],out values[i])||values[i]<1||values[i]>ZipMax[i])throw new InvalidDataException();
  return values;
 }
 sealed class ZipSkipped:IOException{internal ZipSkipped(string message):base(message){}}
 sealed class ZipQuestion:IOException{
  internal readonly string Key;
  internal ZipQuestion(string key,string message):base(message){Key=key;}
 }
 // Never persist approvals. A new open, changed identity or changed limits requires a new decision.
 static volatile System.Collections.Concurrent.ConcurrentDictionary<string,bool> choices=new System.Collections.Concurrent.ConcurrentDictionary<string,bool>();
 static void ForgetZip(){Book.Clear();choices=new System.Collections.Concurrent.ConcurrentDictionary<string,bool>();}
 [ThreadStatic] static Func<ZipQuestion,bool> decideZip;
 bool AskZip(ZipQuestion q){
  return MessageBox.Show(this,q.Message,"NASVIew — ZIP",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;
 }
 Album ScanWithConsent(string path,int limit,bool includeZip,Func<bool> cancelled,string[] route=null){
  var prior=decideZip;askKey=(p,retry)=>Dispatcher.Invoke(new Func<string>(()=>cancelled()||!IsVisible?null:AskKey(p,retry)));
  try{
   decideZip=q=>Dispatcher.Invoke(new Func<bool>(()=>!cancelled()&&IsVisible&&AskZip(q)));
   if(route!=null)return InsideBook(path,route,cancelled);return Album.Scan(path,limit,includeZip,cancelled);
  }finally{decideZip=prior;askKey=null;}
 }
 static void ReviewZip(Stream file,long total,int count,long largest,long ratio){
  int[] caps=zipLimits;
  long[] values={file.Length,total,count,largest,ratio};
  long[] units={1L<<30,1L<<30,1,1L<<20,1};
  string[] labels={Lang.T("書庫容量","Archive size"),Lang.T("展開後の合計","Total unpacked"),Lang.T("項目数","Entries"),Lang.T("最大画像","Largest image"),Lang.T("最大展開比率","Max expansion")};
  string[] suffix={" GiB"," GiB",""," MiB","×"};
  var notes=new List<string>();
  for(int i=0;i<values.Length;i++){
   if(values[i]<=units[i]*caps[i])continue;
   decimal amount=values[i]/(decimal)units[i];
   string actual=amount.ToString("0.##");
   if(Math.Round(amount,2)<=caps[i])actual=amount.ToString("0.##########");
   notes.Add(labels[i]+"  "+actual+suffix[i]+" > "+caps[i]+suffix[i]);
  }
  if(notes.Count==0)return;
  if(largest>MaxEntry)notes.Add(Lang.T("256 MiBを超える画像自体は表示できません。ほかの画像は閲覧できます。","Images over 256 MiB cannot be displayed. Other images remain available."));
  var scope=choices;
  var physical=file as FileStream;string label=physical==null?"Nested ZIP":physical.Name;
  string key=label+"|"+(physical==null?Guid.NewGuid().ToString():NativeSafety.Stamp(physical).ToString())+"|"+string.Join(",",values)+"|"+string.Join(",",caps);
  bool allowed;
  if(!scope.TryGetValue(key,out allowed)){
   var q=new ZipQuestion(key,label+"\n\n"+string.Join("\n",notes)+"\n\n"+Lang.T("設定上限を超えています。メモリ消費が増えたり、表示に時間がかかったりする場合があります。信頼できる書庫 の場合のみ、今回だけ開きますか？\n「いいえ」でこの書庫 をスキップします。","Above your limits. Loading may take longer or use more memory. Open this archive once if you trust it?\nChoose No to skip this archive."));
   if(decideZip==null)throw q;
   allowed=decideZip(q);
   if(scope!=choices||caps!=zipLimits)throw new OperationCanceledException();
   scope[key]=allowed;
  }
  if(!allowed)throw new ZipSkipped(Lang.T("上限を超えた ZIP をスキップしました。","Skipped ZIP above your limits."));
 }
 static int InspectDirectory(Stream f,out long directoryOffset){
  if(f.Length<22)throw Limit();
  int size=(int)Math.Min(65557L,f.Length);
  f.Position=f.Length-size;
  var reader=new BinaryReader(f,Encoding.UTF8,true);
  byte[] tail=reader.ReadBytes(size);
  for(int i=tail.Length-22;i>=0;i--){
   if(BitConverter.ToUInt32(tail,i)!=0x06054b50||i+22+BitConverter.ToUInt16(tail,i+20)!=tail.Length)continue;
   long end=f.Length-size+i;
   long count=BitConverter.ToUInt16(tail,i+10),diskCount=BitConverter.ToUInt16(tail,i+8);
   long length=BitConverter.ToUInt32(tail,i+12),offset=BitConverter.ToUInt32(tail,i+16);
   if(BitConverter.ToUInt32(tail,i+4)!=0)throw Limit();
   if(end>=20){
    f.Position=end-20;
    if(reader.ReadUInt32()==0x07064b50){
     if(reader.ReadUInt32()!=0)throw Limit();
     long pos=reader.ReadInt64();
     if(pos<0||pos>end-76||reader.ReadUInt32()!=1)throw Limit();
     f.Position=pos;
     if(reader.ReadUInt32()!=0x06064b50||reader.ReadInt64()!=end-32-pos)throw Limit();
     reader.ReadUInt32();
     if(reader.ReadInt64()!=0)throw Limit();
     long entries=reader.ReadInt64(),all=reader.ReadInt64(),bytes=reader.ReadInt64(),start=reader.ReadInt64();
     if(entries!=all||(count!=65535&&count!=all)||(diskCount!=65535&&diskCount!=all)||
      (length!=uint.MaxValue&&length!=bytes)||(offset!=uint.MaxValue&&offset!=start))throw Limit();
     count=diskCount=all;length=bytes;offset=start;end=pos;
    }
   }
   if(count<0||diskCount!=count||offset<0||length<0||offset>end||length!=end-offset)throw Limit();
   if(count>MaxEntries||length>(64L<<20))throw Guard("目次の処理限界を超えています（40万項目・64 MiBまで）。","Directory exceeds the processing ceiling (400,000 entries or 64 MiB).");
   f.Position=offset;
   // Stream the fixed headers; names and extra fields stay in the archive.
   if(count*46>length)throw Limit();
   byte[] directory=new byte[46];
   int at=0;
   for(int k=0;k<count;k++){
    if(at+46>length)throw Limit();
    int read=0;
    while(read<46){int n=f.Read(directory,read,46-read);if(n==0)throw Limit();read+=n;}
    if(BitConverter.ToUInt32(directory,0)!=0x02014b50)throw Limit();
    int name=BitConverter.ToUInt16(directory,28);
    if(name==0||name>4096||BitConverter.ToUInt16(directory,34)!=0)throw Limit();
    if((directory[8]&1)!=0)throw new EncryptedBook();
    int extra=name+BitConverter.ToUInt16(directory,30)+BitConverter.ToUInt16(directory,32);
    at+=46+extra;
    if(at>length)throw Limit();
    // Small reads keep FileStream buffering sequential for large entry counts.
    while(extra>0){int n=f.Read(directory,0,Math.Min(extra,directory.Length));if(n==0)throw Limit();extra-=n;}
   }
   if(at!=length)throw Limit();
   directoryOffset=offset;f.Position=0;return (int)count;
  }
  throw Limit();
 }
 static ZipArchive CheckedZip(string path){
  var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
  ZipArchive z=null;
  try{
   long offset;int count=InspectDirectory(f,out offset);
   z=new ZipArchive(f,ZipArchiveMode.Read,false,Encoding.GetEncoding(932));
   ValidateZip(z,count,f);
   return z;
  }catch{if(z!=null)z.Dispose();f.Dispose();throw;}
 }
 static void ValidateZip(ZipArchive z,int count,Stream file){
  if(z.Entries.Count!=count)throw Limit();
  long total=0,largest=0,ratio=0;
  var names=new HashSet<string>(StringComparer.Ordinal);
  long fileLength=file.Length;
  foreach(var entry in z.Entries){
   long size=entry.Length,packed=entry.CompressedLength;
   if(size<0||size>long.MaxValue-total||packed<0||packed>fileLength)throw Limit();
   total+=size;
   if(!Picture(entry.FullName))continue;
   if(!names.Add(entry.FullName)||entry.FullName.Any(char.IsControl))throw Guard("画像名が重複しているか無効です。","Duplicate or invalid image name.");
   if(size>0&&packed==0)throw Limit();
   largest=Math.Max(largest,size);
   if(size>1048576)ratio=Math.Max(ratio,1+(size-1)/packed);
  }
  ReviewZip(file,total,count,largest,ratio);
 }
 static MemoryStream Unpack(ZipArchiveEntry entry){
  if(entry==null||entry.Length<1)throw Limit();
  if(entry.Length>MaxEntry)throw Guard("この画像は展開後に256 MiBを超えるため表示できません。次の画像に進めます。","This image exceeds 256 MiB unpacked. You can move to the next image.");
  var m=new MemoryStream((int)Math.Min(entry.Length,8388608L));
  try{
   using(var input=entry.Open()){
    byte[] buffer=new byte[65536];int n;
    while((n=input.Read(buffer,0,buffer.Length))>0){
     if(m.Length+n>entry.Length)throw Limit();
     if(m.Length+n>m.Capacity&&entry.Length<m.Capacity*2L)m.Capacity=(int)entry.Length;     m.Write(buffer,0,n);
    }
   }
   if(m.Length!=entry.Length)throw Limit();
   m.Position=0;return m;
  }catch{m.Dispose();throw;}
 }
 static void CheckImage(int w,int h,int bits){
  long pixels=(long)w*h;
  if(w<=0||h<=0||w>65535||h>65535||pixels>80000000||pixels*Math.Max(4,(bits+7)/8)>(384L<<20))
   throw new InvalidDataException(Lang.T("画像が大きすぎます。","This image is too large."));
 }
}
