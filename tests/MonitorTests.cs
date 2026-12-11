using System;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Reflection;
using System.Drawing;
namespace IshidaMonitor {
 public static class MonitorTests {
  static void Eq(string a,string b){if(a!=b)throw new Exception("Expected "+b+" but got "+a);}
  static void Yes(bool t){if(!t)throw new Exception("Assertion failed.");}
  [STAThread] public static int Main(){
   Eq(MapsApi.PlaceIdFromLink("https://www.google.com/maps/search/?api=1&query=x&query_place_id=ChIJabcd1234"),"ChIJabcd1234");
   Eq(MapsApi.PlaceIdFromLink("https://www.google.com/maps/place/Test/data=!1sChIJabcd1234!8m2"),"ChIJabcd1234");
   Eq(MapsApi.PlaceIdFromLink("https://www.google.com/maps/place/Test/data=!1s0x123:0x456"),"");
   Eq(MapsApi.Cid("https://www.google.com/maps/place/Test/data=!1s0x123:0x456"),"1110");
   Eq(MapsApi.Cid("https://maps.google.com/?cid=1110"),"1110");
   Eq(MapsApi.SearchText("https://www.google.com/maps/place/Ishida+Arquitetura"),"Ishida Arquitetura");
   Yes(Util.ValidLink("https://maps.app.goo.gl/XYZ"));Yes(!Util.ValidLink("https://google.com.evil.org/maps/place/test"));
   Yes(MapsApi.IsSpecificPlaceLink("https://www.google.com/maps/place/Ishida+Arquitetura"));
   Yes(MapsApi.IsSpecificPlaceLink("https://maps.google.com/?cid=1110"));
   Yes(MapsApi.IsSpecificPlaceLink("https://www.google.com/maps/search/?api=1&query=x&query_place_id=ChIJabcd1234"));
   Yes(!MapsApi.IsSpecificPlaceLink("https://www.google.com/maps/@-23.5,-46.6,15z"));
   Yes(!MapsApi.IsSpecificPlaceLink("https://www.google.com/maps/search/arquitetura"));
   Yes(!MapsApi.IsSpecificPlaceLink("https://www.google.com/maps/dir/a/b"));
   Yes(!new Settings().AlwaysOnTop);
   Settings legacy=new Settings(){AlwaysOnTop=true,LampIdle="Above"};legacy.NormalizeUiRules();Yes(!legacy.AlwaysOnTop);Eq(legacy.LampIdle,"Behind");
   using(Lamp lamp=new Lamp()){
    var prop=typeof(Lamp).GetProperty("CreateParams",BindingFlags.NonPublic|BindingFlags.Instance);
    var cp=(CreateParams)prop.GetValue(lamp,null);Yes((cp.ExStyle&0x08000000)!=0);Yes((cp.ExStyle&0x20)!=0);
    lamp.Set(55,44,false);Rectangle before=lamp.Bounds;lamp.Set(55,44,true);Yes(lamp.Bounds==before);Yes(lamp.Top==Screen.PrimaryScreen.Bounds.Top);
   }
   Shot a=new Shot(){Status="OPERATIONAL",Reviews="10",PhotoMode="GBP",PhotoCount="1",PhotoSample="alpha"};
   Shot b=new Shot(){Status="CLOSED_PERMANENTLY",Reviews="11",PhotoMode="GBP",PhotoCount="2",PhotoSample="alpha|beta"};
   string d=Util.Delta(a,b);Yes(d.Contains("CLOSED_PERMANENTLY"));Yes(d.Contains("Avaliações"));Yes(d.Contains("Fotos"));
   Eq(Util.Delta(a,a),"");Eq(Util.Delta(a,null),"");
   Shot c=new Shot(){Status="OPERATIONAL",Reviews="10",PhotoMode="PUBLIC_SAMPLE",PhotoCount="10",PhotoSample="beta"};
   Eq(Util.Delta(a,c),"");
   Eq(Util.Status(b),"FECHADO PERMANENTE");
   Pin p1=new Pin(){Minutes=30},p2=new Pin(){Minutes=120};DateTime now=new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc);
   Util.SetNext(p1,now,60);Util.SetNext(p2,now,60);Yes(Util.Due(p1,now.AddMinutes(31)));Yes(!Util.Due(p2,now.AddMinutes(31)));Yes(Util.Interval(new Pin(),60)==60);
   Shot first=new Shot(){Status="OPERATIONAL",Reviews="1",Rating="4",ReviewStars=new Dictionary<string,int>{{"a",4}}};
   Shot second=new Shot(){Status="OPERATIONAL",Reviews="2",Rating="4.5",ReviewStars=new Dictionary<string,int>{{"a",4},{"b",5}}};
   Yes(Util.FiveStarOnly(first,second));Yes(Util.Delta(first,second).Contains("5 estrela"));Yes(Util.Json.Deserialize<Shot>(Util.Json.Serialize(second)).ReviewStars["b"]==5);second.Status="CLOSED_PERMANENTLY";Yes(!Util.FiveStarOnly(first,second));second.Status="OPERATIONAL";second.ReviewStars["b"]=4;Yes(!Util.FiveStarOnly(first,second));second.ReviewStars=null;Yes(!Util.FiveStarOnly(first,second));
   Console.WriteLine("All monitor tests passed.");
   return 0;
  }
 }
}
