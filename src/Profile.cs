// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using IOPath=System.IO.Path;

internal static class SingleWindow {
 static string name;
 static Mutex owner;
 static PipeSecurity permissions;
 static NamedPipeServerStream Server(){
  return new NamedPipeServerStream(name,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,4096,4096,permissions);
 }
 internal static bool Forward(string path){
  try{
   var sid=WindowsIdentity.GetCurrent().User;
   using(var sha=System.Security.Cryptography.SHA256.Create())
    name="NagiView-"+BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(sid.Value+"|"+Profile.Root.ToUpperInvariant()+"|"+System.Diagnostics.Process.GetCurrentProcess().SessionId)));
   bool created;
   owner=new Mutex(false,"Local\\"+name,out created);
   if(created){
    permissions=new PipeSecurity();
    permissions.AddAccessRule(new PipeAccessRule(sid,PipeAccessRights.FullControl,AccessControlType.Allow));
    permissions.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid,null),PipeAccessRights.FullControl,AccessControlType.Deny));
    var pipe=Server();
    new Thread(()=>Listen(pipe)){IsBackground=true}.Start();return false;
   }
   using(var client=new NamedPipeClientStream(".",name,PipeDirection.InOut,PipeOptions.Asynchronous,TokenImpersonationLevel.Identification)){
    client.Connect(800);
    byte[] data=System.Text.Encoding.UTF8.GetBytes(path??"");
    if(data.Length>32768)return false;
    var output=new BinaryWriter(client);output.Write(data.Length);output.Write(data);output.Flush();
    byte[] ack=new byte[1];var read=client.ReadAsync(ack,0,1);
    return read.Wait(2000)&&read.Result==1&&ack[0]==1;
   }
  }catch{return false;}
 }
 static void Listen(NamedPipeServerStream pipe){
  while(true){
   try{
    using(pipe){
     pipe.WaitForConnection();
     using(var timeout=new Timer(_=>{try{pipe.Dispose();}catch{}},null,4000,Timeout.Infinite)){
      var reader=new BinaryReader(pipe);
      int size=reader.ReadInt32();
      if(size<0||size>32768)throw new IOException();
      byte[] bytes=reader.ReadBytes(size);if(bytes.Length!=size)throw new IOException();
      var file=System.Text.Encoding.UTF8.GetString(bytes);
      if(file.Length!=0&&(!Path.IsPathRooted(file)||file.IndexOf((char)0)>=0))throw new IOException();
      var app=Application.Current;
      if(app==null)return;
      bool ok=app.Dispatcher.Invoke(()=>{var v=app.MainWindow as Viewer;return v!=null&&v.AcceptLaunch(file);});
      pipe.WriteByte((byte)(ok?1:0));pipe.Flush();
     }
    }
   }catch{}
   try{pipe=Server();}catch{return;}
  }
 }
}
public partial class Viewer {
 internal bool AcceptLaunch(string file){
  if(!IsEnabled||privateMode||erased||!IsVisible)return false;
  if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
  Activate();if(file.Length>0)Open(file);return true;
 }
 bool reuseWindow;
 const string ArchiveHeader="NASVIew Settings v1";
 static void ValidateSettings(string[] data){
  if(data.Length==37)ParseZip(data[36]);
  if(data.Length>=36)DisplayPrefs.Parse(data[35]);
  if(data.Length<34||data.Length>37||(data.Length>=35&&ReadToolbar(data[34])==null))throw new InvalidDataException();
  foreach(int i in new[]{0,1,4,6,7,8,10,11,12,13,16,18,19,23,25,26,27})
   if(data[i]!="True"&&data[i]!="False")throw new InvalidDataException();
  foreach(int i in new[]{2,3})if(!Array.Exists(keys,x=>x.ToString()==data[i]))throw new InvalidDataException();
  if(data[2]==data[3]||!System.Text.RegularExpressions.Regex.IsMatch(data[17],"^#[0-9A-Fa-f]{6}$")||
    (data[24]!="ja"&&data[24]!="en"&&data[24]!="system"))throw new InvalidDataException();
  int[,] bounds={{5,-1,int.MaxValue},{9,1,3600},{14,96,288},{15,0,3},{20,16,2048},{21,4,512},{22,0,12},{28,0,8},{29,0,8},{30,0,8},{31,0,8},{33,0,4}};
  for(int j=0;j<bounds.GetLength(0);j++)if(Bound(data[bounds[j,0]],bounds[j,1],bounds[j,2],-2)==-2)throw new InvalidDataException();
 }
 void ExportTo(string path,string[] data){
  ValidateSettings(data);
  AtomicText(path,new[]{ArchiveHeader}.Concat(data).ToArray());
 }
 string[] ImportFrom(string path){
  if(new FileInfo(path).Length>65536)throw new InvalidDataException();
  var lines=Profile.SmallFile(path);
  if(lines.Length<35||lines.Length>38||(lines[0]!=ArchiveHeader&&lines[0]!="NAS View Settings v1"&&lines[0]!="NagiView Settings v1"))throw new InvalidDataException();
  var data=lines.Skip(1).ToArray();
  ValidateSettings(data);ParseBindings(data[32]);return data;
 }
}

