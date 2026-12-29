using System;
using System.IO;
using System.Drawing;
using System.Collections.Generic;
namespace AeroGuide {
 static class UpdaterTests {
  static void Expect(bool b,string label){if(!b)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);}
  static string Fixture(string tag,string digest,string url,string state="uploaded",long size=120000,bool prerelease=false,bool draft=false,bool duplicate=false){
   var asset=new Dictionary<string,object>{{"name","AeroGuide_"+tag+"_Windows_x64.zip"},{"digest",digest},{"browser_download_url",url},{"size",size},{"state",state}};
   var assets=new List<object>{asset};if(duplicate)assets.Add(asset);
   return Store.Json().Serialize(new Dictionary<string,object>{{"tag_name",tag},{"draft",draft},{"prerelease",prerelease},{"assets",assets}});
  }
  static void Reject(string json,string label){try{ReleaseUpdater.Parse(json,new Version("5.3.1"));}catch(InvalidDataException){Expect(true,label);return;}throw new Exception("Unexpected acceptance: "+label);}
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
  static int Main(){
   string validDigest="sha256:"+new string('a',64),url="https://github.com/AeronationTV/AeroGuide/releases/download/v5.3.2/AeroGuide_v5.3.2_Windows_x64.zip";
   Version current=new Version("5.3.1");
   var release=ReleaseUpdater.Parse(Fixture("v5.3.2",validDigest,url),current);
   Expect(release!=null&&release.Tag=="v5.3.2"&&release.Size==120000&&release.Digest==new string('a',64),"valid stable update");
   Expect(ReleaseUpdater.Parse(Fixture("v5.3.1",validDigest,url),current)==null,"same version ignored");
   Expect(ReleaseUpdater.Parse(Fixture("v5.2.9",validDigest,url),current)==null,"downgrade ignored");
   Reject(Fixture("v5.3.2",validDigest,url,prerelease:true),"prerelease rejected");
   Reject(Fixture("v5.3.2",validDigest,url,draft:true),"draft rejected");
   Reject(Fixture("v5.3.2","",url),"missing digest rejected");
   Reject(Fixture("v5.3.2",validDigest,"https://example.com/AeroGuide.exe"),"external mirror rejected");
   Reject(Fixture("v5.3.2",validDigest,url.Replace("AeronationTV","OtherOwner")),"other repo rejected");
   Reject(Fixture("v5.3.2",validDigest,url+"?extra=1"),"asset URL query rejected");
   Reject(Fixture("v5.3.2",validDigest,url,state:"new"),"incomplete asset rejected");
   Reject(Fixture("v5.3.2",validDigest,url,size:40000000),"oversize asset rejected");
   Reject(Fixture("v5.3.2",validDigest,url,duplicate:true),"duplicate asset refused");
   Reject(Fixture("v5.3.2",validDigest,url.Replace(".zip",".exe")),"executable URL rejected");
   Expect(release.Url==url,"canonical full package link");
   CheckArtwork();
   return 0;
  }
 }
}
