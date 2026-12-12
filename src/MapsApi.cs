using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web;
using System.Threading;
using System.Web.Script.Serialization;

namespace IshidaMonitor{
public class Candidate{
 public string Id="",Name="",Address="",MapsUri="";
 public override string ToString(){return Name+" — "+Address;}
}
public class MapsApi{
 readonly string key,clientId,secret,refresh;readonly CancellationToken cancel; string access="";DateTime expiry=DateTime.MinValue;
 const string Base="https://places.googleapis.com/v1/";
 public const string ReviewEngine="2.3.1";
 public MapsApi(string k,string c,string s,string r,CancellationToken cancellation=default(CancellationToken)){key=k;clientId=c;secret=s;refresh=r;cancel=cancellation;}
 static Dictionary<string,object> Dict(object o){return o as Dictionary<string,object>??new Dictionary<string,object>();}
 static Dictionary<string,object> Obj(Dictionary<string,object>d,string k){object o;return d.TryGetValue(k,out o)?Dict(o):new Dictionary<string,object>();}
 static IList<object> Items(Dictionary<string,object>d,string k){object o;if(d.TryGetValue(k,out o)){IList<object>a=o as IList<object>;if(a!=null)return a;System.Collections.IList legacy=o as System.Collections.IList;if(legacy!=null)return legacy.Cast<object>().ToList();}return new List<object>();}
 static string U(string s){return Uri.EscapeDataString(s??"");}
 static string Get(Dictionary<string,object>d,string k){object o;return d.TryGetValue(k,out o)&&o!=null?Convert.ToString(o,CultureInfo.InvariantCulture):"";}
 static bool IdValid(string id){return !String.IsNullOrEmpty(id)&&Regex.IsMatch(id,@"^[A-Za-z0-9_-]{8,250}$")&&!id.StartsWith("0x");}
 public static string PlaceIdFromLink(string url){
  if(String.IsNullOrEmpty(url))return "";Uri u;if(!Uri.TryCreate(url,UriKind.Absolute,out u))return "";
  var q=HttpUtility.ParseQueryString(u.Query);string id=q["query_place_id"]??q["place_id"]??"";
  if(IdValid(id))return id;string query=q["q"]??"";if(query.StartsWith("place_id:",StringComparison.OrdinalIgnoreCase)&&IdValid(query.Substring(9)))return query.Substring(9);
  string decoded=Uri.UnescapeDataString(url);Match m=Regex.Match(decoded,@"!1s([A-Za-z0-9_-]{8,250})(?:!|[?&#/]|$)");
  return m.Success&&IdValid(m.Groups[1].Value)?m.Groups[1].Value:"";
 }
 public static string Cid(string url){
  if(String.IsNullOrEmpty(url))return "";Uri u;if(!Uri.TryCreate(url,UriKind.Absolute,out u))return "";
  string cid=HttpUtility.ParseQueryString(u.Query)["cid"];ulong val;if(ulong.TryParse(cid,out val))return val.ToString(CultureInfo.InvariantCulture);
  Match m=Regex.Match(Uri.UnescapeDataString(url),@"!1s0x[0-9a-fA-F]+:0x([0-9a-fA-F]+)");
  if(m.Success&&ulong.TryParse(m.Groups[1].Value,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out val))return val.ToString(CultureInfo.InvariantCulture);return "";
 }
 public static bool IsSpecificPlaceLink(string url){
  if(!Util.ValidLink(url))return false;
  if(PlaceIdFromLink(url)!=""||Cid(url)!="")return true;
  Uri u;if(!Uri.TryCreate(url,UriKind.Absolute,out u))return false;
  return Regex.IsMatch(u.AbsolutePath,@"/maps/place/[^/]+");
 }
 public static string SearchText(string url){
  Uri u;if(!Uri.TryCreate(url,UriKind.Absolute,out u))return "";
  Match m=Regex.Match(u.AbsolutePath,@"/maps/place/([^/]+)");if(m.Success)return Uri.UnescapeDataString(m.Groups[1].Value.Replace("+"," "));
  var q=HttpUtility.ParseQueryString(u.Query);return q["query"]??q["q"]??"";
 }
 static double[] Coordinates(string url){
  Match m=Regex.Match(Uri.UnescapeDataString(url),@"!3d(-?\d+(?:\.\d+)?)!4d(-?\d+(?:\.\d+)?)");if(!m.Success)m=Regex.Match(url,@"@(-?\d+(?:\.\d+)?),(-?\d+(?:\.\d+)?)");
  double lat,lon;if(m.Success&&double.TryParse(m.Groups[1].Value,NumberStyles.Float,CultureInfo.InvariantCulture,out lat)&&double.TryParse(m.Groups[2].Value,NumberStyles.Float,CultureInfo.InvariantCulture,out lon)&&Math.Abs(lat)<=90&&Math.Abs(lon)<=180)return new double[]{lat,lon};return null;
 }
 public string ResolveLink(string original){
  if(!Util.ValidLink(original))throw new Exception("Link inválido.");
  string url=original;for(int i=0;i<8;i++){cancel.ThrowIfCancellationRequested();
   Uri u=new Uri(url);if(u.Host!="maps.app.goo.gl"&&u.Host!="goo.gl")return url;
   HttpWebRequest req=(HttpWebRequest)WebRequest.Create(u);req.Method="GET";req.AllowAutoRedirect=false;req.Timeout=15000;req.ReadWriteTimeout=15000;req.UserAgent="IshidaMapsMonitor/"+Util.Version;
   using(cancel.Register(delegate{req.Abort();}))using(HttpWebResponse res=(HttpWebResponse)req.GetResponse()){
    int status=(int)res.StatusCode;string loc=res.Headers["Location"];
    if(status<300||status>=400||String.IsNullOrEmpty(loc))throw new Exception("Link curto não retornou o endereço do pin. Informe o Place ID em Identificar pin.");
    Uri next=new Uri(u,loc);if(!Util.ValidLink(next.AbsoluteUri))throw new Exception("Redirecionamento não é um link do Google Maps.");url=next.AbsoluteUri;
   }
  }throw new Exception("Muitos redirecionamentos no link.");
 }
 Dictionary<string,object> Request(string url,string method,string body,string mask,string bearer,bool form){
  cancel.ThrowIfCancellationRequested();HttpWebRequest r=(HttpWebRequest)WebRequest.Create(url);r.Method=method;r.AllowAutoRedirect=false;r.Timeout=20000;r.ReadWriteTimeout=20000;r.UserAgent="IshidaMapsMonitor/"+Util.Version;r.Accept="application/json";
  if(url.StartsWith(Base,StringComparison.Ordinal)){if(String.IsNullOrEmpty(key))throw new Exception("Chave da Places API não configurada.");r.Headers["X-Goog-Api-Key"]=key;r.Headers["X-Goog-FieldMask"]=mask;}
  if(!String.IsNullOrEmpty(bearer))r.Headers["Authorization"]="Bearer "+bearer;
  using(cancel.Register(delegate{r.Abort();})){
  if(body!=null){byte[] b=Encoding.UTF8.GetBytes(body);r.ContentType=form?"application/x-www-form-urlencoded":"application/json; charset=utf-8";r.ContentLength=b.Length;using(Stream st=r.GetRequestStream())st.Write(b,0,b.Length);}
  try{using(HttpWebResponse response=(HttpWebResponse)r.GetResponse())using(StreamReader reader=new StreamReader(response.GetResponseStream(),Encoding.UTF8)){
    return Dict(Util.Json.DeserializeObject(reader.ReadToEnd()));
  }}catch(WebException e){
   HttpWebResponse h=e.Response as HttpWebResponse;string msg=h==null?"Falha de conexão ("+e.Status+")":"HTTP "+(int)h.StatusCode;
   if(h!=null){using(h){try{using(StreamReader reader=new StreamReader(h.GetResponseStream())){var err=Dict(Util.Json.DeserializeObject(reader.ReadToEnd()));var ge=Obj(err,"error");string stat=Get(ge,"status");if(stat!="")msg+=" "+stat;}}catch{}}}
   throw new Exception(msg+" — verifique acesso, chave, faturamento e internet.");
  }
  }
 }
 public List<Candidate> Search(string text,string url){
  if(String.IsNullOrWhiteSpace(text))throw new Exception("Informe o nome e, se possível, o endereço do estabelecimento.");
  Dictionary<string,object> body=new Dictionary<string,object>();body["textQuery"]=text;body["languageCode"]="pt-BR";body["regionCode"]="BR";body["pageSize"]=10;
  double[] c=Coordinates(url);if(c!=null)body["locationBias"]=new{circle=new{center=new{latitude=c[0],longitude=c[1]},radius=1000.0}};
  var response=Request(Base+"places:searchText","POST",Util.Json.Serialize(body),"places.id,places.displayName,places.formattedAddress,places.googleMapsUri","",false);var list=new List<Candidate>();
  foreach(object o in Items(response,"places")){var d=Dict(o);var candidate=new Candidate(){Id=Get(d,"id"),Name=Get(Obj(d,"displayName"),"text"),Address=Get(d,"formattedAddress"),MapsUri=Get(d,"googleMapsUri")};if(IdValid(candidate.Id))list.Add(candidate);}return list;
 }
 public string ExactCid(string url){string c=Cid(url),text=SearchText(url);if(c==""||text=="")return "";var matches=Search(text,url).Where(x=>Cid(x.MapsUri)==c).ToList();return matches.Count==1?matches[0].Id:"";}
 public Shot Query(string id,string business){
  if(!IdValid(id))throw new Exception("Place ID inválido.");
  var d=Request(Base+"places/"+U(id)+"?languageCode=pt-BR","GET",null,"id,displayName,businessStatus,formattedAddress,nationalPhoneNumber,rating,userRatingCount,photos,googleMapsUri","",false);
  string returned=Get(d,"id"),status=Get(d,"businessStatus");if(returned!=id)throw new Exception("A API retornou uma identidade diferente.");
  if(status!="OPERATIONAL"&&status!="CLOSED_PERMANENTLY"&&status!="CLOSED_TEMPORARILY")throw new Exception("Status comercial não informado pela API.");
  Shot s=new Shot(){Identity=id,Name=Get(Obj(d,"displayName"),"text"),Status=status,Address=Get(d,"formattedAddress"),Phone=Get(d,"nationalPhoneNumber"),Rating=Get(d,"rating"),Reviews=Get(d,"userRatingCount"),Url=Get(d,"googleMapsUri"),Time=Util.Now(),ReadUtcTicks=DateTime.UtcNow.Ticks};
  if(s.Name=="")s.Name=id;
  // The public API only returns a sample. Never persist expiring photo resource names.
  var samples=Items(d,"photos");var fingerprints=new List<string>();
  foreach(object o in samples){var p=Dict(o);var authors=new List<string>();foreach(object a in Items(p,"authorAttributions")){var ad=Dict(a);authors.Add(Get(ad,"uri")+"|"+Get(ad,"displayName"));}authors.Sort(StringComparer.Ordinal);fingerprints.Add(Util.Hash(Get(p,"widthPx")+"x"+Get(p,"heightPx")+"|"+String.Join(";",authors.ToArray())));}
  fingerprints.Sort(StringComparer.Ordinal);s.PhotoMode="PUBLIC_SAMPLE";s.PhotoCount=d.ContainsKey("photos")?samples.Count.ToString(CultureInfo.InvariantCulture):"";s.PhotoSample=String.Join("|",fingerprints.Distinct().ToArray());
  if(!String.IsNullOrEmpty(business))try{VerifyBusinessIdentity(business,id);}catch(Exception e){s.PhotoMode="GBP";s.PhotoCount="";s.PhotoSample="";s.PhotoError=e.Message;s.ReviewError=e.Message;return s;}
  if(!String.IsNullOrEmpty(business))try{List<string> photos=BusinessPhotos(business);s.PhotoMode="GBP";s.PhotoCount=photos.Count.ToString(CultureInfo.InvariantCulture);s.PhotoSample=String.Join("|",photos.ToArray());}catch(Exception e){s.PhotoMode="GBP";s.PhotoCount="";s.PhotoSample="";s.PhotoError=e.Message;}
  if(!String.IsNullOrEmpty(business))try{s.ReviewStars=BusinessReviews(business);}catch(Exception e){s.ReviewError=e.Message;}
  return s;
 }
 // Follow only the public preload URL advertised in the Maps HTML. No browser profile or authentication.
 string ReadPage(Uri uri,CookieContainer cookies,string referer){
  cancel.ThrowIfCancellationRequested();
  HttpWebRequest req=(HttpWebRequest)WebRequest.Create(uri);req.AllowAutoRedirect=false;req.Timeout=15000;req.ReadWriteTimeout=15000;req.CookieContainer=cookies;req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;req.UserAgent="IshidaMapsMonitor/"+Util.Version;req.Headers["Accept-Language"]="pt-BR,pt;q=0.9";req.Accept="text/html,application/json;q=0.9,*/*;q=0.8";
  if(referer!="")req.Referer=referer;
  using(cancel.Register(delegate{req.Abort();}))using(HttpWebResponse response=(HttpWebResponse)req.GetResponse()){
   if(response.StatusCode!=HttpStatusCode.OK)throw new Exception("HTTP "+(int)response.StatusCode);
   using(StreamReader reader=new StreamReader(response.GetResponseStream(),Encoding.UTF8)){
    char[] buffer=new char[4096];StringBuilder result=new StringBuilder();int n;
    while((n=reader.Read(buffer,0,buffer.Length))>0){cancel.ThrowIfCancellationRequested();result.Append(buffer,0,n);if(result.Length>4000000)throw new Exception("Página maior que o limite.");}return result.ToString();
   }
  }
 }
 public static string PublicPreload(string html,string pageUrl){
  Uri page;if(!Uri.TryCreate(pageUrl,UriKind.Absolute,out page)||!Util.ValidLink(pageUrl))return "";
  foreach(Match link in Regex.Matches(html,@"<link\b[^>]*>",RegexOptions.IgnoreCase)){
   Match href=Regex.Match(link.Value,@"\bhref\s*=\s*[""']([^""']+)[""']",RegexOptions.IgnoreCase);
   if(!href.Success)continue;Uri uri;
   if(!Uri.TryCreate(page,HttpUtility.HtmlDecode(href.Groups[1].Value),out uri))continue;
   if(uri.Scheme=="https"&&uri.IsDefaultPort&&uri.UserInfo==""&&uri.Host==page.Host&&uri.AbsolutePath=="/maps/preview/place")return uri.AbsoluteUri;
  }return "";
 }
 public void ReadPublicPage(Shot s,string link){
  if(s==null)return;
  try{
   string url=ResolveLink(link);Uri u=new Uri(url);
   if(!Util.ValidLink(url)||!u.AbsolutePath.StartsWith("/maps/place/",StringComparison.Ordinal))throw new Exception("Necessário link público completo do local.");
   UriBuilder builder=new UriBuilder(u);builder.Query="hl=pt-BR";builder.Fragment="";u=builder.Uri;
   CookieContainer cookies=new CookieContainer();string html=ReadPage(u,cookies,"");string preload=PublicPreload(html,u.AbsoluteUri);
   if(preload=="")throw new Exception("Página sem dados públicos de avaliações.");
   string json=ReadPage(new Uri(preload),cookies,u.AbsoluteUri);
   ParsePublicPage(s,json);
   s.PublicMapUrl=u.AbsoluteUri;
  }catch(Exception e){s.PublicPageNote="Distribuição pública indisponível: "+e.Message;}
 }
 static object At(object root,params int[] path){foreach(int i in path){System.Collections.IList a=root as System.Collections.IList;if(a==null||i<0||i>=a.Count)return null;root=a[i];}return root;}
 static string AsText(object x){return x as string??"";}
 static bool AsInt(object x,out int n){return Int32.TryParse(Convert.ToString(x,CultureInfo.InvariantCulture),NumberStyles.Integer,CultureInfo.InvariantCulture,out n);}
 static long MicrosecondsToTicks(object x){long n;if(!Int64.TryParse(Convert.ToString(x,CultureInfo.InvariantCulture),out n)||n<=0||n>(DateTime.MaxValue.Ticks-621355968000000000L)/10)return 0;return 621355968000000000L+n*10;}
 public static void ParsePublicPage(Shot s,string json){
  if(json.StartsWith(")]}'",StringComparison.Ordinal)){int i=json.IndexOf('\n');if(i<0)throw new Exception("Resposta pública inválida.");json=json.Substring(i+1);}
  object data=Util.Json.DeserializeObject(json);object place=At(data,6);int total,expected;
  if(s.Identity==""||AsText(At(place,78))!=s.Identity||!AsInt(At(place,4,8),out total)||!Int32.TryParse(s.Reviews,out expected)||total!=expected||total<0)throw new Exception("Identidade ou total público divergente da API.");
  System.Collections.IList dist=At(place,175,3) as System.Collections.IList;int[] counts=new int[5];long sum=0;
  if(dist==null||dist.Count!=5)throw new Exception("Distribuição pública não encontrada.");
  for(int i=0;i<5;i++){if(!AsInt(dist[i],out counts[i])||counts[i]<0)throw new Exception("Distribuição inválida.");sum+=counts[i];}
  if(sum!=total)throw new Exception("Distribuição não corresponde ao total.");
  Dictionary<string,PageReview> reviews=new Dictionary<string,PageReview>(StringComparer.Ordinal);
  var list=At(place,175,9,0,0) as System.Collections.IList;
  if(list!=null)foreach(object wrapped in list){
   object row=At(wrapped,0);string id=AsText(At(row,0));int stars;long published=MicrosecondsToTicks(At(row,1,2)),updated=MicrosecondsToTicks(At(row,1,3));
   if(id==""||!AsInt(At(row,2,0,0),out stars)||stars<1||stars>5||published==0)continue;
   string comment=AsText(At(row,2,15,0,0));
   reviews[Util.Hash(id)]=new PageReview(){Stars=stars,PublishedUtc=published,UpdatedUtc=updated,TextHash=comment==""?"":Util.Hash(comment)};
  }
  s.PublicStarCounts=counts;s.PublicPageReviews=reviews;
  s.PublicPageNote="Página pública: distribuição de todas as "+total+" avaliações; "+reviews.Count+" comentários disponíveis nesta amostra.";
 }
 public static bool EvaluatePublicPage(Shot baseline,Shot current){
  int increase=Util.ReviewIncrease(baseline,current);if(increase<1||baseline.Identity==""||baseline.Identity!=current.Identity||!Util.ValidStarCounts(current))return false;
  current.PublicReviewReference=Util.ReviewReference(baseline);
  int recent=0,five=0;
  if(current.PublicPageReviews!=null&&baseline.ReadUtcTicks>0&&current.ReadUtcTicks>baseline.ReadUtcTicks)foreach(var item in current.PublicPageReviews){
   PageReview r=item.Value;if(r.PublishedUtc<=baseline.ReadUtcTicks||r.PublishedUtc>current.ReadUtcTicks)continue;
   if(baseline.PublicPageReviews!=null&&baseline.PublicPageReviews.ContainsKey(item.Key))continue;
   recent++;if(r.Stars==5)five++;
  }
  if(recent>five){current.PublicReviewResult="other";current.PublicReviewNote="Página pública: nova avaliação abaixo de cinco estrelas.";return true;}
  if(Util.ValidStarCounts(baseline)){
   bool onlyFive=current.PublicStarCounts[4]-baseline.PublicStarCounts[4]==increase;
   for(int i=0;i<4;i++)if(current.PublicStarCounts[i]!=baseline.PublicStarCounts[i])onlyFive=false;
   if(!onlyFive||Util.PublicReviewEdits(baseline,current)>0||recent>increase){
    current.PublicReviewResult="other";current.PublicReviewNote="Distribuição pública mudou além do saldo de cinco estrelas.";return true;
   }
   // Exact net balance, not an assertion that every individual comment could be retrieved.
   current.PublicReviewResult="histogram";current.PublicReviewNote="Distribuição pública: +"+increase+" de 5 estrelas; demais notas sem alteração.";return true;
  }
  if(recent==increase&&five==increase){current.PublicReviewResult="five";current.PublicReviewNote="Página pública: "+five+" avaliação(ões) de 5 estrelas publicada(s) depois da referência.";return true;}
  return false;
 }
 public void CheckPublicReviews(Shot baseline,Shot current,Shot previous,bool force){
  int increase=Util.ReviewIncrease(baseline,current);if(increase==0)return;
  current.PublicReviewEngine=ReviewEngine;
  if(EvaluatePublicPage(baseline,current))return;
  string reference=Util.ReviewReference(baseline);
  current.PublicReviewReference=reference;
  // Results from older engines are never reused: a pending alert is re-evaluated against the unchanged reference.
  if(previous!=null&&previous.PublicReviewEngine==ReviewEngine&&previous.PublicReviewReference==reference&&previous.Reviews==current.Reviews&&
     (previous.PublicReviewResult=="manual"||previous.PublicReviewResult=="five"||previous.PublicReviewResult=="newest"||(previous.PublicReviewResult=="histogram"&&previous.Rating==current.Rating)||previous.PublicReviewResult=="other"||(!force&&previous.PublicReviewCheckedUtc>0&&previous.PublicReviewCheckedUtc<=DateTime.UtcNow.Ticks&&DateTime.UtcNow.Ticks-previous.PublicReviewCheckedUtc<TimeSpan.FromHours(1).Ticks))){
   current.PublicReviewResult=previous.PublicReviewResult;current.PublicReviewNote=previous.PublicReviewNote;current.PublicReviewCheckedUtc=previous.PublicReviewCheckedUtc;return;
  }
  current.PublicReviewCheckedUtc=DateTime.UtcNow.Ticks;
  current.PublicReviewResult="unknown";current.PublicReviewNote="Nota individual não confirmada na amostra pública.";
  // 0) Public page rendered by the installed Chrome/Edge: visible review cards with stars and relative dates.
  string renderNote="";if(RenderedPage.Evaluate(baseline,current))return;renderNote=current.PublicReviewNote;current.PublicReviewResult="unknown";
  // 1) Official Place Details with reviews sorted by newest: the new reviews are the first ones returned.
  string newestNote="";
  try{
   var n=Request("https://maps.googleapis.com/maps/api/place/details/json?place_id="+U(current.Identity)+"&fields=place_id,user_ratings_total,reviews&reviews_sort=newest&reviews_no_translations=true&language=pt-BR&key="+U(key),"GET",null,"","",false);
   if(EvaluateNewestReviews(baseline,current,n))return;
   newestNote=current.PublicReviewNote;
  }catch(Exception e){newestNote="Avaliações mais recentes indisponíveis: "+e.Message;}
  // 2) Places API (New) relevance sample (max. 5).
  current.PublicReviewResult="unknown";
  if(increase>5){current.PublicReviewNote="Mais de 5 novas avaliações: amostra pública insuficiente. "+newestNote;return;}
  try{
   var d=Request(Base+"places/"+U(current.Identity)+"?languageCode=pt-BR","GET",null,"id,userRatingCount,reviews.name,reviews.rating,reviews.publishTime","",false);
   EvaluatePublicReviews(baseline,current,d);
  }catch(Exception e){current.PublicReviewNote="Amostra pública de avaliações indisponível: "+e.Message;}
  if(current.PublicReviewResult=="unknown"){if(newestNote!="")current.PublicReviewNote+=" "+newestNote;if(renderNote!="")current.PublicReviewNote+=" "+renderNote;}
 }
 public static DateTime Cutoff(Shot baseline){
  if(baseline.ReadUtcTicks>0&&baseline.ReadUtcTicks<=DateTime.MaxValue.Ticks)return new DateTime(baseline.ReadUtcTicks,DateTimeKind.Utc);
  DateTime local;if(DateTime.TryParseExact(baseline.Time,"yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture,DateTimeStyles.AssumeLocal,out local))return local.ToUniversalTime();
  return DateTime.MinValue;
 }
 // Legacy Place Details response (status, result.reviews[].rating/time) with reviews_sort=newest.
 public static bool EvaluateNewestReviews(Shot baseline,Shot current,Dictionary<string,object> data){
  int increase=Util.ReviewIncrease(baseline,current);current.PublicReviewReference=Util.ReviewReference(baseline);current.PublicReviewEngine=ReviewEngine;
  string status=Get(data,"status");
  if(status!="OK"){string em=Get(data,"error_message");current.PublicReviewNote="Avaliações mais recentes indisponíveis ("+status+(em==""?"":": "+em)+"). Ative \"Places API\" (Place Details) no projeto e libere-a na restrição da chave.";return false;}
  var result=Obj(data,"result");if(increase<1||current.Identity==""||Get(result,"place_id")!=current.Identity){current.PublicReviewNote="Avaliações mais recentes: identidade divergente.";return false;}
  DateTime cutoff=Cutoff(baseline);if(cutoff==DateTime.MinValue){current.PublicReviewNote="Referência sem data de leitura.";return false;}
  DateTime read=current.ReadUtcTicks>0?new DateTime(current.ReadUtcTicks,DateTimeKind.Utc):DateTime.UtcNow;
  var list=Items(result,"reviews");int recent=0,five=0;
  foreach(object o in list){
   var r=Dict(o);long t;int stars;
   if(!Int64.TryParse(Get(r,"time"),NumberStyles.Integer,CultureInfo.InvariantCulture,out t)||t<=0||!Int32.TryParse(Get(r,"rating"),NumberStyles.Integer,CultureInfo.InvariantCulture,out stars)||stars<1||stars>5){current.PublicReviewNote="Avaliações mais recentes: dados incompletos.";return false;}
   DateTime when=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(t);
   if(when<=cutoff||when>read.AddMinutes(10))continue;recent++;if(stars==5)five++;
  }
  if(recent>five){current.PublicReviewResult="other";current.PublicReviewNote="Avaliações mais recentes: "+(recent-five)+" nova(s) abaixo de 5 estrelas.";return true;}
  if(recent==increase&&five==increase){current.PublicReviewResult="newest";current.PublicReviewNote="Avaliações mais recentes (Google): "+five+" nova(s) de 5 estrelas desde a referência; coincide com o aumento do total.";return true;}
  if(recent==list.Count&&list.Count>=5)current.PublicReviewNote="Avaliações mais recentes: todas as "+recent+" retornadas são 5 estrelas, mas o aumento ("+increase+") excede o que o Google devolve.";
  else current.PublicReviewNote="Avaliações mais recentes: encontradas "+recent+" de "+increase+" novas (o Google pode demorar a publicar; nova tentativa no próximo ciclo).";
  return false;
 }
 public static void EvaluatePublicReviews(Shot baseline,Shot current,Dictionary<string,object> data){
  int increase=Util.ReviewIncrease(baseline,current);current.PublicReviewReference=Util.ReviewReference(baseline);
  current.PublicReviewResult="unknown";current.PublicReviewNote="Nota individual não confirmada na amostra pública.";
  if(increase<1||increase>5||current.Identity==""||Get(data,"id")!=current.Identity||Get(data,"userRatingCount")!=current.Reviews){current.PublicReviewNote+=" Identidade ou total divergente.";return;}
  DateTime cutoff=Cutoff(baseline),read;if(cutoff==DateTime.MinValue)return;
  if(current.ReadUtcTicks>0&&current.ReadUtcTicks<=DateTime.MaxValue.Ticks)read=new DateTime(current.ReadUtcTicks,DateTimeKind.Utc);else read=DateTime.UtcNow;
  var ids=new HashSet<string>(StringComparer.Ordinal);int recent=0,five=0;
  foreach(object o in Items(data,"reviews")){
   var item=Dict(o);string name=Get(item,"name"),published=Get(item,"publishTime");DateTimeOffset time;double stars;
   published=Regex.Replace(published,@"(\.\d{7})\d+","$1");
   if(!name.StartsWith("places/"+current.Identity+"/reviews/",StringComparison.Ordinal)||!ids.Add(name)||!DateTimeOffset.TryParse(published,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out time)||!Double.TryParse(Get(item,"rating"),NumberStyles.Float,CultureInfo.InvariantCulture,out stars)||stars<1||stars>5||stars!=Math.Floor(stars)){current.PublicReviewNote+=" Dados da avaliação incompletos.";return;}
   if(time.UtcDateTime<=cutoff)continue;if(time.UtcDateTime>read){current.PublicReviewNote+=" Data posterior à leitura.";return;}recent++;if(stars==5)five++;
  }
  if(recent>five){current.PublicReviewResult="other";current.PublicReviewNote="A amostra pública contém avaliação abaixo de 5 estrelas.";return;}
  if(recent==increase&&five==increase){current.PublicReviewResult="five";current.PublicReviewNote="Amostra pública: "+five+" avaliação(ões) de 5 estrelas publicada(s) após a referência; coincide com o aumento do total.";}else current.PublicReviewNote+=" Encontradas "+recent+" de "+increase+" novas avaliações.";
 }
 void VerifyBusinessIdentity(string resource,string id){
  if(!Regex.IsMatch(resource,@"^accounts/\d+/locations/\d+$"))throw new Exception("Recurso empresarial inválido.");
  string loc=resource.Substring(resource.IndexOf("/locations/")+1);
  var record=Request("https://mybusinessbusinessinformation.googleapis.com/v1/"+loc+"?readMask=metadata","GET",null,"",Token(),false);
  if(Get(Obj(record,"metadata"),"placeId")!=id)throw new Exception("O perfil empresarial não corresponde ao Place ID público.");
 }
 Dictionary<string,int> BusinessReviews(string resource){
  if(!Regex.IsMatch(resource,@"^accounts/\d+/locations/\d+$"))throw new Exception("Recurso empresarial inválido.");
  Dictionary<string,int> found=new Dictionary<string,int>();string page="";HashSet<string> tokens=new HashSet<string>();int pages=0;
  do{
   if(++pages>500)throw new Exception("Limite de segurança na paginação de avaliações.");
   var d=Request("https://mybusiness.googleapis.com/v4/"+resource+"/reviews?pageSize=50"+(page==""?"":"&pageToken="+U(page)),"GET",null,"",Token(),false);
   foreach(object o in Items(d,"reviews")){var item=Dict(o);string id=Get(item,"reviewId");string rating=Get(item,"starRating");int stars=Array.IndexOf(new string[]{"ONE","TWO","THREE","FOUR","FIVE"},rating)+1;if(id==""||stars<1)throw new Exception("Avaliação retornada sem identidade ou nota válida.");found[Util.Hash(id)]=stars;}
   page=Get(d,"nextPageToken");if(page!=""&&!tokens.Add(page))throw new Exception("Paginação de avaliações repetida.");
  }while(page!="");return found;
 }
 string Token(){
  if(access!=""&&DateTime.UtcNow<expiry)return access;
  if(clientId==""||refresh=="")throw new Exception("Credenciais do Perfil da Empresa não configuradas.");
  var d=Request("https://oauth2.googleapis.com/token","POST","client_id="+U(clientId)+"&client_secret="+U(secret)+"&refresh_token="+U(refresh)+"&grant_type=refresh_token","","",true);
  access=Get(d,"access_token");if(access=="")throw new Exception("Não foi possível obter token do Perfil da Empresa.");int n;if(!int.TryParse(Get(d,"expires_in"),out n))n=3600;expiry=DateTime.UtcNow.AddSeconds(Math.Max(0,n-90));return access;
 }
 List<string> BusinessPhotos(string resource){
  if(!Regex.IsMatch(resource,@"^accounts/\d+/locations/\d+$"))throw new Exception("Recurso empresarial inválido.");
  HashSet<string> ids=new HashSet<string>(StringComparer.Ordinal);
  foreach(string endpoint in new string[]{"/media","/media/customers"}){
   string page="";HashSet<string> tokens=new HashSet<string>();int pages=0;
   do{if(++pages>500)throw new Exception("Limite de segurança na paginação de fotos.");var d=Request("https://mybusiness.googleapis.com/v4/"+resource+endpoint+"?pageSize=100"+(page==""?"":"&pageToken="+U(page)),"GET",null,"",Token(),false);
    foreach(object o in Items(d,"mediaItems")){var m=Dict(o);string name=Get(m,"name");if(Get(m,"mediaFormat")=="PHOTO"&&name!="")ids.Add(Util.Hash(name.Substring(name.LastIndexOf('/')+1)));}
    page=Get(d,"nextPageToken");if(page!=""&&!tokens.Add(page))throw new Exception("Paginação de fotos repetida.");
   }while(page!="");
  }return ids.OrderBy(x=>x,StringComparer.Ordinal).ToList();
 }
}
}
