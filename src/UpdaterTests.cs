using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
namespace AeroGuide {
 static class UpdaterTests {
  static void Expect(bool b,string label){if(!b)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);}
  static string Fixture(string tag,string digest,string url,string state="uploaded",long size=120000,bool prerelease=false,bool draft=false,bool duplicate=false){
   var asset=new Dictionary<string,object>{{"name","AeroGuide_"+tag+"_Windows_x64.msi"},{"digest",digest},{"browser_download_url",url},{"size",size},{"state",state}};
   var assets=new List<object>{asset};if(duplicate)assets.Add(asset);
   return Store.Json().Serialize(new Dictionary<string,object>{{"tag_name",tag},{"draft",draft},{"prerelease",prerelease},{"assets",assets}});
  }
  static void Reject(string json,string label){try{ReleaseUpdater.Parse(json,new Version("5.5.21"));}catch(InvalidDataException){Expect(true,label);return;}throw new Exception("Unexpected acceptance: "+label);}
  static double Channel(int c){double s=c/255.0;return s<=0.04045?s/12.92:Math.Pow((s+0.055)/1.055,2.4);}
  static double Luminance(Color c){return 0.2126*Channel(c.R)+0.7152*Channel(c.G)+0.0722*Channel(c.B);}
  static double Contrast(Color a,Color b){double x=Luminance(a),y=Luminance(b);return (Math.Max(x,y)+0.05)/(Math.Min(x,y)+0.05);}
  static void CheckArtwork(){
   var src=ArtworkScene.CoverSource(600,900,1280,360);
   Expect(src.Width<=600&&src.Height<=900&&src.X>=0&&src.Y>=0&&Math.Abs(src.Width/src.Height-1280f/360f)<0.001f,"portrait canvas crop preserves geometry");
   src=ArtworkScene.CoverSource(1920,620,1280,360);
   Expect(src.Width<=1920&&src.Height<=620&&Math.Abs(src.Width/src.Height-1280f/360f)<0.001f,"landscape canvas crop preserves geometry");
   var pixels=ArtworkScene.PixelSource(new RectangleF(868,64,396,250));
   Expect(pixels==new RectangleF(1736,128,792,500),"wheel repaint samples exact shared panorama");
   Color bg=ColorTranslator.FromHtml("#0B1017"),accent=ColorTranslator.FromHtml("#64E4EB"),panel=ColorTranslator.FromHtml("#131D29"),muted=ColorTranslator.FromHtml("#9BAFBE"),white=ColorTranslator.FromHtml("#F1F7FA");
   using(Bitmap bright=new Bitmap(256,72))using(Bitmap portrait=new Bitmap(60,90)){
    using(Graphics g=Graphics.FromImage(bright))g.Clear(Color.White);
    using(Graphics g=Graphics.FromImage(portrait))g.Clear(Color.Red);
    using(Bitmap plain=ArtworkScene.Render(null,null,bg,accent))
    using(Bitmap canvas=ArtworkScene.Render(bright,portrait,bg,accent))
    using(Bitmap coverOnly=ArtworkScene.Render(null,portrait,bg,accent)){
     Expect(canvas.Width==2560&&canvas.Height==720&&coverOnly.Width==2560,"art scene matches the native EDGE display");
     Expect(canvas.GetPixel(2000,320).G>plain.GetPixel(2000,320).G+20,"real hero art contributes visible background");
     Expect(coverOnly.GetPixel(2000,320).R>coverOnly.GetPixel(2000,320).G+35,"cover-only fallback preserves artwork color");
     bool passes=true;
     for(int y=128;y<628;y+=30)for(int x=32;x<2528;x+=40){
      Color behind=ArtworkScene.Mix(canvas.GetPixel(x,y),ArtworkScene.Mix(panel,accent,0.035f),207f/255f);
      if(Contrast(muted,behind)<4.5||Contrast(white,behind)<4.5)passes=false;
     }
     Expect(passes,"content text retains 4.5:1 contrast over bright artwork");
     using(Graphics g=Graphics.FromImage(canvas)){
      ArtworkScene.Chrome(g,new RectangleF(0,0,2560,110),bg,false);
      ArtworkScene.Chrome(g,new RectangleF(0,652,2560,68),bg,true);
     }
     passes=true;
     for(int x=0;x<2560;x+=40){
      Color ink=x<1450?muted:white;
      if(Contrast(ink,canvas.GetPixel(x,54))<4.5||Contrast(muted,canvas.GetPixel(x,680))<4.5)passes=false;
     }
     Expect(passes,"navigation and footer retain readable contrast");
    }
   }
  }
  static Achievement Ach(string id,bool done){return new Achievement(){ApiName=id,Name=id,Done=done};}
  static void CheckAchievementScrolling(){
   var legacy=Store.Json().Deserialize<Settings>("{}");
   Expect(!legacy.AchievementListView,"existing profiles keep paged achievements until list mode is selected");
   legacy.AchievementListView=true;var restored=Store.Json().Deserialize<Settings>(Store.Json().Serialize(legacy));
   Expect(restored.AchievementListView,"scrolling list preference survives app restarts");
   var pins=new List<string>{"THREE","ONE"};
   var all=new List<Achievement>{new Achievement(){ApiName="ONE"},new Achievement(){ApiName="TWO"},new Achievement(){ApiName="THREE"},new Achievement(){ApiName="FOUR"}};
   var ordered=AchievementPinStore.Resolve(pins,all).Concat(AchievementPinStore.Remaining(pins,all,"All")).Select(a=>a.ApiName).ToArray();
   Expect(ordered.SequenceEqual(new[]{"THREE","ONE","TWO","FOUR"}),"overview list prioritizes pins and still includes every remaining achievement once");
   var motion=new AchievementScrollMotion();motion.Bounds(1200);motion.By(240);
   bool bounded=true,monotone=true;
   for(int i=0;i<100;i++){double old=motion.Position;motion.Advance(.016);if(motion.Position<old)monotone=false;if(motion.Position<0||motion.Position>motion.Maximum)bounded=false;}
   Expect(bounded&&monotone&&motion.Position==240&&!motion.Moving,"mouse-wheel scrolling eases continuously to its exact target");
   var slow=new AchievementScrollMotion();var fast=new AchievementScrollMotion();
   slow.Bounds(1200);fast.Bounds(1200);slow.By(240);fast.By(240);
   for(int i=0;i<10;i++)slow.Advance(.032);for(int i=0;i<20;i++)fast.Advance(.016);
   Expect(Math.Abs(slow.Position-fast.Position)<.0001,"scrolling motion is independent of 30 or 60 FPS scheduling");
   motion.Jump(1170);motion.Fling(1200);
   for(int i=0;i<100;i++){motion.Advance(.016);if(motion.Position<0||motion.Position>1200)bounded=false;}
   Expect(bounded&&motion.Position==1200&&!motion.Moving,"inertial touch scroll stops at the bottom without overshooting");
   motion.Jump(20);motion.Fling(-1000);
   for(int i=0;i<100;i++){motion.Advance(.016);if(motion.Position<0||motion.Position>1200)bounded=false;}
   Expect(bounded&&motion.Position==0&&!motion.Moving,"inertial touch scroll stops cleanly at the top");
   motion.Jump(400);motion.Reveal(520,553,117);Expect(motion.Target==436,"controller focus reveals offscreen row without page navigation");
   motion.Jump(400);motion.Reveal(360,385,117);Expect(motion.Target==360,"controller can scroll up to an offscreen row");
   motion.Jump(500);motion.Bounds(200);Expect(motion.Position==200&&motion.Target==200&&!motion.Moving,"shorter filtered list clamps its old offset");
   motion.Reset();Expect(motion.Position==0&&motion.Maximum==0&&!motion.Moving,"tab and game changes clear obsolete scroll state");

   var drag=new AchievementScrollGesture();var down=new PointF(150,205);
   drag.Begin(down,1,0,false,0,"row");drag.Move(new PointF(151,206),1.04);
   Expect(drag.Tap(new PointF(151,206))&&drag.Key=="row","small touch jitter remains a tap on the selected achievement");
   drag.Move(new PointF(151,185),1.08);
   Expect(drag.Moved&&!drag.Tap(new PointF(151,185))&&drag.ReleaseSpeed(1.09)>0,"vertical swipe scrolls rather than activating the row or pin");
   drag.Move(down,1.12);Expect(!drag.Tap(down),"returning finger to original location after a drag cannot accidentally pin or expand");
   Expect(drag.ReleaseSpeed(1.5)==0,"holding still before release cancels fling velocity");
   drag.Cancel();Expect(!drag.Active&&!drag.Tap(down),"lost mouse capture cancels a gesture");
   drag.Begin(down,2,0,true,5,null);Expect(!drag.Tap(down)&&drag.ReleaseSpeed(2.01)==0,"scrollbar interaction never activates an achievement");

   foreach(bool overview in new[]{true,false}){
    RectangleF viewport=AchievementScrollLayout.Viewport(overview),area=AchievementScrollLayout.RowsArea(viewport),rail=AchievementScrollLayout.Rail(viewport);
    RectangleF footer=overview?AchievementDropdownLayout.OverviewFooter:AchievementDropdownLayout.FullFooter;
    Expect(viewport.Contains(area)&&viewport.Contains(rail)&&!area.IntersectsWith(rail)&&!viewport.IntersectsWith(footer)&&rail.Width*2>=44,"list, scrollbar and footer use nonoverlapping native touch geometry");
    if(!overview)Expect(!viewport.IntersectsWith(AchievementDropdownLayout.Pinned),"full achievements pinned column remains fixed outside the scroll viewport");
    var progress=Enumerable.Repeat(0f,200).ToList();progress[4]=.5f;progress[5]=.5f;
    float content;var rows=AchievementScrollLayout.Rows(viewport,progress,overview,out content);
    float rowHeight=overview?AchievementDropdownLayout.CompactRow:AchievementDropdownLayout.WideRow;
    float detail=overview?AchievementDropdownLayout.CompactDetail:AchievementDropdownLayout.WideDetail;
    Expect(rows.Count==200&&Math.Abs(content-(200*rowHeight+199*AchievementDropdownLayout.Gap+detail))<.01,"expanded rows contribute their real animated height to scrollable content");
    double maximum=content-viewport.Height;
    var start=AchievementScrollLayout.Thumb(rail,content,viewport.Height,0);
    var end=AchievementScrollLayout.Thumb(rail,content,viewport.Height,maximum);
    Expect(start.Top==rail.Top&&Math.Abs(end.Bottom-rail.Bottom)<.001&&rail.Contains(start)&&rail.Contains(end)&&start.Height*2>=44,"scrollbar thumb maps full range and remains touch sized");
    var middle=AchievementScrollLayout.Thumb(rail,content,viewport.Height,maximum*.5);
    Expect(Math.Abs(AchievementScrollLayout.ThumbPosition(rail,middle.Height,maximum,middle.Top)-maximum*.5)<.01,"draggable thumb maps screen position to the list offset");
    bool safe=true;int maxVisible=0;
    foreach(double offset in new[]{0d,12d,100d,maximum*.5,maximum}){
     int visible=0;
     for(int i=0;i<rows.Count;i++){
      var entry=AchievementScrollLayout.OnScreen(rows[i],viewport,offset);
      if(!AchievementScrollLayout.Visible(entry,area))continue;
      visible++;
      var row=AchievementScrollLayout.HitClip(AchievementDropdownLayout.Toggle(entry.Row),viewport);
      var pin=AchievementScrollLayout.HitClip(AchievementDropdownLayout.Pin(entry.Row),viewport);
      if(row.Width>0&&row.Height>0&&(!area.Contains(row)||row.IntersectsWith(footer)||row.IntersectsWith(rail)))safe=false;
      if(pin.Width>0&&pin.Height>0&&(!area.Contains(pin)||pin.IntersectsWith(footer)||pin.IntersectsWith(rail)))safe=false;
     }
     maxVisible=Math.Max(maxVisible,visible);
    }
    Expect(safe&&maxVisible<=6,"virtualized rows and clipped hit targets cannot extend into footer or scrollbar");
    var last=AchievementScrollLayout.OnScreen(rows[199],viewport,maximum);
    Expect(Math.Abs(last.Detail.Bottom-viewport.Bottom)<.001,"final achievement is fully reachable at end of list");
    motion.Reset();motion.Bounds(maximum);motion.Jump(rows[4].Row.Top);
    motion.Reveal(rows[5].Row.Top,rows[5].Detail.Bottom,viewport.Height);
    Expect(motion.Target<=rows[5].Row.Top&&motion.Target+viewport.Height>=rows[5].Detail.Bottom-.01,"expanded description is automatically kept visible");
   }
  }
  static void CheckAchievementDropdowns(){
   var accordion=new AchievementAccordion();
   Expect(!accordion.Running&&accordion.Progress("FIRST",0)==0,"achievement dropdown starts closed");
   accordion.Toggle("FIRST",1);
   Expect(accordion.Running&&accordion.Progress("FIRST",1)==0&&Math.Abs(accordion.Progress("FIRST",1.12)-.5f)<.00001,"tap reveals description with time-based smootherstep");
   accordion.Advance(1.3);Expect(!accordion.Running&&accordion.Progress("FIRST",1.3)==1,"dropdown settles fully open");
   accordion.Toggle("SECOND",2);
   bool smooth=true;
   for(int i=0;i<=24;i++){
    double now=2+i*.01;float first=accordion.Progress("FIRST",now),second=accordion.Progress("SECOND",now);
    if(Math.Abs(first+second-1)>.00001||first<0||second<0||first>1||second>1)smooth=false;
   }
   Expect(smooth,"switching achievements retracts one and expands the other within a single height budget");
   float mid=accordion.Progress("SECOND",2.1);
   accordion.Toggle("SECOND",2.1);
   Expect(Math.Abs(accordion.Progress("SECOND",2.1)-mid)<.00001,"rapid second tap reverses without a positional jump");
   accordion.Advance(2.4);
   Expect(accordion.Target==""&&accordion.Progress("FIRST",2.4)==0&&accordion.Progress("SECOND",2.4)==0,"second tap collapses the detail completely");
   accordion.Toggle("THIRD",3);accordion.Reset();
   Expect(!accordion.Running&&accordion.Progress("THIRD",3.3)==0,"changing game, tabs or page clears transient dropdown state");

   var old=Store.Json().Deserialize<Settings>("{}");
   Expect(AchievementPinStore.Names(old,"42").Count==0,"old settings migrate with empty pins");
   Expect(AchievementPinStore.Toggle(old,"42","FIRST")==AchievementPinResult.Added&&AchievementPinStore.Toggle(old,"42","SECOND")==AchievementPinResult.Added&&AchievementPinStore.Toggle(old,"42","THIRD")==AchievementPinResult.Added,"three goals can be pinned per game");
   Expect(AchievementPinStore.Toggle(old,"42","FOURTH")==AchievementPinResult.Full&&AchievementPinStore.Names(old,"42").SequenceEqual(new[]{"FIRST","SECOND","THIRD"}),"fourth pin cannot replace existing user goals without consent");
   Expect(AchievementPinStore.Toggle(old,"99","FOURTH")==AchievementPinResult.Added&&AchievementPinStore.Names(old,"99").Count==1,"another game has independent pin slots");
   Expect(AchievementPinStore.Toggle(old,"42","second")==AchievementPinResult.Removed&&AchievementPinStore.Toggle(old,"42","FOURTH")==AchievementPinResult.Added,"pin toggle is case-insensitive and releases one slot");
   var saved=Store.Json().Deserialize<Settings>(Store.Json().Serialize(old));
   var pins=AchievementPinStore.Names(saved,"42");
   Expect(pins.SequenceEqual(new[]{"FIRST","THIRD","FOURTH"})&&AchievementPinStore.Names(saved,"99").SequenceEqual(new[]{"FOURTH"}),"pin order and game scoping persist across restarts");
   saved.AchievementPins["bad"]=new List<string>{null,"","A","a","B","C","D"};
   Expect(AchievementPinStore.Names(saved,"bad").SequenceEqual(new[]{"A","B","C"}),"invalid duplicate and excessive persisted pins are safely bounded");
   saved.AchievementPins["null"]=null;Expect(AchievementPinStore.Names(saved,"null").Count==0,"null pin lists are safe");
   saved.AchievementPins=null;Expect(AchievementPinStore.Toggle(saved,"42","FIRST")==AchievementPinResult.Added,"null pin dictionary is restored on change");
   var all=new List<Achievement>{
    new Achievement(){ApiName="first",Name="First",Done=true,HiddenKnown=true},
    new Achievement(){ApiName="FOURTH",Name="Fourth",HiddenKnown=true},
    new Achievement(){ApiName="OTHER",Name="Other",HiddenKnown=true},
    new Achievement(){ApiName="DONE",Name="Done",Done=true,HiddenKnown=true}};
   var resolved=AchievementPinStore.Resolve(pins,all);
   Expect(resolved.Count==3&&resolved[0].Done&&resolved[1].Unavailable&&resolved[2].ApiName=="FOURTH","pin resolution uses refreshed Steam records, preserves missing goals and order");
   Expect(AchievementPinStore.Remaining(pins,all,"All").Select(a=>a.ApiName).SequenceEqual(new[]{"OTHER","DONE"})&&AchievementPinStore.Remaining(pins,all,"Locked").Single().ApiName=="OTHER"&&AchievementPinStore.Remaining(pins,all,"Unlocked").Single().ApiName=="DONE","pinned goals stay separate from all filtered browse pages without duplicates");
   Expect(AchievementPinStore.PageCount(100,0)==1&&AchievementPinStore.PageCount(7,3)==3&&AchievementPinStore.PageCount(0,6)==1,"overview paging stays valid when all three positions are pinned");
   var hidden=new Achievement(){ApiName="secret",Name="Secret title",Detail="Secret description",Hidden=true,HiddenKnown=true};
   Expect(AchievementVisibility.Title(hidden,true)=="Hidden achievement"&&AchievementVisibility.Detail(hidden,true)=="Spoiler protected","expanding or pinning a hidden achievement never exposes the description");
   hidden.Hidden=false;hidden.HiddenKnown=false;Expect(AchievementVisibility.Protected(hidden,true),"unknown hidden metadata is also protected");
   hidden.Done=true;Expect(AchievementVisibility.Title(hidden,true)=="Secret title"&&AchievementVisibility.Detail(hidden,true)=="Secret description","pinned entry updates to reveal real text after Steam confirms unlock");

   var regions=new[]{AchievementDropdownLayout.Overview,AchievementDropdownLayout.Pinned,AchievementDropdownLayout.Browse(0),AchievementDropdownLayout.Browse(1),AchievementDropdownLayout.Browse(2)};
   RectangleF toast=AchievementCelebrationArt.Card(CompactPanelLayout.Frame(16,64,392,250),.35);
   bool geometry=true,touch=true,successive=true;
   for(int region=0;region<regions.Length;region++){
    RectangleF bounds=regions[region];bool compact=region<2;int count=compact?3:2;
    RectangleF footer=region==0?AchievementDropdownLayout.OverviewFooter:AchievementDropdownLayout.FullFooter;
    geometry=geometry&&!bounds.IntersectsWith(footer)&&!bounds.IntersectsWith(toast);
    for(int i=0;i<count;i++)for(int j=0;j<count;j++)for(int sample=0;sample<=20;sample++){
     var progress=new float[count];progress[i]=MotionTiming.Smooth(sample/20.0);if(i!=j)progress[j]=1-progress[i];
     var rows=AchievementDropdownLayout.Rows(bounds,progress,compact);
     for(int k=0;k<count;k++){
      var entry=rows[k];var pin=AchievementDropdownLayout.Pin(entry.Row);var toggle=AchievementDropdownLayout.Toggle(entry.Row);
      geometry=geometry&&bounds.Contains(entry.Row)&&entry.Detail.Bottom<=bounds.Bottom+.001f&&entry.Detail.Top==entry.Row.Bottom&&!entry.Row.IntersectsWith(entry.Detail)&&!entry.Row.IntersectsWith(footer);
      if(k+1<count)successive=successive&&entry.Detail.Bottom<=rows[k+1].Row.Top+.001f;
      touch=touch&&entry.Row.Contains(pin)&&entry.Row.Contains(toggle)&&!pin.IntersectsWith(toggle)&&pin.Width*2>=44&&pin.Height*2>=44;
      if(entry.Progress>=.9999f){
       var prev=AchievementDropdownLayout.PreviousDetail(entry.Detail);var next=AchievementDropdownLayout.NextDetail(entry.Detail);
       touch=touch&&entry.Detail.Contains(prev)&&entry.Detail.Contains(next)&&!prev.IntersectsWith(next)&&prev.Width*2>=44&&prev.Height*2>=44;
      }
     }
    }
   }
   Expect(geometry&&successive,"native EDGE dropdown geometry fits at every animation sample, pushes following rows down and never covers footer or unlock toast");
   Expect(touch,"row, pin and description paging targets stay distinct and meet 44-pixel native touch size");
   string lengthy=String.Join(" ",Enumerable.Repeat("Explore every region and complete the challenge with your companions.",18));
   var descriptions=AchievementDescriptionPages.Split(lengthy,210,27);
   Expect(descriptions.Count>1&&descriptions.All(x=>x.Length>0)&&String.Concat(descriptions)==lengthy,"long actual Steam descriptions paginate without losing or replacing any text");
   string unicode=String.Concat(Enumerable.Repeat("島🌴 Achievement ",80));
   var texts=AchievementDescriptionPages.Split(unicode,210,27);
   Expect(String.Concat(texts)==unicode&&texts.All(x=>!Char.IsHighSurrogate(x[x.Length-1])&&!Char.IsLowSurrogate(x[0])),"long localized descriptions retain complete Unicode characters");
   Expect(AchievementDescriptionPages.Split("Short achievement.",210,27).Count==1,"short descriptions appear directly in a single dropdown");
  }
  static void CheckAchievementCelebrations(){
   var tracker=new AchievementUnlockTracker();
   var old=Ach("ALREADY_EARNED",true);var locked=Ach("FIND_ISLAND",false);var unlocked=Ach("FIND_ISLAND",true);
   Expect(tracker.Observe("1",new[]{old,locked}).Count==0,"first Steam achievement sync establishes a silent baseline");
   Expect(tracker.Observe("1",null).Count==0&&tracker.Observe("1",new[]{old}).Count==0,"failed and partial Steam syncs preserve known achievement states");
   var earned=tracker.Observe("1",new[]{old,unlocked,unlocked});
   Expect(earned.Count==1&&earned[0]==unlocked,"only a newly unlocked achievement triggers one celebration");
   Expect(tracker.Observe("1",new[]{unlocked}).Count==0,"repeated achievement snapshots do not celebrate again");
   tracker.Observe("1",new[]{locked});
   Expect(tracker.Observe("1",new[]{unlocked}).Count==0,"stale locked state followed by unlock cannot replay a celebration");
   Expect(tracker.Observe("2",new[]{unlocked}).Count==0,"same API name in a different game has an independent baseline");
   Expect(tracker.Observe("1",new[]{Ach("NEW_CATALOG_ENTRY",true)}).Count==0,"new catalog entries already unlocked do not masquerade as fresh unlocks");
   tracker.Observe("1",new[]{Ach("A",false),Ach("B",false)});
   var batch=tracker.Observe("1",new[]{Ach("a",true),Ach("B",true)});
   Expect(batch.Count==2,"multiple new unlocks are grouped and API names compare case-insensitively");
   tracker.Clear();
   Expect(tracker.Observe("1",new[]{old,unlocked}).Count==0,"account reconnect resets achievement baseline without replaying old data");
   Expect(AchievementUnlockTracker.RunningInterval==10&&AchievementUnlockTracker.IdleInterval==300,"in-game Web API fallback is ten seconds while idle cadence stays five minutes");
   var celebration=new AchievementCelebration();
   celebration.Begin("1",earned,10);
   Expect(celebration.Advance("1",false,10)&&!celebration.Showing,"hidden panel holds a new celebration briefly without hijacking navigation");
   Expect(celebration.Advance("1",true,12)&&celebration.Showing&&celebration.Elapsed(12)==0,"visible panel starts a full short achievement celebration");
   Expect(celebration.Advance("1",true,15)&&celebration.Elapsed(15)==3,"animation remains visible for its intended duration");
   Expect(!celebration.Advance("1",true,15.5)&&!celebration.Pending,"animation ends and does not replay on reopening the panel");
   celebration.Begin("1",earned,20);celebration.Advance("1",false,20);celebration.Begin("1",batch,21);
   Expect(celebration.Earned.Count==3&&!celebration.Showing,"simultaneous pending unlocks merge without duplicate names");
   Expect(!celebration.Advance("2",true,21)&&!celebration.Pending,"changing game discards stale celebration");
   celebration.Begin("1",batch,30);
   Expect(!celebration.Advance("1",true,61),"pending celebration expires instead of replaying long after the unlock");
   celebration.Begin("1",earned,70);celebration.Advance("1",true,70);celebration.Begin("1",batch,71);
   Expect(celebration.Earned.Count==2,"new batch during an animation does not replay the older achievement");
   celebration.Advance("1",true,71);
   Expect(!celebration.Advance("1",false,72),"leaving the visible panel ends a started celebration");
   Color marker=Color.FromArgb(20,30,40),accent=Color.FromArgb(68,224,242),rowColor=Color.FromArgb(43,58,76);
   Expect(AchievementCelebrationArt.Visibility(0)==0&&AchievementCelebrationArt.Visibility(.35)>.99f&&AchievementCelebrationArt.Visibility(AchievementCelebration.Duration)==0,"edge glow and top notification ease in and fade out without a flash");
   // The actual achievement panels extend through the compact panel margins.
   foreach(bool overview in new[]{true,false}){
    RectangleF area=CompactPanelLayout.Frame(16,64,overview?392:1248,250);
    RectangleF card=AchievementCelebrationArt.Card(area,.35),entry=AchievementCelebrationArt.Card(area,0);
    RectangleF bar=new RectangleF(30,overview?146:140,overview?364:1219,6);
    RectangleF list=new RectangleF(30,overview?174:155,overview?364:1219,overview?90:100);
    RectangleF footer=new RectangleF(30,271,overview?364:1219,31);
    Expect(area.Contains(card)&&entry.Y<card.Y&&card.Bottom+2<bar.Top&&!card.IntersectsWith(list)&&!card.IntersectsWith(footer),"achievement toast slides into the top of the panel without obstructing progress or rows");
    if(!overview)Expect(card.Right<510,"full achievements toast leaves filters and all action buttons unobstructed");
    using(var icon=new Bitmap(32,32))using(var a=new Bitmap(2560,720))using(var b=new Bitmap(2560,720))using(var normal=new Bitmap(2560,720))using(var ended=new Bitmap(2560,720)){
     using(var g=Graphics.FromImage(icon))g.Clear(Color.FromArgb(207,30,113));
     using(var g=Graphics.FromImage(normal)){
      g.Clear(marker);g.ScaleTransform(2,2);
      using(var brush=new SolidBrush(rowColor)){g.FillRectangle(brush,bar);g.FillRectangle(brush,list);g.FillRectangle(brush,footer);}
     }
     using(var g=Graphics.FromImage(a)){g.DrawImageUnscaled(normal,0,0);g.ScaleTransform(2,2);AchievementCelebrationArt.Paint(g,area,icon,"Explorer of the island",1,accent,.35);}
     using(var g=Graphics.FromImage(b)){g.DrawImageUnscaled(normal,0,0);g.ScaleTransform(2,2);AchievementCelebrationArt.Paint(g,area,icon,"Explorer of the island",1,accent,1.05);}
     using(var g=Graphics.FromImage(ended)){g.DrawImageUnscaled(normal,0,0);g.ScaleTransform(2,2);AchievementCelebrationArt.Paint(g,area,icon,"Explorer of the island",1,accent,AchievementCelebration.Duration);}
     int motion=0,art=0,gold=0,left=0,right=0,top=0,bottom=0;bool clipped=true,interior=true,restored=true,rows=true;
     var toast=card;toast.Inflate(2,4);
     for(int y=(int)area.Top*2-6;y<area.Bottom*2+6;y++)for(int x=(int)area.Left*2-6;x<area.Right*2+6;x++){
      Color c=a.GetPixel(x,y),before=normal.GetPixel(x,y);float xx=x/2f,yy=y/2f;bool changed=c.ToArgb()!=before.ToArgb();
      if(c.ToArgb()!=b.GetPixel(x,y).ToArgb())motion++;
      if(ended.GetPixel(x,y).ToArgb()!=before.ToArgb())restored=false;
      if(changed){
       if(!area.Contains(xx,yy))clipped=false;
       float l=xx-area.Left,r=area.Right-xx,t=yy-area.Top,bt=area.Bottom-yy;
       if(!toast.Contains(xx,yy)&&Math.Min(Math.Min(l,r),Math.Min(t,bt))>9)interior=false;
       if(l<8&&yy>area.Top+85&&yy<area.Bottom-12)left++;
       if(r<8&&yy>area.Top+85&&yy<area.Bottom-12)right++;
       if(t<8&&xx>area.Left+12&&xx<area.Right-12)top++;
       if(bt<8&&xx>area.Left+12&&xx<area.Right-12)bottom++;
       if(bar.Contains(xx,yy)||list.Contains(xx,yy)||footer.Contains(xx,yy))rows=false;
      }
      if(c.R>175&&c.G<55&&c.B>75&&c.B<150)art++;
      if(c.R>200&&c.G>140&&c.B<180)gold++;
     }
     Expect(clipped&&interior&&rows,"native edge lighting is restricted to panel rim and header toast; rows, progress and controls remain visible");
     Expect(left>100&&right>100&&top>100&&bottom>100&&motion>100,"actual Windows frame lights all four edges with an animated color sweep");
     Expect(art>1000&&gold>100,"header toast renders real achievement artwork and bright icon/title accents");
     Expect(restored,"after animation no glow, notification or stray particles remain");
    }
   }
  }
  static void KvString(BinaryWriter w,string key,string value){w.Write((byte)1);KvCString(w,key);KvCString(w,value);}
  static void KvInt(BinaryWriter w,string key,int value){w.Write((byte)2);KvCString(w,key);w.Write(value);}
  static void KvCString(BinaryWriter w,string value){w.Write(System.Text.Encoding.UTF8.GetBytes(value));w.Write((byte)0);}
  static void KvObject(BinaryWriter w,string key,Action body){w.Write((byte)0);KvCString(w,key);body();w.Write((byte)8);}
  static byte[] KvFixture(Action<BinaryWriter> body){
   using(var m=new MemoryStream())using(var w=new BinaryWriter(m)){body(w);w.Write((byte)8);w.Flush();return m.ToArray();}
  }
  static byte[] AchievementSchemaFixture(){
   return KvFixture(w=>KvObject(w,"123",()=>KvObject(w,"stats",()=>{
    KvObject(w,"7",()=>{
     KvString(w,"type","ACHIEVEMENTS");KvObject(w,"bits",()=>{
      KvObject(w,"0",()=>{KvString(w,"name","ISLAND");KvObject(w,"display",()=>{KvObject(w,"name",()=>KvString(w,"english","Island explorer"));KvObject(w,"desc",()=>KvString(w,"english","Visit the island"));KvInt(w,"hidden",0);KvString(w,"icon",new string('a',40)+".jpg");KvString(w,"icon_gray",new string('b',40));});});
      KvObject(w,"31",()=>{KvString(w,"name","SECRET");KvObject(w,"display",()=>{KvString(w,"name","Hidden cave");KvInt(w,"hidden",1);KvString(w,"icon","https://invalid.example/unsafe.jpg");});});
     });
    });
    KvObject(w,"8",()=>{KvString(w,"type","INT");KvString(w,"name","KILLS");});
   })));
  }
  static byte[] AchievementPlayerFixture(int data,int t0,int t31,int kills){
   return KvFixture(w=>KvObject(w,"cache",()=>{
    KvInt(w,"crc",1234);KvObject(w,"PendingChanges",()=>{});
    KvObject(w,"7",()=>{KvInt(w,"data",data);KvObject(w,"AchievementTimes",()=>{KvInt(w,"0",t0);KvInt(w,"31",t31);});});
    KvObject(w,"8",()=>KvInt(w,"data",kills));
   }));
  }
  static void CheckLocalSteamAchievements(){
   const long start=1800000000;uint account=42,check;
   string sid=(LocalSteamAchievementReader.IndividualBase+account).ToString(System.Globalization.CultureInfo.InvariantCulture);
   Expect(LocalSteamAchievementReader.TryAccountId(sid,out check)&&check==account&&!LocalSteamAchievementReader.TryAccountId("1",out check),"local stats path uses validated Steam account ID, not the SteamID64");
   Expect(LocalSteamAchievementReader.Create("C:\\Steam",sid,"../123",start)==null,"invalid app ID cannot escape the Steam stats folder");
   var bytes=AchievementSchemaFixture();var schema=SteamBinaryStats.Schema(bytes,"123");
   Expect(schema.Count==2&&schema[0].Meta.Name=="Island explorer"&&schema[0].Meta.Detail=="Visit the island"&&schema[1].Meta.Hidden,"binary schema decodes English localized titles, descriptions, and hidden flag");
   Expect(schema[0].Meta.Icon.Contains("/apps/123/"+new string('a',40)+".jpg")&&schema[0].Meta.IconGray.EndsWith(new string('b',40)+".jpg")&&schema[1].Meta.Icon=="","local icon metadata is constrained to a real Steam image hash");
   var locked=SteamBinaryStats.Player(AchievementPlayerFixture(0,0,0,9900),schema);
   Expect(locked.Count==2&&locked.All(a=>!a.Done),"ordinary game-stat progress is not an achievement unlock");
   var historical=SteamBinaryStats.Player(AchievementPlayerFixture(1,(int)start-900,0,1),schema);
   var tracker=new AchievementUnlockTracker();
   Expect(tracker.ObserveLocal("123",historical,true,start,start).Count==0,"first local snapshot silently baselines historical unlocks");
   var fresh=SteamBinaryStats.Player(AchievementPlayerFixture(unchecked((int)0x80000001),(int)start-900,(int)start+1,1),schema);
   Expect(fresh.Count(a=>a.Done)==2&&fresh.Single(a=>a.ApiName=="SECRET").UnlockTime==start+1,"local player bitmask decodes bit 31 and its actual Unix unlock time");
   Expect(tracker.ObserveLocal("123",fresh,false,start,start+1).Single().ApiName=="SECRET","new local unlock immediately enters celebration before a web refresh");
   Expect(tracker.Observe("123",locked).Count==0&&tracker.Observe("123",fresh).Count==0,"stale then caught-up Web API responses never duplicate a local celebration");
   var merged=AchievementSources.Merge(locked,fresh);
   Expect(merged.Count(a=>a.Done)==2&&merged.Single(a=>a.ApiName=="SECRET").Name=="Hidden cave","local-positive state survives an older cloud snapshot with title and hidden status intact");
   var tc=new AchievementUnlockTracker();
   tc.Observe("123",locked);
   Expect(tc.ObserveLocal("123",historical,true,start,start).Count==0,"late first local cache read cannot replay an old server-stale unlock");
   tc=new AchievementUnlockTracker();
   Expect(tc.ObserveLocal("123",fresh,true,start,start+1).Single().ApiName=="SECRET","first newly created local cache can celebrate a proven current-session unlock only");
   tc=new AchievementUnlockTracker();tc.ObserveLocal("123",locked,true,start,start);
   var noTime=SteamBinaryStats.Player(AchievementPlayerFixture(1,0,0,1),schema);
   Expect(tc.ObserveLocal("123",noTime,false,start,start+1).Count==1,"new bit transition after a local baseline works even without an unlock timestamp");
   Expect(AchievementUnlockTracker.Cadence(true,true)==10&&AchievementUnlockTracker.Cadence(false,true)==20&&AchievementUnlockTracker.Cadence(false,false)==300,"fast cloud fallback applies even if Steam cannot identify a running game");
   Expect(LocalSteamAchievementReader.PollMilliseconds==250,"local cache is checked four times per second independently of Web API retries");
   string root=Path.Combine(Path.GetTempPath(),"AeroGuideLocalStats-"+Guid.NewGuid().ToString("N"));
   try{
    string dir=Path.Combine(root,"appcache","stats");Directory.CreateDirectory(dir);
    string schemaFile=Path.Combine(dir,"UserGameStatsSchema_123.bin"),userFile=Path.Combine(dir,"UserGameStats_42_123.bin");
    File.WriteAllBytes(schemaFile,bytes);
    var reader=LocalSteamAchievementReader.Create(root,sid,"123",start);
    Expect(reader!=null&&reader.Poll(account)==null,"missing local player cache gracefully falls back without throwing");
    File.WriteAllBytes(userFile,AchievementPlayerFixture(0,0,0,1));
    Expect(reader.Poll(account+1)==null,"local cache is not read for a different active Steam account");
    var baseline=reader.Poll(account);
    Expect(baseline!=null&&baseline.All(a=>!a.Done)&&reader.Poll(account)==null,"first read establishes the local baseline and unchanged bytes do not reparse");
    var stamp=File.GetLastWriteTimeUtc(userFile);long len=new FileInfo(userFile).Length;
    // A fixture emulates Steam writing an unlock into an equal-sized file.
    // The next local check must see it despite a coarse unchanged mtime.
    byte[] update=AchievementPlayerFixture(1,(int)start+1,0,1);
    File.WriteAllBytes(userFile,update);File.SetLastWriteTimeUtc(userFile,stamp);
    var local=reader.Poll(account);
    Expect(new FileInfo(userFile).Length==len&&local!=null&&local.Single(a=>a.ApiName=="ISLAND").Done,"next local poll sees the exact newly set bit even with unchanged file size and timestamp");
    Expect(File.ReadAllBytes(userFile).SequenceEqual(update),"Steam stats reader never modifies the user data");
    File.WriteAllBytes(userFile,update.Take(update.Length/2).ToArray());
    Expect(reader.Poll(account)==null,"truncated mid-write stats file does not publish a partial snapshot");
    File.WriteAllBytes(userFile,AchievementPlayerFixture(unchecked((int)0x80000001),(int)start+1,(int)start+2,1));
    var after=reader.Poll(account);
    Expect(after!=null&&after.Count(a=>a.Done)==2,"reader recovers after Steam finishes rewriting the stats file");
    File.WriteAllBytes(schemaFile,new byte[]{99,0});
    Expect(reader.Poll(account)==null,"unsupported Steam schema revision fails safely to the Web API");
    File.WriteAllBytes(schemaFile,bytes);File.SetLastWriteTimeUtc(schemaFile,DateTime.UtcNow.AddSeconds(2));
    Expect(reader.Poll(account)!=null,"schema cache reloads when valid definitions return");
   }finally{try{Directory.Delete(root,true);}catch{}}
  }
  static void CheckStartupLogo(){
   Settings legacy=Store.Json().Deserialize<Settings>("{}");
   Expect(legacy.StartupLogoEnabled,"existing profiles enable the new startup ident by default");
   legacy.StartupLogoEnabled=false;
   Expect(!Store.Json().Deserialize<Settings>(Store.Json().Serialize(legacy)).StartupLogoEnabled,"startup logo preference persists");
   Expect(MulligansLogo.Credit=="Created by"&&MulligansLogo.Name=="The Mulligans"&&MulligansLogo.Duration==2.8,"requested creator credit and short startup duration");
   var normal=new StartupSequence(true,false,false);
   Expect(normal.Phase==StartupPhase.Logo&&normal.Duration==MulligansLogo.Duration,"normal startup begins with the island animation");
   normal.Advance();Expect(normal.Phase==StartupPhase.None,"normal startup proceeds directly to the dashboard");
   var upgrade=new StartupSequence(true,true,true);
   Expect(upgrade.Phase==StartupPhase.Logo&&upgrade.Updated,"successful update begins with the startup ident");
   upgrade.Advance();Expect(upgrade.Phase==StartupPhase.Confetti&&upgrade.Duration==UpdateCelebration.Duration&&upgrade.Updated,"existing update confetti follows the startup logo");
   upgrade.Advance();Expect(upgrade.Phase==StartupPhase.None,"both startup animations finish without looping");
   Expect(new StartupSequence(false,true,true).Phase==StartupPhase.Confetti&&new StartupSequence(false,false,false).Phase==StartupPhase.None,"independent opt-outs preserve update confetti or skip both");
   PointF a=MulligansLogo.PalmTip(0.2),b=MulligansLogo.PalmTip(1.3);
   Expect(Math.Abs(a.X-b.X)>3,"palm canopy actually sways during startup");
   using(Bitmap frameA=new Bitmap(1280,360))using(Bitmap frameB=new Bitmap(1280,360)){
    using(Graphics g=Graphics.FromImage(frameA))MulligansLogo.Paint(g,0.2);
    using(Graphics g=Graphics.FromImage(frameB))MulligansLogo.Paint(g,1.3);
    int leaf=0,sand=0,motion=0,credit=0;bool staticText=true;
    for(int y=30;y<213;y++)for(int x=520;x<760;x++){
     Color c=frameA.GetPixel(x,y),other=frameB.GetPixel(x,y);
     if(c.G>105&&c.G>c.R+25&&c.G>c.B+14)leaf++;
     if(y>170&&c.R>160&&c.G>105&&c.B<165&&c.R>c.G+15)sand++;
     if(c.ToArgb()!=other.ToArgb())motion++;
    }
    for(int y=215;y<289;y++)for(int x=400;x<880;x++){
     Color c=frameA.GetPixel(x,y);
     if(c.R>150&&c.G>150&&c.B>150)credit++;
     if(c.ToArgb()!=frameB.GetPixel(x,y).ToArgb())staticText=false;
    }
    Expect(leaf>1000&&sand>500&&motion>1000,"real Windows bitmap contains palm, tiny gold island and animated geometry");
    Expect(credit>1300&&staticText,"bright creator credit stays legible and static while island animates");
    Expect(frameA.GetPixel(20,20).ToArgb()==frameB.GetPixel(20,20).ToArgb(),"startup avoids whole-screen flashes");
   }
   using(Bitmap edge=new Bitmap(2560,720)){
    using(Graphics g=Graphics.FromImage(edge)){g.ScaleTransform(2,2);MulligansLogo.Paint(g,2.0);}
    Color pixel=edge.GetPixel(1280,370);
    Expect(pixel.R>100&&edge.Width==2560&&edge.Height==720,"resolution-independent island mark renders at native EDGE size");
   }
  }
  static void CheckVividAndCelebration(){
   var legacy=Store.Json().Deserialize<Settings>("{}");
   Expect(legacy.VividLevel==1&&legacy.Celebrations,"older settings default to Vivid SDR and installer celebration");
   legacy.VividLevel=2;legacy.Celebrations=false;
   var restored=Store.Json().Deserialize<Settings>(Store.Json().Serialize(legacy));
   Expect(restored.VividLevel==2&&!restored.Celebrations&&VividColor.Normalize(-7)==1,"display mode and celebration preference round-trip safely");
   Color sample=Color.FromArgb(192,153,100,70);
   Color standard=VividColor.Grade(sample,0),vivid=VividColor.Grade(sample,1),plus=VividColor.Grade(sample,2);
   Expect(standard.ToArgb()==sample.ToArgb()&&vivid.A==sample.A&&plus.A==sample.A&&vivid.R-vivid.B>standard.R-standard.B&&plus.R-plus.B>vivid.R-vivid.B,"SDR grade keeps alpha and progressively enhances color separation");
   using(Bitmap source=new Bitmap(30,30))using(Bitmap rendered=new Bitmap(30,30)){
    using(Graphics g=Graphics.FromImage(source))g.Clear(Color.FromArgb(153,100,70));
    using(Graphics g=Graphics.FromImage(rendered))VividColor.Draw(g,source,new RectangleF(0,0,30,30),new RectangleF(0,0,30,30),2);
    Color expected=VividColor.Grade(Color.FromArgb(153,100,70),2),actual=rendered.GetPixel(15,15);
    Expect(Math.Abs(actual.R-expected.R)<=3&&Math.Abs(actual.G-expected.G)<=3&&Math.Abs(actual.B-expected.B)<=3,"real GDI+ bitmap grade matches the color matrix");
   }
   Color bg=ColorTranslator.FromHtml("#0B1017"),muted=ColorTranslator.FromHtml("#9BAFBE"),white=ColorTranslator.FromHtml("#F1F7FA"),accent=Color.Cyan,panel=ColorTranslator.FromHtml("#131D29");
   using(Bitmap whiteArt=new Bitmap(256,72)){
    using(Graphics g=Graphics.FromImage(whiteArt))g.Clear(Color.White);
    for(int level=0;level<=2;level++)using(Bitmap scene=ArtworkScene.Render(whiteArt,null,bg,accent,false,level)){
     bool readable=true;
     for(int x=32;x<2528;x+=88)for(int y=128;y<628;y+=48){
      Color behind=ArtworkScene.Mix(scene.GetPixel(x,y),ArtworkScene.Mix(panel,accent,0.035f),207f/255f);
      if(Contrast(muted,behind)<4.5||Contrast(white,behind)<4.5)readable=false;
     }
     Expect(readable,"SDR display mode "+VividColor.Name(level)+" retains dashboard contrast over bright artwork");
    }
   }
   Expect(!UpdateCelebration.InstallerLaunch(new string[0])&&!UpdateCelebration.InstallerLaunch(new[]{"--unknown"})&&UpdateCelebration.InstallerLaunch(new[]{"--after-install"}),"confetti is scoped to the explicit successful installer relaunch, not normal launches");
   Expect(!UpdateCelebration.HasPredecessor(new[]{"--after-install"})&&UpdateCelebration.HasPredecessor(new[]{"--after-install","{3A00871B-BD50-4E92-92D8-AC5A677C922A}"}),"welcome versus major-upgrade celebration is distinguished");
   var celebration=new UpdateCelebration(42);
   Expect(celebration.Particles.Count==112&&celebration.Particles.All(p=>p.Alpha(-1)==0&&p.Alpha(UpdateCelebration.Duration)==0),"confetti has a bounded lifetime with no persistent effect");
   Expect(celebration.Particles.All(p=>p.Position(2).Y>p.Position(1).Y)&&celebration.Particles.Any(p=>p.Alpha(1.5)>0),"confetti particles animate downwards and fade instead of flashing");
   using(Bitmap frame=new Bitmap(1280,360)){
    using(Graphics g=Graphics.FromImage(frame)){g.Clear(Color.Black);celebration.Paint(g,1.45);}
    bool nonBlack=false;for(int x=0;x<1280&&!nonBlack;x+=2)for(int y=0;y<360;y+=2)if(frame.GetPixel(x,y).ToArgb()!=Color.Black.ToArgb()){nonBlack=true;break;}
    Expect(nonBlack,"confetti renders visible animated particles on a real Windows bitmap");
   }
  }
  static void CheckOverviewTitleArt(){
   RectangleF art=OverviewTitleArt.Art,title=OverviewTitleArt.Title;
   Expect(art.Width>=120&&art.Height==46&&art.Right<title.Left&&title.Right<=1110&&art.Left>=772&&art.Bottom<54&&title.Bottom<54,"expanded Overview artwork sits beside title without touching navigation or window controls");
   RectangleF wide=OverviewTitleArt.Fit(1920,620,art),portrait=OverviewTitleArt.Fit(600,900,art);
   Expect(art.Contains(wide)&&art.Contains(portrait)&&Math.Abs(wide.Width/wide.Height-1920f/620)<0.001f&&Math.Abs(portrait.Width/portrait.Height-600f/900)<0.001f,"Overview title art fits full hero and portrait without distortion or cropping");
   using(Bitmap hero=new Bitmap(264,92))using(Bitmap cover=new Bitmap(60,90))using(Bitmap target=new Bitmap(264,92)){
    using(Graphics g=Graphics.FromImage(hero)){g.Clear(Color.Blue);g.FillRectangle(Brushes.Red,0,0,42,92);g.FillRectangle(Brushes.Green,222,0,42,92);}
    Expect(ArtworkScene.SceneImage(hero,cover)==hero&&ArtworkScene.SceneImage(null,cover)==cover,"Overview header prefers existing landscape hero with original cover fallback");
    using(Graphics g=Graphics.FromImage(target)){g.Clear(Color.Black);OverviewTitleArt.Draw(g,hero,new RectangleF(0,0,264,92),0);}
    Expect(target.GetPixel(10,46).R>200&&target.GetPixel(130,46).B>200&&target.GetPixel(254,46).G>90,"both sides and center of game artwork visible at native EDGE header resolution");
   }
   Expect(OverviewCaseShelf.Stage==new RectangleF(882,96,368,137)&&OverviewCaseShelf.Clip==new RectangleF(915,97,302,136)&&OverviewCaseShelf.Arc==new RectangleF(914,194,306,47)&&OverviewCaseShelf.Dim==0.36f,"Overview game cases retain original shelf bounds, clipping, perspective rail and artwork shading");
  }
  static void CheckLaunchRefresh(){
   var launch=new GameLaunchState();
   Expect(launch.ObserveRegistry("42",true,0)&&launch.ActiveId=="42","Steam registry launch immediately activates known title");
   int revision=launch.Revision;
   Expect(!launch.ObserveRegistry("42",true,250)&&launch.Revision==revision,"unchanged registry polls never interrupt manual browsing");
   Expect(!launch.ObserveProcesses(new[]{"99"},"99",revision,250)&&launch.ActiveId=="42","foreground or process changes cannot override known Steam launch");
   Expect(launch.ObserveRegistry("99",true,500)&&launch.ActiveId=="99","new Steam title replaces running game");
   Expect(!launch.ObserveProcesses(new[]{"42"},"42",revision,550)&&launch.ActiveId=="99","stale background scan cannot roll back new Steam launch");
   Expect(!launch.ObserveRegistry("",false,600)&&!launch.ObserveRegistry("99",true,800),"temporary registry glitch does not replay launch");
   launch.ObserveRegistry("0",false,1000);
   Expect(launch.ObserveRegistry("99",true,1750),"same game relaunch refreshes the dashboard after confirmed registry clear");
   Expect(!launch.ObserveRegistry("100",false,2000)&&launch.ActiveId=="99","unknown launch waits for newly installed title catalog");
   Expect(launch.ObserveRegistry("100",true,2250)&&launch.ActiveId=="100","newly cataloged launch resolves without another registry change");
   launch.ObserveRegistry("",false,2500);
   Expect(!launch.ObserveProcesses(new string[0],"",launch.Revision,3500)&&launch.ActiveId=="","confirmed game exit keeps no running title");
   Expect(launch.ObserveProcesses(new[]{"55"},"55",launch.Revision,3750)&&launch.ActiveId=="55","process-only Steam launch is supported");
   Expect(!launch.ObserveProcesses(new[]{"55"},"55",launch.Revision,4000),"unchanged fallback process scan does not repeat launch");
   Expect(launch.ObserveProcesses(new[]{"55","66"},"55",launch.Revision,4500)&&launch.ActiveId=="66","new game process takes priority over previously running game");
   Expect(!launch.ObserveProcesses(new[]{"55","66"},"55",launch.Revision,5000)&&launch.ActiveId=="66","foreground switch alone does not replace latest process launch");
   Expect(GameLaunchState.Normalize("0")==""&&GameLaunchState.Normalize("228980")==""&&GameLaunchState.Normalize("4294967296")==""&&GameLaunchState.Normalize("00042")=="42","launch identifiers reject invalid and redistributable values");
   var old=Store.Json().Deserialize<Settings>("{\"AutoFollow\":false}");
   GameLaunchState.Migrate(old);
   Expect(old.AutoFollow&&old.LaunchFollowMigrated,"legacy manual pin migrates once to automatic game launch following");
   old.AutoFollow=false;old=Store.Json().Deserialize<Settings>(Store.Json().Serialize(old));GameLaunchState.Migrate(old);
   Expect(!old.AutoFollow,"explicit auto-follow disable persists after migration");
  }
  static void CheckPanelTransparency(){
   var legacy=Store.Json().Deserialize<Settings>("{\"Topmost\":true}");
   Expect(legacy.PanelTransparency==19&&PanelAppearance.Alpha(19)==207,"legacy panel transparency matches prior appearance");
   Expect(PanelAppearance.Alpha(-100)==255&&PanelAppearance.Alpha(150)==0&&PanelAppearance.Alpha(100)==0&&PanelAppearance.Alpha(0)==255&&PanelAppearance.Alpha(40)==153,"panel transparency clamps to solid through fully transparent 100 percent");
   legacy.PanelTransparency=100;
   var saved=Store.Json().Deserialize<Settings>(Store.Json().Serialize(legacy));
   Expect(saved.PanelTransparency==100,"full transparency persists in theme settings");
   Color art=Color.FromArgb(150,135,120),surface=Color.FromArgb(19,29,41);
   Color solid=ArtworkScene.Mix(art,surface,PanelAppearance.Alpha(0)/255f),clear=ArtworkScene.Mix(art,surface,PanelAppearance.Alpha(40)/255f);
   Expect(clear.R>solid.R+40&&clear.G>solid.G+30,"increased transparency reveals real background art");
   Expect(Contrast(PanelAppearance.Muted(40),clear)>=4.5,"muted text brightens against the more transparent panel");
   Expect(PanelAppearance.Muted(100).R>PanelAppearance.Muted(40).R&&PanelAppearance.ShadowAlpha(100)>200&&PanelAppearance.ShadowAlpha(19)==0,"full transparency retains bright foreground labels with protective dark text halo");
   Expect(PanelAppearance.ShowBorder(0)&&PanelAppearance.ShowBorder(79)&&!PanelAppearance.ShowBorder(80)&&!PanelAppearance.ShowBorder(90)&&!PanelAppearance.ShowBorder(100),"panel borders disappear at exactly 80 percent transparency and return below it");
   using(Bitmap borderSample=new Bitmap(96,48))using(var path=new System.Drawing.Drawing2D.GraphicsPath()){
    path.AddRectangle(new RectangleF(10,10,76,28));
    foreach(int value in new[]{79,80,90,100,79}){
     using(Graphics g=Graphics.FromImage(borderSample)){
      g.Clear(art);PanelAppearance.DrawBorder(g,Color.White,path,1f,value);
     }
     bool changed=false;
     for(int y=0;y<borderSample.Height&&!changed;y++)for(int x=0;x<borderSample.Width&&!changed;x++)changed=borderSample.GetPixel(x,y).ToArgb()!=art.ToArgb();
     Expect(changed==(value<80),"panel border native drawing at "+value+"% transparency");
    }
   }
   using(Bitmap sample=new Bitmap(60,30)){
    using(Graphics g=Graphics.FromImage(sample)){
     g.Clear(art);
     using(SolidBrush fill=new SolidBrush(Color.FromArgb(PanelAppearance.Alpha(100),surface)))g.FillRectangle(fill,0,0,60,30);
    }
    Expect(sample.GetPixel(24,15).ToArgb()==art.ToArgb(),"100 percent transparent panel fill leaves the underlying artwork pixel unchanged");
   }
  }
  static void CheckFullscreenWindow(){
   Rectangle edge=new Rectangle(-2560,-120,2560,720),work=new Rectangle(-2560,-120,2560,672);
   Expect(FullscreenWindowPolicy.Bounds(edge,work,true)==edge,"fullscreen uses the complete physical EDGE monitor, not taskbar-reduced work area");
   Rectangle windowed=FullscreenWindowPolicy.Bounds(edge,work,false);
   Expect(work.Contains(windowed)&&windowed.Width==1280&&windowed.Height==420,"windowed mode stays inside the work area on negative-coordinate displays");
   Rectangle taskbar=new Rectangle(-2560,552,2560,48);
   Expect(FullscreenWindowPolicy.TaskbarOverlaps("Shell_SecondaryTrayWnd",true,taskbar,edge)&&!FullscreenWindowPolicy.TaskbarOverlaps("Shell_TrayWnd",true,new Rectangle(0,1040,1920,40),edge),"taskbar overlap is restricted to the chosen display including secondary taskbars");
   Expect(!FullscreenWindowPolicy.TaskbarOverlaps("Shell_SecondaryTrayWnd",false,taskbar,edge)&&!FullscreenWindowPolicy.TaskbarOverlaps("OtherWindow",true,taskbar,edge),"ordinary windows and hidden taskbars never trigger fullscreen repair");
   Expect(FullscreenWindowPolicy.WantsFullscreen(true,true,false,false,false,true)&&!FullscreenWindowPolicy.WantsFullscreen(false,true,false,false,false,true)&&!FullscreenWindowPolicy.WantsFullscreen(true,true,true,false,false,true)&&!FullscreenWindowPolicy.WantsFullscreen(true,true,false,true,false,true)&&!FullscreenWindowPolicy.WantsFullscreen(true,true,false,false,true,true)&&!FullscreenWindowPolicy.WantsFullscreen(true,true,false,false,false,false),"fullscreen marking is released on windowed mode, minimize, iCUE handoff, exit or missing display");
   Expect(FullscreenWindowPolicy.CanRaise(true,true,false,true,true,false,false,false),"taskbar repair can run without activation while the game is foreground on another monitor");
   Expect(FullscreenWindowPolicy.CanRaise(true,true,false,true,true,true,true,false),"taskbar repair can run with AeroGuide itself foreground");
   Expect(!FullscreenWindowPolicy.CanRaise(true,false,false,true,true,true,true,false)&&!FullscreenWindowPolicy.CanRaise(true,true,true,true,true,true,true,false)&&!FullscreenWindowPolicy.CanRaise(true,true,false,false,true,true,true,false)&&!FullscreenWindowPolicy.CanRaise(true,true,false,true,true,false,true,false)&&!FullscreenWindowPolicy.CanRaise(true,true,false,true,true,true,true,true)&&!FullscreenWindowPolicy.CanRaise(true,true,false,true,false,false,false,false),"repair respects topmost opt-out, dialogs, no overlap, other foreground apps, Start/Search and unknown foreground");
   Expect(FullscreenWindowPolicy.CanRaise(true,true,false,true,true,false,false,true),"Start/Search on another display does not suspend EDGE repair");
   Expect(!FullscreenWindowPolicy.Occludes("Shell_SecondaryTrayWnd",true,new Rectangle(-2560,599,2560,1),edge)&&FullscreenWindowPolicy.Occludes("Shell_SecondaryTrayWnd",true,taskbar,edge),"guard ignores the auto-hide activation strip but repairs an actually occluding taskbar");
   var registration=new FullscreenRegistration();IntPtr hwnd=new IntPtr(123);
   Expect(registration.Due(hwnd,edge,0),"new fullscreen window needs one shell registration");
   registration.Record(hwnd,edge,0,true);
   Expect(!registration.Due(hwnd,edge,.2)&&!registration.Due(hwnd,edge,60),"successful registration is not repeated because focus or taskbar z-order changed");
   var moved=new Rectangle(-2560,0,2560,720);
   Expect(registration.Due(hwnd,moved,3),"a changed monitor rectangle warrants fresh registration");
   registration.Record(hwnd,moved,3,false);
   Expect(!registration.Due(hwnd,moved,3.1)&&registration.Due(hwnd,moved,5.1),"failed registration retries at a bounded cadence");
   registration.Reset();Expect(registration.Marked==IntPtr.Zero&&registration.Due(hwnd,edge,5.2),"Explorer recreation or fullscreen exit clears registration for the next valid window");
   Expect(FullscreenShell.GuardInterval<=150&&FullscreenShell.ForegroundEvent==3&&FullscreenShell.ShowEvent==0x8002&&FullscreenShell.ReorderEvent==0x8004&&FullscreenShell.LocationEvent==0x800B,"window state notifications have a subsecond fallback without input hooks");
   Expect((FullscreenWindowPolicy.RaiseFlags&FullscreenWindowPolicy.NoActivate)!=0&&(FullscreenWindowPolicy.RaiseFlags&FullscreenWindowPolicy.NoSize)!=0&&(FullscreenWindowPolicy.RaiseFlags&FullscreenWindowPolicy.NoMove)!=0&&System.Runtime.InteropServices.Marshal.SizeOf(typeof(FullscreenShell.NativeRect))==16,"native z-order repair explicitly avoids activation and bounds changes");
  }
  static void CheckSmoothMotion(){
   Expect(MotionTiming.Smooth(-1)==0&&MotionTiming.Smooth(0)==0&&MotionTiming.Smooth(.5)==.5f&&MotionTiming.Smooth(1)==1&&MotionTiming.Smooth(2)==1,"animation easing stays bounded with smooth endpoints");
   Expect(MotionTiming.Smooth(.01)<.00002&&1-MotionTiming.Smooth(.99)<.00002,"easing begins and ends without an abrupt velocity change");
   double a=0,av=0,b=0,bv=0,c=0,cv=0;
   for(int i=0;i<20;i++)MotionTiming.Settle(ref a,ref av,3,.016);
   for(int i=0;i<10;i++)MotionTiming.Settle(ref b,ref bv,3,.032);
   for(int i=0;i<8;i++){MotionTiming.Settle(ref c,ref cv,3,.013);MotionTiming.Settle(ref c,ref cv,3,.027);}
   Expect(Math.Abs(a-b)<.000001&&Math.Abs(a-c)<.000001&&Math.Abs(av-bv)<.000001&&Math.Abs(av-cv)<.000001,"carousel pose and velocity agree across 60 Hz, 30 Hz and irregular frame pacing");
   double p=0,v=10;bool monotone=true;
   for(int i=0;i<100;i++){double old=p;MotionTiming.Settle(ref p,ref v,2,.016);if(p<old||p>2)monotone=false;}
   Expect(monotone&&p==2&&v==0,"flung carousel settles exactly without overshoot or endless subpixel jitter");
   p=0;v=0;MotionTiming.Settle(ref p,ref v,2,.08);double before=p;
   MotionTiming.Settle(ref p,ref v,-2,.016);
   Expect(Math.Abs(p-before)<.3,"reversing carousel direction preserves continuous position");
   Expect(MotionTiming.Delta(10)==.12&&MotionTiming.Delta(-1)==0,"long UI stalls and invalid negative frame deltas are bounded");
   Expect(MotionTiming.Focus(0)==1&&MotionTiming.Focus(.72)==0&&Math.Abs(MotionTiming.Focus(-.4)-MotionTiming.Focus(.4))<.00001,"highlight and shimmer blend continuously on both sides of the wheel");
   Expect(MotionTiming.Envelope(0,2.8,.22,.24)==0&&MotionTiming.Envelope(1,2.8,.22,.24)==1&&MotionTiming.Envelope(2.8,2.8,.22,.24)==0,"startup and celebration fades share clean endpoints");
   Expect(MotionTiming.Opacity(Color.FromArgb(120,Color.White),.5f).A==60,"faded text and lighting preserve their original alpha");
   Expect(MotionTiming.FrameInterval(16,5)==16&&MotionTiming.FrameInterval(16,14)==32&&MotionTiming.FrameInterval(32,28)==48&&MotionTiming.FrameInterval(48,17)==32&&MotionTiming.FrameInterval(32,7)==16,"adaptive scheduler recovers to faster frames when painting becomes cheap");
   Expect(MotionTiming.FrameInterval(32,11)==32&&MotionTiming.FrameInterval(16,11)==16,"frame budget hysteresis prevents rate oscillation");
   var track=new AnimationTrack();Expect(!track.Enabled,"logical animation track starts idle");track.Start();Expect(track.Enabled,"logical animation track starts without a separate timer");track.Stop();Expect(!track.Enabled,"logical animation track stops independently");
  }
  static void CheckButtonFeedback(){
   var feedback=new ButtonFeedback();
   Expect(!feedback.Running&&feedback.Progress("nav:Library",0)==1,"unpressed buttons are at their exact resting pose");
   feedback.Press("nav:Library",5);
   Expect(feedback.Running&&feedback.Progress("nav:Library",5)==0&&feedback.Progress("nav:Overview",5)==1,"only the activated button starts feedback");
   float mid=feedback.Progress("nav:Library",5.05);
   RectangleF button=new RectangleF(10,10,102,32);
   var pose=ButtonArt.Pose(button,mid);
   Expect(button.Contains(pose)&&pose.Width<button.Width&&pose.Height<button.Height&&ButtonArt.Pose(button,1)==button,"press animation compresses inside the unchanged touch target and returns to rest");
   feedback.Press("nav:Overview",5.1);
   Expect(feedback.Advance(5.24)&&feedback.Running&&feedback.Progress("nav:Library",5.24)==1,"overlapping rapid clicks finish independently");
   Expect(feedback.Advance(5.4)&&!feedback.Running&&!feedback.Advance(5.5),"final frame restores the art and leaves no idle animation work");
   var rail=new NavigationRail();var a=new RectangleF(181,46,66,2);var b=new RectangleF(263,46,53,2);
   rail.Select(a,0);rail.Select(b,1);var crossing=rail.Position(1.105);
   Expect(crossing.X>a.X&&crossing.X<b.X&&crossing.Width<b.Width+13&&crossing.Width>b.Width,"selection rail eases both position and width");
   rail.Select(a,1.105);
   Expect(rail.Position(1.105)==crossing&&rail.Position(1.4)==a,"rapid tab reversal retargets continuously and lands exactly");
   var clock=new ButtonPresentationClock();
   clock.Start();clock.Present(10);Expect(clock.Now==0,"first destination paint begins at the start rather than skipping animation time");
   clock.Present(10.35);Expect(Math.Abs(clock.Now-.024)<.000001,"a slow tab layout cannot skip the press or rail animation");
   clock.Present(10.366);Expect(Math.Abs(clock.Now-.040)<.000001,"normal 16 ms presents preserve their actual cadence");
   clock.Start();clock.Present(50);Expect(Math.Abs(clock.Now-.040)<.000001,"return from idle does not jump the animation clock");
   var repeat=new ButtonFeedback();repeat.Press("nav:Library",0);
   float samePose=repeat.Progress("nav:Library",.1);repeat.Press("nav:Library",.1);
   Expect(repeat.Progress("nav:Library",.1)==samePose,"repeated presses never snap the same button back to its resting pose");
   repeat.Restart("rail",.1);repeat.Advance(.24);
   Expect(repeat.Running&&repeat.Progress("rail",.24)<1,"rail lifetime survives a rapid return to a button already releasing");
   var blendRail=new NavigationRail();blendRail.Select(a,0);blendRail.Select(b,1);
   float oldHighlight=blendRail.Highlight(a,1.105),newHighlight=blendRail.Highlight(b,1.105);
   Expect(oldHighlight>.49&&oldHighlight<.51&&newHighlight>.49&&newHighlight<.51,"selected button faces crossfade instead of snapping");
   blendRail.Select(a,1.105);
   Expect(blendRail.Highlight(a,1.105)==oldHighlight&&blendRail.Highlight(b,1.105)==newHighlight&&blendRail.Highlight(a,1.4)==1&&blendRail.Highlight(b,1.4)==0,"rapid tab reversal preserves visible face colors and settles to the selected tab");
   Color surface=Color.FromArgb(24,30,42),edge=Color.FromArgb(45,58,75),accent=Color.FromArgb(100,228,235);
   using(var rest=new Bitmap(140,60))using(var pressed=new Bitmap(140,60))using(var selected=new Bitmap(140,60)){
    using(Graphics g=Graphics.FromImage(rest)){g.Clear(Color.Black);g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;ButtonArt.Paint(g,button,surface,edge,accent,false,1);}
    using(Graphics g=Graphics.FromImage(pressed)){g.Clear(Color.Black);g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;ButtonArt.Paint(g,button,surface,edge,accent,false,.35f);}
    using(Graphics g=Graphics.FromImage(selected)){g.Clear(Color.Black);g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;ButtonArt.Paint(g,button,surface,edge,accent,true,1);}
    int diff=0,active=0;bool bounded=true;
    for(int y=0;y<60;y++)for(int x=0;x<140;x++){
     Color r=rest.GetPixel(x,y),p=pressed.GetPixel(x,y),q=selected.GetPixel(x,y);
     if(r.ToArgb()!=p.ToArgb())diff++;
     if(r.ToArgb()!=q.ToArgb())active++;
     if(!button.Contains(x,y)&&(r.ToArgb()!=Color.Black.ToArgb()||p.ToArgb()!=Color.Black.ToArgb()||q.ToArgb()!=Color.Black.ToArgb()))bounded=false;
    }
    Expect(diff>150,"native pressed sheen and compression are visible ("+diff+" changed pixels)");
    Expect(active>150,"native selected bevel uses a distinct accent ("+active+" changed pixels)");
    Expect(bounded,"native beveled button artwork stays inside the original touch rectangle");
   }
   bool contrast=true;
   foreach(string mode in MotionTheme.Modes)for(int i=0;i<36;i++){
    Color tint=MotionTheme.Accent(mode,i/36.0),baseColor=MotionTheme.Button(mode);
    if(Contrast(Color.White,ButtonArt.Top(baseColor,tint,false))<4.5||Contrast(tint,ButtonArt.Top(baseColor,tint,true))<4.5)contrast=false;
   }
   Expect(contrast,"beveled buttons preserve readable text through both animated theme cycles");
  }
  static void CheckMotionThemes(){
   var old=Store.Json().Deserialize<Settings>("{}");
   Expect(old.AnimatedTheme==MotionTheme.Off&&old.ThemeMotionEnabled&&old.ThemeColor==ThemePalette.DefaultHex,"legacy theme profiles stay static until an animated theme is selected");
   old.AnimatedTheme=MotionTheme.NeonViolet;old.ThemeMotionEnabled=false;old.PanelTransparency=90;old.ThemeColor="#49253A";
   Settings saved=Store.Json().Deserialize<Settings>(Store.Json().Serialize(old));
   Expect(saved.AnimatedTheme==MotionTheme.NeonViolet&&!saved.ThemeMotionEnabled&&saved.PanelTransparency==90&&saved.ThemeColor=="#49253A","animated theme, pause, transparency and static fallback persist independently");
   Expect(MotionTheme.Normalize(null)==MotionTheme.Off&&MotionTheme.Normalize("untrusted")==MotionTheme.Off&&!MotionTheme.Active(MotionTheme.Off),"invalid theme values safely restore static mode");
   Expect(MotionTheme.Phase(18)==0&&Math.Abs(MotionTheme.Phase(9)-.5)<.0001&&MotionTheme.Accent(MotionTheme.Prismatic,0)==MotionTheme.Accent(MotionTheme.Prismatic,1),"smooth animated color cycle repeats at its exact loop point");
   bool contrast=true;
   foreach(string mode in MotionTheme.Modes)for(int i=0;i<36;i++){
    Color accent=MotionTheme.Accent(mode,i/36.0),surface=MotionTheme.Surface(mode);
    if(Contrast(accent,surface)<4.5||Contrast(Color.White,ArtworkScene.Mix(surface,accent,.19f))<4.5)contrast=false;
   }
   Expect(contrast,"animated accent and neon panel colors retain text contrast throughout both color cycles");
   Expect(MotionTheme.Background(MotionTheme.NeonViolet).R<8&&MotionTheme.Background(MotionTheme.NeonViolet).G<8&&MotionTheme.Accent(MotionTheme.NeonViolet,.2).B>MotionTheme.Accent(MotionTheme.NeonViolet,.2).G,"Neon Violet uses a near-black base and violet highlights");
   RectangleF canvas=new RectangleF(0,0,640,180);
   Color gameArt=Color.FromArgb(85,105,125);
   foreach(string mode in MotionTheme.Modes){
    using(Bitmap first=new Bitmap(640,180))using(Bitmap second=new Bitmap(640,180))using(Bitmap partial=new Bitmap(640,180)){
     using(Graphics g=Graphics.FromImage(first)){g.Clear(gameArt);MotionTheme.PaintAmbient(g,canvas,mode,.02);}
     using(Graphics g=Graphics.FromImage(second)){g.Clear(gameArt);MotionTheme.PaintAmbient(g,canvas,mode,.53);}
     using(Graphics g=Graphics.FromImage(partial)){g.Clear(gameArt);g.SetClip(new RectangleF(200,40,200,90));MotionTheme.PaintAmbient(g,canvas,mode,.02);}
     int changed=0,diff=0;bool same=true;
     for(int y=16;y<180;y+=11)for(int x=16;x<640;x+=11){
      Color a=first.GetPixel(x,y),b=second.GetPixel(x,y);
      if(a.ToArgb()!=gameArt.ToArgb())changed++;if(a.ToArgb()!=b.ToArgb())diff++;
      if(x>=200&&x<400&&y>=40&&y<130&&a.ToArgb()!=partial.GetPixel(x,y).ToArgb())same=false;
     }
     Expect(changed>40&&diff>40,MotionTheme.Name(mode)+" native ambient light visibly animates over the real-art backdrop");
     Expect(same,MotionTheme.Name(mode)+" partial repaints use the same fixed phase and global artwork coordinates");
    }
    using(Bitmap preview=new Bitmap(640,180))using(var path=new System.Drawing.Drawing2D.GraphicsPath()){
     path.AddRectangle(canvas);
     using(Graphics g=Graphics.FromImage(preview)){g.Clear(gameArt);MotionTheme.PaintPanel(g,path,canvas,mode,.2,100);}
     Expect(preview.GetPixel(320,90).ToArgb()==gameArt.ToArgb(),MotionTheme.Name(mode)+" honors fully transparent panel fill");
     using(Graphics g=Graphics.FromImage(preview)){MotionTheme.PaintPanel(g,path,canvas,mode,.2,0);}
     Color opaque=preview.GetPixel(320,90);
     Expect(opaque.ToArgb()!=gameArt.ToArgb()&&Contrast(Color.White,opaque)>4.5,MotionTheme.Name(mode)+" opaque animated panel gradient remains legible");
    }
   }
   using(Bitmap unchanged=new Bitmap(60,30)){
    using(Graphics g=Graphics.FromImage(unchanged)){g.Clear(gameArt);MotionTheme.PaintAmbient(g,new RectangleF(0,0,60,30),MotionTheme.Off,.5);}
    Expect(unchanged.GetPixel(25,15).ToArgb()==gameArt.ToArgb(),"static themes do not draw an animated overlay");
   }
  }
  static void CheckThemes(){
   var legacy=Store.Json().Deserialize<Settings>("{\"Topmost\":true}");
   Expect(legacy.ThemeColor==ThemePalette.DefaultHex&&legacy.ControllerEnabled,"older profiles preserve Midnight and enable foreground-only controller navigation by default");
   Expect(ThemePalette.Normalize("#a1b2c3")=="#A1B2C3"&&ThemePalette.Normalize("red")==ThemePalette.DefaultHex&&ThemePalette.Normalize(null)==ThemePalette.DefaultHex,"theme color validates and normalizes persisted RGB");
   legacy.ThemeColor="#E62A89";legacy.ControllerEnabled=false;
   var saved=Store.Json().Deserialize<Settings>(Store.Json().Serialize(legacy));
   Expect(saved.ThemeColor=="#E62A89"&&!saved.ControllerEnabled,"theme and controller preferences round-trip through existing settings");
   Expect(ThemePalette.Hex(ThemePalette.Fade(ThemePalette.DefaultHex))==ThemePalette.DefaultHex,"default fade preserves existing appearance");
   Color muted=ColorTranslator.FromHtml("#9BAFBE"),white=ColorTranslator.FromHtml("#F1F7FA");
   bool readable=true;
   foreach(string hex in ThemePalette.Colors.Concat(new[]{"#FFFFFF","#FFFF00","#00FF00","#FF00FF","#FF0000","#00FFFF","#000000"})){
    Color tone=ThemePalette.Fade(hex);if(Contrast(muted,tone)<4.5||Contrast(white,tone)<4.5)readable=false;
   }
   Expect(readable,"all presets and bright custom theme fade tones keep at least 4.5:1 text contrast");
   Color chosen=ThemePalette.Choice("#FE1070"),adjusted=ThemePalette.Adjust(chosen,0,16);
   Expect(adjusted.R==255&&adjusted.G==16&&adjusted.B==112&&ThemePalette.Adjust(chosen,1,-32).G==0,"controller-accessible RGB adjustments clamp channels and preserve other colors");
   Color fade=ThemePalette.Fade("#491B26"),accent=Color.Cyan;
   using(Bitmap art=new Bitmap(256,72)){
    using(Graphics g=Graphics.FromImage(art))g.Clear(Color.White);
    using(Bitmap scene=ArtworkScene.Render(art,null,fade,accent,true)){
     Color left=scene.GetPixel(20,300),right=scene.GetPixel(2550,300);
     int distance=Math.Abs(right.R-fade.R)+Math.Abs(right.G-fade.G)+Math.Abs(right.B-fade.B);
     Expect(distance<24&&left.G>right.G+12,"custom background transitions from visible game art into the chosen fade tone");
    }
   }
  }
  static void CheckController(){
   Expect(System.Runtime.InteropServices.Marshal.SizeOf(typeof(PadNavigation.Gamepad))==12&&System.Runtime.InteropServices.Marshal.SizeOf(typeof(PadNavigation.State))==16,"native XInput GAMEPAD and STATE ABI sizes");
   var pad=new PadNavigation.Gamepad();
   Expect(PadNavigation.Command(pad)==PadCommand.None,"neutral controller produces no action");
   pad.LeftX=15000;Expect(PadNavigation.Command(pad)==PadCommand.None,"thumbstick deadzone prevents drift");
   pad.LeftX=28000;pad.LeftY=5000;Expect(PadNavigation.Command(pad)==PadCommand.Right,"dominant thumbstick axis moves focus");
   pad.Buttons=0x0001;Expect(PadNavigation.Command(pad)==PadCommand.Up,"D-pad takes precedence over analog direction");
   var buttons=new Dictionary<ushort,PadCommand>{{0x0001,PadCommand.Up},{0x0002,PadCommand.Down},{0x0004,PadCommand.Left},{0x0008,PadCommand.Right},{0x1000,PadCommand.Select},{0x2000,PadCommand.Back},{0x4000,PadCommand.WebBack},{0x8000,PadCommand.Browser},{0x0100,PadCommand.PreviousTab},{0x0200,PadCommand.NextTab}};
   Expect(buttons.All(pair=>PadNavigation.Command(new PadNavigation.Gamepad(){Buttons=pair.Key})==pair.Value),"all supported XInput face, bumper and D-pad buttons map correctly");
   Expect(PadNavigation.Command(new PadNavigation.Gamepad(){LeftTrigger=149})==PadCommand.None&&PadNavigation.Command(new PadNavigation.Gamepad(){LeftTrigger=150})==PadCommand.PreviousCase&&PadNavigation.Command(new PadNavigation.Gamepad(){RightTrigger=255})==PadCommand.NextCase,"triggers use threshold and map to case rotation or browser scrolling");
   var repeat=new PadRepeater();
   Expect(repeat.Update(PadCommand.Select,0)==PadCommand.None&&repeat.Update(PadCommand.Select,900)==PadCommand.None,"held button cannot activate upon regaining focus");
   repeat.Update(PadCommand.None,1000);
   Expect(repeat.Update(PadCommand.Select,1010)==PadCommand.Select&&repeat.Update(PadCommand.Select,2000)==PadCommand.None,"A activates only once per press");
   repeat.Update(PadCommand.None,2010);
   Expect(repeat.Update(PadCommand.Right,2020)==PadCommand.Right&&repeat.Update(PadCommand.Right,2300)==PadCommand.None&&repeat.Update(PadCommand.Right,2390)==PadCommand.Right&&repeat.Update(PadCommand.Right,2400)==PadCommand.None&&repeat.Update(PadCommand.Right,2520)==PadCommand.Right,"direction repeats with initial delay and controlled interval");
   repeat.Reset();
   Expect(repeat.Update(PadCommand.Right,3000)==PadCommand.None,"controller reset re-arms only after neutral input");
   var origin=new RectangleF(10,10,60,30);var right=new RectangleF(100,10,60,30);var down=new RectangleF(10,90,60,30);var diagonal=new RectangleF(80,80,60,30);
   var targets=new[]{origin,right,down,diagonal};
   Expect(PadNavigation.Direction(targets,origin,PadCommand.Right)==right&&PadNavigation.Direction(targets,origin,PadCommand.Down)==down&&PadNavigation.Direction(targets,origin,PadCommand.Left)==null,"spatial focus selects adjacent row or column with no unexpected wrap");
   Expect(PadNavigation.OwnsInput(true,true,false,false)&&!PadNavigation.OwnsInput(true,false,false,false)&&!PadNavigation.OwnsInput(true,true,true,false)&&!PadNavigation.OwnsInput(true,true,false,true)&&!PadNavigation.OwnsInput(false,true,false,false),"input is blocked outside active app, during modal dialogs, during handoff and when disabled");
  }
  static bool NearPoint(PointF a,PointF b){return Math.Abs(a.X-b.X)<0.01&&Math.Abs(a.Y-b.Y)<0.01;}
  static void CheckPhysicalCases(){
   var motion=new CaseOpenMotion();
   Expect(motion.Amount==0&&motion.Id=="","case animation starts with all cases closed");
   motion.Advance("first",0.025);
   Expect(motion.For("first")>0&&motion.For("first")<1&&motion.For("other")==0,"only highlighted case opens incrementally");
   for(int i=0;i<24;i++)motion.Advance("first",0.025);
   Expect(motion.For("first")==1&&motion.For("other")==0,"settled case reaches full partial-open state");
   motion.Advance("second",0.025);
   Expect(motion.For("first")>0&&motion.For("first")<1&&motion.For("second")==0,"outgoing case retracts before the next lid opens");
   bool exclusive=true;
   for(int i=0;i<40;i++){motion.Advance("second",0.025);if(motion.For("first")>0&&motion.For("second")>0)exclusive=false;}
   Expect(exclusive&&motion.For("first")==0&&motion.For("second")==1,"exactly one open case across focus transitions");
   for(int i=0;i<20;i++)motion.Advance(null,0.025);
   Expect(motion.Amount==0&&motion.Id=="","dragging or hidden wheel returns case to fully closed");
   foreach(bool library in new[]{false,true}){
    var closed=new PhysicalCasePose(0,library,0);var early=new PhysicalCasePose(0,library,0.2f);var open=new PhysicalCasePose(0,library,1);
    var label=library?"Library":"Overview";
    PointF[] closedTray=closed.Tray(),openTray=open.Tray();
    Expect(NearPoint(closed.Lid(0,0),closedTray[0])&&NearPoint(closed.Lid(1,0),closedTray[1])&&NearPoint(closed.Lid(1,1),closedTray[2]),label+" closed lid matches original physical 3D case");
    Expect(NearPoint(open.Lid(0,0),openTray[0])&&NearPoint(open.Lid(0,1),openTray[3])&&open.Lid(1,0).X<openTray[1].X-12,label+" opening cover pivots about its left hinge and reveals tray");
    Expect(early.LidAngle>0&&early.DiscX==0&&open.DiscX>open.Width*0.30f&&open.LidAngle<0.65,label+" disc only slides after the lid has started opening");
    RectangleF tray=PhysicalCasePose.Bounds(openTray),disc=PhysicalCasePose.Bounds(open.Disc(open.DiscRadius,open.DiscX,open.DiscZ));
    RectangleF lid=PhysicalCasePose.Bounds(new[]{open.Lid(0,0),open.Lid(1,0),open.Lid(1,1),open.Lid(0,1)});
    RectangleF total=RectangleF.Union(tray,RectangleF.Union(lid,disc));
    RectangleF shelf=library?LibraryCaseLayout.Touch:new RectangleF(915,97,302,122);
    Expect(disc.Right>tray.Right+open.Width*0.15f&&disc.Left<tray.Right&&disc.Right-tray.Right<open.Width*0.3f,label+" disc protrudes partially, not completely, from the case");
    Expect(shelf.Contains(total),label+" articulated highlighted case fits inside its existing shelf and avoids the review panel");
    // Actual Windows drawing test with a synthetic cover. Draw the tray, the
    // partly ejected foil and printed label, then a lid which occludes the disc.
    RectangleF stage=library?LibraryCaseLayout.Stage:new RectangleF(882,96,368,137);
    using(Bitmap artwork=new Bitmap(60,90))using(Bitmap frame=new Bitmap((int)(stage.Width*2),(int)(stage.Height*2))){
     using(Graphics g=Graphics.FromImage(artwork))g.Clear(Color.FromArgb(230,42,25));
     Color bg=Color.FromArgb(10,17,26);
     using(Graphics g=Graphics.FromImage(frame)){
      g.Clear(bg);g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
      g.ScaleTransform(2,2);g.TranslateTransform(-stage.X,-stage.Y);
      PhysicalCaseArt.DrawTray(g,open,bg,Color.Cyan);
      PhysicalCaseArt.DrawDisc(g,open,artwork,Color.Cyan,1);
      PhysicalCaseArt.DrawLidEdges(g,open,bg,Color.Cyan);
      using(SolidBrush cover=new SolidBrush(Color.FromArgb(28,61,105)))g.FillPolygon(cover,new[]{open.Lid(0,0),open.Lid(1,0),open.Lid(1,1),open.Lid(0,1)});
     }
     PointF sample=open.Project(open.DiscX+open.DiscRadius*0.43f,0,open.DiscZ);
     PointF hub=open.Project(open.DiscX,0,open.DiscZ);
     Color print=frame.GetPixel((int)((sample.X-stage.X)*2),(int)((sample.Y-stage.Y)*2));
     Color bore=frame.GetPixel((int)((hub.X-stage.X)*2),(int)((hub.Y-stage.Y)*2));
     int protruding=0;
     for(int x=(int)Math.Ceiling((tray.Right-stage.X)*2)+2;x<(int)((disc.Right-stage.X)*2);x++)
      for(int y=(int)((disc.Top-stage.Y)*2);y<(int)((disc.Bottom-stage.Y)*2);y++)
       if(frame.GetPixel(x,y).ToArgb()!=bg.ToArgb())protruding++;
     Expect(print.R>print.G+50&&print.R>print.B+50&&bore.R<print.R-35,label+" real optical disc renders game artwork with distinct hub bore");
     Expect(protruding>300,label+" real Windows frame shows disk outside the case bounds");
    }
   }
  }
  static void CheckWheelStability(){
   using(var cache=new WheelArtworkCache(4)){
    var pinned=new HashSet<string>{"focus","left","right"};string evicted;
    Bitmap focus=new Bitmap(200,300),left=new Bitmap(200,300),right=new Bitmap(200,300);
    cache.Offer("focus",focus,pinned,out evicted);cache.Offer("left",left,pinned,out evicted);cache.Offer("right",right,pinned,out evicted);
    cache.Offer("old",new Bitmap(120,180),pinned,out evicted);
    for(int i=0;i<100;i++){
     bool accepted=cache.Offer("offscreen"+i,new Bitmap(120,180),pinned,out evicted);
     if(!accepted||pinned.Contains(evicted)||cache.Count!=4)throw new Exception("Visible cover evicted");
    }
    Expect(Object.ReferenceEquals(cache.Get("focus"),focus)&&Object.ReferenceEquals(cache.Get("left"),left)&&Object.ReferenceEquals(cache.Get("right"),right),"wheel retains visible cover bitmaps across 100 offscreen cache replacements");
    Expect(!cache.Offer("focus",null,pinned,out evicted)&&Object.ReferenceEquals(cache.Get("focus"),focus),"failed artwork refresh leaves original cover available");
    Expect(!cache.Offer("focus",new Bitmap(400,200),pinned,out evicted)&&Object.ReferenceEquals(cache.Get("focus"),focus),"wide fallback cannot replace portrait artwork");
    Expect(!cache.Offer("focus",new Bitmap(100,150),pinned,out evicted)&&!cache.Offer("focus",new Bitmap(200,300),pinned,out evicted)&&Object.ReferenceEquals(cache.Get("focus"),focus),"lower and equal quality artwork cannot cause cover swaps");
    Bitmap upgraded=new Bitmap(300,450);
    Expect(cache.Offer("focus",upgraded,pinned,out evicted)&&Object.ReferenceEquals(cache.Get("focus"),upgraded),"higher resolution cover replaces older cover without a missing frame");
   }
   using(var cache=new WheelArtworkCache(1)){
    string unused;var pinned=new HashSet<string>{"keep"};var cover=new Bitmap(80,120);
    cache.Offer("keep",cover,pinned,out unused);
    Expect(!cache.Offer("other",new Bitmap(80,120),pinned,out unused)&&Object.ReferenceEquals(cache.Get("keep"),cover),"full pinned cache rejects new offscreen covers instead of dropping visible ones");
   }
   using(var shelf=new WheelFrameBuffer()){
    Size size=new Size(128,64);
    Expect(shelf.Render(size,g=>g.Clear(Color.DarkCyan)),"first complete wheel frame rendered");
    Bitmap original=shelf.Frame;
    Expect(!shelf.Render(size,g=>{g.Clear(Color.Red);throw new System.Runtime.InteropServices.ExternalException("simulated interrupted frame");})&&Object.ReferenceEquals(original,shelf.Frame)&&shelf.Frame.GetPixel(50,30).ToArgb()==Color.DarkCyan.ToArgb(),"interrupted repaint retains last completed wheel frame, not partially cleared artwork");
    Expect(shelf.Render(size,g=>g.Clear(Color.Green))&&shelf.Frame.GetPixel(50,30).ToArgb()==Color.Green.ToArgb(),"next successful complete wheel frame replaces last frame");
    bool stable=true;
    for(int i=0;i<24;i++){
     int x=i;
     if(!shelf.Render(size,g=>{g.Clear(Color.DarkCyan);using(var b=new SolidBrush(Color.FromArgb(40,Color.White)))g.FillRectangle(b,x,0,10,64);})||shelf.Frame.GetPixel(100,30).ToArgb()!=Color.DarkCyan.ToArgb())stable=false;
    }
    Expect(stable,"shimmer frames never clear unchanged artwork pixels");
    Expect(shelf.Render(new Size(64,32),g=>g.Clear(Color.Blue))&&shelf.Frame.Size==new Size(64,32),"wheel frame safely resizes for a different shelf");
   }
  }
  static void CheckLibrary(){
   Color bg=ColorTranslator.FromHtml("#0B1017"),muted=ColorTranslator.FromHtml("#9BAFBE"),white=ColorTranslator.FromHtml("#F1F7FA");
   using(Bitmap hero=new Bitmap(320,90))using(Bitmap cover=new Bitmap(60,90))using(Bitmap second=new Bitmap(320,90)){
    using(Graphics g=Graphics.FromImage(hero))g.Clear(Color.White);
    using(Graphics g=Graphics.FromImage(cover))g.Clear(Color.Red);
    using(Graphics g=Graphics.FromImage(second))g.Clear(Color.Cyan);
    Expect(Object.ReferenceEquals(ArtworkScene.SceneImage(hero,cover),hero),"library and main display prefer the same hero artwork");
    using(Bitmap tile=ArtworkScene.RenderLibraryTile(hero,cover,bg))
    using(Bitmap fallback=ArtworkScene.RenderLibraryTile(null,cover,bg))
    using(Bitmap other=ArtworkScene.RenderLibraryTile(second,null,bg)){
     Expect(tile.Width==474&&tile.Height==104,"library tile retains exact existing 237 x 52 design size at EDGE resolution");
     var crop=ArtworkScene.CoverSource(320,90,474,104);
     Expect(Math.Abs(crop.Width/crop.Height-474f/104f)<0.001f,"library hero crop preserves aspect ratio");
     Color sample=tile.GetPixel(440,20),red=fallback.GetPixel(440,20),cyan=other.GetPixel(440,20);
     Expect(sample.G>bg.G+45&&red.R>red.G+35&&cyan.G>cyan.R+35,"library tiles show distinct matching game art and portrait fallback");
     bool readable=true;
     for(int x=18;x<=456;x+=5) {
      for(int y=6;y<=55;y+=3)if(Contrast(white,tile.GetPixel(x,y))<4.5)readable=false;
      for(int y=56;y<=93;y+=3)if(Contrast(muted,tile.GetPixel(x,y))<4.5)readable=false;
     }
     Expect(readable,"library title and status text keep 4.5:1 contrast over bright game art");
    }
    Expect(ArtworkScene.RenderLibraryTile(null,null,bg)==null,"missing art leaves the original tile fallback");
   }
   Expect(SteamStoreNavigation.Allowed(SteamStoreNavigation.Home),"official Steam Store home allowed");
   Expect(SteamStoreNavigation.Allowed("https://store.steampowered.com/app/620/Portal_2/"),"official game Store page allowed");
   Expect(SteamStoreNavigation.Allowed("https://store.steampowered.com/agecheck/app/620/"),"official age-check allowed");
   string search=SteamStoreNavigation.Search("Portal & puzzles");
   Expect(search=="https://store.steampowered.com/search/?term=Portal%20%26%20puzzles"&&SteamStoreNavigation.Allowed(search),"Steam Store search is encoded and scoped");
   Expect(!SteamStoreNavigation.Allowed("http://store.steampowered.com/")&&!SteamStoreNavigation.Allowed("https://store.steampowered.com.example.com/")&&!SteamStoreNavigation.Allowed("https://store.steampowered.com:8443/"),"untrusted Store hosts, non-HTTPS and alternate ports rejected");
   Expect(!SteamStoreNavigation.Allowed("https://login.steampowered.com/")&&!SteamStoreNavigation.Allowed("https://store.steampowered.com/login/")&&!SteamStoreNavigation.Allowed("https://store.steampowered.com/%63heckout/")&&!SteamStoreNavigation.Allowed("https://store.steampowered.com/cart/"),"account and checkout navigation stays in regular browser");
   Expect(!SteamStoreNavigation.Allowed("steam://store/620")&&!SteamStoreNavigation.Allowed("file:///C:/Users/test")&&!SteamStoreNavigation.Allowed("https://user@store.steampowered.com/"),"external protocols and userinfo blocked in Store");
  }
  static Dictionary<string,object> CatalogJson(string json){return Store.Json().Deserialize<Dictionary<string,object>>(json);}
  static void CheckOwnedCatalog(){
   string key=new string('a',32),steamId="76561198000000001";
   var endpoint=new Uri(SteamLibraryCatalog.OwnedRequest(key,steamId));
   Expect(endpoint.Scheme=="https"&&endpoint.Host=="api.steampowered.com"&&endpoint.AbsolutePath=="/IPlayerService/GetOwnedGames/v1/","owned-library request stays on the official Steam API");
   string payload=Uri.UnescapeDataString(endpoint.Query.Split('&').Single(part=>part.StartsWith("input_json=")).Substring("input_json=".Length));
   var input=CatalogJson(payload);
   Expect(Convert.ToString(input["steamid"],System.Globalization.CultureInfo.InvariantCulture)==steamId&&Convert.ToBoolean(input["include_appinfo"])&&Convert.ToBoolean(input["include_played_free_games"])&&!input.ContainsKey("appids_filter"),"owned games request includes names, played free games and the entire account");
   string json="{\"response\":{\"game_count\":5,\"games\":[{\"appid\":620,\"name\":\"Portal 2\"},{\"appid\":730,\"name\":\"Counter-Strike 2\"},{\"appid\":400,\"name\":\"Portal\"},{\"appid\":999999},{\"appid\":228980,\"name\":\"Steamworks Common Redistributables\"}]}}";
   var owned=SteamLibraryCatalog.ParseOwned(CatalogJson(json));
   Expect(owned.Count==4&&owned.All(g=>g.Owned&&!g.Installed)&&owned.Single(g=>g.Id=="999999").Name=="Steam app 999999","parse named, free, delisted or unnamed titles without claiming installation");
   var installed=new[]{new Game("620","Portal 2 local",@"C:\Steam\Portal 2"),new Game("570","Dota 2",@"D:\Steam\Dota 2"),new Game("228980","Redistributables",@"C:\Steam\redist")};
   var saved=new[]{new Game("620","Old Portal",""),new Game("730","Old Counter Strike",""),new Game("manual-1","My local profile","")};
   var onlyInstalled=SteamLibraryCatalog.Build(installed,owned,saved,false,"");
   Expect(onlyInstalled.Count==2&&onlyInstalled.All(g=>g.Installed),"Installed scope and Overview remain local installations only");
   var all=SteamLibraryCatalog.Build(installed,owned,saved,true,"");
   Expect(all.Count==6&&all.Select(g=>g.Id).Distinct().Count()==6,"All Games merges account, local installations and saved profiles without duplicates");
   var portal=all.Single(g=>g.Id=="620");var notInstalled=all.Single(g=>g.Id=="730");var local=all.Single(g=>g.Id=="570");var manual=all.Single(g=>g.Id=="manual-1");
   Expect(portal.Owned&&portal.Installed&&portal.Name=="Portal 2 local"&&local.Installed&&!local.Owned,"actual manifest installation wins, local-only games are not falsely marked owned");
   Expect(notInstalled.Owned&&!notInstalled.Installed&&notInstalled.Name=="Counter-Strike 2"&&!manual.Owned&&!manual.Installed,"uninstalled account title and saved profile stay distinct");
   Expect(SteamLibraryCatalog.GameStatus(portal,"620")=="Running"&&SteamLibraryCatalog.GameStatus(local,"")=="Installed"&&SteamLibraryCatalog.GameStatus(notInstalled,"730")=="Not installed"&&SteamLibraryCatalog.GameStatus(manual,"")=="Saved profile","installed, running, uninstalled and saved status labels");
   Expect(SteamLibraryCatalog.Build(installed,owned,saved,true,"PORTAL").Count==2&&SteamLibraryCatalog.Build(installed,owned,saved,true,"730").Single().Id=="730"&&SteamLibraryCatalog.Build(installed,owned,saved,false,"730").Count==0,"name and app ID search are consistent across account scope and view");
   Expect(SteamLibraryCatalog.ParseOwned(CatalogJson("{\"response\":{\"game_count\":0}}")).Count==0,"explicitly empty account is accepted");
   foreach(string invalid in new[]{"{\"response\":{}}","{}","{\"response\":{\"game_count\":1}}","{\"response\":{\"game_count\":1,\"games\":[]}}" }){
    bool rejected=false;try{SteamLibraryCatalog.ParseOwned(CatalogJson(invalid));}catch(InvalidDataException){rejected=true;}
    Expect(rejected,"private or incomplete Steam response cannot masquerade as a successfully empty library");
   }
   var large=Enumerable.Range(1,6000).Select(i=>new Game((100000+i).ToString(),"Game "+i.ToString("D4"),"",true));
   Expect(SteamLibraryCatalog.Build(installed,large,null,true,"").Count==6002,"large owned-game collection is not truncated");
  }
  sealed class FakeSpotifySession:ISpotifyMediaSession {
   public string Source{get;set;}
   public SpotifyPlayback State;
   public int Reads;
   public List<SpotifyAction> Commands=new List<SpotifyAction>();
   public SpotifyPlayback ReadPlayback(){Reads++;return State;}
   public Task<SpotifyTrack> ReadTrack(CancellationToken token){return Task.FromResult(new SpotifyTrack("Test track","Test artist"));}
   public Task<bool> Send(SpotifyAction action,CancellationToken token){
    Commands.Add(action);
    bool playing=action==SpotifyAction.Play||(action==SpotifyAction.Toggle?!State.Playing:action!=SpotifyAction.Pause&&State.Playing);
    State=new SpotifyPlayback(playing,State.Previous,State.Toggle,State.Play,State.Pause,State.Next);
    return Task.FromResult(true);
   }
  }
  sealed class FakeSpotifyProvider:ISpotifyMediaProvider {
   public IList<ISpotifyMediaSession> Items=new List<ISpotifyMediaSession>();
   public Task<IList<ISpotifyMediaSession>> Sessions(CancellationToken token){token.ThrowIfCancellationRequested();return Task.FromResult(Items);}
   public void Reset(){}
  }
  static void CheckSpotifyWidget(){
   Expect(SpotifyIdentity.Matches("Spotify.exe")&&SpotifyIdentity.Matches("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!SpotifyMusic")&&SpotifyIdentity.Matches(@"C:\Users\Demo\AppData\Roaming\Spotify\Spotify.exe"),"Spotify desktop and Store session identities recognized");
   Expect(!SpotifyIdentity.Matches("chrome.exe")&&!SpotifyIdentity.Matches("msedge.exe")&&!SpotifyIdentity.Matches("SpotifyClone.exe")&&!SpotifyIdentity.Matches("SpotifyAB.SpotifyMusic_fake!SpotifyMusic"),"Spotify widget excludes browsers and unrelated applications");
   var provider=new FakeSpotifyProvider();
   var service=new SpotifyMediaService(provider);
   var browser=new FakeSpotifySession{Source="chrome.exe",State=new SpotifyPlayback(true,true,true,true,true,true)};
   var desktop=new FakeSpotifySession{Source="Spotify.exe",State=new SpotifyPlayback(false,true,false,true,true,false)};
   var store=new FakeSpotifySession{Source="SpotifyAB.SpotifyMusic_zpdnekdrzrea0!SpotifyMusic",State=new SpotifyPlayback(true,true,true,true,true,true)};
   provider.Items.Add(browser);provider.Items.Add(desktop);provider.Items.Add(store);
   var snapshot=service.Refresh(null,CancellationToken.None).GetAwaiter().GetResult();
   Expect(snapshot.Available&&snapshot.Title=="Test track"&&snapshot.Artist=="Test artist"&&snapshot.Playback.Playing,"Spotify widget reads now-playing metadata and state from the playing Spotify session");
   foreach(var command in new[]{SpotifyCommand.Previous,SpotifyCommand.Next,SpotifyCommand.PlayPause})snapshot=service.Refresh(command,CancellationToken.None).GetAwaiter().GetResult();
   Expect(store.Commands.SequenceEqual(new[]{SpotifyAction.Previous,SpotifyAction.Next,SpotifyAction.Toggle})&&desktop.Commands.Count==0&&browser.Commands.Count==0&&browser.Reads==0&&!snapshot.Playback.Playing,"Spotify transport buttons exclusively address Spotify, including YouTube playing in a browser");
   provider.Items.Remove(store);
   snapshot=service.Refresh(SpotifyCommand.PlayPause,CancellationToken.None).GetAwaiter().GetResult();
   Expect(snapshot.Playback.Playing&&desktop.Commands.SequenceEqual(new[]{SpotifyAction.Play})&&!snapshot.Can(SpotifyCommand.Next),"Spotify explicit play fallback and disabled next control");
   snapshot=service.Refresh(SpotifyCommand.PlayPause,CancellationToken.None).GetAwaiter().GetResult();
   Expect(!snapshot.Playback.Playing&&desktop.Commands.Last()==SpotifyAction.Pause,"Spotify explicit pause fallback");
   service.Refresh(SpotifyCommand.Next,CancellationToken.None).GetAwaiter().GetResult();
   Expect(desktop.Commands.Count==2,"Spotify disabled command is never dispatched");
   provider.Items.Remove(desktop);
   snapshot=service.Refresh(SpotifyCommand.PlayPause,CancellationToken.None).GetAwaiter().GetResult();
   Expect(!snapshot.Available&&!snapshot.Can(SpotifyCommand.PlayPause)&&browser.Commands.Count==0,"Spotify closing never reroutes playback to another app");
   foreach(bool classic in new[]{true,false}){
    var frame=SpotifyFooterLayout.Frame(classic);var clock=SpotifyFooterLayout.Clock(classic);var info=SpotifyFooterLayout.Info(classic);
    var prev=SpotifyFooterLayout.Control(classic,SpotifyCommand.Previous);var toggle=SpotifyFooterLayout.Control(classic,SpotifyCommand.PlayPause);var next=SpotifyFooterLayout.Control(classic,SpotifyCommand.Next);
    Expect(frame.Contains(info)&&frame.Contains(prev)&&frame.Contains(toggle)&&frame.Contains(next)&&!prev.IntersectsWith(toggle)&&!toggle.IntersectsWith(next)&&frame.Right<clock.Left&&clock.Right<=1280&&frame.Bottom<=360,"Spotify footer fits beside the clock without overlapping on "+(classic?"top":"compact") + " navigation");
    using(var img=new Bitmap(1280,360))using(var g=Graphics.FromImage(img))foreach(var cmd in new[]{SpotifyCommand.Previous,SpotifyCommand.PlayPause,SpotifyCommand.Next})SpotifyGlyph.Draw(g,SpotifyFooterLayout.Control(classic,cmd),cmd,true,Color.White);
   }
   // Non-invasive probe of the inbox API; CI normally has no desktop Spotify session.
   using(var deadline=new CancellationTokenSource(2000)){
    var probe=Task.Run(()=>new SpotifyMediaService(new WindowsSpotifyProvider()).Refresh(null,deadline.Token));
    Expect(probe.Wait(4000),"Windows media-session read-only probe completes within its deadline");
    Console.WriteLine("Spotify Windows media-session probe: "+(probe.Result.Available?"Spotify present":probe.Result.Notice));
   }
  }
  static void CheckNavigationDock(){
   Settings legacy=Store.Json().Deserialize<Settings>("{}");
   Expect(legacy.NavigationPosition==DashboardDock.Top&&!legacy.NavigationHidden,"existing settings migrate to the original visible top navigation");
   legacy.NavigationPosition=DashboardDock.Left;legacy.NavigationHidden=true;
   Settings saved=Store.Json().Deserialize<Settings>(Store.Json().Serialize(legacy));
   Expect(saved.NavigationPosition==DashboardDock.Left&&saved.NavigationHidden&&DashboardDock.Normalize("invalid")==DashboardDock.Top,"left position and hidden state persist independently");
   var classic=new DashboardDock(DashboardDock.Top,false);
   RectangleF panel=CompactPanelLayout.Frame(16,64,1248,250);
   Expect(classic.Map(panel)==panel&&classic.NativeBounds(new Size(2560,720),CompactPanelLayout.GuideBrowser(false))==CompactPanelLayout.GuideBrowserBounds(new Size(2560,720),false),"classic top layout preserves existing panel and WebView geometry");
   foreach(string position in new[]{DashboardDock.Top,DashboardDock.Left})foreach(bool hidden in new[]{false,true}){
    var dock=new DashboardDock(position,hidden);string label=position+" "+(hidden?"hidden":"visible");
    RectangleF canvas=new RectangleF(0,0,1280,360),body=dock.Body,toggle=dock.Toggle;
    Expect(canvas.Contains(body)&&canvas.Contains(toggle)&&dock.ChromeArea.Contains(toggle)&&!body.IntersectsWith(toggle),"restore/collapse arrow remains reachable without covering content: "+label);
    if(!hidden){
     bool fits=true;var tabs=DashboardDock.Tabs.Select(t=>dock.Button(t)).ToArray();
     for(int i=0;i<tabs.Length;i++){fits= fits&&dock.ChromeArea.Contains(tabs[i])&&!tabs[i].IntersectsWith(toggle)&&!tabs[i].IntersectsWith(body);for(int j=i+1;j<tabs.Length;j++)fits=fits&&!tabs[i].IntersectsWith(tabs[j]);}
     Expect(fits,"six navigation targets remain distinct from one another and content: "+label);
    }else Expect(dock.NavigationArea.IsEmpty&&DashboardDock.Tabs.All(t=>dock.Button(t).IsEmpty),"hidden navigation leaves only the usable reveal arrow: "+label);
    var native= new Size(2560,720);
    foreach(bool expanded in new[]{false,true}){
     Rectangle browser=dock.NativeBounds(native,CompactPanelLayout.GuideBrowser(expanded));
     bool separated=new Rectangle(Point.Empty,native).Contains(browser)&&CompactPanelLayout.GuideButtons(expanded).All(button=>dock.NativeBounds(native,button).Bottom<=browser.Top);
     Expect(separated,"native browser and all seven touch controls follow exactly the same remapped viewport: "+label);
     if(!dock.Classic){Rectangle old=classic.NativeBounds(native,CompactPanelLayout.GuideBrowser(expanded));Expect(browser.Width*browser.Height>old.Width*old.Height,"compact navigation increases usable YouTube browser area: "+label);}
    }
    RectangleF row=new RectangleF(30,174,360,29);PointF center=new PointF(row.X+row.Width/2,row.Y+row.Height/2),mapped=dock.Map(center),back=dock.Unmap(mapped);
    Expect(dock.Map(row).Contains(mapped)&&Math.Abs(back.X-center.X)<.001&&Math.Abs(back.Y-center.Y)<.001,"mapped achievement and case hit coordinates round-trip: "+label);
    using(var matrix=new System.Drawing.Drawing2D.Matrix()){
     matrix.Translate(body.X,body.Y);matrix.Scale(dock.ScaleX,dock.ScaleY);matrix.Translate(0,-DashboardDock.ContentTop);
     var points=new[]{center};matrix.TransformPoints(points);
     Expect(Math.Abs(points[0].X-mapped.X)<.001&&Math.Abs(points[0].Y-mapped.Y)<.001,"native paint transform matches touch/controller mapping: "+label);
    }
    RectangleF art=dock.Map(dock.UniformSlot(OverviewCaseShelf.Stage));
    Expect(Math.Abs(art.Width/art.Height-OverviewCaseShelf.Stage.Width/OverviewCaseShelf.Stage.Height)<.001,"3D case artwork keeps its original aspect ratio: "+label);
    if(!dock.Classic)Expect(body.Bottom<=DashboardDock.CompactFooterTop&&body.Width*body.Height>classic.Body.Width*classic.Body.Height,"compact layout reclaims display area without covering the active-game footer: "+label);
   }
   var railDock=new DashboardDock(DashboardDock.Left,false);
   var rail=new NavigationRail();rail.Select(railDock.Rail("Overview"),0);rail.Select(railDock.Rail("Settings"),1);RectangleF moving=rail.Position(1.105);
   Expect(moving.Y>railDock.Rail("Overview").Y&&moving.Y<railDock.Rail("Settings").Y,"existing smooth animated selection rail also runs vertically");
   using(Bitmap icons=new Bitmap(42,318)){
    using(Graphics g=Graphics.FromImage(icons)){g.Clear(Color.Black);g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;foreach(string t in DashboardDock.Tabs)DockGlyph.Draw(g,t,railDock.Button(t),Color.White);}
    bool bounds=true,visible=true;
    foreach(string t in DashboardDock.Tabs){
     RectangleF button=railDock.Button(t);int count=0;
     for(int y=(int)button.Top;y<button.Bottom;y++)for(int x=(int)button.Left;x<button.Right;x++)if(icons.GetPixel(x,y).ToArgb()!=Color.Black.ToArgb())count++;
     if(count<20)visible=false;
    }
    for(int y=0;y<icons.Height;y++)for(int x=0;x<icons.Width;x++)if(icons.GetPixel(x,y).ToArgb()!=Color.Black.ToArgb()&&!DashboardDock.Tabs.Any(t=>railDock.Button(t).Contains(x,y)))bounds=false;
    Expect(visible&&bounds,"six native pictograms are distinct, visible and confined to their icon-only touch targets");
   }
  }
  static void CheckCompactPanels(){
   RectangleF left=CompactPanelLayout.Frame(16,64,392,250),middle=CompactPanelLayout.Frame(420,64,436,250),right=CompactPanelLayout.Frame(868,64,396,250),all=CompactPanelLayout.Frame(16,64,1248,250);
   Expect(left.Left==4&&right.Right==1276&&left.Top==57&&right.Bottom==323&&middle.Left-left.Right==4&&right.Left-middle.Right==4,"compact panels use 4-unit horizontal gutters, 4-unit edge margins and taller frames");
   Expect(all.Width==1272&&all.Height==266,"full-width panels reclaim unused outer padding");
   foreach(float deviceScale in new[]{0.75f,1f,1.25f,2f,3f})Expect(Math.Abs(CompactPanelLayout.Hairline(deviceScale)*deviceScale-1f)<0.001f,"one-device-pixel panel outline at scale "+deviceScale);
   RectangleF browser=CompactPanelLayout.GuideBrowser(false),wide=CompactPanelLayout.GuideBrowser(true);
   Expect(middle.Contains(browser)&&browser.Top==83&&browser.Bottom==321&&browser.Width==440&&browser.Height==238,"compact YouTube toolbar gains 38 native vertical pixels for video");
   Expect(CompactPanelLayout.Frame(420,64,844,250).Contains(wide)&&wide.Width==856&&wide.Height==238,"expanded YouTube pane gains the same extra screen space");
   Expect(browser.Width*browser.Height>1.08f*440*219&&wide.Width*wide.Height>1.08f*856*219,"both YouTube modes gain more than eight percent browser area");
   foreach(bool expanded in new[]{false,true}){
    RectangleF frame=CompactPanelLayout.GuideFrame(expanded),view=CompactPanelLayout.GuideBrowser(expanded),mark=CompactPanelLayout.GuideMark(expanded),title=CompactPanelLayout.GuideTitle(expanded);
    var controls=CompactPanelLayout.GuideButtons(expanded);
    bool separated=controls.Length==7&&frame.Contains(mark)&&!mark.IntersectsWith(view);
    for(int i=0;i<controls.Length;i++){
     RectangleF button=controls[i];
     separated=separated&&frame.Contains(button)&&button.Height*2>=44&&button.Width*2>=44&&button.Bottom<view.Top&&!button.IntersectsWith(mark)&&!button.IntersectsWith(title);
     for(int j=i+1;j<controls.Length;j++)separated=separated&&!button.IntersectsWith(controls[j]);
    }
    Expect(separated,"all seven compact YouTube controls remain distinct 44px minimum native touch targets");
    if(expanded)Expect(frame.Contains(title)&&title.Bottom<view.Top&&!title.IntersectsWith(mark),"expanded YouTube label stays in the compact toolbar");
    Rectangle native=CompactPanelLayout.GuideBrowserBounds(new Size(2560,720),expanded);
    Expect(native==new Rectangle(836,166,expanded?1712:880,476),"actual native WebView2 child is enlarged in both layouts");
    foreach(Size sz in new[]{new Size(1280,360),new Size(1920,1080),new Size(1280,420),new Size(800,450)}){
     Rectangle scaled=CompactPanelLayout.GuideBrowserBounds(sz,expanded);
     float scale=Math.Min(sz.Width/1280f,sz.Height/360f),oy=(sz.Height-360*scale)/2f;
     Expect(new Rectangle(Point.Empty,sz).Contains(scaled)&&controls.All(b=>Math.Round(oy+b.Bottom*scale)<=scaled.Top),"compact YouTube toolbar remains clear of the real web browser at "+sz.Width+" x "+sz.Height);
    }
   }
   Expect(all.Contains(LibraryCaseLayout.Stage)&&all.Contains(LibraryCaseLayout.Details)&&LibraryCaseLayout.Repaint.Contains(LibraryCaseLayout.Stage)&&LibraryCaseLayout.Repaint.Contains(LibraryCaseLayout.Details)&&!LibraryCaseLayout.Stage.IntersectsWith(LibraryCaseLayout.Details)&&LibraryCaseLayout.Stage.Contains(LibraryCaseLayout.Touch),"library case stage, touch area and details stay separate inside compact panels");
   bool fits=true;
   for(int i=-275;i<=275;i++){
    double d=i/100.0,abs=Math.Abs(d),factor=Math.Max(0.58,1-0.155*abs),size=LibraryCaseLayout.CaseScale;
    double w=82*factor*size,h=118*factor*size,zDepth=12.5*factor*size,cx=LibraryCaseLayout.CenterX+d*LibraryCaseLayout.Spacing,cy=LibraryCaseLayout.CenterY+abs*6*size;
    double yaw=-0.25-Math.Sign(d)*Math.Min(0.92,abs*0.66),pitch=-0.15-abs*0.018;
    foreach(double x in new[]{-w/2,w/2})foreach(double y in new[]{-h/2,h/2})foreach(double z in new[]{-zDepth/2,zDepth/2}){
     double rx=x*Math.Cos(yaw)+z*Math.Sin(yaw),rz=-x*Math.Sin(yaw)+z*Math.Cos(yaw);
     if(!LibraryCaseLayout.Touch.Contains((float)(cx+rx),(float)(cy+y*Math.Cos(pitch)-rz*Math.Sin(pitch))))fits=false;
    }
   }
   Expect(fits,"all 551 larger library case projections stay inside the swipe rail");
  }
  static void CheckStoreViewport(){
   Rectangle native=StoreViewport.BrowserBounds(new Size(2560,720));
   Expect(native==new Rectangle(0,64,2560,656),"focused Store fills 2560 x 656 on XENEON EDGE, with only a 64px toolbar");
   Expect((long)native.Width*native.Height>1.85*2438*364,"Store browser gains over 85 percent area compared with old dashboard panel");
   RectangleF[] buttons=new[]{StoreViewport.ReturnButton}.Concat(StoreViewport.Tools).ToArray();
   bool distinct=true;
   for(int i=0;i<buttons.Length;i++)for(int j=i+1;j<buttons.Length;j++)if(buttons[i].IntersectsWith(buttons[j]))distinct=false;
   Expect(distinct,"Return to Library and compact browser controls have distinct touch targets");
   foreach(Size size in new[]{new Size(2560,720),new Size(1280,420),new Size(1920,1080),new Size(3440,1440),new Size(1600,300),new Size(800,450)}){
    Rectangle view=StoreViewport.BrowserBounds(size);float scale=StoreViewport.Scale(size);
    bool toolbarFits=buttons.All(b=>b.Left>=0&&b.Top>=0&&b.Right*scale<=size.Width&&b.Bottom*scale<=view.Top);
    Expect(view.X==0&&view.Right==size.Width&&view.Bottom==size.Height&&view.Y>0&&view.Height>0&&toolbarFits,"full-width Store and unobstructed return control at "+size.Width+" x "+size.Height);
   }
   Expect(StoreViewport.ReturnButton.Height*StoreViewport.Scale(new Size(2560,720))>=44,"Return to Library native touch target is at least 44px tall");
   Expect(StoreViewport.BrowserBounds(Size.Empty).IsEmpty&&StoreViewport.BrowserBounds(new Size(2560,1)).IsEmpty,"zero and one-pixel viewports do not expose a browser");
   Expect(StoreViewport.FadeOpacity(0,true)==0&&StoreViewport.FadeOpacity(StoreViewport.FadeMilliseconds,true)==1&&StoreViewport.FadeOpacity(0,false)==1&&StoreViewport.FadeOpacity(StoreViewport.FadeMilliseconds,false)==0,"dashboard fades away on Store entry and back in on return");
   float last=0;
   for(int ms=0;ms<=StoreViewport.FadeMilliseconds;ms+=8){float current=StoreViewport.FadeOpacity(ms,true);Expect(current>=last&&Math.Abs(current+StoreViewport.FadeOpacity(ms,false)-1)<0.001,"bounded complementary Store fade at "+ms+" ms");last=current;}
  }
  static void CheckWidgetsShortcut(){
   Settings settings=new Settings();
   Expect(settings.WidgetShortcut==EdgeWidgetShortcut.Default&&!settings.WidgetShortcutConfirmed,"iCUE shortcut requires explicit first-use confirmation");
   EdgeWidgetShortcut.Chord chord;
   Expect(EdgeWidgetShortcut.TryParse(EdgeWidgetShortcut.Default,out chord)&&chord.Display=="L Ctrl+L Shift+D","Corsair default explicitly labels left modifiers");
   Expect(EdgeWidgetShortcut.TryParse("Ctrl+Shift+D",out chord)&&chord.Display==EdgeWidgetShortcut.Default,"legacy shortcut retains left-key behavior");
   var sequence=EdgeWidgetShortcut.Sequence(chord);
   Expect(sequence.Length==6&&sequence[0].Vk==0xA2&&!sequence[0].Up&&sequence[1].Vk==0xA0&&!sequence[1].Up&&sequence[2].Vk==0x44&&!sequence[2].Up&&sequence[3].Vk==0x44&&sequence[3].Up&&sequence[4].Vk==0xA0&&sequence[4].Up&&sequence[5].Vk==0xA2&&sequence[5].Up,"exact shortcut and symmetrical key release sequence");
   Expect(EdgeWidgetShortcut.TryParse(" ctrl + alt + F12 ",out chord)&&chord.Display=="L Ctrl+L Alt+F12"&&chord.Keys[2]==0x7B,"legacy custom iCUE shortcut canonicalized with left modifiers");
   Expect(EdgeWidgetShortcut.TryParse("RShift+RCtrl+D",out chord)&&chord.Display=="R Ctrl+R Shift+D"&&chord.Keys[0]==0xA3&&chord.Keys[1]==0xA1,"right Control and Shift labels map to distinct keys, regardless of order");
   Expect(EdgeWidgetShortcut.TryParse("Right Ctrl+L Alt+Right Shift+7",out chord)&&chord.Display=="R Ctrl+L Alt+R Shift+7"&&chord.Keys.Length==4&&chord.Keys[3]==0x37,"mixed three-modifier shortcut and numeric key");
   string[] ctrl={"L Ctrl","R Ctrl"},alt={null,"L Alt","R Alt"},shift={null,"L Shift","R Shift"};
   ushort[] ctrlVK={0xA2,0xA3},altVK={0,0xA4,0xA5},shiftVK={0,0xA0,0xA1};
   int combos=0;
   for(int c=0;c<ctrl.Length;c++)for(int a=0;a<alt.Length;a++)for(int h=0;h<shift.Length;h++){
    if(a==0&&h==0)continue;
    string value=ctrl[c]+(a==0?"":"+"+alt[a])+(h==0?"":"+"+shift[h])+"+D";
    Expect(EdgeWidgetShortcut.TryParse(value,out chord)&&chord.Display==value,"exact side combination: "+value);
    var expected=new List<ushort>{ctrlVK[c]};if(a>0)expected.Add(altVK[a]);if(h>0)expected.Add(shiftVK[h]);expected.Add(0x44);
    var chordSequence=EdgeWidgetShortcut.Sequence(chord);bool correct=chordSequence.Length==expected.Count*2;
    for(int i=0;i<expected.Count;i++)correct=correct&&chordSequence[i].Vk==expected[i]&&!chordSequence[i].Up&&chordSequence[chordSequence.Length-1-i].Vk==expected[i]&&chordSequence[chordSequence.Length-1-i].Up;
    Expect(correct,"matching left/right key press and release: "+value);combos++;
   }
   Expect(combos==16,"all supported left/right modifier combinations covered");
   ushort[] modifierKeys={0xA0,0xA1,0xA2,0xA3,0xA4,0xA5};
   ushort[] scans={0x2A,0x36,0x1D,0x1D,0x38,0x38};
   for(int i=0;i<modifierKeys.Length;i++){
    var down=EdgeWidgetShortcut.KeyboardPacket(new EdgeWidgetShortcut.Stroke(modifierKeys[i],false));
    var up=EdgeWidgetShortcut.KeyboardPacket(new EdgeWidgetShortcut.Stroke(modifierKeys[i],true));
    uint flags=(i==3||i==5)?9u:8u;
    Expect(down.vk==0&&up.vk==0&&down.scan==scans[i]&&up.scan==scans[i]&&down.flags==flags&&up.flags==(flags|2u),"physical modifier scan code and extended flag: "+modifierKeys[i].ToString("X"));
   }
   var main=EdgeWidgetShortcut.KeyboardPacket(new EdgeWidgetShortcut.Stroke(0x44,false));
   Expect(main.vk==0x44&&main.scan==0&&main.flags==0,"ordinary shortcut key retains logical virtual-key input");
   foreach(string invalid in new[]{"","Win+R","Alt+F4","Ctrl+Alt+Delete","Ctrl+Shift+D+E","Ctrl+Shift+F13","Ctrl+Shift+Tab","http://example.com","Ctrl+Ctrl+D","L Ctrl+R Ctrl+D","R Ctrl+L Shift+R Shift+D","R Ctrl+D","L Alt+L Shift+D","X Ctrl+L Shift+D"})
    Expect(!EdgeWidgetShortcut.TryParse(invalid,out chord),"unsupported shortcut rejected: "+invalid);
   var physicalD=EdgeWidgetShortcut.KeyboardPacket(new EdgeWidgetShortcut.Stroke(0x44,false),0x20);
   var physicalDUp=EdgeWidgetShortcut.KeyboardPacket(new EdgeWidgetShortcut.Stroke(0x44,true),0x20);
   Expect(physicalD.vk==0&&physicalD.scan==0x20&&physicalD.flags==8&&physicalDUp.scan==0x20&&physicalDUp.flags==10,"primary key uses matching physical scan code on press and release");
   Expect(EdgeWidgetShortcut.TryParse("L Ctrl+L Shift+D",out chord),"user's exact left Ctrl + left Shift + D shortcut");
   var phases=new List<EdgeWidgetShortcut.Stroke[]>();var delays=new List<int>();
   int accepted=EdgeWidgetShortcut.DispatchTimed(chord,strokes=>{phases.Add(strokes);return strokes.Length;},ms=>delays.Add(ms),()=>true);
   Expect(accepted==6&&phases.Count==4&&phases[0].Length==2&&phases[0][0].Vk==0xA2&&!phases[0][0].Up&&phases[0][1].Vk==0xA0&&!phases[0][1].Up&&phases[1].Length==1&&phases[1][0].Vk==0x44&&!phases[1][0].Up&&phases[2].Length==1&&phases[2][0].Vk==0x44&&phases[2][0].Up&&phases[3].Length==2&&phases[3][0].Vk==0xA0&&phases[3][0].Up&&phases[3][1].Vk==0xA2&&phases[3][1].Up,"timed dispatch sends one chord with correct press and release phases");
   Expect(delays.Count==3&&delays[0]==65&&delays[1]==145&&delays[2]==35,"modifiers lead, key hold and release gap are explicit and bounded");
   phases.Clear();bool rejected=false;
   try{EdgeWidgetShortcut.DispatchTimed(chord,strokes=>{phases.Add(strokes);return phases.Count==2?0:strokes.Length;},ms=>{},()=>true);}catch(InvalidOperationException){rejected=true;}
   Expect(rejected&&phases.Count==3&&phases[2].Length==2&&phases[2][0].Vk==0xA0&&phases[2][0].Up&&phases[2][1].Vk==0xA2&&phases[2][1].Up,"if main key is rejected, release only accepted modifiers and never retry");
   phases.Clear();rejected=false;
   try{EdgeWidgetShortcut.DispatchTimed(chord,strokes=>{phases.Add(strokes);return phases.Count==1?1:strokes.Length;},ms=>{},()=>true);}catch(InvalidOperationException){rejected=true;}
   Expect(rejected&&phases.Count==2&&phases[1].Length==1&&phases[1][0].Vk==0xA2&&phases[1][0].Up,"partial modifier press releases only the accepted key");
   phases.Clear();rejected=false;
   try{EdgeWidgetShortcut.DispatchTimed(chord,strokes=>{phases.Add(strokes);return strokes.Length;},ms=>{},()=>false);}catch(InvalidOperationException){rejected=true;}
   Expect(rejected&&phases.Count==2&&phases[1].Length==2&&phases[1][0].Up&&phases[1][1].Up,"foreground change cancels shortcut before main key and releases modifiers");
   phases.Clear();rejected=false;
   try{EdgeWidgetShortcut.DispatchTimed(chord,strokes=>{phases.Add(strokes);return phases.Count==3?0:strokes.Length;},ms=>{},()=>true);}catch(InvalidOperationException){rejected=true;}
   Expect(rejected&&phases.Count==4&&phases[3].Length==3&&phases[3][0].Vk==0x44&&phases[3].All(stroke=>stroke.Up),"failed main key release cleans up all pressed keys without resending the shortcut");
   Expect(!settings.WidgetFocusICue,"iCUE foreground activation is off by default");
   Expect(IntPtr.Size==8&&EdgeWidgetShortcut.InputSize()==40,"native Windows x64 INPUT ABI size verified without sending keystrokes");
  }
  static int Main(string[] args){
   if(args.Length==5&&args[0]=="--verify-msi"){
    string path=args[1];Version version=new Version(args[2]);long size=Int64.Parse(args[3]);string digest=args[4];
    ReleaseUpdater.VerifyInstaller(path,version,size,digest);
    Expect(true,"actual MSI hash and AeroGuide per-user product identity verified");
    try{ReleaseUpdater.VerifyInstaller(path,version,size,new string('0',64));throw new Exception("Wrong hash accepted");}catch(InvalidDataException){Expect(true,"wrong MSI hash rejected");}
    try{ReleaseUpdater.VerifyInstaller(path,new Version("1.0.0"),size,digest);throw new Exception("Wrong version accepted");}catch(InvalidDataException){Expect(true,"wrong MSI version rejected");}
    try{ReleaseUpdater.VerifyInstaller(path,version,size+1,digest);throw new Exception("Wrong size accepted");}catch(InvalidDataException){Expect(true,"wrong MSI size rejected");}
    return 0;
   }
   string validDigest="sha256:"+new string('a',64),url="https://github.com/AeronationTV/AeroGuide/releases/download/v5.5.22/AeroGuide_v5.5.22_Windows_x64.msi";
   Version current=new Version("5.5.21");
   var release=ReleaseUpdater.Parse(Fixture("v5.5.22",validDigest,url),current);
   Expect(release!=null&&release.Tag=="v5.5.22"&&release.Size==120000&&release.Digest==new string('a',64),"valid stable update");
   Expect(ReleaseUpdater.Parse(Fixture("v5.5.21",validDigest,url),current)==null,"same version ignored");
   Expect(ReleaseUpdater.Parse(Fixture("v5.3.9",validDigest,url),current)==null,"downgrade ignored");
   Reject(Fixture("v5.5.22",validDigest,url,prerelease:true),"prerelease rejected");
   Reject(Fixture("v5.5.22",validDigest,url,draft:true),"draft rejected");
   Reject(Fixture("v5.5.22","",url),"missing digest rejected");
   Reject(Fixture("v5.5.22",validDigest,"https://example.com/AeroGuide.exe"),"external mirror rejected");
   Reject(Fixture("v5.5.22",validDigest,url.Replace("AeronationTV","OtherOwner")),"other repo rejected");
   Reject(Fixture("v5.5.22",validDigest,url+"?extra=1"),"asset URL query rejected");
   Reject(Fixture("v5.5.22",validDigest,url,state:"new"),"incomplete asset rejected");
   Reject(Fixture("v5.5.22",validDigest,url,size:40000000),"oversize asset rejected");
   Reject(Fixture("v5.5.22",validDigest,url,duplicate:true),"duplicate asset refused");
   Reject(Fixture("v5.5.22",validDigest,url.Replace(".msi",".exe")),"executable URL rejected");
   Expect(release.Url==url,"canonical official MSI link");
   Reject(Fixture("v5.5.22",validDigest,url.Replace(".msi",".zip")),"portable archive URL rejected");
   Expect(ReleaseUpdater.IsDownloadHost(new Uri("https://release-assets.githubusercontent.com/test")),"official release CDN allowed");
   Expect(!ReleaseUpdater.IsDownloadHost(new Uri("https://github.com.evil.example/test")),"lookalike CDN rejected");
   Expect(!ReleaseUpdater.IsDownloadHost(new Uri("http://github.com/test")),"non-HTTPS download rejected");
   Expect(!ReleaseUpdater.IsDownloadHost(new Uri("https://user@github.com/test")),"userinfo in redirect rejected");
   CheckArtwork();
   CheckLibrary();
   CheckWheelStability();
   CheckPhysicalCases();
   CheckThemes();
   CheckMotionThemes();
   CheckSmoothMotion();
   CheckButtonFeedback();
   CheckFullscreenWindow();
   CheckLaunchRefresh();
   CheckPanelTransparency();
   CheckOverviewTitleArt();
   CheckVividAndCelebration();
   CheckStartupLogo();
   CheckAchievementCelebrations();
   CheckAchievementDropdowns();
   CheckAchievementScrolling();
   CheckLocalSteamAchievements();
   CheckController();
   CheckOwnedCatalog();
   CheckCompactPanels();
   CheckNavigationDock();
   CheckSpotifyWidget();
   CheckStoreViewport();
   CheckWidgetsShortcut();
   return 0;
  }
 }
}
