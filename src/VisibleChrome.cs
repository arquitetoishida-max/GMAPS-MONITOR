using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace IshidaMonitor {
// Opens the pin page in a normal (visible) Chrome/Edge window with its own temporary profile, minimized and without
// taking focus, reads the rendered page through the browser's local DevTools port and closes the window.
// Works on Windows 7: the DevTools WebSocket is spoken over a plain local TcpClient (no ClientWebSocket needed).
public static class VisibleChrome {
 [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int cmd);
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int cx,int cy,uint flags);
 [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb,IntPtr l);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 delegate bool EnumProc(IntPtr h,IntPtr l);
 const int SW_SHOWMINNOACTIVE=7,SW_SHOWNOACTIVATE=4;const uint SWP_NOSIZE=1,SWP_NOMOVE=2,SWP_NOACTIVATE=0x10;
 public static int Width=800,Height=640;public static string BrowserOverride="",ExtraArgs="";

 static List<IntPtr> Windows(int pid){
  var list=new List<IntPtr>();
  try{EnumWindows(delegate(IntPtr h,IntPtr l){uint p;GetWindowThreadProcessId(h,out p);if(p==(uint)pid&&IsWindowVisible(h))list.Add(h);return true;},IntPtr.Zero);}catch{}
  return list;
 }
 static void Minimize(int pid){foreach(IntPtr h in Windows(pid))try{ShowWindow(h,SW_SHOWMINNOACTIVE);}catch{}}
 static void Behind(int pid){
  foreach(IntPtr h in Windows(pid))try{ShowWindow(h,SW_SHOWNOACTIVATE);SetWindowPos(h,new IntPtr(1),0,0,0,0,SWP_NOSIZE|SWP_NOMOVE|SWP_NOACTIVATE);}catch{}
 }

 // Returns the page HTML once `ready` accepts it (or the last HTML read when time runs out).
 public static string Dump(string url,Func<string,bool> ready,CancellationToken cancel){
  string browser=BrowserOverride!=""?BrowserOverride:RenderedPage.FindBrowser();if(browser=="")throw new Exception("Chrome ou Edge não encontrado no computador.");
  string profile=Path.Combine(Path.GetTempPath(),"IshidaMapsMonitor-view-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(profile);
  var psi=new ProcessStartInfo(browser,ExtraArgs+"--remote-debugging-port=0 --user-data-dir=\""+profile+"\" --no-first-run --no-default-browser-check --disable-extensions --disable-sync "+
   "--disable-notifications --mute-audio --lang=pt-BR --disable-background-timer-throttling --disable-backgrounding-occluded-windows --disable-renderer-backgrounding "+
   "--window-position=0,0 --window-size="+Width+","+Height+" --new-window \""+url+"\""){UseShellExecute=false,WindowStyle=ProcessWindowStyle.Minimized};
  Process proc=null;string last="";
  try{
   proc=Process.Start(psi);
   DateTime start=DateTime.UtcNow;int port=0;string portFile=Path.Combine(profile,"DevToolsActivePort");
   while(port==0){
    cancel.ThrowIfCancellationRequested();Minimize(proc.Id);
    if((DateTime.UtcNow-start).TotalSeconds>25)throw new Exception("o navegador não abriu a porta local de leitura.");
    try{if(File.Exists(portFile)){string[] l=File.ReadAllLines(portFile);if(l.Length>0)Int32.TryParse(l[0].Trim(),out port);}}catch{}
    Thread.Sleep(300);
   }
   string ws=PageSocket(port,start);
   using(var cdp=new Cdp(port,ws)){
    bool shown=false;
    while(true){
     cancel.ThrowIfCancellationRequested();if(!shown)Minimize(proc.Id);
     try{last=cdp.Evaluate("document.documentElement?document.documentElement.outerHTML:''")??"";}catch(IOException){throw;}catch{}
     if(ready(last))return last;
     double t=(DateTime.UtcNow-start).TotalSeconds;
     // Some pages do not render while minimized: show the window behind the others, without focus.
     if(!shown&&t>30){Behind(proc.Id);shown=true;}
     if(t>65)return last;
     Thread.Sleep(1500);
    }
   }
  }finally{
   if(proc!=null){try{if(!proc.HasExited){proc.Kill();proc.WaitForExit(5000);}}catch{}try{proc.Dispose();}catch{}}
   for(int i=0;i<10;i++){try{if(Directory.Exists(profile))Directory.Delete(profile,true);break;}catch{Thread.Sleep(500);}}
  }
 }
 static string PageSocket(int port,DateTime start){
  var js=new JavaScriptSerializer(){MaxJsonLength=Int32.MaxValue};
  while((DateTime.UtcNow-start).TotalSeconds<30){
   try{
    var req=(HttpWebRequest)WebRequest.Create("http://127.0.0.1:"+port+"/json/list");req.Proxy=null;req.Timeout=3000;
    using(var res=req.GetResponse())using(var sr=new StreamReader(res.GetResponseStream(),Encoding.UTF8)){
     var list=js.Deserialize<List<Dictionary<string,object>>>(sr.ReadToEnd());
     foreach(var t in list){object type,u;if(t.TryGetValue("type",out type)&&(type as string)=="page"&&t.TryGetValue("webSocketDebuggerUrl",out u)&&u is string)return (string)u;}
    }
   }catch{}
   Thread.Sleep(400);
  }
  throw new Exception("a página não ficou disponível para leitura.");
 }
}

// Minimal DevTools (CDP) client: one WebSocket on 127.0.0.1, text frames, Runtime.evaluate only.
public sealed class Cdp:IDisposable {
 readonly TcpClient tcp;readonly Stream s;int id=0;readonly JavaScriptSerializer js=new JavaScriptSerializer(){MaxJsonLength=Int32.MaxValue,RecursionLimit=256};
 public Cdp(int port,string wsUrl){
  Uri u=new Uri(wsUrl);tcp=new TcpClient();tcp.Connect("127.0.0.1",port);tcp.ReceiveTimeout=20000;tcp.SendTimeout=10000;s=tcp.GetStream();
  string key=Convert.ToBase64String(Guid.NewGuid().ToByteArray());
  byte[] hello=Encoding.ASCII.GetBytes("GET "+u.PathAndQuery+" HTTP/1.1\r\nHost: 127.0.0.1:"+port+"\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Key: "+key+"\r\nSec-WebSocket-Version: 13\r\n\r\n");
  s.Write(hello,0,hello.Length);
  var head=new StringBuilder();int b;while((b=s.ReadByte())>=0){head.Append((char)b);if(head.Length>=4&&head.ToString().EndsWith("\r\n\r\n"))break;if(head.Length>8192)break;}
  if(!head.ToString().StartsWith("HTTP/1.1 101"))throw new IOException("Conexão local recusada pelo navegador.");
 }
 void Send(string text){
  byte[] p=Encoding.UTF8.GetBytes(text);var f=new MemoryStream();f.WriteByte(0x81);
  if(p.Length<126)f.WriteByte((byte)(0x80|p.Length));else if(p.Length<65536){f.WriteByte(0x80|126);f.WriteByte((byte)(p.Length>>8));f.WriteByte((byte)p.Length);}
  else{f.WriteByte(0x80|127);for(int i=7;i>=0;i--)f.WriteByte((byte)((long)p.Length>>(8*i)));}
  byte[] mask=Guid.NewGuid().ToByteArray();f.Write(mask,0,4);for(int i=0;i<p.Length;i++)f.WriteByte((byte)(p[i]^mask[i%4]));
  byte[] all=f.ToArray();s.Write(all,0,all.Length);
 }
 byte[] ReadExact(long n){byte[] buf=new byte[n];long got=0;while(got<n){int r=s.Read(buf,(int)got,(int)Math.Min(n-got,1<<20));if(r<=0)throw new IOException("Conexão local encerrada.");got+=r;}return buf;}
 string Receive(){
  var msg=new MemoryStream();
  while(true){
   byte[] h=ReadExact(2);bool fin=(h[0]&0x80)!=0;int op=h[0]&0x0F;long len=h[1]&0x7F;
   if(len==126){byte[] e=ReadExact(2);len=(e[0]<<8)|e[1];}else if(len==127){byte[] e=ReadExact(8);len=0;for(int i=0;i<8;i++)len=(len<<8)|e[i];}
   byte[] mask=(h[1]&0x80)!=0?ReadExact(4):null;byte[] p=ReadExact(len);if(mask!=null)for(int i=0;i<p.Length;i++)p[i]^=mask[i%4];
   if(op==8)throw new IOException("Conexão local encerrada.");
   if(op==9||op==10)continue;
   msg.Write(p,0,p.Length);if(fin)return Encoding.UTF8.GetString(msg.ToArray());
  }
 }
 public string Evaluate(string expression){
  int my=++id;
  Send(js.Serialize(new Dictionary<string,object>{{"id",my},{"method","Runtime.evaluate"},{"params",new Dictionary<string,object>{{"expression",expression},{"returnByValue",true}}}}));
  while(true){
   var m=js.Deserialize<Dictionary<string,object>>(Receive());object rid;
   if(!m.TryGetValue("id",out rid)||Convert.ToInt32(rid,CultureInfo.InvariantCulture)!=my)continue;
   object r;if(!m.TryGetValue("result",out r))return null;var outer=r as Dictionary<string,object>;if(outer==null)return null;
   object inner;if(!outer.TryGetValue("result",out inner))return null;var val=inner as Dictionary<string,object>;object v;
   return val!=null&&val.TryGetValue("value",out v)?v as string:null;
  }
 }
 public void Dispose(){try{s.Dispose();}catch{}try{tcp.Close();}catch{}}
}
}
