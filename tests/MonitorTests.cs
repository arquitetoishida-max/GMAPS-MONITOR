using System;
using System.Collections.Generic;
namespace IshidaMonitor {
 public static class MonitorTests {
  static void Eq(string a,string b){if(a!=b)throw new Exception("Expected "+b+" but got "+a);}
  static void Yes(bool t){if(!t)throw new Exception("Assertion failed.");}
  public static int Main(){
   Eq(MapsApi.PlaceIdFromLink("https://www.google.com/maps/search/?api=1&query=x&query_place_id=ChIJabcd1234"),"ChIJabcd1234");
   Eq(MapsApi.PlaceIdFromLink("https://www.google.com/maps/place/Test/data=!1sChIJabcd1234!8m2"),"ChIJabcd1234");
   Eq(MapsApi.PlaceIdFromLink("https://www.google.com/maps/place/Test/data=!1s0x123:0x456"),"");
   Eq(MapsApi.Cid("https://www.google.com/maps/place/Test/data=!1s0x123:0x456"),"1110");
   Eq(MapsApi.Cid("https://maps.google.com/?cid=1110"),"1110");
   Eq(MapsApi.SearchText("https://www.google.com/maps/place/Ishida+Arquitetura"),"Ishida Arquitetura");
   Yes(Util.ValidLink("https://maps.app.goo.gl/XYZ"));Yes(!Util.ValidLink("https://google.com.evil.org/maps/place/test"));
   Shot a=new Shot(){Status="OPERATIONAL",Reviews="10",PhotoMode="GBP",PhotoCount="1",PhotoSample="alpha"};
   Shot b=new Shot(){Status="CLOSED_PERMANENTLY",Reviews="11",PhotoMode="GBP",PhotoCount="2",PhotoSample="alpha|beta"};
   string d=Util.Delta(a,b);Yes(d.Contains("CLOSED_PERMANENTLY"));Yes(d.Contains("Avaliações"));Yes(d.Contains("Fotos"));
   Eq(Util.Delta(a,a),"");Eq(Util.Delta(a,null),"");
   Shot c=new Shot(){Status="OPERATIONAL",Reviews="10",PhotoMode="PUBLIC_SAMPLE",PhotoCount="10",PhotoSample="beta"};
   Eq(Util.Delta(a,c),"");
   Eq(Util.Status(b),"FECHADO PERMANENTE");
   Console.WriteLine("All monitor tests passed.");
   return 0;
  }
 }
}
