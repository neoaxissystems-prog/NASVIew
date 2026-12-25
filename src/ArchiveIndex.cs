// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.IO.Compression;
using System.Text;

public partial class Viewer {
 // A single validated index per album. The backing file is opened read-only
 // for one operation, and is never kept open between image changes.
 sealed class ArchiveIndex:Stream {
  FileStream current;
  ZipArchive parsed;
  object approval;
  string filename,stamp;
  public string Identity {get{return stamp;}}
  long offset;
  byte[] directory,digest;
  byte[] HashDirectory(){
   current.Position=offset;
   using(var sha=System.Security.Cryptography.SHA256.Create()){
    int n;
    while((n=current.Read(buffer,0,buffer.Length))>0)sha.TransformBlock(buffer,0,n,null,0);
    sha.TransformFinalBlock(buffer,0,0);
    return sha.Hash;
   }
  }
  readonly byte[] buffer=new byte[65536];
  bool SameDirectory(){
   if(digest!=null)return System.Linq.Enumerable.SequenceEqual(digest,HashDirectory());
   current.Position=offset;
   int at=0;
   while(at<directory.Length){
    int n=current.Read(buffer,0,Math.Min(buffer.Length,directory.Length-at));
    if(n==0)return false;
    int j=0;
    for(;j+8<=n;j+=8)if(BitConverter.ToInt64(buffer,j)!=BitConverter.ToInt64(directory,at+j))return false;
    for(;j<n;j++)if(buffer[j]!=directory[at+j])return false;
    at+=n;
   }
   return true;
  }
  void Reset(){
   if(parsed!=null)parsed.Dispose();
   parsed=null;directory=null;digest=null;approval=null;filename=null;stamp=null;
  }
  public T Access<T>(string path,Func<ZipArchive,T> action){
   lock(this){
    using(var file=File.OpenRead(path)){
     current=file;
     try{
      string identity=NativeSafety.Stamp(file);
      if(approval!=choices||parsed==null||path!=filename||stamp!=identity||!SameDirectory()){
       Reset();file.Position=0;
       int count=InspectDirectory(file,out offset);
       filename=path;stamp=identity;
       long bytes=file.Length-offset;
       if(bytes>2L*1024*1024)digest=HashDirectory();else{
        directory=new byte[(int)bytes];file.Position=offset;
        int at=0;while(at<directory.Length){
         int n=file.Read(directory,at,directory.Length-at);if(n==0)throw Limit();at+=n;
        }
       }
       file.Position=0;
       parsed=new ZipArchive(this,ZipArchiveMode.Read,true,Encoding.GetEncoding(932));
       ValidateZip(parsed,count,file);approval=choices;
      }
      return action(parsed);
     }catch{Reset();throw;}
     finally{if(directory==null&&digest==null)Reset();current=null;}
    }
   }
  }
  public override bool CanRead{get{return true;}}
  public override bool CanSeek{get{return true;}}
  public override bool CanWrite{get{return false;}}
  public override long Length{get{return current.Length;}}
  public override long Position{get{return current.Position;}set{current.Position=value;}}
  public override long Seek(long value,SeekOrigin origin){return current.Seek(value,origin);}
  public override int Read(byte[] target,int start,int count){return current.Read(target,start,count);}
  public override void Flush(){}
  public override void Write(byte[] data,int start,int count){throw new NotSupportedException();}
  public override void SetLength(long length){throw new NotSupportedException();}
 }
}
