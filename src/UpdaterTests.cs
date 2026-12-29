using System;
using System.IO;
using System.Collections.Generic;
namespace AeroGuide {
 static class UpdaterTests {
  static void Expect(bool b,string label){if(!b)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);}
  static string Fixture(string tag,string digest,string url,string state="uploaded",long size=120000,bool prerelease=false,bool draft=false,bool duplicate=false){
   var asset=new Dictionary<string,object>{{"name","AeroGuide_"+tag+"_Windows_x64.zip"},{"digest",digest},{"browser_download_url",url},{"size",size},{"state",state}};
   var assets=new List<object>{asset};if(duplicate)assets.Add(asset);
   return Store.Json().Serialize(new Dictionary<string,object>{{"tag_name",tag},{"draft",draft},{"prerelease",prerelease},{"assets",assets}});
  }
  static void Reject(string json,string label){try{ReleaseUpdater.Parse(json,new Version("5.3.0"));}catch(InvalidDataException){Expect(true,label);return;}throw new Exception("Unexpected acceptance: "+label);}
  static int Main(){
   string validDigest="sha256:"+new string('a',64),url="https://github.com/AeronationTV/AeroGuide/releases/download/v5.3.1/AeroGuide_v5.3.1_Windows_x64.zip";
   Version current=new Version("5.3.0");
   var release=ReleaseUpdater.Parse(Fixture("v5.3.1",validDigest,url),current);
   Expect(release!=null&&release.Tag=="v5.3.1"&&release.Size==120000&&release.Digest==new string('a',64),"valid stable update");
   Expect(ReleaseUpdater.Parse(Fixture("v5.3.0",validDigest,url),current)==null,"same version ignored");
   Expect(ReleaseUpdater.Parse(Fixture("v5.2.9",validDigest,url),current)==null,"downgrade ignored");
   Reject(Fixture("v5.3.1",validDigest,url,prerelease:true),"prerelease rejected");
   Reject(Fixture("v5.3.1",validDigest,url,draft:true),"draft rejected");
   Reject(Fixture("v5.3.1","",url),"missing digest rejected");
   Reject(Fixture("v5.3.1",validDigest,"https://example.com/AeroGuide.exe"),"external mirror rejected");
   Reject(Fixture("v5.3.1",validDigest,url.Replace("AeronationTV","OtherOwner")),"other repo rejected");
   Reject(Fixture("v5.3.1",validDigest,url+"?extra=1"),"asset URL query rejected");
   Reject(Fixture("v5.3.1",validDigest,url,state:"new"),"incomplete asset rejected");
   Reject(Fixture("v5.3.1",validDigest,url,size:40000000),"oversize asset rejected");
   Reject(Fixture("v5.3.1",validDigest,url,duplicate:true),"duplicate asset refused");
   Reject(Fixture("v5.3.1",validDigest,url.Replace(".zip",".exe")),"executable URL rejected");
   Expect(release.Url==url,"canonical full package link");
   return 0;
  }
 }
}
