// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Threading.Tasks;
public partial class Viewer{
 DispatcherTimer positionTimer;
 int savedToken=-1;
 void SchedulePosition(){
  if(!resume||privateMode||erased||album==null||album.favorites||(album.root==null&&album.zip==null))return;
  if(positionTimer==null){
   positionTimer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(5)};
   positionTimer.Tick+=(s,e)=>{
    if(!resume||privateMode||erased||album==null||album.favorites){positionTimer.Stop();return;}
    if(displayed!=version)return;
    positionTimer.Stop();
    if(savedToken!=version&&left.Source!=null){SavePosition();savedToken=version;}
   };
   Closed+=(s,e)=>positionTimer.Stop();
  }
  if(!positionTimer.IsEnabled)positionTimer.Start();
 }
 string[] RecoverOptions(){
  try{return ReadProfile(prefs);}
  catch(Exception e){
   var lines=ReadProfile(prefs+".bak");
   if(e is IOException&&!(e is FileNotFoundException)&&!(e is InvalidDataException))return lines;
   if(e is UnauthorizedAccessException)return lines;
   try{
    // Revalidate in case another instance completed its atomic save.
    try{return ReadProfile(prefs);}catch(UnauthorizedAccessException){return lines;}
    catch(IOException io){if(!(io is FileNotFoundException))return lines;}
    catch{}
    AtomicText(prefs,lines);
   }catch{}
   return lines;
  }
 }
 const int TabWindow=12;
 int TabStart(){return Math.Max(0,Math.Min(places.IndexOf(active)-TabWindow/2,places.Count-TabWindow));}
 void TabPicker(Button owner){
  var box=new ComboBox{IsEditable=true,IsTextSearchEnabled=true,MaxDropDownHeight=360,MinWidth=285,MaxWidth=520};
  VirtualizingPanel.SetIsVirtualizing(box,true);
  VirtualizingPanel.SetVirtualizationMode(box,VirtualizationMode.Recycling);
  var tabs=places.ToArray();
  box.ItemsSource=tabs.Select((x,i)=>(i+1)+"   "+ShortName(x.path.TrimEnd('\\'))+"   "+x.path+(x.route==null?"":" / "+string.Join("/",x.route))).ToArray();
  box.SelectedIndex=Array.IndexOf(tabs,active);
  var pop=new System.Windows.Controls.Primitives.Popup{Child=box,StaysOpen=false,PlacementTarget=owner,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
  box.DropDownClosed+=(s,e)=>{pop.IsOpen=false;int i=box.SelectedIndex;if(i>=0&&places!=null&&places.Contains(tabs[i]))SwitchTab(tabs[i]);};
  pop.IsOpen=true;box.Focus();box.IsDropDownOpen=true;
 }
 static bool BadDecode(Exception e){
  return e is InvalidDataException||e is FileFormatException||e is NotSupportedException||e is EndOfStreamException;
 }
}
