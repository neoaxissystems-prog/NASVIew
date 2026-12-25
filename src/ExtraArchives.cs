// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Text;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using P=System.IO.Path;

public partial class Viewer {
 static bool External(string p){return p.EndsWith(".7z",StringComparison.OrdinalIgnoreCase)||p.EndsWith(".rar",StringComparison.OrdinalIgnoreCase)||p.EndsWith(".cbr",StringComparison.OrdinalIgnoreCase);}
 static bool ArchiveFile(string p){return p.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)||p.EndsWith(".cbz",StringComparison.OrdinalIgnoreCase)||External(p);}
 sealed class EncryptedBook:IOException{}
 [ThreadStatic] static Func<string,bool,string> askKey;
 string AskKey(string path,bool retry){
  var w=PanelWindow(Lang.T("書庫のパスワード","Archive password"),445,230);
  var panel=new StackPanel{Margin=new Thickness(22)};
  panel.Children.Add(new TextBlock{Text=(retry?Lang.T("再入力してください  ","Try again  "):"")+P.GetFileName(path),TextTrimming=TextTrimming.CharacterEllipsis});
  var input=new PasswordBox{Margin=new Thickness(0,15,0,15),MaxLength=512,Padding=new Thickness(6)};
  panel.Children.Add(input);
  var ok=Tool(Lang.T("開く","Open"),()=>w.DialogResult=true);
  ok.IsDefault=true;panel.Children.Add(ok);w.Content=panel;w.Loaded+=(s,e)=>input.Focus();
  return w.ShowDialog()==true?input.Password:null;
 }
 sealed class Engine {
  static string Prepare(){
   var dir=P.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"7-Zip");
   if(!P.IsPathRooted(dir)||!File.Exists(P.Combine(dir,"7z.exe"))||!File.Exists(P.Combine(dir,"7z.dll")))
    throw Guard("この書庫には 7-Zip x64 が必要です。Program Files の 7-Zip にインストールしてください。","Install 7-Zip x64 under Program Files in the 7-Zip folder to open this archive.");
   return dir;
  }
  static Process Start(ProcessStartInfo psi){
   try{return Process.Start(psi);}catch(System.ComponentModel.Win32Exception){throw Guard("書庫の読み取りツールを起動できません。端末の実行制限を確認してください。","Archive reader unavailable. Check application restrictions.");}
  }
  public static MemoryStream Run(string path,string name,string password,long max,Func<bool> cancelled,string[] more=null){
   var request=operation;
   Func<bool> stop=()=>cancelled()||(request!=null&&request.Stop());
   if(stop())throw new OperationCanceledException();
   var dir=Prepare();
   string format=path.EndsWith(".7z",StringComparison.OrdinalIgnoreCase)?"7z":External(path)?"rar":"zip";
   if(format=="rar"){
    using(var check=File.OpenRead(path)){
     byte[] sig=new byte[8];if(check.Read(sig,0,8)!=8||sig[0]!=82||sig[1]!=97||sig[2]!=114||sig[3]!=33)throw Limit();
     if(sig[6]==1)format="rar5";
    }
   }
   var report=request==null?null:request.Progress;
   string args=(name==null?"l -slt -ba":report==null?"x -so -y -bsp0":"x -so -y -bsp2")+" -t"+format+" -sccUTF-8 -spd -ssc -mmt=2 -- \""+path+"\""+(name==null?"":" \""+name+"\"");
   if(more!=null)foreach(var item in more)args+=" \""+item+"\"";
   if(report!=null)report(0);
   var psi=new ProcessStartInfo(P.Combine(dir,"7z.exe"),args){WorkingDirectory=dir,CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,RedirectStandardInput=true};
   if(stop())throw new OperationCanceledException();
   using(var proc=Start(psi)){
    if(request!=null&&request.Background)try{proc.PriorityClass=ProcessPriorityClass.BelowNormal;}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
    var data=new MemoryStream(name==null?0:more!=null?(int)max:(int)Math.Min(max,8388608L));
    try{
     int timedOut=0;
     var watch=Stopwatch.StartNew();
     var errors=System.Threading.Tasks.Task.Run(()=>{
      var buf=new char[2048];int n,digits=0;var msg=new StringBuilder();
      while((n=proc.StandardError.Read(buf,0,buf.Length))>0){
       if(msg.Length<8192)msg.Append(buf,0,n);
       if(report!=null)for(int j=0;j<n;j++){
        char c=buf[j];
        if(c>='0'&&c<='9')digits=Math.Min(101,digits*10+c-'0');
        else{if(c=='%'&&digits<=100)report(digits);digits=0;}
       }
      }
      return msg.ToString();
     });
     // Poll even while stdout is silent during a solid prefix or header read.
     using(var timer=new System.Threading.Timer(_=>{
      try{
       if(proc.HasExited)return;
       bool timeout=watch.ElapsedMilliseconds>=60000;
       if(timeout)System.Threading.Interlocked.Exchange(ref timedOut,1);
       if(timeout||stop())proc.Kill();
      }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
     },null,45,45)){
      try{
       if(password!=null){var key=Encoding.UTF8.GetBytes(password+"\n");try{proc.StandardInput.BaseStream.Write(key,0,key.Length);}finally{Array.Clear(key,0,key.Length);}}
       proc.StandardInput.Close();
      }catch(IOException){}
      var output=proc.StandardOutput.BaseStream;byte[] chunk=new byte[65536];int k;
      while((k=output.Read(chunk,0,chunk.Length))>0){
       if(stop())throw new OperationCanceledException();
       if(data.Length+k>max)throw Limit();
       if(data.Length+k>data.Capacity&&max<2L*data.Capacity)data.Capacity=(int)max;
       data.Write(chunk,0,k);
      }
      proc.WaitForExit();
      string err=errors.GetAwaiter().GetResult();
      if(stop())throw new OperationCanceledException();
      if(timedOut!=0)throw new InvalidDataException(Lang.T("書庫の読み込みが60秒を超えました。","Archive read timed out after 60 seconds."),new TimeoutException());
      if(proc.ExitCode!=0){
       if(err.IndexOf("password",StringComparison.OrdinalIgnoreCase)>=0||err.Contains("encrypted")||
          (name==null&&Encoding.UTF8.GetString(data.GetBuffer(),0,(int)Math.Min(256,data.Length)).Contains("Enter password")))throw new EncryptedBook();
       throw Guard("書庫を読み取れません。破損や形式を確認してください。","Cannot read archive. Check its format and integrity.");
      }
      data.Position=0;return data;
     }
    }catch{try{if(!proc.HasExited)proc.Kill();}catch{}data.Dispose();throw;}
   }
  }
 }
 sealed class PageEntry {
  public string Name,Block;
  public int Ordinal,Depth;
  public bool Solid,Encrypted;
  public long Length;
  public DateTimeOffset LastWriteTime;
  public Func<Stream> Open;
 }
 static MemoryStream Unpack(PageEntry entry){
  if(entry==null||entry.Length<1||entry.Length>MaxEntry)throw Limit();
  return (MemoryStream)entry.Open();
 }
 sealed class Book:IDisposable {
  public string Stamp,Password;
  public readonly List<PageEntry> Order=new List<PageEntry>();
  ZipArchive zip;
  readonly Dictionary<string,PageEntry> pages=new Dictionary<string,PageEntry>(StringComparer.Ordinal);
  public void Dispose(){if(zip!=null)zip.Dispose();}
  public string[] Names(){return pages.Keys.ToArray();}
  public PageEntry GetEntry(string name){
   if(zip!=null){
    var e=zip.GetEntry(name);
    return e==null?null:new PageEntry{Length=e.Length,LastWriteTime=e.LastWriteTime,Open=()=>Unpack(e)};
   }
   PageEntry entry;pages.TryGetValue(name,out entry);return entry;
  }
  public static Book Read(string path){
   if(!External(path))try{return new Book{zip=CheckedZip(path)};}catch(EncryptedBook){}
   return ExternalRead(path,()=>false);
  }
  static readonly object gate=new object();
  static Dictionary<string,Book> cache=new Dictionary<string,Book>();
  static Dictionary<string,string> keys=new Dictionary<string,string>();
  public static void Clear(){lock(gate){cache=new Dictionary<string,Book>();keys=new Dictionary<string,string>();}}
  public static Book ExternalRead(string path,Func<bool> cancelled){
   using(var f=File.OpenRead(path)){
    string stamp=NativeSafety.Stamp(f),id=path+"|"+stamp;
    string password=null;Book existing;Dictionary<string,Book> scope;
    lock(gate){scope=cache;if(cache.TryGetValue(id,out existing))return existing;keys.TryGetValue(id,out password);}
    for(int attempt=0;;attempt++){
     try{
      var book=new Book{Stamp=stamp};
      book.List(f,path,password,cancelled);
      lock(gate){
       if(scope!=cache||cancelled())throw new OperationCanceledException();
       if(cache.Count>=8||cache.Values.Sum(b=>b.pages.Count)+book.pages.Count>80000)cache.Clear();
       cache[id]=book;if(password!=null)keys[id]=password;
      }
      return book;
     }catch(EncryptedBook){
      if(askKey==null||attempt>=3)throw Guard("パスワードが必要です。書庫を直接開いてください。","Password required. Open the archive directly.");
      password=askKey(path,attempt>0);
      if(password==null)throw new ZipSkipped(Lang.T("書庫をスキップしました。","Archive skipped."));
     }
    }
   }
  }
  MemoryStream Extract(string path,string name,string key,long length,Func<bool> cancelled){
   if(length<=0||length>MaxEntry)throw Guard("この画像は空か、展開後に256 MiBを超えています。","Empty image or larger than 256 MiB.");
   using(var f=File.OpenRead(path)){
    if(NativeSafety.Stamp(f)!=Stamp)throw Limit();
    var m=Engine.Run(path,name,key,length,cancelled);
    if(m.Length!=length){m.Dispose();throw Limit();}
    return m;
   }
  }
  void List(FileStream f,string path,string key,Func<bool> cancelled){
   Password=key;
   int count=0,depth=0;long total=0,largest=0,ratio=0;
   string prior=null;bool rar=path.EndsWith(".rar",StringComparison.OrdinalIgnoreCase)||path.EndsWith(".cbr",StringComparison.OrdinalIgnoreCase);
   bool seven=path.EndsWith(".7z",StringComparison.OrdinalIgnoreCase);
   PageEntry check=null;
   using(var raw=Engine.Run(path,null,key,64L<<20,cancelled))
   using(var reader=new StreamReader(raw,new UTF8Encoding(false,true))){
    string line;DateTimeOffset fallback=File.GetLastWriteTimeUtc(path);
    while((line=reader.ReadLine())!=null){
     if(!line.StartsWith("Path = ",StringComparison.Ordinal))continue;
     if(cancelled())throw new OperationCanceledException();
     string name=line.Substring(7);long length=-1,packed=0;bool encrypted=false,dir=false,solid=false;string block=null;
     DateTimeOffset date=fallback;
     while(!string.IsNullOrEmpty(line=reader.ReadLine())){
      if(line.StartsWith("Size = ")&&!long.TryParse(line.Substring(7),out length))throw Limit();
      if(line.StartsWith("Packed Size = "))long.TryParse(line.Substring(14),out packed);
      if(line.StartsWith("Modified = ")){DateTimeOffset parsed;if(DateTimeOffset.TryParse(line.Substring(11),out parsed))date=parsed;}
      if(line=="Encrypted = +")encrypted=true;
      if(line=="Folder = +")dir=true;
      if(line=="Solid = +")solid=true;
      int number;
      if(seven&&line.StartsWith("Block = ")&&int.TryParse(line.Substring(8),out number)&&number>=0)block=line.Substring(8);
     }
     if(++count>MaxEntries||length<0||length>long.MaxValue-total)throw Limit();
     total+=length;
     if(rar&&!dir)block=solid&&prior!=null?prior:count.ToString();
     if(!dir){
      depth=prior!=null&&prior==block?depth+1:0;
      prior=block;
     }
     if(dir||!Picture(name)||name.StartsWith("__MACOSX\\"))continue;
     if(name.Length>4096||name.Any(char.IsControl)||name.IndexOfAny(new[]{'"','|','*','?',':'})>=0||pages.ContainsKey(name))throw Limit();
     largest=Math.Max(largest,length);
     if(packed>0)ratio=Math.Max(ratio,length/packed);
     var page=new PageEntry{Length=length,LastWriteTime=date,Open=()=>Extract(path,name,key,length,()=>false)};
     page.Name=name;page.Block=block;page.Ordinal=Order.Count;page.Depth=depth;page.Encrypted=encrypted;
     if(block!=null&&Order.Count>0&&Order[Order.Count-1].Block==block){
      page.Solid=true;Order[Order.Count-1].Solid=true;
     }
     Order.Add(page);pages.Add(name,page);
     if(encrypted&&(check==null||length<check.Length))check=page;
    }
   }
   ReviewZip(f,total,count,largest,ratio);
   if(check!=null){
    if(string.IsNullOrEmpty(key))throw new EncryptedBook();
    using(check.Open()){}
   }
  }
 }
}

