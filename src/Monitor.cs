using System;
using System.Collections.Generic;
using System.Collections;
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

namespace IshidaMonitor {
public class Shot {
 public string Name="",Status="",Address="",Phone="",Rating="",Reviews="",PhotoCount="",PhotoSample="",Url="",Identity="",Time="",PhotoMode="",PhotoError="";
}
public class Pin {
 public string Url="",Label="",Error="",LastTry="",Signature="",PlaceId="",BusinessResource="";
 public Shot Baseline,Current; public bool Alert=false; public string AlertText="";
}
public class Settings {
 public int Minutes=30, Glow=55,LampSize=44; public string LampIdle="Behind",ApiKey="",ClientId="",ClientSecret="",RefreshToken=""; public decimal Blink=1; public bool Startup=false,AlwaysOnTop=true,Compact=false;
 public int Left=-1, Top=-1; public List<Pin> Pins=new List<Pin>();
}
public static class Util {
 public static JavaScriptSerializer Json { get { JavaScriptSerializer j=new JavaScriptSerializer(); j.MaxJsonLength=16000000; return j; } }
 public static string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Ishida Maps Monitor");
 public static string FileName=Path.Combine(Root,"monitor.json");
 public static string Exe=Application.ExecutablePath;
 public static Icon AppIcon;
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
  return String.Join("\r\n",r.ToArray());
 }
 static void Add(List<string> r,string k,string a,string b){if(a!=""&&b!=""&&a!=b)r.Add(k+": "+a+" → "+b);}
 public static string Status(Shot s){if(s==null)return "SEM LEITURA";if(s.Status=="CLOSED_PERMANENTLY")return "FECHADO PERMANENTE";if(s.Status=="CLOSED_TEMPORARILY")return "FECHADO TEMPORÁRIO";if(s.Status=="OPERATIONAL")return "OPERACIONAL";return "INDETERMINADO";}
}
public class Lamp : Form {
 bool lit=true; int glow,size=44; public event EventHandler Clicked;
 public Lamp(){
  FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;BackColor=Color.Black;DoubleBuffered=true;Cursor=Cursors.Hand;
  MouseClick+=delegate{if(Clicked!=null)Clicked(this,EventArgs.Empty);};Text="Ishida Maps Monitor — Alarme";
 }
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{get{CreateParams c=base.CreateParams;c.ExStyle|=0x08000000|0x80|0x00080000;return c;}}
 public void Set(int g,int sz,bool on){glow=g;size=sz;lit=on;int w=Math.Max(sz+12,g*2+12);Size=new Size(w,Math.Max(sz+8,g+sz/2+8));Rectangle r=Screen.PrimaryScreen.Bounds;Location=new Point(r.Right-177-w/2,r.Top);Render();}
 [DllImport("user32.dll",SetLastError=true)] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int cx,int cy,uint flags);
 public void Layer(bool front){TopMost=front;SetWindowPos(Handle,new IntPtr(front?-1:1),0,0,0,0,0x0001|0x0002|0x0010);}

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
 protected override void OnShown(EventArgs e){base.OnShown(e);Render();}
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
  if(lit){using(GraphicsPath path=new GraphicsPath()){path.AddEllipse(cx-radius,cy-radius,radius*2,radius*2);using(PathGradientBrush b=new PathGradientBrush(path)){b.CenterColor=Color.FromArgb(195,255,30,30);b.SurroundColors=new Color[]{Color.FromArgb(0,255,30,30)};g.FillPath(b,path);}}}
  g.TranslateTransform(cx,0);g.ScaleTransform(scale,scale);cx=0;
  using(SolidBrush b=new SolidBrush(Color.FromArgb(65,69,72)))g.FillRectangle(b,cx-15,0,30,5);
  using(SolidBrush b=new SolidBrush(lit?Color.FromArgb(242,51,51):Color.FromArgb(128,32,35))){g.FillRectangle(b,cx-11,5,22,15);g.FillEllipse(b,cx-11,11,22,20);}
  using(Pen p=new Pen(lit?Color.Red:Color.Maroon,2)){p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;g.DrawLine(p,cx-18,18,cx-25,18);g.DrawLine(p,cx+18,18,cx+25,18);g.DrawLine(p,cx-14,33,cx-19,38);g.DrawLine(p,cx+14,33,cx+19,38);g.DrawLine(p,cx,35,cx,42);}
 }
}
public class MainForm : Form{
 Settings cfg; ListView lv=new ListView();TextBox url=new TextBox(),details=new TextBox();Label banner=new Label(),clock=new Label();
 NotifyIcon tray;Lamp lamp=new Lamp();Form badge=new Form();Label badgeText=new Label();System.Windows.Forms.Timer schedule=new System.Windows.Forms.Timer(),blink=new System.Windows.Forms.Timer();
 DateTime due=DateTime.Now;bool running=false,sim=false,lit=true,exit=false,loaded=false;Button add,save,del,all,ack,settings,open;
 public MainForm(bool autoStart){
  cfg=Util.Load();cfg.Minutes=Math.Max(1,Math.Min(1440,cfg.Minutes));cfg.Glow=Math.Max(10,Math.Min(150,cfg.Glow));cfg.LampSize=Math.Max(24,Math.Min(160,cfg.LampSize));cfg.Blink=Math.Max(.2M,Math.Min(10M,cfg.Blink));
  if(autoStart)cfg.Compact=true;
  try{using(RegistryKey k=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")){cfg.Startup=k!=null&&k.GetValue("IshidaMapsMonitor")!=null;}}catch{}
  Text="ISHIDA MAPS MONITOR";Icon=Util.AppIcon;Font=new Font("Segoe UI",9);BackColor=Color.FromArgb(241,244,247);Size=new Size(620,450);MinimumSize=new Size(520,380);TopMost=cfg.AlwaysOnTop;
  StartPosition=FormStartPosition.Manual;Rectangle wa=Screen.PrimaryScreen.WorkingArea;
  Location=cfg.Left<0?new Point(wa.Right-Width-12,wa.Top+46):new Point(cfg.Left,cfg.Top);
  if(!Screen.GetWorkingArea(this).IntersectsWith(Bounds))Location=new Point(wa.Right-Width-12,wa.Top+46);
  TableLayoutPanel root=new TableLayoutPanel();root.Dock=DockStyle.Fill;root.Padding=new Padding(10);root.ColumnCount=1;root.RowCount=7;
  root.RowStyles.Add(new RowStyle(SizeType.Absolute,38));root.RowStyles.Add(new RowStyle(SizeType.Absolute,34));root.RowStyles.Add(new RowStyle(SizeType.Percent,66));root.RowStyles.Add(new RowStyle(SizeType.Absolute,34));root.RowStyles.Add(new RowStyle(SizeType.Percent,34));root.RowStyles.Add(new RowStyle(SizeType.Absolute,36));root.RowStyles.Add(new RowStyle(SizeType.Absolute,24));Controls.Add(root);
  banner.Text="  VIGILÂNCIA DOS PINS";banner.Font=new Font("Segoe UI",12,FontStyle.Bold);banner.BackColor=Color.FromArgb(30,53,69);banner.ForeColor=Color.White;banner.TextAlign=ContentAlignment.MiddleLeft;banner.Dock=DockStyle.Fill;root.Controls.Add(banner,0,0);
  TableLayoutPanel input=new TableLayoutPanel();input.Dock=DockStyle.Fill;input.ColumnCount=2;input.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));input.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,95));
  url.Dock=DockStyle.Fill;url.Font=new Font("Segoe UI",10);url.Margin=new Padding(0,5,4,4);url.KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Enter){AddPin();e.SuppressKeyPress=true;}};
  add=Btn("Adicionar",delegate{AddPin();});add.Dock=DockStyle.Fill;input.Controls.Add(url,0,0);input.Controls.Add(add,1,0);root.Controls.Add(input,0,1);
  lv.View=View.Details;lv.FullRowSelect=true;lv.MultiSelect=false;lv.HideSelection=false;lv.Dock=DockStyle.Fill;
  lv.Columns.Add("Local",165);lv.Columns.Add("Status atual",165);lv.Columns.Add("Avaliações",73);lv.Columns.Add("Referência",89);lv.Columns.Add("Alarme",64);
  lv.SelectedIndexChanged+=delegate{ShowDetails();};lv.DoubleClick+=delegate{IdentifyPin();};root.Controls.Add(lv,0,2);
  FlowLayoutPanel row=new FlowLayoutPanel();row.Dock=DockStyle.Fill;row.WrapContents=false;
  save=Btn("Salvar status",delegate{SaveBaseline();});del=Btn("Excluir",delegate{RemovePin();});open=Btn("Identificar pin",delegate{IdentifyPin();});all=Btn("Verificar agora",delegate{Scan();});row.Controls.AddRange(new Control[]{save,del,open,all});root.Controls.Add(row,0,3);
  details.Dock=DockStyle.Fill;details.Multiline=true;details.ReadOnly=true;details.ScrollBars=ScrollBars.Vertical;details.BackColor=Color.White;root.Controls.Add(details,0,4);
  FlowLayoutPanel bottom=new FlowLayoutPanel();bottom.Dock=DockStyle.Fill;bottom.WrapContents=false;
  ack=Btn("Desativar alarme",delegate{Acknowledge();});settings=Btn("Configurações",delegate{Config();});Button mini=Btn("Recolher",delegate{Collapse();});bottom.Controls.AddRange(new Control[]{ack,settings,mini});root.Controls.Add(bottom,0,5);
  clock.Dock=DockStyle.Fill;clock.ForeColor=Color.FromArgb(65,82,94);clock.TextAlign=ContentAlignment.MiddleLeft;root.Controls.Add(clock,0,6);
  tray=new NotifyIcon();tray.Icon=Util.AppIcon;tray.Visible=true;tray.Text="Ishida Maps Monitor";ContextMenuStrip menu=new ContextMenuStrip();menu.Items.Add("Abrir painel",null,delegate{Restore();});menu.Items.Add("Verificar agora",null,delegate{Scan();});menu.Items.Add("Desativar alarme",null,delegate{Acknowledge();});menu.Items.Add("Configurações",null,delegate{Restore();Config();});menu.Items.Add("Encerrar monitor",null,delegate{exit=true;Close();});tray.ContextMenuStrip=menu;tray.DoubleClick+=delegate{Restore();};tray.BalloonTipClicked+=delegate{Restore();};
  badge.FormBorderStyle=FormBorderStyle.None;badge.ShowInTaskbar=false;badge.TopMost=cfg.AlwaysOnTop;badge.BackColor=Color.FromArgb(30,53,69);badge.Size=new Size(245,44);badge.StartPosition=FormStartPosition.Manual;badge.Location=new Point(wa.Right-257,wa.Top+45);badge.Cursor=Cursors.Hand;
  PictureBox mark=new PictureBox();mark.Image=Util.AppIcon.ToBitmap();mark.SizeMode=PictureBoxSizeMode.Zoom;mark.Size=new Size(36,36);mark.Location=new Point(4,4);mark.Click+=delegate{Restore();};badge.Controls.Add(mark);
  badgeText.ForeColor=Color.White;badgeText.Font=new Font("Segoe UI",9,FontStyle.Bold);badgeText.TextAlign=ContentAlignment.MiddleLeft;badgeText.SetBounds(44,0,200,44);badgeText.Cursor=Cursors.Hand;badgeText.Click+=delegate{Restore();};badge.Controls.Add(badgeText);badge.Click+=delegate{Restore();};badge.FormClosing+=delegate(object o,FormClosingEventArgs e){if(!exit&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Restore();}};
  lamp.Clicked+=delegate{Restore();};blink.Interval=500;blink.Tick+=delegate{lit=!lit;lamp.Set(cfg.Glow,cfg.LampSize,lit);};
  schedule.Interval=1000;schedule.Tick+=delegate{Tick();};schedule.Start();
  FormClosing+=delegate(object s,FormClosingEventArgs e){if(!exit&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Collapse();return;}exit=true;Persist();tray.Visible=false;tray.Dispose();lamp.Close();badge.Close();};
  LocationChanged+=delegate{if(loaded&&WindowState==FormWindowState.Normal){cfg.Left=Left;cfg.Top=Top;}};
  Resize+=delegate{if(WindowState==FormWindowState.Minimized)Collapse();};Shown+=delegate{loaded=true;RefreshList();UpdateAlarm();if(cfg.Compact)Collapse();Tick();};
 }
 Button Btn(string t,EventHandler h){Button b=new Button();b.AutoSize=true;b.Height=28;b.Text=t;b.Margin=new Padding(0,2,5,2);b.Click+=h;return b;}
 Pin Selected(){return lv.SelectedItems.Count>0?lv.SelectedItems[0].Tag as Pin:null;}
 void Persist(){try{Util.Save(cfg);}catch(Exception e){clock.Text="ERRO AO SALVAR: "+e.Message;}}
 void Tick(){if(lamp.Visible&&!blink.Enabled&&cfg.LampIdle=="Behind")lamp.Layer(false);if(!running&&DateTime.Now>=due&&cfg.Pins.Count>0&&Util.Unprotect(cfg.ApiKey)!="")Scan();if(running)clock.Text="Consultando Google Maps…";else if(Util.Unprotect(cfg.ApiKey)=="")clock.Text="Configure a chave da Places API em Configurações.";else if(cfg.Pins.Count==0)clock.Text="Cole um link do Google Maps e clique Adicionar.";else clock.Text="Próxima verificação: "+due.ToString("HH:mm:ss")+"  •  Intervalo: "+cfg.Minutes+" min";}
 void AddPin(){
  string u=url.Text.Trim();if(!Util.ValidLink(u)){MessageBox.Show("Cole o link HTTPS de compartilhamento do pin no Google Maps.","Link inválido");return;}
  foreach(Pin p in cfg.Pins)if(p.Url==u){MessageBox.Show("Este link já está cadastrado.");return;}
  Pin q=new Pin();q.Url=u;q.PlaceId=MapsApi.PlaceIdFromLink(u);q.Label="Novo pin "+(cfg.Pins.Count+1);cfg.Pins.Add(q);url.Clear();Persist();RefreshList();SelectPin(q);if(!running&&Util.Unprotect(cfg.ApiKey)!="")Scan();else due=DateTime.Now;
 }
 void SelectPin(Pin p){foreach(ListViewItem i in lv.Items)if(i.Tag==p){i.Selected=true;i.Focused=true;break;}}
 void RefreshList(){
  Pin old=Selected();lv.BeginUpdate();lv.Items.Clear();
  foreach(Pin p in cfg.Pins){
   string st=p.PlaceId==""&&p.Error!=""?"IDENTIFICAÇÃO PENDENTE":p.Error!=""?"FALHA / NÃO VERIFICADO":Util.Status(p.Current);
   ListViewItem i=new ListViewItem(new string[]{p.Label,st,p.Current==null||p.Current.Reviews==""?"—":p.Current.Reviews,p.Baseline==null?"Não salva":"Salva",p.Alert?"ATIVO":"—"});
   i.Tag=p;i.ForeColor=p.Alert?Color.Firebrick:p.Error!=""?Color.DarkOrange:p.Current!=null&&p.Current.Status=="OPERATIONAL"?Color.DarkGreen:Color.Black;lv.Items.Add(i);
  }lv.EndUpdate();if(old!=null)SelectPin(old);else if(lv.Items.Count>0)lv.Items[0].Selected=true;ShowDetails();UpdateBadge();
 }
 void ShowDetails(){
  Pin p=Selected();save.Enabled=p!=null&&p.Current!=null&&p.Error=="";del.Enabled=p!=null;open.Enabled=p!=null&&!running;if(p==null){details.Text="Adicione um pin, aguarde a leitura e clique Salvar status para estabelecer a referência.";return;}
  Shot s=p.Current;StringBuilder b=new StringBuilder();b.AppendLine(p.Label+"  |  Última tentativa: "+(p.LastTry==""?"—":p.LastTry));
  if(p.Error!="")b.AppendLine("Falha: "+p.Error);if(p.PlaceId=="")b.AppendLine("Identificação pendente. Use Identificar pin.");else b.AppendLine("Place ID: "+p.PlaceId);
  if(s!=null){b.AppendLine("Última leitura válida: "+s.Time+"  |  "+Util.Status(s));b.AppendLine("Nota: "+(s.Rating==""?"indisponível":s.Rating)+"  |  Avaliações: "+(s.Reviews==""?"indisponível":s.Reviews)+"  |  Fotos: "+(s.PhotoCount!=""?s.PhotoCount:s.PhotoSample!=""?s.PhotoSample.Split('|').Length+" na amostra":"indisponível"));b.AppendLine(s.Address+"  "+s.Phone);if(s.PhotoMode!="")b.AppendLine("Fotos: "+(s.PhotoMode=="GBP"?"Perfil empresarial completo":"Amostra pública de até 10 fotos"));if(s.PhotoError!="")b.AppendLine("Falha nas fotos: "+s.PhotoError);}
  b.AppendLine(p.Baseline==null?"REFERÊNCIA NÃO SALVA — clique Salvar status após confirmar o local.":"Referência: "+p.Baseline.Time+" | "+Util.Status(p.Baseline));
  if(p.AlertText!="")b.AppendLine("Último alerta: "+p.AlertText);details.Text=b.ToString();
 }
 void SaveBaseline(){
  Pin p=Selected();if(p==null||p.Current==null||p.Error!="")return;if(p.Current.PhotoError!=""){if(MessageBox.Show("A leitura de fotos falhou. Salvar somente demais dados?","Referência parcial",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;}
  if(MessageBox.Show("Salvar como referência o estado atual de "+p.Label+"?\r\n"+Util.Status(p.Current),"Salvar status",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
  Util.Log("Referência salva: "+p.Label+" | "+Util.Status(p.Current));p.Baseline=Util.Json.Deserialize<Shot>(Util.Json.Serialize(p.Current));p.Signature="";p.Alert=false;p.AlertText="";Persist();RefreshList();UpdateAlarm();
 }
 void RemovePin(){Pin p=Selected();if(p==null)return;if(MessageBox.Show("Excluir "+p.Label+" do monitor?","Excluir",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;cfg.Pins.Remove(p);Persist();RefreshList();UpdateAlarm();}
 
 void IdentifyPin(){
  Pin pin=Selected();if(pin==null||running)return;
  bool changed=false;using(Form f=new Form()){f.Text="Identificar pin — "+pin.Label;f.Icon=Util.AppIcon;f.Font=Font;f.StartPosition=FormStartPosition.CenterParent;f.ClientSize=new Size(600,415);f.MinimumSize=new Size(550,410);
   TableLayoutPanel p=new TableLayoutPanel();p.Dock=DockStyle.Fill;p.Padding=new Padding(12);p.ColumnCount=1;p.RowCount=8;
   p.RowStyles.Add(new RowStyle(SizeType.Absolute,26));p.RowStyles.Add(new RowStyle(SizeType.Absolute,30));p.RowStyles.Add(new RowStyle(SizeType.Absolute,34));p.RowStyles.Add(new RowStyle(SizeType.Percent,100));p.RowStyles.Add(new RowStyle(SizeType.Absolute,24));p.RowStyles.Add(new RowStyle(SizeType.Absolute,30));p.RowStyles.Add(new RowStyle(SizeType.Absolute,24));p.RowStyles.Add(new RowStyle(SizeType.Absolute,34));f.Controls.Add(p);
   p.Controls.Add(new Label(){Text="Confirme a identidade. Nunca selecionamos um resultado ambíguo.",AutoSize=true},0,0);
   TextBox query=new TextBox(){Text=MapsApi.SearchText(pin.Url),Dock=DockStyle.Fill};p.Controls.Add(query,0,1);
   FlowLayoutPanel buttons=new FlowLayoutPanel(){Dock=DockStyle.Fill,WrapContents=false};p.Controls.Add(buttons,0,2);
   ListBox matches=new ListBox(){Dock=DockStyle.Fill,HorizontalScrollbar=true};p.Controls.Add(matches,0,3);
   TextBox pid=new TextBox(){Text=pin.PlaceId,Dock=DockStyle.Fill};p.Controls.Add(new Label(){Text="Place ID (resultado selecionado ou informe manualmente)",AutoSize=true},0,4);p.Controls.Add(pid,0,5);
   p.Controls.Add(new Label(){Text="Perfil empresarial opcional: accounts/123/locations/456",AutoSize=true},0,6);
   TableLayoutPanel row=new TableLayoutPanel(){Dock=DockStyle.Fill,ColumnCount=2};row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,100));p.Controls.Add(row,0,7);
   TextBox resource=new TextBox(){Text=pin.BusinessResource,Dock=DockStyle.Fill};row.Controls.Add(resource,0,0);
   matches.SelectedIndexChanged+=delegate{Candidate c=matches.SelectedItem as Candidate;if(c!=null)pid.Text=c.Id;};
   Button search=Btn("Buscar candidatos",delegate{});buttons.Controls.Add(search);Button copy=Btn("Copiar link",delegate{Clipboard.SetText(pin.Url);});buttons.Controls.Add(copy);
   search.Click+=delegate{
    string key=Util.Unprotect(cfg.ApiKey);if(key==""){MessageBox.Show("Configure a chave da Places API primeiro.");return;}string q=query.Text.Trim();search.Enabled=false;matches.Items.Clear();
    Thread t=new Thread(delegate(){try{MapsApi api=new MapsApi(key,"","","");string u=pin.Url;try{u=api.ResolveLink(u);}catch{}string term=q;if(term=="")term=MapsApi.SearchText(u);string direct=MapsApi.PlaceIdFromLink(u);
      List<Candidate> found=new List<Candidate>();if(direct!=""){Shot s=api.Query(direct,"");found.Add(new Candidate(){Id=direct,Name=s.Name,Address=s.Address,MapsUri=s.Url});}else found=api.Search(term,u);
      if(!f.IsDisposed)f.BeginInvoke((MethodInvoker)delegate{search.Enabled=true;foreach(Candidate c in found)matches.Items.Add(c);if(found.Count==0)MessageBox.Show(f,"Nenhum candidato encontrado.");});
     }catch(Exception ex){string error=ex.Message;try{if(!f.IsDisposed)f.BeginInvoke((MethodInvoker)delegate{search.Enabled=true;MessageBox.Show(f,error);});}catch{}}});t.IsBackground=true;t.Start();
   };
   Button ok=Btn("Confirmar",delegate{
    string id=pid.Text.Trim(),res=resource.Text.Trim();
    if(!Regex.IsMatch(id,@"^[A-Za-z0-9_-]{8,250}$")||id.StartsWith("0x")||(res!=""&&!Regex.IsMatch(res,@"^accounts/\d+/locations/\d+$"))){MessageBox.Show(f,"Place ID ou recurso empresarial inválido.");return;}
    if(pin.PlaceId!=""&&pin.PlaceId!=id&&pin.Baseline!=null&&MessageBox.Show(f,"A identidade será alterada e a referência anterior será removida. Continuar?","Trocar pin",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
    if(pin.PlaceId!=id){pin.Baseline=null;pin.Current=null;pin.Signature="";pin.Alert=false;pin.AlertText="";}else if(pin.BusinessResource!=res&&pin.Baseline!=null)MessageBox.Show(f,"A origem de fotos mudou. Salve o status novamente após a nova leitura.");
    pin.PlaceId=id;pin.BusinessResource=res;pin.Error="";pin.LastTry="";changed=true;Persist();f.Close();
   });row.Controls.Add(ok,1,0);f.ShowDialog(this);
  }
  if(changed){RefreshList();UpdateAlarm();due=DateTime.Now;if(!running&&Util.Unprotect(cfg.ApiKey)!="")Scan();}
 }
 void GoogleConfig(){
  using(Form f=new Form()){f.Text="Acesso Google — HTTPS direto";f.Icon=Util.AppIcon;f.Font=Font;f.ClientSize=new Size(520,310);f.StartPosition=FormStartPosition.CenterParent;f.FormBorderStyle=FormBorderStyle.FixedDialog;f.MaximizeBox=false;f.MinimizeBox=false;
   TableLayoutPanel p=new TableLayoutPanel(){Dock=DockStyle.Fill,Padding=new Padding(12),ColumnCount=1};f.Controls.Add(p);
   TextBox api=new TextBox(){Text=Util.Unprotect(cfg.ApiKey),UseSystemPasswordChar=true,Dock=DockStyle.Fill};
   TextBox id=new TextBox(){Text=cfg.ClientId,Dock=DockStyle.Fill};TextBox secret=new TextBox(){Text=Util.Unprotect(cfg.ClientSecret),UseSystemPasswordChar=true,Dock=DockStyle.Fill};TextBox token=new TextBox(){Text=Util.Unprotect(cfg.RefreshToken),UseSystemPasswordChar=true,Dock=DockStyle.Fill};
   p.Controls.Add(new Label(){Text="Chave da Places API (New) — obrigatória; pode gerar custos",AutoSize=true});p.Controls.Add(api);
   p.Controls.Add(new Label(){Text="OAuth Perfil da Empresa (opcional, para todas as fotos dos seus pins)",AutoSize=true});
   p.Controls.Add(new Label(){Text="Client ID",AutoSize=true});p.Controls.Add(id);p.Controls.Add(new Label(){Text="Client secret",AutoSize=true});p.Controls.Add(secret);p.Controls.Add(new Label(){Text="Refresh token com escopo business.manage",AutoSize=true});p.Controls.Add(token);
   p.Controls.Add(Btn("Salvar credenciais localmente",delegate{try{cfg.ApiKey=Util.Protect(api.Text.Trim());cfg.ClientId=id.Text.Trim();cfg.ClientSecret=Util.Protect(secret.Text.Trim());cfg.RefreshToken=Util.Protect(token.Text.Trim());Persist();due=DateTime.Now;f.Close();}catch(Exception ex){MessageBox.Show(f,ex.Message);}}));
   f.ShowDialog(this);
  }
 }
 void Collapse(){cfg.Compact=true;Persist();Hide();UpdateBadge();badge.Show();}
 void Restore(){cfg.Compact=false;badge.Hide();Show();WindowState=FormWindowState.Normal;Activate();Persist();}
 void UpdateBadge(){int alarms=0,bad=0,unsaved=0;foreach(Pin p in cfg.Pins){if(p.Alert)alarms++;if(p.Error!="")bad++;if(p.Baseline==null)unsaved++;}
  badge.BackColor=alarms>0||sim?Color.Firebrick:bad>0?Color.DarkOrange:Color.FromArgb(30,53,69);
  badgeText.Text="ISHIDA MAPS MONITOR\r\n"+cfg.Pins.Count+" pin(s) • "+(alarms>0||sim?"ALARME":bad>0?"FALHA":unsaved>0?"SEM REFERÊNCIA":"VIGIANDO");
 }
 void Scan(){
  if(running||cfg.Pins.Count==0)return;if(Util.Unprotect(cfg.ApiKey)==""){MessageBox.Show("Configure a chave da Places API primeiro.");return;}running=true;all.Enabled=false;List<Pin> pins=new List<Pin>(cfg.Pins);
  string key=Util.Unprotect(cfg.ApiKey),cid=cfg.ClientId,secret=Util.Unprotect(cfg.ClientSecret),refresh=Util.Unprotect(cfg.RefreshToken);
  Thread t=new Thread(delegate(){MapsApi api=new MapsApi(key,cid,secret,refresh);foreach(Pin p in pins){Shot s=null;string error="";string resolved=p.PlaceId;try{
   if(resolved==""){string u=api.ResolveLink(p.Url);resolved=MapsApi.PlaceIdFromLink(u);if(resolved=="")resolved=api.ExactCid(u);}
   if(resolved=="")throw new Exception("O link não contém um Place ID inequívoco. Use Identificar pin.");
   s=api.Query(resolved,p.BusinessResource);
  }catch(Exception ex){error=ex.Message;}
   Shot result=s;string err=error;string id=resolved;try{BeginInvoke((MethodInvoker)delegate{if(cfg.Pins.Contains(p)&&p.PlaceId=="")p.PlaceId=id;Apply(p,result,err);});}catch{return;}
  }try{BeginInvoke((MethodInvoker)delegate{running=false;all.Enabled=true;due=DateTime.Now.AddMinutes(cfg.Minutes);foreach(Pin p in cfg.Pins)if(p.LastTry==""){due=DateTime.Now;break;}Tick();});}catch{}});
  t.IsBackground=true;t.Start();
 }
 void Apply(Pin p,Shot s,string error){
  if(!cfg.Pins.Contains(p))return;p.LastTry=Util.Now();p.Error=error;
  string delta="";
  if(s!=null){
   p.Current=s;p.Label=s.Name;
   if(p.Baseline!=null)delta=Util.Delta(p.Baseline,s);if(p.Baseline!=null&&s.PhotoError!="")delta+=(delta==""?"":"\r\n")+"FALHA NA CONSULTA DE FOTOS: "+s.PhotoError;
   if(p.Baseline==null&&s.Status=="CLOSED_PERMANENTLY")delta="Pin consta como permanentemente fechado (sem referência salva).";
  }else if(p.Baseline!=null)delta="FALHA DE CONSULTA (não significa fechamento): "+error;
  string signature=delta; if(s!=null&&delta.Contains("Fotos:"))signature+="|"+s.PhotoSample;
  if(delta!=""&&signature!=p.Signature){
   Util.Log("Alerta: "+p.Label+" | "+delta);p.Alert=true;p.AlertText=p.LastTry+" — "+delta;p.Signature=signature;
   tray.BalloonTipTitle="Ishida Maps Monitor — "+p.Label;tray.BalloonTipText=delta.Length>220?delta.Substring(0,220):delta;tray.BalloonTipIcon=ToolTipIcon.Warning;tray.ShowBalloonTip(5000);
  }else if(delta=="")p.Signature="";
  Persist();RefreshList();UpdateAlarm();
 }
 void Acknowledge(){Util.Log("Alarmes reconhecidos pelo usuário");sim=false;foreach(Pin p in cfg.Pins)p.Alert=false;Persist();UpdateAlarm();RefreshList();}
 void UpdateAlarm(){
  bool active=sim;foreach(Pin p in cfg.Pins)if(p.Alert)active=true;
  if(active){blink.Interval=Math.Max(100,(int)(cfg.Blink*500));lit=true;lamp.Set(cfg.Glow,cfg.LampSize,lit);if(!lamp.Visible)lamp.Show();lamp.Layer(true);blink.Start();}
  else{blink.Stop();if(cfg.LampIdle=="Hidden")lamp.Hide();else{lamp.Set(cfg.Glow,cfg.LampSize,false);if(!lamp.Visible)lamp.Show();lamp.Layer(cfg.LampIdle=="Above");}}
  banner.Text=active?"  ALARME ATIVO — VERIFIQUE OS PINS":"  VIGILÂNCIA DOS PINS";banner.BackColor=active?Color.Firebrick:Color.FromArgb(30,53,69);UpdateBadge();
 }
 void Config(){
  int oldGlow=cfg.Glow,oldSize=cfg.LampSize;decimal oldBlink=cfg.Blink;bool accepted=false;
  using(Form f=new Form()){f.Text="Configurações";f.Icon=Util.AppIcon;f.Font=Font;f.FormBorderStyle=FormBorderStyle.FixedDialog;f.StartPosition=FormStartPosition.CenterParent;f.ClientSize=new Size(470,380);f.MaximizeBox=false;f.MinimizeBox=false;
   TableLayoutPanel p=new TableLayoutPanel();p.Dock=DockStyle.Fill;p.Padding=new Padding(12);p.ColumnCount=2;p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,57));p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,43));f.Controls.Add(p);
   NumericUpDown min=new NumericUpDown(){Minimum=1,Maximum=1440,Value=cfg.Minutes};
   NumericUpDown freq=new NumericUpDown(){Minimum=.2M,Maximum=10,DecimalPlaces=1,Increment=.1M,Value=cfg.Blink};
   NumericUpDown glow=new NumericUpDown(){Minimum=10,Maximum=150,Value=cfg.Glow};
   NumericUpDown sz=new NumericUpDown(){Minimum=24,Maximum=160,Value=cfg.LampSize};
   ComboBox idle=new ComboBox(){DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill};idle.Items.AddRange(new object[]{"Atrás dos aplicativos","Oculta","Sobre os aplicativos"});idle.SelectedIndex=cfg.LampIdle=="Hidden"?1:cfg.LampIdle=="Above"?2:0;
   p.Controls.Add(new Label(){Text="Intervalo de consulta (min)",AutoSize=true},0,0);p.Controls.Add(min,1,0);
   p.Controls.Add(new Label(){Text="Período do pisca (segundos)",AutoSize=true},0,1);p.Controls.Add(freq,1,1);
   p.Controls.Add(new Label(){Text="Tamanho do brilho (px)",AutoSize=true},0,2);p.Controls.Add(glow,1,2);
   p.Controls.Add(new Label(){Text="Tamanho da sirene (px)",AutoSize=true},0,3);p.Controls.Add(sz,1,3);
   p.Controls.Add(new Label(){Text="Sirene em espera",AutoSize=true},0,4);p.Controls.Add(idle,1,4);
   CheckBox startup=new CheckBox(){Text="Iniciar com Windows",Checked=cfg.Startup,AutoSize=true};p.Controls.Add(startup,0,5);
   CheckBox top=new CheckBox(){Text="Painel sempre por cima",Checked=cfg.AlwaysOnTop,AutoSize=true};p.Controls.Add(top,0,6);
   Button test=Btn("Simular alarme",delegate{cfg.Blink=freq.Value;cfg.Glow=(int)glow.Value;cfg.LampSize=(int)sz.Value;sim=!sim;UpdateAlarm();});p.Controls.Add(test,0,7);
   Button access=Btn("Acesso Google",delegate{GoogleConfig();});p.Controls.Add(access,0,8);
   Button ok=Btn("Salvar",delegate{
    cfg.Minutes=(int)min.Value;cfg.Blink=freq.Value;cfg.Glow=(int)glow.Value;cfg.LampSize=(int)sz.Value;cfg.LampIdle=idle.SelectedIndex==1?"Hidden":idle.SelectedIndex==2?"Above":"Behind";cfg.AlwaysOnTop=top.Checked;TopMost=top.Checked;badge.TopMost=top.Checked;
    try{using(RegistryKey k=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")){if(startup.Checked){k.SetValue("IshidaMapsMonitor",((char)34)+Util.Exe+((char)34)+" --startup");}else k.DeleteValue("IshidaMapsMonitor",false);}cfg.Startup=startup.Checked;}catch(Exception ex){MessageBox.Show(ex.Message);}
    due=DateTime.Now;accepted=true;Persist();UpdateAlarm();f.Close();
   });p.Controls.Add(ok,1,8);
   f.ShowDialog(this);if(!accepted){cfg.Glow=oldGlow;cfg.LampSize=oldSize;cfg.Blink=oldBlink;}sim=false;UpdateAlarm();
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
