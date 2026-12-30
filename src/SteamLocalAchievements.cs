// AeroGuide's read-only local Steam achievement feed. Valve's cache format
// isn't a supported public API, so any unknown/malformed revision falls back
// to the existing Web API. No Steam DLLs, process hooks or writes are used.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
namespace AeroGuide {
 static class SteamBinaryStats {
  internal const int MaxSchemaBytes=16*1024*1024,MaxUserBytes=1024*1024;
  internal sealed class Definition {
   internal string Group;internal int Bit;internal Achievement Meta;
  }
  sealed class Reader {
   readonly BinaryReader r;int entries;
   internal Reader(byte[] bytes){r=new BinaryReader(new MemoryStream(bytes,false),Encoding.UTF8);}
   string CString(){
    var data=new List<byte>();for(int i=0;i<65536;i++){byte b=r.ReadByte();if(b==0)return Encoding.UTF8.GetString(data.ToArray());data.Add(b);}
    throw new InvalidDataException("Oversize binary KeyValues string.");
   }
   internal Dictionary<string,object> Node(int depth){
    if(depth>24)throw new InvalidDataException("Binary KeyValues nesting too deep.");
    var result=new Dictionary<string,object>(StringComparer.OrdinalIgnoreCase);
    while(r.BaseStream.Position<r.BaseStream.Length){
     byte type=r.ReadByte();
     if(type==8||type==11){
      if(depth==0&&r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException("Trailing binary KeyValues bytes.");
      return result;
     }
     if(++entries>250000)throw new InvalidDataException("Oversize binary KeyValues catalog.");
     string key=CString();object value;
     switch(type){
      case 0:value=Node(depth+1);break;
      case 1:value=CString();break;
      case 2:value=r.ReadInt32();break;
      case 3:value=r.ReadSingle();break;
      case 7:value=r.ReadUInt64();break;
      default:throw new InvalidDataException("Unsupported binary KeyValues type.");
     }
     if(result.ContainsKey(key))throw new InvalidDataException("Duplicate binary KeyValues field.");
     result.Add(key,value);
    }
    if(depth!=0)throw new EndOfStreamException("Incomplete binary KeyValues section.");
    return result;
   }
  }
  static Dictionary<string,object> Parse(byte[] bytes,int limit){
   if(bytes==null||bytes.Length==0||bytes.Length>limit)throw new InvalidDataException("Invalid Steam cache length.");
   return new Reader(bytes).Node(0);
  }
  static object Value(Dictionary<string,object> d,string key){object v;return d!=null&&d.TryGetValue(key,out v)?v:null;}
  static Dictionary<string,object> Child(Dictionary<string,object> d,string key){return Value(d,key) as Dictionary<string,object>;}
  static string Scalar(object v){return v is string?(string)v:v is int?((int)v).ToString(CultureInfo.InvariantCulture):"";}
  static string Text(Dictionary<string,object> d,string key){return Scalar(Value(d,key));}
  static string Localized(Dictionary<string,object> d,string key){
   object v=Value(d,key);var m=v as Dictionary<string,object>;
   if(m==null)return Scalar(v);
   string english=Text(m,"english");if(!String.IsNullOrWhiteSpace(english))return english;
   return m.Values.Select(Scalar).FirstOrDefault(x=>!String.IsNullOrWhiteSpace(x))??"";
  }
  static string Icon(string appId,string source){
   // Only a Steam image hash is used, never a path or arbitrary remote URL
   // supplied by a local file. Existing downloader also validates its host.
   var m=Regex.Match(source??"",@"^(?:[a-fA-F0-9]{40})(?:\.(?:jpg|jpeg|png))?$",RegexOptions.IgnoreCase);
   if(!m.Success)return "";
   string file=m.Value.IndexOf('.')>=0?m.Value:m.Value+".jpg";
   return "https://cdn.cloudflare.steamstatic.com/steamcommunity/public/images/apps/"+appId+"/"+file;
  }
  internal static List<Definition> Schema(byte[] bytes,string appId){
   var root=Parse(bytes,MaxSchemaBytes);var stats=Child(Child(root,appId),"stats");
   if(stats==null)throw new InvalidDataException("Steam schema App ID or stats missing.");
   var result=new List<Definition>();var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(var group in stats){
    uint groupId;if(!UInt32.TryParse(group.Key,NumberStyles.None,CultureInfo.InvariantCulture,out groupId))continue;
    var bits=Child(group.Value as Dictionary<string,object>,"bits");if(bits==null)continue;
    foreach(var bit in bits){
     int index;if(!Int32.TryParse(bit.Key,NumberStyles.None,CultureInfo.InvariantCulture,out index)||index<0||index>31)continue;
     var info=bit.Value as Dictionary<string,object>;string name=Text(info,"name");
     if(String.IsNullOrWhiteSpace(name)||name.Length>1024||!names.Add(name))throw new InvalidDataException("Invalid or duplicate Steam achievement name.");
     var display=Child(info,"display");string title=Localized(display,"name"),detail=Localized(display,"desc");
     string hidden=Text(display,"hidden");
     if(result.Count>=20000)throw new InvalidDataException("Oversize achievement catalog.");
     result.Add(new Definition(){Group=group.Key,Bit=index,Meta=new Achievement(){
      ApiName=name,Name=String.IsNullOrWhiteSpace(title)?name:title,Detail=detail,Hidden=hidden=="1",HiddenKnown=hidden=="0"||hidden=="1",
      Icon=Icon(appId,Text(display,"icon")),IconGray=Icon(appId,Text(display,"icon_gray"))
     }});
    }
   }
   return result;
  }
  static uint Bits(object v){
   if(v is int)return unchecked((uint)(int)v);
   uint n;if(v is string&&UInt32.TryParse((string)v,NumberStyles.None,CultureInfo.InvariantCulture,out n))return n;
   throw new InvalidDataException("Missing Steam achievement bitmask.");
  }
  internal static List<Achievement> Player(byte[] bytes,List<Definition> schema){
   var root=Parse(bytes,MaxUserBytes);var cache=Child(root,"cache");if(cache==null)throw new InvalidDataException("Missing Steam player cache.");
   var result=new List<Achievement>();
   foreach(var def in schema){
    var group=Child(cache,def.Group);
    // A group omitted by Steam has no confirmed unlock bits. The Web API
    // can supplement its progress; missing data never overwrites a positive.
    uint mask=group==null?0:Bits(Value(group,"data"));
    bool done=(mask&(1u<<def.Bit))!=0;
    long time=0;var raw=Value(Child(group,"AchievementTimes"),def.Bit.ToString(CultureInfo.InvariantCulture));
    if(done&&raw!=null){try{time=Bits(raw);}catch{time=0;}}
    Achievement m=def.Meta;
    result.Add(new Achievement(){ApiName=m.ApiName,Name=m.Name,Detail=m.Detail,Icon=m.Icon,IconGray=m.IconGray,Hidden=m.Hidden,HiddenKnown=m.HiddenKnown,Done=done,UnlockTime=time});
   }
   return result;
  }
 }
 // Two sources have different freshness: prefer a positive unlock from
 // either source and combine metadata without letting a stale server re-lock
 // a freshly observed local achievement. All merges are non-mutating.
 static class AchievementSources {
  internal static long UnixSeconds(DateTime t){return (long)(t.ToUniversalTime()-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds;}
  static string First(string a,string b){return !String.IsNullOrWhiteSpace(a)?a:b??"";}
  static string Title(Achievement a){return a!=null&&!String.Equals(a.Name,a.ApiName,StringComparison.OrdinalIgnoreCase)?a.Name:"";}
  static long Earlier(long a,long b){return a<=0?b:b<=0?a:Math.Min(a,b);}
  internal static List<Achievement> Merge(IEnumerable<Achievement> cloud,IEnumerable<Achievement> local){
   var a=(cloud??Enumerable.Empty<Achievement>()).Where(x=>x!=null&&!String.IsNullOrWhiteSpace(x.ApiName)).GroupBy(x=>x.ApiName,StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.FirstOrDefault(x=>x.Done)??g.First(),StringComparer.OrdinalIgnoreCase);
   var b=(local??Enumerable.Empty<Achievement>()).Where(x=>x!=null&&!String.IsNullOrWhiteSpace(x.ApiName)).GroupBy(x=>x.ApiName,StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.FirstOrDefault(x=>x.Done)??g.First(),StringComparer.OrdinalIgnoreCase);
   var result=new List<Achievement>();
   foreach(string key in a.Keys.Union(b.Keys,StringComparer.OrdinalIgnoreCase)){
    Achievement web,pc;a.TryGetValue(key,out web);b.TryGetValue(key,out pc);
    if(web==null){result.Add(pc);continue;}if(pc==null){result.Add(web);continue;}
    result.Add(new Achievement(){ApiName=web.ApiName,Name=First(Title(web),First(Title(pc),web.ApiName)),
     Detail=First(web.Detail,pc.Detail),Icon=First(web.Icon,pc.Icon),IconGray=First(web.IconGray,pc.IconGray),
     Done=web.Done||pc.Done,UnlockTime=Earlier(web.UnlockTime,pc.UnlockTime),
     HiddenKnown=web.HiddenKnown||pc.HiddenKnown,Hidden=(web.HiddenKnown&&web.Hidden)||(pc.HiddenKnown&&pc.Hidden)});
   }
   return result.OrderBy(x=>x.Done).ThenBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
  }
 }
 // One reader is bound to one configured account, one numeric App ID and
 // one Steam install. Poll the tiny user file at 250 ms, comparing bytes so
 // equal-length writes are detected even on coarse-timestamp filesystems.
 // Only reload the bounded schema when its file metadata changes.
 sealed class LocalSteamAchievementReader {
  internal const int PollMilliseconds=250;
  internal const ulong IndividualBase=76561197960265728UL;
  readonly string schemaPath,userPath;
  internal readonly string Root,GameId,SteamId;
  internal readonly uint AccountId;
  internal readonly long Started;
  List<SteamBinaryStats.Definition> definitions;
  long schemaLength=-1,schemaTicks=-1;
  byte[] lastData;
  internal bool Delivered{get;set;}
  internal bool Busy{get;set;}
  internal static bool TryAccountId(string sid,out uint id){
   id=0;ulong raw;if(!UInt64.TryParse(sid,NumberStyles.None,CultureInfo.InvariantCulture,out raw)||raw<=IndividualBase||raw-IndividualBase>UInt32.MaxValue)return false;
   id=(uint)(raw-IndividualBase);return true;
  }
  internal static LocalSteamAchievementReader Create(string root,string sid,string appId,long started){
   uint account,app;if(String.IsNullOrWhiteSpace(root)||!TryAccountId(sid,out account)||!UInt32.TryParse(appId,NumberStyles.None,CultureInfo.InvariantCulture,out app)||app==0||app.ToString(CultureInfo.InvariantCulture)!=appId)return null;
   try{return new LocalSteamAchievementReader(root,sid,appId,account,started);}catch{return null;}
  }
  LocalSteamAchievementReader(string root,string sid,string appId,uint account,long started){
   Root=root;SteamId=sid;GameId=appId;AccountId=account;Started=started;
   string dir=Path.Combine(root,"appcache","stats");
   userPath=Path.Combine(dir,"UserGameStats_"+account.ToString(CultureInfo.InvariantCulture)+"_"+appId+".bin");
   schemaPath=Path.Combine(dir,"UserGameStatsSchema_"+appId+".bin");
  }
  internal bool Matches(string root,string sid,string app){return String.Equals(Root,root,StringComparison.OrdinalIgnoreCase)&&SteamId==sid&&GameId==app;}
  static byte[] ReadStable(string path,int limit){
   var before=new FileInfo(path);long ticks=before.LastWriteTimeUtc.Ticks,length=before.Length;
   if(length<=0||length>limit)throw new InvalidDataException("Unsupported Steam cache length.");
   var bytes=new byte[(int)length];
   // Never lock Steam out of its own file or write to it.
   using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
    if(f.Length!=length)throw new IOException("Steam cache updating.");
    int total=0;while(total<bytes.Length){int read=f.Read(bytes,total,bytes.Length-total);if(read==0)throw new EndOfStreamException();total+=read;}
    if(f.Length!=length)throw new IOException("Steam cache updating.");
   }
   var after=new FileInfo(path);
   if(after.Length!=length||after.LastWriteTimeUtc.Ticks!=ticks)throw new IOException("Steam cache updating.");
   return bytes;
  }
  internal List<Achievement> Poll(uint activeAccount){
   if(activeAccount!=AccountId)return null;
   try{
    var info=new FileInfo(schemaPath);long size=info.Length,ticks=info.LastWriteTimeUtc.Ticks;
    bool changed=definitions==null||size!=schemaLength||ticks!=schemaTicks;
    if(changed){
     var schema=SteamBinaryStats.Schema(ReadStable(schemaPath,SteamBinaryStats.MaxSchemaBytes),GameId);
     definitions=schema;schemaLength=size;schemaTicks=ticks;lastData=null;
    }
    var data=ReadStable(userPath,SteamBinaryStats.MaxUserBytes);
    if(lastData!=null&&data.SequenceEqual(lastData))return null;
    var snapshot=SteamBinaryStats.Player(data,definitions);
    lastData=data;return snapshot;
   }catch{return null;}
  }
 }
}
