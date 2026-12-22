using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web;
using Microsoft.Win32;

namespace IshidaMonitor {
public class RenderedReview { public string Id=""; public int Stars; public string When=""; public double MinHours=-1,MaxHours=-1; }
// Opens the public pin page in the Chrome (or Edge) already installed, headless and with a temporary profile,
// and reads the rendered HTML: star distribution and the visible review cards (stars + relative date).
public static class RenderedPage {
 public const string Engine="3.2";
 public static DateTime Cutoff(Shot baseline){
  if(baseline.ReadUtcTicks>0&&baseline.ReadUtcTicks<=DateTime.MaxValue.Ticks)return new DateTime(baseline.ReadUtcTicks,DateTimeKind.Utc);
  DateTime local;if(DateTime.TryParseExact(baseline.Time,"yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture,DateTimeStyles.AssumeLocal,out local))return local.ToUniversalTime();
  return DateTime.MinValue;
 }
 // Exact comparison of the star distribution against the reference.
 public static bool EvaluateHistogram(Shot baseline,Shot current){
  int increase=Util.ReviewIncrease(baseline,current);if(increase<1||baseline.Identity!=current.Identity||!Util.ValidStarCounts(current)||!Util.ValidStarCounts(baseline))return false;
  current.PublicReviewReference=Util.ReviewReference(baseline);
  bool onlyFive=current.PublicStarCounts[4]-baseline.PublicStarCounts[4]==increase;
  for(int i=0;i<4;i++)if(current.PublicStarCounts[i]!=baseline.PublicStarCounts[i])onlyFive=false;
  if(!onlyFive){current.PublicReviewResult="other";current.PublicReviewNote="Distribuição por estrelas mudou além de +"+increase+" em 5★.";return true;}
  current.PublicReviewResult="histogram";current.PublicReviewNote="Distribuição por estrelas: +"+increase+" em 5★; demais notas sem alteração.";return true;
 }
 public static string FindBrowser(){
  var list=new List<string>();
  foreach(RegistryKey root in new RegistryKey[]{Registry.CurrentUser,Registry.LocalMachine})foreach(string exe in new string[]{"chrome.exe","msedge.exe"}){
   try{using(RegistryKey k=root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\"+exe)){if(k!=null){string v=k.GetValue("") as string;if(!String.IsNullOrEmpty(v))list.Add(v.Trim('"'));}}}catch{}
  }
  string pf=Environment.GetEnvironmentVariable("ProgramFiles")??"",pf86=Environment.GetEnvironmentVariable("ProgramFiles(x86)")??"",local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  foreach(string b in new string[]{pf,pf86,local}){if(b=="")continue;list.Add(Path.Combine(b,@"Google\Chrome\Application\chrome.exe"));list.Add(Path.Combine(b,@"Microsoft\Edge\Application\msedge.exe"));}
  foreach(string p in list)try{if(File.Exists(p))return p;}catch{}
  return "";
 }
 public static string Dump(string url,CancellationToken cancel){
  if(!Util.ValidLink(url))throw new Exception("Link inválido para renderização.");
  string browser=FindBrowser();if(browser=="")throw new Exception("Chrome ou Edge não encontrado no computador.");
  UriBuilder ub=new UriBuilder(url);var q=HttpUtility.ParseQueryString(ub.Query);q["hl"]="pt-BR";ub.Query=q.ToString();ub.Fragment="";
  string profile=Path.Combine(Path.GetTempPath(),"IshidaMapsMonitor-render-"+Guid.NewGuid().ToString("N"));
  var psi=new ProcessStartInfo(browser,"--headless --disable-gpu --no-first-run --no-default-browser-check --disable-extensions --mute-audio --lang=pt-BR --window-size=1280,2400 "+
   "--user-data-dir=\""+profile+"\" --virtual-time-budget=40000 --timeout=60000 --dump-dom \""+ub.Uri.AbsoluteUri+"\""){UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true,StandardOutputEncoding=Encoding.UTF8};
  try{
   using(Process p=Process.Start(psi)){
    StringBuilder html=new StringBuilder();object gate=new object();
    p.OutputDataReceived+=delegate(object s,DataReceivedEventArgs e){if(e.Data!=null)lock(gate){if(html.Length<8000000)html.AppendLine(e.Data);}};
    p.ErrorDataReceived+=delegate{};p.BeginOutputReadLine();p.BeginErrorReadLine();
    DateTime limit=DateTime.UtcNow.AddSeconds(95);
    while(!p.WaitForExit(500)){
     if(cancel.IsCancellationRequested||DateTime.UtcNow>limit){try{p.Kill();}catch{}cancel.ThrowIfCancellationRequested();throw new Exception("Tempo esgotado ao renderizar a página.");}
    }
    p.WaitForExit();lock(gate)return html.ToString();
   }
  }finally{try{if(Directory.Exists(profile))Directory.Delete(profile,true);}catch{}}
 }
 static int Num(string s){int n;return Int32.TryParse(Regex.Replace(s??"",@"[^\d]",""),NumberStyles.Integer,CultureInfo.InvariantCulture,out n)?n:-1;}
 // "5 estrelas, 90.351 avaliações" (one per star row)
 public static int[] Histogram(string html){
  int[] c=new int[5];bool[] seen=new bool[5];
  foreach(Match m in Regex.Matches(html,@"aria-label=""\s*([1-5])\s+(?:estrelas?|stars?),\s*([\d\.,\s\u00a0]+)\s+(?:avaliaç(?:ão|ões)|comentários?|reviews?)\s*""",RegexOptions.IgnoreCase)){
   int star=Int32.Parse(m.Groups[1].Value)-1;if(seen[star])continue;int n=Num(m.Groups[2].Value);if(n<0)continue;c[star]=n;seen[star]=true;
  }
  return seen.All(x=>x)?c:null;
 }
 // Age interval in hours for Portuguese relative dates ("4 dias atrás", "uma semana atrás", "há 2 horas").
 public static bool Age(string text,out double min,out double max){
  min=max=-1;string t=HttpUtility.HtmlDecode(text??"").ToLowerInvariant().Replace("editado","").Trim();
  if(Regex.IsMatch(t,@"agora|segundos?|just now|seconds?")){min=0;max=1;return true;}
  t=Regex.Replace(t,@"\ban?\s+(?=(minute|hour|day|week|month|year))","1 ");
  t=Regex.Replace(t,@"(\d+)\s+(minute|hour|day|week|month|year)s?\s+ago",g=>g.Groups[1].Value+" "+(g.Groups[2].Value=="minute"?"minuto":g.Groups[2].Value=="hour"?"hora":g.Groups[2].Value=="day"?"dia":g.Groups[2].Value=="week"?"semana":g.Groups[2].Value=="month"?"mês":"ano"));
  Match m=Regex.Match(t,@"(\d+|uma?|um)\s+(minuto|hora|dia|semana|m[eê]s|meses|ano)s?");if(!m.Success)return false;
  int n=Char.IsDigit(m.Groups[1].Value[0])?Int32.Parse(m.Groups[1].Value):1;string u=m.Groups[2].Value;
  bool month=u.StartsWith("m")&&!u.StartsWith("minuto");
  double unit=u.StartsWith("minuto")?1.0/60:u=="hora"?1:u=="dia"?24:u=="semana"?168:month?720:8760;
  // Google rounds down: "n unidades" means [n, n+1) units. Months/years use generous bounds.
  min=month?n*672:u=="ano"?n*8760*0.95:n*unit;max=month?(n+1)*744:u=="ano"?(n+1)*8784:(n+1)*unit;
  return true;
 }
 public static List<RenderedReview> Reviews(string html){
  var list=new List<RenderedReview>();var ids=new List<KeyValuePair<string,int>>();var seen=new HashSet<string>();
  foreach(Match m in Regex.Matches(html,@"data-review-id=""([^""]{6,200})"""))if(seen.Add(m.Groups[1].Value))ids.Add(new KeyValuePair<string,int>(m.Groups[1].Value,m.Index));
  for(int i=0;i<ids.Count;i++){
   int end=i+1<ids.Count?ids[i+1].Value:Math.Min(html.Length,ids[i].Value+60000);string seg=html.Substring(ids[i].Value,end-ids[i].Value);
   Match st=Regex.Match(seg,@"aria-label=""\s*([1-5])\s+(?:estrelas?|stars?)\s*""",RegexOptions.IgnoreCase);
   Match tm=Regex.Match(seg,@">\s*((?:editado\s+|edited\s+)?(?:há\s+)?(?:\d+|uma?|um|an?)\s+(?:minuto|hora|dia|semana|m[eê]s|meses|ano|minute|hour|day|week|month|year)s?(?:\s+atrás|\s+ago)?|agora mesmo|just now)\s*<",RegexOptions.IgnoreCase);
   if(!st.Success||!tm.Success)continue;double a,b;if(!Age(tm.Groups[1].Value,out a,out b))continue;
   list.Add(new RenderedReview(){Id=Util.Hash(ids[i].Key),Stars=Int32.Parse(st.Groups[1].Value),When=tm.Groups[1].Value.Trim(),MinHours=a,MaxHours=b});
  }
  return list;
 }
 static string Text(string html){return HttpUtility.HtmlDecode(Regex.Replace(html??"","<[^>]+>"," ")).Replace('\u00a0',' ').Trim();}
 static string Attr(string html,string prefix){Match m=Regex.Match(html,"aria-label=\""+Regex.Escape(prefix)+"\\s*([^\"]+)\"");return m.Success?Regex.Replace(HttpUtility.HtmlDecode(m.Groups[1].Value),@"\s+"," ").Trim():"";}
 public static string Identity(string resolved,string existing){
  if(!String.IsNullOrEmpty(existing))return existing;string id=Links.PlaceIdFromLink(resolved);if(id!="")return id;string cid=Links.Cid(resolved);if(cid!="")return "cid:"+cid;
  Uri u;return Uri.TryCreate(resolved,UriKind.Absolute,out u)?"url:"+Util.Hash(u.AbsolutePath):"";
 }
 static readonly Regex HistLabel=new Regex(@"aria-label=""\s*[1-5]\s+(?:estrelas?|stars?),\s*[\d\.,\s\u00a0]+\s+(?:avaliaç(?:ão|ões)|comentários?|reviews?)\s*""",RegexOptions.IgnoreCase);
 // Only the review sector: from the star histogram ("Resumo de avaliações") to the end of the review cards.
 public static string ReviewSector(string html){
  Match m=HistLabel.Match(html??"");if(!m.Success)return "";
  int start=html.LastIndexOf("<table",m.Index,StringComparison.OrdinalIgnoreCase);if(start<0||m.Index-start>4000)start=m.Index;
  return html.Substring(start);
 }
 public static string NameFromUrl(string url){
  Match m=Regex.Match(url??"",@"/maps/place/([^/@?]+)");if(!m.Success)return "";
  try{return Uri.UnescapeDataString(m.Groups[1].Value.Replace("+"," ")).Trim();}catch{return "";}
 }
 // Reads only the review sector: star distribution, average, total and visible review cards (stars + relative date).
 public static Shot Parse(string html,string identity,string url){
  Shot s=new Shot(){Identity=identity,Url=url,Time=Util.Now(),ReadUtcTicks=DateTime.UtcNow.Ticks,PhotoMode="RENDER",Status="OPERATIONAL",Name=NameFromUrl(url)};
  string sector=ReviewSector(html);
  int[] h=Histogram(sector);
  if(h!=null){
   s.PublicStarCounts=h;s.Reviews=h.Sum().ToString(CultureInfo.InvariantCulture);
   Match r=Regex.Match(sector,@"aria-label=""\s*(\d)[,\.](\d)\s+(?:estrelas?|stars?)\s*""");if(r.Success)s.Rating=r.Groups[1].Value+"."+r.Groups[2].Value;
  }
  s.RenderedReviews=Reviews(sector);
  s.RenderedNote="Setor de avaliações: "+(h==null?"distribuição não encontrada":String.Join(" | ",h.Select((x,i)=>(i+1)+"★ "+x).ToArray())+" (total "+s.Reviews+(s.Rating==""?"":", média "+s.Rating)+")")+"; "+s.RenderedReviews.Count+" avaliações visíveis: "+
   String.Join("; ",s.RenderedReviews.Select(x=>x.Stars+"★ "+x.When).ToArray())+".";
  return s;
 }
 // The overview loads the review block lazily (it never renders in the invisible browser): open the "Avaliações" tab
 // directly by adding !9m1!1b1 to the place data, as Google Maps itself does when that tab is clicked.
 public static string ReviewsTabUrl(string url){
  if(String.IsNullOrEmpty(url)||url.Contains("!9m1!1b1"))return url??"";
  Match d=Regex.Match(url,@"/data=([^?#/]*)");if(!d.Success)return url;
  List<string> t=d.Groups[1].Value.Split(new char[]{'!'},StringSplitOptions.RemoveEmptyEntries).ToList();
  int four=-1,three=-1;for(int i=0;i<t.Count;i++){if(four<0&&Regex.IsMatch(t[i],@"^4m\d+$"))four=i;else if(four>=0&&three<0&&Regex.IsMatch(t[i],@"^3m\d+$")){three=i;break;}}
  if(four<0||three!=four+1)return url;
  int n=Int32.Parse(t[three].Substring(2)),m=Int32.Parse(t[four].Substring(2));if(three+n>=t.Count)return url;
  // Insert in field-number order among the direct children of the 3m block (Google writes !9m1!1b1 before !16s).
  int at=three+1+n;for(int i=three+1;i<three+1+n;){Match f=Regex.Match(t[i],@"^(\d+)([a-z])(\d*)");if(!f.Success)return url;if(Int32.Parse(f.Groups[1].Value)>9){at=i;break;}i+=f.Groups[2].Value=="m"&&f.Groups[3].Value!=""?1+Int32.Parse(f.Groups[3].Value):1;}
  t.Insert(at,"1b1");t.Insert(at,"9m1");t[three]="3m"+(n+2);t[four]="4m"+(m+2);
  return url.Substring(0,d.Groups[1].Index)+"!"+String.Join("!",t.ToArray())+url.Substring(d.Groups[1].Index+d.Groups[1].Length);
 }
 public static Shot Snapshot(string resolved,string identity,CancellationToken cancel){
  string html=Dump(ReviewsTabUrl(resolved),cancel);
  Shot s=Parse(html,Identity(resolved,identity),resolved);
  if(s.PublicStarCounts==null){
   try{Directory.CreateDirectory(Util.Root);File.WriteAllText(Path.Combine(Util.Root,"render-falha.html"),html,new UTF8Encoding(false));}catch{}
   throw new Exception("o setor de avaliações não apareceu na página (HTML salvo em render-falha.html).");
  }
  return s;
 }
 // New reviews: exact star histogram when the reference has one, otherwise the visible review cards.
 public static void CheckReviews(Shot baseline,Shot current){
  if(baseline==null||current==null||Util.ReviewIncrease(baseline,current)==0)return;
  current.PublicReviewEngine=Engine;current.PublicReviewCheckedUtc=DateTime.UtcNow.Ticks;
  if(EvaluateHistogram(baseline,current))return;
  if(Evaluate(baseline,current))return;
  current.PublicReviewResult="unknown";
 }
 // Visible cards: every card that may be newer than the reference must be five stars, and there must be at least as many as the increase.
 public static bool Evaluate(Shot baseline,Shot current){
  int increase=Util.ReviewIncrease(baseline,current);if(increase<1||current.RenderedReviews==null)return false;
  DateTime cutoff=Cutoff(baseline);if(cutoff==DateTime.MinValue)return false;
  DateTime read=current.ReadUtcTicks>0?new DateTime(current.ReadUtcTicks,DateTimeKind.Utc):DateTime.UtcNow;double elapsed=(read-cutoff).TotalHours;
  int possible=0,five=0,surely=0;
  foreach(var r in current.RenderedReviews){if(r.MinHours>=elapsed)continue;possible++;if(r.Stars==5)five++;if(r.MaxHours<=elapsed)surely++;}
  current.PublicReviewReference=Util.ReviewReference(baseline);
  if(possible>five&&surely>0){
   // A card certainly newer than the reference with less than five stars.
   foreach(var r in current.RenderedReviews)if(r.MaxHours<=elapsed&&r.Stars<5){current.PublicReviewResult="other";current.PublicReviewNote="Página renderizada: avaliação nova de "+r.Stars+" estrela(s) ("+r.When+").";return true;}
  }
  if(possible>=increase&&possible==five){current.PublicReviewResult="rendered";current.PublicReviewNote="Página renderizada: "+five+" avaliação(ões) recente(s) visível(is), todas de 5 estrelas; aumento do total: "+increase+".";return true;}
  current.PublicReviewNote="Página renderizada: "+possible+" avaliação(ões) possivelmente nova(s) visível(is) ("+five+" de 5★) para aumento de "+increase+".";
  return false;
 }
}
}
