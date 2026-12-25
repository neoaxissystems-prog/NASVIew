// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

internal static class NativeSafety {
 [DllImport("kernel32.dll",SetLastError=true)]
 static extern bool SetDefaultDllDirectories(uint flags);
 public static bool Initialize(){
  try{return SetDefaultDllDirectories(0x800);}catch(EntryPointNotFoundException){return false;}
 }
 [StructLayout(LayoutKind.Sequential)]
 struct Identity {
  public uint attributes,createdLow,createdHigh,accessLow,accessHigh,writeLow,writeHigh,volume,high,low,links,idHigh,idLow;
 }
 [DllImport("kernel32.dll",SetLastError=true)]
 static extern bool GetFileInformationByHandle(SafeFileHandle handle,out Identity id);
 public static string Stamp(FileStream f){
  Identity id;
  if(!GetFileInformationByHandle(f.SafeFileHandle,out id))throw new IOException(Lang.T("ファイルを確認できません。","Could not verify the file."));
  return string.Join("-",new uint[]{id.volume,id.idHigh,id.idLow,id.createdHigh,id.createdLow,id.writeHigh,id.writeLow,id.high,id.low});
 }
 public static void CheckSource(string path,string stamp){
  if(string.IsNullOrEmpty(stamp)||(File.GetAttributes(path)&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0)
   throw new IOException(Lang.T("通常の画像ファイルのみ操作できます。","This action is only available for regular image files."));
  using(var f=File.OpenRead(path))if(stamp!=Stamp(f))throw new IOException(Lang.T("表示後にファイルが変更されました。開き直してください。","The file has changed since it was displayed. Open it again."));
 }
}
