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
 public void CheckPublicReviews(Shot baseline,Shot current,Shot previous,bool force){
  int increase=Util.ReviewIncrease(baseline,current);if(increase==0)return;
  string reference=Util.ReviewReference(baseline);
  current.PublicReviewReference=reference;
  if(previous!=null&&previous.PublicReviewReference==reference&&previous.Reviews==current.Reviews&&
     (previous.PublicReviewResult=="manual"||previous.PublicReviewResult=="five"||previous.PublicReviewResult=="other"||(!force&&previous.PublicReviewCheckedUtc>0&&previous.PublicReviewCheckedUtc<=DateTime.UtcNow.Ticks&&DateTime.UtcNow.Ticks-previous.PublicReviewCheckedUtc<TimeSpan.FromHours(6).Ticks))){
   current.PublicReviewResult=previous.PublicReviewResult;current.PublicReviewNote=previous.PublicReviewNote;current.PublicReviewCheckedUtc=previous.PublicReviewCheckedUtc;return;
  }
  current.PublicReviewCheckedUtc=DateTime.UtcNow.Ticks;
  current.PublicReviewResult="unknown";current.PublicReviewNote="Nota individual não confirmada na amostra pública.";
  if(increase>5){current.PublicReviewNote="Mais de 5 novas avaliações: amostra pública insuficiente.";return;}
  try{
   var d=Request(Base+"places/"+U(current.Identity)+"?languageCode=pt-BR","GET",null,"id,userRatingCount,reviews.name,reviews.rating,reviews.publishTime","",false);
   EvaluatePublicReviews(baseline,current,d);
  }catch(Exception e){current.PublicReviewNote="Amostra pública de avaliações indisponível: "+e.Message;}
 }
 public static void EvaluatePublicReviews(Shot baseline,Shot current,Dictionary<string,object> data){
  int increase=Util.ReviewIncrease(baseline,current);current.PublicReviewReference=Util.ReviewReference(baseline);
  current.PublicReviewResult="unknown";current.PublicReviewNote="Nota individual não confirmada na amostra pública.";
  if(increase<1||increase>5||current.Identity==""||Get(data,"id")!=current.Identity||Get(data,"userRatingCount")!=current.Reviews){current.PublicReviewNote+=" Identidade ou total divergente.";return;}
  DateTime cutoff,read;
  if(baseline.ReadUtcTicks>0&&baseline.ReadUtcTicks<=DateTime.MaxValue.Ticks)cutoff=new DateTime(baseline.ReadUtcTicks,DateTimeKind.Utc);
  else {DateTime local;if(!DateTime.TryParseExact(baseline.Time,"yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture,DateTimeStyles.AssumeLocal,out local))return;cutoff=local.ToUniversalTime();}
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
