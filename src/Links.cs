using System;
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web;

namespace IshidaMonitor {
// Google Maps link handling (identifiers in the URL and short-link redirects). Only the public page is used.
public static class Links {
 static bool IdValid(string id){return !String.IsNullOrEmpty(id)&&Regex.IsMatch(id,@"^[A-Za-z0-9_-]{8,250}$")&&!id.StartsWith("0x");}
 public static string PlaceIdFromLink(string url){
  if(String.IsNullOrEmpty(url))return "";Uri u;if(!Uri.TryCreate(url,UriKind.Absolute,out u))return "";
  var q=HttpUtility.ParseQueryString(u.Query);string id=q["query_place_id"]??q["place_id"]??"";
  if(IdValid(id))return id;string query=q["q"]??"";if(query.StartsWith("place_id:",StringComparison.OrdinalIgnoreCase)&&IdValid(query.Substring(9)))return query.Substring(9);
  Match m=Regex.Match(Uri.UnescapeDataString(url),@"!1s([A-Za-z0-9_-]{8,250})(?:!|[?&#/]|$)");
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
 // Follows maps.app.goo.gl / goo.gl redirects to the full Google Maps address of the pin.
 public static string Resolve(string original,CancellationToken cancel){
  if(!Util.ValidLink(original))throw new Exception("Link inválido.");
  string url=original;for(int i=0;i<8;i++){cancel.ThrowIfCancellationRequested();
   Uri u=new Uri(url);if(u.Host!="maps.app.goo.gl"&&u.Host!="goo.gl")return url;
   HttpWebRequest req=(HttpWebRequest)WebRequest.Create(u);req.Method="GET";req.AllowAutoRedirect=false;req.Timeout=15000;req.ReadWriteTimeout=15000;req.UserAgent="IshidaMapsMonitor/"+Util.Version;
   using(cancel.Register(delegate{req.Abort();}))using(HttpWebResponse res=(HttpWebResponse)req.GetResponse()){
    int status=(int)res.StatusCode;string loc=res.Headers["Location"];
    if(status<300||status>=400||String.IsNullOrEmpty(loc))throw new Exception("O link curto não levou ao endereço do pin. Use o link completo do Google Maps.");
    Uri next=new Uri(u,loc);if(!Util.ValidLink(next.AbsoluteUri))throw new Exception("Redirecionamento não é um link do Google Maps.");url=next.AbsoluteUri;
   }
  }throw new Exception("Muitos redirecionamentos no link.");
 }
}
}
