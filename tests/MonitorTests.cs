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
   Settings cfg=new Settings(){Minutes=45};Pin p3=new Pin(){Minutes=60};cfg.Pins.AddRange(new[]{p1,p2,p3});Util.SetNext(p3,now,60);
   long b2=p2.NextUtcTicks,b3=p3.NextUtcTicks;Util.SetPinInterval(p1,15,now);cfg.Minutes=300;
   Yes(p1.Minutes==15&&p2.Minutes==120&&p3.Minutes==60&&p2.NextUtcTicks==b2&&p3.NextUtcTicks==b3);
   Settings saved=Util.Json.Deserialize<Settings>(Util.Json.Serialize(cfg));Yes(saved.Pins[0].Minutes==15&&saved.Pins[1].Minutes==120&&saved.Pins[2].Minutes==60);Yes(saved.Pins[1].NextUtcTicks==b2&&saved.Pins[2].NextUtcTicks==b3);
   Eq(Util.Version,"3.1.0");
   Shot first=new Shot(){Status="OPERATIONAL",Reviews="1",Rating="4",ReviewStars=new Dictionary<string,int>{{"a",4}}};
   Shot second=new Shot(){Status="OPERATIONAL",Reviews="2",Rating="4.5",ReviewStars=new Dictionary<string,int>{{"a",4},{"b",5}}};
   Yes(Util.FiveStarOnly(first,second));Yes(Util.Delta(first,second).Contains("5 estrela"));Yes(Util.Json.Deserialize<Shot>(Util.Json.Serialize(second)).ReviewStars["b"]==5);second.Status="CLOSED_PERMANENTLY";Yes(!Util.FiveStarOnly(first,second));second.Status="OPERATIONAL";second.ReviewStars["b"]=4;Yes(!Util.FiveStarOnly(first,second));second.ReviewStars=null;Yes(!Util.FiveStarOnly(first,second));
   // The reported case: the review count rises by one, and the rounded average remains unchanged.
   long beforeUtc=new DateTime(2026,12,11,12,0,0,DateTimeKind.Utc).Ticks,afterUtc=new DateTime(2026,12,12,19,0,0,DateTimeKind.Utc).Ticks;
   Shot oldReview=new Shot(){Identity="ChIJtest",Status="OPERATIONAL",Rating="4.9",Reviews="35",PhotoMode="PUBLIC_SAMPLE",ReadUtcTicks=beforeUtc};
   Shot newReview=new Shot(){Identity="ChIJtest",Status="OPERATIONAL",Rating="4.9",Reviews="36",PhotoMode="PUBLIC_SAMPLE",ReadUtcTicks=afterUtc};
   var publicData=Util.Json.Deserialize<Dictionary<string,object>>("{\"id\":\"ChIJtest\",\"userRatingCount\":36,\"reviews\":[{\"name\":\"places/ChIJtest/reviews/new\",\"publishTime\":\"2026-12-12T14:51:39.123456789Z\",\"rating\":5},{\"name\":\"places/ChIJtest/reviews/old\",\"publishTime\":\"2026-12-01T15:00:00Z\",\"rating\":1}]}");
   MapsApi.EvaluatePublicReviews(oldReview,newReview,publicData);if(newReview.PublicReviewResult!="five")throw new Exception(newReview.PublicReviewNote);Yes(Util.FiveStarOnly(oldReview,newReview));
   Pin pending=new Pin(){Baseline=oldReview,Current=newReview,Alert=true,Signature="Avaliações: 35 → 36",AlertText="2026-12-12 15:51:39 — Avaliações: 35 → 36"};
   Yes(Util.PendingReviewOnly(pending));pending.AlertText+="\r\nSTATUS: OPERATIONAL → CLOSED_PERMANENTLY";Yes(!Util.PendingReviewOnly(pending));
   newReview.Status="CLOSED_PERMANENTLY";Yes(!Util.FiveStarOnly(oldReview,newReview));newReview.Status="OPERATIONAL";
   newReview.Reviews="37";MapsApi.EvaluatePublicReviews(oldReview,newReview,publicData);Eq(newReview.PublicReviewResult,"unknown");Yes(!Util.FiveStarOnly(oldReview,newReview));
   newReview.Reviews="36";publicData=Util.Json.Deserialize<Dictionary<string,object>>("{\"id\":\"ChIJtest\",\"userRatingCount\":36,\"reviews\":[{\"name\":\"places/ChIJtest/reviews/new\",\"publishTime\":\"2026-12-12T14:51:39Z\",\"rating\":4}]}");
   MapsApi.EvaluatePublicReviews(oldReview,newReview,publicData);Eq(newReview.PublicReviewResult,"other");Yes(!Util.FiveStarOnly(oldReview,newReview));
   oldReview.Reviews="95";newReview.Reviews="96";publicData=Util.Json.Deserialize<Dictionary<string,object>>("{\"id\":\"ChIJtest\",\"userRatingCount\":96,\"reviews\":[{\"name\":\"places/ChIJtest/reviews/new\",\"publishTime\":\"2026-12-12T14:51:39Z\",\"rating\":5}]}");
   MapsApi.EvaluatePublicReviews(oldReview,newReview,publicData);if(newReview.PublicReviewResult!="five")throw new Exception(newReview.PublicReviewNote);Yes(Util.FiveStarOnly(oldReview,newReview));
   Shot cached=Util.Json.Deserialize<Shot>(Util.Json.Serialize(newReview));Yes(Util.FiveStarOnly(oldReview,cached));oldReview.Reviews="96";Yes(!Util.FiveStarOnly(oldReview,cached));
   // Public page fixture reconstructed without personal data.
   object[] rootPage=new object[7],placePage=new object[176],summary=new object[9],reviewsPage=new object[10];
   rootPage[6]=placePage;placePage[78]="ChIJtest";placePage[4]=summary;summary[8]=96;placePage[175]=reviewsPage;reviewsPage[3]=new int[]{3,0,0,0,93};
   object[] details=new object[16];details[0]=new int[]{5};details[15]=new object[]{new object[]{"Example"}};
   object[] dataRow=new object[]{"review-test",new object[]{null,null,1797094299000000L,1797094299000000L},details};
   reviewsPage[9]=new object[]{new object[]{new object[]{new object[]{dataRow}}}};
   Shot pageShot=new Shot(){Identity="ChIJtest",Status="OPERATIONAL",Rating="4.9",Reviews="96",ReadUtcTicks=afterUtc};
   MapsApi.ParsePublicPage(pageShot,")]}'\n"+Util.Json.Serialize(rootPage));Yes(Util.ValidStarCounts(pageShot));Yes(pageShot.PublicStarCounts[4]==93);Yes(pageShot.PublicPageReviews.Count==1);
   Shot priorPage=new Shot(){Identity="ChIJtest",Status="OPERATIONAL",Rating="4.9",Reviews="95",PublicStarCounts=new int[]{3,0,0,0,92},ReadUtcTicks=beforeUtc};
   Yes(MapsApi.EvaluatePublicPage(priorPage,pageShot));Eq(pageShot.PublicReviewResult,"histogram");Yes(Util.FiveStarOnly(priorPage,pageShot));
   Shot serialized=Util.Json.Deserialize<Shot>(Util.Json.Serialize(pageShot));Yes(serialized.PublicStarCounts[4]==93&&serialized.PublicPageReviews.Count==1);
   priorPage.PublicStarCounts=new int[]{2,0,0,0,93};Yes(MapsApi.EvaluatePublicPage(priorPage,pageShot));Eq(pageShot.PublicReviewResult,"other");Yes(!Util.FiveStarOnly(priorPage,pageShot));
   priorPage.PublicStarCounts=new int[]{3,0,0,0,92};pageShot.Status="CLOSED_PERMANENTLY";Yes(MapsApi.EvaluatePublicPage(priorPage,pageShot));Yes(!Util.FiveStarOnly(priorPage,pageShot));pageShot.Status="OPERATIONAL";
   priorPage.PublicStarCounts=null;pageShot.PublicReviewResult="unknown";Yes(MapsApi.EvaluatePublicPage(priorPage,pageShot));Eq(pageShot.PublicReviewResult,"five");
   bool wrongIdentity=false;try{MapsApi.ParsePublicPage(new Shot(){Identity="ChIJwrong",Reviews="96"},Util.Json.Serialize(rootPage));}catch{wrongIdentity=true;}Yes(wrongIdentity);
   Eq(MapsApi.PublicPreload("<link rel=preload href=\"/maps/preview/place?a=1&amp;b=2\">","https://www.google.com/maps/place/Test"),"https://www.google.com/maps/preview/place?a=1&b=2");
   Eq(MapsApi.PublicPreload("<link href=\"https://evil.example/maps/preview/place\">","https://www.google.com/maps/place/Test"),"");
   // v2.3: newest-sorted Place Details confirms two new five-star reviews (the reported case), photo sample noise ignored.
   long refTicks=new DateTime(2026,12,11,12,0,0,DateTimeKind.Utc).Ticks,nowTicks=new DateTime(2026,12,12,19,0,0,DateTimeKind.Utc).Ticks;
   long t1=(long)(new DateTime(2026,12,12,13,0,0,DateTimeKind.Utc)-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds,t0=t1-3*86400;
   Shot refShot=new Shot(){Identity="ChIJtest",Status="OPERATIONAL",Rating="4.9",Reviews="40",PhotoMode="PUBLIC_SAMPLE",PhotoCount="10",PhotoSample="a|b",ReadUtcTicks=refTicks};
   Shot nowShot=new Shot(){Identity="ChIJtest",Status="OPERATIONAL",Rating="4.9",Reviews="42",PhotoMode="PUBLIC_SAMPLE",PhotoCount="10",PhotoSample="a|c",ReadUtcTicks=nowTicks};
   string newestJson="{\"status\":\"OK\",\"result\":{\"place_id\":\"ChIJtest\",\"user_ratings_total\":42,\"reviews\":[{\"rating\":5,\"time\":"+t1+"},{\"rating\":5,\"time\":"+(t1-60)+"},{\"rating\":4,\"time\":"+t0+"}]}}";
   Yes(MapsApi.EvaluateNewestReviews(refShot,nowShot,Util.Json.Deserialize<Dictionary<string,object>>(newestJson)));Eq(nowShot.PublicReviewResult,"newest");Yes(Util.FiveStarOnly(refShot,nowShot));
   Shot lowShot=Util.Json.Deserialize<Shot>(Util.Json.Serialize(nowShot));lowShot.PublicReviewResult="";
   Yes(MapsApi.EvaluateNewestReviews(refShot,lowShot,Util.Json.Deserialize<Dictionary<string,object>>(newestJson.Replace("{\"rating\":5,\"time\":"+(t1-60),"{\"rating\":1,\"time\":"+(t1-60)))));Eq(lowShot.PublicReviewResult,"other");Yes(!Util.FiveStarOnly(refShot,lowShot));
   Shot lagShot=Util.Json.Deserialize<Shot>(Util.Json.Serialize(nowShot));lagShot.PublicReviewResult="";
   Yes(!MapsApi.EvaluateNewestReviews(refShot,lagShot,Util.Json.Deserialize<Dictionary<string,object>>("{\"status\":\"OK\",\"result\":{\"place_id\":\"ChIJtest\",\"reviews\":[{\"rating\":5,\"time\":"+t1+"}]}}")));Yes(!Util.FiveStarOnly(refShot,lagShot));
   Yes(!MapsApi.EvaluateNewestReviews(refShot,lagShot,Util.Json.Deserialize<Dictionary<string,object>>("{\"status\":\"REQUEST_DENIED\",\"error_message\":\"x\"}")));
   // Business Profile photos: additions allowed, removals block.
   Yes(Util.PhotosCompatible(new Shot(){PhotoMode="GBP",PhotoSample="a|b"},new Shot(){PhotoMode="GBP",PhotoSample="a|b|c"}));
   Yes(!Util.PhotosCompatible(new Shot(){PhotoMode="GBP",PhotoSample="a|b"},new Shot(){PhotoMode="GBP",PhotoSample="a|c"}));
   // Retroactive: a pending red alert with sample/photo/failure lines can become green; other changes cannot.
   Pin retro=new Pin(){Alert=true,Signature="x",AlertText="2026-12-12 10:00:00 — Avaliações: 40 → 42\r\nFotos: 1 imagem(ns) recém-observada(s) na amostra pública; pode ser reordenação\r\nNota individual não confirmada na amostra pública.\r\n2026-12-12 09:00:00 — FALHA DE CONSULTA (não significa fechamento): x"};
   Yes(Util.PendingReviewOnly(retro));retro.AlertText+="\r\nTelefone: 1 → 2";Yes(!Util.PendingReviewOnly(retro));
   // v2.3.1: rendered public page (HTML as dumped by headless Chrome).
   string html="<div><tr role=\"img\" aria-label=\"5 estrelas, 93 avaliações\"></tr><tr aria-label=\"4 estrelas, 1 avaliação\"></tr><tr aria-label=\"3 estrelas, 0 avaliações\"></tr><tr aria-label=\"2 estrelas, 0 avaliações\"></tr><tr aria-label=\"1 estrelas, 2 avaliações\"></tr>"+
    "<span aria-label=\"4,9 estrelas\"></span><div data-review-id=\"ChZDSUhNMG9nS0VJQ0FnTUR3\"><div data-review-id=\"ChZDSUhNMG9nS0VJQ0FnTUR3\"><span role=\"img\" aria-label=\"5 estrelas\"></span><span class=\"x\">5 horas atrás</span></div></div>"+
    "<div data-review-id=\"ChZDSUhNMG9nS0VJQ0FnTUR4\"><span aria-label=\"5 estrelas\"></span><span>um dia atrás</span></div><div data-review-id=\"ChZDSUhNMG9nS0VJQ0FnTUR5\"><span aria-label=\"2 estrelas\"></span><span>2 meses atrás</span></div>"+new string(' ',1000)+"</div>";
   int[] hist=RenderedPage.Histogram(html);Yes(hist!=null&&hist[4]==93&&hist[0]==2&&hist[3]==1);
   var cards=RenderedPage.Reviews(html);Yes(cards.Count==3&&cards[0].Stars==5&&cards[2].Stars==2);
   Shot rb=new Shot(){Identity="ChIJr",Reviews="94",ReadUtcTicks=new DateTime(2026,12,10,12,0,0,DateTimeKind.Utc).Ticks,Status="OPERATIONAL"};
   Shot rc=new Shot(){Identity="ChIJr",Reviews="96",ReadUtcTicks=new DateTime(2026,12,12,20,0,0,DateTimeKind.Utc).Ticks,Status="OPERATIONAL",RenderedReviews=cards};
   Yes(RenderedPage.Evaluate(rb,rc));Eq(rc.PublicReviewResult,"rendered");Yes(Util.FiveStarOnly(rb,rc));
   cards[1].Stars=3;rc.PublicReviewResult="";Yes(RenderedPage.Evaluate(rb,rc));Eq(rc.PublicReviewResult,"other");
   rb.Reviews="93";cards[1].Stars=5;rc.PublicReviewResult="";Yes(!RenderedPage.Evaluate(rb,rc));
   // v3: whole snapshot from rendered page; formatting differences vs. old API reference are not alarms.
   string page="<html><h1 class=\"DUwDvf\">Marcenaria Ishida</h1><span aria-label=\"4,9 estrelas\"></span><span aria-label=\"96 avaliações\"></span><button aria-label=\"Endereço: R. do Símbolo, 110 - Morumbi, São Paulo - SP, 05713-570\"></button><button aria-label=\"Telefone: (11) 96797-0197\"></button>"+
    "<tr aria-label=\"5 estrelas, 93 avaliações\"></tr><tr aria-label=\"4 estrelas, 1 avaliação\"></tr><tr aria-label=\"3 estrelas, 0 avaliações\"></tr><tr aria-label=\"2 estrelas, 0 avaliações\"></tr><tr aria-label=\"1 estrelas, 2 avaliações\"></tr>"+
    "<div data-review-id=\"ChZDSUhNMG9nS0VJQ0FnTUR3\"><span aria-label=\"5 estrelas\"></span><span>3 horas atrás</span></div>Fechado · Abre seg. às 09:00</html>";
   Shot ps=RenderedPage.Parse(page,"ChIJm","https://www.google.com/maps/place/Marcenaria+Ishida/@-23,-46,15z");Eq(ps.Name,"Marcenaria Ishida");
   Eq(ps.Reviews,"96");Eq(ps.Status,"OPERATIONAL");Eq(ps.Phone,"");Yes(Util.ValidStarCounts(ps));Yes(ps.RenderedReviews.Count==1);
   Shot apiRef=new Shot(){Identity="ChIJm",Name="Marcenaria Ishida",Status="OPERATIONAL",Rating="4.9",Reviews="95",Phone="+55 11 96797-0197",Address="R. do Símbolo, 110 - Morumbi, São Paulo - SP, 05713-570, Brasil",PhotoMode="PUBLIC_SAMPLE",PhotoSample="a",PhotoCount="10",ReadUtcTicks=DateTime.UtcNow.AddDays(-1).Ticks};
   Eq(Util.Delta(apiRef,ps),"Avaliações: 95 → 96");
   RenderedPage.CheckReviews(apiRef,ps);Eq(ps.PublicReviewResult,"rendered");Yes(Util.FiveStarOnly(apiRef,ps));
   Yes(!Util.Adverse(apiRef,ps,"Avaliações: 95 → 96\r\nFALHA DE CONSULTA: x"));Yes(Util.Adverse(apiRef,ps,"Telefone: 1 → 2"));Yes(Util.Adverse(apiRef,ps,"Nota: 4.9 → 4.8"));Yes(!Util.Adverse(apiRef,ps,"Nota: 4.8 → 4.9"));
   bool empty=false;try{RenderedPage.Parse("<html></html>","x","u");}catch{empty=true;}Yes(!empty);
   // v3.1: real layout of the Ishida Arquitetura page (20/12/2026): histogram after the header, owner reply after the review date.
   string real="<h1>Ishida Arquitetura</h1><span aria-label=\"4,9 estrelas\"></span><span aria-label=\"36 avaliações\"></span><div>Endereço</div><table><tbody><tr aria-label=\"5 estrelas, 34 avaliações\"></tr><tr aria-label=\"4 estrelas, 1 avaliação\"></tr><tr aria-label=\"3 estrelas, 0 avaliação\"></tr><tr aria-label=\"2 estrelas, 0 avaliação\"></tr><tr aria-label=\"1 estrelas, 1 avaliação\"></tr></tbody></table><span aria-label=\"4,9 estrelas\"></span><button aria-label=\"36 avaliações\"></button>"+
    "<div data-review-id=\"ChdDSUhNMG9nS0VJQ0FnSUR1ajhfZ0V3EAE\"><span aria-label=\"5 estrelas\"></span><span>uma semana atrás</span><span>Nova</span><div>Resposta do proprietário uma semana atrás</div></div>"+
    "<div data-review-id=\"ChdDSUhNMG9nS0VJQ0FnSUR1ajhfZ0V4EAE\"><span aria-label=\"5 estrelas\"></span><span>11 meses atrás</span></div><div data-review-id=\"ChdDSUhNMG9nS0VJQ0FnSUR1ajhfZ0V5EAE\"><span aria-label=\"5 estrelas\"></span><span>um ano atrás</span></div>";
   Shot ia=RenderedPage.Parse(real,"ChIJia","https://www.google.com/maps/place/Ishida+Arquitetura/@-23,-46,15z");
   Eq(ia.Reviews,"36");Eq(ia.Rating,"4.9");Yes(ia.PublicStarCounts[4]==34&&ia.PublicStarCounts[0]==1);Yes(ia.RenderedReviews.Count==3&&ia.RenderedReviews[0].MinHours==168);
   Shot iaRef=new Shot(){Identity="ChIJia",Status="OPERATIONAL",Rating="4.9",Reviews="35",PhotoMode="PUBLIC_SAMPLE",ReadUtcTicks=DateTime.UtcNow.AddDays(-9).Ticks};
   ia.Identity="ChIJia";RenderedPage.CheckReviews(iaRef,ia);Eq(ia.PublicReviewResult,"rendered");Yes(Util.FiveStarOnly(iaRef,ia));
   Shot iaRef2=Util.Json.Deserialize<Shot>(Util.Json.Serialize(iaRef));iaRef2.PublicStarCounts=new int[]{1,0,0,1,33};Shot ia2=RenderedPage.Parse(real,"ChIJia","https://www.google.com/maps/place/x");ia2.Identity="ChIJia";RenderedPage.CheckReviews(iaRef2,ia2);Eq(ia2.PublicReviewResult,"histogram");
   iaRef2.PublicStarCounts=new int[]{0,0,0,1,34};ia2.PublicReviewResult="";RenderedPage.CheckReviews(iaRef2,ia2);Eq(ia2.PublicReviewResult,"other");
   string oldRoot=Util.Root,oldFile=Util.FileName;
   string temp=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"IshidaMonitorTest-"+Guid.NewGuid().ToString("N"));
   try{
    Util.Root=temp;Util.FileName=System.IO.Path.Combine(temp,"monitor.json");Util.AppIcon=SystemIcons.Application;
    using(MainForm form=new MainForm(false)){
     form.Shown+=delegate{form.BeginInvoke((MethodInvoker)delegate{
      var flags=BindingFlags.NonPublic|BindingFlags.Instance;var type=typeof(MainForm);
      var lamp=(Form)type.GetField("lamp",flags).GetValue(form);
      var tray=(NotifyIcon)type.GetField("tray",flags).GetValue(form);
      // A pending red count-only event can turn the actual lamp green on the next confirmed reading.
      oldReview.Reviews="95";var loadedCfg=(Settings)type.GetField("cfg",flags).GetValue(form);
      var upgrade=new Pin(){Label="Marcenaria",Baseline=oldReview,Current=cached,Alert=true,Signature="Avaliações: 95 → 96",AlertText="2026-12-12 15:51:39 — Avaliações: 95 → 96"};
      loadedCfg.Pins.Add(upgrade);
      type.GetMethod("Apply",flags).Invoke(form,new object[]{upgrade,cached,""});
      Yes(upgrade.Alert&&upgrade.GreenAlert&&(bool)type.GetField("lampGreen",flags).GetValue(form));
      var adverse=new Pin(){Label="Outro local",Alert=true,GreenAlert=false};loadedCfg.Pins.Add(adverse);
      type.GetMethod("UpdateAlarm",flags).Invoke(form,null);Yes(!(bool)type.GetField("lampGreen",flags).GetValue(form));
      loadedCfg.Pins.Remove(adverse);type.GetMethod("UpdateAlarm",flags).Invoke(form,null);
      Yes((bool)type.GetField("lampGreen",flags).GetValue(form));
      type.GetMethod("Collapse",flags).Invoke(form,null);
      Yes(!form.Visible&&lamp.Visible&&tray.Visible);
      foreach(Form opened in Application.OpenForms)Yes(opened==form||opened==lamp);
      type.GetMethod("Restore",flags).Invoke(form,null);Yes(form.Visible&&tray.Visible);
      form.Close();
     });};
     Application.Run(form);
     Yes(form.IsDisposed);
     var fields=typeof(MainForm);
     Yes((bool)fields.GetField("exit",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(form));
     Yes(((Form)fields.GetField("lamp",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(form)).IsDisposed);
     Yes(System.IO.File.Exists(Util.FileName));Yes(Application.OpenForms.Count==0);
    }
   }finally{Util.Root=oldRoot;Util.FileName=oldFile;if(System.IO.Directory.Exists(temp))System.IO.Directory.Delete(temp,true);}
   Console.WriteLine("All monitor tests passed.");
   return 0;
  }
 }
}
