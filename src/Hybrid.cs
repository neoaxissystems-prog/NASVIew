// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;

public partial class Viewer {
 // Stored as base64(path), byte count and SHA-256, separated by tabs.
 Dictionary<string,string> hashes=new Dictionary<string,string>();
 static string Digest(Stream input,long size,bool zipped){
  if(size<0||size>(zipped?MaxEntry:MaxImage))return null;
  using(var sha=SHA256.Create()){
   byte[] block=new byte[65536];long total=0;int count;
   while((count=input.Read(block,0,block.Length))>0){
    total+=count;if(total>size)return null;
    sha.TransformBlock(block,0,count,block,0);
   }
   if(total!=size)return null;
   sha.TransformFinalBlock(block,0,0);
   return size+"\t"+BitConverter.ToString(sha.Hash).Replace("-","");
  }
 }
 static string Fingerprint(string id,HashSet<long> sizes){
  try{
   int split=id.IndexOf('|');
   if(split<0){
    if(sizes!=null&&!sizes.Contains(new FileInfo(id).Length))return null;
    using(var f=File.OpenRead(id))return Digest(f,f.Length,false);
   }
   using(var zip=Album.OpenZip(id.Substring(0,split))){
    var entry=zip.GetEntry(id.Substring(split+1));
    if(entry==null||(sizes!=null&&!sizes.Contains(entry.Length)))return null;
    using(var data=entry.Open())return Digest(data,entry.Length,true);
   }
  }catch{return null;}
 }
 static bool LocalFavorite(string id){
  try{
   int marker=id.IndexOf('|');string name=marker<0?id:id.Substring(0,marker);
   if(name.Length<3||name[1]!=':'||name[2]!=(char)92)return false;
   if(new DriveInfo(name.Substring(0,3)).DriveType!=DriveType.Fixed)return false;
   try{return (File.GetAttributes(name)&(FileAttributes.Offline|FileAttributes.ReparsePoint))==0;}
   catch(FileNotFoundException){return true;}catch(DirectoryNotFoundException){return true;}
  }catch{return false;}
 }
 static bool Missing(string id){
  if(!LocalFavorite(id))return false;
  int split=id.IndexOf('|');
  string path=split<0?id:id.Substring(0,split);
  try{
   File.GetAttributes(path);
   if(split<0)return false;
   using(var zip=Album.OpenZip(path))return zip.GetEntry(id.Substring(split+1))==null;
  }catch(FileNotFoundException){return true;}
   catch(DirectoryNotFoundException){return Directory.Exists(System.IO.Path.GetPathRoot(path));}
   catch{return false;}
 }
 List<string> LoadRecords(out Dictionary<string,string> map){
  var list=new List<string>();map=new Dictionary<string,string>();
  try{
   if(new FileInfo(FavoritesPath).Length>32L*1024*1024)throw new InvalidDataException();
   foreach(var line in File.ReadLines(FavoritesPath)){
    if(line.Length==0)continue;
    var parts=line.Split('\t');
    string id=Encoding.UTF8.GetString(Convert.FromBase64String(parts[0]));
    int sep=id.IndexOf('|');
    string location=sep<0?id:id.Substring(0,sep);
    if(!System.IO.Path.IsPathRooted(location)||(sep<0?!Picture(id):!ArchiveFile(location)||!Picture(id.Substring(sep+1))))
     throw new InvalidDataException();
    list.Add(id);
    long length;
    if(parts.Length==3&&long.TryParse(parts[1],out length)&&parts[2].Length==64)
     map[id]=parts[1]+"\t"+parts[2];
   }
  }catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
  return list;
 }
 List<string> ReadStars(){
  Dictionary<string,string> map;
  var list=LoadRecords(out map);hashes=map;return list;
 }
 bool UpdateStars(Func<List<string>,Dictionary<string,string>,bool> edit){
  if(privateMode||erased)return false;
  using(var gate=new Mutex(false,"Local\\NagiViewFavorites")){
   try{if(!gate.WaitOne(1500))throw new IOException();}catch(AbandonedMutexException){}
   try{
    Dictionary<string,string> map;
    var list=LoadRecords(out map);
    if(!edit(list,map))return false;
    string file=FavoritesPath;
    AtomicText(file,list.Select(s=>Convert.ToBase64String(Encoding.UTF8.GetBytes(s))+(map.ContainsKey(s)?"\t"+map[s]:"")).ToArray());
    favorites=list;hashes=map;return true;
   }finally{gate.ReleaseMutex();}
  }
 }
 bool SaveStar(string id,bool add){
  try{
   string hash=add?Fingerprint(id,null):null;
   bool done=UpdateStars((list,map)=>{
    foreach(string key in list.Where(x=>SameId(x,id)).ToArray())map.Remove(key);
    list.RemoveAll(x=>SameId(x,id));
    if(add){list.Insert(0,id);if(hash!=null)map[id]=hash;}
    return true;
   });
   if(done&&!add)RelinkGroup(id,null);return done;
  }catch{System.Windows.MessageBox.Show(this,Lang.T("お気に入りを保存できませんでした。","Could not save Favorites."),"NASVIew");return false;}
 }
 async void MigrateStars(){
  int epoch=privacyEpoch;
  var pending=favorites.Where(s=>!hashes.ContainsKey(s)).ToArray();
  for(int start=0;start<pending.Length;start+=32){
   if(privateMode||epoch!=privacyEpoch)return;
   var batch=pending.Skip(start).Take(32).Distinct().ToArray();
   var result=await Task.Run(()=>batch.ToDictionary(s=>s,s=>LocalFavorite(s)?Fingerprint(s,null):null));
   if(privateMode||epoch!=privacyEpoch)return;
   try{
    UpdateStars((list,map)=>{
     bool changed=false;
     foreach(string id in list){
      string hash;
      if(!map.ContainsKey(id)&&result.TryGetValue(id,out hash)&&hash!=null){map[id]=hash;changed=true;}
     }
     return changed;
    });
   }catch{return;}
  }
 }
 async void MatchStar(){
  string id=CurrentId();
  if(privateMode||id==null||left.Source==null||favorites.Count==0)return;
  int page=version;
  var old=favorites.FirstOrDefault(s=>SameId(s,id));
  var snapshot=hashes;
  string previous=null;
  if(old!=null)snapshot.TryGetValue(old,out previous);
  string matched=null;
  await Task.Delay(90);
  if(version!=page)return;
  string hash=await Task.Run(()=>{
   var sizes=old==null?new HashSet<long>(snapshot.Values.Select(h=>long.Parse(h.Split('\t')[0]))):null;
   if(sizes!=null&&sizes.Count==0)return null;
   string value=Fingerprint(id,sizes);
   if(value!=null&&old==null){
    foreach(var item in snapshot){
     if(item.Value==value&&Missing(item.Key)){matched=item.Key;break;}
    }
   }
   return value;
  });
  if(page!=version||hash==null||hash==previous||(old==null&&matched==null))return;
  try{
   bool changed=UpdateStars((list,map)=>{
    string key=old??matched;
    int i=list.IndexOf(key);string existing;
    map.TryGetValue(key,out existing);
    if(i<0||existing!=(old==null?hash:previous))return false;
    if(old==null){
     if(list.Any(x=>SameId(x,id)))return false;
     list[i]=id;map.Remove(key);key=id;
    }
    map[key]=hash;return true;
   });
   if(changed){
    if(old==null)RelinkGroup(matched,id);
    RefreshStars();
    if(old==null)status.Text=Lang.T("★ お気に入りの保存場所を更新しました    ","★ Updated the location in Favorites    ")+album.Label(index);
   }
  }catch{status.Text=Lang.T("お気に入りの保存場所を更新できませんでした。","Could not update the location in Favorites.");}
 }
}
