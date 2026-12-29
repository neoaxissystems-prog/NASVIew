// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using System.Drawing;
using System.Diagnostics;
using System.Threading;
[assembly:AssemblyTitle("NASVIew Setup")]
[assembly:AssemblyProduct("NASVIew")]
[assembly:AssemblyVersion("0.37.0.0")]

sealed class Setup:Form {
 static string T(string ja,string en){return Lang.T(ja,en);}
 static readonly Color Ink=Color.FromArgb(18,24,54),Accent=Color.FromArgb(118,21,233);
 readonly Deployment app;
 readonly bool installed,uninstallOnly;
 readonly Button apply,remove,cancel;
 readonly CheckBox[] options=new CheckBox[4];
 readonly Panel body;
 readonly Label heading,sub;
 bool finished;
 Label TextAt(Control host,string text,int x,int y,int w,int h,float size,bool bold,Color color){
  var l=new Label{Text=text,AutoSize=false,Font=(text=="NASVIew"?new Font("Segoe UI Semibold",size,FontStyle.Regular):new Font(Font.FontFamily,size,bold?FontStyle.Bold:FontStyle.Regular)),ForeColor=color,Location=new Point(x,y),Size=new Size(w,h),UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft};
  host.Controls.Add(l);return l;
 }
 Button ActionButton(string text,int x,int width,bool primary){
  var b=new Button{Text=text,Size=new Size(width,38),Location=new Point(x,453),FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,BackColor=primary?Accent:Color.White,ForeColor=primary?Color.White:Ink};
  b.FlatAppearance.BorderColor=primary?Accent:Color.FromArgb(202,195,220);b.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(98,14,201):Color.FromArgb(239,232,255);
  b.FlatAppearance.MouseDownBackColor=primary?Color.FromArgb(79,10,167):Color.FromArgb(226,214,255);
  Controls.Add(b);return b;
 }
 sealed class OptionBox:CheckBox {
  bool hover;
  public OptionBox(){SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);}
  protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
  protected override void OnPaint(PaintEventArgs e){
   if(SystemInformation.HighContrast){base.OnPaint(e);return;}
   var g=e.Graphics;
   // CheckBox can suppress background painting. Clear the reused paint buffer first.
   g.Clear(BackColor);
   int n=(int)Math.Round(16*g.DpiX/96),y=(Height-n)/2;
   var box=new Rectangle(1,y,n,n);
   if(Checked){
    using(var fill=new SolidBrush(Accent))g.FillRectangle(fill,box);
    g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
    using(var pen=new Pen(Color.White,n/8f))
     g.DrawLines(pen,new[]{new PointF(1+n*.2f,y+n*.49f),new PointF(1+n*.42f,y+n*.71f),new PointF(1+n*.81f,y+n*.28f)});
   }else using(var pen=new Pen(hover?Accent:Color.FromArgb(125,120,144)))g.DrawRectangle(pen,1,y,n-1,n-1);
   int x=n+n/2+3;
   var label=new Rectangle(x,0,Width-x,Height);
   TextRenderer.DrawText(g,Text,Font,label,hover?Accent:ForeColor,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
   if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,label);
  }
 }
 Bitmap HeaderIcon(){
  using(var r=new BinaryReader(typeof(Setup).Assembly.GetManifestResourceStream("NASIcon"))){
   r.BaseStream.Position=4;
   int count=r.ReadUInt16();
   for(int i=0;i<count;i++){
    r.BaseStream.Position=6+i*16;
    if(r.ReadByte()!=48)continue;
    r.BaseStream.Position+=7;
    int length=r.ReadInt32(),offset=r.ReadInt32();
    r.BaseStream.Position=offset;
    using(var data=new MemoryStream(r.ReadBytes(length)))
    using(var image=Image.FromStream(data))return new Bitmap(image);
   }
  }
  return Icon.ToBitmap();
 }
 internal Setup(Deployment deployment,bool uninstall){
  app=deployment;installed=app.Present;uninstallOnly=uninstall;
  SuspendLayout();
  Font=new Font(Lang.English?"Segoe UI":"Yu Gothic UI",10);AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
  Text="NASVIew "+Deployment.Release+" "+Edition.Label+"  "+T("セットアップ","Setup");
  Icon=Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
  ClientSize=new Size(604,516);FormBorderStyle=FormBorderStyle.FixedDialog;
  StartPosition=FormStartPosition.CenterScreen;MaximizeBox=false;MinimizeBox=false;
  BackColor=Color.FromArgb(247,245,253);ForeColor=Ink;
  var top=new Panel{Bounds=new Rectangle(0,0,604,100),BackColor=Ink};Controls.Add(top);
  top.Controls.Add(new Panel{Bounds=new Rectangle(0,97,604,3),BackColor=Accent});
  var icon=new PictureBox{Bounds=new Rectangle(27,25,48,48),Image=HeaderIcon(),SizeMode=PictureBoxSizeMode.Zoom};top.Controls.Add(icon);
  heading=TextAt(top,"NASVIew",93,13,480,43,21,true,Color.White);
  sub=TextAt(top,"v"+Deployment.Release+" "+Edition.Label+"    ·    Windows x64    ·    Neo Axis Systems",95,55,485,27,10,false,Color.FromArgb(213,192,255));
  body=new Panel{Bounds=new Rectangle(0,100,604,330),BackColor=Color.White};Controls.Add(body);
  string prior=app.Installed;
  TextAt(body,uninstall?T("アンインストール","Uninstall NASVIew"):installed?T("更新・修復","Update or repair")+(prior==null?"":"     "+prior+"  →  "+Deployment.Release):T("このユーザーにインストール","Install for your account"),27,12,552,38,14,true,Ink);
  var path=new TextBox{Text=app.Dir,ReadOnly=true,TabStop=false,BackColor=BackColor,BorderStyle=BorderStyle.None,Location=new Point(11,7),Width=522,AccessibleName=T("インストール先","Installation folder")};
  var location=new Panel{Bounds=new Rectangle(30,53,544,34),BackColor=BackColor};
  location.Controls.Add(path);body.Controls.Add(location);
  if(!uninstall){
   string[] labels={
    T("スタートメニューに追加","Add to the Start menu"),
    T("デスクトップにショートカットを作成","Create a desktop shortcut"),
    T("画像と ZIP の「プログラムから開く」候補に登録","Register as an option for images and ZIP files"),
    T("画像・ZIP・フォルダーの右クリックメニューに追加","Add Explorer commands for images, ZIP files and folders")};
   int flags=app.Defaults;
   for(int i=0;i<4;i++){
    options[i]=new OptionBox{BackColor=body.BackColor,Text=labels[i],Checked=(flags&(1<<i))!=0,Bounds=new Rectangle(30,99+i*37,545,34),Cursor=Cursors.Hand};
    body.Controls.Add(options[i]);
   }
  }
  string note=uninstall?T("本体とセットアップ、登録したショートカットおよび関連付け候補を削除します。\n設定・履歴・お気に入りと元の画像は残ります。","Removes the program, setup, managed shortcuts and file registrations. Settings, history, Favorites and original images are kept."):T("既定のアプリは変更しません。設定・履歴・お気に入りは保持します。\n実行前に NASVIew を終了してください。","Default apps, settings, history and Favorites are preserved.\nClose NASVIew before continuing.");
  TextAt(body,note,28,uninstall?105:247,545,uninstall?140:70,10,false,Color.FromArgb(65,86,100));
  if(!uninstall){
   var terms=new LinkLabel{Text=T("利用規約・使用許諾","Terms and license"),Bounds=new Rectangle(30,299,540,26),LinkColor=Accent,VisitedLinkColor=Accent,AutoSize=false};
   terms.LinkClicked+=(s,e)=>ShowTerms();
   body.Controls.Add(terms);
  }
  apply=ActionButton(uninstall?T("削除する","Uninstall"):installed?T("更新・修復","Update / Repair"):T("インストール","Install"),292,157,true);
  cancel=ActionButton(T("キャンセル","Cancel"),461,113,false);
  remove=ActionButton(T("アンインストール","Uninstall"),29,180,false);
  remove.Visible=installed&&!uninstall;
  // Application.Run hosts a non-modal form. DialogResult alone does not close it.
  cancel.Click+=(s,e)=>Close();
  CancelButton=cancel;AcceptButton=uninstall?cancel:apply;
  apply.Click+=(s,e)=>{if(finished){Close();return;}RunChange(uninstallOnly);};
  remove.Click+=(s,e)=>RunChange(true);
  Shown+=(s,e)=>{path.Select(0,0);path.ScrollToCaret();if(uninstall)cancel.Focus();else options[0].Focus();};
  ResumeLayout(true);
 }
 void ShowTerms(){
  using(var dialog=new Form{Text=T("利用規約・使用許諾","Terms and license"),StartPosition=FormStartPosition.CenterParent,Font=Font,ClientSize=new Size(570,400),MinimizeBox=false,MaximizeBox=false,Icon=Icon}){
   var content=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,BackColor=Color.White,Text=Terms.Read(Lang.English).Replace("\r\n","\n").Replace("\n",Environment.NewLine)};
   var close=new Button{Text=T("閉じる","Close"),DialogResult=DialogResult.OK,Dock=DockStyle.Bottom,Height=36};
   dialog.Controls.Add(content);dialog.Controls.Add(close);dialog.CancelButton=close;
   dialog.Shown+=(s,e)=>content.Select(0,0);dialog.ShowDialog(this);
  }
 }
 void RunChange(bool deleting){
  if(deleting&&MessageBox.Show(this,T("NASVIew を削除しますか？ 設定・履歴・お気に入りは残ります。","Uninstall NASVIew? Your settings, history and Favorites will be kept."),Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
  int flags=0;
  if(!deleting)for(int i=0;i<4;i++)if(options[i].Checked)flags|=1<<i;
  try{
   UseWaitCursor=true;
   bool clean=app.Execute(flags,deleting);
   finished=true;
   try{app.NotifyShell();}catch{clean=false;}
   body.Controls.Clear();
   heading.Text="NASVIew";
   sub.Text=Edition.Label+"    ·    "+T("完了","Completed");
   TextAt(body,deleting?T("アンインストールしました","Uninstalled"):installed?T("更新・修復が完了しました","Update / repair complete"):T("インストールが完了しました","Installation complete"),28,26,546,55,16,true,Ink);
   TextAt(body,deleting?T("設定・履歴・お気に入りは保持されています。","Settings, history and Favorites have been kept."):app.Target,30,87,540,66,10,false,Ink);
   if(!clean)TextAt(body,T("一時ファイルの削除または Windows への反映が完了していません。","Temporary file cleanup or Windows notification was incomplete."),30,157,540,58,10,false,Color.DarkRed);
   if(!deleting){
    var launch=ActionButton(T("起動","Launch"),29,110,true);
    launch.Click+=(s,e)=>Launch(app.Target);
    if((flags&Deployment.Types)!=0){
     var defaults=ActionButton(T("既定のアプリ設定","Default apps"),151,190,false);
     defaults.Click+=(s,e)=>Launch("ms-settings:defaultapps");
    }
   }
   remove.Visible=false;apply.Visible=false;cancel.Text=T("閉じる","Close");AcceptButton=cancel;cancel.Focus();
  }catch(Exception ex){
   MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);
  }finally{UseWaitCursor=false;}
 }
 void Launch(string path){
  try{Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}
  catch(Exception ex){MessageBox.Show(this,ex.Message,Text);}
 }
 [STAThread] static int Main(string[] args){
  try{
   if(!NativeSafety.Initialize())throw new IOException("DLL search initialization failed.");
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   bool uninstall=false;
   foreach(string arg in args){
    if(arg=="--en")Lang.Set(2);else if(arg=="--ja")Lang.Set(1);
    else if(arg=="--uninstall")uninstall=true;else return 2;
   }
   var app=Deployment.Current();
   if(string.Equals(app.Source,app.Helper,StringComparison.OrdinalIgnoreCase)){
    // Leave the maintenance copy unlocked while the confirmation window is open.
    string stage=Path.Combine(Path.GetTempPath(),"NASVIew-"+Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(stage);
    string dest=Path.Combine(stage,"NASVIew-Setup.exe");
    File.Copy(app.Source,dest,false);
    if(Deployment.Hash(app.Source)!=Deployment.Hash(dest))throw new InvalidDataException();
    Process.Start(new ProcessStartInfo(dest,(uninstall?"--uninstall ":"")+(Lang.English?"--en":"--ja")){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(dest)});
    return 0;
   }
   bool created;
   using(var mutex=new Mutex(true,@"Local\NagiView.Setup.23",out created)){
    if(!created){MessageBox.Show(T("別のセットアップが実行中です。","Setup is already running."),"NASVIew");return 3;}
    if(uninstall&&!app.Present){MessageBox.Show(T("インストールされていません。","NASVIew is not installed."),"NASVIew");return 1;}
    using(var form=new Setup(app,uninstall))Application.Run(form);
   }
   return 0;
  }catch(Exception ex){MessageBox.Show(ex.Message,"NASVIew",MessageBoxButtons.OK,MessageBoxIcon.Error);return 1;}
 }
}
