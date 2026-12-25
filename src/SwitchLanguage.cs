// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Windows;

public partial class Viewer {
 void RebuildLanguage(bool rescan,bool resort){
  if(!IsVisible||erased)return;
  var nextWindow=new Viewer();
  nextWindow.Topmost=Topmost;
  if(privateMode)nextWindow.TogglePrivate();
  nextWindow.activeGroup=activeGroup;nextWindow.groups=groups;nextWindow.search=search;nextWindow.unfiltered=unfiltered;
  nextWindow.worker=worker;
  nextWindow.previousAlbum=previousAlbum;
  nextWindow.previousIndex=previousIndex;
  nextWindow.previousPair=previousPair;
  nextWindow.previousFolder=previousFolder;
  nextWindow.folderSource=folderSource;
  if(pair){if(smart)nextWindow.SmartSpread();else nextWindow.Pair();}
  var bounds=full?normal:RestoreBounds;
  if(!bounds.IsEmpty){
   nextWindow.WindowStartupLocation=WindowStartupLocation.Manual;
   nextWindow.Left=bounds.Left;nextWindow.Top=bounds.Top;
   nextWindow.Width=bounds.Width;nextWindow.Height=bounds.Height;
  }
  nextWindow.WindowState=full?previous:WindowState;
  if(Application.Current!=null&&Application.Current.MainWindow==this)Application.Current.MainWindow=nextWindow;
  nextWindow.Show();
  if(full)nextWindow.Full();
  if(album!=null){
   if(!InFavorites&&(rescan||resort)){
    nextWindow.keepImage=album.files[index];
    nextWindow.Open(album.root??album.zip??album.files[index]);
   }else{
    nextWindow.welcome.Visibility=Visibility.Collapsed;
    nextWindow.album=album;nextWindow.index=index;nextWindow.ShowPage();nextWindow.Watch();
   }
  }else if(folderSource!=null)nextWindow.Open(folderSource);
  Close();
 }
}
