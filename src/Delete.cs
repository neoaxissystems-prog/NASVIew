// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Runtime.InteropServices;
using IOPath=System.IO.Path;

public partial class Viewer {
 bool confirmDelete=true,deleting;
 int displayed=-1;
 bool CanDelete(){
  return !overview && !InFavorites && !deleting && displayed==version && album!=null && !album.Archived(index) && left.Source!=null;
 }
 void DeleteCurrent(){
  DeleteImage(path=>MessageBox.Show(this,(pair&&right.Source!=null?(RightFirst?Lang.T("見開きの右側の画像","Move the right image"):Lang.T("見開きの左側の画像","Move the left image")):Lang.T("この画像","Move this image"))+Lang.T("をごみ箱へ移しますか？\n\n"," to the Recycle Bin?\n\n")+path,
    Lang.T("削除の確認","Confirm deletion"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes,Recycle);
 }
 void DeleteImage(Func<string,bool> confirm,Action<string> recycle){
  if(!CanDelete())return;
  StopSlides();deleting=true;
  var a=album;int i=index,v=version;
  string path=a.files[i];
  try{
   if(confirmDelete&&!confirm(path))return;
   if(v!=version)return;
   var attr=File.GetAttributes(path);
   if((attr&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0 ||
      new DriveInfo(IOPath.GetPathRoot(path)).DriveType!=DriveType.Fixed)
    throw new IOException(Lang.T("ローカル固定ドライブの通常ファイルのみ対象です。","Only regular files on local fixed drives can be moved to the Recycle Bin."));
   NativeSafety.CheckSource(path,displayedStamp);
   recycle(path);
   if(!privateMode&&favorites.Any(s=>SameId(s,path)))SaveStar(path,false);
   if(v!=version)return;
   StopClip();++version;
   if(unfiltered!=null)unfiltered=unfiltered.Where(x=>x!=path).ToArray();
   var remaining=a.files.Where((name,n)=>n!=i).ToArray();
   left.Source=right.Source=null;
   if(remaining.Length==0&&unfiltered!=null){remaining=unfiltered;ResetSearch();}
   if(remaining.Length==0){
    emptyDirect=folderSource==null;if(folderSource==null)folderSource=IOPath.GetDirectoryName(path);album=null;SyncThumbs();index=0;Title="NASVIew";notice.Text="";
    welcome.Visibility=Visibility.Visible;RefreshHints();RefreshStars();status.Text=Lang.T("フォルダー内の画像はありません。","This folder has no more images.");
   }else{
    album=new Album{files=remaining,root=a.root};index=Math.Min(i,remaining.Length-1);ShowPage();
   }
  }catch(Exception err){
   MessageBox.Show(this,Lang.T("ごみ箱へ移動できませんでした。\n","Could not move the file to the Recycle Bin.\n")+path+"\n"+err.Message,"NASVIew",MessageBoxButton.OK,MessageBoxImage.Warning);
  }finally{deleting=false;}
 }

 // IFileOperation slots in Windows SDK order. Unused slots are placeholders.
 [ComImport,Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface FileOps{
  void Advise();void Unadvise();void SetOperationFlags(uint flags);
  void SetProgressMessage();void SetProgressDialog();void SetProperties();void SetOwnerWindow(IntPtr owner);
  void ApplyPropertiesToItem();void ApplyPropertiesToItems();void RenameItem();void RenameItems();
  void MoveItem();void MoveItems();void CopyItem();void CopyItems();
  void DeleteItem(IntPtr item,IntPtr sink);void DeleteItems();void NewItem();
  void PerformOperations();
  void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)]out bool aborted);
 }
 [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,PreserveSig=false)]
 static extern void SHCreateItemFromParsingName(string path,IntPtr context,ref Guid iid,out IntPtr item);
 void Recycle(string path){
  var op=(FileOps)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("3AD05575-8857-4850-9277-11B85BDB8E09")));
  IntPtr item=IntPtr.Zero;
  try{
   var iid=new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");
   SHCreateItemFromParsingName(path,IntPtr.Zero,ref iid,out item);
   op.SetOwnerWindow(new System.Windows.Interop.WindowInteropHelper(this).Handle);
   // RECYCLEONDELETE | EARLYFAILURE | NOERRORUI | NOCONFIRMATION | SILENT
   op.SetOperationFlags(0x80000|0x100000|0x400|0x10|4);
   op.DeleteItem(item,IntPtr.Zero);op.PerformOperations();
   bool aborted;op.GetAnyOperationsAborted(out aborted);
   if(aborted||File.Exists(path))throw new IOException(Lang.T("操作が完了しませんでした。","The operation did not finish."));
  }finally{
   if(item!=IntPtr.Zero)Marshal.Release(item);
   Marshal.ReleaseComObject(op);
  }
 }
}
