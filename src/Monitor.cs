using System;
using System.Collections.Generic;
using System.Collections;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.IO;
using System.Net;
using System.Globalization;
using System.Security.Cryptography;
using System.Web;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Drawing.Imaging;
using System.Web.Script.Serialization;
using Microsoft.Win32;
using System.Reflection;

[assembly: AssemblyTitle("Ishida Maps Monitor")]
[assembly: AssemblyDescription("Monitor independente de locais no Google Maps")]
[assembly: AssemblyCompany("Ishida")]
[assembly: AssemblyProduct("Ishida Maps Monitor")]
[assembly: AssemblyVersion("3.1.0.0")]
[assembly: AssemblyFileVersion("3.1.0.0")]
[assembly: AssemblyInformationalVersion("3.1.0")]

namespace IshidaMonitor {
public class PageReview { public int Stars; public long PublishedUtc,UpdatedUtc; public string TextHash=""; }
public class Shot {
 public int[] PublicStarCounts=null; public Dictionary<string,PageReview> PublicPageReviews=null; public string PublicMapUrl="",PublicPageNote="";
 public Dictionary<string,int> ReviewStars=null; public string ReviewError="";
 public long ReadUtcTicks=0; public string PublicReviewReference="",PublicReviewResult="",PublicReviewNote=""; public long PublicReviewCheckedUtc=0; public string PublicReviewEngine=""; public List<RenderedReview> RenderedReviews=null; public string RenderedNote="";
 public string Name="",Status="",Address="",Phone="",Rating="",Reviews="",PhotoCount="",PhotoSample="",Url="",Identity="",Time="",PhotoMode="",PhotoError="";
}
public class Pin {
 public string Url="",Label="",Error="",LastTry="",Signature="",PlaceId="",BusinessResource="";
 public int Minutes=0; public long NextUtcTicks=0; public bool GreenAlert=false,BlueAlert=false; public Shot Baseline,Current; public int Revision=0; public bool Alert=false; public string AlertText="";
}
public class Settings {
 public int Minutes=30, Glow=55,LampSize=44; public string LampIdle="Behind",ApiKey="",ClientId="",ClientSecret="",RefreshToken=""; public decimal Blink=1; public bool Startup=false,AlwaysOnTop=false,Compact=false;
 public int Left=-1, Top=-1,LampX=-1,UiRevision=0; public List<Pin> Pins=new List<Pin>();
 public void NormalizeUiRules(){AlwaysOnTop=false;LampIdle="Behind";UiRevision=2;}
}
public static class Util {
 public static JavaScriptSerializer Json { get { JavaScriptSerializer j=new JavaScriptSerializer(); j.MaxJsonLength=16000000; return j; } }
 public static string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Ishida Maps Monitor");
 public static string FileName=Path.Combine(Root,"monitor.json");
 public static string Exe=Application.ExecutablePath;
 public static Icon AppIcon;
 public static string Version {get{return Assembly.GetExecutingAssembly().GetName().Version.ToString(3);}}
 public static string Protect(string value){if(String.IsNullOrEmpty(value))return "";return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value),null,DataProtectionScope.CurrentUser));}
 public static string Unprotect(string value){if(String.IsNullOrEmpty(value))return "";try{return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(value),null,DataProtectionScope.CurrentUser));}catch{return "";}}
 public static string Hash(string value){using(SHA256 h=SHA256.Create())return Convert.ToBase64String(h.ComputeHash(Encoding.UTF8.GetBytes(value)));}
 public static string Now(){return DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");}
 public static void Log(string message){try{File.AppendAllText(Path.Combine(Root,"alertas.log"),Now()+" | "+message.Replace("\r"," ").Replace("\n"," | ")+Environment.NewLine,new UTF8Encoding(false));}catch{}}
 public static Settings Load(){
  Directory.CreateDirectory(Root);
  foreach(string f in new string[]{FileName,FileName+".bak"}) if(File.Exists(f)) try{Settings s=Json.Deserialize<Settings>(File.ReadAllText(f));if(s!=null&&s.Pins!=null)return s;}catch{}
  return new Settings();
 }
 public static void Save(Settings s){
  Directory.CreateDirectory(Root); string t=FileName+".tmp";
  File.WriteAllText(t,Json.Serialize(s),new UTF8Encoding(false));
  if(File.Exists(FileName)) File.Replace(t,FileName,FileName+".bak"); else File.Move(t,FileName);
 }
 public static bool ValidLink(string s) {
  Uri u; if(!Uri.TryCreate(s,UriKind.Absolute,out u)||u.Scheme!="https"||!u.IsDefaultPort||u.UserInfo!="")return false;
  string h=u.Host.ToLowerInvariant();
  return h=="maps.app.goo.gl"||h=="goo.gl"&&u.AbsolutePath.StartsWith("/maps")||Regex.IsMatch(h,@"^(www\.|maps\.)?google\.(com(\.br)?|[a-z]{2}|co\.[a-z]{2})$")&&(h.StartsWith("maps.")||u.AbsolutePath.StartsWith("/maps"));
 }
 public static string Str(Dictionary<string,object> d,string k){object o;return d!=null&&d.TryGetValue(k,out o)&&o!=null?Convert.ToString(o):"";}
 public static string Delta(Shot a,Shot b){
  if(a==null||b==null)return "";
  List<string> r=new List<string>();
  Add(r,"STATUS",a.Status,b.Status);Add(r,"Nome",a.Name,b.Name);Add(r,"Endereço",a.Address,b.Address);Add(r,"Telefone",a.Phone,b.Phone);
  Add(r,"Nota",a.Rating,b.Rating);Add(r,"Avaliações",a.Reviews,b.Reviews);if(a.PhotoMode==b.PhotoMode)Add(r,b.PhotoMode=="GBP"?"Fotos (perfil empresarial)":"Fotos (amostra pública)",a.PhotoCount,b.PhotoCount);
  if(a.Identity!=""&&b.Identity!=""&&a.Identity!=b.Identity)r.Add("Identidade do pin mudou");
  if(a.PhotoMode==b.PhotoMode&&a.PhotoSample!=""&&b.PhotoSample!=""){
   HashSet<string> known=new HashSet<string>(a.PhotoSample.Split('|'));int n=0;foreach(string x in b.PhotoSample.Split('|'))if(x!=""&&!known.Contains(x))n++;
   if(n>0)r.Add("Fotos: "+n+" imagem(ns) recém-observada(s) "+(b.PhotoMode=="GBP"?"no perfil empresarial":"na amostra pública; pode ser reordenação"));
  }
  if(PublicReviewEdits(a,b)>0)r.Add("Avaliações públicas editadas: "+PublicReviewEdits(a,b));
  if(a.PublicStarCounts!=null&&b.PublicStarCounts!=null&&a.Reviews==b.Reviews&&!SameStarCounts(a.PublicStarCounts,b.PublicStarCounts))r.Add("Distribuição das estrelas alterada");
  if(a.ReviewStars!=null&&b.ReviewStars!=null){
   int added=0,removed=0,edited=0;int[] stars=new int[6];
   foreach(var x in b.ReviewStars){int old;if(!a.ReviewStars.TryGetValue(x.Key,out old)){added++;if(x.Value>=1&&x.Value<=5)stars[x.Value]++;}else if(x.Value!=old)edited++;}
   foreach(var x in a.ReviewStars)if(!b.ReviewStars.ContainsKey(x.Key))removed++;
   if(added>0){List<string> notes=new List<string>();for(int i=5;i>=1;i--)if(stars[i]>0)notes.Add(stars[i]+" de "+i+" estrela(s)");r.Add("Novas avaliações: "+String.Join(", ",notes.ToArray()));}
   if(removed>0)r.Add("Avaliações removidas: "+removed);
   if(edited>0)r.Add("Notas individuais alteradas: "+edited);
  }
  return String.Join("\r\n",r.ToArray());
 }
 static void Add(List<string> r,string k,string a,string b){if(a!=""&&b!=""&&!Same(k,a,b))r.Add(k+": "+a+" → "+b);}
 public static int Interval(Pin p,int fallback){return Math.Max(1,Math.Min(1440,p.Minutes>0?p.Minutes:fallback));}
 public static bool Due(Pin p,DateTime utc){return p.NextUtcTicks<=utc.Ticks;}
 public static void SetNext(Pin p,DateTime utc,int fallback){p.NextUtcTicks=utc.AddMinutes(Interval(p,fallback)).Ticks;}
 public static void SetPinInterval(Pin p,int minutes,DateTime utc){p.Minutes=Math.Max(1,Math.Min(1440,minutes));SetNext(p,utc,p.Minutes);}
 public static int ReviewIncrease(Shot a,Shot b){
  int before,after;if(a==null||b==null||!Int32.TryParse(a.Reviews,out before)||!Int32.TryParse(b.Reviews,out after)||before<0||after<=before)return 0;
  return after-before;
 }
 public static string ReviewReference(Shot a){return a==null?"":a.Time+"|"+a.ReadUtcTicks+"|"+a.Identity+"|"+a.Reviews;}
 public static bool SameStarCounts(int[] a,int[] b){if(a==null||b==null||a.Length!=5||b.Length!=5)return false;for(int i=0;i<5;i++)if(a[i]!=b[i])return false;return true;}
 public static bool ValidStarCounts(Shot s){int total;if(s==null||s.PublicStarCounts==null||s.PublicStarCounts.Length!=5||!Int32.TryParse(s.Reviews,out total)||total<0)return false;long sum=0;foreach(int n in s.PublicStarCounts){if(n<0)return false;sum+=n;}return sum==total;}
 public static int PublicReviewEdits(Shot a,Shot b){if(a==null||b==null||a.PublicPageReviews==null||b.PublicPageReviews==null)return 0;int n=0;foreach(var item in b.PublicPageReviews){PageReview old;var cur=item.Value;if(a.PublicPageReviews.TryGetValue(item.Key,out old)&&old!=null&&cur!=null&&(old.Stars!=cur.Stars||(old.TextHash!=""&&cur.TextHash!=""&&old.TextHash!=cur.TextHash&&cur.UpdatedUtc>old.UpdatedUtc)))n++;}return n;}
 public static bool ReviewOnlyChange(Shot a,Shot b){
  if(ReviewIncrease(a,b)==0||b.ReviewError!=""||b.PhotoError!=""||PublicReviewEdits(a,b)>0)return false;
  if(a.Status!="OPERATIONAL"||a.Status!=b.Status||!Same("Nome",a.Name,b.Name)||!Same("Endereço",a.Address,b.Address)||!Same("Telefone",a.Phone,b.Phone)||a.Identity!=b.Identity||(b.PhotoMode!="RENDER"&&(a.PhotoMode!=b.PhotoMode||!PhotosCompatible(a,b))))return false;
  double x,y;if(Double.TryParse(a.Rating,NumberStyles.Float,CultureInfo.InvariantCulture,out x)&&Double.TryParse(b.Rating,NumberStyles.Float,CultureInfo.InvariantCulture,out y)&&y<x)return false;
  return true;
 }
 // Public sample (max. 10, ordered by relevance) changes whenever a new review brings photos or Google reorders it:
 // it is not evidence against a five-star review. Business Profile photos may only be added, never removed.
 public static bool PhotosCompatible(Shot a,Shot b){
  if(a.PhotoMode!="GBP")return true;
  if(a.PhotoSample==b.PhotoSample)return true;
  var now=new HashSet<string>(b.PhotoSample.Split('|'));foreach(string x in a.PhotoSample.Split('|'))if(x!=""&&!now.Contains(x))return false;return true;
 }
 public static bool FiveStarOnly(Shot a,Shot b){
  if(!ReviewOnlyChange(a,b))return false;
  if(a.ReviewStars!=null&&b.ReviewStars!=null){
   int before,after; if(!Int32.TryParse(a.Reviews,out before)||!Int32.TryParse(b.Reviews,out after)||a.ReviewStars.Count!=before||b.ReviewStars.Count!=after)return false;
   foreach(var old in a.ReviewStars){int v;if(!b.ReviewStars.TryGetValue(old.Key,out v)||v!=old.Value)return false;}
   int added=0;foreach(var cur in b.ReviewStars)if(!a.ReviewStars.ContainsKey(cur.Key)){if(cur.Value!=5)return false;added++;}
   return added==after-before;
  }
  return b.PublicReviewReference==ReviewReference(a)&&(b.PublicReviewResult=="five"||b.PublicReviewResult=="newest"||b.PublicReviewResult=="rendered"||b.PublicReviewResult=="histogram"||b.PublicReviewResult=="manual");
 }
 public static bool PendingReviewOnly(Pin p){
  if(p==null||!p.Alert||p.GreenAlert||p.AlertText==""||p.Signature=="")return false;
  // The reference is never replaced while the alert is pending, so the current comparison (reference -> now) covers the whole history.
  // Only review counts/means, photo-sample noise, transient read failures and earlier unconfirmed/sample notes may be reclassified.
  bool count=false;
  foreach(string line in p.AlertText.Split(new string[]{"\r\n","\n"},StringSplitOptions.RemoveEmptyEntries)){
   string clean=Regex.Replace(line,@"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2} — ","");
   if(clean.StartsWith("Avaliações: ")){count=true;continue;}
   if(clean.StartsWith("Nota: ")||clean.StartsWith("Nota individual não confirmada")||clean.StartsWith("A amostra pública contém avaliação abaixo")||
      clean.StartsWith("Fotos")||clean.StartsWith("FALHA DE CONSULTA")||clean.StartsWith("FALHA NA CONSULTA DE AVALIAÇÕES")||
      clean.StartsWith("Nova avaliação de 5 estrelas")||clean.StartsWith("Saldo positivo"))continue;
   return false;
  }
  return count;
 }
 static string Digits(string x){string d=Regex.Replace(x??"",@"\D","");if(d.StartsWith("55")&&d.Length>11)d=d.Substring(2);return d;}
 static string Plain(string x){return Regex.Replace((x??"").ToLowerInvariant().Replace("brasil","").Replace("brazil",""),@"[^\p{L}\p{Nd}]","");}
 // Compares values read by the old API and by the rendered page without false alarms from formatting.
 public static bool Same(string key,string a,string b){
  if(a==b||a==""||b=="")return true;
  if(key=="Telefone")return Digits(a)==Digits(b);
  if(key=="Endereço"||key=="Nome")return Plain(a)==Plain(b);
  if(key=="Nota"){double x,y;if(Double.TryParse(a.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out x)&&Double.TryParse(b.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out y))return Math.Abs(x-y)<0.05;}
  return false;
 }
 // Red only for confirmed adverse changes; anything unconfirmed (reading failure, new review with unknown stars) is blue.
 public static bool Adverse(Shot a,Shot b,string delta){
  if(b!=null&&b.PublicReviewResult=="other"&&ReviewIncrease(a,b)>0)return true;
  foreach(string line in (delta??"").Split(new string[]{"\r\n","\n"},StringSplitOptions.RemoveEmptyEntries)){
   if(line.StartsWith("Avaliações: ")||line.StartsWith("Fotos")||line.StartsWith("FALHA")||line.StartsWith("Nota individual não confirmada"))continue;
   if(line.StartsWith("Nota: ")){double x,y;string[] v=line.Substring(6).Split(new string[]{" → "},StringSplitOptions.None);if(v.Length==2&&Double.TryParse(v[0],NumberStyles.Float,CultureInfo.InvariantCulture,out x)&&Double.TryParse(v[1],NumberStyles.Float,CultureInfo.InvariantCulture,out y)&&y>=x)continue;return true;}
   return true;
  }
  return false;
 }
 public static string Status(Shot s){if(s==null)return "SEM LEITURA";if(s.Status=="CLOSED_PERMANENTLY")return "FECHADO PERMANENTE";if(s.Status=="CLOSED_TEMPORARILY")return "FECHADO TEMPORÁRIO";if(s.Status=="OPERATIONAL")return "OPERACIONAL";return "INDETERMINADO";}
}
public class Lamp : Form {
 bool lit=false,configured=false,shift=false,dragging=false,green=false,blue=false; int glow,size=44,center=-1,dragOffset; int layer=-1;
 public event EventHandler PositionCommitted;
 readonly System.Windows.Forms.Timer shiftTimer=new System.Windows.Forms.Timer();
 const int EX_TRANSPARENT=0x20,EX_NOACTIVATE=0x08000000;
 public Lamp(){
  FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;BackColor=Color.Black;StartPosition=FormStartPosition.Manual;DoubleBuffered=true;Cursor=Cursors.SizeWE;
  Text="Ishida Maps Monitor — Alarme";
  shiftTimer.Interval=35;shiftTimer.Tick+=delegate{CheckShift();};
  VisibleChanged+=delegate{if(Visible){shiftTimer.Start();CheckShift();Render();}else{shiftTimer.Stop();EndDrag();SetShift(false);layer=-1;}};
  FormClosed+=delegate{shiftTimer.Dispose();};
 }
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{get{CreateParams c=base.CreateParams;c.ExStyle|=EX_NOACTIVATE|0x80|0x00080000|EX_TRANSPARENT;return c;}}
 protected override void WndProc(ref Message m){
  if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
  if(m.Msg==0x84){CheckShift();if(!shift){m.Result=new IntPtr(-1);return;}}
  base.WndProc(ref m);
 }
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vKey);
 [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr h,int n);
 [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr(IntPtr h,int n,IntPtr v);
 [DllImport("user32.dll",SetLastError=true)] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int cx,int cy,uint flags);
 void CheckShift(){SetShift((GetAsyncKeyState(0x10)&0x8000)!=0);}
 void SetShift(bool value){
  if(shift==value)return;shift=value;if(!shift)EndDrag();
  if(IsHandleCreated){long flags=GetWindowLongPtr(Handle,-20).ToInt64();flags=shift?flags&~EX_TRANSPARENT:flags|EX_TRANSPARENT;SetWindowLongPtr(Handle,-20,new IntPtr(flags));SetWindowPos(Handle,IntPtr.Zero,0,0,0,0,0x0001|0x0002|0x0004|0x0010|0x0020|0x0200);}
 }
 protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);CheckShift();if(shift&&e.Button==MouseButtons.Left){dragging=true;dragOffset=Cursor.Position.X-CenterX;Capture=true;}}
 protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);CheckShift();if(dragging&&shift){int old=CenterX;center=Cursor.Position.X-dragOffset;Place();if(old!=CenterX)Render();}}
 protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);if(e.Button==MouseButtons.Left)EndDrag();}
 protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(dragging&&!Capture)EndDrag();}
 void EndDrag(){if(!dragging)return;dragging=false;Capture=false;if(PositionCommitted!=null)PositionCommitted(this,EventArgs.Empty);}
 public int CenterX{get{return center;}}
 public void SetCenter(int x){center=x;if(configured)Place();}
 void Place(){Rectangle r=Screen.PrimaryScreen.Bounds;int w=Width,half=w/2;if(center<r.Left||center>=r.Right)center=r.Right-177;center=Math.Max(r.Left+half,Math.Min(r.Right-(w-half),center));Point p=new Point(center-half,r.Top);if(Location!=p){if(IsHandleCreated)SetWindowPos(Handle,IntPtr.Zero,p.X,p.Y,0,0,0x0001|0x0004|0x0010|0x0200);else Location=p;}}
 public void Set(int g,int sz,bool on,bool positive=false,bool info=false){
  bool resize=!configured||glow!=g||size!=sz;bool repaint=resize||lit!=on||green!=positive||blue!=info;glow=g;size=sz;lit=on;green=positive;blue=info;configured=true;
  if(resize){int w=Math.Max(sz+12,g*2+12);Size=new Size(w,Math.Max(sz+8,g+sz/2+8));Place();}
  if(repaint&&Visible)Render();
 }
 public void Layer(bool front){int requested=front?1:0;if(!Visible||layer==requested)return;if(SetWindowPos(Handle,new IntPtr(front?-1:1),0,0,0,0,0x0001|0x0002|0x0010|0x0200))layer=requested;}
 [StructLayout(LayoutKind.Sequential)] struct PT{public int X,Y;public PT(int x,int y){X=x;Y=y;}}
 [StructLayout(LayoutKind.Sequential)] struct SZ{public int W,H;public SZ(int w,int h){W=w;H=h;}}
 [StructLayout(LayoutKind.Sequential,Pack=1)] struct BLEND{public byte Op,Flags,Alpha,Format;}
 [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
 [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h,IntPtr dc);
 [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
 [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
 [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
 [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
 [DllImport("user32.dll",SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr h,IntPtr dst,ref PT pos,ref SZ size,IntPtr src,ref PT origin,int key,ref BLEND blend,int flags);
 void Render(){
  if(Width<1||Height<1)return;
  using(Bitmap bmp=new Bitmap(Width,Height,PixelFormat.Format32bppPArgb)){
   using(Graphics g=Graphics.FromImage(bmp)){g.Clear(Color.Transparent);DrawLamp(g);}
   IntPtr screen=GetDC(IntPtr.Zero),mem=CreateCompatibleDC(screen),hb=bmp.GetHbitmap(Color.FromArgb(0)),old=SelectObject(mem,hb);
   try{PT dst=new PT(Left,Top),src=new PT(0,0);SZ size=new SZ(Width,Height);BLEND blend=new BLEND(){Alpha=255,Format=1};UpdateLayeredWindow(Handle,screen,ref dst,ref size,mem,ref src,0,ref blend,2);}
   finally{SelectObject(mem,old);DeleteObject(hb);DeleteDC(mem);ReleaseDC(IntPtr.Zero,screen);}
  }
 }
 void DrawLamp(Graphics g){g.SmoothingMode=SmoothingMode.AntiAlias;float cx=ClientSize.Width/2f;float scale=size/50f;float cy=23*scale;float radius=Math.Max(14,glow);
  if(lit){using(GraphicsPath path=new GraphicsPath()){path.AddEllipse(cx-radius,cy-radius,radius*2,radius*2);using(PathGradientBrush b=new PathGradientBrush(path)){b.CenterColor=blue?Color.FromArgb(195,40,140,255):green?Color.FromArgb(195,30,255,75):Color.FromArgb(195,255,30,30);b.SurroundColors=new Color[]{blue?Color.FromArgb(0,40,140,255):green?Color.FromArgb(0,30,255,75):Color.FromArgb(0,255,30,30)};g.FillPath(b,path);}}}
  g.TranslateTransform(cx,0);g.ScaleTransform(scale,scale);cx=0;
  using(SolidBrush b=new SolidBrush(Color.FromArgb(65,69,72)))g.FillRectangle(b,cx-15,0,30,5);
  using(SolidBrush b=new SolidBrush(blue?(lit?Color.DodgerBlue:Color.FromArgb(25,45,110)):green?(lit?Color.LimeGreen:Color.DarkGreen):(lit?Color.FromArgb(242,51,51):Color.FromArgb(128,32,35)))){g.FillRectangle(b,cx-11,5,22,15);g.FillEllipse(b,cx-11,11,22,20);}
  using(Pen p=new Pen(blue?(lit?Color.DeepSkyBlue:Color.Navy):green?(lit?Color.LimeGreen:Color.DarkGreen):(lit?Color.Red:Color.Maroon),2)){p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;g.DrawLine(p,cx-18,18,cx-25,18);g.DrawLine(p,cx+18,18,cx+25,18);g.DrawLine(p,cx-14,33,cx-19,38);g.DrawLine(p,cx+14,33,cx+19,38);g.DrawLine(p,cx,35,cx,42);}
 }
}
public class MainForm : Form{
 Settings cfg; ListView lv=new ListView();TextBox url=new TextBox(),details=new TextBox(),eventsBox=new TextBox();Label banner=new Label(),clock=new Label();
 NotifyIcon tray;Lamp lamp=new Lamp();System.Windows.Forms.Timer schedule=new System.Windows.Forms.Timer(),blink=new System.Windows.Forms.Timer();
 bool running=false,sim=false,simGreen=false,simBlue=false,lampGreen=false,lampBlue=false,lit=true,loaded=false,validating=false;bool apiConfigured=false;volatile bool exit=false;readonly CancellationTokenSource shutdown=new CancellationTokenSource();Button add,save,del,all,ack,settings,open,locations; event Action LocationsChanged;
 public MainForm(bool autoStart){
  cfg=Util.Load();cfg.Minutes=Math.Max(1,Math.Min(1440,cfg.Minutes));cfg.Glow=Math.Max(10,Math.Min(150,cfg.Glow));cfg.LampSize=Math.Max(24,Math.Min(160,cfg.LampSize));cfg.Blink=Math.Max(.2M,Math.Min(10M,cfg.Blink));
  cfg.NormalizeUiRules();foreach(Pin p in cfg.Pins)if(p.Alert&&!p.GreenAlert&&!p.BlueAlert&&Util.PendingReviewOnly(p))p.BlueAlert=true; // v3: unconfirmed review alerts are blue
foreach(Pin p in cfg.Pins){if(p.Minutes<=0)p.Minutes=cfg.Minutes;if(p.NextUtcTicks==0){DateTime last;if(DateTime.TryParseExact(p.LastTry,"yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture,DateTimeStyles.AssumeLocal,out last))Util.SetNext(p,last.ToUniversalTime(),cfg.Minutes);}}apiConfigured=Util.Unprotect(cfg.ApiKey)!="";lamp.SetCenter(cfg.LampX);
  if(autoStart)cfg.Compact=true;
  try{using(RegistryKey k=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")){cfg.Startup=k!=null&&k.GetValue("IshidaMapsMonitor")!=null;}}catch{}
  Text="ISHIDA MAPS MONITOR — v"+Util.Version;Icon=Util.AppIcon;Font=new Font("Segoe UI",9);BackColor=Color.FromArgb(241,244,247);Size=new Size(800,650);MinimumSize=new Size(640,500);TopMost=false;
  StartPosition=FormStartPosition.Manual;Rectangle wa=Screen.PrimaryScreen.WorkingArea;
  Location=cfg.Left<0?new Point(wa.Right-Width-12,wa.Top+46):new Point(cfg.Left,cfg.Top);
  if(!Screen.GetWorkingArea(this).IntersectsWith(Bounds))Location=new Point(wa.Right-Width-12,wa.Top+46);
  TableLayoutPanel root=new TableLayoutPanel();root.Dock=DockStyle.Fill;root.Padding=new Padding(10);root.ColumnCount=1;root.RowCount=8;
  root.RowStyles.Add(new RowStyle(SizeType.Absolute,38));root.RowStyles.Add(new RowStyle(SizeType.Absolute,73));root.RowStyles.Add(new RowStyle(SizeType.Percent,48));root.RowStyles.Add(new RowStyle(SizeType.Absolute,34));root.RowStyles.Add(new RowStyle(SizeType.Percent,27));root.RowStyles.Add(new RowStyle(SizeType.Percent,25));root.RowStyles.Add(new RowStyle(SizeType.Absolute,36));root.RowStyles.Add(new RowStyle(SizeType.Absolute,24));Controls.Add(root);
  banner.Text="  VIGILÂNCIA DOS PINS";banner.Font=new Font("Segoe UI",12,FontStyle.Bold);banner.BackColor=Color.FromArgb(30,53,69);banner.ForeColor=Color.White;banner.TextAlign=ContentAlignment.MiddleLeft;banner.Dock=DockStyle.Fill;Panel header=new Panel(){Dock=DockStyle.Fill,BackColor=banner.BackColor,Margin=new Padding(3)};
  PictureBox headerIcon=new PictureBox(){Image=Util.AppIcon.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom,Dock=DockStyle.Left,Width=36};banner.Margin=new Padding(0);header.Controls.Add(banner);header.Controls.Add(headerIcon);banner.BackColorChanged+=delegate{header.BackColor=banner.BackColor;};root.Controls.Add(header,0,0);
  TableLayoutPanel input=new TableLayoutPanel(){Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=new Padding(0)};
  input.RowStyles.Add(new RowStyle(SizeType.Absolute,31));input.RowStyles.Add(new RowStyle(SizeType.Absolute,38));
  url.Dock=DockStyle.Fill;url.Font=new Font("Segoe UI",10);url.Margin=new Padding(0,3,0,3);url.ShortcutsEnabled=true;url.KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Enter){AddPin();e.SuppressKeyPress=true;}};
  input.Controls.Add(url,0,0);
  FlowLayoutPanel action=new FlowLayoutPanel(){Dock=DockStyle.Fill,WrapContents=false,Margin=new Padding(0)};
  add=Btn("Adicionar este local",delegate{AddPin();});add.AutoSize=false;add.Size=new Size(160,30);
  locations=Btn("Locais cadastrados (0)",delegate{ShowLocations();});locations.AutoSize=false;locations.Size=new Size(181,30);
  action.Controls.Add(add);action.Controls.Add(locations);input.Controls.Add(action,0,1);root.Controls.Add(input,0,1);
  lv.View=View.Details;lv.FullRowSelect=true;lv.MultiSelect=false;lv.HideSelection=false;lv.Dock=DockStyle.Fill;
  lv.Columns.Add("Local",165);lv.Columns.Add("Status atual",165);lv.Columns.Add("Avaliações",73);lv.Columns.Add("Referência",89);lv.Columns.Add("Alarme",100);lv.Columns.Add("Intervalo",80);lv.Columns.Add("Próxima",80);
  ContextMenuStrip pinMenu=new ContextMenuStrip();pinMenu.Items.Add("Reconhecer alarme deste local",null,delegate{Pin q=Selected();if(q!=null){q.Alert=false;Persist();UpdateAlarm();RefreshList();}});pinMenu.Items.Add("Confirmar 5 estrelas (verificadas por mim)",null,delegate{ConfirmFiveStars(Selected());});lv.ContextMenuStrip=pinMenu;lv.SelectedIndexChanged+=delegate{ShowDetails();};lv.DoubleClick+=delegate{IdentifyPin();};root.Controls.Add(lv,0,2);
  FlowLayoutPanel row=new FlowLayoutPanel();row.Dock=DockStyle.Fill;row.WrapContents=false;
  save=Btn("Salvar status",delegate{SaveBaseline();});del=Btn("Excluir",delegate{RemovePin();});open=Btn("Editar local",delegate{IdentifyPin();});all=Btn("Verificar agora",delegate{Scan(true,Selected());});row.Controls.AddRange(new Control[]{save,del,open,all,Btn("Intervalo deste local",delegate{EditInterval(Selected(),this);})});root.Controls.Add(row,0,3);
  TableLayoutPanel notices=new TableLayoutPanel(){Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=new Padding(0)};
  notices.RowStyles.Add(new RowStyle(SizeType.Absolute,22));notices.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  notices.Controls.Add(new Label(){Text="ALTERAÇÕES DETECTADAS — todos os locais",Dock=DockStyle.Fill,Font=new Font("Segoe UI",9,FontStyle.Bold)},0,0);
  eventsBox.Dock=DockStyle.Fill;eventsBox.Multiline=true;eventsBox.ReadOnly=true;eventsBox.ScrollBars=ScrollBars.Vertical;eventsBox.BackColor=Color.White;eventsBox.MouseDoubleClick+=delegate(object sender,MouseEventArgs e){int line=eventsBox.GetLineFromCharIndex(eventsBox.GetCharIndexFromPosition(e.Location));string[] lines=eventsBox.Lines;for(int i=Math.Min(line,lines.Length-1);i>=0;i--){Pin match=cfg.Pins.Find(delegate(Pin q){return q.AlertText!=""&&lines[i].StartsWith(q.Label+" — ");});if(match!=null){SelectPin(match);break;}}};notices.Controls.Add(eventsBox,0,1);root.Controls.Add(notices,0,4);
  details.Dock=DockStyle.Fill;details.Multiline=true;details.ReadOnly=true;details.ScrollBars=ScrollBars.Vertical;details.BackColor=Color.White;root.Controls.Add(details,0,5);
  FlowLayoutPanel bottom=new FlowLayoutPanel();bottom.Dock=DockStyle.Fill;bottom.WrapContents=false;
  ack=Btn("Desativar alarme",delegate{Acknowledge();});settings=Btn("Configurações",delegate{Config();});Button mini=Btn("Recolher",delegate{Collapse();});bottom.Controls.AddRange(new Control[]{ack,settings,mini,Btn("Sobre / versão",delegate{About();}),Btn("Encerrar",delegate{Close();})});root.Controls.Add(bottom,0,6);
  clock.Dock=DockStyle.Fill;clock.ForeColor=Color.FromArgb(65,82,94);clock.TextAlign=ContentAlignment.MiddleLeft;root.Controls.Add(clock,0,7);
  tray=new NotifyIcon();tray.Icon=Util.AppIcon;tray.Visible=true;tray.Text="Ishida Maps Monitor v"+Util.Version;ContextMenuStrip menu=new ContextMenuStrip();menu.Items.Add("Abrir painel",null,delegate{Restore();});menu.Items.Add("Verificar agora",null,delegate{Scan(true);});menu.Items.Add("Locais cadastrados",null,delegate{Restore();ShowLocations();});menu.Items.Add("Desativar alarme",null,delegate{Acknowledge();});menu.Items.Add("Configurações",null,delegate{Restore();Config();});menu.Items.Add("Sobre / versão",null,delegate{Restore();About();});menu.Items.Add("Encerrar monitor",null,delegate{Close();});tray.ContextMenuStrip=menu;tray.DoubleClick+=delegate{Restore();};tray.BalloonTipClicked+=delegate{Restore();};
  lamp.PositionCommitted+=delegate{if(!exit){cfg.LampX=lamp.CenterX;Persist();}};blink.Interval=500;blink.Tick+=delegate{if(exit)return;lit=!lit;lamp.Set(cfg.Glow,cfg.LampSize,lit,lampGreen,lampBlue);};
  schedule.Interval=1000;schedule.Tick+=delegate{Tick();};schedule.Start();
  FormClosing+=delegate{Shutdown();};
  LocationChanged+=delegate{if(loaded&&WindowState==FormWindowState.Normal){cfg.Left=Left;cfg.Top=Top;}};
  Resize+=delegate{if(!exit&&WindowState==FormWindowState.Minimized)Collapse();};Shown+=delegate{loaded=true;RefreshList();UpdateAlarm();if(cfg.Compact)Collapse();else url.Focus();Persist();Tick();};
 }
 Button Btn(string t,EventHandler h){Button b=new Button();b.AutoSize=true;b.Height=28;b.Text=t;b.Margin=new Padding(0,2,5,2);b.Click+=h;return b;}
 Pin Selected(){return lv.SelectedItems.Count>0?lv.SelectedItems[0].Tag as Pin:null;}
 void Shutdown(){
  if(exit)return;exit=true;
  schedule.Stop();blink.Stop();shutdown.Cancel();
  try{Util.Save(cfg);}catch(Exception e){Util.Log("Erro ao encerrar: "+e.Message);}
  tray.Visible=false;ContextMenuStrip menu=tray.ContextMenuStrip;tray.Dispose();if(menu!=null)menu.Dispose();
  if(!lamp.IsDisposed){lamp.Close();lamp.Dispose();}
  schedule.Dispose();blink.Dispose();
 }
 void About(){
  using(Form f=new Form()){f.Text="Sobre Ishida Maps Monitor";f.Icon=Util.AppIcon;f.Font=Font;f.StartPosition=FormStartPosition.CenterParent;f.FormBorderStyle=FormBorderStyle.FixedDialog;f.MaximizeBox=false;f.MinimizeBox=false;f.ClientSize=new Size(485,252);
   PictureBox mark=new PictureBox(){Image=Util.AppIcon.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom,Bounds=new Rectangle(15,15,64,64)};f.Controls.Add(mark);
   Label title=new Label(){Text="Ishida Maps Monitor — versão "+Util.Version,Font=new Font("Segoe UI",12,FontStyle.Bold),AutoSize=true,Location=new Point(95,20)};f.Controls.Add(title);
   Label info=new Label(){Text="Aplicativo desktop x64 • Windows 7 SP1 / 10 / 11\r\n.NET Framework 4.8 • Ishida",AutoSize=true,Location=new Point(95,49)};f.Controls.Add(info);
   TextBox paths=new TextBox(){Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Bounds=new Rectangle(15,90,455,105),Text="Executável: "+Util.Exe+"\r\nDados locais: "+Util.Root+"\r\nProjeto: github.com/arquitetoishida-max/GMAPS-MONITOR"};f.Controls.Add(paths);
   Button copy=Btn("Copiar informações",delegate{Clipboard.SetText(title.Text+"\r\n"+info.Text+"\r\n"+paths.Text);});copy.Location=new Point(15,210);f.Controls.Add(copy);
   Button close=Btn("Fechar",delegate{f.Close();});close.Location=new Point(370,210);f.Controls.Add(close);f.ShowDialog(this);
  }
 }
 void EditInterval(Pin pin,Form parent){
  if(pin==null)return;
  using(Form f=new Form()){f.Text="Intervalo — "+pin.Label;f.Icon=Util.AppIcon;f.Font=Font;f.StartPosition=FormStartPosition.CenterParent;f.FormBorderStyle=FormBorderStyle.FixedDialog;f.ClientSize=new Size(470,160);f.MaximizeBox=false;f.MinimizeBox=false;
   TableLayoutPanel p=new TableLayoutPanel(){Dock=DockStyle.Fill,Padding=new Padding(12),ColumnCount=1,RowCount=4};f.Controls.Add(p);
   p.Controls.Add(new Label(){Text=pin.Label,AutoSize=true,Font=new Font(Font,FontStyle.Bold)});
   p.Controls.Add(new Label(){Text="Minutos entre consultas — apenas este local",AutoSize=true});
   NumericUpDown n=new NumericUpDown(){Minimum=1,Maximum=1440,Value=Util.Interval(pin,cfg.Minutes)};p.Controls.Add(n);
   p.Controls.Add(Btn("Salvar intervalo deste local",delegate{if(cfg.Pins.Contains(pin)){Util.SetPinInterval(pin,(int)n.Value,DateTime.UtcNow);Persist();RefreshList();Tick();}f.Close();}));f.ShowDialog(parent);
  }
 }
 void Persist(){try{Util.Save(cfg);}catch(Exception e){clock.Text="ERRO AO SALVAR: "+e.Message;}}
 void SetClock(string text){if(clock.Text!=text)clock.Text=text;}
 void Tick(){
  if(exit)return;
  if(!running&&!validating&&cfg.Pins.Exists(delegate(Pin p){return Util.Due(p,DateTime.UtcNow);}))Scan();
  if(validating)SetClock("Validando o link do local…");
  else if(running)SetClock("Lendo as páginas do Google Maps (Chrome invisível)…");
  else if(cfg.Pins.Count==0)SetClock("Cole um link do Google Maps e clique Adicionar este local.");
  else {long next=DateTime.MaxValue.Ticks;double calls=0;foreach(Pin p in cfg.Pins){next=Math.Min(next,p.NextUtcTicks);calls+=1440.0/Util.Interval(p,cfg.Minutes);}SetClock("Próxima: "+(next<=0?"agora":new DateTime(next,DateTimeKind.Utc).ToLocalTime().ToString("HH:mm:ss"))+"  •  ~"+Math.Ceiling(calls)+" leituras/dia");}
 }
 void AddPin(){
  string u=url.Text.Trim();ValidateLocation(u,"",null,this,delegate(Pin p){if(url.Text.Trim()==u)url.Clear();SelectPin(p);if(ContainsFocus)url.Focus();});
 }
 void SelectPin(Pin p){foreach(ListViewItem i in lv.Items)if(i.Tag==p){i.Selected=true;break;}}
 string[] PinCells(Pin p){
  string st=p.PlaceId==""&&p.Error!=""?"IDENTIFICAÇÃO PENDENTE":p.Error!=""?"FALHA / NÃO VERIFICADO":Util.Status(p.Current);
  return new string[]{p.Label,st,p.Current==null||p.Current.Reviews==""?"—":p.Current.Reviews,p.Baseline==null?"Não salva":"Salva",p.Alert?(p.GreenAlert?"5 ESTRELAS":p.BlueAlert?"A CONFIRMAR":"ALTERAÇÃO"):p.AlertText!=""?"Reconhecido":"—",Util.Interval(p,cfg.Minutes)+" min",p.NextUtcTicks<=0?"Agora":new DateTime(p.NextUtcTicks,DateTimeKind.Utc).ToLocalTime().ToString("HH:mm")};
 }
 void SyncList(ListView list){
  Pin selected=list.SelectedItems.Count>0?list.SelectedItems[0].Tag as Pin:null;
  list.BeginUpdate();try{
   for(int i=list.Items.Count-1;i>=0;i--)if(!cfg.Pins.Contains(list.Items[i].Tag as Pin))list.Items.RemoveAt(i);
   foreach(Pin p in cfg.Pins){
    ListViewItem item=null;foreach(ListViewItem row in list.Items)if(row.Tag==p){item=row;break;}
    string[] cells=PinCells(p);
    if(item==null){item=new ListViewItem(cells);item.Tag=p;list.Items.Add(item);}
    else for(int i=0;i<cells.Length;i++)if(item.SubItems[i].Text!=cells[i])item.SubItems[i].Text=cells[i];
    Color color=p.Alert?(p.GreenAlert?Color.DarkGreen:p.BlueAlert?Color.RoyalBlue:Color.Firebrick):p.Error!=""?Color.DarkOrange:p.Current!=null&&p.Current.Status=="OPERATIONAL"?Color.DarkGreen:Color.Black;
    if(item.ForeColor!=color)item.ForeColor=color;item.BackColor=p.Alert?(p.GreenAlert?Color.Honeydew:p.BlueAlert?Color.AliceBlue:Color.MistyRose):Color.White;
   }
   if((selected==null||!cfg.Pins.Contains(selected))&&list.SelectedItems.Count==0&&list.Items.Count>0)list.Items[0].Selected=true;
  }finally{list.EndUpdate();}
 }
 void RefreshList(){
  SyncList(lv);if(locations!=null){string caption="Locais cadastrados ("+cfg.Pins.Count+")";if(locations.Text!=caption)locations.Text=caption;}
  ShowDetails();StringBuilder ev=new StringBuilder();foreach(Pin p in cfg.Pins)if(p.AlertText!=""){if(ev.Length>0)ev.AppendLine();ev.AppendLine(p.Label+" — "+(p.Alert?(p.GreenAlert?"5 ESTRELAS":p.BlueAlert?"A CONFIRMAR":"ALTERAÇÃO"):"Reconhecido; referência não atualizada"));ev.AppendLine(p.AlertText);}string report=ev.Length==0?"Nenhuma alteração pendente.":ev.ToString();if(eventsBox.Text!=report)eventsBox.Text=report;if(LocationsChanged!=null)LocationsChanged();
 }
 void ShowDetails(){
  Pin p=Selected();save.Enabled=p!=null&&p.Current!=null&&p.Error=="";del.Enabled=p!=null;open.Enabled=p!=null;string text=PinDetails(p);if(details.Text!=text)details.Text=text;
 }
 string PinDetails(Pin p){if(p==null)return "Adicione um pin, aguarde a leitura e clique Salvar status para estabelecer a referência.";
  Shot s=p.Current;StringBuilder b=new StringBuilder();b.AppendLine(p.Label+"  |  Última tentativa: "+(p.LastTry==""?"—":p.LastTry));
  if(p.Error!="")b.AppendLine("Falha: "+p.Error);if(p.PlaceId=="")b.AppendLine("Identificação pendente. Use Editar local.");else b.AppendLine("Place ID: "+p.PlaceId);b.AppendLine("Link: "+p.Url);
  if(s!=null){b.AppendLine("Última leitura válida: "+s.Time+"  |  "+Util.Status(s));b.AppendLine("Nota: "+(s.Rating==""?"indisponível":s.Rating)+"  |  Avaliações: "+(s.Reviews==""?"indisponível":s.Reviews)+"  |  Fotos: "+(s.PhotoCount!=""?s.PhotoCount:s.PhotoSample!=""?s.PhotoSample.Split('|').Length+" na amostra":"indisponível"));b.AppendLine(s.Address+"  "+s.Phone);if(Util.ValidStarCounts(s))b.AppendLine("Distribuição pública: "+String.Join(" | ",s.PublicStarCounts.Select((n,i)=>(i+1)+"★: "+n).ToArray()));if(s.PublicPageNote!="")b.AppendLine(s.PublicPageNote);if(s.RenderedNote!="")b.AppendLine(s.RenderedNote);if(s.PublicReviewNote!="")b.AppendLine("Verificação das avaliações: "+s.PublicReviewNote);if(s.PhotoMode!="")b.AppendLine("Fotos: "+(s.PhotoMode=="GBP"?"Perfil empresarial completo":"Amostra pública de até 10 fotos"));if(s.PhotoError!="")b.AppendLine("Falha nas fotos: "+s.PhotoError);if(s.ReviewError!="")b.AppendLine("Falha nas avaliações individuais: "+s.ReviewError);else b.AppendLine(s.ReviewStars==null?(s.PublicReviewNote==""?"Notas individuais: consulta por amostra quando o total aumenta.":s.PublicReviewNote):"Avaliações individuais confirmadas: "+s.ReviewStars.Count);}
  b.AppendLine(p.Baseline==null?"REFERÊNCIA NÃO SALVA — clique Salvar status após confirmar o local.":"Referência: "+p.Baseline.Time+" | "+Util.Status(p.Baseline));
  if(p.AlertText!="")b.AppendLine("Último alerta: "+p.AlertText);return b.ToString();
 }
 void SaveBaseline(){SaveBaseline(Selected());}
 void SaveBaseline(Pin p){if(p==null||p.Current==null||p.Error!="")return;if(p.Current.PhotoError!=""||p.Current.ReviewError!=""){if(MessageBox.Show("A leitura completa de fotos ou avaliações falhou. Salvar somente demais dados?","Referência parcial",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;}
  if(MessageBox.Show("Salvar como referência o estado atual de "+p.Label+"?\r\n"+Util.Status(p.Current),"Salvar status",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
  Util.Log("Referência salva: "+p.Label+" | "+Util.Status(p.Current));p.Baseline=Util.Json.Deserialize<Shot>(Util.Json.Serialize(p.Current));p.Signature="";p.Alert=false;p.GreenAlert=false;p.BlueAlert=false;p.AlertText="";Persist();RefreshList();UpdateAlarm();
 }
 void RemovePin(){RemovePin(Selected());}
 void RemovePin(Pin p){if(p==null)return;if(MessageBox.Show("Excluir "+p.Label+" do monitor?","Excluir",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;cfg.Pins.Remove(p);Persist();RefreshList();UpdateAlarm();}
 
 void IdentifyPin(){EditLocation(Selected(),this);}
 void EditLocation(Pin pin,Form parent){
  if(pin==null)return;
  using(Form f=new Form()){f.Text="Editar local — "+pin.Label;f.Icon=Util.AppIcon;f.Font=Font;f.StartPosition=FormStartPosition.CenterParent;f.ClientSize=new Size(580,310);f.FormBorderStyle=FormBorderStyle.FixedDialog;f.MaximizeBox=false;f.MinimizeBox=false;
   TableLayoutPanel p=new TableLayoutPanel(){Dock=DockStyle.Fill,Padding=new Padding(12),ColumnCount=1,RowCount=9};f.Controls.Add(p);
   p.Controls.Add(new Label(){Text="Nome publicado no Google Maps (atualizado automaticamente)",AutoSize=true});
   p.Controls.Add(new Label(){Text=pin.Label,AutoSize=true,ForeColor=Color.DarkGreen});
   p.Controls.Add(new Label(){Text="Link Google Maps",AutoSize=true});
   TextBox link=new TextBox(){Text=pin.Url,Dock=DockStyle.Fill,ShortcutsEnabled=true};p.Controls.Add(link);
   p.Controls.Add(new Label(){Text="Perfil empresarial opcional: accounts/123/locations/456",AutoSize=true});
   TextBox resource=new TextBox(){Text=pin.BusinessResource,Dock=DockStyle.Fill};p.Controls.Add(resource);
   p.Controls.Add(new Label(){Text="Intervalo deste local (minutos)",AutoSize=true});NumericUpDown interval=new NumericUpDown(){Minimum=1,Maximum=1440,Value=Util.Interval(pin,cfg.Minutes)};p.Controls.Add(interval);
   Button ok=Btn("Salvar alterações",delegate{int n=(int)interval.Value;if(link.Text.Trim()==pin.Url&&resource.Text.Trim()==pin.BusinessResource){if(pin.Minutes!=n)Util.SetPinInterval(pin,n,DateTime.UtcNow);Persist();RefreshList();f.Close();return;}ValidateLocation(link.Text.Trim(),resource.Text.Trim(),pin,f,delegate(Pin q){Util.SetPinInterval(q,n,DateTime.UtcNow);Persist();RefreshList();f.Close();});});p.Controls.Add(ok);
   f.ShowDialog(parent);
  }
 }
 void ShowLocations(){
  using(Form f=new Form()){f.Text="Locais cadastrados — gerenciamento";f.Icon=Util.AppIcon;f.Font=Font;f.StartPosition=FormStartPosition.CenterParent;f.Size=new Size(700,480);f.MinimumSize=new Size(620,390);
   TableLayoutPanel p=new TableLayoutPanel(){Dock=DockStyle.Fill,Padding=new Padding(10),ColumnCount=1,RowCount=3};p.RowStyles.Add(new RowStyle(SizeType.Percent,62));p.RowStyles.Add(new RowStyle(SizeType.Absolute,40));p.RowStyles.Add(new RowStyle(SizeType.Percent,38));f.Controls.Add(p);
   ListView list=new ListView(){Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false};list.Columns.Add("Nome publicado",190);list.Columns.Add("Status",175);list.Columns.Add("Avaliações",75);list.Columns.Add("Referência",85);list.Columns.Add("Alarme",100);list.Columns.Add("Intervalo",80);list.Columns.Add("Próxima",80);p.Controls.Add(list,0,0);
   TextBox info=new TextBox(){Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical};p.Controls.Add(info,0,2);
   Func<Pin> selected=delegate{return list.SelectedItems.Count>0?list.SelectedItems[0].Tag as Pin:null;};
   Action refresh=delegate{SyncList(list);string t=PinDetails(selected());if(info.Text!=t)info.Text=t;};
   FlowLayoutPanel row=new FlowLayoutPanel(){Dock=DockStyle.Fill,WrapContents=false};p.Controls.Add(row,0,1);
   row.Controls.Add(Btn("Editar local",delegate{EditLocation(selected(),f);}));
   row.Controls.Add(Btn("Intervalo",delegate{EditInterval(selected(),f);}));
   row.Controls.Add(Btn("Salvar status",delegate{SaveBaseline(selected());}));
   row.Controls.Add(Btn("Excluir",delegate{RemovePin(selected());}));
   row.Controls.Add(Btn("Copiar link",delegate{Pin q=selected();if(q!=null)Clipboard.SetText(q.Url);}));
   row.Controls.Add(Btn("Verificar agora",delegate{Scan(true,selected());}));
   list.SelectedIndexChanged+=delegate{string t=PinDetails(selected());if(info.Text!=t)info.Text=t;};list.DoubleClick+=delegate{EditLocation(selected(),f);};
   LocationsChanged+=refresh;try{refresh();f.ShowDialog(this);}finally{LocationsChanged-=refresh;}
  }
 }
 string ChooseCandidate(Form owner,List<Candidate> candidates){
  string chosen="";using(Form f=new Form()){f.Text="Confirmar o local do link";f.Icon=Util.AppIcon;f.Font=Font;f.StartPosition=FormStartPosition.CenterParent;f.Size=new Size(620,340);
   TableLayoutPanel p=new TableLayoutPanel(){Dock=DockStyle.Fill,Padding=new Padding(10),ColumnCount=1,RowCount=4};p.RowStyles.Add(new RowStyle(SizeType.Absolute,36));p.RowStyles.Add(new RowStyle(SizeType.Percent,100));p.RowStyles.Add(new RowStyle(SizeType.Absolute,30));p.RowStyles.Add(new RowStyle(SizeType.Absolute,35));f.Controls.Add(p);
   p.Controls.Add(new Label(){Text="O link não identifica um único lugar. Confira nome e endereço ou informe o Place ID exato.",AutoSize=true},0,0);
   ListBox list=new ListBox(){Dock=DockStyle.Fill,HorizontalScrollbar=true};foreach(Candidate c in candidates)list.Items.Add(c);p.Controls.Add(list,0,1);
   TextBox id=new TextBox(){Dock=DockStyle.Fill};p.Controls.Add(id,0,2);list.SelectedIndexChanged+=delegate{Candidate c=list.SelectedItem as Candidate;if(c!=null)id.Text=c.Id;};
   p.Controls.Add(Btn("Confirmar identidade",delegate{string x=id.Text.Trim();if(!Regex.IsMatch(x,@"^[A-Za-z0-9_-]{8,250}$")||x.StartsWith("0x")){MessageBox.Show(f,"Selecione um resultado ou informe um Place ID válido.");return;}chosen=x;f.Close();}),0,3);
   f.ShowDialog(owner);
  }return chosen;
 }
 void ValidateLocation(string link,string resource,Pin target,Form owner,Action<Pin> done){
  if(exit)return;if(validating){SetClock("Já existe um link em validação. Aguarde a consulta.");return;}
  if(!Util.ValidLink(link)){MessageBox.Show(owner,"Cole o link HTTPS de compartilhamento de um local real do Google Maps.","Link inválido");return;}
  if(resource!=""&&!Regex.IsMatch(resource,@"^accounts/\d+/locations/\d+$")){MessageBox.Show(owner,"Recurso empresarial inválido.");return;}
  foreach(Pin p in cfg.Pins)if(p!=target&&p.Url==link){MessageBox.Show(owner,"Este link já está cadastrado.");return;}
  validating=true;SetClock("Validando o link do local (lendo a página)…");
  string existingId=target!=null&&target.Url==link?target.PlaceId:"";
  Thread t=new Thread(delegate(){
   try{
    MapsApi api=new MapsApi("","","","",shutdown.Token);string resolved=api.ResolveLink(link);
    if(!MapsApi.IsSpecificPlaceLink(resolved))throw new Exception("O endereço é uma pesquisa, mapa ou rota, não o link de um estabelecimento.");
    Shot shot=RenderedPage.Snapshot(resolved,existingId,shutdown.Token);string id=shot.Identity;
    if(id=="")throw new Exception("Não foi possível identificar o local.");
    string finalId=id;BeginInvoke((MethodInvoker)delegate{
     if(exit)return;validating=false;if(owner.IsDisposed){Tick();return;}
     if(target!=null&&!cfg.Pins.Contains(target)){Tick();return;}
     foreach(Pin p in cfg.Pins)if(p!=target&&p.PlaceId==finalId){MessageBox.Show(owner,"Este local já está cadastrado como "+p.Label+".");Tick();return;}
     if(target!=null&&target.PlaceId!=""&&target.PlaceId!=finalId&&target.Baseline!=null&&MessageBox.Show(owner,"A identidade do local mudou. A referência anterior será removida. Continuar?","Trocar local",MessageBoxButtons.YesNo)!=DialogResult.Yes){Tick();return;}
     Pin q=target??new Pin(){Minutes=cfg.Minutes};bool identityChanged=q.PlaceId!=finalId;bool originChanged=q.BusinessResource!=resource;
     if(identityChanged){q.Baseline=null;q.Current=null;q.Signature="";q.Alert=false;q.GreenAlert=false;q.BlueAlert=false;q.AlertText="";}
     q.Revision++;q.Url=link;q.PlaceId=finalId;q.BusinessResource=resource;q.Label=shot.Name;
     if(target==null)cfg.Pins.Add(q);Apply(q,shot,"");if(originChanged&&q.Baseline!=null)MessageBox.Show(owner,"A origem das fotos e avaliações mudou. Salve novamente o status após conferir a leitura.");
     if(done!=null)done(q);Tick();
    });
   }catch(Exception ex){string e=ex.Message;try{BeginInvoke((MethodInvoker)delegate{if(exit)return;validating=false;if(!owner.IsDisposed)MessageBox.Show(owner,"Local não cadastrado: "+e,"Validação do Google Maps");Tick();});}catch{}}
  });t.IsBackground=true;t.Start();
 }
 void GoogleConfig(){
  using(Form f=new Form()){f.Text="Acesso Google — HTTPS direto";f.Icon=Util.AppIcon;f.Font=Font;f.ClientSize=new Size(520,310);f.StartPosition=FormStartPosition.CenterParent;f.FormBorderStyle=FormBorderStyle.FixedDialog;f.MaximizeBox=false;f.MinimizeBox=false;
   TableLayoutPanel p=new TableLayoutPanel(){Dock=DockStyle.Fill,Padding=new Padding(12),ColumnCount=1};f.Controls.Add(p);
   TextBox api=new TextBox(){Text=Util.Unprotect(cfg.ApiKey),UseSystemPasswordChar=true,Dock=DockStyle.Fill};
   TextBox id=new TextBox(){Text=cfg.ClientId,Dock=DockStyle.Fill};TextBox secret=new TextBox(){Text=Util.Unprotect(cfg.ClientSecret),UseSystemPasswordChar=true,Dock=DockStyle.Fill};TextBox token=new TextBox(){Text=Util.Unprotect(cfg.RefreshToken),UseSystemPasswordChar=true,Dock=DockStyle.Fill};
   p.Controls.Add(new Label(){Text="Chave da Places API (New) — obrigatória; pode gerar custos",AutoSize=true});p.Controls.Add(api);
   p.Controls.Add(new Label(){Text="OAuth Perfil da Empresa (opcional, fotos e avaliações individuais)",AutoSize=true});
   p.Controls.Add(new Label(){Text="Client ID",AutoSize=true});p.Controls.Add(id);p.Controls.Add(new Label(){Text="Client secret",AutoSize=true});p.Controls.Add(secret);p.Controls.Add(new Label(){Text="Refresh token com escopo business.manage",AutoSize=true});p.Controls.Add(token);
   p.Controls.Add(Btn("Salvar credenciais localmente",delegate{try{cfg.ApiKey=Util.Protect(api.Text.Trim());cfg.ClientId=id.Text.Trim();cfg.ClientSecret=Util.Protect(secret.Text.Trim());cfg.RefreshToken=Util.Protect(token.Text.Trim());apiConfigured=Util.Unprotect(cfg.ApiKey)!="";Persist();f.Close();}catch(Exception ex){MessageBox.Show(f,ex.Message);}}));
   f.ShowDialog(this);
  }
 }
 void Collapse(){if(exit)return;if(cfg.Compact&&!Visible)return;cfg.Compact=true;Persist();Hide();}
 void Restore(){if(exit)return;cfg.Compact=false;if(WindowState!=FormWindowState.Normal)WindowState=FormWindowState.Normal;if(!Visible)Show();Activate();Persist();}
 void Scan(bool manual=false,Pin only=null){
  if(exit||running||validating||cfg.Pins.Count==0)return;List<Pin> pins=cfg.Pins.FindAll(delegate(Pin p){return manual?(only==null||only==p):Util.Due(p,DateTime.UtcNow);});if(pins.Count==0)return;running=true;
  // v3: no Google API. Each pin is read from its public page rendered by the installed Chrome/Edge.
  Thread t=new Thread(delegate(){MapsApi api=new MapsApi("","","","",shutdown.Token);foreach(Pin p in pins){if(exit)return;Shot s=null;string error="";int revision=p.Revision;string resolved=p.PlaceId,link=p.Url;try{
   string page=api.ResolveLink(link);s=RenderedPage.Snapshot(page,p.PlaceId,shutdown.Token);resolved=s.Identity;
   // Only the review sector is read: everything else is carried over from the reference so it can never raise an alarm.
   Shot keep=p.Baseline??p.Current;if(keep!=null){s.Name=keep.Name;s.Address=keep.Address;s.Phone=keep.Phone;s.Status=keep.Status;s.Identity=keep.Identity;s.Url=keep.Url;}
   RenderedPage.CheckReviews(p.Baseline,s);
  }catch(Exception ex){error="Leitura da página falhou: "+ex.Message;}
   Shot result=s;string err=error;string id=resolved;try{BeginInvoke((MethodInvoker)delegate{if(exit||!cfg.Pins.Contains(p)||p.Revision!=revision)return;if(p.PlaceId=="")p.PlaceId=id;Apply(p,result,err);});}catch{return;}
  }try{BeginInvoke((MethodInvoker)delegate{running=false;Tick();});}catch{}});
  t.IsBackground=true;t.Start();
 }
 void Apply(Pin p,Shot s,string error){
  if(exit||!cfg.Pins.Contains(p))return;p.LastTry=Util.Now();p.Error=error;Util.SetNext(p,DateTime.UtcNow,cfg.Minutes);
  string delta="";
  if(s!=null){
   // Preserve the existing reference, filling only previously unavailable review metadata when totals match.
   if(p.Baseline!=null&&p.Baseline.Identity==s.Identity&&p.Baseline.Reviews==s.Reviews&&p.Baseline.Rating==s.Rating&&p.Baseline.PublicStarCounts==null&&Util.ValidStarCounts(s)){
    p.Baseline.PublicStarCounts=(int[])s.PublicStarCounts.Clone();
    p.Baseline.PublicPageReviews=s.PublicPageReviews;
   }
   p.Current=s;p.Label=s.Name;
   if(p.Baseline!=null)delta=Util.Delta(p.Baseline,s);if(p.Baseline!=null&&s.ReviewError!="")delta+=(delta==""?"":"\r\n")+"FALHA NA CONSULTA DE AVALIAÇÕES: "+s.ReviewError;if(p.Baseline!=null&&s.PhotoError!="")delta+=(delta==""?"":"\r\n")+"FALHA NA CONSULTA DE FOTOS: "+s.PhotoError;
   if(p.Baseline==null&&s.Status=="CLOSED_PERMANENTLY")delta="Pin consta como permanentemente fechado (sem referência salva).";
  }else if(p.Baseline!=null)delta="FALHA DE CONSULTA (não significa fechamento): "+error;
  bool confirmed=Util.FiveStarOnly(p.Baseline,s);string signature=delta;if(confirmed)signature+="|FIVE";else if(s!=null&&s.PublicReviewResult=="other"&&Util.ReviewIncrease(p.Baseline,s)>0)signature+="|OTHER";if(s!=null&&delta.Contains("Fotos:"))signature+="|"+s.PhotoSample;
  if(delta!=""&&signature!=p.Signature){
   bool positive=confirmed&&(!p.Alert||p.GreenAlert||p.BlueAlert||Util.PendingReviewOnly(p));
   bool blue=!positive&&!Util.Adverse(p.Baseline,s,delta)&&(!p.Alert||p.GreenAlert||p.BlueAlert||Util.PendingReviewOnly(p));
   if(positive)delta=(s.PublicReviewResult=="manual"?"Nova avaliação de 5 estrelas — confirmada pelo usuário ★★★★★":s.PublicReviewResult=="five"?"Nova avaliação de 5 estrelas encontrada na amostra pública ★★★★★":s.PublicReviewResult=="rendered"?"Nova(s) avaliação(ões) de 5 estrelas confirmada(s) na página pública renderizada ★★★★★":s.PublicReviewResult=="newest"?"Nova(s) avaliação(ões) de 5 estrelas confirmada(s) nas mais recentes do Google ★★★★★":s.PublicReviewResult=="histogram"?"Saldo positivo: "+Util.ReviewIncrease(p.Baseline,s)+" nova(s) avaliação(ões) de 5 estrelas na distribuição pública ★★★★★":"Nova avaliação de 5 estrelas confirmada ★★★★★")+"\r\n"+delta;
   else if(s!=null&&Util.ReviewIncrease(p.Baseline,s)>0&&s.ReviewStars==null&&s.PublicReviewResult!="other")delta+="\r\nNota individual não confirmada na amostra pública.";
   else if(s!=null&&s.PublicReviewResult=="other")delta+="\r\nA amostra pública contém avaliação abaixo de 5 estrelas.";
   Util.Log("Alerta: "+p.Label+" | "+delta);p.Alert=true;p.GreenAlert=positive;p.BlueAlert=blue;p.AlertText=p.LastTry+" — "+delta+(p.AlertText==""?"":"\r\n"+p.AlertText);p.Signature=signature;
   tray.BalloonTipTitle="Ishida Maps Monitor — "+p.Label;tray.BalloonTipText=delta.Length>220?delta.Substring(0,220):delta;tray.BalloonTipIcon=p.GreenAlert||p.BlueAlert?ToolTipIcon.Info:ToolTipIcon.Warning;tray.ShowBalloonTip(5000);
  }else if(delta=="")p.Signature="";
  Persist();RefreshList();UpdateAlarm();
 }
 void ConfirmFiveStars(Pin p){
  if(running||validating){MessageBox.Show(this,"Aguarde o término da consulta e tente novamente.");return;}
  if(p==null||!Util.PendingReviewOnly(p)||!Util.ReviewOnlyChange(p.Baseline,p.Current)||p.Current.ReviewStars!=null||p.Current.PublicReviewResult=="other"||p.Error!=""){
   MessageBox.Show(this,"Disponível apenas para alerta de novas avaliações sem outra alteração ou nota inferior confirmada.","Confirmar 5 estrelas");return;
  }
  if(MessageBox.Show(this,"Confirma que todas as "+Util.ReviewIncrease(p.Baseline,p.Current)+" novas avaliação(ões) de "+p.Label+" têm 5 estrelas?","Confirmar manualmente",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
  p.Current.PublicReviewReference=Util.ReviewReference(p.Baseline);p.Current.PublicReviewResult="manual";p.Current.PublicReviewNote="Notas de 5 estrelas confirmadas manualmente.";p.Current.PublicReviewCheckedUtc=DateTime.UtcNow.Ticks;
  p.Signature=Util.Delta(p.Baseline,p.Current)+"|FIVE";p.Alert=true;p.GreenAlert=true;p.BlueAlert=false;
  p.AlertText=Util.Now()+" — Nova avaliação de 5 estrelas — confirmada pelo usuário ★★★★★\r\n"+Util.Delta(p.Baseline,p.Current)+"\r\n"+p.AlertText;
  Util.Log("Confirmação manual de 5 estrelas: "+p.Label);Persist();RefreshList();UpdateAlarm();
 }
 void Acknowledge(){Util.Log("Alarmes reconhecidos pelo usuário");sim=false;foreach(Pin p in cfg.Pins)p.Alert=false;Persist();UpdateAlarm();RefreshList();}
 void UpdateAlarm(){
  if(exit)return;
  bool active=sim,red=sim&&!simGreen&&!simBlue,anyBlue=sim&&simBlue;if(!sim)foreach(Pin p in cfg.Pins)if(p.Alert){active=true;if(p.BlueAlert)anyBlue=true;else if(!p.GreenAlert)red=true;}lampBlue=active&&!red&&anyBlue;lampGreen=active&&!red&&!anyBlue; // simulation shows only its own colour, even with real alerts pending
  if(active){int interval=Math.Max(100,(int)(cfg.Blink*500));if(blink.Interval!=interval)blink.Interval=interval;if(!blink.Enabled)lit=true;lamp.Set(cfg.Glow,cfg.LampSize,lit,lampGreen,lampBlue);if(!lamp.Visible)lamp.Show();lamp.Layer(true);if(!blink.Enabled)blink.Start();}
  else{if(blink.Enabled)blink.Stop();lamp.Set(cfg.Glow,cfg.LampSize,false);if(!lamp.Visible)lamp.Show();lamp.Layer(false);}
  string text=(sim?"  SIMULAÇÃO —":"")+(active?(lampGreen?"  NOVA AVALIAÇÃO DE 5 ESTRELAS":lampBlue?"  AVISO — LEITURA OU NOTA A CONFIRMAR":"  ALARME ATIVO — VERIFIQUE OS PINS"):"  VIGILÂNCIA DOS PINS");if(banner.Text!=text)banner.Text=text;Color color=active?(lampGreen?Color.DarkGreen:lampBlue?Color.SteelBlue:Color.Firebrick):Color.FromArgb(30,53,69);if(banner.BackColor!=color)banner.BackColor=color;
 }
 void Config(){
  int oldGlow=cfg.Glow,oldSize=cfg.LampSize;decimal oldBlink=cfg.Blink;bool accepted=false;
  using(Form f=new Form()){f.Text="Configurações";f.Icon=Util.AppIcon;f.Font=Font;f.FormBorderStyle=FormBorderStyle.FixedDialog;f.StartPosition=FormStartPosition.CenterParent;f.ClientSize=new Size(470,415);f.MaximizeBox=false;f.MinimizeBox=false;
   TableLayoutPanel p=new TableLayoutPanel();p.Dock=DockStyle.Fill;p.Padding=new Padding(12);p.ColumnCount=2;p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,57));p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,43));f.Controls.Add(p);
   NumericUpDown min=new NumericUpDown(){Minimum=1,Maximum=1440,Value=cfg.Minutes};
   NumericUpDown freq=new NumericUpDown(){Minimum=.2M,Maximum=10,DecimalPlaces=1,Increment=.1M,Value=cfg.Blink};
   NumericUpDown glow=new NumericUpDown(){Minimum=10,Maximum=150,Value=cfg.Glow};
   NumericUpDown sz=new NumericUpDown(){Minimum=24,Maximum=160,Value=cfg.LampSize};
   p.Controls.Add(new Label(){Text="Padrão só para novos locais (min)",AutoSize=true},0,0);p.Controls.Add(min,1,0);
   p.Controls.Add(new Label(){Text="Período do pisca (segundos)",AutoSize=true},0,1);p.Controls.Add(freq,1,1);
   p.Controls.Add(new Label(){Text="Tamanho do brilho (px)",AutoSize=true},0,2);p.Controls.Add(glow,1,2);
   p.Controls.Add(new Label(){Text="Tamanho da sirene (px)",AutoSize=true},0,3);p.Controls.Add(sz,1,3);
   p.Controls.Add(new Label(){Text="Repouso: sirene atrás das janelas",AutoSize=true},0,4);
   CheckBox startup=new CheckBox(){Text="Iniciar com Windows",Checked=cfg.Startup,AutoSize=true};p.Controls.Add(startup,0,5);
   p.Controls.Add(new Label(){Text="Alarme: somente a sirene fica por cima",AutoSize=true},0,6);
   Button test=Btn("Simular vermelho",delegate{cfg.Blink=freq.Value;cfg.Glow=(int)glow.Value;cfg.LampSize=(int)sz.Value;sim=!sim||simGreen||simBlue;simGreen=false;simBlue=false;UpdateAlarm();});p.Controls.Add(test,0,7);p.Controls.Add(Btn("Simular verde",delegate{cfg.Blink=freq.Value;cfg.Glow=(int)glow.Value;cfg.LampSize=(int)sz.Value;sim=!sim||!simGreen;simGreen=true;simBlue=false;UpdateAlarm();}),1,7);
   p.Controls.Add(Btn("Simular azul",delegate{cfg.Blink=freq.Value;cfg.Glow=(int)glow.Value;cfg.LampSize=(int)sz.Value;sim=!sim||!simBlue;simBlue=true;simGreen=false;UpdateAlarm();}),0,8);
   Button ok=Btn("Salvar",delegate{
    cfg.Minutes=(int)min.Value;cfg.Blink=freq.Value;cfg.Glow=(int)glow.Value;cfg.LampSize=(int)sz.Value;cfg.NormalizeUiRules();
    try{using(RegistryKey k=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")){if(startup.Checked){k.SetValue("IshidaMapsMonitor",((char)34)+Util.Exe+((char)34)+" --startup");}else k.DeleteValue("IshidaMapsMonitor",false);}cfg.Startup=startup.Checked;}catch(Exception ex){MessageBox.Show(ex.Message);}
    accepted=true;Persist();UpdateAlarm();f.Close();
   });p.Controls.Add(ok,1,8);p.Controls.Add(new Label(){Text="Shift + arrastar: mover sirene no topo",AutoSize=true},0,9);
   f.ShowDialog(this);if(exit)return;if(!accepted){cfg.Glow=oldGlow;cfg.LampSize=oldSize;cfg.Blink=oldBlink;}sim=false;UpdateAlarm();
  }
 }

}
public static class Program{
 [STAThread] public static void Main(string[] args){
  bool first;using(Mutex m=new Mutex(true,"Local\\IshidaMapsMonitor_v1",out first)){
   if(!first){MessageBox.Show("O monitor já está em execução. Abra pelo ícone ao lado do relógio.","Ishida Maps Monitor");return;}
   try{Util.AppIcon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{Util.AppIcon=SystemIcons.Application;}if(Util.AppIcon==null)Util.AppIcon=SystemIcons.Application;
   ServicePointManager.SecurityProtocol=(SecurityProtocolType)3072;Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new MainForm(Array.IndexOf(args,"--startup")>=0));
  }
 }
}
}
