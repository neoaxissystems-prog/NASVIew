// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

public partial class Viewer {
 Border prevHint,nextHint;
 int pressedEdge,pressVersion;
 bool dragging;
 Point pressPoint;
 Border MakeHint(bool rightSide){
  var arrow=new Polyline{
   Points=PointCollection.Parse(rightSide?"1,1 11,11 1,21":"11,1 1,11 11,21"),
   Stroke=Brushes.White,StrokeThickness=2.5,StrokeLineJoin=PenLineJoin.Round,
   StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
   HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center
  };
  var hint=new Border{Width=40,Height=66,CornerRadius=new CornerRadius(12),
   Margin=new Thickness(8,0,8,0),Background=Paint("#C257239A"),
   HorizontalAlignment=rightSide?HorizontalAlignment.Right:HorizontalAlignment.Left,
   VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false,Child=arrow,
   Visibility=Visibility.Collapsed};
  area.Children.Add(hint);return hint;
 }
 double EdgeWidth {get{return Math.Min(96,Math.Max(56,area.ActualWidth*.065));}}
 int EdgeAt(Point p){
  double width=area.ActualWidth;
  if(overview||(ShowingThumbs&&p.Y>=area.ActualHeight-tray.ActualHeight))return 0;
  if(album==null||p.X<0||p.X>=width||p.Y<0||p.Y>=area.ActualHeight)return 0;
  double zone=EdgeWidth;
  bool prev=index>0||Wrap,next=Wrap||index+ForwardStep<album.files.Length;
  if(p.X<zone&&(RightFirst?next:prev))return RightFirst?1:-1;
  if(p.X>=width-zone&&(RightFirst?prev:next))return RightFirst?-1:1;
  return 0;
 }
 void UpdateHints(){
  if(prevHint==null)return;
  int side=area.IsMouseOver&&!dragging?EdgeAt(Mouse.GetPosition(area)):0;
  if(RightFirst)side=-side;
  prevHint.Visibility=side<0?Visibility.Visible:Visibility.Collapsed;
  nextHint.Visibility=side>0?Visibility.Visible:Visibility.Collapsed;
  area.Cursor=pointerHidden?Cursors.None:side==0?null:Cursors.Hand;
 }
 bool dragOut,exportDrag;
 DataObject DragPayload(){
  if(!Ready)return null;
  var data=new DataObject();
  if(!album.Archived(index)){
   string src=Physical();NativeSafety.CheckSource(src,displayedStamp);
   data.SetData(DataFormats.FileDrop,new[]{src});
  }
  data.SetImage(Oriented((System.Windows.Media.Imaging.BitmapSource)left.Source));return data;
 }
 void ExportDrag(){
  StopSlides();
  try{
   var data=DragPayload();if(data==null)return;exportDrag=true;
   DragDrop.DoDragDrop(area,data,DragDropEffects.Copy);
  }catch(Exception err){status.Text=err.Message;}finally{exportDrag=false;}
 }
 void SetupEdges(){
  prevHint=MakeHint(false);nextHint=MakeHint(true);
  area.MouseEnter+=(s,e)=>UpdateHints();
  area.MouseLeave+=(s,e)=>UpdateHints();
  area.SizeChanged+=(s,e)=>UpdateHints();
  area.LostMouseCapture+=(s,e)=>{EndPeek();dragging=false;pressedEdge=0;UpdateHints();};
  area.MouseLeftButtonDown+=(s,e)=>{
   if(album==null||displayed!=version)return;
   dragOut=Ready&&Keyboard.Modifiers==ModifierKeys.Control;
   pressPoint=drag=e.GetPosition(area);
   pressedEdge=EdgeAt(pressPoint);pressVersion=version;dragging=false;
   if(e.ClickCount==2&&pressedEdge==0&&pressPoint.X>=EdgeWidth&&pressPoint.X<area.ActualWidth-EdgeWidth&&left.Source!=null){
    MouseCommand(mouseActions[3]);return;
   }
   if(area.CaptureMouse())ArmPeek();
  };
  area.MouseMove+=(s,e)=>{
   if(area.IsMouseCaptured){
    var q=e.GetPosition(area);
    if(Math.Abs(q.X-pressPoint.X)>=SystemParameters.MinimumHorizontalDragDistance||
       Math.Abs(q.Y-pressPoint.Y)>=SystemParameters.MinimumVerticalDragDistance)dragging=true;
    if(dragging&&dragOut&&version==pressVersion){
     area.ReleaseMouseCapture();ExportDrag();return;
    }
    if(dragging&&left.Source!=null&&version==pressVersion){
     area.Cursor=Cursors.SizeAll;pos.X+=q.X-drag.X;pos.Y+=q.Y-drag.Y;drag=q;QueueLayout();
    }
   }
   if(!dragging)UpdateHints();
  };
  area.MouseLeftButtonUp+=(s,e)=>{
   if(!area.IsMouseCaptured)return;
   int d=pressedEdge;
   bool click=!dragging&&d!=0&&version==pressVersion&&EdgeAt(e.GetPosition(area))==d;
   area.ReleaseMouseCapture();
   if(click){StopSlides();Move(d);}
  };
 }
}
