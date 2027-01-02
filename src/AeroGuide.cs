using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Linq.Expressions;
using System.Threading.Tasks;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Text;
using System.Security.Cryptography;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AeroGuide {
 public class Item {
  public string Title {get;set;} public string Detail {get;set;} public bool Done {get;set;}
  public Item() {Title="";Detail="";}
 }
 public class Profile {
  public string Name {get;set;} public string Mission {get;set;} public string Region {get;set;}
  public string Notes {get;set;} public List<Item> Objectives {get;set;} public List<Item> Collectibles {get;set;}
  public long TrackedSeconds {get;set;}
  public Profile(){Name="";Mission="";Region="";Notes="";Objectives=new List<Item>();Collectibles=new List<Item>();}
 }
 public class Settings {
  public string Display {get;set;} public bool Topmost {get;set;} public bool AutoFollow {get;set;} public bool AutoGuide {get;set;} public bool AutoUpdate {get;set;} 
  public bool SpoilerSafe {get;set;} public bool AchievementListView {get;set;} public bool LibraryAllGames {get;set;} public bool LibraryCases {get;set;} public string Selected {get;set;} public string SteamID {get;set;}
  public int PanelTransparency {get;set;} public bool LaunchFollowMigrated {get;set;} public string ThemeColor {get;set;} public string AnimatedTheme {get;set;} public bool ThemeMotionEnabled {get;set;} public bool ControllerEnabled {get;set;} public int VividLevel {get;set;} public bool Celebrations {get;set;} public bool StartupLogoEnabled {get;set;}
  public string NavigationPosition {get;set;} public bool NavigationHidden {get;set;}
  public string WidgetShortcut {get;set;} public bool WidgetShortcutConfirmed {get;set;} public bool WidgetFocusICue {get;set;}
  public Dictionary<string,Profile> Profiles {get;set;}
  public Dictionary<string,List<string>> AchievementPins {get;set;}
  public Settings(){NavigationPosition=DashboardDock.Top;NavigationHidden=false;AnimatedTheme=MotionTheme.Off;ThemeMotionEnabled=true;PanelTransparency=PanelAppearance.DefaultTransparency;ThemeColor=ThemePalette.DefaultHex;ControllerEnabled=true;VividLevel=1;Celebrations=true;StartupLogoEnabled=true;Display="";Topmost=true;AutoFollow=true;AutoGuide=true;AutoUpdate=true;SpoilerSafe=true;LibraryAllGames=false;LibraryCases=false;Selected="";SteamID="";WidgetShortcut=EdgeWidgetShortcut.Default;WidgetShortcutConfirmed=false;WidgetFocusICue=false;Profiles=new Dictionary<string,Profile>();AchievementPins=new Dictionary<string,List<string>>();}
 }
 // Trusted update channel: no API key, cookies, arbitrary mirrors or user-supplied URLs.
 static class ReleaseUpdater {
  public const string Current="5.5.21";
  public const string Repository="AeronationTV/AeroGuide";
  public const string ReleasesPage="https://github.com/"+Repository+"/releases";
  const string Api="https://api.github.com/repos/"+Repository+"/releases/latest";
  const long MaxAsset=32*1024*1024;
  internal const string UpgradeCode="{3A00871B-BD50-4E92-92D8-AC5A677C922A}";
  internal class Release {
   public string Tag,Url,Digest;public long Size;public Version Version;
  }
  internal class CheckResult {public Release Available;public string Message;}
  static Dictionary<string,object> Dict(object value){return value as Dictionary<string,object>;}
  static object Value(Dictionary<string,object> d,string key){object o;return d!=null&&d.TryGetValue(key,out o)?o:null;}
  static string Str(Dictionary<string,object> d,string key){return Convert.ToString(Value(d,key),CultureInfo.InvariantCulture)??"";}
  static bool GoodUri(Uri u){return u!=null&&u.Scheme=="https"&&u.IsDefaultPort&&String.IsNullOrEmpty(u.UserInfo);}
  internal static Release Parse(string json,Version current){
   var d=Dict(Store.Json().DeserializeObject(json));if(d==null)throw new InvalidDataException("Invalid release metadata.");
   // Ignore drafts, preview releases and nonstandard tags. Never downgrade.
   if(!(Value(d,"draft") is bool)||!(Value(d,"prerelease") is bool)||(bool)Value(d,"draft")||(bool)Value(d,"prerelease"))throw new InvalidDataException("Not a published stable release.");
   string tag=Str(d,"tag_name");Version ver;
   if(!Regex.IsMatch(tag,@"^v(0|[1-9]\d{0,3})\.(0|[1-9]\d{0,3})\.(0|[1-9]\d{0,3})$")||!Version.TryParse(tag.Substring(1),out ver))throw new InvalidDataException("Unsupported release version.");
   if(ver<=current)return null;
   if(ver.Major>255||ver.Minor>255||ver.Build>65535)throw new InvalidDataException("Unsupported Windows Installer version.");
   string packageName="AeroGuide_"+tag+"_Windows_x64.msi";
   var items=Value(d,"assets") as System.Collections.IEnumerable;Release found=null;
   if(items!=null)foreach(object item in items){
    var a=Dict(item);if(Str(a,"name")!=packageName)continue;
    string digest=Str(a,"digest"),url=Str(a,"browser_download_url");long size;Uri uri;
    string expected="https://github.com/"+Repository+"/releases/download/"+tag+"/"+packageName;
    if(found!=null||!Regex.IsMatch(digest,@"^sha256:[a-fA-F0-9]{64}$")||!Int64.TryParse(Str(a,"size"),out size)||size<1024||size>MaxAsset||Str(a,"state")!="uploaded"||!Uri.TryCreate(url,UriKind.Absolute,out uri)||!GoodUri(uri)||!String.Equals(uri.AbsoluteUri,expected,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Release installer has missing or invalid verification metadata.");
    found=new Release(){Tag=tag,Url=expected,Digest=digest.Substring(7).ToLowerInvariant(),Size=size,Version=ver};
   }
   if(found==null)throw new InvalidDataException("The release has no verified Windows Installer asset.");
   return found;
  }
  internal static bool IsDownloadHost(Uri uri){
   return GoodUri(uri)&&new[]{"github.com","release-assets.githubusercontent.com","objects.githubusercontent.com","github-releases.githubusercontent.com"}.Contains(uri.IdnHost,StringComparer.OrdinalIgnoreCase);
  }
  static HttpWebResponse Request(Uri uri,bool installer=false){
   if(installer?!IsDownloadHost(uri):!GoodUri(uri)||!uri.Host.Equals("api.github.com",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Unexpected update host.");
   ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
   var req=(HttpWebRequest)WebRequest.Create(uri);req.AllowAutoRedirect=false;req.Timeout=20000;req.ReadWriteTimeout=15000;
   req.UserAgent="AeroGuide/"+Current;req.Accept=installer?"application/octet-stream":"application/vnd.github+json";
   if(!installer)req.Headers["X-GitHub-Api-Version"]="2022-11-28";
   return (HttpWebResponse)req.GetResponse();
  }
  static void CopyBounded(Stream input,Stream output,long limit,DateTime deadline){
   byte[] buffer=new byte[32768];long total=0;int n;
   while((n=input.Read(buffer,0,buffer.Length))>0){total+=n;if(total>limit||DateTime.UtcNow>deadline)throw new IOException("Update download exceeded its limits.");output.Write(buffer,0,n);}
  }
  internal static CheckResult Check(){
   try{
    string json;using(HttpWebResponse resp=Request(new Uri(Api))){
     if((int)resp.StatusCode!=200||resp.ContentLength>2*1024*1024)throw new IOException("Unexpected GitHub response.");
     using(Stream input=resp.GetResponseStream())using(MemoryStream memory=new MemoryStream()){CopyBounded(input,memory,2*1024*1024,DateTime.UtcNow.AddSeconds(30));json=Encoding.UTF8.GetString(memory.ToArray());}
    }
    Release available=Parse(json,new Version(Current));return new CheckResult(){Available=available,Message=available==null?"AeroGuide v"+Current+" is up to date.":"Update "+available.Tag+" available."};
   }catch(WebException e){
    using(WebResponse resp=e.Response){if(resp is HttpWebResponse&&((HttpWebResponse)resp).StatusCode==HttpStatusCode.NotFound)return new CheckResult(){Message="No public AeroGuide release is available yet."};}
    return new CheckResult(){Message="Could not check updates. Try again when online."};
   }catch(Exception e){return new CheckResult(){Message="Update not available: "+e.Message};}
  }

  static bool Canonical(Release release){
   if(release==null||release.Version==null||release.Version<=new Version(Current)||release.Tag!="v"+release.Version.ToString(3)||release.Size<1024||release.Size>MaxAsset||!Regex.IsMatch(release.Digest??"",@"^[a-fA-F0-9]{64}$"))return false;
   return release.Url=="https://github.com/"+Repository+"/releases/download/"+release.Tag+"/AeroGuide_"+release.Tag+"_Windows_x64.msi";
  }
  // Read-only MSI metadata inspection. Does not invoke an installer or execute package actions.
  [DllImport("msi.dll",CharSet=CharSet.Unicode,EntryPoint="MsiOpenDatabaseW")]static extern uint MsiOpenDatabase(string file,IntPtr mode,out uint database);
  [DllImport("msi.dll",CharSet=CharSet.Unicode,EntryPoint="MsiDatabaseOpenViewW")]static extern uint MsiDatabaseOpenView(uint database,string query,out uint view);
  [DllImport("msi.dll")]static extern uint MsiViewExecute(uint view,uint record);
  [DllImport("msi.dll")]static extern uint MsiViewFetch(uint view,out uint record);
  [DllImport("msi.dll",CharSet=CharSet.Unicode,EntryPoint="MsiRecordGetStringW")]static extern uint MsiRecordGetString(uint record,uint field,StringBuilder text,ref uint length);
  [DllImport("msi.dll")]static extern uint MsiCloseHandle(uint handle);
  static void MsiOk(uint code){if(code!=0)throw new InvalidDataException("Could not read Windows Installer metadata ("+code+").");}
  static string MsiProperty(uint database,string property){
   uint view=0,record=0;
   try{
    MsiOk(MsiDatabaseOpenView(database,"SELECT `Value` FROM `Property` WHERE `Property` = '"+property+"'",out view));
    MsiOk(MsiViewExecute(view,0));
    uint result=MsiViewFetch(view,out record);if(result==259)return "";MsiOk(result);
    StringBuilder buffer=new StringBuilder(1024);uint length=(uint)buffer.Capacity;
    MsiOk(MsiRecordGetString(record,1,buffer,ref length));return buffer.ToString();
   }finally{if(record!=0)MsiCloseHandle(record);if(view!=0)MsiCloseHandle(view);}
  }
  internal static void VerifyInstaller(string path,Version version,long expectedSize,string digest){
   if(!Path.GetExtension(path).Equals(".msi",StringComparison.OrdinalIgnoreCase)||expectedSize<1024||expectedSize>MaxAsset||!Regex.IsMatch(digest??"",@"^[a-fA-F0-9]{64}$"))throw new InvalidDataException("Invalid installer metadata.");
   using(FileStream f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
    if(f.Length!=expectedSize)throw new InvalidDataException("Installer size did not match the published release.");
    byte[] magic=new byte[8];if(f.Read(magic,0,8)!=8||!magic.SequenceEqual(new byte[]{0xD0,0xCF,0x11,0xE0,0xA1,0xB1,0x1A,0xE1}))throw new InvalidDataException("Not a Windows Installer database.");
    f.Position=0;using(SHA256 sha=SHA256.Create()){
     string actual=BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");
     if(!actual.Equals(digest,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Installer SHA-256 does not match the published release.");
    }
   }
   uint db=0;try{
    MsiOk(MsiOpenDatabase(path,IntPtr.Zero,out db));
    if(MsiProperty(db,"ProductName")!="AeroGuide"||MsiProperty(db,"Manufacturer")!="AeronationTV"||!MsiProperty(db,"UpgradeCode").Equals(UpgradeCode,StringComparison.OrdinalIgnoreCase)||MsiProperty(db,"ProductVersion")!=version.ToString(3)||MsiProperty(db,"ALLUSERS")!="")
     throw new InvalidDataException("The package identity, version or per-user installation scope does not match AeroGuide.");
   }finally{if(db!=0)MsiCloseHandle(db);}
  }
  internal static string DownloadInstaller(Release release,Action<int> progress,CancellationToken cancel){
   if(!Canonical(release))throw new InvalidDataException("Unexpected installer release.");
   string directory=Path.Combine(Path.GetTempPath(),"AeroGuide-update-"+Guid.NewGuid().ToString("N"));
   Directory.CreateDirectory(directory);string path=Path.Combine(directory,"AeroGuide_"+release.Tag+"_Windows_x64.msi");
   bool complete=false;
   try{
    Uri uri=new Uri(release.Url);DateTime deadline=DateTime.UtcNow.AddMinutes(3);
    for(int hop=0;hop<6;hop++){
     cancel.ThrowIfCancellationRequested();
     using(HttpWebResponse resp=Request(uri,true)){
      int code=(int)resp.StatusCode;
      if(code>=300&&code<400){
       Uri next;if(!Uri.TryCreate(uri,resp.Headers["Location"],out next)||!IsDownloadHost(next))throw new InvalidDataException("Unsafe installer redirect.");
       uri=next;continue;
      }
      if(code!=200||(resp.ContentLength>=0&&resp.ContentLength!=release.Size))throw new IOException("Unexpected installer size.");
      using(Stream input=resp.GetResponseStream())using(FileStream output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
       byte[] buffer=new byte[32768];int count;long total=0;int last=-1;
       while((count=input.Read(buffer,0,buffer.Length))>0){
        cancel.ThrowIfCancellationRequested();total+=count;
        if(total>release.Size||DateTime.UtcNow>deadline)throw new IOException("Installer download exceeded its limits.");
        output.Write(buffer,0,count);int percent=(int)(total*100/release.Size);
        if(progress!=null&&percent!=last){last=percent;progress(percent);}
       }
       if(total!=release.Size)throw new IOException("Incomplete installer download.");output.Flush(true);
      }
      cancel.ThrowIfCancellationRequested();VerifyInstaller(path,release.Version,release.Size,release.Digest);complete=true;return path;
     }
    }
    throw new IOException("Too many installer redirects.");
   }finally{if(!complete)try{if(File.Exists(path))File.Delete(path);Directory.Delete(directory,false);}catch{}}
  }
  // Windows Attachment Services enforces normal attachment policy, prompts, and
  // malware scanning. Never fall back to an unmarked file or a silent launch.
  [ComImport,Guid("73DB1241-1E85-4581-8E4F-A81E1D0F8C57"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IAttachmentExecute {
   [PreserveSig]int SetClientTitle([MarshalAs(UnmanagedType.LPWStr)]string title);
   [PreserveSig]int SetClientGuid(ref Guid guid);
   [PreserveSig]int SetLocalPath([MarshalAs(UnmanagedType.LPWStr)]string path);
   [PreserveSig]int SetFileName([MarshalAs(UnmanagedType.LPWStr)]string name);
   [PreserveSig]int SetSource([MarshalAs(UnmanagedType.LPWStr)]string source);
   [PreserveSig]int SetReferrer([MarshalAs(UnmanagedType.LPWStr)]string referrer);
   [PreserveSig]int CheckPolicy();
   [PreserveSig]int Prompt(IntPtr hwnd,int prompt,out int action);
   [PreserveSig]int Save();
   [PreserveSig]int Execute(IntPtr hwnd,[MarshalAs(UnmanagedType.LPWStr)]string verb,out IntPtr process);
   [PreserveSig]int SaveWithUI(IntPtr hwnd);
   [PreserveSig]int ClearClientState();
  }
  [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
  static void AttachmentOk(int hr){if(hr!=0)throw new InvalidOperationException("Windows did not approve the installer operation (0x"+hr.ToString("X8")+"). No update was installed.");}
  internal static void LaunchInstaller(string path,Release release,IntPtr owner){
   if(!Canonical(release))throw new InvalidDataException("Unexpected installer release.");
   VerifyInstaller(path,release.Version,release.Size,release.Digest);
   object service=null;IntPtr process=IntPtr.Zero;
   try{
    service=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("4125DD96-E03A-4103-8F70-E0597D803B9C"),true));
    var attachment=(IAttachmentExecute)service;
    Guid client=new Guid("CC6C10E7-00EA-405E-9922-6402F257DB3E");
    AttachmentOk(attachment.SetClientGuid(ref client));AttachmentOk(attachment.SetClientTitle("AeroGuide update"));
    AttachmentOk(attachment.SetLocalPath(path));AttachmentOk(attachment.SetSource(release.Url));AttachmentOk(attachment.SetReferrer(ReleasesPage));
    // CheckPolicy may recommend a prompt; a negative HRESULT always means stop.
    int policy=attachment.CheckPolicy();if(policy<0)AttachmentOk(policy);
    AttachmentOk(attachment.SaveWithUI(owner));
    // Attachment Services may delete or change a rejected file. Never launch it.
    VerifyInstaller(path,release.Version,release.Size,release.Digest);
    AttachmentOk(attachment.Execute(owner,null,out process));
   }finally{if(process!=IntPtr.Zero)CloseHandle(process);if(service!=null)Marshal.FinalReleaseComObject(service);}
  }

 }
 public class Game {
  public string Id, Name, Folder;public bool Owned;
  public bool Installed{get{return !String.IsNullOrEmpty(Folder);}}
  public Game(string id,string name,string folder,bool owned=false){Id=id;Name=name;Folder=folder;Owned=owned;}
 }
 // Read-only owned-games integration. A local manifest is evidence of
 // installation, not license ownership; the account API is a separate source.
 static class SteamLibraryCatalog {
  internal static string OwnedRequest(string key,string steamId){
   if(!Regex.IsMatch(key??"",@"^[A-Fa-f0-9]{32}$")||!Regex.IsMatch(steamId??"", @"^\d{17}$"))throw new InvalidOperationException("Connect a Steam account first.");
   var input=new Dictionary<string,object>{{"steamid",UInt64.Parse(steamId,CultureInfo.InvariantCulture)},{"include_appinfo",true},{"include_played_free_games",true}};
   return "https://api.steampowered.com/IPlayerService/GetOwnedGames/v1/?key="+Uri.EscapeDataString(key)+"&input_json="+Uri.EscapeDataString(Store.Json().Serialize(input));
  }
  static string Field(Dictionary<string,object> obj,string key){
   object value;return obj!=null&&obj.TryGetValue(key,out value)&&value!=null?Convert.ToString(value,CultureInfo.InvariantCulture):"";
  }
  internal static List<Game> ParseOwned(Dictionary<string,object> root){
   object response;var data=root!=null&&root.TryGetValue("response",out response)?response as Dictionary<string,object>:null;
   int count;
   if(data==null||!Int32.TryParse(Field(data,"game_count"),NumberStyles.None,CultureInfo.InvariantCulture,out count)||count<0)
    throw new InvalidDataException("Steam did not expose the account library. Check Game details privacy and the Web API key.");
   object raw;var games=data.TryGetValue("games",out raw)&&!(raw is string)?raw as System.Collections.IEnumerable:null;
   if(count>0&&games==null)throw new InvalidDataException("Steam returned an incomplete owned-games response.");
   var result=new Dictionary<string,Game>(StringComparer.Ordinal);
   if(games!=null)foreach(object entry in games){
    var item=entry as Dictionary<string,object>;uint appId;
    if(item==null||!UInt32.TryParse(Field(item,"appid"),NumberStyles.None,CultureInfo.InvariantCulture,out appId)||appId==0)continue;
    string id=appId.ToString(CultureInfo.InvariantCulture),name=Field(item,"name").Trim();
    if(id=="228980")continue; // Steamworks Common Redistributables, not a game case.
    if(String.IsNullOrWhiteSpace(name))name="Steam app "+id;
    result[id]=new Game(id,name,"",true);
   }
   if(count>0&&result.Count==0&&games!=null){
    // A result with only the excluded redistributable is a valid empty collection.
    bool onlyRedistributable=games.Cast<object>().All(entry=>Field(entry as Dictionary<string,object>,"appid")=="228980");
    if(!onlyRedistributable||!games.Cast<object>().Any())throw new InvalidDataException("Steam returned no valid game records.");
   }
   return result.Values.OrderBy(g=>g.Name,StringComparer.CurrentCultureIgnoreCase).ThenBy(g=>g.Id,StringComparer.Ordinal).ToList();
  }
  internal static List<Game> Build(IEnumerable<Game> installed,IEnumerable<Game> owned,IEnumerable<Game> saved,bool all,string query){
   var result=new Dictionary<string,Game>(StringComparer.Ordinal);
   if(all){
    foreach(Game g in saved??Enumerable.Empty<Game>())if(g!=null&&!String.IsNullOrWhiteSpace(g.Id)&&g.Id!="228980")result[g.Id]=new Game(g.Id,g.Name??g.Id,"");
    foreach(Game g in owned??Enumerable.Empty<Game>())if(g!=null&&!String.IsNullOrWhiteSpace(g.Id)&&g.Id!="228980")result[g.Id]=new Game(g.Id,g.Name??g.Id,"",true);
   }
   foreach(Game g in installed??Enumerable.Empty<Game>()){
    if(g==null||!g.Installed||String.IsNullOrWhiteSpace(g.Id)||g.Id=="228980")continue;
    Game previously;bool isOwned=result.TryGetValue(g.Id,out previously)&&previously.Owned;
    result[g.Id]=new Game(g.Id,g.Name??g.Id,g.Folder,isOwned);
   }
   string term=(query??"").Trim();
   return result.Values.Where(g=>term==""||g.Name.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0||g.Id.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)
    .OrderBy(g=>g.Name,StringComparer.CurrentCultureIgnoreCase).ThenBy(g=>g.Id,StringComparer.Ordinal).ToList();
  }
  internal static string GameStatus(Game game,string running){
   if(game==null)return "";if(game.Installed&&game.Id==running)return "Running";
   return game.Installed?"Installed":game.Owned?"Not installed":"Saved profile";
  }
 }
 public class ScanResult { public List<Game> Games=new List<Game>(); public List<string> RunningGames=new List<string>(); public string Running=""; public string Root=""; }
 // Registry is the primary launch signal; process snapshots are a fallback.
 // Repeated scans never steal a manually browsed selection. A launch is an event.
 static class PanelAppearance {
  internal const int DefaultTransparency=19,MaxTransparency=100;
  internal static int Normalize(int value){return Math.Max(0,Math.Min(MaxTransparency,value));}
  internal static int Alpha(int value){return (int)Math.Round(255*(100-Normalize(value))/100.0);}
  internal static Color Muted(int value){return ArtworkScene.Mix(ColorTranslator.FromHtml("#9BAFBE"),ColorTranslator.FromHtml("#F1F7FA"),Math.Min(0.90f,Math.Max(0,Normalize(value)-DefaultTransparency)*0.014f));}
  internal static int ShadowAlpha(int value){return Math.Min(235,Math.Max(0,Normalize(value)-40)*7);}
  internal const int BorderlessFrom=80;
  internal static bool ShowBorder(int value){return Normalize(value)<BorderlessFrom;}
  internal static void DrawBorder(Graphics g,Color color,GraphicsPath path,float scale,int transparency){
   if(!ShowBorder(transparency))return;
   using(Pen pen=new Pen(color,CompactPanelLayout.Hairline(scale)))g.DrawPath(pen,path);
  }
 }
 sealed class GameLaunchState {
  internal string ActiveId{get;private set;}
  internal string RegistryId{get;private set;}
  internal int Revision{get;private set;}
  string appliedRegistry="";long clearedAt=-1;bool relaunch;
  HashSet<string> previousProcesses=new HashSet<string>();
  internal GameLaunchState(){ActiveId=RegistryId="";}
  internal static string Normalize(string value){uint id;return UInt32.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out id)&&id!=0&&id!=228980?id.ToString(CultureInfo.InvariantCulture):"";}
  // Returns true on a launch, even when a game was closed/reopened with the same ID.
  internal bool ObserveRegistry(string raw,bool known,long now){
   string id=Normalize(raw);
   if(id!=RegistryId){
    Revision++;RegistryId=id;
    if(id==""){clearedAt=now;relaunch=false;return false;}
    relaunch=clearedAt>=0&&now-clearedAt>=500;
    clearedAt=-1;
   }
   if(id==""||!known)return false;
   bool changed=id!=ActiveId||relaunch;
   // A temporarily unknown ID can be resolved by a fresh catalog scan.
   if(id==appliedRegistry&&!changed)return false;
   ActiveId=id;appliedRegistry=id;relaunch=false;return changed;
  }
  internal bool ObserveProcesses(IEnumerable<string> games,string preferred,int revision,long now){
   if(revision!=Revision)return false;
   var current=new HashSet<string>(games.Where(x=>Normalize(x)!=""));
   var added=current.Where(x=>!previousProcesses.Contains(x)).ToList();
   previousProcesses=current;
   // Known Steam registry changes win rather than foreground-window changes.
   if(RegistryId!=""&&RegistryId==ActiveId)return false;
   if(RegistryId==""&&clearedAt>=0&&now-clearedAt<500)return false;
   string next=added.Contains(preferred)?preferred:added.FirstOrDefault();
   if(next==null)next=current.Contains(ActiveId)?ActiveId:current.Contains(preferred)?preferred:current.FirstOrDefault()??"";
   if(next==ActiveId)return false;
   ActiveId=next;return next!="";
  }
  internal static void Migrate(Settings settings){
   // Old manual selection silently turned follow off. Enable once; subsequent
   // explicit user preferences are respected.
   if(!settings.LaunchFollowMigrated){settings.AutoFollow=true;settings.LaunchFollowMigrated=true;}
   settings.PanelTransparency=PanelAppearance.Normalize(settings.PanelTransparency);
  }
 }
 public class Achievement {public string ApiName, Name, Detail, Icon, IconGray; public bool Done,Hidden,HiddenKnown,Unavailable;public long UnlockTime;}
 // Pins use durable Steam API names instead of display labels or list indices.
 enum AchievementPinResult { Invalid,Added,Removed,Full }
 static class AchievementPinStore {
  internal const int Limit=3;
  internal static bool ValidName(string name){return !String.IsNullOrWhiteSpace(name)&&name.Length<=512;}
  internal static List<string> Names(Settings settings,string game){
   List<string> values;
   if(settings==null||String.IsNullOrEmpty(game)||settings.AchievementPins==null||!settings.AchievementPins.TryGetValue(game,out values)||values==null)return new List<string>();
   return values.Where(ValidName).Distinct(StringComparer.OrdinalIgnoreCase).Take(Limit).ToList();
  }
  internal static AchievementPinResult Toggle(Settings settings,string game,string api){
   if(settings==null||String.IsNullOrEmpty(game)||!ValidName(api))return AchievementPinResult.Invalid;
   var list=Names(settings,game);int index=list.FindIndex(x=>String.Equals(x,api,StringComparison.OrdinalIgnoreCase));
   AchievementPinResult result;
   if(index>=0){list.RemoveAt(index);result=AchievementPinResult.Removed;}
   else if(list.Count>=Limit)return AchievementPinResult.Full;
   else{list.Add(api);result=AchievementPinResult.Added;}
   if(settings.AchievementPins==null)settings.AchievementPins=new Dictionary<string,List<string>>();
   if(list.Count==0)settings.AchievementPins.Remove(game);else settings.AchievementPins[game]=list;
   return result;
  }
  internal static bool Contains(IList<string> pins,string api){return pins.Any(x=>String.Equals(x,api,StringComparison.OrdinalIgnoreCase));}
  internal static List<Achievement> Resolve(IList<string> pins,IEnumerable<Achievement> all){
   var result=new List<Achievement>();
   foreach(string id in pins){
    var found=all.FirstOrDefault(a=>a!=null&&String.Equals(a.ApiName,id,StringComparison.OrdinalIgnoreCase));
    // Keep saved goals removable even if a temporary Steam response omits an entry.
    result.Add(found??new Achievement(){ApiName=id,Name="Pinned achievement unavailable",Detail="Steam has not supplied this achievement yet. Try syncing again.",HiddenKnown=true,Unavailable=true});
   }
   return result;
  }
  internal static List<Achievement> Remaining(IList<string> pins,IEnumerable<Achievement> all,string filter){
   return all.Where(a=>a!=null&&!Contains(pins,a.ApiName)&&(filter=="All"||filter=="Locked"&&!a.Done||filter=="Unlocked"&&a.Done)).ToList();
  }
  internal static int PageCount(int count,int capacity){return capacity<=0?1:Math.Max(1,(count+capacity-1)/capacity);}
 }
 static class AchievementVisibility {
  internal static bool Protected(Achievement a,bool spoilerSafe){return spoilerSafe&&!a.Done&&(!a.HiddenKnown||a.Hidden);}
  internal static string Title(Achievement a,bool spoilerSafe){return Protected(a,spoilerSafe)?"Hidden achievement":String.IsNullOrWhiteSpace(a.Name)?a.ApiName:a.Name;}
  internal static string Detail(Achievement a,bool spoilerSafe){return Protected(a,spoilerSafe)?"Spoiler protected":String.IsNullOrWhiteSpace(a.Detail)?"No description provided by Steam.":a.Detail;}
 }
 // One accordion per view. Re-targeting is continuous: the old detail contracts
 // while the new detail expands, with a combined height budget of one dropdown.
 sealed class AchievementAccordion {
  internal const double Duration=.24;
  readonly Dictionary<string,float> from=new Dictionary<string,float>(StringComparer.OrdinalIgnoreCase);
  internal string Target{get;private set;}
  internal bool Running{get;private set;}
  double started;
  internal AchievementAccordion(){Reset();}
  internal void Reset(){Target="";Running=false;from.Clear();}
  internal float Progress(string key,double now){
   if(String.IsNullOrEmpty(key))return 0;
   float destination=String.Equals(Target,key,StringComparison.OrdinalIgnoreCase)?1:0;
   if(!Running)return destination;
   float initial;from.TryGetValue(key,out initial);float t=MotionTiming.Smooth((now-started)/Duration);
   return Math.Max(0,Math.Min(1,initial+(destination-initial)*t));
  }
  internal void Toggle(string key,double now){
   if(String.IsNullOrEmpty(key))return;
   var keys=from.Keys.Concat(new[]{Target}).Where(x=>!String.IsNullOrEmpty(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
   var positions=keys.Select(x=>new KeyValuePair<string,float>(x,Progress(x,now))).ToArray();
   from.Clear();foreach(var p in positions)if(p.Value>.00001f)from[p.Key]=p.Value;
   Target=String.Equals(Target,key,StringComparison.OrdinalIgnoreCase)?"":key;
   started=now;Running=true;
  }
  internal bool Advance(double now){
   if(!Running)return false;
   if(now-started>=Duration){from.Clear();Running=false;}
   return true; // includes final repaint so no last-frame residue
  }
 }
 static class AchievementDropdownLayout {
  internal const float CompactRow=25,WideRow=33,Gap=3,CompactDetail=35,WideDetail=45;
  internal const float PinWidth=28,PagerWidth=56,TextSize=11;
  internal static readonly RectangleF Overview=new RectangleF(30,173,364,117);
  internal static readonly RectangleF Pinned=new RectangleF(30,170,280,117);
  internal static readonly RectangleF OverviewFooter=new RectangleF(30,291,364,28);
  internal static readonly RectangleF FullFooter=new RectangleF(30,291,1219,28);
  internal static RectangleF Browse(int col){return new RectangleF(320+313*col,170,303,116);}
  internal struct Entry {internal RectangleF Row,Detail;internal float Progress;}
  internal static List<Entry> Rows(RectangleF bounds,IList<float> progress,bool compact){
   var layout=new List<Entry>();float y=bounds.Top,row=compact?CompactRow:WideRow,detail=compact?CompactDetail:WideDetail;
   double demand=progress.Sum(p=>(double)Math.Max(0,Math.Min(1,p)));
   float budget=Math.Max(0,bounds.Height-progress.Count*row-Math.Max(0,progress.Count-1)*Gap-1);
   float available=(float)Math.Min(detail,demand>0?budget/demand:detail);
   foreach(float p in progress){
    float blend=Math.Max(0,Math.Min(1,p));
    var header=new RectangleF(bounds.X,y,bounds.Width,row);float height=available*blend;
    var entry=new Entry(){Row=header,Detail=new RectangleF(bounds.X,header.Bottom,bounds.Width,height),Progress=blend};
    layout.Add(entry);y=entry.Detail.Bottom+Gap;
   }
   return layout;
  }
  internal static RectangleF Pin(RectangleF row){return new RectangleF(row.Right-PinWidth,row.Top,PinWidth,row.Height);}
  internal static RectangleF Toggle(RectangleF row){return new RectangleF(row.X,row.Y,row.Width-PinWidth,row.Height);}
  internal static RectangleF PreviousDetail(RectangleF full){return new RectangleF(full.Right-PagerWidth+3,full.Bottom-25,23,23);}
  internal static RectangleF NextDetail(RectangleF full){return new RectangleF(full.Right-26,full.Bottom-25,23,23);}
 }
 // A virtualized, continuously scrolling achievement list. Layout coordinates
 // are relative to content, and only intersecting rows are painted/hit-tested.
 static class AchievementScrollLayout {
  internal const float RailWidth=24,DragThreshold=4;
  internal static RectangleF Viewport(bool overview){return overview?AchievementDropdownLayout.Overview:new RectangleF(320,170,929,117);}
  internal static RectangleF RowsArea(RectangleF viewport){return new RectangleF(viewport.X,viewport.Y,viewport.Width-RailWidth-3,viewport.Height);}
  internal static RectangleF Rail(RectangleF viewport){return new RectangleF(viewport.Right-RailWidth,viewport.Y+1,RailWidth,viewport.Height-2);}
  internal static List<AchievementDropdownLayout.Entry> Rows(RectangleF viewport,IList<float> progress,bool compact,out float total){
   RectangleF content=RowsArea(viewport);float y=0,row=compact?AchievementDropdownLayout.CompactRow:AchievementDropdownLayout.WideRow,detail=compact?AchievementDropdownLayout.CompactDetail:AchievementDropdownLayout.WideDetail;
   var result=new List<AchievementDropdownLayout.Entry>(progress.Count);
   foreach(float p in progress){
    float blend=Math.Max(0,Math.Min(1,p));
    var header=new RectangleF(content.X,y,content.Width,row);
    var entry=new AchievementDropdownLayout.Entry(){Row=header,Detail=new RectangleF(content.X,header.Bottom,content.Width,detail*blend),Progress=blend};
    result.Add(entry);y=entry.Detail.Bottom+AchievementDropdownLayout.Gap;
   }
   total=progress.Count==0?0:y-AchievementDropdownLayout.Gap;return result;
  }
  internal static AchievementDropdownLayout.Entry OnScreen(AchievementDropdownLayout.Entry entry,RectangleF viewport,double scroll){
   float dy=viewport.Top-(float)scroll;entry.Row.Offset(0,dy);entry.Detail.Offset(0,dy);return entry;
  }
  internal static RectangleF HitClip(RectangleF hit,RectangleF viewport){return RectangleF.Intersect(hit,RowsArea(viewport));}
  internal static bool Visible(AchievementDropdownLayout.Entry entry,RectangleF viewport){return entry.Row.IntersectsWith(viewport)||entry.Detail.Height>0&&entry.Detail.IntersectsWith(viewport);}
  internal static RectangleF Thumb(RectangleF rail,double content,double viewport,double position){
   double range=Math.Max(0,content-viewport);
   float h=range<=0?rail.Height:(float)Math.Min(rail.Height,Math.Max(22,rail.Height*viewport/content));
   double fraction=range<=0?0:Math.Max(0,Math.Min(1,position/range));
   return new RectangleF(rail.X,rail.Y+(rail.Height-h)*(float)fraction,rail.Width,h);
  }
  internal static double ThumbPosition(RectangleF rail,float thumbHeight,double maximum,float thumbTop){
   return rail.Height<=thumbHeight||maximum<=0?0:Math.Max(0,Math.Min(maximum,(thumbTop-rail.Top)/(rail.Height-thumbHeight)*maximum));
  }
  internal static bool Dragged(PointF down,PointF now){return Math.Abs(now.Y-down.Y)>DragThreshold||Math.Abs(now.X-down.X)>DragThreshold+2;}
 }
 sealed class AchievementScrollMotion {
  double position,target,velocity,maximum;
  internal double Position{get{return position;}}
  internal double Target{get{return target;}}
  internal double Maximum{get{return maximum;}}
  internal bool Moving{get{return Math.Abs(position-target)>.001||Math.Abs(velocity)>.025;}}
  double Clamp(double x){return Math.Max(0,Math.Min(maximum,x));}
  internal void Reset(){position=target=velocity=maximum=0;}
  internal void Bounds(double maximumOffset){
   maximum=Math.Max(0,maximumOffset);double bounded=Clamp(position);
   if(bounded!=position)velocity=0;position=bounded;target=Clamp(target);
   if(position==target)velocity=0;
  }
  internal void Jump(double offset){position=target=Clamp(offset);velocity=0;}
  internal void To(double offset){target=Clamp(offset);if(Math.Abs(position-target)<.001){position=target;velocity=0;}}
  internal void By(double delta){To(target+delta);}
  internal void Fling(double speed){
   speed=Math.Max(-1600,Math.Min(1600,speed));To(position+Math.Max(-145,Math.Min(145,speed*.18)));
   velocity=(target-position)*speed>0?speed:0;
  }
  internal void Reveal(double top,double bottom,double viewport){
   double next=target;
   if(top<next)next=top;else if(bottom>next+viewport)next=bottom-viewport;
   To(next);
  }
  internal bool Advance(double seconds){
   if(!Moving)return false;
   double before=position;MotionTiming.Settle(ref position,ref velocity,target,seconds);
   double bounded=Clamp(position);if(bounded!=position)velocity=0;position=bounded;
   return before!=position||Moving;
  }
 }
 sealed class AchievementScrollGesture {
  internal bool Active{get;private set;}
  internal bool Moved{get;private set;}
  internal bool Thumb{get;private set;}
  internal PointF Down{get;private set;}
  internal PointF Last{get;private set;}
  internal double LastTime{get;private set;}
  internal double Speed{get;private set;}
  internal double StartOffset{get;private set;}
  internal float ThumbGrab{get;private set;}
  internal string Key{get;private set;}
  internal void Begin(PointF point,double time,double offset,bool thumb,float grab,string key){
   Active=true;Moved=thumb;Thumb=thumb;Down=Last=point;LastTime=time;Speed=0;StartOffset=offset;ThumbGrab=grab;Key=key;
  }
  internal void Move(PointF point,double time){
   if(!Active)return;
   if(AchievementScrollLayout.Dragged(Down,point))Moved=true;
   double elapsed=Math.Max(.008,time-LastTime),instant=(Last.Y-point.Y)/elapsed;
   double alpha=1-Math.Exp(-elapsed*32);Speed+=(instant-Speed)*alpha;
   Last=point;LastTime=time;
  }
  internal bool Tap(PointF point){return Active&&!Thumb&&!Moved&&!AchievementScrollLayout.Dragged(Down,point);}
  internal double ReleaseSpeed(double now){return Active&&!Thumb&&Moved&&now-LastTime<.14?Speed:0;}
  internal void Cancel(){Active=Moved=Thumb=false;Key=null;Speed=0;}
 }
 static class AchievementDescriptionPages {
  // GDI+ measures the same font and rectangle used by the detail renderer.
  // Page long/localized descriptions rather than silently truncating them.
  internal static List<string> Split(string text,float width,float height){
   text=text??"";var pages=new List<string>();
   if(text.Length==0){pages.Add("");return pages;}
   using(var bitmap=new Bitmap(2,2))using(var g=Graphics.FromImage(bitmap))
   using(var f=new Font("Segoe UI",AchievementDropdownLayout.TextSize,FontStyle.Regular,GraphicsUnit.Pixel))
   using(var fmt=new StringFormat()){
    fmt.FormatFlags=StringFormatFlags.LineLimit;fmt.Trimming=StringTrimming.None;
    int offset=0;
    while(offset<text.Length){
     string remainder=text.Substring(offset);int chars,lines;
     g.MeasureString(remainder,f,new SizeF(Math.Max(1,width),Math.Max(1,height)),fmt,out chars,out lines);
     chars=Math.Max(1,Math.Min(remainder.Length,chars));
     // Never leave a UTF-16 surrogate half on a different page.
     if(chars<remainder.Length&&Char.IsHighSurrogate(remainder[chars-1])&&Char.IsLowSurrogate(remainder[chars])){if(chars==1)chars=2;else chars--;}
     pages.Add(remainder.Substring(0,chars));offset+=chars;
    }
   }
   return pages;
  }
 }

 // Track only explicitly reported Steam player states. First observation of
 // each API name is a baseline, not an unlock; successful prior unlocks
 // remain known across partial/stale responses for the same account session.
 sealed class AchievementUnlockTracker {
  readonly Dictionary<string,Dictionary<string,bool>> games=new Dictionary<string,Dictionary<string,bool>>(StringComparer.Ordinal);
  internal const int RunningInterval=10,VisibleInterval=20,IdleInterval=300;
  internal static int Cadence(bool playing,bool panelVisible){return playing?RunningInterval:panelVisible?VisibleInterval:IdleInterval;}
  internal List<Achievement> Observe(string gameId,IEnumerable<Achievement> reported){return ObserveCore(gameId,reported,false,false,0,0);}
  internal List<Achievement> ObserveLocal(string gameId,IEnumerable<Achievement> reported,bool first,long started,long now){return ObserveCore(gameId,reported,true,first,started,now);}
  List<Achievement> ObserveCore(string gameId,IEnumerable<Achievement> reported,bool local,bool first,long started,long now){
   var earned=new List<Achievement>();
   if(String.IsNullOrEmpty(gameId)||reported==null)return earned;
   Dictionary<string,bool> state;
   if(!games.TryGetValue(gameId,out state)){state=new Dictionary<string,bool>(StringComparer.OrdinalIgnoreCase);games[gameId]=state;}
   foreach(var entry in reported.Where(a=>a!=null&&!String.IsNullOrWhiteSpace(a.ApiName)).GroupBy(a=>a.ApiName,StringComparer.OrdinalIgnoreCase)){
    Achievement latest=entry.FirstOrDefault(a=>a.Done)??entry.First();
    bool seen;bool known=state.TryGetValue(latest.ApiName,out seen);
    bool recent=latest.UnlockTime>0&&latest.UnlockTime>=started&&latest.UnlockTime<=now+5;
    if(latest.Done&&!(known&&seen)){
     if(!local&&known)earned.Add(latest);
     // The initial cache read is a silent baseline for old unlocks, but a
     // timestamp proving the unlock happened after monitoring began can
     // celebrate even if Steam just created its first stats file.
     else if(local&&(recent||(!first&&known&&latest.UnlockTime==0)))earned.Add(latest);
    }
    state[latest.ApiName]=(known&&seen)||latest.Done;
   }
   return earned;
  }
  internal void Clear(){games.Clear();}
 }
 // Presentation state is independent of the Steam polling thread. Pending
 // celebrations can wait briefly for the panel; an already seen animation is
 // never replayed on a tab change, selection change or account reconnect.
 sealed class AchievementCelebration {
  internal const double Duration=3.4,PendingLifetime=30;
  internal string GameId{get;private set;}
  internal List<Achievement> Earned{get;private set;}
  double detectedAt,startedAt=-1;
  internal bool Showing{get{return GameId!=null&&startedAt>=0;}}
  internal bool Pending{get{return GameId!=null;}}
  internal double Elapsed(double now){return Showing?Math.Max(0,now-startedAt):0;}
  internal void Begin(string gameId,List<Achievement> earned,double now){
   if(String.IsNullOrEmpty(gameId)||earned==null||earned.Count==0)return;
   if(GameId==gameId&&Earned!=null&&!Showing){
    Earned=Earned.Concat(earned).GroupBy(a=>a.ApiName,StringComparer.OrdinalIgnoreCase).Select(a=>a.First()).ToList();
   }else{GameId=gameId;Earned=new List<Achievement>(earned);}
   detectedAt=now;startedAt=-1;
  }
  internal bool Advance(string selected,bool visible,double now){
   if(!Pending)return false;
   if(selected!=GameId||(!Showing&&now-detectedAt>=PendingLifetime)||(Showing&&(!visible||Elapsed(now)>=Duration))){Clear();return false;}
   if(!Showing&&visible)startedAt=now;
   return true;
  }
  internal void Clear(){GameId=null;Earned=null;startedAt=-1;}
 }
 // Edge lighting uses only the existing panel bounds and game accent. The
 // softly animated rim is clipped to the panel, and a compact header toast
 // leaves progress bars, achievement rows, filters and buttons untouched.
 static class AchievementCelebrationArt {
  static readonly Color Gold=Color.FromArgb(255,209,105),Ink=Color.FromArgb(243,249,251);
  static float Clamp(double t){return (float)Math.Max(0,Math.Min(1,t));}
  static float Ease(double t){return MotionTiming.Smooth(t);}
  internal static float Visibility(double elapsed){return Ease(elapsed/.18)*Ease((AchievementCelebration.Duration-elapsed)/.52);}
  internal static RectangleF Card(RectangleF panel,double elapsed){
   float w=Math.Min(468,panel.Width-28);
   float y=panel.Y+10-8*(1-Ease(elapsed/.32))-3*(1-Ease((AchievementCelebration.Duration-elapsed)/.52));
   return new RectangleF(panel.X+14,y,w,70);
  }
  static GraphicsPath Round(RectangleF r,float radius){
   var p=new GraphicsPath();float d=radius*2;
   p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);
   p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
  }
  static Color Opacity(Color c,float alpha){return Color.FromArgb((int)Math.Round(255*Clamp(alpha)),c);}
  static Color Blend(Color a,Color b,float t){
   return Color.FromArgb((int)(a.R*(1-t)+b.R*t),(int)(a.G*(1-t)+b.G*t),(int)(a.B*(1-t)+b.B*t));
  }
  static void Text(Graphics g,string s,RectangleF r,float size,Color color,bool bold,bool wrap=false){
   using(var f=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
   using(var b=new SolidBrush(color))using(var fmt=new StringFormat()){
    fmt.LineAlignment=StringAlignment.Center;fmt.Trimming=StringTrimming.EllipsisCharacter;
    fmt.FormatFlags=wrap?0:StringFormatFlags.NoWrap;g.DrawString(s??"",f,b,r,fmt);
   }
  }
  // A directional color sweep travels along the continuous rounded outline.
  // Broad translucent passes form the inward bloom while the bright core
  // remains a thin rim; the normal panel border returns after the fade.
  internal static void EdgeLight(Graphics g,RectangleF panel,Color accent,double elapsed){
   float fade=Visibility(elapsed);if(fade<=0)return;
   float pulse=fade*(.84f+.16f*(float)Math.Sin(elapsed*4.7));
   Color warm=Blend(accent,Gold,.68f),cool=Blend(accent,Ink,.25f),glint=Blend(Gold,Ink,.68f);
   var rim=panel;rim.Inflate(-1.6f,-1.6f);
   using(var path=Round(rim,5.8f)){
    float[] widths={13f,8f,4.5f,2f};
    float[] strengths={.072f,.15f,.33f,.94f};
    for(int i=0;i<widths.Length;i++){
     float a=pulse*strengths[i];
     using(var gradient=new LinearGradientBrush(panel,Opacity(cool,a),Opacity(cool,a),(float)(elapsed*112-32))){
      gradient.InterpolationColors=new ColorBlend(){
       Colors=new[]{Opacity(cool,a),Opacity(warm,a),Opacity(glint,a),Opacity(accent,a),Opacity(cool,a)},
       Positions=new[]{0f,.30f,.48f,.65f,1f}};
      using(var pen=new Pen(gradient,widths[i])){pen.LineJoin=LineJoin.Round;g.DrawPath(pen,path);}
     }
    }
   }
  }
  internal static void Paint(Graphics g,RectangleF panel,Bitmap icon,string name,int earned,Color accent,double elapsed){
   if(elapsed<0||elapsed>=AchievementCelebration.Duration||panel.Width<180||panel.Height<100)return;
   float fade=Visibility(elapsed);if(fade<=0)return;
   RectangleF card=Card(panel,elapsed);GraphicsState saved=g.Save();
   try{
    using(var shape=Round(panel,6))g.SetClip(shape,CombineMode.Intersect);
    g.SmoothingMode=SmoothingMode.AntiAlias;
    EdgeLight(g,panel,accent,elapsed);
    // Subtle elevation, not a full-panel overlay. The heading/score area is
    // temporarily covered, but the progress bar and interactive list stay live.
    var shadow=card;shadow.Offset(0,2);
    using(var p=Round(shadow,9))using(var b=new SolidBrush(Opacity(Color.Black,.42f*fade)))g.FillPath(b,p);
    using(var p=Round(card,9)){
     Color top=Blend(Color.FromArgb(18,30,40),accent,.12f);
     using(var bg=new LinearGradientBrush(card,Opacity(top,fade),Opacity(Color.FromArgb(14,22,31),fade),0f))g.FillPath(bg,p);
     using(var outline=new Pen(Opacity(Blend(accent,Gold,.48f),.86f*fade),1.15f))g.DrawPath(outline,p);
    }
    float cx=card.X+37,cy=card.Top+card.Height/2;
    float settle=Clamp(elapsed/.32),size=43+3*(float)Math.Pow(Math.Sin(settle*Math.PI),2);
    var badge=new RectangleF(cx-size/2,cy-size/2,size,size);
    using(var ring=new Pen(Opacity(Gold,.9f*fade),1.4f)){var halo=badge;halo.Inflate(3,3);g.DrawEllipse(ring,halo);}
    using(var path=Round(badge,5)){
     using(var bg=new SolidBrush(Opacity(Color.FromArgb(30,68,55),fade)))g.FillPath(bg,path);
     GraphicsState clipped=g.Save();g.SetClip(path,CombineMode.Intersect);
     if(icon!=null){
      float f=Math.Min(badge.Width/icon.Width,badge.Height/icon.Height);
      var dest=new RectangleF(cx-icon.Width*f/2,cy-icon.Height*f/2,icon.Width*f,icon.Height*f);
      g.InterpolationMode=InterpolationMode.HighQualityBicubic;
      using(var attr=new System.Drawing.Imaging.ImageAttributes()){
       var m=new System.Drawing.Imaging.ColorMatrix();m.Matrix33=fade;attr.SetColorMatrix(m);
       g.DrawImage(icon,new[]{new PointF(dest.Left,dest.Top),new PointF(dest.Right,dest.Top),new PointF(dest.Left,dest.Bottom)},new RectangleF(0,0,icon.Width,icon.Height),GraphicsUnit.Pixel,attr);
      }
     }else using(var check=new Pen(Opacity(Gold,fade),3.2f)){check.StartCap=check.EndCap=LineCap.Round;g.DrawLines(check,new[]{new PointF(cx-9,cy),new PointF(cx-2,cy+7),new PointF(cx+11,cy-8)});}
     g.Restore(clipped);
    }
    float tx=card.X+70,tw=card.Right-tx-12;
    Text(g,earned==1?"ACHIEVEMENT UNLOCKED":earned+" ACHIEVEMENTS UNLOCKED",new RectangleF(tx,card.Y+7,tw,16),11,Opacity(Gold,fade),true);
    Text(g,name,new RectangleF(tx,card.Y+23,tw,card.Height-30),card.Width>400?18:16,Opacity(Ink,fade),true,true);
   }finally{g.Restore(saved);}
  }
 }
 public class LiveData {
  public string Mission {get;set;} public string Region {get;set;} public string Notes {get;set;}
  public List<Item> Objectives {get;set;} public List<Item> Collectibles {get;set;}
 }
 static class Steam {
  static string ReadReg(string key,string name){
   try {using(RegistryKey r=Registry.CurrentUser.OpenSubKey(key)){return r==null?"":Convert.ToString(r.GetValue(name,""),CultureInfo.InvariantCulture);}}catch{return "";}
  }
  internal static uint ActiveAccountId(){
   try{using(RegistryKey r=Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\ActiveProcess")){
    if(r!=null){object raw=r.GetValue("ActiveUser");return raw is int?unchecked((uint)(int)raw):raw==null?0:Convert.ToUInt32(raw);}
   }}catch{}
   return 0;
  }
  internal static string ReadRunningAppId(){
   foreach(string path in new[]{@"Software\Valve\Steam",@"Software\Valve\Steam\ActiveProcess"}){
    try{using(RegistryKey r=Registry.CurrentUser.OpenSubKey(path)){
     object raw=r==null?null:r.GetValue("RunningAppID");
     string value=raw is int?unchecked((uint)(int)raw).ToString(CultureInfo.InvariantCulture):Convert.ToString(raw,CultureInfo.InvariantCulture);
     string id=GameLaunchState.Normalize(value);if(id!="")return id;
    }}catch{}
   }
   return "";
  }
  public static string DetectSteamId(){
   try{using(RegistryKey r=Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\ActiveProcess")){
    if(r!=null){object raw=r.GetValue("ActiveUser");uint id=raw is int?unchecked((uint)(int)raw):Convert.ToUInt32(raw);if(id!=0)return (76561197960265728UL+id).ToString(CultureInfo.InvariantCulture);}
   }}catch{}
   try{string root=Root();if(root!=""){
    string data=File.ReadAllText(Path.Combine(root,"config","loginusers.vdf"));
    foreach(Match m in Regex.Matches(data,"\"(\\d{17})\"\\s*\\{([^{}]*)\\}",RegexOptions.Singleline)){if(Value(m.Groups[2].Value,"MostRecent")=="1")return m.Groups[1].Value;}
   }}catch{}
   return "";
  }
  static string Root(){
   string p=ReadReg(@"Software\Valve\Steam","SteamPath");
   if(Directory.Exists(p))return Path.GetFullPath(p);
   try {using(RegistryKey r=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam")) {if(r!=null){p=Convert.ToString(r.GetValue("InstallPath",""));if(Directory.Exists(p))return p;}}}catch{}
   p=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam");
   return Directory.Exists(p)?p:"";
  }
  public static string Value(string content,string key){
   Match m=Regex.Match(content,"\""+Regex.Escape(key)+"\"\\s+\"((?:\\\\.|[^\"\\\\])*)\"",RegexOptions.IgnoreCase);
   return m.Success?m.Groups[1].Value.Replace("\\\\","\\").Replace("\\\"","\""):"";
  }
  static string Norm(string p){try{return Path.GetFullPath(p).TrimEnd('\\','/');}catch{return "";}}
  public static ScanResult Scan(){
   ScanResult s=new ScanResult();s.Root=Root();if(s.Root=="")return s;
   HashSet<string> libs=new HashSet<string>(StringComparer.OrdinalIgnoreCase);libs.Add(s.Root);
   try{string x=File.ReadAllText(Path.Combine(s.Root,@"steamapps\libraryfolders.vdf"));
    foreach(Match m in Regex.Matches(x,"\"(?:path|[0-9]+)\"\\s+\"((?:\\\\.|[^\"\\\\])*)\"",RegexOptions.IgnoreCase)){
     string p=m.Groups[1].Value.Replace("\\\\","\\");if(Directory.Exists(Path.Combine(p,"steamapps")))libs.Add(p);
    }
   }catch{}
   Dictionary<string,Game> games=new Dictionary<string,Game>();
   foreach(string lib in libs){try{foreach(string f in Directory.GetFiles(Path.Combine(lib,"steamapps"),"appmanifest_*.acf")){
    try{string x=File.ReadAllText(f),id=Value(x,"appid"),name=Value(x,"name"),folder=Value(x,"installdir");
     if(Regex.IsMatch(id,@"^\d+$") && !String.IsNullOrWhiteSpace(name) && !String.IsNullOrWhiteSpace(folder))
       games[id]=new Game(id,name,Norm(Path.Combine(lib,@"steamapps\common",folder)));
    }catch{}
   }}catch{}}
   s.Games=games.Values.OrderBy(g=>g.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
   // Process fallback only; the UI observes Steam registry separately.
   // Prefer the foreground game executable, then a running game folder. Read-only OS process metadata.
   int foreground=0;try{GetWindowThreadProcessId(GetForegroundWindow(),out foreground);}catch{}
   string match="";foreach(Process p in Process.GetProcesses()){
    try{string path=ImagePath(p.Id);if(String.IsNullOrEmpty(path))continue;
     Game g=s.Games.FirstOrDefault(q=>q.Folder!=""&&path.StartsWith(q.Folder+"\\",StringComparison.OrdinalIgnoreCase));
     if(g!=null){if(!s.RunningGames.Contains(g.Id))s.RunningGames.Add(g.Id);if(p.Id==foreground)s.Running=g.Id;if(match=="")match=g.Id;}
    }catch{}finally{p.Dispose();}
   }
   if(s.Running=="")s.Running=match;
   return s;
  }
  static string ImagePath(int pid){
   IntPtr h=OpenProcess(0x1000,false,pid);if(h==IntPtr.Zero)return "";
   try{StringBuilder buf=new StringBuilder(32768);int size=buf.Capacity;return QueryFullProcessImageName(h,0,buf,ref size)?buf.ToString():"";}finally{CloseHandle(h);}
  }
  [DllImport("kernel32.dll",SetLastError=true)]static extern IntPtr OpenProcess(uint access,bool inherit,int pid);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool QueryFullProcessImageName(IntPtr handle,int flags,StringBuilder path,ref int size);
  [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr h);
  [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
 }
 static class Store {
  public static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AeroGuide");
  public static readonly string PathName=Path.Combine(Root,"profiles.json");
  public static readonly string KeyPath=Path.Combine(Root,"steam-key.dpapi");
  public static JavaScriptSerializer Json(){JavaScriptSerializer j=new JavaScriptSerializer();j.MaxJsonLength=16*1024*1024;return j;}
  public static Settings Load(){
   try{Settings s=Json().Deserialize<Settings>(File.ReadAllText(PathName));if(s!=null){if(s.Profiles==null)s.Profiles=new Dictionary<string,Profile>();foreach(Profile p in s.Profiles.Values)Normalize(p);return s;}}catch{
    try{Settings s=Json().Deserialize<Settings>(File.ReadAllText(PathName+".bak"));if(s!=null){if(s.Profiles==null)s.Profiles=new Dictionary<string,Profile>();foreach(Profile p in s.Profiles.Values)Normalize(p);return s;}}catch{}
   }
   return new Settings();
  }
  public static void Normalize(Profile p){if(p.Objectives==null)p.Objectives=new List<Item>();if(p.Collectibles==null)p.Collectibles=new List<Item>();p.Objectives=p.Objectives.Where(i=>i!=null).ToList();p.Collectibles=p.Collectibles.Where(i=>i!=null).ToList();}
  public static void Save(Settings s){Directory.CreateDirectory(Root);string temp=PathName+".tmp";File.WriteAllText(temp,Json().Serialize(s));if(File.Exists(PathName))File.Replace(temp,PathName,PathName+".bak");else File.Move(temp,PathName);}
 }
 static class Program {
  [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")]static extern bool SetProcessDpiAwarenessContext(IntPtr context);
  [STAThread]static void Main(string[] args){
   bool installedLaunch=UpdateCelebration.InstallerLaunch(args),updated=UpdateCelebration.HasPredecessor(args);
   bool fresh;using(Mutex mutex=new Mutex(true,"AeroGuide-v1-SingleInstance",out fresh)){
    // Windows Installer has finished its transaction; allow the closing old
    // instance a short time to release the normal single-instance mutex.
    if(!fresh&&installedLaunch){try{fresh=mutex.WaitOne(TimeSpan.FromSeconds(12));}catch(AbandonedMutexException){fresh=true;}}
    if(!fresh){if(!installedLaunch)MessageBox.Show("AeroGuide is already open.","AeroGuide");return;}
    try{try{if(!SetProcessDpiAwarenessContext(new IntPtr(-4)))SetProcessDPIAware();}catch{SetProcessDPIAware();}Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
     using(Dashboard dashboard=new Dashboard(installedLaunch,updated)){Application.Run(dashboard);}
    }catch(Exception e){MessageBox.Show(e.ToString(),"AeroGuide could not start",MessageBoxButtons.OK,MessageBoxIcon.Error);}
    finally{mutex.ReleaseMutex();}
   }

  }
 }
 class Artwork:IDisposable {
  public Bitmap Cover,Hero;public Color Accent;
  public void Dispose(){if(Cover!=null)Cover.Dispose();if(Hero!=null)Hero.Dispose();}
 }
 // A single panoramic artwork scene is composited once per selected game.
 // Repaint only the needed crop during the animated case-wheel updates.
 static class ThemePalette {
  internal const string DefaultHex="#0B1017";
  internal static readonly string[] Names={"Midnight","Ocean","Forest","Crimson","Violet","Amber","Slate","Rose"};
  internal static readonly string[] Colors={DefaultHex,"#092E49","#103B2A","#491B26","#35234F","#49341B","#343D4B","#48253F"};
  internal static string Normalize(string value){return Regex.IsMatch(value??"",@"^#[0-9a-fA-F]{6}$")?value.ToUpperInvariant():DefaultHex;}
  internal static string Hex(Color c){return String.Format(CultureInfo.InvariantCulture,"#{0:X2}{1:X2}{2:X2}",c.R,c.G,c.B);}
  internal static Color Choice(string value){return ColorTranslator.FromHtml(Normalize(value));}
  // Retain the chosen hue while limiting luminance of bright custom colors.
  // The selected color is persisted exactly; only its background tone is dimmed.
  internal static Color Fade(string value){
   Color c=Choice(value);
   double peak=Math.Max(c.R,Math.Max(c.G,c.B)),fraction=peak>88?88/peak:1;
   Color tone;
   do{
    tone=Color.FromArgb((int)Math.Round(c.R*fraction),(int)Math.Round(c.G*fraction),(int)Math.Round(c.B*fraction));
    if(0.2126*Linear(tone.R)+0.7152*Linear(tone.G)+0.0722*Linear(tone.B)<=0.043)break;
    fraction*=0.93;
   }while(fraction>0.01);
   return tone;
  }
  static double Linear(int channel){double x=channel/255.0;return x<=0.04045?x/12.92:Math.Pow((x+0.055)/1.055,2.4);}
  internal static Color Adjust(Color c,int channel,int step){
   int[] v={c.R,c.G,c.B};if(channel>=0&&channel<3)v[channel]=Math.Max(0,Math.Min(255,v[channel]+step));
   return Color.FromArgb(v[0],v[1],v[2]);
  }
 }
 // Two optional ambient UI styles. The game art is still the underlying scene;
 // animated light is a lightweight, bounded native GDI+ overlay.
 static class MotionTiming {
  internal const int FastFrame=16,MediumFrame=32,SlowFrame=48;
  internal static float Smooth(double t){t=Math.Max(0,Math.Min(1,t));return (float)(t*t*t*(t*(t*6-15)+10));}
  internal static double Delta(double seconds){return Math.Max(0,Math.Min(.12,seconds));}
  internal static float Envelope(double elapsed,double duration,double fadeIn,double fadeOut){
   return Smooth(elapsed/fadeIn)*Smooth((duration-elapsed)/fadeOut);
  }
  internal static Color Opacity(Color color,float opacity){return Color.FromArgb((int)Math.Round(color.A*Math.Max(0,Math.Min(1,opacity))),color);}
  internal static int FrameInterval(int prior,double paintMs){
   // Hysteresis avoids bouncing between frame rates near the budget.
   if(prior==SlowFrame)return paintMs<19?MediumFrame:SlowFrame;
   if(prior==MediumFrame)return paintMs>25?SlowFrame:paintMs<9?FastFrame:MediumFrame;
   return paintMs>25?SlowFrame:paintMs>12?MediumFrame:FastFrame;
  }
  // Closed-form critically damped motion. The same elapsed time produces
  // the same pose at different actual timer cadences, without overshoot.
  internal static bool Settle(ref double position,ref double velocity,double target,double seconds){
   double x=position-target;
   if(Math.Abs(x)<.0015&&Math.Abs(velocity)<.025){
    bool changed=position!=target||velocity!=0;position=target;velocity=0;return changed;
   }
   double dt=Delta(seconds);if(dt==0)return false;
   const double omega=16.0;
   double term=(velocity+omega*x)*dt,decay=Math.Exp(-omega*dt);
   double next=(x+term)*decay,v=(velocity-omega*term)*decay;
   if(x*next<=0||(Math.Abs(next)<.0015&&Math.Abs(v)<.025)){position=target;velocity=0;}
   else{position=target+next;velocity=v;}
   return true;
  }
  internal static float Focus(double distance){return 1-Smooth(Math.Abs(distance)/.72);}
 }
 // Short, time-based feedback: stable hit rectangles, compressed artwork, and
 // a moving selection rail. The same scheduler drives keyboard, pad and touch.
 sealed class ButtonFeedback {
  internal const double Duration=.23;
  readonly Dictionary<string,double> presses=new Dictionary<string,double>();
  internal void Press(string key,double now){
   // Repeated taps during the same release never snap the pressed pose back to zero.
   double prior;if(!presses.TryGetValue(key,out prior)||now-prior>=Duration)presses[key]=now;
  }
  internal void Restart(string key,double now){presses[key]=now;}
  internal void Clear(){presses.Clear();}
  internal float Progress(string key,double now){
   double start;return presses.TryGetValue(key,out start)?(float)Math.Max(0,Math.Min(1,(now-start)/Duration)):1;
  }
  internal bool Advance(double now){
   bool changed=presses.Count>0;
   foreach(string key in presses.Keys.ToArray())if(now-presses[key]>=Duration)presses.Remove(key);
   return changed;
  }
  internal bool Running{get{return presses.Count>0;}}
 }
 // Sample once per actually painted frame, not per expensive tab setup or
 // unrelated timer tick. A slow initial content paint cannot skip the sweep.
 sealed class ButtonPresentationClock {
  internal const double MaxFrameStep=.024;
  double value,lastWall;bool first=true;
  internal double Now{get{return value;}}
  internal void Start(){first=true;}
  internal void Present(double wall){
   if(first){first=false;lastWall=wall;return;}
   value+=Math.Max(0,Math.Min(MaxFrameStep,wall-lastWall));lastWall=wall;
  }
 }
 sealed class NavigationRail {
  internal const double Duration=.21;
  RectangleF from,to;double start;bool initialized;
  Dictionary<RectangleF,float> fromHighlights=new Dictionary<RectangleF,float>();
  internal void Select(RectangleF target,double now){
   if(!initialized){from=to=target;initialized=true;start=now-Duration;return;}
   if(to==target)return;
   // Crossfade the old and new faces. Retarget from the last visible color
   // values, even if the user moves through several tabs in one gesture.
   var next=new Dictionary<RectangleF,float>();
   foreach(RectangleF r in fromHighlights.Keys.Concat(new[]{to,target}).Distinct()){
    float h=Highlight(r,now);if(h>0)next[r]=h;
   }
   fromHighlights=next;from=Position(now);to=target;start=now;
  }
  internal float Highlight(RectangleF target,double now){
   float h;fromHighlights.TryGetValue(target,out h);
   float t=MotionTiming.Smooth((now-start)/Duration);
   return h+((target==to?1f:0f)-h)*t;
  }
  internal RectangleF Position(double now){
   float t=MotionTiming.Smooth((now-start)/Duration);
   return new RectangleF(from.X+(to.X-from.X)*t,from.Y+(to.Y-from.Y)*t,from.Width+(to.Width-from.Width)*t,from.Height+(to.Height-from.Height)*t);
  }
 }
 static class ButtonArt {
  internal static float PressDepth(float progress){return MotionTiming.Smooth(progress/.22)*MotionTiming.Smooth((1-progress)/.78);}
  internal static RectangleF Pose(RectangleF r,float progress){
   float depth=PressDepth(progress),dx=Math.Min(3,r.Width*.038f)*depth,dy=Math.Min(1.7f,r.Height*.065f)*depth;
   return new RectangleF(r.X+dx,r.Y+dy,r.Width-2*dx,r.Height-2*dy);
  }
  internal static GraphicsPath Face(RectangleF r){
   float c=Math.Min(5,Math.Min(r.Width,r.Height)*.22f);var p=new GraphicsPath();
   p.AddPolygon(new[]{new PointF(r.X+c,r.Y),new PointF(r.Right,r.Y),new PointF(r.Right,r.Bottom-c),new PointF(r.Right-c,r.Bottom),new PointF(r.X,r.Bottom),new PointF(r.X,r.Y+c)});
   return p;
  }
  internal static Color Top(Color surface,Color accent,bool primary){
   return ArtworkScene.Mix(ArtworkScene.Mix(Color.FromArgb(20,25,34),surface,.4f),primary?accent:Color.White,primary?.18f:.075f);
  }
  internal static void Paint(Graphics g,RectangleF bounds,Color surface,Color edge,Color accent,bool primary,float progress){
   Paint(g,bounds,surface,edge,accent,primary?1f:0f,progress);
  }
  internal static void Paint(Graphics g,RectangleF bounds,Color surface,Color edge,Color accent,float selected,float progress){
   if(bounds.Width<=2||bounds.Height<=2)return;
   selected=Math.Max(0,Math.Min(1,selected));
   // GDI+ antialiasing can cover a neighboring pixel at a diagonal edge.
   // Clip to the original control slot, even at fractional display scales.
   GraphicsState outer=g.Save();
   try{
   g.SetClip(bounds,CombineMode.Intersect);
   RectangleF r=Pose(bounds,progress);r.Inflate(-1.25f,-1.25f);
   if(r.Width<=0||r.Height<=0)return;
   float depth=PressDepth(progress);
   Color top=ArtworkScene.Mix(Top(surface,accent,false),Top(surface,accent,true),selected),bottom=ArtworkScene.Mix(Color.FromArgb(9,13,20),surface,.48f);
   bottom=ArtworkScene.Mix(bottom,accent,.09f*selected);
   Color rim=ArtworkScene.Mix(ArtworkScene.Mix(edge,Color.FromArgb(166,180,199),.35f),ArtworkScene.Mix(accent,Color.White,.12f),selected);
   using(GraphicsPath path=Face(r)){
    using(LinearGradientBrush brush=new LinearGradientBrush(r,top,bottom,90f))g.FillPath(brush,path);
    GraphicsState state=g.Save();
    try{
     g.SetClip(path,CombineMode.Intersect);
     using(Pen line=new Pen(Color.FromArgb((int)(54+62*selected),ArtworkScene.Mix(Color.White,accent,selected)),.8f))
      g.DrawLine(line,r.X+5,r.Y+1.3f,r.Right-2,r.Y+1.3f);
     if(selected>0)using(Pen line=new Pen(Color.FromArgb((int)(145*selected),accent),1.2f))
      g.DrawLine(line,r.X+2,r.Bottom-1.4f,r.Right-6,r.Bottom-1.4f);
     if(progress<1&&depth>0){
      float sweep=r.X-r.Width*.35f+r.Width*1.7f*MotionTiming.Smooth(progress);
      RectangleF light=new RectangleF(sweep-r.Width*.29f,r.Y,r.Width*.58f,r.Height);
      using(LinearGradientBrush brush=new LinearGradientBrush(light,Color.Transparent,Color.Transparent,0f)){
       var blend=new ColorBlend();blend.Positions=new[]{0f,.5f,1f};
       blend.Colors=new[]{Color.FromArgb(0,accent),Color.FromArgb((int)(50*depth),accent),Color.FromArgb(0,accent)};brush.InterpolationColors=blend;
       g.FillRectangle(brush,light);
      }
     }
    }finally{g.Restore(state);}
    using(Pen pen=new Pen(rim,.85f))g.DrawPath(pen,path);
   }
   }finally{g.Restore(outer);}
  }
 }
 // Logical tracks share one UI render timer; no competing WM_TIMER callbacks.
 sealed class AnimationTrack {
  internal bool Enabled{get;private set;}
  internal void Start(){Enabled=true;}
  internal void Stop(){Enabled=false;}
 }
 // Two optional ambient UI styles. The game art is still the underlying scene;
 // animated light is a lightweight, bounded native GDI+ overlay.
 static class MotionTheme {
  internal const string Off="Off",Prismatic="Prismatic",NeonViolet="NeonViolet";
  internal const double CycleSeconds=18.0;
  internal static readonly string[] Modes={Prismatic,NeonViolet};
  static readonly Color[] Prism={Color.FromArgb(120,237,247),Color.FromArgb(170,155,255),Color.FromArgb(252,157,216),Color.FromArgb(255,208,146),Color.FromArgb(144,237,194)};
  static readonly Color[] Violet={Color.FromArgb(194,139,255),Color.FromArgb(232,162,255),Color.FromArgb(165,133,255)};
  internal static string Normalize(string mode){return mode==Prismatic||mode==NeonViolet?mode:Off;}
  internal static bool Active(string mode){return Normalize(mode)!=Off;}
  internal static string Name(string mode){return mode==Prismatic?"Prismatic":mode==NeonViolet?"Neon Violet":"Static color";}
  internal static Color Background(string mode){return mode==NeonViolet?Color.FromArgb(5,3,10):Color.FromArgb(9,13,24);}
  internal static Color Surface(string mode){return mode==NeonViolet?Color.FromArgb(11,7,19):Color.FromArgb(14,20,33);}
  internal static Color Border(string mode){return mode==NeonViolet?Color.FromArgb(54,28,79):Color.FromArgb(39,50,76);}
  internal static Color Button(string mode){return mode==NeonViolet?Color.FromArgb(25,13,42):Color.FromArgb(26,36,53);}
  internal static double Phase(double seconds){
   if(Double.IsNaN(seconds)||Double.IsInfinity(seconds))return 0;
   double p=seconds%CycleSeconds/CycleSeconds;return p<0?p+1:p;
  }
  static double Wrap(double p){return p-Math.Floor(p);}
  internal static Color Accent(string mode,double phase){
   Color[] colors=mode==NeonViolet?Violet:Prism;
   double index=Wrap(phase)*colors.Length;int at=(int)index;
   float t=(float)(index-at);t=t*t*(3-2*t);
   return ArtworkScene.Mix(colors[at],colors[(at+1)%colors.Length],t);
  }
  static Color Alpha(Color c,int alpha){return Color.FromArgb(Math.Max(0,Math.Min(255,alpha)),c);}
  // A broad translucent light band rotates in design space. Global canvas
  // coordinates and a frozen phase keep partial panel repaints seamless.
  static void Band(Graphics g,RectangleF area,float center,float width,float tilt,Color color,int strength){
   GraphicsState saved=g.Save();
   try{
    g.TranslateTransform(area.Left+area.Width*center,area.Top+area.Height/2);
    g.RotateTransform(tilt);
    float w=area.Width*width,h=area.Height+area.Width*.65f;
    RectangleF band=new RectangleF(-w/2,-h,w,h*2);
    using(var brush=new LinearGradientBrush(band,Alpha(color,0),Alpha(color,0),0f)){
     brush.InterpolationColors=new ColorBlend(){
      Positions=new[]{0f,.22f,.50f,.78f,1f},
      Colors=new[]{Alpha(color,0),Alpha(color,strength/3),Alpha(color,strength),Alpha(color,strength/3),Alpha(color,0)}};
     g.FillRectangle(brush,band);
    }
   }finally{g.Restore(saved);}
  }
  internal static void PaintAmbient(Graphics g,RectangleF area,string mode,double phase){
   if(!Active(mode)||area.Width<=0||area.Height<=0)return;
   GraphicsState saved=g.Save();
   try{
    g.SetClip(area,CombineMode.Intersect);
    double angle=Wrap(phase)*Math.PI*2;
    if(mode==Prismatic){
     // Iridescent cyan, lilac and rose light glide gently through each other.
     Band(g,area,.18f+(float)(.16*Math.Sin(angle)),.46f,-22f,Color.FromArgb(58,178,227),46);
     Band(g,area,.53f+(float)(.19*Math.Sin(angle+2.1)),.37f,-22f,Color.FromArgb(164,88,238),55);
     Band(g,area,.87f+(float)(.14*Math.Sin(angle+4.2)),.35f,-22f,Color.FromArgb(245,106,168),42);
     Band(g,area,.70f+(float)(.22*Math.Sin(angle+1.3)),.16f,-22f,Color.FromArgb(255,205,143),22);
    }else{
     // Near-black with a soft ultraviolet pool and a moving neon-violet highlight.
     Band(g,area,.63f+(float)(.23*Math.Sin(angle)),.60f,-16f,Color.FromArgb(95,35,168),66);
     Band(g,area,.39f+(float)(.24*Math.Sin(angle+1.9)),.27f,-16f,Color.FromArgb(158,61,241),43);
     Band(g,area,.79f+(float)(.20*Math.Cos(angle)),.10f,-16f,Color.FromArgb(192,99,255),26);
    }
   }finally{g.Restore(saved);}
  }
  // One gradient fill with the requested alpha, never a second overlay on
  // top of it. Thus even an animated panel is genuinely clear at 100%.
  internal static void PaintPanel(Graphics g,GraphicsPath path,RectangleF area,string mode,double phase,int transparency){
   int alpha=PanelAppearance.Alpha(transparency);if(!Active(mode)||alpha==0||area.Width<=0||area.Height<=0)return;
   double angle=Wrap(phase)*Math.PI*2+area.X/1280.0;
   float center=.5f+(float)(.27*Math.Sin(angle));
   Color surface=Surface(mode),highlight=Accent(mode,phase+.12);
   Color low=ArtworkScene.Mix(surface,highlight,.04f),medium=ArtworkScene.Mix(surface,highlight,.09f);
   Color high=ArtworkScene.Mix(surface,highlight,mode==NeonViolet ? .19f : .16f);
   using(var brush=new LinearGradientBrush(area,Alpha(low,alpha),Alpha(low,alpha),15f)){
    brush.InterpolationColors=new ColorBlend(){Positions=new[]{0f,center-.18f,center,center+.18f,1f},
     Colors=new[]{Alpha(low,alpha),Alpha(medium,alpha),Alpha(high,alpha),Alpha(medium,alpha),Alpha(low,alpha)}};
    g.FillPath(brush,path);
   }
  }
  internal static void PaintRail(Graphics g,RectangleF line,string mode,double phase){
   if(!Active(mode)||line.Width<=0||line.Height<=0)return;
   using(var b=new LinearGradientBrush(line,Color.Black,Color.Black,0f)){
    Color[] palette=new Color[7];float[] positions=new float[7];
    for(int i=0;i<7;i++){
     positions[i]=i/6f;Color color=Accent(mode,phase+i*.15);
     palette[i]=Alpha(color,i==0||i==6?95:180);
    }
    b.InterpolationColors=new ColorBlend(){Positions=positions,Colors=palette};
    g.FillRectangle(b,line);
   }
  }
  // Small preset swatches are deliberately more saturated than the main
  // backdrop; the two new choices remain identifiable even when paused.
  internal static void PaintSwatch(Graphics g,RectangleF area,string mode,double phase){
   using(var b=new SolidBrush(Background(mode)))g.FillRectangle(b,area);
   using(var grad=new LinearGradientBrush(area,Accent(mode,phase),Accent(mode,phase+.55),35f)){
    grad.InterpolationColors=new ColorBlend(){Positions=new[]{0f,.38f,.68f,1f},
     Colors=mode==Prismatic?new[]{Accent(mode,phase),Accent(mode,phase+.25),Accent(mode,phase+.55),Accent(mode,phase+.8)}:
      new[]{Color.FromArgb(5,3,10),Color.FromArgb(28,11,54),Accent(mode,phase),Color.FromArgb(16,5,26)}};
    g.FillRectangle(grad,area);
   }
  }
 }
 // The EDGE is an 8-bit SDR screen: these local color grades enhance the
 // existing SDR bitmap rendering. No HDR metadata or global monitor edits.
 static class VividColor {
  internal static int Normalize(int value){return value>=0&&value<=2?value:1;}
  internal static string Name(int value){return new[]{"Standard","Vivid","Vivid+"}[Normalize(value)];}
  internal static System.Drawing.Imaging.ColorMatrix Matrix(int value){
   int level=Normalize(value);float sat=level==2?1.31f:level==1?1.17f:1f;
   float contrast=level==2?1.085f:level==1?1.045f:1f;
   float offset=level==0?0f:(1f-contrast)*0.42f+0.008f;
   float r=(1-sat)*0.2126f*contrast,g=(1-sat)*0.7152f*contrast,b=(1-sat)*0.0722f*contrast,c=sat*contrast;
   // GDI+ multiplies row vectors (R,G,B,A,1). Leave alpha untouched.
   return new System.Drawing.Imaging.ColorMatrix(new float[][]{
    new[]{r+c,r,r,0f,0f},new[]{g,g+c,g,0f,0f},new[]{b,b,b+c,0f,0f},
    new[]{0f,0f,0f,1f,0f},new[]{offset,offset,offset,0f,1f}});
  }
  internal static Color Grade(Color raw,int value){
   var m=Matrix(value);
   Func<float,int> channel=v=>Math.Max(0,Math.Min(255,(int)Math.Round(v)));
   return Color.FromArgb(raw.A,channel(raw.R*m.Matrix00+raw.G*m.Matrix10+raw.B*m.Matrix20+255*m.Matrix40),
    channel(raw.R*m.Matrix01+raw.G*m.Matrix11+raw.B*m.Matrix21+255*m.Matrix41),
    channel(raw.R*m.Matrix02+raw.G*m.Matrix12+raw.B*m.Matrix22+255*m.Matrix42));
  }
  internal static Color Accent(Color raw,int value){
   Color graded=Grade(raw,value);int level=Normalize(value);
   // Keep accents comfortably legible; a small white lift is local to UI ink.
   return level==0?raw:ArtworkScene.Mix(graded,Color.White,level==2?0.11f:0.055f);
  }
  internal static void Draw(Graphics g,Image image,RectangleF dest,RectangleF source,int value){
   if(Normalize(value)==0){g.DrawImage(image,dest,source,GraphicsUnit.Pixel);return;}
   Draw(g,image,new[]{new PointF(dest.Left,dest.Top),new PointF(dest.Right,dest.Top),new PointF(dest.Left,dest.Bottom)},source,value);
  }
  internal static void Draw(Graphics g,Image image,PointF[] dest,RectangleF source,int value){
   if(Normalize(value)==0){g.DrawImage(image,dest,source,GraphicsUnit.Pixel);return;}
   using(var attributes=new System.Drawing.Imaging.ImageAttributes()){
    attributes.SetColorMatrix(Matrix(value),System.Drawing.Imaging.ColorMatrixFlag.Default,System.Drawing.Imaging.ColorAdjustType.Bitmap);
    attributes.SetWrapMode(WrapMode.TileFlipXY);
    g.DrawImage(image,dest,source,GraphicsUnit.Pixel,attributes);
   }
  }
 }
 // A short, deterministic, local confetti animation on successful installer
 // relaunch. No OS reboot, background process or persistent startup task.
 sealed class UpdateCelebration {
  internal const double Duration=3.1;
  internal static bool InstallerLaunch(string[] args){return args!=null&&args.Length>0&&args[0]=="--after-install";}
  internal static bool HasPredecessor(string[] args){
   Guid id;return InstallerLaunch(args)&&args.Skip(1).SelectMany(a=>a.Split(';')).Any(a=>Guid.TryParse(a,out id));
  }
  internal sealed class Particle {
   public float X,Y,Vx,Vy,Width,Height,Angle,Spin,Delay;public Color Color;
   public PointF Position(double elapsed){double t=Math.Max(0,elapsed-Delay);return new PointF(X+Vx*(float)t+12f*(float)Math.Sin(t*3+Angle/30),Y+Vy*(float)t+38f*(float)(t*t));}
   public int Alpha(double elapsed){if(elapsed<Delay||elapsed>=Duration)return 0;return (int)Math.Round(240*MotionTiming.Envelope(elapsed-Delay,Duration-Delay,.12,.6));}
  }
  internal readonly List<Particle> Particles=new List<Particle>();
  internal UpdateCelebration(int seed){
   Random random=new Random(seed);
   Color[] colors={Color.FromArgb(93,233,241),Color.FromArgb(255,203,92),Color.FromArgb(247,120,174),Color.FromArgb(149,135,255),Color.FromArgb(126,241,162),Color.White};
   for(int i=0;i<112;i++)Particles.Add(new Particle(){
    X=(float)random.NextDouble()*1280,Y=-8-random.Next(5,120),Vx=random.Next(-72,73),Vy=random.Next(48,124),
    Width=random.Next(5,11),Height=random.Next(3,8),Angle=random.Next(360),Spin=random.Next(-160,161),Delay=(float)random.NextDouble()*0.75f,Color=colors[i%colors.Length]
   });
  }
  internal void Paint(Graphics g,double elapsed){
   foreach(Particle p in Particles){
    int alpha=p.Alpha(elapsed);if(alpha<=0)continue;
    PointF at=p.Position(elapsed);if(at.Y<-20||at.Y>380||at.X<-20||at.X>1300)continue;
    GraphicsState state=g.Save();g.TranslateTransform(at.X,at.Y);g.RotateTransform(p.Angle+p.Spin*(float)(elapsed-p.Delay));
    float flutter=0.42f+0.58f*(float)Math.Pow(Math.Cos((elapsed-p.Delay)*7+p.Angle),2);
    using(SolidBrush brush=new SolidBrush(Color.FromArgb(alpha,p.Color)))g.FillRectangle(brush,-p.Width/2,-p.Height*flutter/2,p.Width,p.Height*flutter);
    g.Restore(state);
   }
  }
 }
 // Original, resolution-independent studio ident. Everything is drawn locally
 // with GDI+ so the palm and ripples stay crisp on the ultrawide EDGE display.
 static class MulligansLogo {
  internal const double Duration=2.8;
  internal const string Credit="Created by",Name="The Mulligans";
  internal static double Breeze(double elapsed){return Math.Sin(elapsed*2.2-0.75)*0.78+Math.Sin(elapsed*4.1+0.55)*0.22;}
  internal static PointF PalmTip(double elapsed){double wind=Breeze(elapsed);return new PointF(-13+(float)(wind*8.5),-58+(float)(wind*1.2));}
  static void Leaf(Graphics g,Color color,PointF c1,PointF c2,PointF end,PointF c3,PointF c4){
   PointF root=PointF.Empty;
   using(GraphicsPath leaf=new GraphicsPath()){
    leaf.AddBezier(root,c1,c2,end);leaf.AddBezier(end,c3,c4,root);leaf.CloseFigure();
    using(SolidBrush fill=new SolidBrush(color))g.FillPath(fill,leaf);
    using(Pen vein=new Pen(Color.FromArgb(75,207,250,206),0.85f)){
     g.DrawBezier(vein,root,new PointF(c1.X*0.72f+c4.X*0.28f,c1.Y*0.72f+c4.Y*0.28f),new PointF(c2.X*0.62f+c3.X*0.38f,c2.Y*0.62f+c3.Y*0.38f),end);
    }
   }
  }
  static PointF P(float x,float y){return new PointF(x,y);}
  static void DrawPalm(Graphics g,double elapsed){
   PointF top=PalmTip(elapsed);
   using(GraphicsPath trunk=new GraphicsPath()){
    trunk.AddBezier(P(-5,25),P(-7,-4),P(top.X+2,top.Y+24),P(top.X-2.4f,top.Y+1));
    trunk.AddLine(P(top.X-2.4f,top.Y+1),P(top.X+3.8f,top.Y-0.7f));
    trunk.AddBezier(P(top.X+3.8f,top.Y-0.7f),P(top.X+11,top.Y+19),P(10,-4),P(8,25));
    trunk.CloseFigure();
    using(LinearGradientBrush bark=new LinearGradientBrush(new RectangleF(-35,-70,54,100),Color.FromArgb(109,67,46),Color.FromArgb(205,151,92),0f))g.FillPath(bark,trunk);
    GraphicsState state=g.Save();g.SetClip(trunk,CombineMode.Intersect);
    using(Pen ring=new Pen(Color.FromArgb(100,74,49,38),1.15f)){
     for(int y=-42;y<=19;y+=11)g.DrawLine(ring,-36,y,20,y-4);
    }
    g.Restore(state);
   }
   GraphicsState leaves=g.Save();g.TranslateTransform(top.X,top.Y);g.RotateTransform((float)(Breeze(elapsed)*7.0));
   // Rear leaves establish the silhouette; foreground leaves have lighter
   // highlights and different arc lengths for an organic tropical canopy.
   Leaf(g,Color.FromArgb(37,131,103),P(-20,-27),P(-25,-42),P(-12,-47),P(-12,-29),P(-3,-10));
   Leaf(g,Color.FromArgb(43,154,112),P(15,-38),P(39,-48),P(52,-34),P(37,-34),P(14,-16));
   Leaf(g,Color.FromArgb(45,169,117),P(-24,-26),P(-62,-28),P(-79,-5),P(-55,-15),P(-19,-12));
   Leaf(g,Color.FromArgb(29,133,99),P(-32,-5),P(-62,9),P(-66,34),P(-45,17),P(-22,8));
   Leaf(g,Color.FromArgb(52,194,137),P(26,-27),P(62,-22),P(81,1),P(59,-10),P(23,-8));
   Leaf(g,Color.FromArgb(32,151,111),P(27,-7),P(59,5),P(68,34),P(48,13),P(22,6));
   Leaf(g,Color.FromArgb(110,213,150),P(-6,-24),P(-23,-29),P(-39,-22),P(-25,-16),P(-10,-5));
   using(SolidBrush coconut=new SolidBrush(Color.FromArgb(159,101,59))){
    g.FillEllipse(coconut,-4,-1,7,8);g.FillEllipse(coconut,1,1,7,7);
   }
   g.Restore(leaves);
  }
  static void DrawIsland(Graphics g,double elapsed){
   GraphicsState state=g.Save();g.TranslateTransform(640,154);g.ScaleTransform(1.16f,1.16f);
   // The sunset disc sits behind the palm and the low sandbank.
   using(LinearGradientBrush sun=new LinearGradientBrush(new RectangleF(-43,-62,82,82),Color.FromArgb(255,222,144),Color.FromArgb(239,154,95),90f))
    g.FillEllipse(sun,-43,-62,82,82);
   // A tiny lagoon and moving wavelets, with no external artwork assets.
   using(SolidBrush lagoon=new SolidBrush(Color.FromArgb(20,69,76)))g.FillEllipse(lagoon,-89,18,178,37);
   using(SolidBrush water=new SolidBrush(Color.FromArgb(29,102,107)))g.FillEllipse(water,-69,26,138,19);
   for(int i=0;i<4;i++){
    float drift=(float)Math.Sin(elapsed*2.0+i*1.7)*4.5f;
    float x=-69+i*35+drift,y=42+(i%2)*5;
    using(Pen ripple=new Pen(Color.FromArgb(i%2==0?180:120,95,213,195),1.35f)){
     ripple.StartCap=LineCap.Round;ripple.EndCap=LineCap.Round;
     g.DrawBezier(ripple,x,y,x+8,y-1.8f,x+20,y-1.8f,x+27,y);
    }
   }
   using(GraphicsPath sand=new GraphicsPath()){
    sand.AddBezier(P(-62,29),P(-47,16),P(-21,15),P(-3,16));
    sand.AddBezier(P(-3,16),P(16,13),P(44,16),P(61,29));
    sand.AddBezier(P(61,29),P(37,40),P(-38,40),P(-62,29));sand.CloseFigure();
    using(LinearGradientBrush dune=new LinearGradientBrush(new RectangleF(-65,14,130,26),Color.FromArgb(255,221,152),Color.FromArgb(190,127,69),90f))g.FillPath(dune,sand);
    using(Pen edge=new Pen(Color.FromArgb(253,204,131),1.0f))g.DrawPath(edge,sand);
   }
   DrawPalm(g,elapsed);
   // Anchor the base naturally in the sand.
   using(Pen sandlight=new Pen(Color.FromArgb(190,255,230,170),1.1f))g.DrawBezier(sandlight,-18,29,-9,31,7,31,17,29);
   g.Restore(state);
  }
  static void CenterText(Graphics g,string text,RectangleF bounds,float size,Color color,bool bold){
   using(Font font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
   using(SolidBrush brush=new SolidBrush(color))using(StringFormat format=new StringFormat()){
    format.Alignment=StringAlignment.Center;format.LineAlignment=StringAlignment.Center;format.FormatFlags=StringFormatFlags.NoWrap;
    g.DrawString(text,font,brush,bounds,format);
   }
  }
  internal static void Paint(Graphics g,double elapsed){
   GraphicsState saved=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;
   using(SolidBrush background=new SolidBrush(Color.FromArgb(6,15,23)))g.FillRectangle(background,0,0,1280,360);
   using(GraphicsPath halo=new GraphicsPath()){
    halo.AddEllipse(285,-130,710,595);
    using(PathGradientBrush glow=new PathGradientBrush(halo)){
     glow.CenterPoint=P(640,132);glow.CenterColor=Color.FromArgb(23,57,62);glow.SurroundColors=new[]{Color.FromArgb(6,15,23)};
     g.FillPath(glow,halo);
    }
   }
   DrawIsland(g,elapsed);
   CenterText(g,Credit,new RectangleF(340,215,600,24),15,Color.FromArgb(176,213,212),false);
   CenterText(g,Name,new RectangleF(320,239,640,49),38,Color.FromArgb(247,250,242),true);
   g.Restore(saved);
  }
 }
 enum StartupPhase {None,Logo,Confetti}
 sealed class StartupSequence {
  bool celebrationPending;
  internal StartupPhase Phase{get;private set;}
  internal bool Updated{get;private set;}
  internal StartupSequence(bool logo,bool celebrate,bool updated){
   Updated=updated;celebrationPending=logo&&celebrate;
   Phase=logo?StartupPhase.Logo:celebrate?StartupPhase.Confetti:StartupPhase.None;
  }
  internal double Duration{get{return Phase==StartupPhase.Logo?MulligansLogo.Duration:Phase==StartupPhase.Confetti?UpdateCelebration.Duration:0;}}
  internal void Advance(){Phase=Phase==StartupPhase.Logo&&celebrationPending?StartupPhase.Confetti:StartupPhase.None;celebrationPending=false;}
 }
 static class ArtworkScene {
  public const int Width=2560,Height=720;
  internal const int LibraryTileWidth=474,LibraryTileHeight=104;
  internal static Bitmap SceneImage(Bitmap hero,Bitmap cover){return hero??cover;}
  // These are the exact existing 237 x 52 design-unit tile dimensions at EDGE resolution.
  internal static Bitmap RenderLibraryTile(Bitmap hero,Bitmap cover,Color bg,int vivid=0){
   Bitmap image=SceneImage(hero,cover);if(image==null)return null;
   Bitmap result=new Bitmap(LibraryTileWidth,LibraryTileHeight,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
   try{using(Graphics g=Graphics.FromImage(result)){
    RectangleF area=new RectangleF(0,0,LibraryTileWidth,LibraryTileHeight);
    g.InterpolationMode=InterpolationMode.HighQualityBicubic;Crop(g,image,area,vivid);
    // The same landscape hero used on the main display shines through the tile.
    // Keep the existing white title readable and protect the smaller muted status row.
    using(var shade=new LinearGradientBrush(area,Color.FromArgb(184,bg),Color.FromArgb(160,bg),0f))g.FillRectangle(shade,area);
    using(var bottom=new LinearGradientBrush(area,Color.Transparent,Color.FromArgb(151,bg),90f)){
     bottom.InterpolationColors=new ColorBlend(){Positions=new[]{0f,0.33f,0.51f,0.62f,1f},Colors=new[]{Color.FromArgb(0,bg),Color.FromArgb(8,bg),Color.FromArgb(123,bg),Color.FromArgb(151,bg),Color.FromArgb(151,bg)}};
     g.FillRectangle(bottom,area);
    }
   }return result;}catch{result.Dispose();throw;}
  }
  internal static RectangleF CoverSource(int iw,int ih,float w,float h){
   if(iw<=0||ih<=0||w<=0||h<=0)return RectangleF.Empty;
   float scale=Math.Max(w/iw,h/ih);
   float sw=Math.Min(iw,w/scale),sh=Math.Min(ih,h/scale);
   return new RectangleF((iw-sw)/2,(ih-sh)/2,sw,sh);
  }
  internal static void Crop(Graphics g,Image image,RectangleF dest,int vivid=0){
   if(image==null||dest.Width<=0||dest.Height<=0)return;
   RectangleF source=CoverSource(image.Width,image.Height,dest.Width,dest.Height);
   VividColor.Draw(g,image,dest,source,vivid);
  }
  internal static Color Mix(Color a,Color b,float p){
   return Color.FromArgb((int)(a.R*(1-p)+b.R*p),(int)(a.G*(1-p)+b.G*p),(int)(a.B*(1-p)+b.B*p));
  }
  internal static Bitmap Render(Bitmap hero,Bitmap cover,Color bg,Color accent,bool customFade=false,int vivid=0){
   Bitmap canvas=new Bitmap(Width,Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
   try{
    using(Graphics g=Graphics.FromImage(canvas)){
     g.InterpolationMode=InterpolationMode.HighQualityBicubic;
     RectangleF all=new RectangleF(0,0,Width,Height);
     using(var tint=new LinearGradientBrush(all,Mix(bg,accent,0.18f),bg,0f))g.FillRectangle(tint,all);
     Bitmap art=SceneImage(hero,cover);
     if(art!=null){
      // Cover-crop, never stretch. Portrait-only artwork serves as an ambient crop;
      // the existing physical case and cover tiles still show the uncropped image.
      Crop(g,art,all,vivid);
      using(var dark=new SolidBrush(Color.FromArgb(vivid==2?95:vivid==1?106:118,bg)))g.FillRectangle(dark,all);
      using(var shade=new LinearGradientBrush(all,Color.FromArgb(156,bg),Color.FromArgb(20,bg),0f))g.FillRectangle(shade,all);
      using(var top=new LinearGradientBrush(all,Color.FromArgb(15,bg),Color.FromArgb(135,bg),90f))g.FillRectangle(top,all);
      using(var tint=new SolidBrush(Color.FromArgb(20,accent)))g.FillRectangle(tint,all);
      if(customFade)using(var theme=new LinearGradientBrush(all,Color.FromArgb(22,bg),Color.FromArgb(245,bg),0f)){
       theme.InterpolationColors=new ColorBlend(){Positions=new[]{0f,0.35f,0.72f,1f},Colors=new[]{Color.FromArgb(22,bg),Color.FromArgb(52,bg),Color.FromArgb(174,bg),Color.FromArgb(245,bg)}};
       g.FillRectangle(theme,all);
      }
     }
    }
    return canvas;
   }catch{canvas.Dispose();throw;}
  }
  // A readable, continuous dark film behind navigation and footer.
  internal static void Chrome(Graphics g,RectangleF area,Color bg,bool footer){
   using(var shade=new LinearGradientBrush(area,Color.FromArgb(footer?135:187,bg),Color.FromArgb(footer?192:72,bg),0f))
    g.FillRectangle(shade,area);
  }
  // Reuse the same design coordinate source rectangle for partial repaints.
  internal static RectangleF PixelSource(RectangleF design){
   return new RectangleF(design.X*2,design.Y*2,design.Width*2,design.Height*2);
  }
 }
 static class SteamArtwork {
  static Bitmap Decode(Stream stream){
   using(Image img=Image.FromStream(stream,true,true)){
    if(img.Width<16||img.Height<16||img.Width>8192||img.Height>8192)return null;
    float ratio=Math.Min(1f,1600f/Math.Max(img.Width,img.Height));
    return new Bitmap(img,Math.Max(1,(int)(img.Width*ratio)),Math.Max(1,(int)(img.Height*ratio)));
   }
  }
  static readonly string[] CoverNames={"library_600x900.jpg","library_600x900_2x.jpg","library_600x900.png","library_600x900_2x.png","library_capsule.jpg","library_capsule.png","library_capsule_2x.jpg","library_capsule_2x.png"};
  static readonly string[] HeroNames={"library_hero.jpg","library_hero_2x.jpg","library_hero.png","library_hero_2x.png","library_header.jpg","header.jpg","header.png"};
  static readonly string[] HeaderNames={"library_header.jpg","library_header.png","header.jpg","header.png","capsule_616x353.jpg","capsule_231x87.jpg"};
  static readonly string[] ModernCdn={"https://shared.cloudflare.steamstatic.com/store_item_assets/","https://shared.fastly.steamstatic.com/store_item_assets/","https://shared.steamstatic.com/store_item_assets/"};
  static readonly string[] LegacyCdn={"https://cdn.cloudflare.steamstatic.com/","https://steamcdn-a.akamaihd.net/"};
  static readonly string ArtDisk=Path.Combine(Store.Root,"artwork-v5");
  static readonly object metadataLock=new object();
  class AssetInfo {public Dictionary<string,object> Data;public DateTime At=DateTime.UtcNow;}
  static readonly Dictionary<string,AssetInfo> metadata=new Dictionary<string,AssetInfo>();
  static Dictionary<string,object> Map(object obj){return obj as Dictionary<string,object>;}
  static object Value(Dictionary<string,object> map,string key){object value;return map!=null&&map.TryGetValue(key,out value)?value:null;}
  static string Str(Dictionary<string,object> map,string key){return Convert.ToString(Value(map,key),CultureInfo.InvariantCulture)??"";}
  static bool IsPortrait(Bitmap b){return b!=null&&b.Height>b.Width*1.12;}
  static Bitmap CheckShape(Bitmap b,bool portrait){if(b!=null&&portrait&&!IsPortrait(b)){b.Dispose();return null;}return b;}
  static Bitmap FileArt(string p){try{if(new FileInfo(p).Length>24*1024*1024)return null;using(FileStream f=new FileStream(p,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))return Decode(f);}catch{return null;}}
  static Bitmap Custom(string root,string id,bool portrait){
   if(String.IsNullOrWhiteSpace(root))return null;
   try{
    ulong steamId;if(!UInt64.TryParse(Steam.DetectSteamId(),out steamId)||steamId<=76561197960265728UL)return null;
    string grid=Path.Combine(root,"userdata",(steamId-76561197960265728UL).ToString(CultureInfo.InvariantCulture),"config","grid");
    foreach(string ext in new[]{".png",".jpg",".jpeg",".webp"}){Bitmap b=CheckShape(FileArt(Path.Combine(grid,id+(portrait?"p":"_hero")+ext)),portrait);if(b!=null)return b;}
   }catch{}return null;
  }
  static Bitmap Local(string root,string id,string[] names,bool portrait){
   if(String.IsNullOrWhiteSpace(root))return null;
   string cache=Path.Combine(root,"appcache","librarycache"),modern=Path.Combine(cache,id);
   foreach(string name in names){
    foreach(string p in new[]{Path.Combine(cache,id+"_"+name),Path.Combine(modern,name)}){Bitmap b=CheckShape(FileArt(p),portrait);if(b!=null)return b;}
   }
   try{
    // Steam's current library cache nests assets in content-hash directories.
    if(Directory.Exists(modern)){
     var paths=Directory.EnumerateFiles(modern,"*",SearchOption.AllDirectories).Take(1500).Where(p=>names.Any(n=>n.Equals(Path.GetFileName(p),StringComparison.OrdinalIgnoreCase)))
      .OrderBy(p=>Array.FindIndex(names,n=>n.Equals(Path.GetFileName(p),StringComparison.OrdinalIgnoreCase))).ThenByDescending(p=>File.GetLastWriteTimeUtc(p));
     foreach(string p in paths){Bitmap b=CheckShape(FileArt(p),portrait);if(b!=null)return b;}
    }
   }catch{}return null;
  }
  static bool SteamHost(Uri u){
   if(u==null||u.Scheme!="https"||!u.IsDefaultPort||!String.IsNullOrEmpty(u.UserInfo))return false;
   string h=u.IdnHost.ToLowerInvariant();
   return h=="steamstatic.com"||h.EndsWith(".steamstatic.com",StringComparison.Ordinal)||h=="steampowered.com"||h.EndsWith(".steampowered.com",StringComparison.Ordinal)||h=="steamcdn-a.akamaihd.net"||h=="steamcommunity-a.akamaihd.net";
  }
  static MemoryStream Fetch(string url,int limit,DateTime deadline){
   Uri uri;if(!Uri.TryCreate(url,UriKind.Absolute,out uri))return null;
   for(int i=0;i<4&&SteamHost(uri);i++){
    int ms=(int)Math.Min(5000,(deadline-DateTime.UtcNow).TotalMilliseconds);if(ms<300)return null;
    try{
     ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
     HttpWebRequest req=(HttpWebRequest)WebRequest.Create(uri);req.Timeout=ms;req.ReadWriteTimeout=ms;req.UserAgent="AeroGuide/5.0";req.AllowAutoRedirect=false;
     req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
     using(HttpWebResponse response=(HttpWebResponse)req.GetResponse()){
      int status=(int)response.StatusCode;
      if(status>=300&&status<400){Uri next;if(!Uri.TryCreate(uri,response.Headers["Location"],out next)||!SteamHost(next))return null;uri=next;continue;}
      if(status!=200||response.ContentLength>limit)return null;
      using(Stream input=response.GetResponseStream()){
       MemoryStream output=new MemoryStream();try{
        byte[] buffer=new byte[16384];int n;
        while((n=input.Read(buffer,0,buffer.Length))>0){if(output.Length+n>limit||DateTime.UtcNow>deadline)throw new IOException("Artwork response exceeded its limit.");output.Write(buffer,0,n);}
        output.Position=0;return output;
       }catch{output.Dispose();return null;}
      }
     }
    }catch(WebException ex){if(ex.Response!=null)ex.Response.Dispose();return null;}catch{return null;}
   }return null;
  }
  static Bitmap DownloadArt(string url,DateTime deadline,bool portrait){
   try{using(MemoryStream stream=Fetch(url,20*1024*1024,deadline)){return stream==null?null:CheckShape(Decode(stream),portrait);}}catch{return null;}
  }
  static Dictionary<string,object> JsonUrl(string url,DateTime deadline){
   try{using(MemoryStream stream=Fetch(url,2*1024*1024,deadline)){if(stream==null)return null;return Store.Json().Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(stream.ToArray()));}}catch{return null;}
  }
  public static void RetryMetadata(){lock(metadataLock){metadata.Clear();}}
  static Dictionary<string,object> Assets(string id,DateTime deadline){
   lock(metadataLock){AssetInfo old;if(metadata.TryGetValue(id,out old)&&(DateTime.UtcNow-old.At).TotalMinutes<(old.Data==null?2:30))return old.Data;}
   uint appId;if(!UInt32.TryParse(id,out appId))return null;
   string country="US";try{string c=RegionInfo.CurrentRegion.TwoLetterISORegionName;if(Regex.IsMatch(c,@"^[A-Z]{2}$"))country=c;}catch{}
   var query=new {ids=new[]{new {appid=appId}},context=new {language="english",country_code=country,steam_realm=1},data_request=new {include_assets=true}};
   var result=JsonUrl("https://api.steampowered.com/IStoreBrowseService/GetItems/v1/?input_json="+Uri.EscapeDataString(Store.Json().Serialize(query)),deadline);
   Dictionary<string,object> found=null;
   var items=Value(Map(Value(result,"response")),"store_items") as System.Collections.IEnumerable;
   if(items!=null)foreach(object entry in items){var item=Map(entry);if(Str(item,"appid")==id||Str(item,"id")==id){found=Map(Value(item,"assets"));break;}}
   lock(metadataLock){if(metadata.Count>=500)metadata.Clear();metadata[id]=new AssetInfo(){Data=found};}return found;
  }
  static string AssetPath(Dictionary<string,object> assets,string id,string key){
   string format=Str(assets,"asset_url_format"),file=Str(assets,key);
   if(String.IsNullOrWhiteSpace(file)||!format.Contains("${FILENAME}"))return "";
   string path=format.Replace("${FILENAME}",file).TrimStart('/');
   if(path.StartsWith("store_item_assets/",StringComparison.Ordinal))path=path.Substring("store_item_assets/".Length);
   // Only accept image paths for the requested App ID, not arbitrary URLs or traversal.
   string pattern=@"^steam/apps/"+Regex.Escape(id)+@"/(?:[a-zA-Z0-9_-]+/)*[a-zA-Z0-9_.-]+\.(?:jpg|jpeg|png)$";
   return path.Length<400&&Regex.IsMatch(path,pattern,RegexOptions.IgnoreCase)?path:"";
  }
  static Bitmap FromAssets(Dictionary<string,object> assets,string id,string[] keys,DateTime deadline,bool portrait){
   foreach(string key in keys){string path=AssetPath(assets,id,key);if(path=="")continue;
    foreach(string host in ModernCdn){Bitmap img=DownloadArt(host+path,deadline,portrait);if(img!=null)return img;if(DateTime.UtcNow>=deadline)return null;}
   }return null;
  }
  static Bitmap FromFixed(string id,string[] names,DateTime deadline,bool portrait){
   foreach(string name in names){string path="steam/apps/"+id+"/"+name;
    foreach(string host in new[]{ModernCdn[0],ModernCdn[1],LegacyCdn[0],LegacyCdn[1]}){Bitmap img=DownloadArt(host+path,deadline,portrait);if(img!=null)return img;if(DateTime.UtcNow>=deadline)return null;}
   }return null;
  }
  static Bitmap Disk(string id,string kind,bool portrait){
   try{string path=Path.Combine(ArtDisk,id+"-"+kind+".png");if(File.Exists(path)&&DateTime.UtcNow-File.GetLastWriteTimeUtc(path)<TimeSpan.FromDays(14))return CheckShape(FileArt(path),portrait);}catch{}return null;
  }
  static Bitmap SaveArt(Bitmap image,string id,string kind){
   if(image==null)return null;
   string tmp=null;try{
    Directory.CreateDirectory(ArtDisk);string path=Path.Combine(ArtDisk,id+"-"+kind+".png");tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
    image.Save(tmp,System.Drawing.Imaging.ImageFormat.Png);
    if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
   }catch{}finally{if(tmp!=null)try{File.Delete(tmp);}catch{}}
   return image;
  }
  static Bitmap FindCover(string root,string id){
   Bitmap b=Custom(root,id,true)??Local(root,id,CoverNames,true)??Disk(id,"cover",true);if(b!=null)return b;
   DateTime deadline=DateTime.UtcNow.AddSeconds(18);
   var assets=Assets(id,deadline);
   b=FromAssets(assets,id,new[]{"library_capsule","library_capsule_2x"},deadline,true)
     ??FromFixed(id,new[]{"library_600x900.jpg","library_600x900_2x.jpg","library_capsule.jpg"},deadline,true);
   if(b!=null)return SaveArt(b,id,"cover");
   // Preserve any available genuine header without cropping its logo or passing it off as vertical art.
   b=Local(root,id,HeaderNames,false)??Disk(id,"header",false);if(b!=null)return b;
   // Reserve a short independent budget for the landscape fallback.
   deadline=DateTime.UtcNow.AddSeconds(9);
   b=FromAssets(assets,id,new[]{"library_header","header","main_capsule","small_capsule","library_hero"},deadline,false);
   if(b==null){
    var details=Map(Value(Map(Value(JsonUrl("https://store.steampowered.com/api/appdetails?appids="+id+"&filters=basic",deadline),id)),"data"));
    string header=Str(details,"header_image");Uri uri;
    if(Uri.TryCreate(header,UriKind.Absolute,out uri)&&SteamHost(uri)&&uri.AbsolutePath.Contains("/apps/"+id+"/"))b=DownloadArt(header,deadline,false);
   }
   if(b==null)b=FromFixed(id,new[]{"header.jpg"},deadline,false);
   return SaveArt(b,id,"header");
  }
  static Bitmap FindHero(string root,string id){
   Bitmap b=Custom(root,id,false)??Local(root,id,HeroNames,false)??Disk(id,"hero",false);if(b!=null)return b;
   DateTime deadline=DateTime.UtcNow.AddSeconds(12);var assets=Assets(id,deadline);
   b=FromAssets(assets,id,new[]{"library_hero","library_hero_2x","library_header","header","main_capsule"},deadline,false)
    ??FromFixed(id,new[]{"library_hero.jpg","header.jpg"},deadline,false);
   return SaveArt(b,id,"hero");
  }
  public static Color Fallback(string id){
   if(String.IsNullOrEmpty(id))return Color.FromArgb(100,228,235);
   uint hash=2166136261u;foreach(char c in id)hash=unchecked((hash^(uint)c)*16777619u);
   return Hue(hash%360,0.68f,0.91f);
  }
  static Color Hue(float degrees,float sat,float val){
   float h=(degrees%360+360)%360/60, c=val*sat,x=c*(1-Math.Abs(h%2-1)),m=val-c;float r=0,g=0,b=0;
   if(h<1){r=c;g=x;}else if(h<2){r=x;g=c;}else if(h<3){g=c;b=x;}else if(h<4){g=x;b=c;}else if(h<5){r=x;b=c;}else{r=c;b=x;}
   // Mix toward white so the accent remains legible for blue, purple and red artwork.
   return Color.FromArgb((int)(255*(0.24f+0.76f*(r+m))),(int)(255*(0.24f+0.76f*(g+m))),(int)(255*(0.24f+0.76f*(b+m))));
  }
  public static Color ChooseAccent(Bitmap image,string id){return Pick(image,id);}
  static Color Pick(Bitmap image,string id){
   if(image==null)return Fallback(id);
   using(Bitmap tiny=new Bitmap(image,24,24)){
    float[] weights=new float[24];
    for(int y=0;y<24;y++)for(int x=0;x<24;x++){
     Color c=tiny.GetPixel(x,y);float s=c.GetSaturation(),l=c.GetBrightness();if(s<0.18f||l<0.09f||l>0.92f)continue;
     int bin=(int)(c.GetHue()/15f)%24;weights[bin]+=s*(0.25f+l);
    }
    int best=0;for(int i=1;i<weights.Length;i++)if(weights[i]>weights[best])best=i;
    return weights[best]<0.8f?Fallback(id):Hue(best*15+7.5f,0.65f,0.93f);
   }
  }
  public static Bitmap LoadAchievementIcon(string url){
   DateTime deadline=DateTime.UtcNow.AddSeconds(10);Bitmap b=DownloadArt(url,deadline,false);
   if(b==null){Uri uri;if(Uri.TryCreate(url,UriKind.Absolute,out uri)&&SteamHost(uri)){
    string path=uri.AbsolutePath;int at=path.IndexOf("/public/images/apps/",StringComparison.OrdinalIgnoreCase);
    if(at>=0){string tail=path.Substring(at);b=DownloadArt("https://cdn.cloudflare.steamstatic.com/steamcommunity"+tail,deadline,false)??DownloadArt("https://steamcommunity-a.akamaihd.net"+tail,deadline,false);}
   }}
   if(b==null)return null;using(b)return new Bitmap(b,96,96);
  }
  public static Bitmap LoadCase(string root,string id){
   if(!Regex.IsMatch(id??"",@"^\d{1,10}$"))return null;
   Bitmap art=FindCover(root,id);if(art==null)return null;
   try{float ratio=Math.Min(1f,450f/Math.Max(art.Width,art.Height));return new Bitmap(art,Math.Max(1,(int)(art.Width*ratio)),Math.Max(1,(int)(art.Height*ratio)));}finally{art.Dispose();}
  }
  public static Bitmap LoadLibraryTile(string root,string id,Color background,out bool heroFound,int vivid=0){
   heroFound=false;if(!Regex.IsMatch(id??"",@"^\d{1,10}$"))return null;
   Bitmap hero=null,cover=null;
   try{
    hero=FindHero(root,id);heroFound=hero!=null;
    if(hero==null)cover=FindCover(root,id);
    return ArtworkScene.RenderLibraryTile(hero,cover,background,vivid);
   }finally{if(hero!=null)hero.Dispose();if(cover!=null)cover.Dispose();}
  }
  public static Artwork Load(string root,string id){
   Artwork art=new Artwork();art.Accent=Fallback(id);
   if(!Regex.IsMatch(id??"",@"^\d{1,10}$"))return art;
   try{art.Cover=FindCover(root,id);}catch{}
   try{art.Hero=FindHero(root,id);}catch{}
   try{art.Accent=Pick(art.Cover??art.Hero,id);}catch{}
   return art;
  }
 }
 // The verified Microsoft WebView2 SDK is shipped as ordinary build-time dependencies.
 // AeroGuide never installs executable components, recompiles itself, or copies DLLs from old versions.
 static class GuideSdk {
  public const string Version="1.0.3719.77";
  public const string RuntimeUrl="https://developer.microsoft.com/en-us/microsoft-edge/webview2/#download";
  static readonly string Base=AppDomain.CurrentDomain.BaseDirectory;
  public static bool Ready(){
   return new[]{"Microsoft.Web.WebView2.Core.dll","Microsoft.Web.WebView2.WinForms.dll","WebView2Loader.dll"}.All(n=>File.Exists(Path.Combine(Base,n)));
  }
  public static Type LoadControlType(){
   if(!Ready())throw new InvalidOperationException("Extract the complete official AeroGuide package, including the WebView2 DLLs.");
   return typeof(Microsoft.Web.WebView2.WinForms.WebView2);
  }
 }
 // In-app Store is for browsing public Steam pages. Account and checkout
 // stay in the user's regular browser; no Steam credentials are imported.
 static class SteamStoreNavigation {
  internal const string Home="https://store.steampowered.com/";
  internal static bool Allowed(string url){
   Uri u;if(!Uri.TryCreate(url,UriKind.Absolute,out u)||u.Scheme!="https"||!u.IsDefaultPort||!String.IsNullOrEmpty(u.UserInfo)||!u.IdnHost.Equals("store.steampowered.com",StringComparison.OrdinalIgnoreCase))return false;
   string path;
   try{path=Uri.UnescapeDataString(u.AbsolutePath).Replace('\\','/').ToLowerInvariant();}catch{return false;}
   if(path.Contains("%")||path.Contains("//")||path.Contains("/../")||path.Contains("/./"))return false;
   // Restrict account and purchase entry points. Public app, search, curated
   // collections, wishlist previews and age gates remain browseable.
   string[] segments=path.Split(new[]{'/'},StringSplitOptions.RemoveEmptyEntries);
   string[] restricted={"login","logout","account","checkout","cart","join","register","wallet","accountdata","twofactor","purchase","payment"};
   return !segments.Any(p=>restricted.Contains(p,StringComparer.OrdinalIgnoreCase));
  }
  internal static string Search(string query){return Home+"search/?term="+Uri.EscapeDataString((query??"").Trim());}
 }
 // Store focus mode uses the actual client viewport, not the dashboard's
 // fixed-aspect letterboxed panel. Only one low-profile touch toolbar remains.
 // The game-case shelf remains independent of the featured title artwork.
 // Fullscreen on a secondary monitor needs both physical monitor bounds and
 // explicit Shell notification. Repair only AeroGuide's own topmost z-order.
 static class FullscreenWindowPolicy {
  internal const uint NoSize=0x0001,NoMove=0x0002,NoActivate=0x0010,NoOwnerZOrder=0x0200;
  internal const uint RaiseFlags=NoSize|NoMove|NoActivate|NoOwnerZOrder;
  internal static Rectangle Bounds(Rectangle monitor,Rectangle work,bool fullscreen){
   if(fullscreen)return monitor;
   int width=Math.Max(1,Math.Min(work.Width-40,1280)),height=Math.Max(1,Math.Min(work.Height-40,420));
   return new Rectangle(work.X+Math.Min(20,Math.Max(0,work.Width-width)),work.Y+Math.Min(20,Math.Max(0,work.Height-height)),width,height);
  }
  internal static bool WantsFullscreen(bool fullscreen,bool visible,bool minimized,bool handoff,bool closing,bool displayPresent){
   return fullscreen&&visible&&!minimized&&!handoff&&!closing&&displayPresent;
  }
  internal static bool IsTaskbar(string name){return name=="Shell_TrayWnd"||name=="Shell_SecondaryTrayWnd";}
  internal static bool TaskbarOverlaps(string name,bool visible,Rectangle taskbar,Rectangle monitor){
   Rectangle overlap=Rectangle.Intersect(taskbar,monitor);return visible&&IsTaskbar(name)&&overlap.Width>0&&overlap.Height>0;
  }
  internal static bool Occludes(string name,bool visible,Rectangle taskbar,Rectangle monitor){
   Rectangle overlap=Rectangle.Intersect(taskbar,monitor);
   // Ignore the collapsed one/two-pixel auto-hide activation strip.
   return TaskbarOverlaps(name,visible,taskbar,monitor)&&Math.Min(overlap.Width,overlap.Height)>2;
  }
  internal static bool CanRaise(bool markedFullscreen,bool keepAbove,bool modal,bool overlap,bool knownForeground,bool foregroundOurs,bool foregroundTarget,bool shellInteraction){
   // A Start or Search surface on the MAIN monitor must not suspend the
   // companion on EDGE. Only defer for shell/user interaction on EDGE itself.
   return markedFullscreen&&keepAbove&&!modal&&overlap&&knownForeground&&!(shellInteraction&&foregroundTarget)&&(foregroundOurs||!foregroundTarget);
  }
 }
 sealed class FullscreenRegistration {
  IntPtr marked;Rectangle markedBounds;double lastAttempt=Double.NegativeInfinity;
  internal IntPtr Marked{get{return marked;}}
  internal bool Due(IntPtr hwnd,Rectangle bounds,double now){
   return hwnd!=IntPtr.Zero&&(marked!=hwnd||markedBounds!=bounds)&&now-lastAttempt>=2;
  }
  internal void Record(IntPtr hwnd,Rectangle bounds,double now,bool succeeded){
   lastAttempt=now;if(succeeded){marked=hwnd;markedBounds=bounds;}
  }
  internal void Reset(){marked=IntPtr.Zero;markedBounds=Rectangle.Empty;lastAttempt=Double.NegativeInfinity;}
 }
 static class FullscreenShell {
  [ComImport,Guid("602D4995-B13A-429B-A66E-1935E44F4317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface ITaskbarList2 {
   [PreserveSig]int HrInit();
   [PreserveSig]int AddTab(IntPtr hwnd);
   [PreserveSig]int DeleteTab(IntPtr hwnd);
   [PreserveSig]int ActivateTab(IntPtr hwnd);
   [PreserveSig]int SetActiveAlt(IntPtr hwnd);
   [PreserveSig]int MarkFullscreenWindow(IntPtr hwnd,[MarshalAs(UnmanagedType.Bool)]bool fullscreen);
  }
  [StructLayout(LayoutKind.Sequential)] internal struct NativeRect {internal int Left,Top,Right,Bottom;internal Rectangle ToRectangle(){return Rectangle.FromLTRB(Left,Top,Right,Bottom);}}
  [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr hwnd,uint command);
  [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr hwnd,uint flags);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr hwnd,StringBuilder buffer,int count);
  [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr hwnd);
  [DllImport("user32.dll")]internal static extern bool IsWindowEnabled(IntPtr hwnd);
  [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr hwnd,out NativeRect rect);
  [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint processId);
  [DllImport("user32.dll",SetLastError=true)]static extern bool SetWindowPos(IntPtr hwnd,IntPtr insertAfter,int x,int y,int width,int height,uint flags);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string className,string caption);
  [DllImport("user32.dll",EntryPoint="GetWindowLongW")]static extern int GetWindowLong(IntPtr hwnd,int index);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]internal static extern uint RegisterWindowMessage(string name);
  internal const int GuardInterval=125;
  internal const uint ForegroundEvent=3,ShowEvent=0x8002,ReorderEvent=0x8004,LocationEvent=0x800B;
  delegate void WinEventProc(IntPtr hook,uint evt,IntPtr hwnd,int objectId,int childId,uint thread,uint time);
  [DllImport("user32.dll")]static extern IntPtr SetWinEventHook(uint first,uint last,IntPtr module,WinEventProc callback,uint process,uint thread,uint flags);
  [DllImport("user32.dll")]static extern bool UnhookWinEvent(IntPtr hook);
  // Out-of-context window-state notifications only. No input hooks, no process
  // injection, and no changes to Explorer windows or taskbar preferences.
  internal sealed class Watch : IDisposable {
   readonly WinEventProc callback;readonly List<IntPtr> hooks=new List<IntPtr>();readonly Action changed;
   internal Watch(Action notify){
    changed=notify;callback=OnEvent;
    foreach(uint evt in new[]{ForegroundEvent,ShowEvent,ReorderEvent,LocationEvent}){
     IntPtr hook=SetWinEventHook(evt,evt,IntPtr.Zero,callback,0,0,2); // WINEVENT_OUTOFCONTEXT | SKIPOWNPROCESS
     if(hook!=IntPtr.Zero)hooks.Add(hook);
    }
   }
   void OnEvent(IntPtr hook,uint evt,IntPtr hwnd,int objectId,int childId,uint thread,uint time){
    if(hwnd==IntPtr.Zero)return;
    try{if(evt==ForegroundEvent||(objectId==0&&childId==0&&FullscreenWindowPolicy.IsTaskbar(ClassName(hwnd))))changed();}catch{}
   }
   public void Dispose(){foreach(IntPtr hook in hooks)UnhookWinEvent(hook);hooks.Clear();}
  }
  internal static bool Mark(IntPtr hwnd,bool value){
   if(hwnd==IntPtr.Zero)return false;
   object shell=null;
   try{
    shell=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("56FDF344-FD6D-11D0-958A-006097C9A090")));
    ITaskbarList2 taskbar=(ITaskbarList2)shell;
    return taskbar.HrInit()>=0&&taskbar.MarkFullscreenWindow(hwnd,value)>=0;
   }catch{return false;}finally{if(shell!=null&&Marshal.IsComObject(shell))try{Marshal.FinalReleaseComObject(shell);}catch{}}
  }
  static string ClassName(IntPtr hwnd){StringBuilder name=new StringBuilder(256);return GetClassName(hwnd,name,name.Capacity)>0?name.ToString():"";}
  internal static bool TaskbarAbove(IntPtr hwnd,Rectangle monitor){
   if(hwnd==IntPtr.Zero)return false;
   try{
    // Find only the shell taskbars touching this monitor first. This avoids
    // GetClassName on thousands of unrelated windows every guard tick.
    var candidates=new HashSet<IntPtr>();
    foreach(string name in new[]{"Shell_TrayWnd","Shell_SecondaryTrayWnd"}){
     IntPtr previous=IntPtr.Zero;
     for(int i=0;i<32;i++){
      IntPtr bar=FindWindowEx(IntPtr.Zero,previous,name,null);if(bar==IntPtr.Zero||bar==previous)break;previous=bar;
      NativeRect rect;
      if(IsWindowVisible(bar)&&GetWindowRect(bar,out rect)&&FullscreenWindowPolicy.Occludes(name,true,rect.ToRectangle(),monitor))candidates.Add(bar);
     }
    }
    if(candidates.Count==0)return false;
    // GW_HWNDPREV walks only windows above AeroGuide.
    var seen=new HashSet<IntPtr>();
    for(IntPtr w=GetWindow(hwnd,3);w!=IntPtr.Zero&&seen.Count<2048&&seen.Add(w);w=GetWindow(w,3))if(candidates.Contains(w))return true;
   }catch{}
   return false;
  }
  static bool ShellInteraction(IntPtr hwnd){
   string name=ClassName(hwnd);if(FullscreenWindowPolicy.IsTaskbar(name))return true;
   try{uint pid;GetWindowThreadProcessId(hwnd,out pid);if(pid!=0)using(Process p=Process.GetProcessById((int)pid)){
    return new[]{"StartMenuExperienceHost","SearchHost","SearchApp","ShellExperienceHost","ScreenClippingHost"}.Any(n=>n.Equals(p.ProcessName,StringComparison.OrdinalIgnoreCase));
   }}catch{}
   return false;
  }
  internal static bool TryRepair(IntPtr hwnd,Screen target,bool keepAbove,bool modal,bool overlap){
   if(hwnd==IntPtr.Zero||target==null||!overlap||!keepAbove||modal)return false;
   try{
    IntPtr fg=GetForegroundWindow();bool known=fg!=IntPtr.Zero,ours=known&&(fg==hwnd||GetAncestor(fg,2)==hwnd);
    bool same=known&&String.Equals(Screen.FromHandle(fg).DeviceName,target.DeviceName,StringComparison.OrdinalIgnoreCase);
    // Only inspect shell processes if they are actually foreground on EDGE.
    bool shell=known&&same&&ShellInteraction(fg);
    if(!FullscreenWindowPolicy.CanRaise(true,keepAbove,modal,overlap,known,ours,same,shell))return false;
    // An already-topmost window must move to the TOP of its topmost band,
    // not merely be assigned HWND_TOPMOST again below other topmost windows.
    bool topmost=(GetWindowLong(hwnd,-20)&8)!=0; // GWL_EXSTYLE / WS_EX_TOPMOST
    return SetWindowPos(hwnd,topmost?IntPtr.Zero:new IntPtr(-1),0,0,0,0,FullscreenWindowPolicy.RaiseFlags);
   }catch{return false;}
  }
 }
 static class OverviewCaseShelf {
  internal static readonly RectangleF Stage=new RectangleF(882,96,368,137);
  internal static readonly RectangleF Clip=new RectangleF(915,97,302,136);
  internal static readonly RectangleF Arc=new RectangleF(914,194,306,47);
  internal const float Dim=0.36f;
 }
 // A dedicated landscape thumbnail beside the Overview title. No controls or
 // panels change size. Fit uses the entire real asset rather than cropping it.
 static class OverviewTitleArt {
  internal static readonly RectangleF Art=new RectangleF(773,4,132,46);
  internal static readonly RectangleF Title=new RectangleF(913,5,197,44);
  internal static RectangleF Fit(int width,int height,RectangleF area){
   if(width<=0||height<=0||area.Width<=0||area.Height<=0)return RectangleF.Empty;
   float ratio=Math.Min(area.Width/width,area.Height/height);
   float w=width*ratio,h=height*ratio;
   return new RectangleF(area.X+(area.Width-w)/2,area.Y+(area.Height-h)/2,w,h);
  }
  internal static void Draw(Graphics g,Bitmap image,RectangleF area,int vivid){
   if(image==null)return;
   RectangleF dest=Fit(image.Width,image.Height,area);
   if(dest.IsEmpty)return;
   VividColor.Draw(g,image,dest,new RectangleF(0,0,image.Width,image.Height),vivid);
  }
 }
 // NavDock chrome lives in a fixed outer canvas. Only the content region is
 // remapped, so every painted control, hit target and native WebView shares
 // the same transform after the user changes orientation or visibility.
 sealed class DashboardDock {
  internal const string Top="Top",Left="Left";
  internal const float ContentTop=55,ContentBottom=326,CompactFooterTop=318,RailWidth=42;
  internal static readonly RectangleF Source=RectangleF.FromLTRB(0,ContentTop,1280,ContentBottom);
  internal static readonly string[] Tabs={"Overview","Library","Achievements","Intel","Themes","Settings"};
  internal readonly bool IsLeft,Hidden;
  internal DashboardDock(string position,bool hidden){IsLeft=Normalize(position)==Left;Hidden=hidden;}
  internal static string Normalize(string position){return String.Equals(position,Left,StringComparison.OrdinalIgnoreCase)?Left:Top;}
  internal bool Classic{get{return !IsLeft&&!Hidden;}}
  internal RectangleF Body{
   get{if(Classic)return Source;
    return RectangleF.FromLTRB(IsLeft?(Hidden?20:RailWidth):0,IsLeft?0:19,1280,CompactFooterTop);}
  }
  internal float ScaleX{get{return Body.Width/Source.Width;}}
  internal float ScaleY{get{return Body.Height/Source.Height;}}
  internal RectangleF Map(RectangleF r){RectangleF b=Body;return new RectangleF(b.X+r.X*ScaleX,b.Y+(r.Y-ContentTop)*ScaleY,r.Width*ScaleX,r.Height*ScaleY);}
  internal PointF Map(PointF p){RectangleF b=Body;return new PointF(b.X+p.X*ScaleX,b.Y+(p.Y-ContentTop)*ScaleY);}
  internal PointF Unmap(PointF p){RectangleF b=Body;return new PointF((p.X-b.X)/ScaleX,ContentTop+(p.Y-b.Y)/ScaleY);}
  internal RectangleF NavigationArea{get{return Hidden?RectangleF.Empty:IsLeft?new RectangleF(0,42,RailWidth,232):new RectangleF(174,9,450,42);}}
  internal RectangleF ChromeArea{get{return IsLeft?new RectangleF(0,0,Hidden?20:RailWidth,CompactFooterTop):new RectangleF(0,0,1280,Hidden?19:55);}}
  internal RectangleF Toggle{get{return IsLeft?(Hidden?new RectangleF(1,8,18,35):new RectangleF(4,278,34,33)):(Hidden?new RectangleF(8,1,46,17):new RectangleF(150,12,23,32));}}
  internal RectangleF Button(string name){
   int index=Array.IndexOf(Tabs,name);if(index<0||Hidden)return RectangleF.Empty;
   if(IsLeft)return new RectangleF(4,43+index*38,34,34);
   float tx=176;
   for(int i=0;i<Tabs.Length;i++){string t=Tabs[i];float w=t=="Achievements"?102:t=="Overview"?76:t=="Library"?63:t=="Intel"?45:66;
    if(i==index)return new RectangleF(tx,12,w,32);tx+=w+5;}
   return RectangleF.Empty;
  }
  internal RectangleF Rail(string name){RectangleF r=Button(name);if(r.IsEmpty)return r;return IsLeft?new RectangleF(1,r.Y+5,2,r.Height-10):new RectangleF(r.X+5,46,r.Width-10,2);}
  internal Rectangle NativeBounds(Size size,RectangleF logical){
   float sc=StoreViewport.Scale(size);if(sc<=0)return Rectangle.Empty;RectangleF r=Map(logical);
   float ox=(size.Width-1280*sc)/2,oy=(size.Height-360*sc)/2;
   return Rectangle.FromLTRB((int)Math.Round(ox+r.Left*sc),(int)Math.Round(oy+r.Top*sc),(int)Math.Round(ox+r.Right*sc),(int)Math.Round(oy+r.Bottom*sc));
  }
  // When enlarging a band's vertical space, keep portraits, icons and cases
  // at their original proportions instead of stretching the game artwork.
  internal RectangleF UniformSlot(RectangleF r){
   float ratio=ScaleX/ScaleY;if(ratio>=1)return r;
   float height=r.Height*ratio;return new RectangleF(r.X,r.Y+(r.Height-height)/2,r.Width,height);
  }
 }
 static class DockGlyph {
  internal static void Draw(Graphics g,string name,RectangleF slot,Color color){
   GraphicsState saved=g.Save();
   try{
    float d=Math.Min(19,Math.Min(slot.Width,slot.Height)*.7f);
    g.TranslateTransform(slot.X+(slot.Width-d)/2,slot.Y+(slot.Height-d)/2);
    g.ScaleTransform(d/24,d/24);
    using(Pen p=new Pen(color,1.9f)){p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
     if(name=="Overview"){
      g.DrawLines(p,new[]{new PointF(3,11),new PointF(12,3),new PointF(21,11)});g.DrawLines(p,new[]{new PointF(5,10),new PointF(5,21),new PointF(10,21),new PointF(10,15),new PointF(14,15),new PointF(14,21),new PointF(19,21),new PointF(19,10)});
     }else if(name=="Library"){
      g.DrawRectangle(p,3,5,5,15);g.DrawRectangle(p,10,5,5,15);g.DrawPolygon(p,new[]{new PointF(17,6),new PointF(21,5),new PointF(24,19),new PointF(20,20)});
     }else if(name=="Achievements"){
      g.DrawLines(p,new[]{new PointF(6,4),new PointF(18,4),new PointF(18,10),new PointF(15,14),new PointF(9,14),new PointF(6,10),new PointF(6,4)});
      g.DrawArc(p,1,5,9,9,80,210);g.DrawArc(p,14,5,9,9,250,210);g.DrawLine(p,12,14,12,20);g.DrawLine(p,7,21,17,21);
     }else if(name=="Intel"){
      g.DrawEllipse(p,3,3,18,18);g.DrawLine(p,12,10,12,17);using(Brush b=new SolidBrush(color))g.FillEllipse(b,11,6,2,2);
     }else if(name=="Themes"){
      g.DrawPolygon(p,new[]{new PointF(12,2),new PointF(15,9),new PointF(22,12),new PointF(15,15),new PointF(12,22),new PointF(9,15),new PointF(2,12),new PointF(9,9)});
      g.DrawLine(p,19,3,19,7);g.DrawLine(p,17,5,21,5);
     }else{
      var outline=new List<PointF>();
      for(int i=0;i<32;i++){double a=i*Math.PI/16;float r=i%4==0||i%4==3?10.5f:8f;outline.Add(new PointF(12+r*(float)Math.Cos(a),12+r*(float)Math.Sin(a)));}
      g.DrawPolygon(p,outline.ToArray());g.DrawEllipse(p,9,9,6,6);
     }
    }
   }finally{g.Restore(saved);}
  }
 }
 static class CompactPanelLayout {
  internal static RectangleF Frame(float x,float y,float width,float height){
   float right=x+width;
   float left=x==16f?4f:x-4f;
   right=right==1264f?1276f:right+4f;
   return RectangleF.FromLTRB(left,y-7,right,y+height+9);
  }
  internal static float Hairline(float scale){return 1f/Math.Max(0.001f,scale);}
  // One shallow toolbar, 44 physical pixels high on the native EDGE.
  // Both the painted controls and native WebView2 child use these bounds.
  internal const float GuideButtonHeight=22f;
  internal static RectangleF GuideFrame(bool expanded){return Frame(420,64,expanded?844:436,250);}
  internal static RectangleF GuideMark(bool expanded){RectangleF p=GuideFrame(expanded);return new RectangleF(p.Left+7,p.Top+5.5f,18,15);}
  internal static RectangleF GuideTitle(bool expanded){RectangleF p=GuideFrame(expanded);return expanded?new RectangleF(p.Left+28,p.Top+2,102,GuideButtonHeight):RectangleF.Empty;}
  // Auto, game guides, search, back, reload, external, expand/shrink.
  internal static RectangleF[] GuideButtons(bool expanded){
   RectangleF p=GuideFrame(expanded);float y=p.Top+2,h=GuideButtonHeight,left=p.Left+28+(expanded?108:0),right=p.Right-5;
   return new[]{
    new RectangleF(left,y,62,h),new RectangleF(left+66,y,90,h),new RectangleF(left+160,y,60,h),
    new RectangleF(right-157,y,27,h),new RectangleF(right-126,y,27,h),new RectangleF(right-95,y,27,h),new RectangleF(right-64,y,64,h)
   };
  }
  internal static RectangleF GuideBrowser(bool expanded){
   RectangleF r=GuideFrame(expanded);
   return RectangleF.FromLTRB(r.Left+2,r.Top+2+GuideButtonHeight+2,r.Right-2,r.Bottom-2);
  }
  internal static Rectangle GuideBrowserBounds(Size size,bool expanded){
   float scale=Math.Min(size.Width/1280f,size.Height/360f);if(scale<=0)return Rectangle.Empty;
   float ox=(size.Width-1280*scale)/2f,oy=(size.Height-360*scale)/2f;
   RectangleF r=GuideBrowser(expanded);
   return Rectangle.FromLTRB((int)Math.Round(ox+r.Left*scale),(int)Math.Round(oy+r.Top*scale),(int)Math.Round(ox+r.Right*scale),(int)Math.Round(oy+r.Bottom*scale));
  }
 }
 // The wheel owns its images independently of the dashboard artwork cache.
 // All operations run on the UI thread; background workers only deliver new bitmaps.
 sealed class WheelArtworkCache:IDisposable {
  sealed class Entry {public Bitmap Image;public long Used;}
  readonly Dictionary<string,Entry> entries=new Dictionary<string,Entry>();
  readonly int capacity;long clock;
  internal WheelArtworkCache(int capacity){this.capacity=Math.Max(1,capacity);}
  internal int Count{get{return entries.Count;}}
  internal static bool Portrait(Bitmap image){return image!=null&&image.Height>image.Width*1.12;}
  internal static bool Better(Bitmap candidate,Bitmap previous){
   if(candidate==null)return false;if(previous==null)return true;
   if(Portrait(candidate)!=Portrait(previous))return Portrait(candidate);
   return (long)candidate.Width*candidate.Height>(long)previous.Width*previous.Height;
  }
  internal Bitmap Get(string id){Entry e;if(!entries.TryGetValue(id,out e))return null;e.Used=++clock;return e.Image;}
  // Takes ownership even when the incoming image is rejected. A failed or lower
  // quality refresh must never remove a successful cover.
  internal bool Offer(string id,Bitmap candidate,ISet<string> pinned,out string evicted){
   evicted=null;if(candidate==null)return false;
   Entry old;
   if(entries.TryGetValue(id,out old)){
    old.Used=++clock;if(Object.ReferenceEquals(candidate,old.Image))return false;
    if(!Better(candidate,old.Image)){candidate.Dispose();return false;}
    Bitmap previous=old.Image;old.Image=candidate;previous.Dispose();return true;
   }
   if(entries.Count>=capacity){
    var victim=entries.Where(p=>pinned==null||!pinned.Contains(p.Key)).OrderBy(p=>p.Value.Used).FirstOrDefault();
    if(victim.Key==null){candidate.Dispose();return false;}
    evicted=victim.Key;entries.Remove(evicted);victim.Value.Image.Dispose();
   }
   entries[id]=new Entry(){Image=candidate,Used=++clock};return true;
  }
  public void Dispose(){foreach(Entry e in entries.Values)e.Image.Dispose();entries.Clear();}
 }
 // Never present an unfinished scene. The two reusable surfaces preserve the
 // previous complete image even if GDI+ rejects a new frame.
 sealed class WheelFrameBuffer:IDisposable {
  Bitmap front,back;
  internal Bitmap Frame{get{return front;}}
  internal bool Render(Size size,Action<Graphics> draw){
   if(size.Width<=0||size.Height<=0)return false;
   if(front!=null&&front.Size!=size)Dispose();
   if(back!=null&&back.Size!=size){back.Dispose();back=null;}
   if(back==null)back=new Bitmap(size.Width,size.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
   try{using(Graphics g=Graphics.FromImage(back)){
    g.Clear(Color.Transparent);g.SmoothingMode=SmoothingMode.AntiAlias;
    g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
    draw(g);
   }}catch(ExternalException ex){Debug.WriteLine(ex);return false;}
     catch(ArgumentException ex){Debug.WriteLine(ex);return false;}
   Bitmap previous=front;front=back;back=previous;return true;
  }
  public void Dispose(){if(front!=null)front.Dispose();if(back!=null)back.Dispose();front=back=null;}
 }
 static class LibraryCaseLayout {
  internal static readonly RectangleF Stage=new RectangleF(30,142,740,177);
  internal static readonly RectangleF Details=new RectangleF(782,142,468,177);
  internal static readonly RectangleF Touch=new RectangleF(65,142,670,176);
  internal static readonly RectangleF Repaint=new RectangleF(28,140,1224,181);
  internal const float CenterX=400f,CenterY=226f,CaseScale=1.32f,Spacing=108f;
 }
 // A single articulated case at a time. Closing is faster than opening, and
 // the pending next selection cannot open until the previous disc retracts.
 sealed class CaseOpenMotion {
  internal string Id{get;private set;}
  internal float Amount{get;private set;}
  internal CaseOpenMotion(){Reset();}
  internal void Reset(){Id="";Amount=0;}
  internal float For(string id){return Id==id?Amount:0f;}
  internal bool Advance(string requested,double seconds){
   requested=requested??"";float before=Amount;string prior=Id;
   float step=(float)MotionTiming.Delta(seconds);
   if(Id!=requested&&Amount>0){
    Amount=Math.Max(0,Amount-step/0.24f);
    if(Amount==0)Id="";
   }else if(requested!=""){
    Id=requested;Amount=Math.Min(1,Amount+step/0.44f);
   }else Reset();
   return prior!=Id||Math.Abs(before-Amount)>0.00001f;
  }
 }
 // The lid pivots about the left spine in 3D. The disc is projected in the
 // parallel tray plane, so its round silhouette, center bore and printed
 // label share the same perspective as the case rather than a flat sticker.
 sealed class PhysicalCasePose {
  internal readonly float Width,Height,Depth,Cx,Cy,Factor,Open,LidAngle,DiscX,DiscRadius,DiscZ;
  internal readonly double Yaw,Pitch;
  internal static float Smooth(float p){p=Math.Max(0,Math.Min(1,p));return p*p*(3-2*p);}
  internal PhysicalCasePose(double distance,bool library,float amount){
   float d=(float)distance,abs=Math.Abs(d),size=library?LibraryCaseLayout.CaseScale:1f;
   Factor=Math.Max(0.58f,1-0.155f*abs);
   Open=Smooth(amount/0.72f);
   float frameScale=1-0.045f*Open;
   Width=82*Factor*size*frameScale;Height=118*Factor*size*frameScale;Depth=12.5f*Factor*size*frameScale;
   Cx=library?LibraryCaseLayout.CenterX+d*LibraryCaseLayout.Spacing:1066+d*61;
   Cy=(library?LibraryCaseLayout.CenterY+abs*6*size:157.5f+abs*6)-1.4f*size*Open;
   Yaw=-0.25-Math.Sign(d)*Math.Min(0.92,abs*0.66);
   Pitch=-0.15-abs*0.018+0.055f*Open;
   LidAngle=0.56f*Open;
   DiscX=Width*0.33f*Smooth((amount-0.26f)/0.74f);
   DiscRadius=Width*0.40f;DiscZ=Depth/2+0.7f*size;
  }
  internal PointF Project(float x,float y,float z){
   double rx=x*Math.Cos(Yaw)+z*Math.Sin(Yaw),rz=-x*Math.Sin(Yaw)+z*Math.Cos(Yaw);
   return new PointF(Cx+(float)rx,Cy+(float)(y*Math.Cos(Pitch)-rz*Math.Sin(Pitch)));
  }
  internal PointF Lid(float u,float v,float normal=0f){
   float cos=(float)Math.Cos(LidAngle),sin=(float)Math.Sin(LidAngle),length=Width*u;
   return Project(-Width/2+length*cos-normal*sin,Height*(v-0.5f),Depth/2+length*sin+normal*cos);
  }
  internal PointF[] Tray(float insetX=0f,float insetY=0f){
   float l=-Width/2+insetX,r=Width/2-insetX,t=-Height/2+insetY,b=Height/2-insetY,z=Depth/2;
   return new[]{Project(l,t,z),Project(r,t,z),Project(r,b,z),Project(l,b,z)};
  }
  internal PointF[] Disc(float radius,float x,float z){
   var points=new PointF[64];
   for(int i=0;i<points.Length;i++){
    double angle=i*Math.PI*2/points.Length;
    points[i]=Project(x+radius*(float)Math.Cos(angle),radius*(float)Math.Sin(angle),z);
   }
   return points;
  }
  internal static RectangleF Bounds(IEnumerable<PointF> points){
   var a=points.ToArray();return RectangleF.FromLTRB(a.Min(p=>p.X),a.Min(p=>p.Y),a.Max(p=>p.X),a.Max(p=>p.Y));
  }
 }
 static class PhysicalCaseArt {
  static GraphicsPath Ring(PhysicalCasePose pose,float outer,float inner,float x,float z){
   var path=new GraphicsPath(FillMode.Alternate);path.AddPolygon(pose.Disc(outer,x,z));
   if(inner>0){path.AddPolygon(pose.Disc(inner,x,z));}return path;
  }
  internal static void DrawTray(Graphics g,PhysicalCasePose pose,Color bg,Color tint){
   PointF[] outer=pose.Tray(),inner=pose.Tray(pose.Width*0.055f,pose.Height*0.045f);
   using(SolidBrush body=new SolidBrush(ArtworkScene.Mix(bg,tint,0.21f)))g.FillPolygon(body,outer);
   using(SolidBrush recess=new SolidBrush(ArtworkScene.Mix(bg,Color.Black,0.24f)))g.FillPolygon(recess,inner);
   using(Pen bevel=new Pen(ArtworkScene.Mix(bg,tint,0.42f),1f)){g.DrawPolygon(bevel,outer);g.DrawPolygon(bevel,inner);}
   // The molded disc well remains behind the sliding disc, with a hub and latch.
   using(GraphicsPath well=Ring(pose,pose.DiscRadius*1.07f,0,0,pose.Depth/2)){
    using(SolidBrush floor=new SolidBrush(ArtworkScene.Mix(bg,tint,0.11f)))g.FillPath(floor,well);
    using(Pen groove=new Pen(ArtworkScene.Mix(bg,tint,0.38f),0.9f))g.DrawPath(groove,well);
   }
   using(GraphicsPath hub=Ring(pose,pose.DiscRadius*0.16f,pose.DiscRadius*0.085f,0,pose.Depth/2)){
    using(SolidBrush plastic=new SolidBrush(ArtworkScene.Mix(bg,tint,0.36f)))g.FillPath(plastic,hub);
   }
   PointF latchA=pose.Project(pose.Width*0.425f,-pose.Height*0.065f,pose.Depth/2);
   PointF latchB=pose.Project(pose.Width*0.425f,pose.Height*0.065f,pose.Depth/2);
   using(Pen latch=new Pen(ArtworkScene.Mix(bg,tint,0.58f),2.2f)){latch.StartCap=LineCap.Round;latch.EndCap=LineCap.Round;g.DrawLine(latch,latchA,latchB);}
  }
  internal static RectangleF DrawDisc(Graphics g,PhysicalCasePose pose,Bitmap art,Color tint,int vivid){
   float r=pose.DiscRadius,x=pose.DiscX,z=pose.DiscZ,hole=r*0.10f;
   PointF[] outline=pose.Disc(r,x,z);RectangleF bounds=PhysicalCasePose.Bounds(outline);
   // Offset soft shadow gives the disc separation from the tray and lid.
   using(SolidBrush shadow=new SolidBrush(Color.FromArgb(105,0,0,0)))g.FillPolygon(shadow,outline.Select(p=>new PointF(p.X+1.8f,p.Y+2.4f)).ToArray());
   using(GraphicsPath foil=Ring(pose,r,hole,x,z))
   using(LinearGradientBrush sheen=new LinearGradientBrush(bounds,Color.FromArgb(124,153,177),Color.FromArgb(235,245,249),34f)){
    sheen.InterpolationColors=new ColorBlend(){Positions=new[]{0f,0.18f,0.37f,0.58f,0.76f,1f},Colors=new[]{
     Color.FromArgb(145,166,184),Color.FromArgb(245,239,190),Color.FromArgb(122,211,211),
     Color.FromArgb(211,187,243),Color.FromArgb(244,247,248),Color.FromArgb(118,151,183)}};
    g.FillPath(sheen,foil);
   }
   // Reuse the already-loaded cover as a printed label, leaving the metallic
   // outer tracks and transparent center bore visible. No extra art network jobs.
   float labelR=r*0.79f,hubR=r*0.19f;
   using(GraphicsPath label=Ring(pose,labelR,hubR,x,z)){
    if(art!=null){
     RectangleF src=ArtworkScene.CoverSource(art.Width,art.Height,labelR*2,labelR*2);
     PointF[] dest={pose.Project(x-labelR,-labelR,z),pose.Project(x+labelR,-labelR,z),pose.Project(x-labelR,labelR,z)};
     GraphicsState saved=g.Save();try{
      g.SetClip(label,CombineMode.Intersect);g.InterpolationMode=InterpolationMode.HighQualityBicubic;
      VividColor.Draw(g,art,dest,src,vivid);
      using(SolidBrush glaze=new SolidBrush(Color.FromArgb(38,tint)))g.FillPath(glaze,label);
     }finally{g.Restore(saved);}
    }else using(SolidBrush fallback=new SolidBrush(ArtworkScene.Mix(tint,Color.FromArgb(28,43,60),0.3f)))g.FillPath(fallback,label);
    using(Pen printEdge=new Pen(Color.FromArgb(150,35,49,65),0.6f))g.DrawPath(printEdge,label);
   }
   using(GraphicsPath center=Ring(pose,hubR,hole,x,z)){
    using(SolidBrush hub=new SolidBrush(Color.FromArgb(223,234,239)))g.FillPath(hub,center);
    using(Pen edge=new Pen(Color.FromArgb(135,86,111,126),0.75f))g.DrawPath(edge,center);
   }
   using(Pen outer=new Pen(Color.FromArgb(225,238,250,255),0.95f))g.DrawPolygon(outer,outline);
   using(Pen track=new Pen(Color.FromArgb(95,243,252,255),0.65f))g.DrawPolygon(track,pose.Disc(r*0.92f,x,z));
   return bounds;
  }
  internal static void DrawLidEdges(Graphics g,PhysicalCasePose pose,Color bg,Color tint){
   float back=-Math.Max(1.1f,pose.Width*0.024f);
   PointF tl=pose.Lid(0,0),tr=pose.Lid(1,0),br=pose.Lid(1,1);
   PointF btl=pose.Lid(0,0,back),btr=pose.Lid(1,0,back),bbr=pose.Lid(1,1,back);
   PointF[] top={btl,btr,tr,tl},edge={tr,btr,bbr,br};
   using(SolidBrush upper=new SolidBrush(ArtworkScene.Mix(bg,tint,0.35f)))g.FillPolygon(upper,top);
   using(SolidBrush side=new SolidBrush(ArtworkScene.Mix(bg,tint,0.22f)))g.FillPolygon(side,edge);
   using(Pen rim=new Pen(ArtworkScene.Mix(bg,tint,0.62f),0.75f)){g.DrawPolygon(rim,top);g.DrawPolygon(rim,edge);}
  }
 }
 static class StoreViewport {
  internal const float ToolbarHeight=32f;
  internal const int FadeMilliseconds=240;
  internal static readonly RectangleF ReturnButton=new RectangleF(8,3,166,26);
  internal static readonly RectangleF[] Tools={
   new RectangleF(180,3,62,26),new RectangleF(248,3,70,26),
   new RectangleF(324,3,78,26),new RectangleF(408,3,82,26),
   new RectangleF(496,3,132,26)
  };
  internal static float Scale(Size viewport){return Math.Min(viewport.Width/1280f,viewport.Height/360f);}
  internal static Rectangle BrowserBounds(Size viewport){
   if(viewport.Width<=0||viewport.Height<=1)return Rectangle.Empty;
   int top=Math.Max(1,Math.Min(viewport.Height-1,(int)Math.Round(ToolbarHeight*Scale(viewport))));
   return new Rectangle(0,top,viewport.Width,viewport.Height-top);
  }
  internal static float FadeOpacity(double milliseconds,bool entering){
   double p=Math.Max(0,Math.Min(1,milliseconds/FadeMilliseconds));
   float smooth=MotionTiming.Smooth(p);return entering?smooth:1-smooth;
  }
 }
 // Corsair's documented Screen Setup -> Switch Display Mode shortcut.
 // This helper only sends one explicitly requested, user-confirmed combination.
 // It has no global hook, automation timer, profile editing or key logging.
 static class EdgeWidgetShortcut {
  internal const string Default="L Ctrl+L Shift+D";
  internal const string SetupUrl="https://www.corsair.com/us/en/explorer/diy-builder/accessories/how-to-switch-between-widgets-and-monitor-on-xeneon-edge/";
  internal static string[] KeyNames(){return Enumerable.Range('A',26).Select(c=>((char)c).ToString()).Concat(Enumerable.Range(0,10).Select(n=>n.ToString(CultureInfo.InvariantCulture))).Concat(Enumerable.Range(1,12).Select(n=>"F"+n)).ToArray();}
  internal sealed class Chord {
   public string Display,Ctrl,Alt,Shift,KeyName;public ushort[] Keys;
  }
  // Legacy unqualified modifiers represented the left key in v5.4.2.
  // Keep that behavior for existing settings, but show the exact side now.
  static string ModifierToken(string token,string name){
   string compact=token.Trim().Replace(" ","").ToUpperInvariant(),upper=name.ToUpperInvariant();
   if(compact==upper||compact=="L"+upper||compact=="LEFT"+upper)return "L "+name;
   if(compact=="R"+upper||compact=="RIGHT"+upper)return "R "+name;
   return null;
  }
  internal static bool TryParse(string value,out Chord chord){
   chord=null;if(String.IsNullOrWhiteSpace(value)||value.Length>90)return false;
   string[] bits=value.Split('+');if(bits.Length<3||bits.Length>4)return false;
   string key=bits[bits.Length-1].Trim().ToUpperInvariant();
   if(!KeyNames().Contains(key,StringComparer.Ordinal))return false;
   string ctrl=null,alt=null,shift=null;
   foreach(string bit in bits.Take(bits.Length-1)){
    string t=ModifierToken(bit,"Ctrl");
    if(t!=null){if(ctrl!=null)return false;ctrl=t;continue;}
    t=ModifierToken(bit,"Alt");
    if(t!=null){if(alt!=null)return false;alt=t;continue;}
    t=ModifierToken(bit,"Shift");
    if(t!=null){if(shift!=null)return false;shift=t;continue;}
    return false;
   }
   if(ctrl==null||(alt==null&&shift==null))return false;
   ushort vk=key.Length==1?(ushort)key[0]:(ushort)(0x70+Int32.Parse(key.Substring(1),CultureInfo.InvariantCulture)-1);
   List<ushort> keys=new List<ushort>();
   keys.Add(ctrl=="R Ctrl"?(ushort)0xA3:(ushort)0xA2);
   if(alt!=null)keys.Add(alt=="R Alt"?(ushort)0xA5:(ushort)0xA4);
   if(shift!=null)keys.Add(shift=="R Shift"?(ushort)0xA1:(ushort)0xA0);
   keys.Add(vk);
   chord=new Chord(){Display=String.Join("+",new[]{ctrl,alt,shift,key}.Where(t=>t!=null)),Ctrl=ctrl,Alt=alt,Shift=shift,KeyName=key,Keys=keys.ToArray()};return true;
  }
  internal sealed class Stroke {
   public ushort Vk;public bool Up;
   public Stroke(ushort key,bool up){Vk=key;Up=up;}
  }
  internal static Stroke[] Sequence(Chord chord){
   if(chord==null||chord.Keys==null)throw new ArgumentException("Invalid iCUE shortcut.");
   return chord.Keys.Select(k=>new Stroke(k,false)).Concat(chord.Keys.Reverse().Select(k=>new Stroke(k,true))).ToArray();
  }
  // Native INPUT must have the size/alignment of the largest union member, even
  // though the feature only submits keyboard events.
  [StructLayout(LayoutKind.Sequential)]struct MouseInput{public int dx,dy;public uint mouseData,flags,time;public UIntPtr extra;}
  [StructLayout(LayoutKind.Sequential)]internal struct KeyInput{public ushort vk,scan;public uint flags,time;public UIntPtr extra;}
  [StructLayout(LayoutKind.Sequential)]struct HardwareInput{public uint message;public ushort low,high;}
  [StructLayout(LayoutKind.Explicit)]struct InputUnion{
   [FieldOffset(0)]public MouseInput mouse;
   [FieldOffset(0)]public KeyInput key;
   [FieldOffset(0)]public HardwareInput hardware;
  }
  [StructLayout(LayoutKind.Sequential)]struct NativeInput{public uint type;public InputUnion data;}
  [DllImport("user32.dll",SetLastError=true)]static extern uint SendInput(uint count,NativeInput[] input,int size);
  [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
  [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr window,out uint processId);
  [DllImport("user32.dll")]static extern IntPtr GetKeyboardLayout(uint threadId);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern uint MapVirtualKeyEx(uint code,uint mapType,IntPtr layout);
  [DllImport("user32.dll")]static extern bool IsIconic(IntPtr window);
  [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr window,int command);
  [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr window);
  internal static int InputSize(){return Marshal.SizeOf(typeof(NativeInput));}
  // Windows scan-code mode specifies the actual modifier location. Right
  // Ctrl and Right Alt use the E0 extended-key flag; Right Shift is distinct.
  // Map the final logical key to the current foreground keyboard layout once
  // for the entire chord, with the same scan code for press and release.
  internal static KeyInput KeyboardPacket(Stroke stroke,uint primaryScan=0){
   ushort scan=0;uint flags=stroke.Up?2u:0u;
   switch(stroke.Vk){
    case 0xA0:scan=0x2A;break; // Left Shift
    case 0xA1:scan=0x36;break; // Right Shift
    case 0xA2:scan=0x1D;break; // Left Control
    case 0xA3:scan=0x1D;flags|=1u;break; // Right Control (E0)
    case 0xA4:scan=0x38;break; // Left Alt
    case 0xA5:scan=0x38;flags|=1u;break; // Right Alt (E0)
   }
   if(scan==0&&primaryScan!=0){
    if(primaryScan>0xffff||(primaryScan&0xff)==0||((primaryScan&0xff00)!=0&&(primaryScan&0xff00)!=0xe000))throw new InvalidOperationException("The chosen key has no supported keyboard scan code.");
    scan=(ushort)(primaryScan&0xff);if((primaryScan&0xff00)==0xe000)flags|=1u;
   }
   if(scan!=0)return new KeyInput(){vk=0,scan=scan,flags=flags|8u};
   return new KeyInput(){vk=stroke.Vk,flags=flags};
  }
  static NativeInput Native(Stroke stroke,uint primaryScan){
   return new NativeInput(){type=1,data=new InputUnion(){key=KeyboardPacket(stroke,primaryScan)}};
  }
  internal static bool ICueRunning(){
   try{Process[] p=Process.GetProcessesByName("iCUE");try{return p.Length>0;}finally{foreach(Process process in p)process.Dispose();}}catch{return false;}
  }
  // Optional: use only a running iCUE application's normal main window.
  // Respect Windows foreground restrictions; no forced activation tricks.
  internal static void FocusICue(){
   Process[] processes=Process.GetProcessesByName("iCUE");
   try{
    foreach(Process p in processes){
     IntPtr window=p.MainWindowHandle;
     if(window==IntPtr.Zero)continue;
     if(IsIconic(window))ShowWindowAsync(window,9);
     SetForegroundWindow(window);
     Thread.Sleep(170);
     uint id;GetWindowThreadProcessId(GetForegroundWindow(),out id);
     if(id==(uint)p.Id)return;
    }
   }finally{foreach(Process p in processes)p.Dispose();}
   throw new InvalidOperationException("Windows could not focus iCUE. Open its main window first, or turn off Focus iCUE before sending in AeroGuide Settings.");
  }
  // A single physical-style chord, never a repeated shortcut. Short holds let
  // applications which sample key state observe the modifiers and main key.
  internal const int ModifierLeadMs=65,KeyHoldMs=145,ReleaseGapMs=35;
  internal static int DispatchTimed(Chord chord,Func<Stroke[],int> submit,Action<int> delay,Func<bool> stillFocused){
   Stroke[] sequence=Sequence(chord);int n=chord.Keys.Length,total=0;
   List<ushort> pressed=new List<ushort>();bool failed=false;
   Action<Stroke[]> send=strokes=>{
    int accepted=submit(strokes);
    if(accepted<0||accepted>strokes.Length)throw new InvalidOperationException("Unexpected Windows keyboard input result.");
    total+=accepted;
    foreach(Stroke stroke in strokes.Take(accepted)){
     if(stroke.Up)pressed.Remove(stroke.Vk);else pressed.Add(stroke.Vk);
    }
    if(accepted!=strokes.Length)throw new InvalidOperationException("Windows accepted only "+accepted+" of "+strokes.Length+" keyboard events in a shortcut phase. The shortcut was not retried.");
   };
   try{
    send(sequence.Take(n-1).ToArray());delay(ModifierLeadMs);
    if(stillFocused!=null&&!stillFocused())throw new InvalidOperationException("The active window changed before the shortcut key. Tap iCUE Widgets again.");
    send(new[]{sequence[n-1]});delay(KeyHoldMs);
    send(new[]{sequence[n]});delay(ReleaseGapMs);
    send(sequence.Skip(n+1).ToArray());
   }catch{failed=true;throw;}
   finally{
    // Release only down events that Windows actually accepted, even if a
    // later phase was rejected. Never replay a modifier-down or main key-down.
    if(pressed.Count>0){
     Stroke[] releases=pressed.AsEnumerable().Reverse().Select(vk=>new Stroke(vk,true)).ToArray();
     int released=submit(releases);
     if(released!=releases.Length)throw new InvalidOperationException("Windows did not accept all key releases. Press and release the configured physical keys once if a modifier feels stuck.");
     if(!failed)throw new InvalidOperationException("Incomplete shortcut sequence.");
    }
   }
   return total;
  }
  internal static int Send(string configured,bool focusICue){
   Chord chord;if(!TryParse(configured,out chord))throw new InvalidOperationException("Configure the iCUE shortcut first.");
   // Only inspect current state of modifiers and this exact key during the
   // explicit tap. Never install hooks, capture typed text or log input.
   Action ensureReleased=()=>{
    foreach(int vk in new[]{0x10,0x11,0x12,0x5B,0x5C,(int)chord.Keys.Last()})
     if((GetAsyncKeyState(vk)&0x8000)!=0)throw new InvalidOperationException("Release the keyboard modifiers and shortcut key, then tap Widgets again.");
   };
   ensureReleased();
   if(focusICue)FocusICue();
   ensureReleased();
   IntPtr foreground=GetForegroundWindow();
   if(foreground==IntPtr.Zero)throw new InvalidOperationException("No active Windows window. Try the shortcut again.");
   uint pid;uint thread=GetWindowThreadProcessId(foreground,out pid);
   if(thread==0)throw new InvalidOperationException("Could not determine the active keyboard layout.");
   uint scan=MapVirtualKeyEx(chord.Keys.Last(),4,GetKeyboardLayout(thread));
   if(scan==0)throw new InvalidOperationException("Windows could not map the shortcut key in the active keyboard layout.");
   // Validate the primary key packet before any modifiers are pressed.
   KeyboardPacket(new Stroke(chord.Keys.Last(),false),scan);
   return DispatchTimed(chord,strokes=>{
    NativeInput[] packets=strokes.Select(stroke=>Native(stroke,scan)).ToArray();
    return (int)SendInput((uint)packets.Length,packets,InputSize());
   },ms=>Thread.Sleep(ms),()=>GetForegroundWindow()==foreground);
  }
 }
 enum PadCommand {None,Up,Down,Left,Right,Select,Back,PreviousTab,NextTab,PreviousCase,NextCase,Browser,WebBack}
 static class PadNavigation {
  [StructLayout(LayoutKind.Sequential)]
  internal struct Gamepad {public ushort Buttons;public byte LeftTrigger,RightTrigger;public short LeftX,LeftY,RightX,RightY;}
  [StructLayout(LayoutKind.Sequential)]
  internal struct State {public uint Packet;public Gamepad Pad;}
  internal static PadCommand Command(Gamepad pad){
   ushort b=pad.Buttons;
   if((b&0x2000)!=0)return PadCommand.Back;
   if((b&0x8000)!=0)return PadCommand.Browser;
   if((b&0x4000)!=0)return PadCommand.WebBack;
   if((b&0x1000)!=0)return PadCommand.Select;
   if((b&0x0100)!=0)return PadCommand.PreviousTab;
   if((b&0x0200)!=0)return PadCommand.NextTab;
   if(pad.LeftTrigger>=150)return PadCommand.PreviousCase;
   if(pad.RightTrigger>=150)return PadCommand.NextCase;
   if((b&0x0001)!=0)return PadCommand.Up;if((b&0x0002)!=0)return PadCommand.Down;
   if((b&0x0004)!=0)return PadCommand.Left;if((b&0x0008)!=0)return PadCommand.Right;
   int x=pad.LeftX,y=pad.LeftY;
   if(Math.Max(Math.Abs(x),Math.Abs(y))<17000)return PadCommand.None;
   return Math.Abs(x)>=Math.Abs(y)?(x<0?PadCommand.Left:PadCommand.Right):(y<0?PadCommand.Down:PadCommand.Up);
  }
  internal static bool Repeatable(PadCommand command){return command==PadCommand.Up||command==PadCommand.Down||command==PadCommand.Left||command==PadCommand.Right||command==PadCommand.PreviousCase||command==PadCommand.NextCase;}
  internal static RectangleF? Direction(IList<RectangleF> targets,RectangleF current,PadCommand direction){
   int dx=direction==PadCommand.Right?1:direction==PadCommand.Left?-1:0,dy=direction==PadCommand.Down?1:direction==PadCommand.Up?-1:0;
   if(dx==0&&dy==0)return null;
   double best=Double.MaxValue;RectangleF? next=null;
   foreach(RectangleF r in targets){
    if(r==current)continue;
    double x=(r.Left+r.Right-current.Left-current.Right)/2.0,y=(r.Top+r.Bottom-current.Top-current.Bottom)/2.0;
    double forward=x*dx+y*dy;if(forward<1)continue;
    double cross=Math.Abs(dx!=0?y:x);
    // Align with the current row/column when possible, rather than jumping to
    // a different panel just because a larger control has a closer center.
    double score=forward+cross*2.7+cross*cross/Math.Max(12,forward);
    if(score<best){best=score;next=r;}
   }
   return next;
  }
  internal static bool OwnsInput(bool enabled,bool active,bool modal,bool handoff){return enabled&&active&&!modal&&!handoff;}
 }
 sealed class PadRepeater {
  bool armed;PadCommand held;long next;
  internal void Reset(){armed=false;held=PadCommand.None;next=0;}
  internal PadCommand Update(PadCommand value,long now){
   // Require a neutral controller after a focus change or reconnect. A held A
   // from a running game must never become a click in AeroGuide.
   if(!armed){if(value==PadCommand.None)armed=true;return PadCommand.None;}
   if(value==PadCommand.None){held=value;return value;}
   if(value!=held){held=value;next=now+360;return value;}
   if(PadNavigation.Repeatable(value)&&now>=next){next=now+125;return value;}
   return PadCommand.None;
  }
 }
 sealed class WindowsPad {
  [DllImport("xinput1_4.dll",EntryPoint="XInputGetState")]
  [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
  static extern uint GetState(uint index,out PadNavigation.State state);
  int device=-1;long nextScan;bool unavailable;
  internal bool Read(long now,out PadNavigation.Gamepad pad,out bool changed){
   pad=new PadNavigation.Gamepad();changed=false;if(unavailable)return false;
   try{
    PadNavigation.State state;
    if(device>=0){
     if(GetState((uint)device,out state)==0){pad=state.Pad;return true;}
     device=-1;changed=true;nextScan=0;
    }
    if(now<nextScan)return false;
    nextScan=now+900;
    for(uint i=0;i<4;i++)if(GetState(i,out state)==0){device=(int)i;changed=true;pad=state.Pad;return true;}
   }catch(DllNotFoundException){unavailable=true;}catch(EntryPointNotFoundException){unavailable=true;}catch(BadImageFormatException){unavailable=true;}
   return false;
  }
 }
 class Hit {public RectangleF Rect;public Action Action;public string Key;public Hit(RectangleF r,Action a,string key=null){Rect=r;Action=a;Key=key;}}
 // The original AeroGuide mark is embedded for the window header and icon.
 static class Brand {
  public const string IconData =
   "AAABAAEAQEAAAAEAIAAoQgAAFgAAACgAAABAAAAAgAAAAAEAIAAAAAAAAEAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
   "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
   "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
   "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAHhQLAHpe" +
   "OQBkTC0Fc1g1HXZbNzt2WzZSb1UzYXBWM2NwVjNjcFYzY3BWM2NwVjNjcFYzY3BWM2NwVjNjcFYzY3BWM2NwVjNjcFYzY3BWM2NwVjNjcFYzY3BWM2NwVjNj" +
   "cFYzY3BWM2NwVjNjcFYzY3BWM2NwVjNjcFYzY3BWM2NwVjNjcFYzY3BWM2NwVjNjcFYzY3BWM2NwVjNjblQyYXVaNlV2Wzc/dFk1IWdPLweXd0gALyARAAAA" +
   "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAABKNh8A//+/AHBWNBd2WzZfb1UzrGNLLNxWQCXz" +
   "Tjkh/Ek1Hv9INR7/SDUe/0g1Hv9INR7/SDUe/0g1Hv9INR7/SDUe/0g1Hv9INR7/SDUe/0g1Hv9INR7/SDUe/0g1Hv9INR7/SDUe/0g1Hv9INR7/SDUe/0g1" +
   "Hv9INR7/SDUe/0g1Hv9INR7/SDUe/0g1Hv9INR7/SDUe/0g1Hv9INR7/SDUe/0k1Hv9NOSD8VT8l9WFJK+BtVDKzdVo2aXJYNB4jFgoBVUAlAAAAAAAAAAAA" +
   "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAABxVzQAaVAvC3VaNmFqUTDNUDsi+zYlFP8oGQz/IxUK/yEUCf8hFAn/IRQJ/yEU" +
   "Cf8hFAn/IRQJ/yEUCf8hFAn/IRQJ/yEUCf8hFAn/IRQJ/yEUCf8hFAn/IRQJ/yEUCf8hFAn/IRQJ/yEUCf8hFAn/IRQJ/yEUCf8hFAn/IRQJ/yEUCf8hFAn/" +
   "IRQJ/yEUCf8hFAn/IRQJ/yEUCf8hFAn/IRQJ/yEUCf8hFAn/IRQJ/yIVCf8nGQz/NCMT/0w4IP1nTy/WdVo2b21TMRF4XTgAKBwPAAAAAAAAAAAAAAAAAAAA" +
   "AAAAAAAAAAAAAAAAAAAAAAAAAAAAADcmFAB/YjsAcVc0H3FXNKNVPyX4MCER/yMVCv8iFQn/IxUK/yMWCv8jFgr/IxYK/yMWCv8jFgr/IxYK/yMWCv8jFgr/" +
   "IxYK/yMWCv8jFgr/IxYK/yMWCv8jFgr/IxYK/yMWCv8jFgr/IxYK/yMWCv8jFgr/IxYK/yMWCv8jFgr/IxYK/yMWCv8jFgr/IxYK/yMWCv8jFgr/IxYK/yMW" +
   "Cv8jFgr/IxYK/yMWCv8jFgr/IxYK/yMWCv8jFgr/IxUK/yIVCf8iFQn/LR4P/1A7IvtvVTOzc1g1K5FyRQBINB4AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
   "AAAAAC8fEAB9YToAcVc0KW5UMsFFMhz/JRcL/yMVCv8kFgr/JBYK/yQWCv8kFgr/JBYK/yQWCv8kFgr/JBYK/yQWCv8kFgr/JBYK/yQWCv8kFgr/JBYK/yQW" +
   "Cv8kFgr/JBYK/yQWCv8kFgr/JBYK/yQWCv8kFgr/JBYK/yQWCv8kFgr/JBYK/yQWCv8kFgr/JBYK/yQWCv8kFgr/JBYK/yQWCv8kFgr/JBYK/yQWCv8kFgr/" +
   "JBYK/yQWCv8kFgr/JBYK/yQWCv8kFgr/JBYK/yMWCv8kFgr/Py0Z/2tSMNFzWDU5j3BEAEQxHAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAByWDUAcFY0HW9V" +
   "M79ALhr/JBYK/yUXC/8lFwv/JRcL/yUXC/8lFwv/JRcL/yUXC/8lFwv/JRcL/yUXC/8lFwv/JRcL/yUXC/8lFwv/JRcL/yUXC/8lFwv/JRcL/yUXC/8lFwv/" +
   "JRcL/yUXC/8lFwv/JRcL/yUXC/8lFwv/JRcL/yUXC/8lFwv/JRcL/yUXC/8lFwv/JRcL/yUXC/8lFwv/JRcL/yUXC/8lFwv/JRcL/yUXC/8lFwv/JRcL/yUX" +
   "C/8lFwv/JRcL/yUXC/8lFwv/JRcL/yQWCv86KBb/a1Ix0HNYNSx5XjgANiYVAAAAAAAAAAAAAAAAAAAAAABjSywAYkssCHNYNZxHNB3/JRcL/yYXC/8mFwv/" +
   "JhcL/yYXC/8mFwv/JhcL/yYXC/8mFwv/JhcL/yYXC/8mFwv/JhcL/yYXC/8mFwv/JhcL/yYXC/8mFwv/JhcL/yYXC/8mFwv/JhcL/yYXC/8mFwv/JhcL/yYX" +
   "C/8mFwv/JhcL/yYXC/8mFwv/JhcL/yYXC/8mFwv/JhcL/yYXC/8mFwv/JhcL/yYXC/8mFwv/JhcL/yYXC/8mFwv/JhcL/yYXC/8mFwv/JhcL/yYXC/8mFwv/" +
   "JhcL/yYXC/8mFwv/JBYL/0AtGf9wVjOza1IxEWpQMAAAAAAAAAAAAAAAAABBLhoAhmg/AHZbNldZQif2KBkN/yYYDP8mGAz/JhgM/yYYDP8mGAz/JhgM/yYY" +
   "DP8mGAz/JhgM/yYYDP8mGAz/JhgM/yYYDP8mGAz/JhgM/yYYDP8mGAz/JhgM/yYYDP8mGAz/JhgM/yYYDP8mGAz/JhgM/yYYDP8mGAz/JhgM/yYYDP8mGAz/" +
   "JhgM/yYYDP8mGAz/JhgM/yYYDP8mGAz/JhgM/yYYDP8mGAz/JhgM/yYYDP8mGAz/JhgM/yYYDP8mGAz/JhgM/yYYDP8mGAz/JhgM/yYYDP8mGAz/JhgM/yYY" +
   "DP8mGAz/UTwj/HVaNnCvi1UATzoiAAAAAAAAAAAAZk4uAG1UMhFtVDLBNyUU/yYYDP8nGQz/JxkM/ycZDP8nGQz/JxkM/ycZDP8nGQz/JxkM/ycZDP8nGQz/" +
   "JxkM/ycZDP8nGQz/JxkM/ycZDP8nGQz/JxkM/ycZDP8nGQz/JxkM/ycZDP8nGQz/JxkM/ycZDP8nGQz/JxkM/ycZDP8nGQz/JxkM/ycZDP8nGQz/JxkM/ycZ" +
   "DP8nGQz/JxkM/ycZDP8nGQz/JxkM/ycZDP8nGQz/JxkM/ycZDP8nGQz/JxkM/ycZDP8nGQz/JxkM/ycZDP8nGQz/JxkM/ycZDP8nGQz/JxgM/zEhEf9pUC/V" +
   "clg1H21UMgAAAAAAAAAAAH1gOgB3WzdPV0Em9ygZDf8oGQ3/KBkN/ygZDf8oGQ3/KBkN/ygZDf8oGQ3/KBkN/ygZDf8oGQ3/KBkN/ygZDf8oGQ3/KBkN/ygZ" +
   "Df8oGQ3/KBkN/ygZDf8oGQ3/KBkN/ygZDf8oGQ3/KBkN/ygZDf8oGQ3/KBkN/ygZDf8oGQ3/KBkN/ygZDf8oGQ3/KBkN/ygZDf8oGQ3/KBkN/ygZDf8oGQ3/" +
   "KBkN/ygZDf8oGQ3/KBkN/ygZDf8oGQ3/KBkN/ygZDf8oGQ3/KBkN/ygZDf8oGQ3/KBkN/ygZDf8oGQ3/KBkN/ygZDf8nGAz/Tzoi/nZbN2mIakAALiETAEw4" +
   "IAAAAAABclg1mUAtGf8nGQz/KRoN/ykaDf8pGg3/KRoN/ykaDf8pGg3/KRoN/ykaDf8pGg3/KRoN/ykaDf8pGg3/KRoN/ykaDf8pGg3/KRoN/ykaDf8pGg3/" +
   "KRoN/ykaDf8pGg3/KRoN/ykaDf8pGg3/KRoN/ykaDf8pGg3/KRoN/ykaDf8pGg3/KRoN/ykaDf8pGg3/KRoN/ykaDf8pGg3/KRoN/ykaDf8pGg3/KRoN/yka" +
   "Df8pGg3/KRoN/ykaDf8pGg3/KRoN/ykaDf8pGg3/KRoN/ykaDf8pGg3/KRoN/ykaDf8pGg3/KBkN/zknFv9vVTOzZEstB1pDJwBkTC0Aclg0EmlQMM0yIRL/" +
   "KRoN/yoaDf8qGg3/KhoN/yoaDf8qGg3/KRoN/ykaDf8qGg3/KhoN/yoaDf8qGg3/KhoN/yoaDf8qGg3/KhoN/yoaDf8qGg3/KhoN/yoaDf8qGg3/KhoN/yoa" +
   "Df8qGg3/KhoN/yoaDf8qGg3/KhoN/yoaDf8qGg3/KhoN/yoaDf8qGg3/KhoN/yoaDf8qGg3/KhoN/yoaDf8qGg3/KhoN/yoaDf8qGg3/KhoN/yoaDf8qGg3/" +
   "KhoN/yoaDf8qGg3/KRoN/ykaDf8qGg3/KhoN/yoaDf8qGg3/KhoN/ykaDf8tHhD/ZEst4HZbNiFsUjEAb1UzAHdcNylgSCvpLB0P/yobDv8qGw7/KhsO/yob" +
   "Dv8qGw7/KhsO/y0dD/8qGw7/KBkN/yobDv8qGw7/KhsO/yobDv8qGw7/KhsO/yobDv8qGw7/KhsO/yobDv8qGw7/KhsO/yobDv8qGw7/KhsO/yobDv8qGw7/" +
   "KhsO/yobDv8qGw7/KhsO/yobDv8qGw7/KhsO/yobDv8qGw7/KhsO/yobDv8qGw7/KhsO/yobDv8qGw7/KhsO/yobDv8qGw7/KhsO/yobDv8qGw7/KBkN/yka" +
   "Dv8tHQ//KhsO/yobDv8qGw7/KhsO/yobDv8qGw7/KhsO/1lCJ/V4XDc/dls2AHVaNgB4XDc8WkMn9CsbDv8rHA7/KxwO/yscDv8rHA7/KxwO/yoaDv9HMhX/" +
   "iWYm/1g/Gv8yIRD/KBkO/yoaDv8rGw7/KxwO/yscDv8rHA7/KxwO/yscDv8rHA7/KxwO/yscDv8rHA7/KxwO/yscDv8rHA7/KxwO/yscDv8rHA7/KxwO/ysc" +
   "Dv8rHA7/KxwO/yscDv8rHA7/KxwO/yscDv8rHA7/KxwO/yscDv8rHA7/KxwO/yscDv8rHA7/KxwO/yobDv8oGQ7/MB8P/1E6GP+HZSX/UjoY/ykaDv8rHA7/" +
   "KxwO/yscDv8rHA7/KxwO/yobDv9SPSP8d1w3VX1hOgBzWDUAclg1SFZAJfkrHA7/LBwP/ywcD/8sHA//LBwP/ywcD/8rHA//MSAQ/6qBL//lsT7/uIwz/3la" +
   "I/9EMBX/LBwP/ykaDv8rHA//LBwP/ywcD/8sHA//LBwP/ywcD/8sHA//LBwP/ywcD/8sHA//LBwP/ywcD/8sHA//LBwP/ywcD/8sHA//LBwP/ywcD/8sHA//" +
   "LBwP/ywcD/8sHA//LBwP/ywcD/8sHA//LBwP/ywcD/8rHA//KRoO/ysbD/9ALBT/cVQh/7CGMf/irj7/vJA0/zgmEv8rHA//LBwP/ywcD/8sHA//LBwP/ywc" +
   "D/8qGw7/Tzoh/3JYNWJ8YDoAc1g1AHJYNElWQCX5LBwP/y0dD/8tHQ//LR0P/y0dD/8tHQ//LR0P/yobD/9ZQBv/4a8///O9RP/uuUP/1KQ8/555Lv9gRx3/" +
   "NyUS/yobDv8rGw//LB0P/ywcD/8rHA//KxwP/yscD/8rHA//KxwP/yscD/8rHA//KxwP/yscD/8rHA//KxwP/yscD/8rHA//KxwP/yscD/8rHA//KxwP/ysc" +
   "D/8sHA//LB0P/ysbD/8qGg7/NCMR/1pBG/+Wciz/z6A7/+y4Qv/zvUT/6bVB/2pOH/8qGw7/LR0P/y0dD/8tHQ//LR0P/y0dD/8tHQ//KxwO/086Iv9yWDVj" +
   "fGA6AHNYNQByWDVJVkAm+S0dD/8tHRD/LR0Q/y0dEP8tHRD/LR0Q/y0dEP8tHRD/Lx8Q/6F7L//xvUb/77xF//G9Rv/yvkb/57VD/8CVOP+EZCj/TDYY/y8f" +
   "EP87KBP/RTEW/0UwFv9FMBb/RTAW/0UwFv9FMBb/RTAW/0UwFv9FMBb/RTAW/0UwFv9FMBb/RTAW/0UwFv9FMBb/RTAW/0UwFv9FMRb/PSsU/y8eEP9GMhf/" +
   "fF0m/7qQN//kskL/8r1G//G9Rv/vvEX/8r5G/7OLNf81IxL/LR0P/y0dEP8tHRD/LR0Q/y0dEP8tHRD/LR0Q/ywcD/9POiL/clg1Y3xgOgBzWDUAclg1SVdA" +
   "JvktHRD/Lh4Q/y4eEP8uHhD/Lh4Q/y4eEP8uHhD/Lh4Q/ywcD/9TPBv/3a5C//C+SP/vvUf/771H//C9R//yv0j/8L1H/9ytQv97XSb/a1Ah/9WoQP/YqkH/" +
   "2KpB/9iqQf/YqkH/2KpB/9iqQf/YqkH/2KpB/9iqQf/YqkH/2KpB/9iqQf/YqkH/2KpB/9iqQf/YqkH/2apB/3tdJv9rUCL/1qhA/++8R//yv0j/8L1H/++9" +
   "R//vvUf/8L1H/+a1Rf9jSh//KxwP/y4eEP8uHhD/Lh4Q/y4eEP8uHhD/Lh4Q/y4eEP8tHQ//UDoi/3JYNWN8YDoAc1g1AHJYNUlXQSb5Lh4Q/y8fEf8vHxH/" +
   "Lx8R/y8fEf8vHxH/Lx8R/y8fEf8vHhD/Lx8R/5l3MP/xwEr/775J/+++Sf/vvkn/775J/+++Sf/ywUr/0aVB/1Y/HP/CmTz/88JL//HASv/xwEr/8cBK//HA" +
   "Sv/xwEr/8cBK//HASv/xwEr/8cBK//HASv/xwEr/8cBK//HASv/xwEr/88FK/9KmQf9WPxz/wpk8//PBSv/vvkn/775J/+++Sf/vvkn/775J//LBSv+thzb/" +
   "NCMS/y4eEP8vHxH/Lx8R/y8fEf8vHxH/Lx8R/y8fEf8vHxH/Lh0Q/1A7Iv9zWDVjfGA6AHNYNQBzWDVJWEEm+S8fEf8wHxH/MB8R/zAfEf8wHxH/MB8R/zAf" +
   "Ef8wHxH/MB8R/y4eEP9OORr/2KxE//HBTP/vwEz/78BM/+/ATP/vwEz/78BM//DATP+LbC3/clcl/+u8Sv/wwEz/78BM/+/ATP/vwEz/78BM/+/ATP/vwEz/" +
   "78BM/+/ATP/vwEz/78BM/+/ATP/vwEz/78BM/++/S/+EZiv/eVwn/+2+S//wwEz/78BM/+/ATP/vwEz/78BM//DBTP/itUj/XUUf/y0dEP8wHxH/MB8R/zAf" +
   "Ef8wHxH/MB8R/zAfEf8wHxH/MB8R/y4eEP9ROyP/c1g1Y3xgOgBzWDUAc1g1SVhBJ/kwHxH/MCAR/zAgEf8wIBH/MCAR/zAgEf8wIBH/MCAR/zAgEf8wIBH/" +
   "MB8R/5JyMP/xwk7/78FO/+/BTv/vwU7/78FO/+/BTv/xw07/1atF/1ZAHf+5kzz/8sNP/+/BTv/vwU7/78FO/+/BTv/vwU7/78FO/+/BTv/vwU7/78FO/+/B" +
   "Tv/vwU7/78FO//LDTv/KoUL/VD0c/8efQf/yw07/78FO/+/BTv/vwU7/78FO/+/BTv/yw07/pYM2/zMiEv8wIBH/MCAR/zAgEf8wIBH/MCAR/zAgEf8wIBH/" +
   "MCAR/zAgEf8vHxH/UTsj/3NYNWN8YDoAc1k1AHNYNUlYQif5MSAR/zEgEv8xIBL/MSAS/zEgEv8xIBL/MSAS/zEgEv8xIBL/MSAS/zAfEf9KNhr/06pG//HE" +
   "UP/vw1D/78NQ/+/DUP/vw1D/78NQ//HEUP+SczL/a1Ek/+i8Tf/ww1D/8MNQ//DDUP/ww1D/8MNQ//DDUP/ww1D/8MNQ//DDUP/ww1D/8MNQ//DDUP/twU//" +
   "e2Aq/39jK//uwk//8MNQ/+/DUP/vw1D/78NQ/+/DUP/xxFD/37RK/1hBHv8vHhH/MSAS/zEgEv8xIBL/MSAS/zEgEv8xIBL/MSAS/zEgEv8xIBL/MB8R/1I8" +
   "I/9zWDVjfWA6AHRZNQBzWDVJWUIn+TEgEv8yIRL/MiES/zIhEv8yIRL/MiES/zIhEv8yIRL/MiES/zIhEv8yIRL/MCAS/4ttMP/wxFL/8MRS/+/EUv/vxFL/" +
   "78RS/+/EUv/xxVL/2bFK/1dBH/+vjDz/7sNR/+vBUf/rwVH/68FR/+vBUf/rwVH/68FR/+vBUf/rwVH/68FR/+vBUf/uwlH/wJtC/1M9Hf/LpUb/8sZT/+/E" +
   "Uv/vxFL/78RS/+/EUv/vxFL/8sZT/55+Nv8zIhP/MiES/zIhEv8yIRL/MiES/zIhEv8yIRL/MiES/zIhEv8yIRL/MiES/zEgEv9SPCP/c1g1Y31gOgB0WTUA" +
   "c1g1SVlCJ/kyIRL/MyIT/zMiE/8zIhP/MyIT/zMiE/8zIhP/MyIT/zMiE/8zIhP/MyIT/zEgEv9HMxr/zqhI//LHVf/wxlT/8MZU//DGVP/wxlT/8MZU//HH" +
   "Vf+aezf/Szcb/2lRJf9pUCX/aVAl/2lQJf9pUCX/aVAl/2lQJf9pUCX/aVAl/2lQJf9pUCX/alEm/086HP+HazD/78VU//DGVP/wxlT/8MZU//DGVP/wxlT/" +
   "8cdV/9qzTf9TPh7/MSAS/zMiE/8zIhP/MyIT/zMiE/8zIhP/MyIT/zMiE/8zIhP/MyIT/zMiE/8xIBL/Uj0k/3NYNWN9YDoAdFk1AHNZNUlaQyf5MyIT/zQi" +
   "E/80IhP/NCIT/zQiE/80IhP/NCIT/zQiE/80IhP/NCIT/zQiE/80IhP/MSAS/4NoL//vxlb/8MdW//DHVv/wx1b/8MdW//DHVv/xyFf/3bdQ/1VAH/8uHhH/" +
   "MB8S/zAfEv8wHxL/MB8S/zAfEv8wHxL/MB8S/zAfEv8wHxL/MB8S/y8eEv9INBv/0axL//LJV//wx1b/8MdW//DHVv/wx1b/8MdW//HIV/+XeTb/MyIT/zMi" +
   "E/80IhP/NCIT/zQiE/80IhP/NCIT/zQiE/80IhP/NCIT/zQiE/80IhP/MiES/1M9JP9zWTVjfWA6AHRZNgBzWTVJWkMo+TQiE/80IxT/NCMU/zQjFP80IxT/" +
   "NCMU/zQjFP80IxT/NCMU/zQjFP80IxT/NCMU/zMiE/9EMRn/yKZK//LLWf/wyFj/8MhY//DIWP/wyFj/8MhY//LKWf+hgzz/NiQU/zQjFP80IxT/NCMU/zQj" +
   "FP80IxT/NCMU/zQjFP80IxT/NCMU/zQjFP8zIRP/jnI1//DJWP/wyVj/8MhY//DIWP/wyFj/8MhY//HKWf/Wsk//Tzsd/zMhE/80IxT/NCMU/zQjFP80IxT/" +
   "NCMU/zQjFP80IxT/NCMU/zQjFP80IxT/NCMU/zMiE/9TPST/dFk1Y31hOgB0WTYAdFk1SVpDKPk0IxT/NSMU/zUjFP81IxT/NSMU/zUjFP81IxT/NSMU/zUj" +
   "FP81IxT/NSMU/zUjFP81IxT/MyET/3xjL//tx1n/8Mpb//DKWv/wylr/8Mpa//DKWv/xy1v/4LxU/1xGI/8zIRP/NSMU/zUjFP81IxT/NSMU/zUjFP81IxT/" +
   "NSMU/zUjFP8zIhP/Tjoe/9WyUP/xy1v/8Mpa//DKWv/wylr/8Mpa//DKWv/wylv/j3Q2/zQiFP81IxT/NSMU/zUjFP81IxT/NSMU/zUjFP81IxT/NSMU/zUj" +
   "FP81IxT/NSMU/zUjFP80IhP/VD4k/3RZNWN9YToAdFk2AHRZNUlbRCj5NSMU/zYkFP82JBT/NiQU/zYkFP82JBT/NiQU/zYkFP82JBT/NiQU/zYkFP82JBT/" +
   "NiQU/zUjFP9CLxn/w6NL//LOXv/wy13/8Mtd//DLXf/wy13/8Mtd//LOXf+oi0H/OCYV/zYkFP82JBT/NiQU/zYkFP82JBT/NiQU/zYkFP82JBT/NSMU/5V6" +
   "Of/xzV3/8Mtd//DLXf/wy13/8Mtd//DLXf/yzV3/0bBR/0w4Hf80IxT/NiQU/zYkFP82JBT/NiQU/zYkFP82JBT/NiQU/zYkFP82JBT/NiQU/zYkFP82JBT/" +
   "NSMU/1Q+Jf90WTVjfWE6AHRZNgB0WTZJW0Qo+TYkFf83JRX/NyUV/zclFf83JRX/NyUV/zclFf83JRX/NyUV/zclFf83JRX/NyUV/zclFf83JRX/NCIU/3Ze" +
   "Lv/ryF3/8M1f//DNX//wzV//8M1f//DNX//xzl//48Fa/2JMJv80IhT/NyUV/zclFf83JRX/NyUV/zclFf83JRX/NSMU/1M/IP/ZuFb/8c5f//DNX//wzV//" +
   "8M1f//DNX//wzV//78xe/4huNf81IxT/NyQV/zclFf83JRX/NyUV/zclFf83JRX/NyUV/zclFf83JRX/NyUV/zclFf83JRX/NyUV/zUjFP9VPiX/dFk2Y31h" +
   "OgB0WTYAdFk2SVxEKfk3JRX/NyUV/zclFf83JRX/NyUV/zclFf83JRX/NyUV/zclFf83JRX/NyUV/zclFf83JRX/NyUV/zckFf9ALRn/vJ9M//PRYv/wzmH/" +
   "8M5h//DOYf/wzmH/8M5h//LRYv+tkUb/OygX/zclFf83JRX/NyUV/zclFf83JRX/NyUV/zclFf+bgD7/8tBh//DOYf/wzmH/8M5h//DOYf/wzmH/8tBi/8yt" +
   "Uv9JNRz/NiQV/zclFf83JRX/NyUV/zclFf83JRX/NyUV/zclFf83JRX/NyUV/zclFf83JRX/NyUV/zclFf82JBX/VT8l/3RZNmN9YToAdVo2AHRZNklcRCn5" +
   "OCUV/zgmFv84Jhb/OCYW/zgmFv84Jhb/OCYW/zgmFv84Jhb/OCYW/zgmFv84Jhb/OCYW/zgmFv84Jhb/NiMV/3BZLf/pyWD/8dBj//DQY//w0GP/8NBj//DQ" +
   "Y//x0GP/5cZf/2hSKv82IxX/OCYW/zgmFv84Jhb/OCYW/zYkFf9ZRCT/3L5b//HRY//w0GP/8NBj//DQY//w0GP/8NBj/+7OYv+BaTT/NiQV/zgmFv84Jhb/" +
   "OCYW/zgmFv84Jhb/OCYW/zgmFv84Jhb/OCYW/zgmFv84Jhb/OCYW/zgmFv84Jhb/NyUV/1Y/Jf90WTZjfWE6AHVaNgB0WTZJXEUp+TgmFv85Jhb/OSYW/zkm" +
   "Fv85Jhb/OSYW/zkmFv85Jhb/OSYW/zkmFv85Jhb/OSYW/zkmFv85Jhb/OSYW/zgmFv8/LBn/tZpM//PUZv/w0WX/8NFl//DRZf/w0WX/8NFl//PUZv+0mUv/" +
   "PisY/zgmFv85Jhb/OSYW/zkmFv86Jxf/oYhD//LTZv/w0WX/8NFl//DRZf/w0WX/8NFl//LTZv/GqlP/RjMc/zglFv85Jhb/OSYW/zkmFv85Jhb/OSYW/zkm" +
   "Fv85Jhb/OSYW/zkmFv85Jhb/OSYW/zkmFv85Jhb/OSYW/zglFv9WPyb/dFk2Y31hOgB1WjYAdFk2SV1FKfk5Jhb/OicX/zonF/86Jxf/OicX/zonF/86Jxf/" +
   "OicX/zonF/86Jxf/OicX/zonF/86Jxf/OicX/zonF/86Jxf/NyUW/2pULP/myWP/8dNo//DTZ//w02f/8NNn//DTZ//x02f/6Mtk/21XLf83JBb/OicX/zon" +
   "F/83JRb/Xkkn/9/DYP/x1Gj/8NNn//DTZ//w02f/8NNn//DTZ//sz2X/e2Qz/zclFv86Jxf/OicX/zonF/86Jxf/OicX/zonF/86Jxf/OicX/zonF/86Jxf/" +
   "OicX/zonF/86Jxf/OicX/zonF/85Jhb/V0Am/3VZNmN9YToAdVo2AHVaNkldRSr5OicX/zonF/86Jxf/OicX/zonF/86Jxf/OicX/zonF/86Jxf/OicX/zon" +
   "F/86Jxf/OicX/zonF/86Jxf/OicX/zonF/8+Kxn/rpZL//PXav/w1Gn/8NRp//DUaf/w1Gn/8NRp//PXav+5oFD/QS4a/zonF/86Jxf/PCkY/6ePSP/y1mr/" +
   "8NRp//DUaf/w1Gn/8NRp//DUaf/z12r/wKZT/0QxG/86Jxf/OicX/zonF/86Jxf/OicX/zonF/86Jxf/OicX/zonF/86Jxf/OicX/zonF/86Jxf/OicX/zon" +
   "F/86Jxf/OScW/1dAJv91WjZjfWE6AHVaNgB1WjZJXkYq+TsoF/87KBj/OygY/zsoGP87KBj/OygY/zsoGP87KBj/OygY/zsoGP87KBj/OygY/zsoGP87KBj/" +
   "OygY/zsoGP87KBj/OSYW/2RQK//jyWX/8dds//DWa//w1mv/8NZr//DWa//x1mz/6tBp/3ReMv85Jhb/OSYW/2RPKv/jyGX/8dds//DWa//w1mv/8NZr//DW" +
   "a//x1mz/6tBp/3VfMv85Jhb/OygY/zsoGP87KBj/OygY/zsoGP87KBj/OygY/zsoGP87KBj/OygY/zsoGP87KBj/OygY/zsoGP87KBj/OygY/zonF/9YQCf/" +
   "dVo2Y31hOgB1WjYAdVo2SV5GKvk7KBj/PCkY/zwpGP88KRj/PCkY/zwpGP88KRj/PCkY/zwpGP88KRj/PCkY/zwpGP88KRj/PCkY/zwpGP88KRj/PCkY/zwo" +
   "GP8+Kxn/qJFL//PZb//w127/8Ndu//DXbv/w127/8Ndu//Pab/++p1b/RDEc/z4rGf+tlk7/89lv//DXbv/w127/8Ndu//DXbv/w127/89pv/7miU/9DLxv/" +
   "OygY/zwpGP88KRj/PCkY/zwpGP88KRj/PCkY/zwpGP88KRj/PCkY/zwpGP88KRj/PCkY/zwpGP88KRj/PCkY/zwpGP87KBf/WEEn/3VaNmN9YToAdVo2AHVa" +
   "NkleRir5PCkY/z0pGP89KRj/PSkY/z0pGP89KRj/PSkY/z0pGP89KRj/PSkY/z0pGP89KRj/PSkY/z0pGP89KRj/PSkY/z0pGP89KRj/OycX/2BLKf/fyGf/" +
   "8tpw//DZcP/w2XD/8Nlw//DZcP/x2XD/7NRt/3diNf9mUi3/5c1q//HZcP/w2XD/8Nlw//DZcP/w2XD/8dlw/+jQa/9vWjH/OicX/z0pGP89KRj/PSkY/z0p" +
   "GP89KRj/PSkY/z0pGP89KRj/PSkY/z0pGP89KRj/PSkY/z0pGP89KRj/PSkY/z0pGP89KRj/PCgY/1hBJ/91WjZjfWE7AHZaNgB1WjZJX0cq+T0pGf89Khn/" +
   "PSoZ/z0qGf89Khn/PSoZ/z0qGf89Khn/PSoZ/z0qGf89Khn/PSoZ/z0qGf89Khn/PSoZ/z0qGf89Khn/PSoZ/z0qGf8+Khn/oYxK//Lcc//w2nL/8Npy//Da" +
   "cv/w2nL/8Npy//Pcc//GsV3/vKZY//Lcc//w2nL/8Npy//Dacv/w2nL/8Npy//Pcc/+znVP/Qi4b/z0pGf89Khn/PSoZ/z0qGf89Khn/PSoZ/z0qGf89Khn/" +
   "PSoZ/z0qGf89Khn/PSoZ/z0qGf89Khn/PSoZ/z0qGf89Khn/PSoZ/zwpGP9ZQif/dVo2Y31hOwB2WjcAdVo2SV9HK/k+Khn/PioZ/z4qGf8+Khn/PioZ/z4q" +
   "Gf8+Khn/PioZ/z4qGf8+Khn/PioZ/z4qGf8+Khn/PioZ/z4qGf8+Khn/PioZ/z4qGf8+Khn/PCkY/1tHKP/bxmn/8t11//DbdP/w23T/8Nt0//DbdP/x3HT/" +
   "8Nt0//Dac//x3HT/8Nt0//DbdP/w23T/8Nt0//HcdP/l0G7/aVUv/zwoGP8+Khn/PioZ/z4qGf8+Khn/PioZ/z4qGf8+Khn/PioZ/z4qGf8+Khn/PioZ/z4q" +
   "Gf8+Khn/PioZ/z4qGf8+Khn/PioZ/z4qGf89Khn/WUIo/3VaNmN9YTsAdls3AHVaNklgRyv5PisZ/z8rGv8/Kxr/Pysa/z8rGv8/Kxr/Pysa/z8rGv8/Kxr/" +
   "Pysa/z8rGv8/Kxr/Pysa/z8rGv8/Kxr/Pysa/z8rGv8/Kxr/Pysa/z8rGv8+Khn/moZJ//Led//x3Xb/8d12//Hddv/x3Xb/8d12//Hddv/x3Xb/8d12//Hd" +
   "dv/x3Xb/8d12//Hddv/z33f/rJhS/0IuG/8/Kxr/Pysa/z8rGv8/Kxr/Pysa/z8rGv8/Kxr/Pysa/z8rGv8/Kxr/Pysa/z8rGv8/Kxr/Pysa/z8rGv8/Kxr/" +
   "Pysa/z8rGv8/Kxr/PioZ/1pCKP92WjZjfWE7AHZbNwB2WjZJYEgr+T8rGv9ALBr/QCwa/0AsGv9ALBr/QCwa/0AsGv9ALBr/QCwa/0AsGv9ALBr/QCwa/0As" +
   "Gv9ALBr/QCwa/0AsGv9ALBr/QCwa/0AsGv9ALBr/PioZ/1hEJ//XxGr/8uB5//HeeP/x3nj/8d54//HeeP/x3nj/8d54//HeeP/x3nj/8d54//HeeP/y33n/" +
   "4c9w/2RQLf8+KRn/QCwa/0AsGv9ALBr/QCwa/0AsGv9ALBr/QCwa/0AsGv9ALBr/QCwa/0AsGv9ALBr/QCwa/0AsGv9ALBr/QCwa/0AsGv9ALBr/QCwa/z8r" +
   "Gv9aQyj/dlo3Y35hOwB2WzcAdlo3SWBIK/lALBr/QSwb/0EsG/9BLBv/QSwb/0EsG/9BLBv/QSwb/0EsG/9BLBv/QSwb/0EsG/9BLBv/QSwb/0EsG/9BLBv/" +
   "QSwb/0EsG/9BLBv/QSwb/0EsG/8/Kxr/k4FH//Hge//x4Hr/8eB6//Hgev/x4Hr/8eB6//Hgev/x4Hr/8eB6//Hgev/x4Hr/8+J7/6WTUf9BLRv/QCwb/0Es" +
   "G/9BLBv/QSwb/0EsG/9BLBv/QSwb/0EsG/9BLBv/QSwb/0EsG/9BLBv/QSwb/0EsG/9BLBv/QSwb/0EsG/9BLBv/QSwb/0EsG/9AKxr/W0Mo/3ZaN2N+YTsA" +
   "dls3AHZbN0lhSCz5QSwb/0EtG/9BLRv/QS0b/0EtG/9BLRv/QS0b/0EtG/9BLRv/QS0b/0EtG/9BLRv/QS0b/0EtG/9BLRv/QS0b/0EtG/9BLRv/QS0b/0Et" +
   "G/9BLRv/QCwa/1VBJv/SwWv/8+N+//HhfP/x4Xz/8eF8//HhfP/x4Xz/8eF8//HhfP/x4Xz/8uN9/93Ncv9gTCz/Pysa/0EtG/9BLRv/QS0b/0EtG/9BLRv/" +
   "QS0b/0EtG/9BLRv/QS0b/0EtG/9BLRv/QS0b/0EtG/9BLRv/QS0b/0EtG/9BLRv/QS0b/0EtG/9BLRv/QCwb/1tDKf92WzdjfmE7AHZbNwB2WzdJYUgs+UIt" +
   "G/9CLRv/Qi0b/0ItG/9CLRv/Qi0b/0ItG/9CLRv/Qi0b/0ItG/9CLRv/Qi0b/0ItG/9CLRv/Qi0b/0ItG/9CLRv/Qi0b/0ItG/9CLRv/Qi0b/0ItG/9AKxr/" +
   "jHtG//Difv/x43//8eN///Hjf//x43//8eN///Hjf//x43//8eN///Lkf/+ejVD/Qi0b/0ItG/9CLRv/Qi0b/0ItG/9CLRv/Qi0b/0ItG/9CLRv/Qi0b/0It" +
   "G/9CLRv/Qi0b/0ItG/9CLRv/Qi0b/0ItG/9CLRv/Qi0b/0ItG/9CLRv/Qi0b/0EtG/9cRCn/dls3Y35hOwB3WzcAdls3SWJJLPlCLhz/Qy4c/0MuHP9DLhz/" +
   "Qy4c/0MuHP9DLhz/Qy4c/0MuHP9DLhz/Qy4c/0MuHP9DLhz/Qy4c/0MuHP9DLhz/Qy4c/0MuHP9DLhz/Qy4c/0MuHP9DLhz/Qi0b/1I+Jf/Nvmz/8+aC//Hk" +
   "gf/x5IH/8eSB//Hkgf/x5IH/8eSB//Lmgv/Zy3P/XEkr/0EsG/9DLhz/Qy4c/0MuHP9DLhz/Qy4c/0MuHP9DLhz/Qy4c/0MuHP9DLhz/Qy4c/0MuHP9DLhz/" +
   "Qy4c/0MuHP9DLhz/Qy4c/0MuHP9DLhz/Qy4c/0MuHP9CLRv/XEQp/3ZbN2N+YTsAd1s3AHZbN0liSSz5Qy4c/0QvHP9ELxz/RC8c/0QvHP9ELxz/RC8c/0Qv" +
   "HP9ELxz/RC8c/0QvHP9ELxz/RC8c/0QvHP9ELxz/RC8c/0QvHP9ELxz/RC8c/0QvHP9ELxz/RC8c/0QvHP9BLBv/hnVE/+7jgf/x5oP/8eaD//Hmg//x5oP/" +
   "8eaD//Hmg//x5oP/mIdO/0ItHP9ELxz/RC8c/0QvHP9ELxz/RC8c/0QvHP9ELxz/RC8c/0QvHP9ELxz/RC8c/0QvHP9ELxz/RC8c/0QvHP9ELxz/RC8c/0Qv" +
   "HP9ELxz/RC8c/0QvHP9ELxz/Qy4c/11EKf92WzdjfmE7AHdbNwB3WzdJYkks+UQvHf9ELx3/RC8d/0QvHf9ELx3/RC8d/0QvHf9ELx3/RC8d/0QvHf9ELx3/" +
   "RC8d/0QvHf9ELx3/RC8d/0QvHf9ELx3/RC8d/0QvHf9ELx3/RC8d/0QvHf9ELx3/RC4c/1A7JP/Hu2z/8+qG//Hnhf/x54X/8eeF//Hnhf/z6Yb/1cl0/1lF" +
   "Kf9DLhz/RC8d/0QvHf9ELx3/RC8d/0QvHf9ELx3/RC8d/0QvHf9ELx3/RC8d/0QvHf9ELx3/RC8d/0QvHf9ELx3/RC8d/0QvHf9ELx3/RC8d/0QvHf9ELx3/" +
   "RC8d/0MuHP9dRSr/d1s3Y35hOwB3XDcAd1w3R2NKLflFLx3/RTAd/0UwHf9FMB3/RTAd/0UwHf9FMB3/RTAd/0UwHf9FMB3/RTAd/0UwHf9FMB3/RTAd/0Uw" +
   "Hf9FMB3/RTAd/0UwHf9FMB3/RTAd/0UwHf9FMB3/RTAd/0UwHf9DLRz/gG9B/+3khP/x6Yf/8emH//Hph//x6Yf/8eiH/5GBTP9DLhz/RTAd/0UwHf9FMB3/" +
   "RTAd/0UwHf9FMB3/RTAd/0UwHf9FMB3/RTAd/0UwHf9FMB3/RTAd/0UwHf9FMB3/RTAd/0UwHf9FMB3/RTAd/0UwHf9FMB3/RTAd/0UwHf9ELx3/XkUq/3dc" +
   "N2F+YjsAeV04AHtfOTpnTS/zRjAe/0YwHv9GMB7/RjAe/0YwHv9GMB7/RjAe/0YwHv9GMB7/RjAe/0YwHv9GMB7/RjAe/0YwHv9GMB7/RjAe/0YwHv9GMB7/" +
   "RjAe/0YwHv9GMB7/RjAe/0YwHv9GMB7/RTAd/045I//Btmv/9O2L//Hqif/x6on/8+yL/9DGdP9WQij/RS8d/0YwHv9GMB7/RjAe/0YwHv9GMB7/RjAe/0Yw" +
   "Hv9GMB7/RjAe/0YwHv9GMB7/RjAe/0YwHv9GMB7/RjAe/0YwHv9GMB7/RjAe/0YwHv9GMB7/RjAe/0YwHv9GMB7/RTAd/2FILPx7XzlTfmI7AHRZNgB6Xjkm" +
   "bFEx5kgyH/9HMR7/RzEe/0cxHv9HMR7/RzEe/0cxHv9HMR7/RzEe/0cxHv9HMR7/RzEe/0cxHv9HMR7/RzEe/0cxHv9HMR7/RzEe/0cxHv9HMR7/RzEe/0cx" +
   "Hv9HMR7/RzEe/0cxHv9ELh3/e2o//+rkh//y7Iz/8eyM/+/piv+LfEr/RS8d/0cxHv9HMR7/RzEe/0cxHv9HMR7/RzEe/0cxHv9HMR7/RzEe/0cxHv9HMR7/" +
   "RzEe/0cxHv9HMR7/RzEe/0cxHv9HMR7/RzEe/0cxHv9HMR7/RzEe/0cxHv9HMR7/RzEe/0cxHv9nTS/ze185O3ldOABtUjIAdls3D3NXNchONyL/RzEe/0cy" +
   "H/9HMh//RzIf/0cyH/9HMh//RzIf/0cyH/9HMh//RzIf/0cyH/9HMh//RzIf/0cyH/9HMh//RzIf/0cyH/9HMh//RzIf/0cyH/9HMh//RzIf/0cyH/9HMh//" +
   "RzEe/004Iv+7sWr/9PCP//Pvj//KwnT/VD8n/0cxHv9HMh//RzIf/0cyH/9HMh//RzIf/0cyH/9HMh//RzIf/0cyH/9HMh//RzIf/0cyH/9HMh//RzIf/0cy" +
   "H/9HMh//RzIf/0cyH/9HMh//RzIf/0cyH/9HMh//RzIf/0cxHv9LNCD/b1Qz3HldOB1yVzUAW0MpAP/UfgB4XTiRWUEo/0cxH/9IMh//SDIf/0gyH/9IMh//" +
   "SDIf/0gyH/9IMh//SDIf/0gyH/9IMh//SDIf/0gyH/9IMh//SDIf/0gyH/9IMh//SDIf/0gyH/9IMh//SDIf/0gyH/9IMh//SDIf/0gyH/9GMB3/dWQ9/+jk" +
   "iv/u647/hXZH/0YwHf9IMh//SDIf/0gyH/9IMh//SDIf/0gyH/9IMh//SDIf/0gyH/9IMh//SDIf/0gyH/9IMh//SDIf/0gyH/9IMh//SDIf/0gyH/9IMh//" +
   "SDIf/0gyH/9IMh//SDIf/0gyH/9IMh//VD0l/3ZbN6toTzAFZUwuAAAAAAB8YDoAe185RmlPMPRKMyD/STMf/0kzH/9JMx//STMf/0kzH/9JMx//STMf/0kz" +
   "H/9JMx//STMf/0kzH/9JMx//STMf/0kzH/9JMx//STMf/0kzH/9JMx//STMf/0kzH/9JMx//STMf/0kzH/9JMx//STIf/003Iv+3rmr/x8B1/1I9Jv9IMh//" +
   "STMf/0kzH/9JMx//STMf/0kzH/9JMx//STMf/0kzH/9JMx//STMf/0kzH/9JMx//STMf/0kzH/9JMx//STMf/0kzH/9JMx//STMf/0kzH/9JMx//STMf/0kz" +
   "H/9JMx//STIf/2RKLft7XzlfgmU9AFdAJwAAAAAAb1UzAHRYNgx2Wze2VT4m/0kzH/9KMyD/SjMg/0ozIP9KMyD/SjMg/0ozIP9KMyD/SjMg/0ozIP9KMyD/" +
   "SjMg/0ozIP9KMyD/SjMg/0ozIP9KMyD/SjMg/0ozIP9KMyD/SjMg/0ozIP9KMyD/SjMg/0ozIP9IMR//bVs4/3ZlPv9IMR//SjMg/0ozIP9KMyD/SjMg/0oz" +
   "IP9KMyD/SjMg/0ozIP9KMyD/SjMg/0ozIP9KMyD/SjMg/0ozIP9KMyD/SjMg/0ozIP9KMyD/SjMg/0ozIP9KMyD/SjMg/0ozIP9KMyD/STMg/1E6JP90WDbM" +
   "eFw4GHRYNQAAAAAAAAAAADopGQCBZD0Ael45SmxRMfBNNiH/SjQg/0s0IP9LNCD/SzQg/0s0IP9LNCD/SzQg/0s0IP9LNCD/SzQg/0s0IP9LNCD/SzQg/0s0" +
   "IP9LNCD/SzQg/0s0IP9LNCD/SzQg/0s0IP9LNCD/SzQg/0s0IP9LNCD/SjQg/0s0IP9LNCD/SjQg/0s0IP9LNCD/SzQg/0s0IP9LNCD/SzQg/0s0IP9LNCD/" +
   "SzQg/0s0IP9LNCD/SzQg/0s0IP9LNCD/SzQg/0s0IP9LNCD/SzQg/0s0IP9LNCD/SzQg/0s0IP9LNCD/SjQg/0s1If9nTi/4el45YY1uQgBXQCcAAAAAAAAA" +
   "AAAAAAAAbVIyAGdNLwR6XjmLY0kt/ks1If9LNCH/SzUh/0s1If9LNSH/SzUh/0s1If9LNSH/SzUh/0s1If9LNSH/SzUh/0s1If9LNSH/SzUh/0s1If9LNSH/" +
   "SzUh/0s1If9LNSH/SzUh/0s1If9LNSH/SzUh/0s1If9LNSH/SzUh/0s1If9LNSH/SzUh/0s1If9LNSH/SzUh/0s1If9LNSH/SzUh/0s1If9LNSH/SzUh/0s1" +
   "If9LNSH/SzUh/0s1If9LNSH/SzUh/0s1If9LNSH/SzUh/0s1If9LNSH/SzUh/0s0IP9eRSv/eV04onJWNAtxVjQAAAAAAAAAAAAAAAAAAAAAAAAAAAB3WzcA" +
   "dVo3FHhcOK1gRyv/TDUh/0w1If9MNSH/TDUh/0w1If9MNSH/TDUh/0w1If9MNSH/TDUh/0w1If9MNSH/TDUh/0w1If9MNSH/TDUh/0w1If9MNSH/TDUh/0w1" +
   "If9MNSH/TDUh/0w1If9MNSH/TDUh/0w1If9MNSH/TDUh/0w1If9MNSH/TDUh/0w1If9MNSH/TDUh/0w1If9MNSH/TDUh/0w1If9MNSH/TDUh/0w1If9MNSH/" +
   "TDUh/0w1If9MNSH/TDUh/0w1If9MNSH/TDUh/0w1If9cQyn/d1s3wXhcOCB7XzkAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAATjciAHteOQB3WzcdeFw4rWRK" +
   "Lf1POCP/TDUh/002Iv9NNiL/TTYi/002Iv9NNiL/TTYi/002Iv9NNiL/TTYi/002Iv9NNiL/TTYi/002Iv9NNiL/TTYi/002Iv9NNiL/TTYi/002Iv9NNiL/" +
   "TTYi/002Iv9NNiL/TTYi/002Iv9NNiL/TTYi/002Iv9NNiL/TTYi/002Iv9NNiL/TTYi/002Iv9NNiL/TTYi/002Iv9NNiL/TTYi/002Iv9NNiL/TTYi/002" +
   "Iv9NNiL/TDUh/043Iv9gRyz/d1s3v3hcOCmAZDwAVj4mAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAABNNiIAe185AHZbNxR6XjmLbVIy8FhAKP9ONyL/" +
   "TTYi/002Iv9ONiL/TjYi/042Iv9ONiL/TjYi/042Iv9ONiL/TjYi/042Iv9ONiL/TjYi/042Iv9ONiL/TjYi/042Iv9ONiL/TjYi/042Iv9ONiL/TjYi/042" +
   "Iv9ONiL/TjYi/042Iv9ONiL/TjYi/042Iv9ONiL/TjYi/042Iv9ONiL/TjYi/042Iv9ONiL/TjYi/042Iv9ONiL/TjYi/002Iv9NNiL/TjYi/1Y+J/9qUDH2" +
   "eV04nHhcOB2AYzwAVT0mAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAB0WDYAb1QzBXtfOUl3Wzi3a1Ax9F1EKv9UPCX/UDgj/043" +
   "Iv9ONyL/Tjci/043Iv9ONyL/Tjci/043Iv9ONyL/Tjci/043Iv9ONyL/Tjci/043Iv9ONyL/Tjci/043Iv9ONyL/Tjci/043Iv9ONyL/Tjci/043Iv9ONyL/" +
   "Tjci/043Iv9ONyL/Tjci/043Iv9ONyL/Tjci/043Iv9ONyL/Tjci/043Iv9ONyL/Tjci/084I/9TOyX/XEMp/2lPMPh2WjfCe185V3NYNQl3WzcAAAAAAAAA" +
   "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAFU9JgCBZT0Adlo3DHtfOkZ6XTmRdFk2yW9UM+ZrUDHzaE0v+WdNL/pnTS/5" +
   "Z00v+WdNL/lnTS/5Z00v+WdNL/lnTS/5Z00v+WdNL/lnTS/5Z00v+WdNL/lnTS/5Z00v+WdNL/lnTS/5Z00v+WdNL/lnTS/5Z00v+WdNL/lnTS/5Z00v+WdN" +
   "L/lnTS/5Z00v+WdNL/lnTS/5Z00v+WdNL/lnTS/6Z00v+WpQMfRuUzPpdFg2znldOJp7XzpPd1w4EZByRABfRisAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
   "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAABtUjIAaE4wAXhcOA97XzomfF86OnZaN0d1WTZJdVk2SXVZNkl1WTZJdVk2SXVZ" +
   "Nkl1WTZJdVk2SXVZNkl1WTZJdVk2SXVZNkl1WTZJdVk2SXVZNkl1WTZJdVk2SXVZNkl1WTZJdVk2SXVZNkl1WTZJdVk2SXVZNkl1WTZJdVk2SXVZNkl1WTZJ" +
   "dVk2SXVZNkl1WTZJdVk2SXVaN0d7Xzk8fF86KXhcOBJtUjICcVY0AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
   "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
   "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
   "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA////////////4AAAAAAH//+AAAAAAAD/" +
   "/gAAAAAAAH/8AAAAAAAAP/gAAAAAAAAf8AAAAAAAAA/gAAAAAAAAB+AAAAAAAAAHwAAAAAAAAAPAAAAAAAAAA4AAAAAAAAABgAAAAAAAAAGAAAAAAAAAAYAA" +
   "AAAAAAABgAAAAAAAAAGAAAAAAAAAAYAAAAAAAAABgAAAAAAAAAGAAAAAAAAAAYAAAAAAAAABgAAAAAAAAAGAAAAAAAAAAYAAAAAAAAABgAAAAAAAAAGAAAAA" +
   "AAAAAYAAAAAAAAABgAAAAAAAAAGAAAAAAAAAAYAAAAAAAAABgAAAAAAAAAGAAAAAAAAAAYAAAAAAAAABgAAAAAAAAAGAAAAAAAAAAYAAAAAAAAABgAAAAAAA" +
   "AAGAAAAAAAAAAYAAAAAAAAABgAAAAAAAAAGAAAAAAAAAAYAAAAAAAAABgAAAAAAAAAGAAAAAAAAAAYAAAAAAAAABgAAAAAAAAAGAAAAAAAAAAYAAAAAAAAAB" +
   "gAAAAAAAAAGAAAAAAAAAAYAAAAAAAAABgAAAAAAAAAHAAAAAAAAAAcAAAAAAAAADwAAAAAAAAAPgAAAAAAAAB+AAAAAAAAAH8AAAAAAAAA/4AAAAAAAAH/wA" +
   "AAAAAAA//gAAAAAAAH//gAAAAAAB///gAAAAAAf///////////8=";
 }
 class Dashboard:Form {
  DateTime nextUpdateCheck=DateTime.UtcNow.AddSeconds(8);
  ReleaseUpdater.Release pendingUpdate;
  bool checkingUpdate=false,installingUpdate=false;
  CancellationTokenSource updateCancel;
  string updateMessage="Update check pending";
  void ToggleAutoUpdates(){
   settings.AutoUpdate=!settings.AutoUpdate;Save();
   if(settings.AutoUpdate){nextUpdateCheck=DateTime.UtcNow;CheckForUpdate(false);}
   Invalidate();
  }
  void CheckForUpdate(bool manual){
   if(closing||checkingUpdate||installingUpdate)return;
   checkingUpdate=true;nextUpdateCheck=DateTime.UtcNow.AddHours(6);updateMessage="Checking GitHub…";Invalidate();
   ThreadPool.QueueUserWorkItem(_=>{
    ReleaseUpdater.CheckResult result=ReleaseUpdater.Check();
    if(closing)return;
    try{BeginInvoke((Action)(()=>{
     checkingUpdate=false;pendingUpdate=result.Available;updateMessage=result.Message;
     if(manual&&pendingUpdate==null)MessageBox.Show(this,updateMessage,"AeroGuide updates",MessageBoxButtons.OK,MessageBoxIcon.Information);
     if(manual&&pendingUpdate!=null)OfferUpdate();
     Invalidate();
    }));}catch{}
   });
  }
  void UpdateButton(){
   if(installingUpdate){if(updateCancel!=null)updateCancel.Cancel();return;}
   if(checkingUpdate)return;
   if(pendingUpdate!=null)OfferUpdate();else CheckForUpdate(true);
  }
  void OfferUpdate(){
   if(pendingUpdate==null||installingUpdate)return;
   ReleaseUpdater.Release release=pendingUpdate;
   if(MessageBox.Show(this,"AeroGuide "+release.Tag+" is available. Download and install the official Windows Installer package ("+(release.Size/1024.0/1024.0).ToString("0.0",CultureInfo.InvariantCulture)+" MB)? AeroGuide will verify its SHA-256 and hand it to Windows security and Windows Installer. AeroGuide will close while Windows Installer applies the update and reopen automatically after a successful interactive installation. If it does not reopen, launch AeroGuide from Start. Your game and saved settings are not changed. AeroGuide is unsigned.","Install AeroGuide "+release.Tag,MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
   installingUpdate=true;updateCancel=new CancellationTokenSource();CancellationToken cancel=updateCancel.Token;
   updateMessage="Downloading "+release.Tag+"… 0%";Invalidate();
   ThreadPool.QueueUserWorkItem(_=>{
    string path=null,error=null;bool cancelled=false;
    try{path=ReleaseUpdater.DownloadInstaller(release,percent=>{
     if(closing)return;try{BeginInvoke((Action)(()=>{if(installingUpdate){updateMessage="Downloading "+release.Tag+"… "+percent+"%";Invalidate();}}));}catch{}
    },cancel);}catch(OperationCanceledException){cancelled=true;}catch(Exception e){error=e.Message;}
    if(closing)return;
    try{BeginInvoke((Action)(()=>{
     bool wasCancelled=cancelled||cancel.IsCancellationRequested;
     updateCancel.Dispose();updateCancel=null;
     if(wasCancelled||path==null){
      installingUpdate=false;updateMessage=wasCancelled?"Update canceled.":"Update failed: "+error;
      if(path!=null)try{File.Delete(path);Directory.Delete(Path.GetDirectoryName(path),false);}catch{}
      if(!wasCancelled)MessageBox.Show(this,updateMessage+"\r\n\r\nNo update was installed. If Windows Security blocked the package, leave protection enabled.","AeroGuide update",MessageBoxButtons.OK,MessageBoxIcon.Warning);
      Invalidate();return;
     }
     updateMessage="Verified installer · waiting for Windows…";Invalidate();Update();
     try{
      // Save settings before handing off; Windows Installer handles the application
      // files and shows its own normal UI. The success-only MSI launch action opens the installed app; the updater does not replace or execute binaries itself.
      Save();ReleaseUpdater.LaunchInstaller(path,release,Handle);
      installingUpdate=false;Close();
     }catch(Exception e){
      installingUpdate=false;updateMessage="Install not started: "+e.Message;
      MessageBox.Show(this,updateMessage+"\r\nIf Windows Security blocked the file, leave protection enabled.","AeroGuide update",MessageBoxButtons.OK,MessageBoxIcon.Warning);Invalidate();
      try{if(File.Exists(path))File.Delete(path);Directory.Delete(Path.GetDirectoryName(path),false);}catch{}
     }
    }));}catch{}
   });
  }

  // A circular, touch-driven game-case shelf, using the user's installed Steam titles.
  readonly System.Windows.Forms.Timer animationTimer=new System.Windows.Forms.Timer();
  double paintCostMs;bool paintCostKnown;
  MemoryStream brandIconStream;System.Drawing.Icon brandWindowIcon;Bitmap brandLogo;
  readonly Stopwatch wheelClock=Stopwatch.StartNew();long lastWheelPrefetch=-200;double wheelFrameSeconds=0;
  readonly Dictionary<string,DateTime> wheelRetry=new Dictionary<string,DateTime>();
  List<Game> wheelGames=new List<Game>();
  bool wheelCollectionIsLibrary=false;string overviewWheelFocusId="",libraryWheelFocusId="";
  readonly WheelArtworkCache wheelCovers=new WheelArtworkCache(64);
  readonly WheelFrameBuffer wheelFrame=new WheelFrameBuffer();
  HashSet<string> wheelPinned=new HashSet<string>();
  readonly HashSet<string> wheelCoverLoading=new HashSet<string>();
  readonly Dictionary<string,string> wheelDescriptions=new Dictionary<string,string>();
  class WheelReview {
   public long Positive,Negative,Total;public bool Available;public DateTime Fetched=DateTime.UtcNow;
   public int Percent{get{return Total<=0?0:(int)Math.Round(100.0*Positive/Total,MidpointRounding.AwayFromZero);}}
  }
  readonly Dictionary<string,WheelReview> wheelReviews=new Dictionary<string,WheelReview>();
  readonly HashSet<string> wheelReviewLoading=new HashSet<string>();
  static WheelReview ParseReview(Dictionary<string,object> result){
   var summary=Dict(result,"query_summary")??Dict(Dict(result,"response"),"query_summary");
   long yes,no,total;
   if(summary==null||!Int64.TryParse(Field(summary,"total_positive"),NumberStyles.Integer,CultureInfo.InvariantCulture,out yes)||!Int64.TryParse(Field(summary,"total_negative"),NumberStyles.Integer,CultureInfo.InvariantCulture,out no)||yes<0||no<0||yes>Int64.MaxValue-no)return null;
   if(!Int64.TryParse(Field(summary,"total_reviews"),NumberStyles.Integer,CultureInfo.InvariantCulture,out total)||total!=yes+no)total=yes+no;
   return new WheelReview(){Available=true,Positive=yes,Negative=no,Total=total};
  }
  static WheelReview ReadWheelReview(string id){
   uint appId;if(!UInt32.TryParse(id,NumberStyles.None,CultureInfo.InvariantCulture,out appId))return new WheelReview();
   try{
    // New Steamworks public review API, all-time, every language, Steam purchases,
    // both recommendations, and Steam's default off-topic exclusion.
    var query=new Dictionary<string,object>{{"appid",appId},{"filter",1},{"languages",new[]{"all"}},{"day_range",0},{"cursor","*"},{"review_type",0},{"purchase_type",0},{"num_per_page",1},{"filter_offtopic_activity",true}};
    string url="https://api.steampowered.com/IUserReviewsService/GetAppReviews/v1/?input_json="+Uri.EscapeDataString(Store.Json().Serialize(query));
    WheelReview info=ParseReview(GetJson(url));if(info!=null)return info;
   }catch{}
   try{
    // Compatibility fallback for Steam deployments that still expose the former endpoint.
    string url="https://store.steampowered.com/appreviews/"+id+"?json=1&filter=recent&language=all&day_range=365&cursor=*&review_type=all&purchase_type=steam&num_per_page=1&filter_offtopic_activity=1";
    WheelReview info=ParseReview(GetJson(url));if(info!=null)return info;
   }catch{}
   return new WheelReview();
  }
  void EnsureWheelReview(){
   Game gm=WheelFocus;if(gm==null||!SteamId(gm.Id)||wheelReviewLoading.Count>=2||wheelReviewLoading.Contains(gm.Id))return;
   WheelReview existing;if(wheelReviews.TryGetValue(gm.Id,out existing)&&(DateTime.UtcNow-existing.Fetched).TotalMinutes<(existing.Available?30:5))return;
   string id=gm.Id;wheelReviewLoading.Add(id);
   ThreadPool.QueueUserWorkItem(_=>{WheelReview value=ReadWheelReview(id);if(closing)return;try{BeginInvoke((Action)(()=>{
    wheelReviewLoading.Remove(id);wheelReviews[id]=value;if(WheelFocus!=null&&WheelFocus.Id==id)InvalidateWheel();
   }));}catch{}});
  }

  readonly HashSet<string> wheelDescriptionLoading=new HashSet<string>();
  class WheelHit {public int Position;public RectangleF Bounds;public WheelHit(int p,RectangleF b){Position=p;Bounds=b;}}
  class WheelCase {public Game Game;public int Position;public double Distance;public WheelCase(Game g,int p,double d){Game=g;Position=p;Distance=d;}}
  readonly List<WheelHit> wheelHits=new List<WheelHit>();
  readonly CaseOpenMotion caseOpenMotion=new CaseOpenMotion();long lastCaseMotionTick=0;
  double wheelPosition=0,wheelTarget=0,wheelDragStart=0,wheelVelocity=0,wheelSettleVelocity=0;float wheelIdleBlend=0;
  float wheelDownX=0,wheelLastX=0;bool wheelDragging=false,wheelMoved=false,wheelIdleVisible=false;
  long wheelLastAction=0,wheelLastMove=0,wheelDetailStart=0;
  static int Wrapped(int n,int count){if(count<=0)return 0;return ((n%count)+count)%count;}
  Game WheelFocus{get{return wheelGames.Count==0?null:wheelGames[Wrapped((int)Math.Round(wheelPosition),wheelGames.Count)];}}
  bool LibraryWheel{get{return tab=="Library"&&settings.LibraryCases;}}
  bool WheelShown{get{return !StartupOverlay&&(tab=="Overview"&&!guideExpanded||LibraryWheel&&!storeMode&&!storeFadeTimer.Enabled);}}
  RectangleF WheelTouchArea{get{return LibraryWheel?LibraryCaseLayout.Touch:new RectangleF(916,96,300,139);}}
  RectangleF WheelRepaintArea{get{return LibraryWheel?LibraryCaseLayout.Repaint:CompactPanelLayout.Frame(868,64,396,250);}}
  float WheelSpacing{get{return LibraryWheel?LibraryCaseLayout.Spacing:62f;}}
  void ResetWheelIdle(){wheelLastAction=wheelClock.ElapsedMilliseconds;wheelIdleVisible=false;wheelIdleBlend=0;WakeAnimation();}
  void InvalidateWheel(){
   if(!WheelShown||scale<=0)return;RectangleF area=NavDock.Map(WheelRepaintArea);
   Invalidate(new Rectangle((int)(ox+area.X*scale),(int)(oy+area.Y*scale),Math.Max(1,(int)(area.Width*scale)+3),Math.Max(1,(int)(area.Height*scale)+3)));
  }
  void RefreshWheelGames(){
   bool library=LibraryWheel;
   List<Game> list=library?LibraryGames():SteamLibraryCatalog.Build(scan.Games,null,null,false,"");
   bool changedContext=wheelCollectionIsLibrary!=library;
   if(!changedContext&&wheelGames.Count==list.Count&&wheelGames.Select(g=>g.Id).SequenceEqual(list.Select(g=>g.Id))){wheelGames=list;return;}
   string focus=WheelFocus==null?"":WheelFocus.Id;
   if(changedContext){
    if(focus!=""){if(wheelCollectionIsLibrary)libraryWheelFocusId=focus;else overviewWheelFocusId=focus;}
    focus=library?libraryWheelFocusId:overviewWheelFocusId;
   }
   if(!library&&settings.AutoFollow&&settings.Selected==running&&!wheelGames.Any(g=>g.Id==running)&&list.Any(g=>g.Id==running))focus=running;
   if(String.IsNullOrWhiteSpace(focus))focus=settings.Selected;
   wheelDragging=false;Capture=false;wheelCollectionIsLibrary=library;wheelGames=list;
   int index=wheelGames.FindIndex(g=>g.Id==focus);
   if(index<0)index=wheelGames.FindIndex(g=>g.Id==settings.Selected);
   wheelPosition=wheelTarget=Math.Max(0,index);wheelSettleVelocity=0;caseOpenMotion.Reset();wheelHits.Clear();wheelFrame.Dispose();ResetWheelIdle();InvalidateWheel();
  }
  void FocusWheel(string id){
   // Auto-follow and dashboard selection should never interrupt somebody
   // browsing their library cases. Remember the installed overview focus.
   if(wheelCollectionIsLibrary){if(scan.Games.Any(g=>g.Id==id))overviewWheelFocusId=id;return;}
   if(wheelGames.Count==0||wheelDragging)return;
   int index=wheelGames.FindIndex(g=>g.Id==id);if(index<0)return;
   double nearest=index+Math.Round((wheelPosition-index)/wheelGames.Count)*wheelGames.Count;
   if(Math.Abs(nearest-wheelPosition)>4.5){caseOpenMotion.Reset();wheelPosition=nearest;wheelSettleVelocity=0;}
   wheelTarget=nearest;ResetWheelIdle();InvalidateWheel();
  }
  void MoveWheel(int amount){
   if(wheelGames.Count<=1)return;
   wheelTarget=Math.Round(wheelTarget)+amount;ResetWheelIdle();InvalidateWheel();
  }
  void WheelStart(PointF p){
   if(wheelGames.Count==0)return;
   wheelDragging=true;wheelMoved=false;wheelDragStart=wheelPosition;wheelTarget=wheelPosition;wheelDownX=wheelLastX=p.X;wheelVelocity=wheelSettleVelocity=0;wheelLastMove=wheelClock.ElapsedMilliseconds;
   ResetWheelIdle();Capture=true;InvalidateWheel();
  }
  void WheelMove(PointF p){
   if(!wheelDragging)return;
   if(Math.Abs(p.X-wheelDownX)>4)wheelMoved=true;
   long now=wheelClock.ElapsedMilliseconds;double elapsed=Math.Max(.008,(now-wheelLastMove)/1000.0);
   double newest=-(p.X-wheelLastX)/WheelSpacing/elapsed;double blend=1-Math.Exp(-elapsed*38);wheelVelocity+=(newest-wheelVelocity)*blend;
   wheelLastX=p.X;wheelLastMove=now;ResetWheelIdle();
   if(wheelGames.Count>1){wheelPosition=wheelDragStart-(p.X-wheelDownX)/WheelSpacing;wheelTarget=wheelPosition;}
   InvalidateWheel();
  }
  void WheelEnd(PointF p){
   if(!wheelDragging)return;
   bool moved=wheelMoved||Math.Abs(p.X-wheelDownX)>4;wheelDragging=false;Capture=false;ResetWheelIdle();
   if(moved){
    double toss=wheelClock.ElapsedMilliseconds-wheelLastMove<150?Math.Max(-2.5,Math.Min(2.5,wheelVelocity*0.12)):0;
    wheelTarget=Math.Round(wheelPosition+toss);
    wheelSettleVelocity=toss==0?0:Math.Max(-10,Math.Min(10,wheelVelocity));
    if(wheelSettleVelocity*(wheelTarget-wheelPosition)<=0)wheelSettleVelocity=0;
   }else{
    WheelHit hit=wheelHits.AsEnumerable().Reverse().FirstOrDefault(h=>h.Bounds.Contains(p));
    if(hit!=null)wheelTarget=hit.Position;else wheelTarget=Math.Round(wheelPosition);
   }
   InvalidateWheel();
  }
  bool WheelStable{get{return !wheelDragging&&Math.Abs(wheelTarget-wheelPosition)<.018&&Math.Abs(wheelSettleVelocity)<.12;}}
  void WheelAnimation(object sender,EventArgs e){
   long now=wheelClock.ElapsedMilliseconds;double elapsed=MotionTiming.Delta((now-lastCaseMotionTick)/1000.0);lastCaseMotionTick=now;
   if(closing||!WheelShown||!Visible||WindowState==FormWindowState.Minimized||widgetHandoff||ModalOpen()){caseOpenMotion.Reset();return;}
   wheelFrameSeconds=now/1000.0;
   bool redraw=false;
   if(!wheelDragging){
    redraw=MotionTiming.Settle(ref wheelPosition,ref wheelSettleVelocity,wheelTarget,elapsed);
    if(wheelGames.Count>0&&wheelPosition==wheelTarget&&Math.Abs(wheelPosition)>wheelGames.Count*5){wheelPosition=wheelTarget=Wrapped((int)Math.Round(wheelPosition),wheelGames.Count);}
   }
   Game focused=WheelFocus;
   string opening=WheelStable&&focused!=null&&now-wheelLastAction>=90?focused.Id:null;
   if(caseOpenMotion.Advance(opening,elapsed))redraw=true;
   bool show=WheelStable&&wheelGames.Count>0&&now-wheelLastAction>=1050;
   if(show!=wheelIdleVisible){wheelIdleVisible=show;redraw=true;if(show){wheelDetailStart=now;EnsureWheelImages();EnsureWheelDescription();EnsureWheelReview();}}
   // Fade the description in only once the selected game has settled.
   float blend=show?MotionTiming.Smooth((now-wheelDetailStart)/240.0):0;
   if(blend!=wheelIdleBlend){wheelIdleBlend=blend;redraw=true;}
   if(now-lastWheelPrefetch>=150){lastWheelPrefetch=now;EnsureWheelImages();}
   if(wheelGames.Count>1)redraw=true;
   if(redraw)InvalidateWheel();
  }
  void WakeAnimation(){if(!closing&&animationTimer.Interval>MotionTiming.SlowFrame){lastCaseMotionTick=wheelClock.ElapsedMilliseconds;animationTimer.Interval=MotionTiming.FrameInterval(MotionTiming.FastFrame,paintCostMs);}}
  void AnimationFrame(object sender,EventArgs e){
   if(closing)return;
   AdvanceButtonFeedback();if(closing)return;
   if(NavigationAnimating&&!StartupOverlay&&!startupReveal&&!storeFadeTimer.Enabled&&Visible&&!widgetHandoff&&WindowState!=FormWindowState.Minimized){
    // Header and wheel damage used to merge into a near-full dashboard paint.
    // Give the short navigation transition its own cheap header paint frames.
    // Polling and new achievement notifications still remain independent.
    lastCaseMotionTick=wheelClock.ElapsedMilliseconds;themeClock.Stop();
    if(achievementTimer.Enabled)AchievementAnimationTick(sender,e);
    if(animationTimer.Interval!=MotionTiming.FastFrame)animationTimer.Interval=MotionTiming.FastFrame;
    return;
   }
   // WinForms merges these invalidations into one paint. Sampling visual
   // tracks on the same cadence avoids redundant frames and phase tearing.
   if(achievementTimer.Enabled)AchievementAnimationTick(sender,e);
   if(achievementAccordion.Advance(AchievementNow)&&AchievementPanelVisible)InvalidateAchievementPanel();
   AdvanceAchievementScroll();
   if(celebrationTimer.Enabled)CelebrationTick(sender,e);
   if(storeFadeTimer.Enabled)StoreFadeTick(sender,e);
   if(themeTimer.Enabled)ThemeTick(sender,e);
   WheelAnimation(sender,e);
   bool active=Visible&&WindowState!=FormWindowState.Minimized&&!widgetHandoff&&
    (buttonFeedback.Running||closeAfterButton>0||celebrationTimer.Enabled||storeFadeTimer.Enabled||themeTimer.Enabled&&!StoreActive||WheelShown&&wheelGames.Count>0||achievementTimer.Enabled||(achievementAccordion.Running||achievementListScroll.Moving)&&AchievementPanelVisible);
   int interval=active?MotionTiming.FrameInterval(animationTimer.Interval>MotionTiming.SlowFrame?MotionTiming.FastFrame:animationTimer.Interval,paintCostMs):100;
   if(animationTimer.Interval!=interval)animationTimer.Interval=interval;
  }
  HashSet<string> WheelPins(){
   var pinned=new HashSet<string>();if(!String.IsNullOrEmpty(settings.Selected))pinned.Add(settings.Selected);
   if(wheelGames.Count==0)return pinned;
   int center=(int)Math.Round(wheelPosition);
   for(int offset=-5;offset<=5;offset++)pinned.Add(wheelGames[Wrapped(center+offset,wheelGames.Count)].Id);
   int target=(int)Math.Round(wheelTarget);
   for(int offset=-3;offset<=3;offset++)pinned.Add(wheelGames[Wrapped(target+offset,wheelGames.Count)].Id);
   return pinned;
  }
  bool OfferWheelCover(string id,Bitmap image){
   string evicted;bool changed=wheelCovers.Offer(id,image,wheelPinned,out evicted);
   if(evicted!=null)wheelRetry.Remove(evicted);
   return changed;
  }
  Bitmap WheelCover(Game game){
   Bitmap image=wheelCovers.Get(game.Id);
   if(WheelArtworkCache.Portrait(image))return image;
   Artwork a;artCache.TryGetValue(game.Id,out a);
   Bitmap shared=a==null?null:(a.Cover??a.Hero);
   // Copy once into the shelf's own lifetime. The dashboard may evict/dispose
   // its artwork at any time between paints; never borrow it for the carousel.
   if(shared!=null&&(image==null||WheelArtworkCache.Portrait(shared))){
    float ratio=Math.Min(1f,450f/Math.Max(shared.Width,shared.Height));
    int width=Math.Max(1,(int)(shared.Width*ratio)),height=Math.Max(1,(int)(shared.Height*ratio));
    if(image==null||height>width*1.12||((long)width*height>(long)image.Width*image.Height)){
     Bitmap copy=null;try{copy=new Bitmap(shared,width,height);}catch(ExternalException){}catch(ArgumentException){}
     if(copy!=null)OfferWheelCover(game.Id,copy);
     image=wheelCovers.Get(game.Id);
    }
   }
   return image;
  }
  void EnsureWheelImages(){
   if(!WheelShown||wheelGames.Count==0)return;
   wheelPinned=WheelPins();
   if(wheelCoverLoading.Count>=4)return;
   int center=(int)Math.Round(wheelPosition);
   foreach(int offset in new[]{0,-1,1,-2,2,-3,3,-4,4,-5,5}){
    if(wheelCoverLoading.Count>=4)break;Game game=wheelGames[Wrapped(center+offset,wheelGames.Count)];if(!SteamId(game.Id))continue;
    Bitmap previous=WheelCover(game);DateTime retry;
    if(WheelArtworkCache.Portrait(previous)||wheelCoverLoading.Contains(game.Id)||wheelRetry.TryGetValue(game.Id,out retry)&&DateTime.UtcNow<retry)continue;
    string id=game.Id,root=scan.Root;wheelCoverLoading.Add(id);
    ThreadPool.QueueUserWorkItem(_=>{
     Bitmap image=null;try{image=SteamArtwork.LoadCase(root,id);}catch{}
     if(closing){if(image!=null)image.Dispose();return;}
     try{BeginInvoke((Action)(()=>{
      wheelCoverLoading.Remove(id);if(closing){if(image!=null)image.Dispose();return;}
      wheelPinned=WheelPins();bool portrait=WheelArtworkCache.Portrait(image);
      bool changed=OfferWheelCover(id,image);
      if(portrait&&changed)wheelRetry.Remove(id);
      else wheelRetry[id]=DateTime.UtcNow.AddMinutes(image==null?1:5);
      // A failed or equal-quality refresh doesn't change the displayed image.
      if(changed&&wheelPinned.Contains(id))InvalidateWheel();
     }));}catch{if(image!=null)image.Dispose();}
    });
   }
  }
  static string ReadWheelDescription(string id){
   try{
    // The Steam Store exposes public app descriptions. This is not a formal,
    // guaranteed Steamworks API. Failure is handled as unavailable.
    var root=GetJson("https://store.steampowered.com/api/appdetails?appids="+Uri.EscapeDataString(id)+"&filters=basic&l=english");
    var data=Dict(Dict(root,id),"data");string desc=Field(data,"short_description");
    desc=WebUtility.HtmlDecode(Regex.Replace(desc??"","<[^>]+>"," "));desc=Regex.Replace(desc,@"\s+"," ").Trim();
    if(desc.Length>250)desc=desc.Substring(0,247).TrimEnd()+"…";return desc;
   }catch{return "";}
  }
  void EnsureWheelDescription(){
   Game gm=WheelFocus;if(gm==null||!SteamId(gm.Id)||wheelDescriptionLoading.Count>=2||wheelDescriptions.ContainsKey(gm.Id)||wheelDescriptionLoading.Contains(gm.Id))return;
   string id=gm.Id;wheelDescriptionLoading.Add(id);
   ThreadPool.QueueUserWorkItem(_=>{string value=ReadWheelDescription(id);if(closing)return;try{BeginInvoke((Action)(()=>{
    wheelDescriptionLoading.Remove(id);wheelDescriptions[id]=value;if(WheelFocus!=null&&WheelFocus.Id==id)InvalidateWheel();
   }));}catch{}});
  }
  List<WheelCase> VisibleCases(){
   List<WheelCase> cases=new List<WheelCase>();if(wheelGames.Count==0)return cases;int center=(int)Math.Round(wheelPosition);
   // Continue projecting cases until they are physically outside the shelf clip.
   // A cutoff inside the rail caused the outer covers to pop in/out.
   for(int offset=-4;offset<=4;offset++){
    int pos=center+offset;double d=pos-wheelPosition;if(Math.Abs(d)>3.6)continue;Game gm=wheelGames[Wrapped(pos,wheelGames.Count)];
    WheelCase old=cases.FirstOrDefault(x=>x.Game.Id==gm.Id);if(old!=null){if(Math.Abs(old.Distance)<=Math.Abs(d))continue;cases.Remove(old);}
    cases.Add(new WheelCase(gm,pos,d));
   }
   return cases.OrderByDescending(c=>Math.Abs(c.Distance)).ToList();
  }
  static PointF FacePoint(PointF tl,PointF tr,PointF bl,float u,float v){
   return new PointF(tl.X+(tr.X-tl.X)*u+(bl.X-tl.X)*v,tl.Y+(tr.Y-tl.Y)*u+(bl.Y-tl.Y)*v);
  }
  static RectangleF BoundsOf(IEnumerable<PointF> points){return PhysicalCasePose.Bounds(points);}
  void GlossCase(Graphics g,PointF[] face,RectangleF bounds,float phase,float intensity){
   // A traveling, low-opacity reflection, clipped to the physical cover surface.
   if(intensity<=0||bounds.Width<1||bounds.Height<1)return;
   float x=bounds.Left-bounds.Width*0.9f+(bounds.Width*2.8f)*phase;
   RectangleF sweep=new RectangleF(x,bounds.Top-2,bounds.Width*0.58f,Math.Max(1,bounds.Height+4));
   using(GraphicsPath clip=new GraphicsPath())using(LinearGradientBrush sheen=new LinearGradientBrush(sweep,Color.Transparent,Color.Transparent,25f)){
    clip.AddPolygon(face);GraphicsState save=g.Save();g.SetClip(clip,CombineMode.Intersect);
    sheen.InterpolationColors=new ColorBlend(){Positions=new[]{0f,0.24f,0.50f,0.73f,1f},Colors=new[]{Color.Transparent,Color.FromArgb((int)(12*intensity),255,255,255),Color.FromArgb((int)(43*intensity),237,246,255),Color.FromArgb((int)(13*intensity),255,255,255),Color.Transparent}};
    g.FillRectangle(sheen,sweep);g.Restore(save);
   }
  }
  void DrawWheelCase(Graphics g,WheelCase c){
   float abs=Math.Abs((float)c.Distance);
   PhysicalCasePose pose=new PhysicalCasePose(c.Distance,LibraryWheel,caseOpenMotion.For(c.Game.Id));
   float w=pose.Width,h=pose.Height,depth=pose.Depth,factor=pose.Factor;
   Func<float,float,float,PointF> project=pose.Project;
   PointF tl=project(-w/2,-h/2,depth/2),tr=project(w/2,-h/2,depth/2),bl=project(-w/2,h/2,depth/2),br=project(w/2,h/2,depth/2);
   PointF btl=project(-w/2,-h/2,-depth/2),btr=project(w/2,-h/2,-depth/2),bbl=project(-w/2,h/2,-depth/2),bbr=project(w/2,h/2,-depth/2);
   Color tint=VividColor.Accent(SteamArtwork.Fallback(c.Game.Id),settings.VividLevel);float focusWeight=MotionTiming.Focus(c.Distance);
   PointF[] face={tl,tr,br,bl},topFace={btl,btr,tr,tl};
   PointF[] spine=pose.Yaw>=0?new[]{btl,tl,bl,bbl}:new[]{tr,btr,bbr,br};
   RectangleF bounds=BoundsOf(new[]{tl,tr,bl,br,btl,btr,bbl,bbr});
   using(SolidBrush shadow=new SolidBrush(Color.FromArgb((int)Math.Round(83+22*focusWeight),0,0,0)))g.FillEllipse(shadow,bounds.Left-5,bounds.Bottom-7,bounds.Width+10,12);
   using(SolidBrush shadow=new SolidBrush(Color.FromArgb(58,0,0,0)))g.FillPolygon(shadow,face.Select(p=>new PointF(p.X+4,p.Y+5)).ToArray());
   using(SolidBrush b=new SolidBrush(Mix(bg,tint,0.34f)))g.FillPolygon(b,topFace);
   using(SolidBrush b=new SolidBrush(Mix(bg,tint,0.23f)))g.FillPolygon(b,spine);
   using(Pen edge=new Pen(Mix(bg,tint,0.64f),0.9f)){g.DrawPolygon(edge,topFace);g.DrawPolygon(edge,spine);}
   Bitmap art=WheelCover(c.Game);
   if(pose.Open>0.0001f){
    // Draw rear molded tray, then the sliding optical disc, then the hinged
    // artwork lid. The lid physically occludes the part of the disc inside.
    PhysicalCaseArt.DrawTray(g,pose,bg,tint);
    bounds=RectangleF.Union(bounds,PhysicalCaseArt.DrawDisc(g,pose,art,tint,settings.VividLevel));
    PhysicalCaseArt.DrawLidEdges(g,pose,bg,tint);
    tl=pose.Lid(0,0);tr=pose.Lid(1,0);bl=pose.Lid(0,1);br=pose.Lid(1,1);
    face=new[]{tl,tr,br,bl};
    bounds=RectangleF.Union(bounds,BoundsOf(face));
   }
   RectangleF front=BoundsOf(face);
   using(SolidBrush shell=new SolidBrush(Mix(bg,tint,0.18f)))g.FillPolygon(shell,face);
   using(LinearGradientBrush baseCoat=new LinearGradientBrush(front,Mix(bg,tint,0.30f),Mix(bg,tint,0.07f),90f))g.FillPolygon(baseCoat,face);
   if(art!=null){
    float u0=0.045f,u1=0.955f,v0=0.036f,v1=0.964f;
    // Preserve real artwork proportions, especially a wide fallback header.
    float aspect=art.Width/(float)art.Height,available=w*(u1-u0)/(h*(v1-v0));
    if(aspect>available){float span=(u1-u0)*w/aspect/h;v0=0.5f-span/2;v1=0.5f+span/2;}
    else{float span=(v1-v0)*h*aspect/w;u0=0.5f-span/2;u1=0.5f+span/2;}
    PointF[] dest={FacePoint(tl,tr,bl,u0,v0),FacePoint(tl,tr,bl,u1,v0),FacePoint(tl,tr,bl,u0,v1)};
    GraphicsState save=g.Save();using(GraphicsPath clip=new GraphicsPath()){clip.AddPolygon(face);g.SetClip(clip,CombineMode.Intersect);g.InterpolationMode=InterpolationMode.HighQualityBicubic;VividColor.Draw(g,art,dest,new RectangleF(0,0,art.Width,art.Height),settings.VividLevel);
     if(aspect>1f&&front.Width>31)TextAt(g,c.Game.Name,front.Left+3,front.Bottom-24*factor,front.Width-6,20*factor,Math.Max(7,10*factor),white,true,true,true);
    }g.Restore(save);
   }else{
    GraphicsState save=g.Save();using(GraphicsPath clip=new GraphicsPath()){clip.AddPolygon(face);g.SetClip(clip,CombineMode.Intersect);
     TextAt(g,c.Game.Name,front.Left+4,front.Top+8,Math.Max(4,front.Width-8),front.Height-16,Math.Max(7,11*factor),white,true,true,true);
    }g.Restore(save);
   }
   // Deepen the receding cases slightly while keeping their art readable.
   if(focusWeight<1){using(SolidBrush dim=new SolidBrush(Color.FromArgb((int)Math.Round(Math.Min(82,abs*28)*(1-focusWeight)),bg)))g.FillPolygon(dim,face);
    float phase=(float)((wheelFrameSeconds/4.6+(c.Game.Id.GetHashCode()&0xffff)*0.117)%1.0);if(phase<0)phase+=1;
    GlossCase(g,face,front,phase,(1-focusWeight)*Math.Max(0.55f,1-abs*0.12f)*(settings.VividLevel==2?1.12f:1f));
   }
   using(Pen rim=new Pen(Mix(Mix(border,tint,0.55f),Mix(white,cyan,0.46f),focusWeight),0.8f+0.9f*focusWeight))g.DrawPolygon(rim,face);
   using(Pen bevel=new Pen(Color.FromArgb((int)Math.Round(85+70*focusWeight),255,255,255),0.85f)){g.DrawLine(bevel,tl,tr);g.DrawLine(bevel,tl,bl);}
   if(focusWeight>0){using(Pen glow=new Pen(Color.FromArgb((int)Math.Round(105*focusWeight),cyan),2.8f))g.DrawLine(glow,tl,tr);}
   if(c.Game.Id==running&&focusWeight>0){Rect(g,MotionTiming.Opacity(green,focusWeight),front.Right-15,front.Bottom-12,11,7,3);}
   RectangleF hit=RectangleF.Intersect(bounds,WheelTouchArea);if(hit.Width>0&&hit.Height>0)wheelHits.Add(new WheelHit(c.Position,hit));
  }
  void SelectWheelGame(){Game gm=WheelFocus;if(gm!=null){bool fromLibrary=LibraryWheel;Choose(gm.Id,true);status="Selected "+gm.Name;if(fromLibrary)SetTab("Overview");}}
  void LaunchWheelGame(){Game gm=WheelFocus;if(gm!=null&&gm.Installed&&SteamId(gm.Id)){Choose(gm.Id,false);settings.AutoFollow=true;Save();Open("steam://rungameid/"+gm.Id);status="Launching "+gm.Name+" through Steam…";}}
  void PaintCaseShelf(Graphics g,RectangleF stage,RectangleF clip,Bitmap backdrop,float dim,RectangleF arc){
   wheelPinned=WheelPins();
   var previousHits=wheelHits.ToArray();wheelHits.Clear();
   Size pixels=new Size((int)Math.Round(stage.Width*2),(int)Math.Round(stage.Height*2));
   bool complete;bool oldBody=bodyPainting;
   bodyPainting=false;try{complete=wheelFrame.Render(pixels,frame=>{
    frame.ScaleTransform(2f,2f);frame.TranslateTransform(-stage.X,-stage.Y);
    Rect(frame,Mix(bg,cyan,0.045f),stage.X,stage.Y,stage.Width,stage.Height,8);
    ArtworkPocket(frame,backdrop,stage.X,stage.Y,stage.Width,stage.Height,dim);
    using(Pen rail=new Pen(Mix(border,cyan,0.25f),1.2f))frame.DrawArc(rail,arc.X,arc.Y,arc.Width,arc.Height,180,180);
    GraphicsState state=frame.Save();frame.SetClip(clip,CombineMode.Intersect);
    foreach(WheelCase c in VisibleCases())DrawWheelCase(frame,c);
    frame.Restore(state);
   });}finally{bodyPainting=oldBody;}
   if(!complete){wheelHits.Clear();if(wheelFrame.Frame!=null)wheelHits.AddRange(previousHits);}
   Bitmap ready=wheelFrame.Frame;
   if(ready!=null){
    RectangleF dest=bodyPainting?NavDock.UniformSlot(stage):stage;
    if(dest!=stage){
     Rect(g,Mix(bg,cyan,.045f),stage.X,stage.Y,stage.Width,stage.Height,8);
     if(complete)foreach(WheelHit hit in wheelHits){RectangleF r=hit.Bounds;hit.Bounds=new RectangleF(r.X,dest.Y+(r.Y-stage.Y)*dest.Height/stage.Height,r.Width,r.Height*dest.Height/stage.Height);}
    }
    g.DrawImage(ready,dest,new RectangleF(0,0,ready.Width,ready.Height),GraphicsUnit.Pixel);
   }
  }
  void PaintWheel(Graphics g){
   Panel(g,868,64,396,250);DrawLabel(g,"GAME CASES",882,73,176);TextAt(g,wheelGames.Count+" installed",1065,72,184,23,11,muted,true,true);
   if(wheelGames.Count==0){TextAt(g,"No installed Steam games found",882,125,368,42,18,white,true,true);TextAt(g,"Open Steam, rescan your library, or choose a saved profile.",892,169,348,47,13,muted,false,true,true);ArtworkPocket(g,SceneImage,882,219,368,47,0.22f);DrawButton(g,"Open library",882,273,368,29,()=>SetTab("Library"),true);return;}
   PaintCaseShelf(g,OverviewCaseShelf.Stage,OverviewCaseShelf.Clip,SceneImage,OverviewCaseShelf.Dim,OverviewCaseShelf.Arc);
   HitBox(WheelTouchArea,SelectWheelGame);
   DrawButton(g,"‹",884,142,28,42,()=>MoveWheel(-1));DrawButton(g,"›",1220,142,28,42,()=>MoveWheel(1));
   Game focused=WheelFocus;
   if(wheelIdleBlend<1){
    TextAt(g,focused==null?"":focused.Name,882,234,368,21,13,MotionTiming.Opacity(white,1-wheelIdleBlend),true,true);
    TextAt(g,"Swipe or use the arrows to rotate",882,253,368,18,10,MotionTiming.Opacity(muted,1-wheelIdleBlend),false,true);
   }
   if(wheelIdleVisible&&focused!=null&&wheelIdleBlend>0){
    Rect(g,MotionTiming.Opacity(Mix(panel,cyan,0.075f),wheelIdleBlend),882,219,368,55,5);PanelBorder(g,MotionTiming.Opacity(Mix(border,cyan,0.27f),wheelIdleBlend),new RectangleF(882,219,368,55),5);
    TextAt(g,focused.Name,889,220,240,17,12,MotionTiming.Opacity(white,wheelIdleBlend),true);
    WheelReview review;bool hasReview=wheelReviews.TryGetValue(focused.Id,out review);
    string rating=!hasReview?"Reviews…":!review.Available?"No review data":review.Total==0?"No reviews":review.Percent+"% positive";
    Color reviewColor=hasReview&&review.Available&&review.Total>0?(review.Percent>=70?green:review.Percent>=40?gold:Color.FromArgb(244,133,133)):muted;
    TextAt(g,rating,1131,220,115,17,11,MotionTiming.Opacity(reviewColor,wheelIdleBlend),true,true);
    string desc;bool has=wheelDescriptions.TryGetValue(focused.Id,out desc);
    TextAt(g,has?(String.IsNullOrWhiteSpace(desc)?"Steam store description unavailable.":desc):"Loading Steam store description…",889,237,354,24,10,MotionTiming.Opacity(muted,wheelIdleBlend),false,false,true);
    string count=hasReview&&review.Available?review.Total.ToString("N0",CultureInfo.CurrentCulture)+" overall Steam reviews"+(focused.Id==running?"  ·  Running":""):"Overall Steam reviews"+(focused.Id==running?"  ·  Running":"");
    TextAt(g,count,889,261,354,12,9,MotionTiming.Opacity(reviewColor,wheelIdleBlend),true);
   }
   DrawButton(g,"Select game",882,279,118,25,SelectWheelGame,true);
   DrawButton(g,"Launch",1006,279,104,25,LaunchWheelGame);
   DrawButton(g,"All games",1116,279,134,25,()=>SetTab("Library"));
  }

  void InstallWheelGame(){
   Game gm=WheelFocus;if(gm==null||!gm.Owned||gm.Installed||!SteamId(gm.Id))return;
   if(MessageBox.Show(this,"Open Steam to install "+gm.Name+"? Steam will manage the installation and confirm availability.","Install in Steam",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
   Open("steam://install/"+gm.Id);status="Opening Steam installation for "+gm.Name+"…";
  }
  void OpenWheelStorePage(){Game gm=WheelFocus;if(gm!=null&&SteamId(gm.Id))Open("https://store.steampowered.com/app/"+gm.Id+"/");}
  void PaintLibraryCaseWheel(Graphics g){
   RectangleF stage=LibraryCaseLayout.Stage,detail=LibraryCaseLayout.Details;
   if(wheelGames.Count==0){
    string empty=settings.LibraryAllGames&&!SteamAccountConnected?"Connect your Steam account to load uninstalled games.":settings.LibraryAllGames&&ownedLoading?"Loading your Steam library…":"No games match this collection or search.";
    TextAt(g,empty,stage.X,stage.Y+22,1220,110,18,white,false,true,true);wheelHits.Clear();return;
   }
   Game focused=WheelFocus;
   wheelPinned=WheelPins();
   PaintCaseShelf(g,stage,LibraryCaseLayout.Touch,focused==null?null:WheelCover(focused),0.40f,new RectangleF(74,268,652,48));
   HitBox(WheelTouchArea,SelectWheelGame);
   DrawButton(g,"‹",34,205,28,42,()=>MoveWheel(-1));DrawButton(g,"›",738,205,28,42,()=>MoveWheel(1));
   Rect(g,Mix(panel,cyan,0.075f),detail.X,detail.Y,detail.Width,detail.Height,8);
   PanelBorder(g,Mix(border,cyan,0.27f),detail,6);
   if(focused==null)return;
   string gameStatus=SteamLibraryCatalog.GameStatus(focused,running);
   Color statusColor=focused.Id==running&&focused.Installed?green:focused.Owned&&!focused.Installed?gold:muted;
   TextAt(g,focused.Name,792,146,448,28,18,white,true);
   TextAt(g,gameStatus+(focused.Owned&&!focused.Installed?" · In Steam library":""),792,175,246,20,12,statusColor,true);
   int position=Wrapped((int)Math.Round(wheelPosition),wheelGames.Count)+1;
   TextAt(g,position.ToString("N0")+" / "+wheelGames.Count.ToString("N0"),1111,175,128,20,11,muted,true,true);
   if(wheelIdleBlend<1||!SteamId(focused.Id)){
    TextAt(g,SteamId(focused.Id)?"Swipe to rotate · Pause for Steam reviews and description":"Saved local profile · No Steam store data",792,207,448,48,13,MotionTiming.Opacity(muted,SteamId(focused.Id)?1-wheelIdleBlend:1),false,false,true);
   }
   if(wheelIdleVisible&&SteamId(focused.Id)&&wheelIdleBlend>0){
    WheelReview review;bool hasReview=wheelReviews.TryGetValue(focused.Id,out review);
    string rating=!hasReview?"Reviews…":!review.Available?"No review data":review.Total==0?"No reviews":review.Percent+"% positive";
    Color reviewColor=hasReview&&review.Available&&review.Total>0?(review.Percent>=70?green:review.Percent>=40?gold:Color.FromArgb(244,133,133)):muted;
    string desc;bool has=wheelDescriptions.TryGetValue(focused.Id,out desc);
    TextAt(g,rating,792,197,148,20,13,MotionTiming.Opacity(reviewColor,wheelIdleBlend),true);
    TextAt(g,hasReview&&review.Available?review.Total.ToString("N0")+" overall Steam reviews":"Overall Steam reviews",942,198,298,20,10,MotionTiming.Opacity(muted,wheelIdleBlend));
    TextAt(g,has?(String.IsNullOrWhiteSpace(desc)?"Steam store description unavailable.":desc):"Loading Steam store description…",792,219,448,60,12,MotionTiming.Opacity(muted,wheelIdleBlend),false,false,true);
   }
   DrawButton(g,"Open dashboard",792,285,147,30,SelectWheelGame,true);
   if(focused.Installed&&SteamId(focused.Id))DrawButton(g,"Launch",945,285,141,30,LaunchWheelGame);
   else if(focused.Owned&&SteamId(focused.Id))DrawButton(g,"Install in Steam",945,285,141,30,InstallWheelGame);
   if(SteamId(focused.Id))DrawButton(g,"Store page",1092,285,147,30,OpenWheelStorePage);
  }

  Control guideView=null;object guideCore=null;
  bool guideBusy=false,guideExpanded=false,guideReady=false;
  string guideMessage="Enable the embedded YouTube browser to search and watch game guides here.",guideUrl="",guideFailure="";
  static readonly string YouTubeHome="https://www.youtube.com/";
  void AutoGameGuide(string id){
   if(!settings.AutoGuide||String.IsNullOrWhiteSpace(id))return;
   string title=NameFor(id);string url=GuideSearchUrl(title+" guide");
   if(guideReady){GuideNavigate(url);status="YouTube guides for "+title;}
   else {guideUrl=url;if(!guideBusy)guideMessage="Game detected: "+title+". Enable YouTube to open its guide search automatically.";}
   Invalidate();
  }
  void ToggleAutoGuide(){
   settings.AutoGuide=!settings.AutoGuide;Save();
   if(settings.AutoGuide&&running!="")AutoGameGuide(running);
   Invalidate();
  }
  // Guide URL construction is deliberately independent of browser state.
  string GameGuideQuery(){string title=NameFor(settings.Selected);return String.IsNullOrWhiteSpace(settings.Selected)?"game guide":title+" guide";}
  static string GuideSearchUrl(string query){return YouTubeHome+"results?search_query="+Uri.EscapeDataString(query);}
  static bool AllowedGuideUri(string url){
   Uri u;if(!Uri.TryCreate(url,UriKind.Absolute,out u)||u.Scheme!="https"||!u.IsDefaultPort||!String.IsNullOrEmpty(u.UserInfo))return false;
   string h=u.IdnHost.ToLowerInvariant();
   return h=="youtube.com"||h.EndsWith(".youtube.com",StringComparison.Ordinal)||h=="youtu.be"||h=="consent.google.com"||h=="accounts.google.com";
  }
  static object GetMember(object instance,string property){return instance.GetType().GetProperty(property).GetValue(instance,null);}
  static bool GetBool(object instance,string property){try{return Convert.ToBoolean(GetMember(instance,property));}catch{return false;}}
  static void SetMember(object instance,string property,object value){PropertyInfo p=instance.GetType().GetProperty(property);if(p!=null&&p.CanWrite)p.SetValue(instance,value,null);}
  static void TrySetMember(object instance,string property,object value){try{SetMember(instance,property,value);}catch{}}
  static object CallMember(object instance,string name,params object[] args){
   MethodInfo method=instance.GetType().GetMethods().FirstOrDefault(m=>m.Name==name&&m.GetParameters().Length==args.Length);
   if(method==null)throw new MissingMethodException(instance.GetType().FullName,name);
   return method.Invoke(instance,args);
  }
  static void WatchEvent(object instance,string name,Action<object,object> action){
   EventInfo evt=instance.GetType().GetEvent(name);if(evt==null)return;
   MethodInfo invoke=evt.EventHandlerType.GetMethod("Invoke");ParameterInfo[] signature=invoke.GetParameters();
   if(signature.Length!=2)return;
   ParameterExpression sender=Expression.Parameter(signature[0].ParameterType,"sender"),args=Expression.Parameter(signature[1].ParameterType,"args");
   var body=Expression.Invoke(Expression.Constant(action),Expression.Convert(sender,typeof(object)),Expression.Convert(args,typeof(object)));
   Delegate handler=Expression.Lambda(evt.EventHandlerType,body,sender,args).Compile();evt.AddEventHandler(instance,handler);
  }
  void GuideLayout(){
   if(guideView==null||guideView.IsDisposed)return;
   bool visible=guideReady&&tab=="Overview"&&!StartupOverlay&&!startupReveal;
   if(!visible){if(guideView.Visible)guideView.Hide();return;}
   Rectangle r=NavDock.NativeBounds(ClientSize,CompactPanelLayout.GuideBrowser(guideExpanded));if(r.IsEmpty)return;
   if(guideView.Bounds!=r)guideView.Bounds=r;
   if(!guideView.Visible){guideView.Show();guideView.BringToFront();}
  }
  void ToggleGuideSize(){guideExpanded=!guideExpanded;GuideLayout();Invalidate();}
  void SetGuideFailure(string message){
   guideFailure=message;guideMessage="YouTube could not initialize. Retry setup, open the Microsoft runtime download, or use your regular browser.";guideReady=false;
   if(guideView!=null){try{Controls.Remove(guideView);guideView.Dispose();}catch{}guideView=null;}
   guideCore=null;GuideLayout();Invalidate();
  }
  async void EnableGuide(bool interactive){
   if(guideBusy||guideReady||closing)return;
   if(!GuideSdk.Ready()){
    if(interactive)SetGuideFailure("WebView2 files are missing. Extract the complete official AeroGuide ZIP into one folder.");
    return;
   }
   guideBusy=true;guideFailure="";guideMessage="Starting the YouTube browser...";Invalidate();
   try{
    if(closing||IsDisposed)return;
    guideMessage="Starting the YouTube browser...";Invalidate();
    Type type=GuideSdk.LoadControlType();
    guideView=(Control)Activator.CreateInstance(type);
    PropertyInfo creation=type.GetProperty("CreationProperties");
    if(creation!=null&&creation.CanWrite){
     object props=Activator.CreateInstance(creation.PropertyType);SetMember(props,"UserDataFolder",Path.Combine(Store.Root,"youtube-webview-profile"));creation.SetValue(guideView,props,null);
    }
    TrySetMember(guideView,"DefaultBackgroundColor",Color.FromArgb(16,16,16));
    // An actual WinForms WebView2 control is parented inside the dashboard.
    guideView.Visible=false;guideView.TabStop=true;guideView.Bounds=new Rectangle(0,0,640,360);Controls.Add(guideView);guideView.CreateControl();IntPtr guideHandle=guideView.Handle;
    MethodInfo init=type.GetMethods().Where(m=>m.Name=="EnsureCoreWebView2Async").OrderBy(m=>m.GetParameters().Length).FirstOrDefault();
    if(init==null)throw new MissingMethodException("WebView2.EnsureCoreWebView2Async");
    Task setup=(Task)init.Invoke(guideView,new object[init.GetParameters().Length]);await setup;
    if(closing||IsDisposed)return;
    guideCore=GetMember(guideView,"CoreWebView2");if(guideCore==null)throw new InvalidOperationException("WebView2 did not initialize.");
    object webSettings=GetMember(guideCore,"Settings");
    // No host objects, scripts, message bridge, or access to Steam credentials.
    TrySetMember(webSettings,"IsWebMessageEnabled",false);TrySetMember(webSettings,"AreHostObjectsAllowed",false);
    TrySetMember(webSettings,"AreDevToolsEnabled",false);TrySetMember(webSettings,"IsStatusBarEnabled",false);
    WatchEvent(guideCore,"NavigationStarting",(sender,args)=>{
     string url=Convert.ToString(GetMember(args,"Uri"),CultureInfo.InvariantCulture);
     if(!AllowedGuideUri(url)){SetMember(args,"Cancel",true);status="YouTube pane blocked an outside link. Use Open browser if needed.";Invalidate();}
    });
    WatchEvent(guideCore,"NewWindowRequested",(sender,args)=>{
     SetMember(args,"Handled",true);string url=Convert.ToString(GetMember(args,"Uri"),CultureInfo.InvariantCulture);
     if(AllowedGuideUri(url)&&GetBool(args,"IsUserInitiated"))GuideNavigate(url);
    });
    WatchEvent(guideCore,"PermissionRequested",(sender,args)=>{
     // Game guides do not need camera, microphone, geolocation or notification permissions.
     PropertyInfo p=args.GetType().GetProperty("State");if(p!=null&&p.CanWrite)try{p.SetValue(args,Enum.Parse(p.PropertyType,"Deny"),null);}catch{}
    });
    WatchEvent(guideCore,"DownloadStarting",(sender,args)=>TrySetMember(args,"Cancel",true));
    WatchEvent(guideCore,"SourceChanged",(sender,args)=>{
     if(guideCore==null||closing)return;string url=Convert.ToString(GetMember(guideCore,"Source"),CultureInfo.InvariantCulture);
     if(AllowedGuideUri(url))guideUrl=url;
    });
    WatchEvent(guideCore,"NavigationCompleted",(sender,args)=>{
     if(!GetBool(args,"IsSuccess")){status="YouTube navigation failed. Reload or open in browser.";Invalidate();}
    });
    WatchEvent(guideCore,"ContainsFullScreenElementChanged",(sender,args)=>{
     if(guideCore!=null&&GetBool(guideCore,"ContainsFullScreenElement")&&!guideExpanded){guideExpanded=true;GuideLayout();Invalidate();}
    });
    guideReady=true;GuideLayout();TrySetMember(guideView,"ZoomFactor",0.85d);
    GuideNavigate(AllowedGuideUri(guideUrl)?guideUrl:GuideSearchUrl(GameGuideQuery()));status="YouTube guide window ready.";Invalidate();
   }catch(Exception ex){
    if(!closing){Exception root=ex.GetBaseException();SetGuideFailure(root.GetType().Name+": "+root.Message);status="YouTube setup failed. See the center panel.";}
   }finally{guideBusy=false;if(!closing&&!IsDisposed)Invalidate();}
  }
  void GuideNavigate(string url){
   if(!AllowedGuideUri(url))return;guideUrl=url;
   if(guideReady&&guideCore!=null){try{CallMember(guideCore,"Navigate",url);}catch(Exception ex){status="YouTube navigation failed: "+ex.GetBaseException().Message;}Invalidate();}
   else if(!guideBusy)EnableGuide(true);
  }
  void GuideSearch(){
   string query=Prompt("Search YouTube","Game or specific guide (for example, an achievement walkthrough)",GameGuideQuery(),false);
   if(!String.IsNullOrWhiteSpace(query))GuideNavigate(GuideSearchUrl(query.Trim()));
  }
  void GuideBack(){if(guideReady&&guideCore!=null&&GetBool(guideCore,"CanGoBack"))CallMember(guideCore,"GoBack");}
  void GuideReload(){if(guideReady&&guideCore!=null)CallMember(guideCore,"Reload");else EnableGuide(true);}
  void GuideExternal(){Open(AllowedGuideUri(guideUrl)?guideUrl:GuideSearchUrl(GameGuideQuery()));}
  void DrawGuideButton(Graphics g,string label,RectangleF r,Action action,bool primary=false,bool icon=false){
   StyledButton(g,label,r,action,primary,null,icon?15:11.5f,2);
  }
  void PaintGuide(Graphics g){
   float x=420,w=guideExpanded?844:436;Panel(g,x,64,w,250);
   // Compact 22-unit toolbar remains available while watching a video.
   RectangleF mark=CompactPanelLayout.GuideMark(guideExpanded);
   Rect(g,Color.FromArgb(224,41,53),mark.X,mark.Y,mark.Width,mark.Height,4);
   using(SolidBrush b=new SolidBrush(Color.White))g.FillPolygon(b,new[]{new PointF(mark.X+7,mark.Y+3),new PointF(mark.X+7,mark.Bottom-3),new PointF(mark.X+13,mark.Y+mark.Height/2)});
   RectangleF titleArea=CompactPanelLayout.GuideTitle(guideExpanded);
   if(!titleArea.IsEmpty)TextAt(g,"YouTube guides",titleArea.X,titleArea.Y,titleArea.Width,titleArea.Height,12,white,true);
   RectangleF[] buttons=CompactPanelLayout.GuideButtons(guideExpanded);
   DrawGuideButton(g,settings.AutoGuide?"Auto ✓":"Auto off",buttons[0],ToggleAutoGuide,settings.AutoGuide);
   DrawGuideButton(g,"Game guides",buttons[1],()=>GuideNavigate(GuideSearchUrl(GameGuideQuery())),true);
   DrawGuideButton(g,"Search",buttons[2],GuideSearch);
   DrawGuideButton(g,"‹",buttons[3],GuideBack,false,true);
   DrawGuideButton(g,"↻",buttons[4],GuideReload,false,true);
   DrawGuideButton(g,"↗",buttons[5],GuideExternal,false,true);
   DrawGuideButton(g,guideExpanded?"Shrink":"Expand",buttons[6],ToggleGuideSize);
   if(guideReady)return;
   RectangleF browser=CompactPanelLayout.GuideBrowser(guideExpanded);
   Rect(g,Color.FromArgb(15,19,25),browser.X,browser.Y,browser.Width,browser.Height,4);
   ArtworkPocket(g,SceneImage,browser.X,browser.Y,browser.Width,browser.Height,0.75f);
   string title=guideBusy?"Setting up YouTube":guideFailure!=""?"YouTube setup failed":"YouTube game guides";
   TextAt(g,title,x+23,120,w-46,34,21,white,true,true);
   TextAt(g,guideMessage,x+25,157,w-50,69,13,muted,false,true,true);
   if(guideFailure!=""){
    TextAt(g,guideFailure,x+24,222,w-48,33,10,muted,false,true,true);
    DrawButton(g,"Retry",x+20,266,(w-52)/3,29,()=>EnableGuide(true),true);
    DrawButton(g,"Get runtime",x+26+(w-52)/3,266,(w-52)/3,29,()=>Open(GuideSdk.RuntimeUrl));
    DrawButton(g,"Open browser",x+32+2*(w-52)/3,266,(w-52)/3,29,GuideExternal);
   }else if(!guideBusy){
    DrawButton(g,"Enable YouTube",x+20,254,(w-48)*0.56f,39,()=>EnableGuide(true),true);
    DrawButton(g,"Open browser",x+28+(w-48)*0.56f,254,(w-48)*0.44f,39,GuideExternal);
   }else DrawButton(g,"Open in browser",x+20,254,w-40,39,GuideExternal);
  }

  // The iCUE widget view is not an AeroGuide surface. Keep the desktop app
  // alive and release topmost; the same iCUE hotkey can return to Desktop.
  bool widgetHandoff=false,widgetDisplayMissing=false;
  DateTime lastWidgetRequest=DateTime.MinValue;
  NotifyIcon edgeTray;
  ContextMenuStrip edgeTrayMenu;
  System.Windows.Forms.Timer restoreEdgeTimer;
  string widgetReturnDisplay="";
  string widgetLastResult="No shortcut sent in this session.";
  bool ConfigureEdgeShortcut(){
   EdgeWidgetShortcut.Chord parsed;
   if(!EdgeWidgetShortcut.TryParse(settings.WidgetShortcut,out parsed))EdgeWidgetShortcut.TryParse(EdgeWidgetShortcut.Default,out parsed);
   using(Form f=new Form()){
    f.Text="XENEON EDGE · iCUE display switch";f.StartPosition=FormStartPosition.CenterParent;
    f.ClientSize=new Size(620,405);f.FormBorderStyle=FormBorderStyle.FixedDialog;f.MaximizeBox=false;f.MinimizeBox=false;
    f.BackColor=panel;f.ForeColor=white;f.TopMost=TopMost;f.Font=new Font("Segoe UI",11);
    Label title=new Label(){Text="Set your exact iCUE display-mode shortcut",Left=18,Top=14,Width=584,Height=30,ForeColor=white,Font=new Font("Segoe UI",14,FontStyle.Bold)};f.Controls.Add(title);
    Label details=new Label(){Text="In iCUE, select XENEON EDGE → Screen Setup → Switch Display Mode. Match each key's L (left) or R (right) label below. Leave iCUE running.",Left=18,Top=49,Width=584,Height=66,ForeColor=muted};f.Controls.Add(details);
    string[] names={"Control","Alt","Shift","Key"};
    string[][] options={new[]{"L Ctrl","R Ctrl"},new[]{"None","L Alt","R Alt"},new[]{"None","L Shift","R Shift"},EdgeWidgetShortcut.KeyNames()};
    string[] selected={parsed.Ctrl,parsed.Alt??"None",parsed.Shift??"None",parsed.KeyName};
    ComboBox[] selectors=new ComboBox[4];
    for(int i=0;i<selectors.Length;i++){
     int x=18+i*148;
     Label label=new Label(){Text=names[i],Left=x,Top=118,Width=136,Height=23,ForeColor=muted};f.Controls.Add(label);
     ComboBox box=new ComboBox(){Left=x,Top=144,Width=136,DropDownStyle=ComboBoxStyle.DropDownList,BackColor=bg,ForeColor=white};
     box.Items.AddRange(options[i].Cast<object>().ToArray());box.SelectedItem=selected[i];f.Controls.Add(box);selectors[i]=box;
    }
    Label preview=new Label(){Left=18,Top=187,Width=584,Height=30,ForeColor=white,Font=new Font("Segoe UI",12,FontStyle.Bold)};f.Controls.Add(preview);
    CheckBox focus=new CheckBox(){Text="Focus the iCUE window before sending (optional)",Left=18,Top=220,Width=584,Height=26,ForeColor=white,AutoSize=false,Checked=settings.WidgetFocusICue};f.Controls.Add(focus);
    CheckBox confirm=new CheckBox(){Text="I've configured these exact keys in iCUE.",Left=18,Top=250,Width=584,Height=27,ForeColor=white,AutoSize=false};
    confirm.Checked=settings.WidgetShortcutConfirmed;f.Controls.Add(confirm);
    Label result=new Label(){Text="Last attempt: "+widgetLastResult,Left=18,Top=286,Width=584,Height=65,ForeColor=muted};f.Controls.Add(result);
    Button help=DialogButton("Corsair setup guide",18,354,180,34);help.Click+=(sender,args)=>Open(EdgeWidgetShortcut.SetupUrl);f.Controls.Add(help);
    Button save=DialogButton("Save shortcut",465,354,137,34);save.DialogResult=DialogResult.OK;f.Controls.Add(save);
    Button cancel=DialogButton("Cancel",333,354,124,34);cancel.DialogResult=DialogResult.Cancel;f.Controls.Add(cancel);
    Func<EdgeWidgetShortcut.Chord> readChord=()=>{
     EdgeWidgetShortcut.Chord value;
     string choice=String.Join("+",selectors.Select(box=>Convert.ToString(box.SelectedItem)).Where(t=>t!="None"));
     return EdgeWidgetShortcut.TryParse(choice,out value)?value:null;
    };
    Action refresh=()=>{
     EdgeWidgetShortcut.Chord value=readChord();preview.Text=value==null?"Choose Alt, Shift, or both.":"Shortcut: "+value.Display;
     preview.ForeColor=value==null?gold:cyan;confirm.Enabled=value!=null;save.Enabled=value!=null&&confirm.Checked;
    };
    confirm.CheckedChanged+=(sender,args)=>refresh();
    foreach(ComboBox box in selectors)box.SelectedIndexChanged+=(sender,args)=>{confirm.Checked=false;refresh();};
    refresh();f.AcceptButton=save;f.CancelButton=cancel;
    if(f.ShowDialog(this)!=DialogResult.OK||!confirm.Checked)return false;
    EdgeWidgetShortcut.Chord chord=readChord();if(chord==null)return false;
    settings.WidgetShortcut=chord.Display;settings.WidgetShortcutConfirmed=true;settings.WidgetFocusICue=focus.Checked;Save();status="iCUE shortcut configured: "+chord.Display;Invalidate();return true;
   }
  }
  void InitEdgeTray(){
   if(edgeTray!=null)return;
   edgeTrayMenu=new ContextMenuStrip();
   edgeTrayMenu.Items.Add("Return from iCUE widgets (toggle mode)",null,(sender,args)=>SendEdgeMode(true));
   edgeTrayMenu.Items.Add("Show AeroGuide (Desktop already active)",null,(sender,args)=>RestoreEdgeDashboard(true));
   edgeTrayMenu.Items.Add("Configure iCUE shortcut",null,(sender,args)=>{RestoreEdgeDashboard(false);ConfigureEdgeShortcut();});
   edgeTrayMenu.Items.Add(new ToolStripSeparator());
   edgeTrayMenu.Items.Add("Exit AeroGuide",null,(sender,args)=>Close());
   edgeTray=new NotifyIcon(){Icon=brandWindowIcon??SystemIcons.Application,Text="AeroGuide",ContextMenuStrip=edgeTrayMenu,Visible=true};
   edgeTray.DoubleClick+=(sender,args)=>RestoreEdgeDashboard(true);
  }
  void DisposeEdgeTray(){
   if(restoreEdgeTimer!=null){restoreEdgeTimer.Stop();restoreEdgeTimer.Dispose();restoreEdgeTimer=null;}
   if(edgeTray!=null){edgeTray.Visible=false;edgeTray.Dispose();edgeTray=null;}
   if(edgeTrayMenu!=null){edgeTrayMenu.Dispose();edgeTrayMenu=null;}
  }
  Screen WidgetReturnScreen(){
   Screen[] all=Screen.AllScreens;string target=String.IsNullOrEmpty(widgetReturnDisplay)?settings.Display:widgetReturnDisplay;
   return all.FirstOrDefault(d=>d.DeviceName==target)??all.FirstOrDefault(d=>d.Bounds.Width==2560&&d.Bounds.Height==720);
  }
  void RestoreEdgeDashboard(bool notify){
   if(closing)return;
   Screen screen=WidgetReturnScreen();
   if(screen==null&&widgetHandoff){if(notify)MessageBox.Show("Switch iCUE to Desktop first using "+settings.WidgetShortcut+", then show AeroGuide from its tray icon.","XENEON EDGE",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
   widgetHandoff=false;widgetDisplayMissing=false;
   if(screen!=null){
    settings.Display=screen.DeviceName;
    Bounds=FullscreenWindowPolicy.Bounds(screen.Bounds,screen.WorkingArea,full);
   }
   if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
   TopMost=settings.Topmost;Show();Activate();RefreshFullscreen();GuideLayout();StoreLayout();
   status="AeroGuide ready · iCUE shortcut "+settings.WidgetShortcut;Invalidate();
  }
  void MonitorEdgeHandoff(){
   // Some mode changes remove the display from Windows. Keep the dashboard
   // off the primary monitor while it is disconnected, then restore its
   // original position when Windows exposes the EDGE again.
   if(!widgetHandoff||closing||installingUpdate)return;
   Screen screen=WidgetReturnScreen();
   if(screen==null){
    widgetDisplayMissing=true;
    if(WindowState!=FormWindowState.Minimized)WindowState=FormWindowState.Minimized;
   }else if(widgetDisplayMissing&&!Application.OpenForms.Cast<Form>().Any(f=>f!=this&&f.Modal)){
    RestoreEdgeDashboard(false);
   }
  }
  void ScheduleEdgeReturn(){
   if(restoreEdgeTimer!=null){restoreEdgeTimer.Stop();restoreEdgeTimer.Dispose();}
   int attempts=0;restoreEdgeTimer=new System.Windows.Forms.Timer(){Interval=500};
   restoreEdgeTimer.Tick+=(sender,args)=>{
    attempts++;
    if((attempts>=2&&WidgetReturnScreen()!=null)||attempts>=12){
     restoreEdgeTimer.Stop();restoreEdgeTimer.Dispose();restoreEdgeTimer=null;
     RestoreEdgeDashboard(true);
    }
   };restoreEdgeTimer.Start();
  }
  void SendEdgeMode(bool returning){
   if(installingUpdate||closing)return;
   EdgeWidgetShortcut.Chord chord;
   if(!settings.WidgetShortcutConfirmed||!EdgeWidgetShortcut.TryParse(settings.WidgetShortcut,out chord)){
    if(!ConfigureEdgeShortcut())return;
    if(!EdgeWidgetShortcut.TryParse(settings.WidgetShortcut,out chord))return;
   }
   if(!EdgeWidgetShortcut.ICueRunning()){
    MessageBox.Show(this,"Open CORSAIR iCUE and leave it running. Confirm the Switch Display Mode shortcut in the XENEON EDGE Screen Setup.","iCUE is not running",MessageBoxButtons.OK,MessageBoxIcon.Information);return;
   }
   if((DateTime.UtcNow-lastWidgetRequest).TotalMilliseconds<900)return;
   lastWidgetRequest=DateTime.UtcNow;
   if(!returning){widgetReturnDisplay=settings.Display;widgetDisplayMissing=false;}
   bool previousHandoff=widgetHandoff,wasTop=TopMost;
   // Do not minimize or close: the window stays where it was when iCUE
   // displays its own widgets. Never assume a shortcut dispatch proves mode.
   widgetHandoff=true;ClearFullscreenMark();TopMost=false;
   try{
    int accepted=EdgeWidgetShortcut.Send(chord.Display,settings.WidgetFocusICue);
    widgetLastResult=chord.Display+" · Windows accepted "+accepted+"/"+(chord.Keys.Length*2)+" key events. iCUE mode not confirmed.";
    status="iCUE shortcut sent · "+chord.Display+" · "+accepted+" events accepted";Invalidate();
    if(returning)ScheduleEdgeReturn();
   }catch(Exception ex){
    widgetHandoff=previousHandoff;TopMost=wasTop;RefreshFullscreen();status="iCUE shortcut not sent";widgetLastResult=ex.Message;
    MessageBox.Show(this,ex.Message,"XENEON EDGE",MessageBoxButtons.OK,MessageBoxIcon.Warning);Invalidate();
   }
  }

  Control storeView=null;object storeCore=null;
  bool storeMode=false,storeReady=false,storeBusy=false;
  string storeUrl=SteamStoreNavigation.Home,storeFailure="",storeNotice="";
  readonly AnimationTrack storeFadeTimer=new AnimationTrack();
  readonly Stopwatch storeFadeClock=new Stopwatch();
  bool storeFadeEntering=false;
  float storeFadeOpacity=0f;
  bool StoreActive{get{return tab=="Library"&&storeMode;}}
  void StoreLayout(){
   if(storeView==null||storeView.IsDisposed)return;
   Rectangle r=StoreViewport.BrowserBounds(ClientSize);
   if(StartupOverlay||startupReveal||!StoreActive||!storeReady||r.IsEmpty){if(storeView.Visible)storeView.Hide();return;}
   if(storeView.Bounds!=r)storeView.Bounds=r;
   if(!storeView.Visible){storeView.Show();storeView.BringToFront();}
  }
  void BeginStoreFade(bool entering){
   storeFadeEntering=entering;storeFadeOpacity=entering?0f:1f;
   storeFadeClock.Restart();storeFadeTimer.Start();WakeAnimation();hits.Clear();Invalidate();
  }
  void StopStoreFade(){
   storeFadeTimer.Stop();storeFadeClock.Reset();storeFadeOpacity=0f;
  }
  void StoreFadeTick(object sender,EventArgs args){
   if(closing||tab!="Library"){StopStoreFade();return;}
   double elapsed=storeFadeClock.Elapsed.TotalMilliseconds;
   storeFadeOpacity=StoreViewport.FadeOpacity(elapsed,storeFadeEntering);
   if(elapsed>=StoreViewport.FadeMilliseconds){
    bool entering=storeFadeEntering;StopStoreFade();
    if(entering){
     storeMode=true;hits.Clear();GuideLayout();StoreLayout();
    }else if(WheelShown){ResetWheelIdle();EnsureWheelImages();}
   }
   Invalidate();
  }
  void ToggleLibraryStore(){
   if(tab!="Library"||storeFadeTimer.Enabled)return;
   ExitPadBrowser();padFocus=null;padFocusKey=null;
   if(storeMode){
    // Hide, do not recreate, the browser. Both the Store's page/scroll and
    // the library's search, pagination and selected title stay in memory.
    storeMode=false;hits.Clear();StoreLayout();GuideLayout();BeginStoreFade(false);
   }else{
    BeginStoreFade(true);
    if(!storeReady&&!storeBusy)EnableStore();
   }
  }
  void StoreNotice(string message){
   storeNotice=message;status=message;Invalidate();
  }
  void StoreFail(string message){
   storeFailure=message;storeReady=false;storeCore=null;storeNotice="Store could not load. Retry or open in your browser.";
   if(storeView!=null){try{Controls.Remove(storeView);storeView.Dispose();}catch{}storeView=null;}
   Invalidate();
  }
  async void EnableStore(){
   if(storeBusy||storeReady||closing)return;
   if(!GuideSdk.Ready()){StoreFail("WebView2 files are missing. Install the complete AeroGuide package.");return;}
   storeBusy=true;storeFailure="";storeNotice="";Invalidate();
   try{
    Type type=GuideSdk.LoadControlType();storeView=(Control)Activator.CreateInstance(type);
    PropertyInfo creation=type.GetProperty("CreationProperties");
    if(creation!=null&&creation.CanWrite){
     object props=Activator.CreateInstance(creation.PropertyType);SetMember(props,"UserDataFolder",Path.Combine(Store.Root,"steam-store-webview-profile"));creation.SetValue(storeView,props,null);
    }
    TrySetMember(storeView,"DefaultBackgroundColor",Color.FromArgb(16,18,23));
    storeView.Visible=false;storeView.TabStop=true;storeView.Bounds=new Rectangle(0,0,640,360);Controls.Add(storeView);storeView.CreateControl();IntPtr storeHandle=storeView.Handle;
    MethodInfo init=type.GetMethods().Where(m=>m.Name=="EnsureCoreWebView2Async").OrderBy(m=>m.GetParameters().Length).FirstOrDefault();
    if(init==null)throw new MissingMethodException("WebView2 initialization");
    Task setup=(Task)init.Invoke(storeView,new object[init.GetParameters().Length]);await setup;
    if(closing||IsDisposed)return;
    storeCore=GetMember(storeView,"CoreWebView2");if(storeCore==null)throw new InvalidOperationException("Store browser did not initialize.");
    object webSettings=GetMember(storeCore,"Settings");
    TrySetMember(webSettings,"IsWebMessageEnabled",false);TrySetMember(webSettings,"AreHostObjectsAllowed",false);
    TrySetMember(webSettings,"AreDevToolsEnabled",false);TrySetMember(webSettings,"IsStatusBarEnabled",false);
    WatchEvent(storeCore,"NavigationStarting",(sender,args)=>{
     string url=Convert.ToString(GetMember(args,"Uri"),CultureInfo.InvariantCulture);
     if(!SteamStoreNavigation.Allowed(url)){TrySetMember(args,"Cancel",true);StoreNotice("Steam account, checkout and external pages: use Open browser.");}
     else{storeNotice="";Invalidate();}
    });
    WatchEvent(storeCore,"NewWindowRequested",(sender,args)=>{
     TrySetMember(args,"Handled",true);string url=Convert.ToString(GetMember(args,"Uri"),CultureInfo.InvariantCulture);
     if(SteamStoreNavigation.Allowed(url)&&GetBool(args,"IsUserInitiated"))StoreNavigate(url);
     else StoreNotice("Use Open browser for account, checkout or external pages.");
    });
    WatchEvent(storeCore,"PermissionRequested",(sender,args)=>{
     PropertyInfo p=args.GetType().GetProperty("State");if(p!=null&&p.CanWrite)try{p.SetValue(args,Enum.Parse(p.PropertyType,"Deny"),null);}catch{}
    });
    WatchEvent(storeCore,"DownloadStarting",(sender,args)=>TrySetMember(args,"Cancel",true));
    WatchEvent(storeCore,"SourceChanged",(sender,args)=>{
     if(storeCore==null||closing)return;string url=Convert.ToString(GetMember(storeCore,"Source"),CultureInfo.InvariantCulture);if(SteamStoreNavigation.Allowed(url))storeUrl=url;
    });
    WatchEvent(storeCore,"NavigationCompleted",(sender,args)=>{
     if(!GetBool(args,"IsSuccess")&&storeNotice=="")StoreNotice("Steam Store page not loaded. Reload or open in browser.");
    });
    storeReady=true;TrySetMember(storeView,"ZoomFactor",1.0d);StoreLayout();StoreNavigate(storeUrl);Invalidate();
   }catch(Exception ex){if(!closing)StoreFail(ex.GetBaseException().Message);}
   finally{storeBusy=false;if(!closing&&!IsDisposed)Invalidate();}
  }
  void StoreNavigate(string url){
   if(!SteamStoreNavigation.Allowed(url))return;storeUrl=url;
   if(storeReady&&storeCore!=null){try{CallMember(storeCore,"Navigate",url);}catch(Exception ex){StoreNotice("Steam Store navigation failed: "+ex.GetBaseException().Message);}Invalidate();}
   else if(!storeBusy)EnableStore();
  }
  void StoreSearch(){
   string query=Prompt("Search Steam Store","Game name or search term","",false);
   if(!String.IsNullOrWhiteSpace(query))StoreNavigate(SteamStoreNavigation.Search(query));
  }
  void StoreExternal(){Open(SteamStoreNavigation.Allowed(storeUrl)?storeUrl:SteamStoreNavigation.Home);}
  void StoreBack(){if(storeReady&&storeCore!=null&&GetBool(storeCore,"CanGoBack"))CallMember(storeCore,"GoBack");}
  void StoreReload(){if(storeReady&&storeCore!=null)CallMember(storeCore,"Reload");else EnableStore();}
  void StoreTool(Graphics g,RectangleF r,string label,Action action,bool primary=false){
   DrawButton(g,label,r.X,r.Y,r.Width,r.Height,action,primary);
  }
  void PaintStore(Graphics g,float width,float height){
   // The browser is a native child control below the toolbar, never covered
   // by painted navigation or a second footer. The full-width view persists
   // even in a resized or non-EDGE window.
   Fill(g,bg,0,0,width,StoreViewport.ToolbarHeight);
   Line(g,border,0,StoreViewport.ToolbarHeight-0.5f,width,StoreViewport.ToolbarHeight-0.5f);
   StoreTool(g,StoreViewport.ReturnButton,"‹ Return to Library",ToggleLibraryStore,true);
   RectangleF[] tools=StoreViewport.Tools;
   StoreTool(g,tools[0],"‹ Back",StoreBack);
   StoreTool(g,tools[1],"Home",()=>StoreNavigate(SteamStoreNavigation.Home));
   StoreTool(g,tools[2],"Search",StoreSearch);
   StoreTool(g,tools[3],"Reload",StoreReload);
   StoreTool(g,tools[4],"Open browser",StoreExternal);
   TextAt(g,padVisible?(padBrowser?"D-pad browse · A select · LT/RT scroll · X back · B app":"A select · LB/RB tabs · Y browse · B Library"):(storeNotice!=""?storeNotice:"Account and checkout: Open browser"),642,3,Math.Max(1,width-650),26,12,muted);
   if(storeReady)return;
   // Loading / error view occupies exactly the same viewport as the browser.
   // Return to Library is always usable, including while WebView2 initializes.
   float contentTop=StoreViewport.ToolbarHeight,contentHeight=Math.Max(1,height-contentTop);
   Fill(g,Mix(bg,panel,0.25f),0,contentTop,width,contentHeight);
   float centerY=contentTop+contentHeight/2f;
   TextAt(g,storeBusy?"Opening Steam Store…":storeFailure!=""?"Steam Store could not open":"Steam Store",16,centerY-64,width-32,40,24,white,true,true);
   TextAt(g,storeFailure!=""?storeFailure:"Browse the official Steam Store.",24,centerY-20,width-48,44,14,muted,false,true,true);
   if(!storeBusy){DrawButton(g,"Retry",width/2-216,centerY+36,210,35,EnableStore,true);DrawButton(g,"Open in browser",width/2+6,centerY+36,210,35,StoreExternal);}
  }

  static readonly string[] DashboardTabs=DashboardDock.Tabs;
  readonly System.Windows.Forms.Timer padTimer=new System.Windows.Forms.Timer();
  readonly WindowsPad windowsPad=new WindowsPad();
  readonly PadRepeater padRepeat=new PadRepeater();
  readonly Stopwatch padClock=Stopwatch.StartNew();
  bool padConnected=false,padVisible=false,padOwnsFocus=false,padBrowser=false,padBrowserBusy=false;
  RectangleF? padFocus=null;string padFocusKey=null;
  void RememberPadTarget(Hit target){padFocus=target==null?(RectangleF?)null:target.Rect;padFocusKey=target==null?null:target.Key;}
  object padBrowserCore=null;
  [DllImport("user32.dll",EntryPoint="GetForegroundWindow")]static extern IntPtr PadForegroundWindow();
  bool PadWindowActive(){return IsHandleCreated&&PadForegroundWindow()==Handle&&Enabled&&WindowState!=FormWindowState.Minimized;}
  void PadReset(bool hide){
   padRepeat.Reset();if(hide){padFocus=null;padFocusKey=null;padVisible=false;ExitPadBrowser();Invalidate();}
  }
  void TogglePad(){settings.ControllerEnabled=!settings.ControllerEnabled;PadReset(true);Save();Invalidate();}
  Hit PadTarget(){
   if(!String.IsNullOrEmpty(padFocusKey)){Hit keyed=hits.LastOrDefault(h=>h.Key==padFocusKey);if(keyed!=null)return keyed;if(AchievementListActive&&achievementListScroll.Moving&&AchievementListIndex(padFocusKey)>=0)return null;padFocusKey=null;}
   if(padFocus.HasValue){
    Hit exact=hits.LastOrDefault(h=>h.Rect==padFocus.Value);if(exact!=null)return exact;
   }
   Hit first=StoreActive?hits.FirstOrDefault():hits.FirstOrDefault(h=>NavDock.Body.Contains(h.Rect));
   return first??hits.FirstOrDefault();
  }
  void PaintPadFocus(Graphics g){
   if(!padVisible||!settings.ControllerEnabled||padBrowser)return;Hit target=PadTarget();if(target==null)return;
   RememberPadTarget(target);RectangleF r=target.Rect;r.Inflate(1.5f,1.5f);
   GraphicsState saved=g.Save();
   try{
    if(AchievementListActive&&AchievementListIndex(target.Key)>=0)g.SetClip(NavDock.Map(AchievementScrollLayout.RowsArea(AchievementListViewport)),CombineMode.Intersect);
    using(GraphicsPath path=Round(r.X,r.Y,r.Width,r.Height,6)){
     using(Pen shadow=new Pen(Color.FromArgb(225,5,8,12),4.2f))g.DrawPath(shadow,path);
     using(Pen rim=new Pen(Color.FromArgb(250,white),2.1f))g.DrawPath(rim,path);
    }
   }finally{g.Restore(saved);}
  }
  void PadAdvance(PadCommand command){
   int index=Array.IndexOf(DashboardTabs,tab);
   int offset=command==PadCommand.PreviousTab?-1:1;
   SetTab(DashboardTabs[Wrapped(Math.Max(0,index)+offset,DashboardTabs.Length)]);
  }
  void PadActivate(Hit h){
   if(h==null)return;
   try{h.Action();}catch(Exception ex){status=ex.GetBaseException().Message;MessageBox.Show(this,status,"AeroGuide");}
   Invalidate();
  }
  void PadBack(){
   if(padBrowser){ExitPadBrowser();Invalidate();return;}
   if(StoreActive){ToggleLibraryStore();padFocus=null;padFocusKey=null;return;}
   if(guideExpanded&&tab=="Overview"){ToggleGuideSize();padFocus=null;padFocusKey=null;return;}
   if(tab!="Overview")SetTab("Overview");
  }
  object ActivePadBrowser(){
   if(StoreActive&&storeReady&&storeCore!=null)return storeCore;
   if(tab=="Overview"&&guideReady&&guideCore!=null)return guideCore;
   return null;
  }
  // Browser commands use a small first-party DOM navigation routine, scoped to
  // the already-open guide or Store. Never inject keyboard/mouse events globally.
  static bool PadBrowserAllowed(string url){
   Uri uri;if(!Uri.TryCreate(url,UriKind.Absolute,out uri)||uri.Scheme!="https"||!uri.IsDefaultPort||!String.IsNullOrEmpty(uri.UserInfo))return false;
   string host=uri.IdnHost.ToLowerInvariant();
   return host=="store.steampowered.com"&&SteamStoreNavigation.Allowed(url)||host=="youtube.com"||host.EndsWith(".youtube.com",StringComparison.Ordinal)||host=="youtu.be";
  }
  internal const string PadWebScript=@"(function(action){
   const mark='data-aeroguide-pad-focus', styleId='aeroguide-pad-style';
   const clear=()=>{document.querySelectorAll('['+mark+']').forEach(e=>e.removeAttribute(mark));};
   if(action==='clear'){clear();const old=document.getElementById(styleId);if(old)old.remove();return;}
   let style=document.getElementById(styleId);
   if(!style){style=document.createElement('style');style.id=styleId;style.textContent='['+mark+']{outline:3px solid #fff!important;outline-offset:3px!important;box-shadow:0 0 0 5px #0b1017!important}';(document.head||document.documentElement).appendChild(style);}
   const selector='a[href],button:not([disabled]),input:not([disabled]),select:not([disabled]),textarea:not([disabled]),[role=button],[role=link],[tabindex=0]';
   const visible=e=>{const r=e.getBoundingClientRect(),s=getComputedStyle(e);return r.width>5&&r.height>5&&r.right>0&&r.bottom>0&&r.left<innerWidth&&r.top<innerHeight&&s.visibility!=='hidden'&&s.display!=='none'&&e.getAttribute('aria-disabled')!=='true';};
   const items=Array.from(document.querySelectorAll(selector)).filter(visible);
   let current=document.querySelector('['+mark+']');
   if(!current||!visible(current))current=items.includes(document.activeElement)?document.activeElement:null;
   function choose(e){if(!e)return;clear();e.setAttribute(mark,'1');try{e.focus({preventScroll:true});}catch(_){}}
   if(action==='scrollUp'||action==='scrollDown'){window.scrollBy(0,(action==='scrollUp'?-1:1)*Math.max(80,innerHeight*.55));return;}
   if(action==='select'){if(current)current.click();else choose(items[0]);return;}
   if(!current){choose(items[0]);return;}
   if(action==='start'){choose(current);return;}
   let dx=action==='right'?1:action==='left'?-1:0,dy=action==='down'?1:action==='up'?-1:0;
   const r=current.getBoundingClientRect();let best=null,score=Infinity;
   for(const e of items){if(e===current)continue;const b=e.getBoundingClientRect(),x=(b.left+b.right-r.left-r.right)/2,y=(b.top+b.bottom-r.top-r.bottom)/2,f=x*dx+y*dy,c=Math.abs(dx?y:x);
    if(f>2){const n=f+c*2.7+c*c/Math.max(12,f);if(n<score){best=e;score=n;}}}
   if(best)choose(best);else if(dy){window.scrollBy(0,dy*Math.max(80,innerHeight*.5));}
  })";
  async void PadWebAction(object core,string command,bool cleanup=false){
   if(core==null||(!cleanup&&padBrowserBusy))return;
   if(!cleanup)padBrowserBusy=true;
   try{
    string source=Convert.ToString(GetMember(core,"Source"),CultureInfo.InvariantCulture);
    if(!PadBrowserAllowed(source))return;
    string js=PadWebScript+"("+Store.Json().Serialize(command)+")";
    Task task=CallMember(core,"ExecuteScriptAsync",js) as Task;if(task!=null)await task;
   }catch{}finally{if(!cleanup)padBrowserBusy=false;}
  }
  void ExitPadBrowser(){
   object core=padBrowserCore;padBrowser=false;padBrowserCore=null;
   if(core!=null)PadWebAction(core,"clear",true);
  }
  void TogglePadBrowser(){
   if(padBrowser){ExitPadBrowser();Invalidate();return;}
   object core=ActivePadBrowser();if(core==null)return;
   try{if(!PadBrowserAllowed(Convert.ToString(GetMember(core,"Source"),CultureInfo.InvariantCulture)))return;}catch{return;}
   padBrowser=true;padBrowserCore=core;PadWebAction(core,"start");Invalidate();
  }
  void PadBrowserCommand(PadCommand command){
   if(command==PadCommand.PreviousTab||command==PadCommand.NextTab){ExitPadBrowser();PadAdvance(command);return;}
   if(command==PadCommand.Browser||command==PadCommand.Back){ExitPadBrowser();Invalidate();return;}
   if(command==PadCommand.WebBack){if(StoreActive)StoreBack();else GuideBack();return;}
   string action=command==PadCommand.Up?"up":command==PadCommand.Down?"down":command==PadCommand.Left?"left":command==PadCommand.Right?"right":command==PadCommand.Select?"select":command==PadCommand.PreviousCase?"scrollUp":command==PadCommand.NextCase?"scrollDown":null;
   if(action!=null)PadWebAction(padBrowserCore,action);
  }
  void PollPad(object sender,EventArgs args){
   try{PollPadCore();}catch(Exception ex){status="Controller navigation: "+ex.GetBaseException().Message;PadReset(true);}
  }
  void PollPadCore(){
   bool canInput=PadNavigation.OwnsInput(settings.ControllerEnabled,PadWindowActive(),!Enabled,widgetHandoff||closing||installingUpdate||storeFadeTimer.Enabled||wheelDragging||achievementListGesture.Active);
   if(!canInput){if(padOwnsFocus||padVisible){padOwnsFocus=false;PadReset(true);}else padRepeat.Reset();return;}
   if(!padOwnsFocus){padOwnsFocus=true;padRepeat.Reset();}
   PadNavigation.Gamepad pad;bool changed;
   bool connected=windowsPad.Read(padClock.ElapsedMilliseconds,out pad,out changed);
   if(connected!=padConnected){padConnected=connected;Invalidate();}
   if(!connected){if(padVisible)PadReset(true);else padRepeat.Reset();return;}
   if(changed)padRepeat.Reset();
   if(padBrowser&&ActivePadBrowser()!=padBrowserCore){ExitPadBrowser();Invalidate();}
   PadCommand command=padRepeat.Update(PadNavigation.Command(pad),padClock.ElapsedMilliseconds);
   if(command==PadCommand.None)return;
   if(StartupOverlay){AdvanceStartup();return;}
   bool first=!padVisible;padVisible=true;Hit target=PadTarget();if(target!=null)RememberPadTarget(target);
   if(padBrowser){PadBrowserCommand(command);return;}
   if(command==PadCommand.Browser){TogglePadBrowser();Invalidate();return;}
   if(command==PadCommand.Back){PadBack();Invalidate();return;}
   if(command==PadCommand.PreviousTab||command==PadCommand.NextTab){PadAdvance(command);return;}
   if(command==PadCommand.WebBack){if(StoreActive)StoreBack();else if(tab=="Overview")GuideBack();return;}
   if(command==PadCommand.PreviousCase||command==PadCommand.NextCase){
    if(WheelShown&&wheelGames.Count>0){padFocusKey=null;padFocus=NavDock.Map(WheelTouchArea);MoveWheel(command==PadCommand.PreviousCase?-1:1);Invalidate();}
    else if(ActivePadBrowser()!=null){TogglePadBrowser();if(padBrowser)PadBrowserCommand(command);}
    return;
   }
   if(TryAchievementListPad(command,target))return;
   if(command==PadCommand.Select){if(!first)PadActivate(target);else Invalidate();return;}
   if(target!=null){RectangleF? next=PadNavigation.Direction(hits.Select(h=>h.Rect).Distinct().ToList(),target.Rect,command);if(next.HasValue){padFocus=next;Hit found=hits.LastOrDefault(h=>h.Rect==next.Value);padFocusKey=found==null?null:found.Key;}}
   Invalidate();
  }

  Color bg=ColorTranslator.FromHtml(ThemePalette.DefaultHex),panel=ColorTranslator.FromHtml("#131D29"),border=ColorTranslator.FromHtml("#263747");
  Color muted{get{return PanelAppearance.Muted(settings.PanelTransparency);}} readonly Color white=ColorTranslator.FromHtml("#F1F7FA"),gold=ColorTranslator.FromHtml("#F2C172"),green=ColorTranslator.FromHtml("#74E2A5");
  Color cyan=ColorTranslator.FromHtml("#64E4EB");
  readonly AnimationTrack themeTimer=new AnimationTrack();
  readonly Stopwatch themeClock=new Stopwatch();
  double themePhase=0;
  bool AnimatedStyle{get{return MotionTheme.Active(settings.AnimatedTheme);}}
  Color SceneAccent{get{return AnimatedStyle?MotionTheme.Accent(settings.AnimatedTheme,0):cyan;}}
  Color PanelSurface{get{return Mix(panel,cyan,AnimatedStyle ? .105f : .035f);}}
  void RefreshThemeAccent(){
   Artwork a=CurrentArt;
   cyan=AnimatedStyle?MotionTheme.Accent(settings.AnimatedTheme,themePhase):VividColor.Accent(a==null?SteamArtwork.Fallback(settings.Selected??""):a.Accent,settings.VividLevel);
  }
  void ConfigureThemeAnimation(){
   themeClock.Reset();themePhase=0;RefreshThemeAccent();
   if(AnimatedStyle&&settings.ThemeMotionEnabled&&!closing){themeClock.Start();themeTimer.Start();WakeAnimation();}
   else themeTimer.Stop();
  }
  void ThemeTick(object sender,EventArgs e){
   // Native browser content is not repainted/tinted. Pause costly full-canvas
   // invalidation while hidden, switching to the Store, or showing startup.
   if(closing||startupReveal||!AnimatedStyle||!settings.ThemeMotionEnabled||!Visible||WindowState==FormWindowState.Minimized||widgetHandoff||StoreActive||StartupOverlay||storeFadeTimer.Enabled||ModalOpen()){themeClock.Stop();return;}
   if(!themeClock.IsRunning)themeClock.Start();
   themePhase=MotionTheme.Phase(themeClock.Elapsed.TotalSeconds);RefreshThemeAccent();
   Invalidate(false);
  }
  void PaintThemeDivider(Graphics g,float y){
   if(AnimatedStyle)MotionTheme.PaintRail(g,new RectangleF(16,y-.7f,1248,1.4f),settings.AnimatedTheme,themePhase);
   else Line(g,border,16,y,1264,y);
  }
  readonly AnimationTrack celebrationTimer=new AnimationTrack();
  readonly Stopwatch celebrationClock=new Stopwatch();
  UpdateCelebration confetti;StartupSequence startup;bool startupReveal;
  const double StartupRevealSeconds=.22;
  bool StartupOverlay{get{return startup!=null&&startup.Phase!=StartupPhase.None;}}
  void BeginStartup(){
   if(!StartupOverlay)return;
   confetti=startup.Phase==StartupPhase.Confetti?new UpdateCelebration(Environment.TickCount):null;
   celebrationClock.Restart();celebrationTimer.Start();WakeAnimation();GuideLayout();StoreLayout();Invalidate();
  }
  void AdvanceStartup(){
   if(!StartupOverlay)return;
   startup.Advance();celebrationTimer.Stop();celebrationClock.Reset();confetti=null;
   if(StartupOverlay)BeginStartup();else{startupReveal=true;celebrationClock.Restart();celebrationTimer.Start();WakeAnimation();GuideLayout();StoreLayout();Invalidate();}
  }
  void CelebrationTick(object sender,EventArgs args){
   if(startupReveal){
    if(celebrationClock.Elapsed.TotalSeconds>=StartupRevealSeconds){startupReveal=false;celebrationTimer.Stop();celebrationClock.Reset();GuideLayout();StoreLayout();}
    Invalidate();return;
   }
   if(!StartupOverlay){celebrationTimer.Stop();return;}
   if(celebrationClock.Elapsed.TotalSeconds>=startup.Duration)AdvanceStartup();else Invalidate();
  }
  void PaintStartupOverlay(Graphics g){
   double elapsed=celebrationClock.Elapsed.TotalSeconds;
   if(startup.Phase==StartupPhase.Logo)MulligansLogo.Paint(g,elapsed);
   else PaintCelebration(g);
   float visibility=MotionTiming.Envelope(elapsed,startup.Duration,.22,.24);
   if(visibility<1)Fill(g,MotionTiming.Opacity(bg,1-visibility),0,0,1280,360);
  }
  void PaintCelebration(Graphics g){
   PaintBackground(g,new RectangleF(0,0,1280,360));
   Fill(g,Color.FromArgb(172,bg),0,0,1280,360);
   if(confetti!=null)confetti.Paint(g,celebrationClock.Elapsed.TotalSeconds);
   RectangleF box=new RectangleF(390,107,500,146);
   Rect(g,Color.FromArgb(246,panel),box.X,box.Y,box.Width,box.Height,12);
   HairlineOutline(g,cyan,box,12);
   Rect(g,Mix(panel,green,0.24f),614,118,52,43,10);
   TextAt(g,"✓",614,118,52,43,27,green,true,true);
   TextAt(g,startup.Updated?"Update complete":"AeroGuide is ready",401,168,478,31,25,white,true,true);
   TextAt(g,"AeroGuide v"+ReleaseUpdater.Current+"  ·  "+(startup.Updated?"Ready to play":"Welcome"),401,200,478,25,15,cyan,true,true);
   TextAt(g,"Tap, click or press a button to continue",401,231,478,16,10,muted,false,true);
  }
  DashboardDock cachedDock;
  DashboardDock NavDock{get{
   bool left=DashboardDock.Normalize(settings.NavigationPosition)==DashboardDock.Left;
   if(cachedDock==null||cachedDock.IsLeft!=left||cachedDock.Hidden!=settings.NavigationHidden)cachedDock=new DashboardDock(settings.NavigationPosition,settings.NavigationHidden);
   return cachedDock;
  }}
  bool bodyPainting=false;string hoveredNavigation="";
  readonly Settings settings=Store.Load();readonly List<Hit> hits=new List<Hit>();readonly System.Windows.Forms.Timer tick=new System.Windows.Forms.Timer();
  readonly Dictionary<string,List<Achievement>> achievements=new Dictionary<string,List<Achievement>>();
  readonly AchievementUnlockTracker achievementUnlocks=new AchievementUnlockTracker();
  readonly Dictionary<string,List<Achievement>> cloudAchievements=new Dictionary<string,List<Achievement>>();
  readonly Dictionary<string,List<Achievement>> localAchievements=new Dictionary<string,List<Achievement>>();
  readonly System.Windows.Forms.Timer localAchievementTimer=new System.Windows.Forms.Timer();
  LocalSteamAchievementReader localAchievementReader;
  void ResetLocalAchievements(){
   localAchievementReader=null;cloudAchievements.Clear();localAchievements.Clear();
  }
  List<Achievement> MergeAchievementView(string id){
   List<Achievement> cloud,local;cloudAchievements.TryGetValue(id,out cloud);localAchievements.TryGetValue(id,out local);
   var merged=AchievementSources.Merge(cloud,local);achievements[id]=merged;return merged;
  }
  void PresentNewAchievements(string id,List<Achievement> earned,List<Achievement> merged){
   if(earned.Count==0)return;
   var names=new HashSet<string>(earned.Select(x=>x.ApiName),StringComparer.OrdinalIgnoreCase);
   CelebrateAchievements(id,merged.Where(x=>x.Done&&names.Contains(x.ApiName)).ToList());
  }
  void LocalAchievementTick(object sender,EventArgs e){
   if(closing||key==""||!SteamId(settings.Selected)||String.IsNullOrEmpty(scan.Root)){localAchievementReader=null;return;}
   string id=settings.Selected,sid=settings.SteamID,root=scan.Root;int generation=accountGeneration;
   if(localAchievementReader==null||!localAchievementReader.Matches(root,sid,id)){
    localAchievementReader=LocalSteamAchievementReader.Create(root,sid,id,AchievementSources.UnixSeconds(DateTime.UtcNow));
   }
   LocalSteamAchievementReader reader=localAchievementReader;if(reader==null||reader.Busy)return;
   reader.Busy=true;
   ThreadPool.QueueUserWorkItem(_=>{
    List<Achievement> result=null;
    try{result=reader.Poll(Steam.ActiveAccountId());}catch{}
    if(closing)return;
    try{BeginInvoke((Action)(()=>{
     reader.Busy=false;
     if(closing||reader!=localAchievementReader||generation!=accountGeneration||settings.Selected!=id||result==null)return;
     bool first=!reader.Delivered;reader.Delivered=true;
     List<Achievement> previous;localAchievements.TryGetValue(id,out previous);
     // The current catalog is authoritative for names. Retain positive
     // unlocks within the session even if a temporary cache rewrite omits bits.
     if(previous!=null){
      var currentNames=new HashSet<string>(result.Select(x=>x.ApiName),StringComparer.OrdinalIgnoreCase);
      localAchievements[id]=AchievementSources.Merge(result,previous.Where(x=>x.Done&&currentNames.Contains(x.ApiName)));
     }else localAchievements[id]=result;
     List<Achievement> merged=MergeAchievementView(id);
     List<Achievement> earned=achievementUnlocks.ObserveLocal(id,result,first,reader.Started,AchievementSources.UnixSeconds(DateTime.UtcNow));
     achievementStatus[id]="Local Steam cache • "+merged.Count(x=>!x.Done)+" remaining";
     if(earned.Count>0)status="Steam achievement unlocked";
     PresentNewAchievements(id,earned,merged);InvalidateAchievementPanel();
    }));}catch{}
   });
  }

  readonly AchievementCelebration achievementCelebration=new AchievementCelebration();
  readonly AchievementAccordion achievementAccordion=new AchievementAccordion();
  readonly AchievementScrollMotion achievementListScroll=new AchievementScrollMotion();
  readonly AchievementScrollGesture achievementListGesture=new AchievementScrollGesture();
  List<Achievement> achievementListEntries=new List<Achievement>();
  List<AchievementDropdownLayout.Entry> achievementListPositions=new List<AchievementDropdownLayout.Entry>();
  RectangleF? achievementListHitClip=null;
  float achievementListContent=0;
  double achievementListLastFrame=0;
  string achievementListReveal="";
  bool AchievementListActive{get{return settings.AchievementListView&&AchievementPanelVisible&&!startupReveal&&!storeFadeTimer.Enabled&&WindowState!=FormWindowState.Minimized;}}
  RectangleF AchievementListViewport{get{return AchievementScrollLayout.Viewport(tab=="Overview");}}
  void ResetAchievementScroll(){
   bool captured=achievementListGesture.Active;achievementListGesture.Cancel();if(captured)Capture=false;
   achievementListScroll.Reset();achievementListEntries.Clear();achievementListPositions.Clear();achievementListContent=0;achievementListReveal="";achievementListLastFrame=AchievementNow;
   if(!String.IsNullOrEmpty(padFocusKey)&&padFocusKey.StartsWith("ach:",StringComparison.Ordinal)){padFocus=null;padFocusKey=null;}
  }
  void EmptyAchievementList(){achievementListEntries.Clear();achievementListPositions.Clear();achievementListContent=0;achievementListScroll.Bounds(0);achievementListReveal="";}
  void ToggleAchievementList(){
   settings.AchievementListView=!settings.AchievementListView;achPage=overviewAchPage=0;
   ResetAchievementDropdown();ResetAchievementScroll();Save();InvalidateAchievementPanel();
  }
  void AdvanceAchievementScroll(){
   double now=AchievementNow,elapsed=MotionTiming.Delta(now-achievementListLastFrame);achievementListLastFrame=now;
   if(AchievementListActive&&!achievementListGesture.Active&&achievementListScroll.Advance(elapsed))InvalidateAchievementPanel();
  }
  void ScrollAchievementList(double amount){
   if(!AchievementListActive||achievementListEntries.Count==0||achievementListGesture.Active)return;
   achievementListReveal="";achievementListScroll.By(amount);WakeAnimation();InvalidateAchievementPanel();
  }
  void JumpAchievementList(bool end){
   achievementListReveal="";achievementListScroll.To(end?achievementListScroll.Maximum:0);WakeAnimation();InvalidateAchievementPanel();
  }
  RectangleF AchievementListThumb(){
   RectangleF viewport=AchievementListViewport;
   return AchievementScrollLayout.Thumb(AchievementScrollLayout.Rail(viewport),achievementListContent,viewport.Height,achievementListScroll.Position);
  }
  void BeginAchievementList(PointF p){
   achievementListReveal="";achievementListScroll.Jump(achievementListScroll.Position);
   double now=AchievementNow;RectangleF rail=AchievementScrollLayout.Rail(AchievementListViewport);bool thumb=rail.Contains(p);
   RectangleF handle=AchievementListThumb();float grab=0;
   if(thumb){
    grab=handle.Contains(p)?p.Y-handle.Top:handle.Height/2;
    achievementListScroll.Jump(AchievementScrollLayout.ThumbPosition(rail,handle.Height,achievementListScroll.Maximum,p.Y-grab));
   }
   Hit hit=thumb?null:hits.LastOrDefault(h=>h.Rect.Contains(NavDock.Map(p))&&!String.IsNullOrEmpty(h.Key));
   achievementListGesture.Begin(p,now,achievementListScroll.Position,thumb,grab,hit==null?null:hit.Key);
   Capture=true;InvalidateAchievementPanel();
  }
  void MoveAchievementList(PointF p){
   if(!achievementListGesture.Active)return;
   achievementListGesture.Move(p,AchievementNow);
   if(achievementListGesture.Thumb){
    RectangleF rail=AchievementScrollLayout.Rail(AchievementListViewport),thumb=AchievementListThumb();
    achievementListScroll.Jump(AchievementScrollLayout.ThumbPosition(rail,thumb.Height,achievementListScroll.Maximum,p.Y-achievementListGesture.ThumbGrab));
   }else if(achievementListGesture.Moved)achievementListScroll.Jump(achievementListGesture.StartOffset+achievementListGesture.Down.Y-p.Y);
   InvalidateAchievementPanel();
  }
  void EndAchievementList(PointF p){
   if(!achievementListGesture.Active)return;
   if(!p.Equals(achievementListGesture.Last)&&AchievementScrollLayout.Dragged(achievementListGesture.Down,p))MoveAchievementList(p);
   bool tap=achievementListGesture.Tap(p);string key=achievementListGesture.Key;double speed=achievementListGesture.ReleaseSpeed(AchievementNow);
   achievementListGesture.Cancel();Capture=false;
   if(tap&&!String.IsNullOrEmpty(key)){
    Hit hit=hits.LastOrDefault(h=>h.Key==key&&h.Rect.Contains(NavDock.Map(p)));
    if(hit!=null){try{hit.Action();}catch(Exception ex){status=ex.Message;MessageBox.Show(this,ex.Message,"AeroGuide");}}
   }else if(Math.Abs(speed)>1){achievementListScroll.Fling(speed);WakeAnimation();}
   InvalidateAchievementPanel();
  }
  int AchievementListIndex(string key){
   if(String.IsNullOrEmpty(key))return -1;
   return achievementListEntries.FindIndex(a=>AchievementFocus(a,"detail")==key||AchievementFocus(a,"pin")==key||AchievementFocus(a,"prev")==key||AchievementFocus(a,"next")==key);
  }
  bool TryAchievementListPad(PadCommand command,Hit target){
   if(!AchievementListActive||command!=PadCommand.Up&&command!=PadCommand.Down)return false;
   string key=target==null?padFocusKey:target.Key;
   int index=AchievementListIndex(key);if(index<0)return false;
   // Leave dropdown pager navigation to the usual spatial controller controls.
   if(key==AchievementFocus(achievementListEntries[index],"prev")||key==AchievementFocus(achievementListEntries[index],"next"))return false;
   int next=index+(command==PadCommand.Down?1:-1);
   if(next<0||next>=achievementListEntries.Count||next>=achievementListPositions.Count)return false;
   string part=key==AchievementFocus(achievementListEntries[index],"pin")?"pin":"detail";
   padFocusKey=AchievementFocus(achievementListEntries[next],part);padFocus=null;achievementListReveal="";
   RectangleF row=achievementListPositions[next].Row;
   achievementListScroll.Reveal(row.Top,row.Bottom,AchievementListViewport.Height);
   WakeAnimation();InvalidateAchievementPanel();return true;
  }
  void PaintAchievementScrolling(Graphics g,IList<Achievement> entries,IList<string> pins,bool compact){
   RectangleF viewport=AchievementListViewport,clip=AchievementScrollLayout.RowsArea(viewport);
   double now=AchievementNow;achievementListEntries=entries.ToList();
   achievementListPositions=AchievementScrollLayout.Rows(viewport,entries.Select(a=>achievementAccordion.Progress(a.ApiName,now)).ToList(),compact,out achievementListContent);
   achievementListScroll.Bounds(Math.Max(0,achievementListContent-viewport.Height));
   if(!String.IsNullOrEmpty(achievementListReveal)&&!achievementListGesture.Active){
    int index=achievementListEntries.FindIndex(a=>String.Equals(a.ApiName,achievementListReveal,StringComparison.OrdinalIgnoreCase));
    if(index>=0){var item=achievementListPositions[index];achievementListScroll.Reveal(item.Row.Top,item.Detail.Bottom,viewport.Height);}
    if(index<0||!achievementAccordion.Running)achievementListReveal="";
   }
   if(achievementListScroll.Moving)WakeAnimation();
   GraphicsState saved=g.Save();RectangleF? previousClip=achievementListHitClip;
   try{
    g.SetClip(clip,CombineMode.Intersect);achievementListHitClip=clip;
    for(int i=0;i<entries.Count;i++){
     var position=AchievementScrollLayout.OnScreen(achievementListPositions[i],viewport,achievementListScroll.Position);
     if(position.Row.Top>=clip.Bottom)break;
     if(!AchievementScrollLayout.Visible(position,clip))continue;
     Achievement a=entries[i];
     PaintAchievementRow(g,a,position.Row,AchievementPinStore.Contains(pins,a.ApiName),position.Progress);
     PaintAchievementDetail(g,a,position,compact);
    }
   }finally{achievementListHitClip=previousClip;g.Restore(saved);}
   RectangleF rail=AchievementScrollLayout.Rail(viewport),thumb=AchievementListThumb();
   Rect(g,Mix(bg,panel,.45f),rail.X+8,rail.Y,8,rail.Height,4);
   Rect(g,achievementListGesture.Thumb&&achievementListGesture.Active?cyan:Mix(muted,cyan,.4f),thumb.X+8,thumb.Y,8,thumb.Height,4);
  }
  string AchievementScrollRange(){
   if(achievementListEntries.Count==0)return "0";
   double start=achievementListScroll.Position,end=start+AchievementListViewport.Height;int first=-1,last=-1;
   for(int i=0;i<achievementListPositions.Count;i++){
    var row=achievementListPositions[i].Row;if(achievementListPositions[i].Detail.Bottom<=start)continue;if(row.Top>=end)break;
    if(first<0)first=i;last=i;
   }
   return first<0?achievementListEntries.Count+" achievements":(first+1)+"–"+(last+1)+" / "+achievementListEntries.Count;
  }

  readonly Dictionary<string,int> achievementDetailPage=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
  readonly Dictionary<string,List<string>> achievementTextCache=new Dictionary<string,List<string>>();
  void ResetAchievementDropdown(){achievementAccordion.Reset();achievementDetailPage.Clear();achievementTextCache.Clear();achievementListReveal="";}
  readonly Stopwatch achievementClock=Stopwatch.StartNew();
  readonly AnimationTrack achievementTimer=new AnimationTrack();
  double AchievementNow{get{return achievementClock.Elapsed.TotalSeconds;}}
  bool AchievementPanelVisible{get{return !closing&&!StartupOverlay&&!widgetHandoff&&Visible&&(tab=="Overview"||tab=="Achievements");}}
  RectangleF AchievementPanelArea{get{return tab=="Overview"?CompactPanelLayout.Frame(16,64,392,250):CompactPanelLayout.Frame(16,64,1248,250);}}
  void InvalidateAchievementPanel(){
   if(!AchievementPanelVisible||scale<=0||WindowState==FormWindowState.Minimized)return;RectangleF a=NavDock.Map(AchievementPanelArea);
   Invalidate(new Rectangle((int)(ox+a.X*scale),(int)(oy+a.Y*scale),Math.Max(1,(int)(a.Width*scale)+3),Math.Max(1,(int)(a.Height*scale)+3)));
  }
  void AchievementAnimationTick(object sender,EventArgs e){
   bool wasShowing=achievementCelebration.Showing;
   if(!achievementCelebration.Advance(settings.Selected,AchievementPanelVisible,AchievementNow))achievementTimer.Stop();
   if(wasShowing||achievementCelebration.Showing)InvalidateAchievementPanel();
  }
  void ClearAchievementCelebration(){achievementCelebration.Clear();achievementTimer.Stop();InvalidateAchievementPanel();}
  void CelebrateAchievements(string id,List<Achievement> earned){
   if(settings.Selected!=id||earned.Count==0)return;
   achievementCelebration.Begin(id,earned,AchievementNow);
   achievementTimer.Start();WakeAnimation();AchievementAnimationTick(this,EventArgs.Empty);
  }
  void PaintAchievementCelebration(Graphics g){
   if(!achievementCelebration.Showing||achievementCelebration.GameId!=settings.Selected)return;
   double elapsed=achievementCelebration.Elapsed(AchievementNow);
   if(elapsed>=AchievementCelebration.Duration)return;
   List<Achievement> earned=achievementCelebration.Earned;
   Achievement first=earned[0];string name=AchievementTitle(first);
   if(earned.Count>1)name+="  + "+(earned.Count-1)+" more";
   AchievementCelebrationArt.Paint(g,AchievementPanelArea,GetAchievementIcon(first),name,earned.Count,cyan,elapsed);
  }
  readonly Dictionary<string,string> achievementStatus=new Dictionary<string,string>();
  readonly Dictionary<string,DateTime> attempts=new Dictionary<string,DateTime>();
  readonly Dictionary<string,Artwork> artCache=new Dictionary<string,Artwork>();
  readonly HashSet<string> artLoading=new HashSet<string>();
  readonly Dictionary<string,DateTime> artRetry=new Dictionary<string,DateTime>();
  readonly Dictionary<string,Dictionary<string,Achievement>> schemas=new Dictionary<string,Dictionary<string,Achievement>>();
  string filter="All",artFor="";int accountGeneration=0,overviewAchPage=0;
  Artwork CurrentArt{get{Artwork a;return artCache.TryGetValue(settings.Selected??"",out a)?a:null;}}
  Bitmap panorama=null;Artwork panoramaArt=null;string panoramaId=null;Color panoramaAccent=Color.Empty,panoramaBackground=Color.Empty;int panoramaVivid=-1;
  readonly Dictionary<string,Bitmap> pocketRasters=new Dictionary<string,Bitmap>();
  readonly Dictionary<string,Bitmap> pocketSources=new Dictionary<string,Bitmap>();
  void ClearPocketRasters(){foreach(Bitmap b in pocketRasters.Values)b.Dispose();pocketRasters.Clear();pocketSources.Clear();}
  Bitmap SceneImage{get{Artwork a=CurrentArt;return a==null?null:ArtworkScene.SceneImage(a.Hero,a.Cover);}}
  void EnsurePanorama(){
   string id=settings.Selected??"";Artwork a=CurrentArt;Color sceneAccent=SceneAccent;
   if(panorama!=null&&panoramaId==id&&Object.ReferenceEquals(panoramaArt,a)&&panoramaAccent==sceneAccent&&panoramaBackground==bg&&panoramaVivid==settings.VividLevel)return;
   Bitmap next=null;
   try{next=ArtworkScene.Render(a==null?null:a.Hero,a==null?null:a.Cover,bg,sceneAccent,AnimatedStyle?settings.AnimatedTheme==MotionTheme.NeonViolet:settings.ThemeColor!=ThemePalette.DefaultHex,settings.VividLevel);}catch{}
   if(panorama!=null)panorama.Dispose();ClearPocketRasters();
   panorama=next;panoramaArt=a;panoramaId=id;panoramaAccent=sceneAccent;panoramaBackground=bg;panoramaVivid=settings.VividLevel;
  }
  Bitmap ambientRaster;string ambientMode="";double ambientPhase=-1;
  void PaintThemeAmbient(Graphics g,RectangleF area){
   if(!AnimatedStyle)return;
   if(ambientRaster==null)ambientRaster=new Bitmap(640,180,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
   if(ambientMode!=settings.AnimatedTheme||ambientPhase!=themePhase){
    using(Graphics buffer=Graphics.FromImage(ambientRaster)){
     buffer.Clear(Color.Transparent);
     MotionTheme.PaintAmbient(buffer,new RectangleF(0,0,640,180),settings.AnimatedTheme,themePhase);
    }
    ambientMode=settings.AnimatedTheme;ambientPhase=themePhase;
   }
   GraphicsState saved=g.Save();try{
    g.InterpolationMode=InterpolationMode.Bilinear;g.DrawImage(ambientRaster,area,new RectangleF(0,0,640,180),GraphicsUnit.Pixel);
   }finally{g.Restore(saved);}
  }
  void PaintBackground(Graphics g,RectangleF area){
   EnsurePanorama();
   if(panorama!=null)g.DrawImage(panorama,area,ArtworkScene.PixelSource(area),GraphicsUnit.Pixel);
   else {using(var fade=new LinearGradientBrush(new RectangleF(0,0,1280,360),Mix(bg,SceneAccent,0.14f),bg,0f))g.FillRectangle(fade,area);}
   if(AnimatedStyle)PaintThemeAmbient(g,new RectangleF(0,0,1280,360));
  }
  // Real game art for empty content pockets and the shelf. Every pocket is clipped
  // to its own rounded outline; controls and native WebView2 remain separate.
  void ArtworkPocket(Graphics g,Bitmap image,float x,float y,float w,float h,float dim,bool fade=true){
   if(image==null||w<12||h<12)return;
   RectangleF area=new RectangleF(x,y,w,h);
   // Cache only lightweight, bounded crops of the current artwork. In particular
   // the wheel shimmer does not resample the full-size Steam asset.
   int pw=Math.Max(1,(int)Math.Round(w*2*(bodyPainting?NavDock.ScaleX:1))),ph=Math.Max(1,(int)Math.Round(h*2*(bodyPainting?NavDock.ScaleY:1)));
   string id=pw+"x"+ph+":"+dim.ToString("F2",CultureInfo.InvariantCulture)+":"+fade+":"+settings.VividLevel;Bitmap raster;
   Bitmap source;
   if(pocketRasters.TryGetValue(id,out raster)&&(!pocketSources.TryGetValue(id,out source)||!Object.ReferenceEquals(source,image))){raster.Dispose();pocketRasters.Remove(id);pocketSources.Remove(id);raster=null;}
   if(raster==null){
    raster=new Bitmap(pw,ph,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
    try{using(Graphics r=Graphics.FromImage(raster)){
     RectangleF local=new RectangleF(0,0,pw,ph);r.InterpolationMode=InterpolationMode.HighQualityBicubic;
     ArtworkScene.Crop(r,image,local,settings.VividLevel);
     using(var shade=new SolidBrush(Color.FromArgb((int)(Math.Max(0,Math.Min(1,dim))*255),bg)))r.FillRectangle(shade,local);
     if(fade)using(var gradient=new LinearGradientBrush(local,Color.FromArgb(4,bg),Color.FromArgb(130,bg),90f))r.FillRectangle(gradient,local);
    }}catch{raster.Dispose();return;}
    if(pocketRasters.Count>=16){string old=pocketRasters.Keys.First();pocketRasters[old].Dispose();pocketRasters.Remove(old);pocketSources.Remove(old);}
    pocketRasters[id]=raster;pocketSources[id]=image;
   }
   GraphicsState saved=g.Save();
   try{using(GraphicsPath clip=Round(x,y,w,h,6)){g.SetClip(clip,CombineMode.Intersect);g.DrawImage(raster,area);}}
   finally{g.Restore(saved);}
   Outline(g,Color.FromArgb(145,Mix(border,cyan,0.34f)),x,y,w,h,6);
  }
  Color Mix(Color a,Color b,float t){return Color.FromArgb((int)(a.R*(1-t)+b.R*t),(int)(a.G*(1-t)+b.G*t),(int)(a.B*(1-t)+b.B*t));}
  void ApplyBackgroundTheme(){
   settings.ThemeColor=ThemePalette.Normalize(settings.ThemeColor);settings.AnimatedTheme=MotionTheme.Normalize(settings.AnimatedTheme);settings.VividLevel=VividColor.Normalize(settings.VividLevel);
   if(AnimatedStyle){bg=MotionTheme.Background(settings.AnimatedTheme);panel=MotionTheme.Surface(settings.AnimatedTheme);border=MotionTheme.Border(settings.AnimatedTheme);}
   else {
    bg=ThemePalette.Fade(settings.ThemeColor);bool custom=settings.ThemeColor!=ThemePalette.DefaultHex;
    panel=custom?Mix(ColorTranslator.FromHtml("#131D29"),bg,0.45f):ColorTranslator.FromHtml("#131D29");
    border=custom?Mix(ColorTranslator.FromHtml("#263747"),bg,0.35f):ColorTranslator.FromHtml("#263747");
   }
   BackColor=bg;RefreshThemeAccent();
  }
  void ApplyThemeChange(){
   ApplyBackgroundTheme();ConfigureThemeAnimation();
   if(panorama!=null){panorama.Dispose();panorama=null;}
   ClearPocketRasters();ClearLibraryTiles();wheelFrame.Dispose();Save();Invalidate();
  }
  void ChangeBackgroundTheme(string value){
   string normalized=ThemePalette.Normalize(value);if(settings.ThemeColor==normalized&&!AnimatedStyle)return;
   settings.ThemeColor=normalized;settings.AnimatedTheme=MotionTheme.Off;ApplyThemeChange();
  }
  void ChangeMotionTheme(string mode){
   mode=MotionTheme.Normalize(mode);if(settings.AnimatedTheme==mode)return;
   settings.AnimatedTheme=mode;ApplyThemeChange();
  }
  void ToggleThemeMotion(){
   settings.ThemeMotionEnabled=!settings.ThemeMotionEnabled;
   if(settings.ThemeMotionEnabled&&AnimatedStyle){themeClock.Start();themeTimer.Start();WakeAnimation();}
   else {themeClock.Stop();themeTimer.Stop();}
   Save();Invalidate();
  }
  void PickBackgroundTheme(){
   using(ColorDialog dialog=new ColorDialog(){Color=ThemePalette.Choice(settings.ThemeColor),FullOpen=true,AnyColor=true}){
    if(dialog.ShowDialog(this)==DialogResult.OK)ChangeBackgroundTheme(ThemePalette.Hex(dialog.Color));
   }
  }
  void AdjustBackgroundTheme(int channel,int delta){ChangeBackgroundTheme(ThemePalette.Hex(ThemePalette.Adjust(ThemePalette.Choice(settings.ThemeColor),channel,delta)));}
  void ChangeVivid(int level){
   level=VividColor.Normalize(level);if(settings.VividLevel==level)return;settings.VividLevel=level;
   RefreshThemeAccent();
   if(panorama!=null){panorama.Dispose();panorama=null;}
   ClearPocketRasters();ClearLibraryTiles();wheelFrame.Dispose();Save();Invalidate();
  }
  void SetTheme(){
   string id=settings.Selected??"";if(AnimatedStyle){artFor=id;return;}
   if(id==artFor&&CurrentArt!=null)return;artFor=id;RefreshThemeAccent();
  }
  void EnsureArtwork(){
   SetTheme();EnsureArtworkId(settings.Selected??"");
   if(!NavDock.Classic&&!String.IsNullOrEmpty(running)&&running!=settings.Selected)EnsureArtworkId(running);
  }
  void EnsureArtworkId(string id){
   Artwork prior;DateTime retry;
   if(!SteamId(id)||artLoading.Contains(id)||(artCache.TryGetValue(id,out prior)&&prior.Cover!=null&&prior.Cover.Height>prior.Cover.Width*1.12&&prior.Hero!=null)||(artRetry.TryGetValue(id,out retry)&&DateTime.UtcNow<retry))return;
   // Wait until initial Steam scan has located its local asset cache.
   if(scanning&&String.IsNullOrEmpty(scan.Root))return;
   artLoading.Add(id);string root=scan.Root;
   ThreadPool.QueueUserWorkItem(_=>{Artwork a=SteamArtwork.Load(root,id);
    if(closing){a.Dispose();return;}
    try{BeginInvoke((Action)(()=>{artLoading.Remove(id);if(closing){a.Dispose();return;}
     Artwork oldArt;if(artCache.TryGetValue(id,out oldArt)){
      if(oldArt.Cover!=null&&(a.Cover==null||(oldArt.Cover.Height>oldArt.Cover.Width*1.12&&a.Cover.Height<=a.Cover.Width*1.12))){if(a.Cover!=null)a.Cover.Dispose();a.Cover=oldArt.Cover;oldArt.Cover=null;}
      if(a.Hero==null&&oldArt.Hero!=null){a.Hero=oldArt.Hero;oldArt.Hero=null;}
      if(a.Cover!=null||a.Hero!=null)a.Accent=SteamArtwork.ChooseAccent(a.Cover??a.Hero,id);oldArt.Dispose();}
     else if(artCache.Count>=10){string old=artCache.Keys.FirstOrDefault(x=>x!=settings.Selected&&x!=running);if(old!=null){artCache[old].Dispose();artCache.Remove(old);}}
     artRetry[id]=DateTime.UtcNow.AddMinutes(a.Cover==null?1:5);artCache[id]=a;if(settings.Selected==id){RefreshThemeAccent();Invalidate();}else if(running==id&&!NavDock.Classic)Invalidate();
    }));}catch{a.Dispose();}
   });
  }
  void PaintArt(Graphics g,Bitmap image,float x,float y,float w,float h,bool crop){
   if(image==null)return;float sx=bodyPainting?NavDock.ScaleX:1,sy=bodyPainting?NavDock.ScaleY:1;
   float ratio=crop?Math.Max(w*sx/image.Width,h*sy/image.Height):Math.Min(w*sx/image.Width,h*sy/image.Height);
   float dw=image.Width*ratio/sx,dh=image.Height*ratio/sy;
   GraphicsState state=g.Save();using(GraphicsPath path=Round(x,y,w,h,6)){g.SetClip(path,CombineMode.Intersect);g.InterpolationMode=InterpolationMode.HighQualityBicubic;VividColor.Draw(g,image,new RectangleF(x+(w-dw)/2,y+(h-dh)/2,dw,dh),new RectangleF(0,0,image.Width,image.Height),settings.VividLevel);}g.Restore(state);
  }
  ScanResult scan=new ScanResult(); bool scanning=false,full=true,closing=false;string tab="Overview",status="Scanning Steam...",key="",search="";string running="";
  int libPage=0,achPage=0;DateTime lastScan=DateTime.MinValue,lastTick=DateTime.Now,sessionStart=DateTime.Now,lastSave=DateTime.Now;
  LiveData live=null; string liveName="";DateTime lastLive=DateTime.MinValue;float scale=1,ox=0,oy=0;
  readonly HashSet<string> achievementSyncing=new HashSet<string>();
  bool busyAch{get{return achievementSyncing.Contains(settings.Selected??"");}}
  readonly GameLaunchState launchState=new GameLaunchState();
  readonly Stopwatch launchClock=Stopwatch.StartNew();
  readonly System.Windows.Forms.Timer launchTimer=new System.Windows.Forms.Timer();
  bool scanQueued;string pendingLaunchId="";
  readonly FullscreenRegistration fullscreenRegistration=new FullscreenRegistration();
  readonly System.Windows.Forms.Timer fullscreenGuard=new System.Windows.Forms.Timer();
  FullscreenShell.Watch fullscreenWatch;
  bool repairingFullscreen=false,fullscreenRepairQueued=false;
  double lastFullscreenRepair=Double.NegativeInfinity;
  uint taskbarCreatedMessage;
  void ClearFullscreenMark(){
   if(fullscreenRegistration.Marked!=IntPtr.Zero)FullscreenShell.Mark(fullscreenRegistration.Marked,false);
   fullscreenRegistration.Reset();lastFullscreenRepair=Double.NegativeInfinity;
  }
  void QueueFullscreenRepair(){
   if(closing||!IsHandleCreated||fullscreenRepairQueued||!full||widgetHandoff)return;
   fullscreenRepairQueued=true;
   try{BeginInvoke((Action)(()=>{fullscreenRepairQueued=false;if(!closing)RefreshFullscreen();}));}
   catch(InvalidOperationException){fullscreenRepairQueued=false;}
  }
  void StartFullscreenGuard(){
   taskbarCreatedMessage=FullscreenShell.RegisterWindowMessage("TaskbarCreated");
   try{fullscreenWatch=new FullscreenShell.Watch(QueueFullscreenRepair);}catch{}
   // The event path handles foreground/shell notifications promptly. A
   // lightweight fallback catches taskbar z-order changes without an event.
   fullscreenGuard.Interval=FullscreenShell.GuardInterval;
   fullscreenGuard.Tick+=(sender,args)=>RefreshFullscreen();fullscreenGuard.Start();
  }
  void StopFullscreenGuard(){
   fullscreenGuard.Stop();fullscreenGuard.Dispose();
   if(fullscreenWatch!=null){fullscreenWatch.Dispose();fullscreenWatch=null;}
  }
  protected override void WndProc(ref Message m){
   base.WndProc(ref m);
   if(taskbarCreatedMessage!=0&&(uint)m.Msg==taskbarCreatedMessage){
    // Explorer restarted and no longer knows this fullscreen registration.
    fullscreenRegistration.Reset();QueueFullscreenRepair();
   }else if(m.Msg==0x007E||m.Msg==0x0006)QueueFullscreenRepair(); // display/activation
  }
  void RefreshFullscreen(){
   if(repairingFullscreen||!IsHandleCreated||closing)return;
   bool minimized=WindowState==FormWindowState.Minimized;
   Screen target=full?Screen.AllScreens.FirstOrDefault(d=>d.DeviceName==settings.Display):null;
   bool wants=FullscreenWindowPolicy.WantsFullscreen(full,Visible,minimized,widgetHandoff,closing,target!=null);
   if(!wants){if(fullscreenRegistration.Marked!=IntPtr.Zero)ClearFullscreenMark();return;}
   if(installingUpdate||!Enabled||!FullscreenShell.IsWindowEnabled(Handle)||ModalOpen())return;
   repairingFullscreen=true;
   try{
    if(WindowState==FormWindowState.Maximized)WindowState=FormWindowState.Normal;
    if(Bounds!=target.Bounds)Bounds=target.Bounds;
    // Mark only for a new handle/monitor or Explorer restart; repeated
    // MarkFullscreenWindow on every activation/overlap makes Explorer
    // toggle its own taskbar z-order against an unfocused companion.
    double now=wheelClock.Elapsed.TotalSeconds;
    if(fullscreenRegistration.Due(Handle,target.Bounds,now))
     fullscreenRegistration.Record(Handle,target.Bounds,now,FullscreenShell.Mark(Handle,true));
    if(settings.Topmost&&now-lastFullscreenRepair>=.09&&FullscreenShell.TaskbarAbove(Handle,target.Bounds)){
     lastFullscreenRepair=now;FullscreenShell.TryRepair(Handle,target,true,false,true);
    }
   }finally{repairingFullscreen=false;}
  }
  protected override void OnHandleDestroyed(EventArgs e){ClearFullscreenMark();base.OnHandleDestroyed(e);}
  public Dashboard(bool installedLaunch=false,bool installedUpdate=false){
   ServicePointManager.DefaultConnectionLimit=12;settings.NavigationPosition=DashboardDock.Normalize(settings.NavigationPosition);GameLaunchState.Migrate(settings);ApplyBackgroundTheme();startup=new StartupSequence(settings.StartupLogoEnabled,installedLaunch&&settings.Celebrations,installedUpdate);
   Text="AeroGuide v"+ReleaseUpdater.Current+" | Steam companion";FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;BackColor=bg;ForeColor=white;DoubleBuffered=true;KeyPreview=true;TopMost=settings.Topmost;
   SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);
   try{if(File.Exists(Store.KeyPath))key=Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(Store.KeyPath),null,DataProtectionScope.CurrentUser));}catch{key="";}
   try{brandIconStream=new MemoryStream(Convert.FromBase64String(Brand.IconData));brandWindowIcon=new System.Drawing.Icon(brandIconStream,64,64);Icon=brandWindowIcon;brandLogo=brandWindowIcon.ToBitmap();}catch{}
   FormClosed+=(sender,args)=>{DisposeEdgeTray();if(brandLogo!=null)brandLogo.Dispose();if(brandWindowIcon!=null)brandWindowIcon.Dispose();if(brandIconStream!=null)brandIconStream.Dispose();};
   SelectDisplay();MouseDown+=ClickAt;localAchievementTimer.Interval=LocalSteamAchievementReader.PollMilliseconds;localAchievementTimer.Tick+=LocalAchievementTick;padTimer.Interval=30;padTimer.Tick+=PollPad;padTimer.Start();
   Activated+=(sender,args)=>{if(widgetHandoff&&(DateTime.UtcNow-lastWidgetRequest).TotalSeconds>1&&WidgetReturnScreen()!=null){RestoreEdgeDashboard(false);}else QueueFullscreenRepair();};
   MouseMove+=(s,e)=>{PointF p=DesignPoint(e.Location);if(achievementListGesture.Active){MoveAchievementList(NavDock.Unmap(p));Cursor=Cursors.Hand;}else if(wheelDragging){WheelMove(NavDock.Unmap(p));Cursor=Cursors.Hand;}else{
    Cursor=hits.Any(h=>h.Rect.Contains(p))||(AchievementListActive&&NavDock.Map(AchievementListViewport).Contains(p))||(WheelShown&&NavDock.Map(WheelTouchArea).Contains(p))?Cursors.Hand:Cursors.Default;
    if(NavDock.IsLeft&&!NavDock.Hidden&&!StoreActive){
     Hit hover=hits.LastOrDefault(h=>h.Key!=null&&h.Key.StartsWith("nav:",StringComparison.Ordinal)&&h.Rect.Contains(p));
     string next=hover==null?"":hover.Key.Substring(4);
     if(next!=hoveredNavigation){hoveredNavigation=next;Invalidate(new Rectangle((int)(ox+405*scale),(int)(oy+DashboardDock.CompactFooterTop*scale),Math.Max(1,(int)(119*scale)),Math.Max(1,(int)(42*scale))));}
    }
   }};
   MouseUp+=(s,e)=>{if(achievementListGesture.Active)EndAchievementList(NavDock.Unmap(DesignPoint(e.Location)));else if(wheelDragging)WheelEnd(NavDock.Unmap(DesignPoint(e.Location)));};
   MouseCaptureChanged+=(s,e)=>{if(achievementListGesture.Active&&!Capture){achievementListGesture.Cancel();InvalidateAchievementPanel();}if(wheelDragging&&!Capture){wheelDragging=false;wheelTarget=Math.Round(wheelPosition);ResetWheelIdle();}};
   MouseWheel+=(s,e)=>{PointF p=DesignPoint(e.Location);if(AchievementListActive&&NavDock.Map(AchievementListViewport).Contains(p)&&e.Delta!=0){if(padVisible||padBrowser)PadReset(true);ScrollAchievementList(-e.Delta/120.0*(tab=="Overview"?84:108));}else if(WheelShown&&NavDock.Map(WheelRepaintArea).Contains(p)&&e.Delta!=0)MoveWheel(e.Delta>0?-1:1);};
   animationTimer.Interval=MotionTiming.FastFrame;animationTimer.Tick+=AnimationFrame;animationTimer.Start();
   KeyDown+=(s,e)=>{if(StartupOverlay){AdvanceStartup();e.Handled=true;return;}if(e.KeyCode==Keys.F10&&!StoreActive){ToggleNavigation();e.Handled=true;return;}if(guideView!=null&&guideView.ContainsFocus||storeView!=null&&storeView.ContainsFocus)return;if(e.KeyCode==Keys.F11){ToggleFull();e.Handled=true;}if(e.KeyCode==Keys.Escape){if(StoreActive)ToggleLibraryStore();else if(!storeFadeTimer.Enabled){if(full)ToggleFull();else Close();}e.Handled=true;}};
   launchTimer.Interval=250;launchTimer.Tick+=(s,e)=>ObserveLaunch(true);tick.Interval=1000;tick.Tick+=OnTick;tick.Start();Shown+=(s,e)=>{InitEdgeTray();RefreshSpotify();StartFullscreenGuard();RefreshFullscreen();BeginStartup();ConfigureThemeAnimation();ObserveLaunch(false);StartScan();launchTimer.Start();localAchievementTimer.Start();MaybeSync(false);if(GuideSdk.Ready())EnableGuide(false);};Resize+=(s,e)=>{GuideLayout();StoreLayout();};FormClosing+=(s,e)=>{if(installingUpdate){if(updateCancel!=null)updateCancel.Cancel();e.Cancel=true;updateMessage="Canceling update…";Invalidate();return;}closing=true;StopSpotify();StopFullscreenGuard();ClearFullscreenMark();themeTimer.Stop();themeClock.Stop();launchTimer.Stop();launchTimer.Dispose();localAchievementTimer.Stop();localAchievementTimer.Dispose();achievementTimer.Stop();celebrationTimer.Stop();padTimer.Stop();padTimer.Dispose();ExitPadBrowser();tick.Stop();animationTimer.Stop();animationTimer.Dispose();StopStoreFade();Save();wheelFrame.Dispose();wheelCovers.Dispose();foreach(Bitmap b in achievementIcons.Values)if(b!=null)b.Dispose();if(guideView!=null){try{guideView.Dispose();}catch{}guideView=null;}if(storeView!=null){try{storeView.Dispose();}catch{}storeView=null;}storeCore=null;if(panorama!=null){panorama.Dispose();panorama=null;}if(ambientRaster!=null){ambientRaster.Dispose();ambientRaster=null;}ClearPocketRasters();ClearLibraryTiles();foreach(Artwork a in artCache.Values)a.Dispose();};
  }
  void SelectDisplay(){
   Screen[] screens=Screen.AllScreens;Screen screen=screens.FirstOrDefault(s=>s.DeviceName==settings.Display);
   if(screen==null)screen=screens.FirstOrDefault(s=>s.Bounds.Width==2560&&s.Bounds.Height==720);
   if(screen==null)screen=screens.FirstOrDefault(s=>!s.Primary && s.Bounds.Width/(double)Math.Max(s.Bounds.Height,1)>2.8);
   if(screen==null)screen=Screen.PrimaryScreen;
   settings.Display=screen.DeviceName;Bounds=FullscreenWindowPolicy.Bounds(screen.Bounds,screen.WorkingArea,full);
   if(Visible&&IsHandleCreated)RefreshFullscreen();
  }
  void ToggleFull(){ClearFullscreenMark();full=!full;WindowState=FormWindowState.Normal;FormBorderStyle=full?FormBorderStyle.None:FormBorderStyle.Sizable;SelectDisplay();RefreshFullscreen();Invalidate();}
  void Save(){try{Store.Save(settings);lastSave=DateTime.Now;}catch(Exception e){status="Save failed: "+e.Message;}}
  Profile ProfileFor(string id){
   if(String.IsNullOrEmpty(id))return null;
   Profile p;if(!settings.Profiles.TryGetValue(id,out p)||p==null){p=new Profile();Game g=scan.Games.FirstOrDefault(x=>x.Id==id);if(g==null)ownedById.TryGetValue(id,out g);p.Name=g==null?id:g.Name;settings.Profiles[id]=p;}
   Store.Normalize(p);return p;
  }
  Profile Current {get{return ProfileFor(settings.Selected);}}
  string NameFor(string id){Game g=scan.Games.FirstOrDefault(x=>x.Id==id);if(g!=null)return g.Name;if(ownedById.TryGetValue(id??"",out g))return g.Name;Profile p;return settings.Profiles.TryGetValue(id??"",out p)&&p!=null&&!String.IsNullOrWhiteSpace(p.Name)?p.Name:"No game selected";}
  bool SteamId(string id){return Regex.IsMatch(id??"",@"^\d{1,10}$");}
  void Choose(string id,bool pin){
   string previous=settings.Selected;settings.Selected=id;
   // Browsing a different game no longer disables auto-follow for future launches.
   achPage=overviewAchPage=0;ResetAchievementDropdown();ResetAchievementScroll();achievementPinNoticeUntil=0;live=null;liveName="";lastLive=DateTime.MinValue;ProfileFor(id);
   if(previous!=id){localAchievementReader=null;ClearAchievementCelebration();attempts.Remove(id);}
   FocusWheel(id);EnsureArtwork();MaybeSync(false);ReadLive();LocalAchievementTick(this,EventArgs.Empty);Save();Invalidate();
  }
  bool ModalOpen(){return Application.OpenForms.Cast<Form>().Any(f=>f!=this&&f.Modal);}
  void ToggleAutoFollow(){
   settings.AutoFollow=!settings.AutoFollow;
   if(settings.AutoFollow&&running!=""){pendingLaunchId=running;ApplyPendingLaunch();}
   else pendingLaunchId="";
   Save();Invalidate();
  }
  void ApplyPendingLaunch(){
   if(pendingLaunchId==""||ModalOpen())return;
   string id=pendingLaunchId;pendingLaunchId="";
   if(!settings.AutoFollow||id!=running)return;
   attempts.Remove(id);Choose(id,false);
   overviewWheelFocusId=id;
   if(!wheelCollectionIsLibrary){
    int index=wheelGames.FindIndex(g=>g.Id==id);
    if(index>=0){wheelDragging=false;Capture=false;wheelPosition=wheelTarget=index;wheelSettleVelocity=0;caseOpenMotion.Reset();wheelHits.Clear();wheelFrame.Dispose();ResetWheelIdle();}
   }
   EnsureWheelImages();EnsureWheelDescription();EnsureWheelReview();Invalidate();
  }
  void ApplyRunning(bool launched){
   string old=running;running=launchState.ActiveId;
   if(old!=running||launched){
    sessionStart=DateTime.Now;
    if(old!=""&&old!=running)attempts.Remove(old);
    if(launched&&running!=""){
     if(settings.AutoFollow)pendingLaunchId=running;
     AutoGameGuide(running);
     status="Detected Steam game: "+NameFor(running);
    }else if(running=="")pendingLaunchId="";
    Invalidate();
   }
   ApplyPendingLaunch();
  }
  void ObserveLaunch(bool requestScan){
   if(closing)return;
   string id=Steam.ReadRunningAppId();int revision=launchState.Revision;
   bool known=id!=""&&(scan.Games.Any(g=>g.Id==id)||ownedById.ContainsKey(id));
   bool launched=launchState.ObserveRegistry(id,known,launchClock.ElapsedMilliseconds);
   ApplyRunning(launched);
   if(requestScan&&revision!=launchState.Revision){if(scanning)scanQueued=true;else StartScan();}
  }
  void StartScan(){
   if(scanning||closing)return;scanning=true;lastScan=DateTime.Now;int revision=launchState.Revision;
   ThreadPool.QueueUserWorkItem(_=>{ScanResult r;try{r=Steam.Scan();}catch{r=new ScanResult();}
    if(closing)return;try{BeginInvoke((Action)(()=>{
     if(closing)return;
     scan=r;scanning=false;RefreshWheelGames();ObserveLaunch(false);
     bool launched=launchState.ObserveProcesses(r.RunningGames,r.Running,revision,launchClock.ElapsedMilliseconds);
     ApplyRunning(launched);
     if(String.IsNullOrEmpty(settings.Selected)&&r.Games.Count>0&&!ModalOpen())Choose(r.Games[0].Id,false);
     if(running=="")status=r.Root==""?"Steam not found · add a title manually":r.Games.Count+" installed Steam titles found";
     EnsureArtwork();MaybeSync(false);EnsureWheelImages();Invalidate();
     if(scanQueued||revision!=launchState.Revision){scanQueued=false;StartScan();}
    }));}catch{}
   });
  }
  void OnTick(object sender,EventArgs e){
   MonitorEdgeHandoff();RefreshSpotify();
   if(tab=="Library"&&!storeMode&&settings.LibraryAllGames)RefreshOwnedLibrary(false);
   if(settings.AutoUpdate&&DateTime.UtcNow>=nextUpdateCheck)CheckForUpdate(false);
   DateTime now=DateTime.Now;int secs=(int)Math.Max(0,Math.Min(5,(now-lastTick).TotalSeconds));lastTick=now;
   if(running!=""&&secs>0){Profile p=ProfileFor(running);if(p!=null)p.TrackedSeconds+=secs;}
   if((now-lastScan).TotalSeconds>=(launchState.RegistryId==""?3:5))StartScan();
   if((now-lastSave).TotalSeconds>=30)Save(); 
   if((now-lastLive).TotalSeconds>=3)ReadLive();MaybeSync(false);EnsureArtwork();EnsureWheelImages();if(WheelShown&&wheelIdleVisible){EnsureWheelDescription();EnsureWheelReview();}Invalidate();
  }
  void ReadLive(){
   lastLive=DateTime.Now;live=null;liveName="";
   if(!SteamId(settings.Selected))return;
   try{string f=Path.Combine(Store.Root,"live",settings.Selected+".json");
    if(!File.Exists(f)||DateTime.UtcNow-File.GetLastWriteTimeUtc(f)>TimeSpan.FromMinutes(2))return;
    live=Store.Json().Deserialize<LiveData>(File.ReadAllText(f));if(live!=null)liveName="LIVE FILE";
   }catch{}
  }
  static string TimeText(long secs){return (secs/3600).ToString("00")+":"+((secs/60)%60).ToString("00")+":"+(secs%60).ToString("00");}
  PointF DesignPoint(Point p){return new PointF((p.X-ox)/scale,(p.Y-oy)/scale);}
  void ClickAt(object sender,MouseEventArgs e){if(StartupOverlay){AdvanceStartup();return;}if(storeFadeTimer.Enabled)return;if(padVisible||padBrowser)PadReset(true);PointF p=DesignPoint(e.Location);if(e.Button==MouseButtons.Left&&AchievementListActive&&NavDock.Map(AchievementListViewport).Contains(p)&&achievementListEntries.Count>0){BeginAchievementList(NavDock.Unmap(p));return;}if(e.Button==MouseButtons.Left&&WheelShown&&NavDock.Map(WheelTouchArea).Contains(p)&&wheelGames.Count>0){WheelStart(NavDock.Unmap(p));return;}for(int i=hits.Count-1;i>=0;i--)if(hits[i].Rect.Contains(p)){try{hits[i].Action();}catch(Exception ex){status=ex.Message;MessageBox.Show(this,ex.Message,"AeroGuide");}Invalidate();return;}}
  void HitBox(RectangleF r,Action a,string key=null){if(achievementListHitClip.HasValue){r=RectangleF.Intersect(r,achievementListHitClip.Value);if(r.Width<=0||r.Height<10)return;}hits.Add(new Hit(bodyPainting?NavDock.Map(r):r,a,key));}
  void Fill(Graphics g,Color c,float x,float y,float w,float h){using(SolidBrush b=new SolidBrush(c))g.FillRectangle(b,x,y,w,h);}
  void Line(Graphics g,Color c,float x,float y,float xx,float yy){using(Pen p=new Pen(c,1))g.DrawLine(p,x,y,xx,yy);}
  void Rect(Graphics g,Color c,float x,float y,float w,float h,float radius){using(GraphicsPath p=Round(x,y,w,h,radius))using(SolidBrush b=new SolidBrush(c))g.FillPath(b,p);}
  void Outline(Graphics g,Color c,float x,float y,float w,float h,float r){using(GraphicsPath p=Round(x,y,w,h,r))using(Pen pen=new Pen(c,1))g.DrawPath(pen,p);}
  GraphicsPath Round(float x,float y,float w,float h,float r){GraphicsPath p=new GraphicsPath();float d=r*2;if(r==0){p.AddRectangle(new RectangleF(x,y,w,h));return p;}p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();return p;}
  void TextAt(Graphics g,string t,float x,float y,float w,float h,float size,Color c,bool bold=false,bool center=false,bool wrap=false){
   GraphicsState textState=null;
   if(bodyPainting&&Math.Abs(NavDock.ScaleX-NavDock.ScaleY)>.001f){
    float centerY=y+h/2,ratio=NavDock.ScaleX/NavDock.ScaleY;textState=g.Save();
    g.TranslateTransform(0,centerY);g.ScaleTransform(1,ratio);g.TranslateTransform(0,-centerY);
    h/=ratio;y=centerY-h/2;
   }
   try{
   using(Font f=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))using(SolidBrush b=new SolidBrush(c))using(StringFormat fmt=new StringFormat()){
    fmt.Alignment=center?StringAlignment.Center:StringAlignment.Near;fmt.LineAlignment=StringAlignment.Center;
    fmt.FormatFlags=wrap?(StringFormatFlags)0:StringFormatFlags.NoWrap;fmt.Trimming=StringTrimming.EllipsisCharacter;
    // Full transparency means no panel fill, not invisible foreground elements.
    // A subtle dark glyph halo protects legibility over bright game artwork.
    int shadow=PanelAppearance.ShadowAlpha(settings.PanelTransparency)*c.A/255;
    if(shadow>0)using(SolidBrush halo=new SolidBrush(Color.FromArgb(shadow,Color.Black))){
     g.DrawString(t??"",f,halo,new RectangleF(x-0.8f,y,w,h),fmt);
     g.DrawString(t??"",f,halo,new RectangleF(x+0.8f,y,w,h),fmt);
     g.DrawString(t??"",f,halo,new RectangleF(x,y-0.8f,w,h),fmt);
     g.DrawString(t??"",f,halo,new RectangleF(x,y+0.8f,w,h),fmt);
    }
    if(c.A<255){
    var hint=g.TextRenderingHint;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
    g.DrawString(t??"",f,b,new RectangleF(x,y,w,h),fmt);g.TextRenderingHint=hint;
   }else g.DrawString(t??"",f,b,new RectangleF(x,y,w,h),fmt);
   }
   }finally{if(textState!=null)g.Restore(textState);}
  }
  readonly ButtonFeedback buttonFeedback=new ButtonFeedback();
  NavigationRail navigationRail=new NavigationRail();
  readonly ButtonPresentationClock buttonClock=new ButtonPresentationClock();
  RectangleF NavigationDamage{get{return NavDock.NavigationArea;}}
  double closeAfterButton=0,navAnimationUntil=0;RectangleF buttonDamage=RectangleF.Empty;
  double ButtonNow{get{return buttonClock.Now;}}
  double ButtonWall{get{return wheelClock.Elapsed.TotalSeconds;}}
  bool NavigationAnimating{get{return buttonFeedback.Running&&ButtonNow<navAnimationUntil;}}
  Color ButtonSurface{get{return AnimatedStyle?MotionTheme.Button(settings.AnimatedTheme):panel;}}
  string ButtonKey(RectangleF r){return (StoreActive?"Store":tab)+":"+r.X.ToString(CultureInfo.InvariantCulture)+":"+r.Y.ToString(CultureInfo.InvariantCulture);}
  void PulseButton(string key,RectangleF damage){
   if(!buttonFeedback.Running)buttonClock.Start();
   buttonFeedback.Press(key,ButtonNow);
   buttonDamage=buttonDamage.IsEmpty?damage:RectangleF.Union(buttonDamage,damage);
   if(key.StartsWith("nav:",StringComparison.Ordinal)){
    navAnimationUntil=ButtonNow+ButtonFeedback.Duration;buttonFeedback.Restart("rail",ButtonNow);
    if(animationTimer.Interval!=MotionTiming.FastFrame)animationTimer.Interval=MotionTiming.FastFrame;
   }else WakeAnimation();
  }
  void CloseFromHeader(){if(closeAfterButton==0){closeAfterButton=ButtonWall+.16;WakeAnimation();}}
  Rectangle ButtonDeviceDamage(){
   if(buttonDamage.IsEmpty||ClientSize.Width<=0||ClientSize.Height<=0)return Rectangle.Empty;
   float sc=StoreViewport.Scale(ClientSize);if(sc<=0)return Rectangle.Empty;
   float x=StoreActive?0:(ClientSize.Width-1280*sc)/2,y=StoreActive?0:(ClientSize.Height-360*sc)/2;
   RectangleF damage=buttonDamage;damage.Inflate(1,1);
   if(StoreActive)damage=RectangleF.Intersect(damage,new RectangleF(0,0,ClientSize.Width/sc,StoreViewport.ToolbarHeight));
   if(damage.Width<=0||damage.Height<=0)return Rectangle.Empty;
   return Rectangle.FromLTRB((int)Math.Floor(x+damage.X*sc),(int)Math.Floor(y+damage.Y*sc),
    (int)Math.Ceiling(x+damage.Right*sc),(int)Math.Ceiling(y+damage.Bottom*sc));
  }
  void AdvanceButtonFeedback(){
   if(closeAfterButton>0&&ButtonWall>=closeAfterButton){closeAfterButton=0;Close();return;}
   if(!buttonFeedback.Running)return;
   if(!Visible||widgetHandoff||WindowState==FormWindowState.Minimized||StartupOverlay){
    buttonFeedback.Clear();buttonDamage=RectangleF.Empty;
    // Settle an offscreen rail rather than resume a stale movement on return.
    buttonClock.Start();navigationRail=new NavigationRail();navAnimationUntil=0;return;
   }
   Rectangle damage=ButtonDeviceDamage();
   buttonFeedback.Advance(ButtonNow);
   // A newly selected tab may hide a previously clicked toolbar. Do not
   // keep an unpresentable pulse alive when switching to Store mode.
   if(damage.IsEmpty){buttonFeedback.Clear();navAnimationUntil=0;}
   if(!buttonFeedback.Running)buttonDamage=RectangleF.Empty;
   if(!damage.IsEmpty)Invalidate(damage);
  }
  void StyledButton(Graphics g,string t,RectangleF r,Action a,bool primary,string focusKey,float size,float pad){
   string key=ButtonKey(r);bool animate=r.Y<140||!bodyPainting;RectangleF damage=bodyPainting?NavDock.Map(r):r;
   float progress=animate?buttonFeedback.Progress(key,ButtonNow):1;
   ButtonArt.Paint(g,r,ButtonSurface,border,cyan,primary,progress);
   RectangleF pose=ButtonArt.Pose(r,progress);
   TextAt(g,t,r.X+pad,pose.Y,r.Width-pad*2,pose.Height,size,primary?cyan:white,true,true);
   HitBox(r,animate?(Action)(()=>{PulseButton(key,damage);a();}):a,focusKey);
  }
  void DrawButton(Graphics g,string t,float x,float y,float w,float h,Action a,bool primary=false,string focusKey=null){
   StyledButton(g,t,new RectangleF(x,y,w,h),a,primary,focusKey,12,3);
  }
  RectangleF NavButton(string name){return NavDock.Button(name);}
  RectangleF NavRail(string name){return NavDock.Rail(name);}
  void ChangeNavigation(string position,bool hidden){
   position=DashboardDock.Normalize(position);if(settings.NavigationPosition==position&&settings.NavigationHidden==hidden)return;
   settings.NavigationPosition=position;settings.NavigationHidden=hidden;
   // All body/native-child bounds and input transforms change together.
   if(achievementListGesture.Active)achievementListGesture.Cancel();
   if(wheelDragging){wheelDragging=false;wheelTarget=Math.Round(wheelPosition);}if(Capture)Capture=false;
   buttonFeedback.Clear();buttonDamage=RectangleF.Empty;navigationRail=new NavigationRail();navAnimationUntil=0;
   padFocus=null;padFocusKey=null;hoveredNavigation="";hits.Clear();wheelHits.Clear();wheelFrame.Dispose();ClearPocketRasters();
   GuideLayout();StoreLayout();EnsureArtwork();Save();Invalidate();
  }
  void ToggleNavigation(){ChangeNavigation(settings.NavigationPosition,!settings.NavigationHidden);}
  void PaintNavigationToggle(Graphics g){
   DashboardDock dock=NavDock;RectangleF r=dock.Toggle;
   ButtonArt.Paint(g,r,ButtonSurface,border,cyan,true,1);
   float mx=r.X+r.Width/2,my=r.Y+r.Height/2,delta=Math.Min(5,Math.Min(r.Width,r.Height)/3);
   using(Pen pen=new Pen(cyan,1.8f)){pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
    if(dock.IsLeft){float sign=dock.Hidden?1:-1;g.DrawLines(pen,new[]{new PointF(mx-sign*delta/2,my-delta),new PointF(mx+sign*delta/2,my),new PointF(mx-sign*delta/2,my+delta)});}
    else{float sign=dock.Hidden?1:-1;g.DrawLines(pen,new[]{new PointF(mx-delta,my-sign*delta/2),new PointF(mx,my+sign*delta/2),new PointF(mx+delta,my-sign*delta/2)});}
   }
   HitBox(r,ToggleNavigation,"nav-toggle");
  }
  void HairlineOutline(Graphics g,Color c,RectangleF frame,float radius){
   using(GraphicsPath path=Round(frame.X,frame.Y,frame.Width,frame.Height,radius))
   using(Pen pen=new Pen(c,CompactPanelLayout.Hairline(scale)))g.DrawPath(pen,path);
  }
  void PanelBorder(Graphics g,Color color,RectangleF frame,float radius){
   if(!PanelAppearance.ShowBorder(settings.PanelTransparency))return;
   using(GraphicsPath path=Round(frame.X,frame.Y,frame.Width,frame.Height,radius))
    PanelAppearance.DrawBorder(g,color,path,scale,settings.PanelTransparency);
  }
  void PaintPanelFill(Graphics g,RectangleF frame,float radius){
   if(AnimatedStyle){
    using(GraphicsPath path=Round(frame.X,frame.Y,frame.Width,frame.Height,radius))
     MotionTheme.PaintPanel(g,path,frame,settings.AnimatedTheme,themePhase,settings.PanelTransparency);
   }else Rect(g,Color.FromArgb(PanelAppearance.Alpha(settings.PanelTransparency),PanelSurface),frame.X,frame.Y,frame.Width,frame.Height,radius);
  }
  void Panel(Graphics g,float x,float y,float w,float h){
   RectangleF frame=CompactPanelLayout.Frame(x,y,w,h);
   PaintPanelFill(g,frame,6);
   PanelBorder(g,Mix(border,cyan,AnimatedStyle ? .43f : .22f),frame,6);
  }
  void DrawLabel(Graphics g,string t,float x,float y,float w){TextAt(g,t,x,y,w,20,11,muted,true);}
  void Bar(Graphics g,float x,float y,float w,int done,int total,Color color){Rect(g,ColorTranslator.FromHtml("#20313E"),x,y,w,6,3);if(total>0&&done>0)Rect(g,color,x,y,w*Math.Min(1,done/(float)total),6,3);}
  void SetTab(string s){
   if(Array.IndexOf(DashboardTabs,s)<0)return;
   bool changed=tab!=s||StoreActive;
   if(!changed){if(!NavDock.Hidden)PulseButton("nav:"+s,NavigationDamage);return;}
   // Prepare destination before the first animation frame is presented;
   // avoid rebuilding the wheel on unrelated tabs or on repeated selection.
   if(!NavDock.Hidden){navigationRail.Select(NavRail(tab),ButtonNow);navigationRail.Select(NavRail(s),ButtonNow);}
   ResetAchievementDropdown();ResetAchievementScroll();ExitPadBrowser();padFocus=null;padFocusKey=null;hits.Clear();
   if(wheelDragging){wheelDragging=false;Capture=false;wheelTarget=Math.Round(wheelPosition);}
   StopStoreFade();tab=s;storeMode=false;
   GuideLayout();StoreLayout();if(WheelShown||tab=="Overview"||wheelCollectionIsLibrary)RefreshWheelGames();
   if(!NavDock.Hidden)PulseButton("nav:"+s,NavigationDamage);
   if(WheelShown)ResetWheelIdle();
   Invalidate();
   // Account refresh and artwork prefetch are not on the input/render path.
   string destination=s;
   try{BeginInvoke((Action)(()=>{
    if(closing||tab!=destination||StoreActive)return;
    if(destination=="Library"&&settings.LibraryAllGames)RefreshOwnedLibrary(false);
    if(WheelShown)EnsureWheelImages();
   }));}catch(InvalidOperationException){}
  }
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);long started=Stopwatch.GetTimestamp();
   if(buttonFeedback.Running&&ButtonDeviceDamage().IntersectsWith(e.ClipRectangle))buttonClock.Present(ButtonWall);
   try{PaintDashboard(e);}
   finally{
    if(!StoreActive&&!closing){
     double ms=(Stopwatch.GetTimestamp()-started)*1000.0/Stopwatch.Frequency;
     // Weighted rendering cost, including partial-wheel frames. Do not
     // permanently penalize a one-off asset decode or resize.
     paintCostMs=paintCostKnown?paintCostMs*.82+Math.Min(80,ms)*.18:Math.Min(80,ms);paintCostKnown=true;
    }
   }
  }
  void PaintNavigation(Graphics g){
   if(NavDock.Hidden)return;
   navigationRail.Select(NavRail(tab),ButtonNow);
   foreach(string t in DashboardTabs){
    string tt=t;RectangleF r=NavButton(t);float selected=navigationRail.Highlight(NavRail(t),ButtonNow),progress=buttonFeedback.Progress("nav:"+t,ButtonNow);
    ButtonArt.Paint(g,r,ButtonSurface,border,cyan,selected,progress);
    RectangleF pose=ButtonArt.Pose(r,progress);
    if(NavDock.IsLeft)DockGlyph.Draw(g,t,pose,Mix(white,cyan,selected));
    else TextAt(g,t,r.X+1,pose.Y,r.Width-2,pose.Height,13,Mix(white,cyan,selected),true,true);
    HitBox(r,()=>SetTab(tt),"nav:"+t);
   }
   RectangleF rail=navigationRail.Position(ButtonNow);
   if(NavDock.IsLeft){Rect(g,Color.FromArgb(56,cyan),rail.X,rail.Y-2,5,rail.Height+4,2);Rect(g,cyan,rail.X,rail.Y,rail.Width,rail.Height,1);}
   else{Rect(g,Color.FromArgb(48,cyan),rail.X-2,rail.Y-1,rail.Width+4,4,2);Rect(g,cyan,rail.X,rail.Y,rail.Width,rail.Height,1);}
  }
  void PaintDashboardHeader(Graphics g){
   ArtworkScene.Chrome(g,new RectangleF(0,0,1280,55),bg,false);
   // Brand and navigation
   if(brandLogo!=null){PaintArt(g,brandLogo,8,8,37,37,false);}else{Rect(g,cyan,12,13,4,28,2);}
   TextAt(g,"AEROGUIDE",46,8,103,26,17,white,true);TextAt(g,"STEAM COMPANION",47,32,102,13,8.5f,muted,true);
   PaintNavigationToggle(g);PaintNavigation(g);
   bool active=running!=""&&settings.Selected==running;
   RectangleF follow=new RectangleF(634,12,137,32);Color followAccent=active?green:gold;
   string followKey=ButtonKey(follow);float followProgress=buttonFeedback.Progress(followKey,ButtonNow);
   ButtonArt.Paint(g,follow,ButtonSurface,border,followAccent,settings.AutoFollow,followProgress);
   RectangleF followPose=ButtonArt.Pose(follow,followProgress);
   Rect(g,followAccent,followPose.X+8,followPose.Y+followPose.Height/2-4,8,8,4);
   TextAt(g,active?"GAME RUNNING":settings.AutoFollow?(running!=""?"NEXT LAUNCH":"AUTO FOLLOW"):"PINNED GAME",follow.X+21,followPose.Y,follow.Width-24,followPose.Height,10.5f,followAccent,true);
   HitBox(follow,()=>{PulseButton(followKey,follow);ToggleAutoFollow();},"header:follow");
   Artwork headerArt=CurrentArt;Bitmap featured=headerArt==null?null:ArtworkScene.SceneImage(headerArt.Hero,headerArt.Cover);
   if(tab=="Overview"&&featured!=null){
    RectangleF art=OverviewTitleArt.Art,title=OverviewTitleArt.Title;
    // A subdued matching crop fills the edges when the full image is portrait
    // or unusually wide; the complete actual art remains bright in the center.
    ArtworkPocket(g,featured,art.X,art.Y,art.Width,art.Height,0.57f,false);
    GraphicsState saved=g.Save();
    try{using(GraphicsPath path=Round(art.X,art.Y,art.Width,art.Height,6)){
     g.SetClip(path,CombineMode.Intersect);g.InterpolationMode=InterpolationMode.HighQualityBicubic;
     OverviewTitleArt.Draw(g,featured,art,settings.VividLevel);
    }}finally{g.Restore(saved);}
    HairlineOutline(g,Mix(border,cyan,0.28f),art,6);
    TextAt(g,NameFor(settings.Selected),title.X,title.Y,title.Width,title.Height,17,white,true,false,true);
   }else{
    bool hasCover=headerArt!=null&&headerArt.Cover!=null;if(hasCover)PaintArt(g,headerArt.Cover,773,6,28,42,false);
    TextAt(g,NameFor(settings.Selected),hasCover?807:776,9,hasCover?303:334,37,19,white,true);
   }
   DrawButton(g,full?"Window":"Fullscreen",1115,12,95,32,ToggleFull);DrawButton(g,"×",1220,12,43,32,CloseFromHeader);
   PaintThemeDivider(g,54);
  }
  void PaintBody(Graphics g,Action draw){
   DashboardDock dock=NavDock;RectangleF b=dock.Body;GraphicsState saved=g.Save();
   try{
    g.SetClip(b,CombineMode.Intersect);
    g.TranslateTransform(b.X,b.Y);g.ScaleTransform(dock.ScaleX,dock.ScaleY);g.TranslateTransform(0,-DashboardDock.ContentTop);
    bodyPainting=true;draw();
   }finally{bodyPainting=false;g.Restore(saved);}
  }
  void PaintDockChrome(Graphics g){
   DashboardDock dock=NavDock;
   if(dock.Classic){PaintDashboardHeader(g);return;}
   if(dock.IsLeft){
    RectangleF rail=dock.ChromeArea;
    using(var shade=new LinearGradientBrush(rail,Color.FromArgb(235,bg),Color.FromArgb(182,bg),0f))g.FillRectangle(shade,rail);
    Line(g,Mix(border,cyan,.24f),rail.Right-.5f,0,rail.Right-.5f,rail.Bottom);
    if(!dock.Hidden){
     if(brandLogo!=null)PaintArt(g,brandLogo,5,4,32,32,false);else Rect(g,cyan,18,8,5,25,2);
     PaintNavigation(g);
    }
   }else ArtworkScene.Chrome(g,dock.ChromeArea,bg,false);
   PaintNavigationToggle(g);
  }
  readonly SpotifyMediaService spotifyService=new SpotifyMediaService(new WindowsSpotifyProvider());
  readonly CancellationTokenSource spotifyLifetime=new CancellationTokenSource();
  readonly Queue<SpotifyCommand> spotifyCommands=new Queue<SpotifyCommand>();
  SpotifySnapshot spotify=SpotifySnapshot.Offline();
  bool spotifyWorking=false;
  static readonly Color SpotifyAccent=Color.FromArgb(89,224,140);
  void StopSpotify(){spotifyCommands.Clear();spotifyLifetime.Cancel();}
  void QueueSpotify(SpotifyCommand command){
   if(closing||!spotify.Can(command)||spotifyCommands.Count>=4)return;
   spotifyCommands.Enqueue(command);RefreshSpotify();
  }
  async void RefreshSpotify(){
   if(closing||spotifyWorking||(!Visible||widgetHandoff||WindowState==FormWindowState.Minimized||StoreActive)&&spotifyCommands.Count==0)return;
   spotifyWorking=true;
   try{
    do{
     SpotifyCommand? command=spotifyCommands.Count>0?(SpotifyCommand?)spotifyCommands.Dequeue():null;
     SpotifySnapshot result;
     // No media RPC runs on the paint/input thread. Bound a stalled
     // service and serialize commands in the order they were tapped.
     using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(spotifyLifetime.Token)){
      timeout.CancelAfter(3000);
      result=await Task.Run(()=>spotifyService.Refresh(command,timeout.Token));
     }
     if(closing)return;
     if(!spotify.Same(result)){spotify=result;InvalidateSpotifyWidget();}
    }while(spotifyCommands.Count>0&&!closing);
   }catch{if(!closing){spotify=SpotifySnapshot.Offline("Session unavailable");InvalidateSpotifyWidget();}}
   finally{spotifyWorking=false;}
  }
  void InvalidateSpotifyWidget(){
   if(StoreActive||closing||scale<=0)return;
   RectangleF r=SpotifyFooterLayout.Frame(NavDock.Classic);r.Inflate(2,1);
   Invalidate(Rectangle.FromLTRB((int)Math.Floor(ox+r.Left*scale),(int)Math.Floor(oy+r.Top*scale),(int)Math.Ceiling(ox+r.Right*scale),(int)Math.Ceiling(oy+r.Bottom*scale)));
  }
  void PaintSpotifyWidget(Graphics g,bool classic){
   RectangleF frame=SpotifyFooterLayout.Frame(classic),info=SpotifyFooterLayout.Info(classic);
   Rect(g,Mix(panel,bg,.28f),frame.X,frame.Y,frame.Width,frame.Height,5);
   Rect(g,spotify.Available?SpotifyAccent:muted,info.X+1,info.Y+5,5,5,2);
   string headline=spotify.Available&&!String.IsNullOrWhiteSpace(spotify.Title)?spotify.Title:"Spotify";
   string subline=spotify.Available?(!String.IsNullOrWhiteSpace(spotify.Notice)?spotify.Notice:(String.IsNullOrWhiteSpace(spotify.Artist)?"Spotify":"Spotify · "+spotify.Artist)):spotify.Notice;
   TextAt(g,headline,info.X+9,info.Y,info.Width-10,info.Height*.56f,11,spotify.Available?white:muted,true);
   TextAt(g,subline,info.X+9,info.Y+info.Height*.53f,info.Width-10,info.Height*.45f,9,spotify.Available?SpotifyAccent:muted);
   if(!spotify.Available)HitBox(info,()=>Open("spotify:"),"spotify:open");
   foreach(SpotifyCommand command in new[]{SpotifyCommand.Previous,SpotifyCommand.PlayPause,SpotifyCommand.Next}){
    SpotifyCommand c=command;RectangleF r=SpotifyFooterLayout.Control(classic,c);
    bool enabled=spotify.Can(c);string key="spotify:"+c;
    float progress=enabled?buttonFeedback.Progress(key,ButtonNow):1;
    Color accent=enabled?SpotifyAccent:Mix(border,muted,.12f);
    ButtonArt.Paint(g,r,ButtonSurface,border,accent,enabled&&c==SpotifyCommand.PlayPause,progress);
    SpotifyGlyph.Draw(g,ButtonArt.Pose(r,progress),c,spotify.Playback.Playing,enabled?(c==SpotifyCommand.PlayPause?SpotifyAccent:white):Mix(border,muted,.45f));
    if(enabled)HitBox(r,()=>{PulseButton(key,r);QueueSpotify(c);},key);
   }
  }
  void PaintCompactFooter(Graphics g){
   float top=DashboardDock.CompactFooterTop;
   ArtworkScene.Chrome(g,new RectangleF(0,top,1280,360-top),bg,true);PaintThemeDivider(g,top);
   string id=!String.IsNullOrEmpty(running)?running:settings.Selected??"";
   bool active=!String.IsNullOrEmpty(running);Artwork art;artCache.TryGetValue(id,out art);
   Bitmap image=art==null?null:art.Cover??art.Hero;
   if(image!=null)PaintArt(g,image,6,321,34,36,true);
   else if(brandLogo!=null)PaintArt(g,brandLogo,7,322,32,34,false);
   Rect(g,active?green:gold,47,327,7,7,3);
   TextAt(g,NameFor(id),60,321,240,21,14,white,true);
   string detail=active?(settings.Selected!=running?"RUNNING · Viewing "+NameFor(settings.Selected):"GAME RUNNING"):"NO GAME RUNNING";
   TextAt(g,detail,47,342,253,15,10,active?green:muted,true);
   if(!String.IsNullOrEmpty(id))HitBox(new RectangleF(4,320,296,38),()=>{if(settings.Selected!=id)Choose(id,false);SetTab("Overview");},"footer:game");
   DrawButton(g,settings.AutoFollow?"Follow: ON":"Follow: OFF",305,325,97,29,ToggleAutoFollow,settings.AutoFollow,"footer:follow");
   string note=padVisible?(padBrowser?"Y · App controls":"LB/RB · Tabs  ·  A · Select"):status;
   if(padVisible&&!String.IsNullOrEmpty(padFocusKey)&&padFocusKey.StartsWith("nav:",StringComparison.Ordinal))note=padFocusKey.Substring(4);
   TextAt(g,!String.IsNullOrEmpty(hoveredNavigation)?hoveredNavigation:tab,408,321,114,18,12,cyan,true);
   TextAt(g,note,408,339,114,17,10,muted);
   DrawButton(g,"iCUE Widgets",528,325,119,29,()=>SendEdgeMode(false),true);
   if(pendingUpdate!=null)DrawButton(g,installingUpdate?"Cancel update":"Update "+pendingUpdate.Tag,652,325,120,29,UpdateButton,true);
   DrawButton(g,full?"Window":"Fullscreen",777,325,87,29,ToggleFull,false,"footer:window");
   DrawButton(g,"×",869,325,44,29,CloseFromHeader,false,"footer:close");
   PaintSpotifyWidget(g,false);
   RectangleF clock=SpotifyFooterLayout.Clock(false);
   TextAt(g,DateTime.Now.ToString("h:mm tt"),clock.X,clock.Y,clock.Width,clock.Height,13,white,true,true);
  }
  void PaintClassicFooter(Graphics g){
   ArtworkScene.Chrome(g,new RectangleF(0,326,1280,34),bg,true);PaintThemeDivider(g,326);
   TextAt(g,padVisible?(padBrowser?"CONTROLLER · D-pad/stick browse  ·  A select  ·  LT/RT scroll  ·  X back  ·  B exit browser":"CONTROLLER · D-pad/stick move  ·  A select  ·  B back  ·  LB/RB tabs  ·  LT/RT cases"):status,18,332,496,23,11,padVisible?white:muted);
   TextAt(g,padVisible&&ActivePadBrowser()!=null?(padBrowser?"Y  App controls":"Y  Browser mode"):"F11  Fullscreen",519,332,115,23,11,muted,false,true);
   DrawButton(g,"iCUE Widgets",638,329,141,27,()=>SendEdgeMode(false),true);
   if(pendingUpdate!=null)DrawButton(g,installingUpdate?"Cancel update":"Update "+pendingUpdate.Tag,784,329,130,27,UpdateButton,true);
   PaintSpotifyWidget(g,true);
   RectangleF clock=SpotifyFooterLayout.Clock(true);
   TextAt(g,DateTime.Now.ToString("h:mm tt"),clock.X,clock.Y,clock.Width,clock.Height,15,white,true,true);
  }
  bool DamageInside(Rectangle clip,RectangleF area,int margin=0){
   return clip.Left>=Math.Floor(ox+area.Left*scale)-margin&&clip.Right<=Math.Ceiling(ox+area.Right*scale)+margin&&clip.Top>=Math.Floor(oy+area.Top*scale)-margin&&clip.Bottom<=Math.Ceiling(oy+area.Bottom*scale)+margin;
  }
  void PaintDashboard(PaintEventArgs e){
   Graphics g=e.Graphics;
   // Do not clear the entire WinForms back buffer during a partial wheel repaint.
   // Restrict the clear and all subsequent paints to the damaged device pixels.
   g.SetClip(e.ClipRectangle,CombineMode.Intersect);
   using(SolidBrush clear=new SolidBrush(bg))g.FillRectangle(clear,e.ClipRectangle);
   scale=StoreViewport.Scale(ClientSize);if(scale<=0)return;
   if(StoreActive){
    ox=0;oy=0;g.ScaleTransform(scale,scale);g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
    hits.Clear();PaintStore(g,ClientSize.Width/scale,ClientSize.Height/scale);PaintPadFocus(g);return;
   }
   ox=(ClientSize.Width-1280*scale)/2;oy=(ClientSize.Height-360*scale)/2;g.TranslateTransform(ox,oy);g.ScaleTransform(scale,scale);g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
   if(StartupOverlay){hits.Clear();PaintStartupOverlay(g);return;}
   // At idle the shimmer invalidates only the case panel; avoid repainting the rest
   // of the second-screen dashboard for every animated frame.
   Rectangle clip=e.ClipRectangle;DashboardDock dock=NavDock;RectangleF repaint=dock.Map(WheelRepaintArea),ap=dock.Map(AchievementPanelArea);
   bool canPartial=!startupReveal&&!storeFadeTimer.Enabled;
   RectangleF navClip=NavigationDamage;if(!navClip.IsEmpty)navClip.Inflate(2,2);
   if(canPartial&&!navClip.IsEmpty&&DamageInside(clip,navClip,1)){
    hits.RemoveAll(h=>h.Key!=null&&h.Key.StartsWith("nav:",StringComparison.Ordinal));
    PaintBackground(g,RectangleF.Intersect(navClip,new RectangleF(0,0,1280,360)));
    if(dock.IsLeft){RectangleF rail=dock.ChromeArea;using(var shade=new LinearGradientBrush(rail,Color.FromArgb(235,bg),Color.FromArgb(182,bg),0f))g.FillRectangle(shade,rail);Line(g,Mix(border,cyan,.24f),rail.Right-.5f,0,rail.Right-.5f,rail.Bottom);}
    else ArtworkScene.Chrome(g,new RectangleF(0,0,1280,55),bg,false);
    PaintNavigation(g);PaintPadFocus(g);return;
   }
   if(canPartial&&DamageInside(clip,dock.ChromeArea,1)){
    hits.RemoveAll(h=>dock.ChromeArea.Contains(h.Rect));
    PaintBackground(g,new RectangleF(0,0,1280,360));PaintDockChrome(g);PaintPadFocus(g);return;
   }
   RectangleF footer=RectangleF.FromLTRB(0,dock.Classic?326:DashboardDock.CompactFooterTop,1280,360);
   if(canPartial&&DamageInside(clip,footer,1)){
    hits.RemoveAll(h=>footer.Contains(h.Rect));PaintBackground(g,new RectangleF(0,0,1280,360));
    if(dock.Classic)PaintClassicFooter(g);else PaintCompactFooter(g);PaintPadFocus(g);return;
   }
   if(canPartial&&AchievementPanelVisible&&DamageInside(clip,ap,4)){
    hits.RemoveAll(h=>ap.Contains(h.Rect));PaintBackground(g,new RectangleF(0,0,1280,360));
    PaintBody(g,()=>{if(tab=="Overview"){Panel(g,16,64,392,250);PaintOverviewAchievements(g);}else PaintAchievements(g);});
    PaintPadFocus(g);return;
   }
   if(canPartial&&WheelShown&&DamageInside(clip,repaint,4)){
    hits.RemoveAll(h=>repaint.Contains(h.Rect));PaintBackground(g,new RectangleF(0,0,1280,360));
    PaintBody(g,()=>{if(LibraryWheel){Panel(g,16,64,1248,250);PaintLibraryCaseWheel(g);}else PaintWheel(g);});
    PaintPadFocus(g);return;
   }
   hits.Clear();
   PaintBackground(g,new RectangleF(0,0,1280,360));
   PaintDockChrome(g);
   PaintBody(g,()=>{if(tab=="Overview")PaintOverview(g);else if(tab=="Library")PaintLibrary(g);else if(tab=="Achievements")PaintAchievements(g);else if(tab=="Intel")PaintIntel(g);else if(tab=="Themes")PaintThemes(g);else PaintSettings(g);});
   if(dock.Classic)PaintClassicFooter(g);else PaintCompactFooter(g);
   PaintPadFocus(g);
   // Native WebView2 has its own HWND, so fade the AeroGuide chrome before
   // showing the browser; on return, hide it before fading the library in.
   if(storeFadeOpacity>0f)Fill(g,Color.FromArgb((int)Math.Round(storeFadeOpacity*255),bg),0,0,1280,360);
   if(startupReveal)Fill(g,MotionTiming.Opacity(bg,1-MotionTiming.Smooth(celebrationClock.Elapsed.TotalSeconds/StartupRevealSeconds)),0,0,1280,360);
  }
  readonly Dictionary<string,Bitmap> achievementIcons=new Dictionary<string,Bitmap>();
  readonly HashSet<string> achievementIconLoading=new HashSet<string>();
  readonly Dictionary<string,DateTime> iconRetry=new Dictionary<string,DateTime>();
  static string AchievementIconUrl(string url,string appId){
   Uri u;if(!Uri.TryCreate(url,UriKind.Absolute,out u)||!(u.Scheme=="http"||u.Scheme=="https")||!u.IsDefaultPort||!String.IsNullOrEmpty(u.UserInfo))return "";
   string host=u.IdnHost.ToLowerInvariant();
   bool steamHost=host=="steamstatic.com"||host.EndsWith(".steamstatic.com",StringComparison.Ordinal)||host=="steampowered.com"||host.EndsWith(".steampowered.com",StringComparison.Ordinal)||host=="steamcdn-a.akamaihd.net"||host=="steamcommunity-a.akamaihd.net";
   if(!steamHost||u.AbsolutePath.IndexOf("/apps/"+appId+"/",StringComparison.OrdinalIgnoreCase)<0)return "";
   UriBuilder b=new UriBuilder(u);b.Scheme="https";b.Port=-1;return b.Uri.AbsoluteUri;
  }
  Bitmap GetAchievementIcon(Achievement a){
   if(AchievementVisibility.Protected(a,settings.SpoilerSafe))return null;
   string url=AchievementIconUrl(a.Done?a.Icon:(!String.IsNullOrWhiteSpace(a.IconGray)?a.IconGray:a.Icon),settings.Selected);
   if(String.IsNullOrWhiteSpace(url))return null;
   Bitmap cached;if(achievementIcons.TryGetValue(url,out cached)&&cached!=null)return cached;
   DateTime retry;if(iconRetry.TryGetValue(url,out retry)&&DateTime.UtcNow<retry)return null;
   if(achievementIconLoading.Count>=4||achievementIconLoading.Contains(url))return null;
   achievementIconLoading.Add(url);
   ThreadPool.QueueUserWorkItem(_=>{
    Bitmap image=null;try{image=SteamArtwork.LoadAchievementIcon(url);}catch{}
    if(closing){if(image!=null)image.Dispose();return;}
    try{BeginInvoke((Action)(()=>{
     achievementIconLoading.Remove(url);if(closing){if(image!=null)image.Dispose();return;}
     if(achievementIcons.Count>=192){string old=achievementIcons.Keys.FirstOrDefault();if(old!=null){if(achievementIcons[old]!=null)achievementIcons[old].Dispose();achievementIcons.Remove(old);}}
     if(image!=null){achievementIcons[url]=image;iconRetry.Remove(url);}else iconRetry[url]=DateTime.UtcNow.AddMinutes(2);Invalidate();
    }));}catch{if(image!=null)image.Dispose();}
   });return null;
  }
  string AchievementTitle(Achievement a){return AchievementVisibility.Title(a,settings.SpoilerSafe);}
  string AchievementDetail(Achievement a){return AchievementVisibility.Detail(a,settings.SpoilerSafe);}
  string achievementPinNotice="";double achievementPinNoticeUntil=0;
  string AchievementPinNotice(string fallback){return AchievementNow<achievementPinNoticeUntil?achievementPinNotice:fallback;}
  void ToggleAchievementPin(Achievement a){
   var result=AchievementPinStore.Toggle(settings,settings.Selected,a.ApiName);
   int count=AchievementPinStore.Names(settings,settings.Selected).Count;
   achievementPinNotice=result==AchievementPinResult.Full?"3 pinned — unpin one first":result==AchievementPinResult.Invalid?"No Steam achievement ID":result==AchievementPinResult.Added?"Pinned achievement ("+count+"/3)":"Unpinned achievement ("+count+"/3)";
   achievementPinNoticeUntil=AchievementNow+4;status=achievementPinNotice;
   if(result==AchievementPinResult.Added||result==AchievementPinResult.Removed){ResetAchievementDropdown();Save();}
   InvalidateAchievementPanel();
  }
  void ToggleAchievementDetail(Achievement a){
   if(!AchievementPinStore.ValidName(a.ApiName))return;
   achievementAccordion.Toggle(a.ApiName,AchievementNow);achievementListReveal=AchievementListActive?achievementAccordion.Target:"";WakeAnimation();InvalidateAchievementPanel();
  }
  string AchievementFocus(Achievement a,string part){return "ach:"+settings.Selected+":"+a.ApiName+":"+part;}
  void PaintPinIcon(Graphics g,RectangleF area,bool pinned){
   Color ink=pinned?gold:muted;
   Rect(g,pinned?Mix(panel,gold,.22f):Mix(panel,cyan,.09f),area.X+2,area.Y+2,area.Width-4,area.Height-4,4);
   GraphicsState state=g.Save();try{
    g.TranslateTransform(area.X+area.Width/2,area.Y+area.Height/2);
    g.RotateTransform(34);
    using(var p=new Pen(ink,1.6f)){
     p.LineJoin=LineJoin.Round;p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;
     PointF[] cap={new PointF(-4,-7),new PointF(4,-7),new PointF(2.7f,-2),new PointF(5,1),new PointF(5,2),new PointF(-5,2),new PointF(-5,1),new PointF(-2.7f,-2)};
     if(pinned)using(var brush=new SolidBrush(ink))g.FillPolygon(brush,cap);
     g.DrawPolygon(p,cap);g.DrawLine(p,0,2,0,7);
    }
   }finally{g.Restore(state);}
  }
  void PaintAchievementRow(Graphics g,Achievement a,RectangleF row,bool pinned,float progress){
   Rect(g,Mix(panel,cyan,.055f+.09f*progress+(pinned ? .045f : 0f)),row.X,row.Y,row.Width,row.Height,5);
   float size=Math.Min(40,row.Height-4),ix=row.X+4,iy=row.Y+(row.Height-size)/2;
   Bitmap icon=GetAchievementIcon(a);
   Rect(g,a.Done?Color.FromArgb(34,63,50):Mix(panel,cyan,.15f),ix,iy,size,size,4);
   if(icon!=null){PaintArt(g,icon,ix,iy,size,size,false);Outline(g,a.Done?green:muted,ix,iy,size,size,4);}
   else TextAt(g,a.Done?"✓":AchievementVisibility.Protected(a,settings.SpoilerSafe)?"?":"○",ix,iy,size,size,15,a.Done?green:cyan,true,true);
   if(icon!=null&&a.Done){Rect(g,Color.FromArgb(20,55,36),ix+size-10,iy+size-10,10,10,3);TextAt(g,"✓",ix+size-10,iy+size-10,10,10,8,green,true,true);}
   RectangleF pin=AchievementDropdownLayout.Pin(row),toggle=AchievementDropdownLayout.Toggle(row);float tx=ix+size+6,tw=toggle.Right-tx-22;
   TextAt(g,AchievementTitle(a),tx,row.Y,tw,row.Height*.56f,12.5f,white,true);
   TextAt(g,a.Unavailable?"Waiting for Steam":a.Done?"Unlocked":"Locked",tx,row.Y+row.Height*.54f,tw,row.Height*.46f,9.5f,a.Done?green:muted);
   // Chevron rotates continuously with the dropdown opening.
   float cx=toggle.Right-11,cy=row.Y+row.Height/2,dy=3*(float)Math.Cos(progress*Math.PI);
   using(var caret=new Pen(Mix(muted,cyan,progress),1.35f)){caret.StartCap=LineCap.Round;caret.EndCap=LineCap.Round;caret.LineJoin=LineJoin.Round;g.DrawLines(caret,new[]{new PointF(cx-4,cy-dy/2),new PointF(cx,cy+dy/2),new PointF(cx+4,cy-dy/2)});}
   PaintPinIcon(g,pin,pinned);
   HitBox(toggle,()=>ToggleAchievementDetail(a),AchievementFocus(a,"detail"));
   HitBox(pin,()=>ToggleAchievementPin(a),AchievementFocus(a,"pin"));
  }
  List<string> DescriptionPages(string text,float width,float height){
   string cacheKey=width.ToString(CultureInfo.InvariantCulture)+"|"+height.ToString(CultureInfo.InvariantCulture)+"|"+text;
   List<string> pages;if(achievementTextCache.TryGetValue(cacheKey,out pages))return pages;
   pages=AchievementDescriptionPages.Split(text,width-14,height-8);
   if(pages.Count>1)pages=AchievementDescriptionPages.Split(text,width-14-AchievementDropdownLayout.PagerWidth,height-8);
   if(achievementTextCache.Count>=24)achievementTextCache.Clear();
   achievementTextCache[cacheKey]=pages;return pages;
  }
  void PaintAchievementDetail(Graphics g,Achievement a,AchievementDropdownLayout.Entry entry,bool compact){
   if(entry.Detail.Height<=.02f||entry.Progress<=0)return;
   float height=compact?AchievementDropdownLayout.CompactDetail:AchievementDropdownLayout.WideDetail;
   RectangleF full=new RectangleF(entry.Detail.X,entry.Detail.Y,entry.Detail.Width,height);
   List<string> pages=DescriptionPages(AchievementDetail(a),full.Width,height);
   int at;achievementDetailPage.TryGetValue(a.ApiName??"",out at);at=Math.Max(0,Math.Min(pages.Count-1,at));
   bool pager=pages.Count>1;
   GraphicsState saved=g.Save();try{
    // Reveal the description from the tapped achievement's bottom edge.
    // The next row is positioned below the revealed height, not drawn over it.
    g.SetClip(entry.Detail,CombineMode.Intersect);
    Rect(g,Mix(panel,cyan,.10f),full.X,full.Y-3,full.Width,full.Height+3,5);
    Fill(g,MotionTiming.Opacity(cyan,.5f),full.X+4,full.Y+3,1.1f,full.Height-6);
    float textWidth=full.Width-12-(pager?AchievementDropdownLayout.PagerWidth:0);
    TextAt(g,pages[at],full.X+8,full.Y+3,textWidth,full.Height-6,AchievementDropdownLayout.TextSize,MotionTiming.Opacity(white,Math.Min(1,entry.Progress*2)),false,false,true);
    if(pager&&entry.Progress>=1f){
     RectangleF prev=AchievementDropdownLayout.PreviousDetail(full),next=AchievementDropdownLayout.NextDetail(full);
     TextAt(g,(at+1)+"/"+pages.Count,full.Right-AchievementDropdownLayout.PagerWidth,full.Top,AchievementDropdownLayout.PagerWidth,10,9,muted,false,true);
     DrawButton(g,"‹",prev.X,prev.Y,prev.Width,prev.Height,()=>{achievementDetailPage[a.ApiName]=Math.Max(0,at-1);InvalidateAchievementPanel();},false,AchievementFocus(a,"prev"));
     DrawButton(g,"›",next.X,next.Y,next.Width,next.Height,()=>{achievementDetailPage[a.ApiName]=Math.Min(pages.Count-1,at+1);InvalidateAchievementPanel();},false,AchievementFocus(a,"next"));
    }
   }finally{g.Restore(saved);}
  }
  void PaintAchievementSection(Graphics g,IList<Achievement> entries,IList<string> pins,RectangleF area,bool compact){
   double now=AchievementNow;
   var layout=AchievementDropdownLayout.Rows(area,entries.Select(a=>achievementAccordion.Progress(a.ApiName,now)).ToList(),compact);
   GraphicsState saved=g.Save();try{
    g.SetClip(area,CombineMode.Intersect);
    for(int i=0;i<entries.Count;i++){
     Achievement a=entries[i];var position=layout[i];
     PaintAchievementRow(g,a,position.Row,AchievementPinStore.Contains(pins,a.ApiName),position.Progress);
     PaintAchievementDetail(g,a,position,compact);
    }
   }finally{g.Restore(saved);}
  }
  void PaintOverviewAchievements(Graphics g){
   DrawLabel(g,"STEAM ACHIEVEMENTS",30,75,230);
   List<Achievement> a;achievements.TryGetValue(settings.Selected??"",out a);string st;achievementStatus.TryGetValue(settings.Selected??"",out st);
   bool ready=SteamId(settings.Selected), connected=key!=""&&!String.IsNullOrEmpty(settings.SteamID);
   TextAt(g,connected?"AUTO SYNC":"NOT CONNECTED",250,75,144,20,10,connected?green:muted,true,true);
   if(a==null){
    EmptyAchievementList();
    string title=!ready?"Choose a Steam game":!connected?"Connect achievements":busyAch?"Syncing Steam…":"Waiting for Steam";
    TextAt(g,title,30,102,364,36,22,white,true);
    string detail=!ready?"Steam achievement progress appears here when a game with an App ID is selected.":!connected?"Connect your Steam account and personal Web API key once to sync unlocked achievements.":st??"Achievement data will refresh automatically.";
    TextAt(g,detail,30,142,364,70,14,muted,false,false,true);
    ArtworkPocket(g,SceneImage,30,215,364,49,0.17f);
    DrawButton(g,!ready?"Library":!connected?"Connect Steam":"Sync now",30,274,176,28,!ready?(Action)(()=>SetTab("Library")):!connected?(Action)AccountSetup:(Action)SyncAchievements,true);
    DrawButton(g,"Achievements",214,274,105,28,()=>SetTab("Achievements"));DrawButton(g,settings.AchievementListView?"List: ON":"List: OFF",325,274,69,28,ToggleAchievementList,settings.AchievementListView);return;
   }
   int done=a.Count(x=>x.Done),remaining=a.Count-done;string value=a.Count==0?"—":done.ToString();
   TextAt(g,value,30,98,76,43,36,cyan,true);TextAt(g,a.Count==0?"No achievements":"/ "+a.Count+" unlocked",108,108,220,26,15,white,true);
   TextAt(g,a.Count==0?"—":(done*100/a.Count)+"%",324,103,70,35,22,cyan,true,true);
   Bar(g,30,146,364,done,a.Count,cyan);
   var pins=AchievementPinStore.Names(settings,settings.Selected);
   var pinned=AchievementPinStore.Resolve(pins,a);
   var remainingRows=AchievementPinStore.Remaining(pins,a,"All");
   int capacity=AchievementPinStore.Limit-pinned.Count,pages=AchievementPinStore.PageCount(remainingRows.Count,capacity);
   overviewAchPage=Math.Max(0,Math.Min(overviewAchPage,pages-1));
   TextAt(g,AchievementPinNotice(st??(remaining+" remaining")),30,154,267,18,10,muted);
   TextAt(g,"PINNED "+pins.Count+"/3",303,154,91,18,10,pins.Count>0?gold:muted,true,true);
   var shown=settings.AchievementListView?pinned.Concat(remainingRows).ToList():pinned.Concat(remainingRows.Skip(overviewAchPage*capacity).Take(capacity)).ToList();
   if(shown.Count==0){EmptyAchievementList();TextAt(g,"Steam returned no achievements for this title.",30,175,364,35,14,muted,false,true,true);ArtworkPocket(g,SceneImage,30,213,364,65,0.18f);}
   else if(settings.AchievementListView)PaintAchievementScrolling(g,shown,pins,true);
   else PaintAchievementSection(g,shown,pins,AchievementDropdownLayout.Overview,true);
   DrawButton(g,"View all",30,291,90,28,()=>SetTab("Achievements"),true);
   DrawButton(g,"Sync",126,291,62,28,SyncAchievements);
   DrawButton(g,settings.AchievementListView?"List: ON":"List: OFF",194,291,72,28,ToggleAchievementList,settings.AchievementListView);
   if(settings.AchievementListView){
    DrawButton(g,"Top",272,291,57,28,()=>JumpAchievementList(false));
    DrawButton(g,"End",335,291,59,28,()=>JumpAchievementList(true));
   }else if(capacity>0&&pages>1){
    DrawButton(g,"‹",272,291,57,28,()=>{overviewAchPage=Math.Max(0,overviewAchPage-1);ResetAchievementDropdown();});
    DrawButton(g,"›",335,291,59,28,()=>{overviewAchPage=Math.Min(pages-1,overviewAchPage+1);ResetAchievementDropdown();});
   }else TextAt(g,pins.Count==3?"Tap a goal":"Tap a pin",272,291,122,28,10,muted,false,true);
   PaintAchievementCelebration(g);
  }
  void PaintOverview(Graphics g){
   Panel(g,16,64,392,250);PaintOverviewAchievements(g);PaintGuide(g);
   if(!guideExpanded)PaintWheel(g);
  }
  void PaintIntel(Graphics g){
   Panel(g,16,64,380,250);Panel(g,408,64,856,250);
   Profile p=Current;bool has=p!=null;
   DrawLabel(g,"GAME INTEL",30,75,340);
   Artwork art=CurrentArt;
   Rect(g,Mix(panel,cyan,0.10f),30,98,128,192,6);
   if(art!=null&&(art.Cover!=null||art.Hero!=null))PaintArt(g,art.Cover??art.Hero,30,98,128,192,art.Cover==null);
   else{TextAt(g,NameFor(settings.Selected),37,110,114,140,16,cyan,true,true,true);TextAt(g,"No cover art",33,253,122,25,11,muted,false,true);}
   Outline(g,Mix(border,cyan,0.35f),30,98,128,192,6);
   DrawLabel(g,"CURRENT SESSION",174,109,208);
   TextAt(g,running!=""&&settings.Selected==running?TimeText((long)(DateTime.Now-sessionStart).TotalSeconds):"—",174,129,208,43,29,cyan,true);
   DrawLabel(g,"TRACKED PLAYTIME",174,185,208);
   TextAt(g,has?TimeText(p.TrackedSeconds):"—",174,205,208,43,26,white,true);
   DrawLabel(g,"FIELD NOTES",422,75,400);
   string notes=has?(live!=null&&!String.IsNullOrWhiteSpace(live.Notes)?live.Notes:p.Notes):"";
   TextAt(g,String.IsNullOrWhiteSpace(notes)?"Save tips and reminders for this game.":notes,422,101,824,108,16,white,false,false,true);
   DrawButton(g,"Edit notes",422,222,145,34,EditNotes,true);
   DrawButton(g,"Steam guides",575,222,155,34,()=>OpenGuides(""));
   DrawButton(g,"Store page",738,222,162,34,()=>{if(RequireGame()&&SteamId(settings.Selected))Open("https://store.steampowered.com/app/"+settings.Selected+"/");});
   DrawButton(g,"Achievement guide",908,222,165,34,()=>OpenGuides("achievements"));
   DrawButton(g,"Achievement page",1081,222,169,34,OpenAchievementPage);
   DrawButton(g,"YouTube game guides",422,268,250,32,()=>{SetTab("Overview");GuideNavigate(GuideSearchUrl(GameGuideQuery()));},true);
   ArtworkPocket(g,SceneImage,682,264,568,38,0.12f);
  }
  List<Game> ownedGames=new List<Game>();
  Dictionary<string,Game> ownedById=new Dictionary<string,Game>(StringComparer.Ordinal);
  bool ownedLoading=false,ownedReady=false;
  DateTime ownedLastAttempt=DateTime.MinValue;
  string ownedNotice="";
  bool SteamAccountConnected{get{return !String.IsNullOrWhiteSpace(key)&&!String.IsNullOrWhiteSpace(settings.SteamID);}}
  List<Game> LibraryGames(){
   return SteamLibraryCatalog.Build(scan.Games,ownedGames,settings.Profiles.Select(pair=>new Game(pair.Key,pair.Value!=null&&!String.IsNullOrWhiteSpace(pair.Value.Name)?pair.Value.Name:pair.Key,"")),settings.LibraryAllGames,search);
  }
  void ClearOwnedLibrary(){
   ownedGames=new List<Game>();ownedById=new Dictionary<string,Game>(StringComparer.Ordinal);
   ownedReady=ownedLoading=false;ownedLastAttempt=DateTime.MinValue;ownedNotice="";libPage=0;
   RefreshWheelGames();Invalidate();
  }
  void RefreshOwnedLibrary(bool force){
   if(closing||!settings.LibraryAllGames||!SteamAccountConnected||ownedLoading)return;
   if(!force&&(DateTime.UtcNow-ownedLastAttempt).TotalMinutes<10)return;
   ownedLastAttempt=DateTime.UtcNow;ownedLoading=true;ownedNotice=ownedReady?"Refreshing Steam account library…":"Loading your Steam account library…";
   string account=settings.SteamID,secret=key;int generation=accountGeneration;Invalidate();
   ThreadPool.QueueUserWorkItem(_=>{
    List<Game> result=null;
    try{result=SteamLibraryCatalog.ParseOwned(GetJson(SteamLibraryCatalog.OwnedRequest(secret,account)));}catch{}
    if(closing)return;
    try{BeginInvoke((Action)(()=>{
     if(closing||generation!=accountGeneration)return;
     ownedLoading=false;
     if(result!=null){
      ownedGames=result;ownedById=result.ToDictionary(g=>g.Id,StringComparer.Ordinal);ownedReady=true;
      ownedNotice=result.Count.ToString("N0",CultureInfo.CurrentCulture)+" account games synced";
     }else ownedNotice=ownedReady?"Refresh failed · showing cached account games":"Steam library unavailable · check Game details privacy/key";
     RefreshWheelGames();EnsureWheelImages();Invalidate();
    }));}catch{}
   });
  }
  void SetLibraryScope(bool all){
   if(settings.LibraryAllGames==all){if(all)RefreshOwnedLibrary(false);return;}
   settings.LibraryAllGames=all;libPage=0;Save();RefreshWheelGames();EnsureWheelImages();
   if(all)RefreshOwnedLibrary(false);Invalidate();
  }
  void SetLibraryCases(bool cases){
   if(settings.LibraryCases==cases)return;
   if(!cases&&wheelCollectionIsLibrary&&WheelFocus!=null){
    string id=WheelFocus.Id;int index=LibraryGames().FindIndex(g=>g.Id==id);if(index>=0)libPage=index/10;
   }
   settings.LibraryCases=cases;Save();RefreshWheelGames();EnsureWheelImages();Invalidate();
  }
  void SetLibrarySearch(string value){
   search=value??"";libPage=0;RefreshWheelGames();EnsureWheelImages();Invalidate();
  }
  void RefreshLibrary(){
   StartScan();
   if(settings.LibraryAllGames){if(!SteamAccountConnected)AccountSetup();else RefreshOwnedLibrary(true);}
  }
  class LibraryTileArt {
   public Bitmap Raster;public bool Hero;public Artwork Source;public DateTime RetryAt,LastUse;
  }
  readonly Dictionary<string,LibraryTileArt> libraryTiles=new Dictionary<string,LibraryTileArt>(StringComparer.Ordinal);
  readonly HashSet<string> libraryTileLoading=new HashSet<string>(StringComparer.Ordinal);
  int libraryArtGeneration=0;
  void ClearLibraryTiles(){
   libraryArtGeneration++;foreach(LibraryTileArt a in libraryTiles.Values)if(a.Raster!=null)a.Raster.Dispose();libraryTiles.Clear();
  }
  void SaveLibraryTile(string id,Bitmap raster,bool hero,Artwork source){
   LibraryTileArt prior;
   if(libraryTiles.TryGetValue(id,out prior)){
    if((prior.Hero&&!hero)||(raster==null&&prior.Raster!=null)){if(raster!=null)raster.Dispose();prior.RetryAt=DateTime.UtcNow.AddMinutes(5);return;}
    if(prior.Raster!=null)prior.Raster.Dispose();
   }else if(libraryTiles.Count>=90){
    string old=libraryTiles.OrderBy(k=>k.Value.LastUse).First().Key;
    if(libraryTiles[old].Raster!=null)libraryTiles[old].Raster.Dispose();libraryTiles.Remove(old);
   }
   libraryTiles[id]=new LibraryTileArt(){Raster=raster,Hero=hero,Source=source,RetryAt=DateTime.UtcNow.AddMinutes(raster==null?2:5),LastUse=DateTime.UtcNow};
  }
  Bitmap GetLibraryTile(Game game){
   if(!SteamId(game.Id))return null;
   string id=game.Id;LibraryTileArt entry;libraryTiles.TryGetValue(id,out entry);
   Artwork art;
   if(artCache.TryGetValue(id,out art)&&art!=null&&(art.Hero!=null||art.Cover!=null)
    &&(entry==null||entry.Raster==null||entry.Source!=art&&(art.Hero!=null||!entry.Hero))){
    // If the main screen has this art, reuse the very same hero/cover instead of a duplicate download.
    Bitmap raster=null;try{raster=ArtworkScene.RenderLibraryTile(art.Hero,art.Cover,bg,settings.VividLevel);}catch{}
    if(raster!=null)SaveLibraryTile(id,raster,art.Hero!=null,art);
    libraryTiles.TryGetValue(id,out entry);
   }
   if(entry!=null)entry.LastUse=DateTime.UtcNow;
   // Lazily fill only the visible page, with three concurrent background jobs.
   // A cover-only or missing-art result retries for a hero later.
   if(!closing&&libraryTileLoading.Count<3&&!libraryTileLoading.Contains(id)&&!artLoading.Contains(id)
     &&(entry==null||(!entry.Hero&&DateTime.UtcNow>=entry.RetryAt))){
    libraryTileLoading.Add(id);string root=scan.Root;Color background=bg;int generation=libraryArtGeneration,grade=settings.VividLevel;
    ThreadPool.QueueUserWorkItem(_=>{
     Bitmap raster=null;bool hero=false;try{raster=SteamArtwork.LoadLibraryTile(root,id,background,out hero,grade);}catch{}if(raster==null)hero=false;
     if(closing){if(raster!=null)raster.Dispose();return;}
     try{BeginInvoke((Action)(()=>{
      libraryTileLoading.Remove(id);
      if(closing||generation!=libraryArtGeneration){if(raster!=null)raster.Dispose();if(!closing&&tab=="Library"&&!storeMode)Invalidate();return;}
      LibraryTileArt existing;if(libraryTiles.TryGetValue(id,out existing)&&existing.Source!=null&&existing.Hero){if(raster!=null)raster.Dispose();}
      else SaveLibraryTile(id,raster,hero,null);
      if(tab=="Library"&&!storeMode)Invalidate();
     }));}catch{if(raster!=null)raster.Dispose();}
    });
   }
   return entry==null?null:entry.Raster;
  }
  void PaintLibraryTile(Graphics g,Game game,float x,float y,bool selected){
   Rect(g,selected?Mix(panel,cyan,0.17f):ColorTranslator.FromHtml("#1A2936"),x,y,237,52,6);
   Bitmap tile=GetLibraryTile(game);
   if(tile!=null){
    GraphicsState saved=g.Save();
    try{using(GraphicsPath clip=Round(x,y,237,52,6)){g.SetClip(clip,CombineMode.Intersect);g.DrawImage(tile,new RectangleF(x,y,237,52),ArtworkScene.CoverSource(tile.Width,tile.Height,237*NavDock.ScaleX,52*NavDock.ScaleY),GraphicsUnit.Pixel);
    }}finally{g.Restore(saved);}
   }
   Outline(g,selected?cyan:border,x,y,237,52,6);
   // Unchanged text placement, size, selection border and hit target.
   TextAt(g,game.Name,x+9,y+3,220,25,14,white,true);
   string label=SteamLibraryCatalog.GameStatus(game,running);
   TextAt(g,label=="Running"?"RUNNING":label=="Installed"?"Installed · "+game.Id:label=="Not installed"?"Not installed · "+game.Id:label,x+9,y+28,220,19,11,label=="Running"?green:label=="Not installed"?gold:muted);
   HitBox(new RectangleF(x,y,237,52),()=>{Choose(game.Id,true);SetTab("Overview");});
  }
  void PaintLibrary(Graphics g){
   Panel(g,16,64,1248,250);
   DrawLabel(g,"STEAM LIBRARY",30,76,154);TextAt(g,settings.LibraryAllGames?"Account collection":"On this PC",30,97,154,20,12,muted);
   DrawButton(g,"Installed",192,77,104,34,()=>SetLibraryScope(false),!settings.LibraryAllGames);
   DrawButton(g,"All Games",302,77,110,34,()=>SetLibraryScope(true),settings.LibraryAllGames);
   DrawButton(g,"Tiles",418,77,76,34,()=>SetLibraryCases(false),!settings.LibraryCases);
   DrawButton(g,"Cases",500,77,84,34,()=>SetLibraryCases(true),settings.LibraryCases);
   DrawButton(g,"Steam Store",590,77,146,34,ToggleLibraryStore,true);
   DrawButton(g,"Search",742,77,100,34,()=>{string value=Prompt("Search library","Game name or App ID",search,false);if(value!=null)SetLibrarySearch(value);});
   DrawButton(g,"Add game",848,77,112,34,AddGame,true);
   DrawButton(g,settings.LibraryAllGames&&!SteamAccountConnected?"Connect Steam":settings.LibraryAllGames?"Refresh":"Rescan",966,77,124,34,RefreshLibrary,settings.LibraryAllGames&&!SteamAccountConnected);
   DrawButton(g,settings.AutoFollow?"Auto-follow: ON":"Auto-follow: OFF",1096,77,153,34,ToggleAutoFollow,settings.AutoFollow);
   List<Game> list=settings.LibraryCases?wheelGames:LibraryGames();
   libPage=Math.Max(0,Math.Min(libPage,Math.Max(0,(list.Count-1)/10)));
   string count=list.Count.ToString("N0")+" games"+(search==""?"":"  ·  Filter: "+search);
   TextAt(g,count,30,118,643,21,12,muted);
   if(search!="")DrawButton(g,"Clear filter",683,115,112,24,()=>SetLibrarySearch(""));
   if(settings.LibraryAllGames)TextAt(g,!SteamAccountConnected?"Connect Steam for uninstalled games":ownedNotice,802,118,447,21,11,ownedLoading?cyan:!ownedReady?gold:muted);
   if(settings.LibraryCases){PaintLibraryCaseWheel(g);return;}
   if(list.Count==0)TextAt(g,settings.LibraryAllGames&&!SteamAccountConnected?"Connect Steam to load your account library.":ownedLoading&&settings.LibraryAllGames?"Loading your Steam library…":"No games match this collection or search.",30,145,1200,90,17,white,false,true,true);
   for(int i=0;i<10&&libPage*10+i<list.Count;i++){
    Game gm=list[libPage*10+i];float x=30+(i%5)*245,y=146+(i/5)*60;bool selected=gm.Id==settings.Selected;
    PaintLibraryTile(g,gm,x,y,selected);
   }
   int shown=Math.Min(10,Math.Max(0,list.Count-libPage*10));
   if(shown>0)for(int row=0;row<2;row++){
    int occupied=Math.Max(0,Math.Min(5,shown-row*5));int remaining=5-occupied;
    if(remaining>0)ArtworkPocket(g,SceneImage,30+occupied*245,146+row*60,remaining*245-8,52,0.20f);
   }
   TextAt(g,"Page "+(libPage+1)+" / "+Math.Max(1,(list.Count+9)/10),30,276,200,25,12,muted);
   DrawButton(g,"‹ Previous",960,271,135,31,()=>{libPage=Math.Max(0,libPage-1);});DrawButton(g,"Next ›",1104,271,145,31,()=>{libPage++;});
  }
  void PaintAchievements(Graphics g){
   Panel(g,16,64,1248,250);DrawLabel(g,"STEAM ACHIEVEMENTS",30,76,260);
   List<Achievement> all;achievements.TryGetValue(settings.Selected??"",out all);string st;achievementStatus.TryGetValue(settings.Selected??"",out st);
   int done=all==null?0:all.Count(x=>x.Done);TextAt(g,all==null?"Not synced":all.Count==0?"No achievements reported":done+" / "+all.Count+" unlocked",30,101,455,35,24,white,true);
   DrawButton(g,settings.AchievementListView?"List view: ON":"List view: OFF",700,73,110,26,ToggleAchievementList,settings.AchievementListView);
   DrawButton(g,key==""?"Connect Steam":"Sync now",824,78,137,35,key==""?(Action)AccountSetup:(Action)SyncAchievements,true);DrawButton(g,"Account setup",969,78,137,35,AccountSetup);DrawButton(g,"Steam page",1114,78,135,35,OpenAchievementPage);
   if(all==null){EmptyAchievementList();bool hasArt=SceneImage!=null;TextAt(g,st??"Connect your Steam Web API key and SteamID64 to automatically sync achievement progress.",30,150,hasArt?635:1215,112,16,muted,false,true,true);if(hasArt)ArtworkPocket(g,SceneImage,685,135,564,165,0.16f);return;}
   string[] filters={"All","Locked","Unlocked"};for(int j=0;j<3;j++){string f=filters[j];DrawButton(g,f,510+j*100,102,94,30,()=>{filter=f;achPage=0;ResetAchievementDropdown();ResetAchievementScroll();},filter==f);}
   Bar(g,30,140,1219,done,all.Count,cyan);
   var pins=AchievementPinStore.Names(settings,settings.Selected);
   var pinned=AchievementPinStore.Resolve(pins,all);
   var a=AchievementPinStore.Remaining(pins,all,filter);
   int pages=AchievementPinStore.PageCount(a.Count,6);
   achPage=Math.Max(0,Math.Min(achPage,pages-1));
   TextAt(g,"PINNED "+pins.Count+"/3",30,149,280,18,11,pins.Count>0?gold:muted,true);
   TextAt(g,"BROWSE ACHIEVEMENTS",320,149,340,18,11,muted,true);
   TextAt(g,settings.AchievementListView?"Swipe or scroll · Tap for details · Pin to track":"Tap an achievement for details · Tap its pin to track",718,149,531,18,11,muted,false,true);
   if(pinned.Count>0)PaintAchievementSection(g,pinned,pins,AchievementDropdownLayout.Pinned,true);
   else{
    Rect(g,Mix(panel,cyan,.055f),30,170,280,116,5);
    TextAt(g,"Choose up to three goals",43,184,254,27,14,white,true,true);
    TextAt(g,"Tap a pin beside any achievement. Your goals stay here and on Overview.",43,212,254,54,11,muted,false,true,true);
   }
   if(a.Count==0){
    EmptyAchievementList();
    bool hasArt=SceneImage!=null;TextAt(g,all.Count==0?"Steam returned no achievements.":"No other achievements match this filter.",320,177,hasArt?438:929,95,15,muted,false,true,true);
    if(hasArt)ArtworkPocket(g,SceneImage,779,171,470,106,0.17f);
   }else if(settings.AchievementListView)PaintAchievementScrolling(g,a,pins,false);
   else{
    var page=a.Skip(achPage*6).Take(6).ToList();
    for(int col=0;col<3;col++){
     int column=col;
     var entries=page.Where((item,index)=>index%3==column).ToList();
     if(entries.Count>0)PaintAchievementSection(g,entries,pins,AchievementDropdownLayout.Browse(col),false);
    }
   }
   TextAt(g,AchievementPinNotice(st??""),30,291,695,28,11,muted);
   TextAt(g,settings.AchievementListView?AchievementScrollRange():"Page "+(achPage+1)+" / "+pages,735,291,210,28,12,muted);
   if(settings.AchievementListView){
    DrawButton(g,"↑ Top",960,291,135,28,()=>JumpAchievementList(false));
    DrawButton(g,"↓ Bottom",1104,291,145,28,()=>JumpAchievementList(true));
   }else{
    DrawButton(g,"‹ Previous",960,291,135,28,()=>{achPage=Math.Max(0,achPage-1);ResetAchievementDropdown();});
    DrawButton(g,"Next ›",1104,291,145,28,()=>{achPage=Math.Min(pages-1,achPage+1);ResetAchievementDropdown();});
   }
   PaintAchievementCelebration(g);
  }
  void ChangePanelTransparency(int value){
   int normalized=PanelAppearance.Normalize(value);if(normalized==settings.PanelTransparency)return;
   settings.PanelTransparency=normalized;Save();Invalidate();
  }
  void PaintThemes(Graphics g){
   Panel(g,16,64,722,250);Panel(g,750,64,514,250);
   DrawLabel(g,"THEMES",30,76,110);DrawLabel(g,"NAVIGATION",150,76,89);
   DrawButton(g,"Top",241,69,82,24,()=>ChangeNavigation(DashboardDock.Top,settings.NavigationHidden),!NavDock.IsLeft);
   DrawButton(g,"Left",329,69,82,24,()=>ChangeNavigation(DashboardDock.Left,settings.NavigationHidden),NavDock.IsLeft);
   DrawButton(g,settings.NavigationHidden?"Show nav":"Hide nav",417,69,120,24,ToggleNavigation,settings.NavigationHidden);
   DrawButton(g,settings.StartupLogoEnabled?"Startup logo: ON":"Startup logo: OFF",544,69,179,24,()=>{settings.StartupLogoEnabled=!settings.StartupLogoEnabled;Save();Invalidate();},settings.StartupLogoEnabled);
   TextAt(g,"Choose a game-colored fade or an animated UI theme.",30,95,695,22,13,muted);
   for(int i=0;i<ThemePalette.Names.Length+MotionTheme.Modes.Length;i++){
    bool animated=i>=ThemePalette.Names.Length;string value=animated?MotionTheme.Modes[i-ThemePalette.Names.Length]:ThemePalette.Colors[i];
    string name=animated?MotionTheme.Name(value):ThemePalette.Names[i];bool selected=animated?settings.AnimatedTheme==value:!AnimatedStyle&&settings.ThemeColor==value;
    float x=30+(i%5)*139,y=124+(i/5)*59;
    Rect(g,selected?Mix(panel,cyan,0.18f):Mix(panel,bg,0.2f),x,y,132,50,6);
    Color sample=animated?MotionTheme.Accent(value,selected?themePhase:0):ThemePalette.Fade(value);
    Outline(g,selected?cyan:animated?Mix(border,sample,.40f):border,x,y,132,50,6);
    RectangleF swatch=new RectangleF(x+7,y+7,31,36);
    if(animated){GraphicsState saved=g.Save();try{using(GraphicsPath path=Round(swatch.X,swatch.Y,swatch.Width,swatch.Height,5)){g.SetClip(path,CombineMode.Intersect);MotionTheme.PaintSwatch(g,swatch,value,selected?themePhase:0);}}finally{g.Restore(saved);}}
    else Rect(g,sample,swatch.X,swatch.Y,swatch.Width,swatch.Height,5);
    Outline(g,Mix(sample,white,.3f),swatch.X,swatch.Y,swatch.Width,swatch.Height,5);
    TextAt(g,name+(selected&&!animated?" ✓":""),x+44,y+(animated?3:4),84,animated?25:42,12,selected?cyan:white,true);
    if(animated)TextAt(g,"Animated",x+44,y+25,84,17,10,muted);
    HitBox(new RectangleF(x,y,132,50),()=>{if(animated)ChangeMotionTheme(value);else ChangeBackgroundTheme(value);});
   }
   DrawLabel(g,"COLOR GRADE  ·  HDR-STYLE SDR",392,237,320);
   DrawButton(g,"Custom color…",30,258,172,34,PickBackgroundTheme,true);
   DrawButton(g,"Restore default",208,258,173,34,()=>{ChangeBackgroundTheme(ThemePalette.DefaultHex);ChangePanelTransparency(PanelAppearance.DefaultTransparency);});
   for(int i=0;i<3;i++){int level=i;DrawButton(g,VividColor.Name(level),392+111*i,258,105,34,()=>ChangeVivid(level),settings.VividLevel==level);}
   DrawLabel(g,"LIVE PREVIEW",764,76,260);DrawButton(g,settings.Celebrations?"Update confetti: ON":"Update confetti: OFF",1080,69,169,24,()=>{settings.Celebrations=!settings.Celebrations;Save();Invalidate();},settings.Celebrations);
   RectangleF preview=new RectangleF(764,96,486,100);
   Rect(g,bg,preview.X,preview.Y,preview.Width,preview.Height,6);
   EnsurePanorama();
   if(panorama!=null){GraphicsState saved=g.Save();using(GraphicsPath path=Round(preview.X,preview.Y,preview.Width,preview.Height,6)){g.SetClip(path,CombineMode.Intersect);g.DrawImage(panorama,preview);if(AnimatedStyle)PaintThemeAmbient(g,preview);}g.Restore(saved);}
   else if(AnimatedStyle)PaintThemeAmbient(g,preview);
   // Sample the actual artwork with the same fill used by every dashboard panel.
   PaintPanelFill(g,new RectangleF(778,107,220,78),5);
   PanelBorder(g,Mix(border,cyan,AnimatedStyle ? .43f : .22f),new RectangleF(778,107,220,78),5);
   TextAt(g,NameFor(settings.Selected),790,115,196,26,15,white,true);
   TextAt(g,"Panel preview",790,142,196,20,12,muted);Bar(g,790,169,194,3,5,cyan);
   Outline(g,Mix(border,cyan,0.26f),preview.X,preview.Y,preview.Width,preview.Height,6);
   DrawLabel(g,"PANEL TRANSPARENCY",764,205,155);
   DrawButton(g,"−",926,201,34,29,()=>ChangePanelTransparency(settings.PanelTransparency-5));
   const float trackX=972,trackWidth=176;
   Rect(g,Mix(panel,white,0.13f),trackX,213,trackWidth,5,2);
   float position=trackX+trackWidth*settings.PanelTransparency/PanelAppearance.MaxTransparency;
   if(position>trackX)Rect(g,cyan,trackX,213,position-trackX,5,2);
   Rect(g,white,position-5,208,10,15,4);
   for(int i=0;i<=4;i++){int value=i*PanelAppearance.MaxTransparency/4;float center=trackX+trackWidth*i/4;float left=Math.Max(trackX-9,center-22),right=Math.Min(trackX+trackWidth+9,center+22);HitBox(new RectangleF(left,201,right-left,29),()=>ChangePanelTransparency(value));}
   TextAt(g,settings.PanelTransparency+"%",1160,201,43,29,13,white,true,true);
   DrawButton(g,"+",1215,201,34,29,()=>ChangePanelTransparency(settings.PanelTransparency+5));
   if(AnimatedStyle){
    Rect(g,cyan,765,239,24,19,3);TextAt(g,MotionTheme.Name(settings.AnimatedTheme)+"  ·  "+ThemePalette.Hex(bg),797,236,453,24,12,white,true);
    DrawButton(g,settings.ThemeMotionEnabled?"Animation: ON":"Animation: PAUSED",764,268,234,31,ToggleThemeMotion,settings.ThemeMotionEnabled);
    DrawButton(g,"Use static color",1005,268,244,31,()=>ChangeMotionTheme(MotionTheme.Off));
    return;
   }
   Color chosen=ThemePalette.Choice(settings.ThemeColor);
   Rect(g,chosen,765,239,24,19,3);Outline(g,Mix(bg,white,0.45f),765,239,24,19,3);
   TextAt(g,settings.ThemeColor+"  ·  Fade tone "+ThemePalette.Hex(bg),797,236,453,24,12,white,true);
   int[] values={chosen.R,chosen.G,chosen.B};string[] channels={"R","G","B"};
   for(int i=0;i<3;i++){
    int channel=i;float x=764+i*165;
    DrawButton(g,"−",x,268,38,31,()=>AdjustBackgroundTheme(channel,-16));
    TextAt(g,channels[i]+" "+values[i],x+39,268,77,31,13,white,true,true);
    DrawButton(g,"+",x+117,268,38,31,()=>AdjustBackgroundTheme(channel,16));
   }
  }
  void PaintSettings(Graphics g){
   Panel(g,16,64,604,250);Panel(g,632,64,632,250);DrawLabel(g,"DISPLAY & BEHAVIOR",30,76,300);
   DrawButton(g,"iCUE shortcut",434,71,170,27,()=>ConfigureEdgeShortcut());
   TextAt(g,"Display: "+settings.Display,30,101,380,29,16,white,true);DrawButton(g,"Choose display",434,101,170,29,ChooseDisplay,true);
   TextAt(g,"Keep dashboard above other windows",30,136,360,28,14,white);DrawButton(g,settings.Topmost?"ON":"OFF",434,136,170,28,()=>{settings.Topmost=!settings.Topmost;TopMost=!widgetHandoff&&settings.Topmost;RefreshFullscreen();Save();},settings.Topmost);
   TextAt(g,"Follow the running Steam game",30,169,360,28,14,white);DrawButton(g,settings.AutoFollow?"ON":"OFF",434,169,170,28,ToggleAutoFollow,settings.AutoFollow);
   TextAt(g,"Hide secret achievement spoilers",30,202,360,28,14,white);DrawButton(g,settings.SpoilerSafe?"ON":"OFF",434,202,170,28,()=>{settings.SpoilerSafe=!settings.SpoilerSafe;ResetAchievementDropdown();Save();},settings.SpoilerSafe);
   TextAt(g,"Controller navigation (XInput)",30,235,380,28,14,white);DrawButton(g,settings.ControllerEnabled?(padConnected?"ON · Connected":"ON"):"OFF",434,235,170,28,TogglePad,settings.ControllerEnabled);
   DrawButton(g,"Open data folder",30,273,220,28,()=>{Directory.CreateDirectory(Store.Root);Open(Store.Root);});
   DrawButton(g,"Retry missing artwork",260,273,344,28,()=>{SteamArtwork.RetryMetadata();wheelRetry.Clear();artRetry.Clear();iconRetry.Clear();ClearLibraryTiles();status="Retrying missing Steam artwork…";EnsureArtwork();SetTab("Overview");},true);
   DrawLabel(g,"DATA SOURCES",646,76,300);TextAt(g,"Steam account",646,103,350,25,17,white,true);TextAt(g,"Auto-refresh for selected Steam games. Key stays on this PC.",646,130,590,26,13,muted);
   DrawButton(g,"Set account",646,159,200,32,AccountSetup,true);DrawButton(g,"Forget key",854,159,170,32,ForgetKey);DrawButton(g,"Get API key",1032,159,218,32,()=>Open("https://steamcommunity.com/dev/apikey"));
   TextAt(g,"YouTube guide lookup",646,204,320,25,17,white,true);TextAt(g,"Search for guides when a running Steam game changes.",646,229,590,20,13,muted);
   DrawButton(g,settings.AutoGuide?"Auto lookup: ON":"Auto lookup: OFF",646,269,218,32,ToggleAutoGuide,settings.AutoGuide);
   DrawButton(g,settings.AutoUpdate?"Auto check: ON":"Auto check: OFF",874,269,174,32,ToggleAutoUpdates,settings.AutoUpdate);
   DrawButton(g,installingUpdate?"Cancel download":checkingUpdate?"Checking…":pendingUpdate!=null?"Install "+pendingUpdate.Tag:"Check updates",1058,269,192,32,UpdateButton,pendingUpdate!=null);
   TextAt(g,"v"+ReleaseUpdater.Current+"  ·  "+updateMessage,646,251,602,16,10,muted);
  }
  string Prompt(string title,string label,string value,bool multi,bool secret=false){
   using(Form f=new Form()){f.Text=title;f.StartPosition=FormStartPosition.CenterParent;f.Size=new Size(620,multi?360:210);f.FormBorderStyle=FormBorderStyle.FixedDialog;f.MinimizeBox=false;f.MaximizeBox=false;f.BackColor=panel;f.ForeColor=white;f.TopMost=TopMost;f.Font=new Font("Segoe UI",11);
    Label l=new Label(){Text=label,Left=18,Top=16,Width=566,Height=44,ForeColor=muted};f.Controls.Add(l);
    TextBox input=new TextBox(){Text=value??"",Left=18,Top=65,Width=566,Height=multi?192:30,Multiline=multi,ScrollBars=multi?ScrollBars.Vertical:ScrollBars.None,BackColor=bg,ForeColor=white,BorderStyle=BorderStyle.FixedSingle,UseSystemPasswordChar=secret};f.Controls.Add(input);
    Button ok=DialogButton(title=="Search YouTube"?"Search":"Save",458,multi?269:108,126,36);ok.DialogResult=DialogResult.OK;f.Controls.Add(ok);Button cancel=DialogButton("Cancel",324,multi?269:108,126,36);cancel.DialogResult=DialogResult.Cancel;f.Controls.Add(cancel);
    f.AcceptButton=ok;f.CancelButton=cancel;f.ActiveControl=input;input.SelectAll();return f.ShowDialog(this)==DialogResult.OK?input.Text:null;
   }
  }
  Button DialogButton(string t,int x,int y,int w,int h){return new Button(){Text=t,Left=x,Top=y,Width=w,Height=h,FlatStyle=FlatStyle.Flat,BackColor=ColorTranslator.FromHtml("#213644"),ForeColor=white,Font=new Font("Segoe UI",10,FontStyle.Bold)};}
  bool RequireGame(){if(Current!=null)return true;status="Choose a game first.";SetTab("Library");return false;}
  void EditNotes(){if(!RequireGame())return;string s=Prompt("Field notes","Tips, reminders, routes and guide links",Current.Notes,true);if(s!=null){Current.Notes=s;Save();}}
  void AddGame(){
   string id=Prompt("Add a Steam game","Steam App ID (digits at the end of its Store URL). Leave blank for custom.", "",false);if(id==null)return;id=id.Trim();
   if(id!=""&&!SteamId(id)){MessageBox.Show(this,"Use a numeric Steam App ID, or leave it blank.");return;}
   if(id=="" )id="manual-"+Guid.NewGuid().ToString("N");
   string name=Prompt("Game name","Title to display",NameFor(id)=="No game selected"?"":NameFor(id),false);if(String.IsNullOrWhiteSpace(name))return;
   ProfileFor(id).Name=name.Trim();if(!scan.Games.Any(g=>g.Id==id))settings.LibraryAllGames=true;Choose(id,true);SetTab("Overview");
  }
  void ChooseDisplay(){
   using(Form f=new Form()){f.Text="Choose the XENEON EDGE";f.Size=new Size(560,350);f.StartPosition=FormStartPosition.CenterParent;f.BackColor=panel;f.ForeColor=white;f.Font=new Font("Segoe UI",11);f.TopMost=TopMost;
    Screen[] displays=Screen.AllScreens;ListBox box=new ListBox(){Left=16,Top=16,Width=510,Height=220,BackColor=bg,ForeColor=white};
    foreach(Screen screen in displays)box.Items.Add(screen.DeviceName+"  ·  "+screen.Bounds.Width+" × "+screen.Bounds.Height+(screen.Primary?"  (Primary)":"")+(screen.Bounds.Width==2560&&screen.Bounds.Height==720?"  ·  EDGE size":""));
    box.SelectedIndex=Math.Max(0,Array.FindIndex(displays,s=>s.DeviceName==settings.Display));f.Controls.Add(box);Button ok=DialogButton("Use display",354,245,172,38);ok.DialogResult=DialogResult.OK;f.Controls.Add(ok);f.AcceptButton=ok;
    if(f.ShowDialog(this)==DialogResult.OK&&box.SelectedIndex>=0){settings.Display=displays[box.SelectedIndex].DeviceName;SelectDisplay();Save();Invalidate();}
   }
  }
  void Open(string url){try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}catch(Exception e){status="Could not open: "+e.Message;}}
  void OpenGuides(string term){
   if(!RequireGame())return;string id=settings.Selected;
   if(SteamId(id)){
    string url="https://steamcommunity.com/app/"+id+"/guides/";
    if(!String.IsNullOrWhiteSpace(term))url+="?searchText="+Uri.EscapeDataString(term);
    Open(url);
   }else{Open("https://www.google.com/search?q="+Uri.EscapeDataString(NameFor(id)+" "+term+" game guide"));}
   status="Opened guide in your default browser.";
  }
  void OpenAchievementPage(){
   if(!RequireGame()||!SteamId(settings.Selected))return;
   if(!String.IsNullOrWhiteSpace(settings.SteamID))Open("https://steamcommunity.com/profiles/"+settings.SteamID+"/stats/"+settings.Selected+"/?tab=achievements");
   else Open("https://steamcommunity.com/stats/"+settings.Selected+"/achievements/");
  }
  void ForgetKey(){
   accountGeneration++;achievementSyncing.Clear();key="";ClearOwnedLibrary();try{if(File.Exists(Store.KeyPath))File.Delete(Store.KeyPath);}catch{MessageBox.Show(this,"Could not remove the encrypted key file. Delete steam-key.dpapi from your AeroGuide data folder to forget it permanently.");}attempts.Clear();achievementStatus.Clear();achievements.Clear();ResetLocalAchievements();schemas.Clear();achievementUnlocks.Clear();ClearAchievementCelebration();ResetAchievementDropdown();ResetAchievementScroll();Save();status="Steam API key and session achievement data cleared.";Invalidate();
  }
  void AccountSetup(){
   string suggested=String.IsNullOrWhiteSpace(settings.SteamID)?Steam.DetectSteamId():settings.SteamID;
   string id=Prompt("Steam account","SteamID64 (17 digits). The local signed-in Steam account is suggested when available.",suggested,false);if(id==null)return;
   id=id.Trim();if(!Regex.IsMatch(id,@"^\d{17}$")){MessageBox.Show(this,"Enter the 17-digit SteamID64.");return;}
   string k=Prompt("Steam Web API key","Your own personal key from steamcommunity.com/dev/apikey. This is not your Steam password.",key,false,true);if(k==null)return;
   k=k.Trim();
   if(k!=""&&!Regex.IsMatch(k,@"^[A-Fa-f0-9]{32}$")){MessageBox.Show(this,"Enter a 32-character hexadecimal Steam Web API key.");return;}
   accountGeneration++;achievementSyncing.Clear();attempts.Clear();achievementStatus.Clear();achievements.Clear();ResetLocalAchievements();schemas.Clear();achievementUnlocks.Clear();ClearAchievementCelebration();ResetAchievementDropdown();ResetAchievementScroll();
   settings.SteamID=id;key=k;ClearOwnedLibrary();try{if(File.Exists(Store.KeyPath))File.Delete(Store.KeyPath);}catch{MessageBox.Show(this,"Could not remove the old encrypted key file. Check your AeroGuide data folder.");}
   if(key!=""&&MessageBox.Show(this,"Remember this key on this Windows account? It will be encrypted with Windows Data Protection. Choose No to keep it only until AeroGuide closes.","Remember Steam connection",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes){
    try{Directory.CreateDirectory(Store.Root);File.WriteAllBytes(Store.KeyPath,ProtectedData.Protect(Encoding.UTF8.GetBytes(key),null,DataProtectionScope.CurrentUser));}catch{MessageBox.Show(this,"Could not remember encrypted key. It will only be used in this session.");}
   }
   Save();status=key==""?"Steam ID saved; no key set.":"Steam account connected. Achievement sync will start automatically.";MaybeSync(true);if(tab=="Library"&&settings.LibraryAllGames)RefreshOwnedLibrary(true);Invalidate();
  }
  void SyncAchievements(){
   if(!RequireGame()||!SteamId(settings.Selected)){status="Select a game with a Steam App ID.";return;}
   if(key==""||String.IsNullOrEmpty(settings.SteamID)){AccountSetup();return;}
   if(busyAch){status="Achievement sync already running.";return;}
   MaybeSync(true);
  }
  static Dictionary<string,object> GetJson(string url){
   ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
   HttpWebRequest req=(HttpWebRequest)WebRequest.Create(url);req.Method="GET";req.Timeout=12000;req.ReadWriteTimeout=12000;req.AllowAutoRedirect=false;req.UserAgent="AeroGuide/5.0";
   using(WebResponse resp=req.GetResponse())using(StreamReader reader=new StreamReader(resp.GetResponseStream()))return Store.Json().Deserialize<Dictionary<string,object>>(reader.ReadToEnd());
  }
  static string Field(Dictionary<string,object> d,string name){object o;return d!=null&&d.TryGetValue(name,out o)&&o!=null?Convert.ToString(o,CultureInfo.InvariantCulture):"";}
  static Dictionary<string,object> Dict(Dictionary<string,object> d,string name){object o;return d!=null&&d.TryGetValue(name,out o)?o as Dictionary<string,object>:null;}
  static IEnumerable<Dictionary<string,object>> ArrayField(Dictionary<string,object> d,string name){
   object o;if(d==null||!d.TryGetValue(name,out o)||!(o is System.Collections.IEnumerable)||o is string)yield break;
   foreach(object obj in (System.Collections.IEnumerable)o){var item=obj as Dictionary<string,object>;if(item!=null)yield return item;}
  }
  static Dictionary<string,Achievement> GetSchema(string id,string k){
   var result=new Dictionary<string,Achievement>(StringComparer.OrdinalIgnoreCase);
   string url="https://api.steampowered.com/ISteamUserStats/GetSchemaForGame/v2/?key="+Uri.EscapeDataString(k)+"&appid="+Uri.EscapeDataString(id)+"&l=english";
   var stats=Dict(Dict(GetJson(url),"game"),"availableGameStats");
   foreach(var item in ArrayField(stats,"achievements")){
    string api=Field(item,"name");if(String.IsNullOrEmpty(api))continue;
    result[api]=new Achievement(){ApiName=api,Name=Field(item,"displayName"),Detail=Field(item,"description"),Icon=Field(item,"icon"),IconGray=Field(item,"icongray"),Hidden=Field(item,"hidden")=="1"||Field(item,"hidden").Equals("true",StringComparison.OrdinalIgnoreCase),HiddenKnown=item.ContainsKey("hidden")};
   }
   return result;
  }
  void MaybeSync(bool force){
   string id=settings.Selected??"";if(achievementSyncing.Contains(id)||achievementSyncing.Count>=3||closing||!SteamId(id)||key==""||String.IsNullOrEmpty(settings.SteamID))return;
   DateTime last;int cadence=AchievementUnlockTracker.Cadence(running==id,AchievementPanelVisible);
   if(!force&&attempts.TryGetValue(id,out last)&&(DateTime.UtcNow-last).TotalSeconds<cadence)return;
   attempts[id]=DateTime.UtcNow;string k=key,sid=settings.SteamID;int generation=accountGeneration;achievementSyncing.Add(id);achievementStatus[id]="Syncing Steam…";Invalidate();
   Dictionary<string,Achievement> knownSchema;schemas.TryGetValue(id,out knownSchema);
   ThreadPool.QueueUserWorkItem(_=>{
    List<Achievement> result=null,reported=null;string msg="";var schema=knownSchema;
    try{
     string url="https://api.steampowered.com/ISteamUserStats/GetPlayerAchievements/v1/?key="+Uri.EscapeDataString(k)+"&steamid="+Uri.EscapeDataString(sid)+"&appid="+Uri.EscapeDataString(id)+"&l=english";
     var player=Dict(GetJson(url),"playerstats");
     if(player==null||(player.ContainsKey("success")&&!Convert.ToBoolean(player["success"])))throw new Exception("Steam did not return achievements.");
     // Fetch game metadata once per session. It provides names, descriptions and secret flags.
     if(schema==null){try{schema=GetSchema(id,k);}catch{schema=null;}}
     result=new List<Achievement>();reported=new List<Achievement>();
     foreach(var item in ArrayField(player,"achievements")){
      string api=Field(item,"apiname");Achievement meta=null;if(schema!=null)schema.TryGetValue(api,out meta);
      string name=Field(item,"name"),detail=Field(item,"description");
      if(meta!=null){if(!String.IsNullOrWhiteSpace(meta.Name))name=meta.Name;if(!String.IsNullOrWhiteSpace(meta.Detail))detail=meta.Detail;}
      long unlockTime;Int64.TryParse(Field(item,"unlocktime"),NumberStyles.None,CultureInfo.InvariantCulture,out unlockTime);
      string achieved=Field(item,"achieved");bool unlocked=achieved=="1"||achieved.Equals("true",StringComparison.OrdinalIgnoreCase);
      var parsed=new Achievement(){ApiName=api,Name=String.IsNullOrWhiteSpace(name)?api:name,Detail=detail,Done=unlocked,UnlockTime=unlocked?unlockTime:0,Icon=meta==null?Field(item,"icon"):meta.Icon,IconGray=meta==null?Field(item,"icongray"):meta.IconGray,Hidden=meta!=null&&meta.Hidden,HiddenKnown=meta!=null&&meta.HiddenKnown};
      result.Add(parsed);
      if(unlocked||achieved=="0"||achieved.Equals("false",StringComparison.OrdinalIgnoreCase))reported.Add(parsed);
     }
     // The schema is the complete achievement catalog. Merge entries missing
     // from a successful explicit player achievement list as not unlocked.
     if(schema!=null&&player.ContainsKey("achievements")){
      HashSet<string> seen=new HashSet<string>(result.Select(x=>x.ApiName),StringComparer.OrdinalIgnoreCase);
      foreach(var m in schema.Values)if(!seen.Contains(m.ApiName))result.Add(new Achievement(){ApiName=m.ApiName,Name=m.Name,Detail=m.Detail,Done=false,Icon=m.Icon,IconGray=m.IconGray,Hidden=m.Hidden,HiddenKnown=m.HiddenKnown});
     }
     result=result.OrderBy(x=>x.Done).ThenBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
     msg=result.Count==0?"Steam returned no achievements.":"Synced "+DateTime.Now.ToString("h:mm tt")+" • "+result.Count(x=>!x.Done)+" remaining";
    }catch{result=null;reported=null;msg="Couldn't sync Steam. Check key, game details privacy and game support.";}
    if(closing)return;
    try{BeginInvoke((Action)(()=>{if(generation!=accountGeneration){MaybeSync(false);return;}achievementSyncing.Remove(id);
     if(result!=null){
      cloudAchievements[id]=result;if(schema!=null)schemas[id]=schema;
      List<Achievement> merged=MergeAchievementView(id);
      PresentNewAchievements(id,achievementUnlocks.Observe(id,reported),merged);
      msg=merged.Count==0?"Steam returned no achievements.":(localAchievements.ContainsKey(id)?"Local + Steam synced ":"Synced ")+DateTime.Now.ToString("h:mm tt")+" • "+merged.Count(x=>!x.Done)+" remaining";
     }
     else if(localAchievements.ContainsKey(id))msg="Steam API unavailable · local cache retained";
     else if(achievements.ContainsKey(id))msg="Sync failed · showing last successful result";
     achievementStatus[id]=msg;
     if(settings.Selected==id)status=msg;
     Invalidate();if(settings.Selected!=id)MaybeSync(false);
    }));}catch{}
   });
  }
 }
}
