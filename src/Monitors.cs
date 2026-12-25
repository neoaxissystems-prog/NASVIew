// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Forms=System.Windows.Forms;

public partial class Viewer {
 [StructLayout(LayoutKind.Sequential)] struct PixelRect { public int left,top,right,bottom; }
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out PixelRect r);
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr order,int x,int y,int width,int height,uint flags);
 [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
 static Rect Constrain(Rect r,Rect bounds,double minW,double minH){
  double w=Math.Min(bounds.Width,Math.Max(minW,r.Width)),h=Math.Min(bounds.Height,Math.Max(minH,r.Height));
  return new Rect(Math.Max(bounds.Left,Math.Min(bounds.Right-w,r.Left)),Math.Max(bounds.Top,Math.Min(bounds.Bottom-h,r.Top)),w,h);
 }
 static Rect Work(Forms.Screen s){
  var a=s.WorkingArea;return new Rect(a.Left,a.Top,a.Width,a.Height);
 }
 static Rect PixelBounds(IntPtr h){
  PixelRect r;
  if(!GetWindowRect(h,out r)||r.right<=r.left||r.bottom<=r.top)return Rect.Empty;
  return new Rect(r.left,r.top,r.right-r.left,r.bottom-r.top);
 }
 static void Place(IntPtr h,Rect r){
  SetWindowPos(h,IntPtr.Zero,(int)Math.Round(r.Left),(int)Math.Round(r.Top),(int)Math.Round(r.Width),(int)Math.Round(r.Height),0x14);
 }
 Rect lastWindow=Rect.Empty;
 bool movingDisplay;
 void TrackBounds(){
  if(full||movingDisplay||WindowState!=WindowState.Normal||!IsVisible)return;
  IntPtr h=new WindowInteropHelper(this).Handle;
  if(h==IntPtr.Zero||IsZoomed(h))return;
  Rect r=PixelBounds(h);
  if(!r.IsEmpty&&r.Width>=100&&r.Height>=100)lastWindow=r;
 }
 void FitMonitor(bool recover){
  if(!IsVisible||movingDisplay||WindowState==WindowState.Minimized)return;
  var h=new WindowInteropHelper(this).Handle;
  if(h==IntPtr.Zero)return;
  var screen=Forms.Screen.FromHandle(h);
  movingDisplay=true;
  try{
   if(full){
    var b=screen.Bounds;
    Place(h,new Rect(b.Left,b.Top,b.Width,b.Height));
   }else if(recover&&WindowState==WindowState.Normal){
    var r=PixelBounds(h);
    if(!r.IsEmpty){
     var a=Work(screen);double scale=Dpi();
     var safe=Constrain(r,a,MinWidth*scale,MinHeight*scale);
     if(safe!=r)Place(h,safe);
    }
   }
  }finally{movingDisplay=false;}
  TrackBounds();
 }
 bool dpiPending,displayChanged;
 IntPtr DisplayMessage(IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled){
  if(msg==0x2e0||msg==0x7e||msg==0x1a){
   displayChanged=true;
   if(!dpiPending){
    dpiPending=true;
    var old=Dpi();
    Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
     dpiPending=false;
     if(!IsVisible)return;
     bool recover=displayChanged;displayChanged=false;
     double now=Dpi();if(!fit&&old>0&&now>0&&old!=now)zoom*=old/now;
     FitMonitor(recover);Layout(true);UpdateHints();
     if(ShowingThumbs)ArrangeTiles();
    }));
   }
  }
  return IntPtr.Zero;
 }
 void MonitorEvents(){
  SourceInitialized+=(s,e)=>{
   var source=PresentationSource.FromVisual(this) as HwndSource;
   if(source!=null)source.AddHook(DisplayMessage);
  };
  LocationChanged+=(s,e)=>TrackBounds();SizeChanged+=(s,e)=>TrackBounds();
  Loaded+=(s,e)=>FitMonitor(true);
 }
 void ToggleMonitorFull(){
  var h=new WindowInteropHelper(this).Handle;
  if(!full){
   TrackBounds();normal=RestoreBounds;previous=WindowState;
   var monitor=Forms.Screen.FromHandle(h).Bounds;
   full=true;WindowState=WindowState.Normal;WindowStyle=WindowStyle.None;
   ResizeMode=ResizeMode.NoResize;
   Place(h,new Rect(monitor.Left,monitor.Top,monitor.Width,monitor.Height));
  }else{
   WindowStyle=WindowStyle.SingleBorderWindow;ResizeMode=ResizeMode.CanResize;
   if(!lastWindow.IsEmpty)Place(h,lastWindow);
   else if(!normal.IsEmpty){Left=normal.X;Top=normal.Y;Width=normal.Width;Height=normal.Height;}
   WindowState=previous;full=false;FitMonitor(true);
  }
 }
 bool wheelZoom;
 int wheelRemainder;
 static int WheelSteps(ref int remainder,int delta){
  if((delta<0&&remainder>0)||(delta>0&&remainder<0))remainder=0;
  remainder+=delta;int moves=remainder/120;remainder%=120;return moves;
 }
 void Wheel(int delta,Point at,bool ctrl){
  if(delta==0||album==null||overview)return;
  if(wheelPages&&!ctrl){
   int count=WheelSteps(ref wheelRemainder,delta);
   if(count!=0){StopSlides();Advance(-Math.Sign(count),Math.Min(8,Math.Abs(count)));}
  }else{
   wheelRemainder=0;
   if(displayed==version){
    double target=zoom*Math.Pow(1.2,delta/120.0),one=1/Dpi();
    if((zoom-one)*(target-one)<0)target=one;
    wheelZoom=true;try{Scale(target,at);}finally{wheelZoom=false;}
   }
  }
 }
}
