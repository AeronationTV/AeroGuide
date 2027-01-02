using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media.Control;

namespace AeroGuide {
 // Spotify's own Windows media session only: never global media keystrokes,
 // the foreground session, or a browser's unrelated playback.
 internal enum SpotifyCommand { Previous,PlayPause,Next }
 internal enum SpotifyAction { None,Previous,Toggle,Play,Pause,Next }
 sealed class SpotifyPlayback {
  internal readonly bool Playing,Previous,Toggle,Play,Pause,Next;
  internal SpotifyPlayback(bool playing,bool previous,bool toggle,bool play,bool pause,bool next){
   Playing=playing;Previous=previous;Toggle=toggle;Play=play;Pause=pause;Next=next;
  }
  internal SpotifyAction ActionFor(SpotifyCommand command){
   if(command==SpotifyCommand.Previous)return Previous?SpotifyAction.Previous:SpotifyAction.None;
   if(command==SpotifyCommand.Next)return Next?SpotifyAction.Next:SpotifyAction.None;
   if(Toggle)return SpotifyAction.Toggle;
   return Playing?(Pause?SpotifyAction.Pause:SpotifyAction.None):(Play?SpotifyAction.Play:SpotifyAction.None);
  }
 }
 sealed class SpotifyTrack {
  internal readonly string Title,Artist;
  internal SpotifyTrack(string title,string artist){Title=Clean(title);Artist=Clean(artist);}
  static string Clean(string value){
   string text=Regex.Replace(value??"",@"[\x00-\x1f\x7f]"," ").Trim();
   return text.Length<=250?text:text.Substring(0,250);
  }
 }
 sealed class SpotifySnapshot {
  internal readonly bool Available;
  internal readonly string Title,Artist,Notice;
  internal readonly SpotifyPlayback Playback;
  internal SpotifySnapshot(bool available,SpotifyTrack track,SpotifyPlayback playback,string notice=""){
   Available=available;Title=track==null?"":track.Title;Artist=track==null?"":track.Artist;
   Playback=playback??new SpotifyPlayback(false,false,false,false,false,false);Notice=notice??"";
  }
  internal static SpotifySnapshot Offline(string notice="Open desktop app"){return new SpotifySnapshot(false,null,null,notice);}
  internal bool Can(SpotifyCommand c){return Available&&Playback.ActionFor(c)!=SpotifyAction.None;}
  internal bool Same(SpotifySnapshot other){
   return other!=null&&Available==other.Available&&Title==other.Title&&Artist==other.Artist&&Notice==other.Notice&&Playback.Playing==other.Playback.Playing&&
    Can(SpotifyCommand.Previous)==other.Can(SpotifyCommand.Previous)&&Can(SpotifyCommand.PlayPause)==other.Can(SpotifyCommand.PlayPause)&&Can(SpotifyCommand.Next)==other.Can(SpotifyCommand.Next);
  }
 }
 static class SpotifyIdentity {
  internal static bool Matches(string source){
   string id=(source??"").Trim();
   if(id.Equals("Spotify.exe",StringComparison.OrdinalIgnoreCase)||id.Equals("Spotify",StringComparison.OrdinalIgnoreCase)||id.Equals("SpotifyAB.SpotifyMusic",StringComparison.OrdinalIgnoreCase))return true;
   // Official Store package family. The part after ! is the application ID.
   const string family="SpotifyAB.SpotifyMusic_zpdnekdrzrea0";
   if(id.Equals(family,StringComparison.OrdinalIgnoreCase)||id.StartsWith(family+"!",StringComparison.OrdinalIgnoreCase))return true;
   // Unpackaged clients may expose the executable's full install path.
   return id.Length>3&&Char.IsLetter(id[0])&&id[1]==':'&&id[2]=='\\'&&id.EndsWith(@"\Spotify\Spotify.exe",StringComparison.OrdinalIgnoreCase);
  }
 }
 interface ISpotifyMediaSession {
  string Source{get;}
  SpotifyPlayback ReadPlayback();
  Task<SpotifyTrack> ReadTrack(CancellationToken token);
  Task<bool> Send(SpotifyAction action,CancellationToken token);
 }
 interface ISpotifyMediaProvider {
  Task<IList<ISpotifyMediaSession>> Sessions(CancellationToken token);
  void Reset();
 }
 sealed class WindowsSpotifyProvider:ISpotifyMediaProvider {
  GlobalSystemMediaTransportControlsSessionManager manager;
  sealed class Session:ISpotifyMediaSession {
   readonly GlobalSystemMediaTransportControlsSession session;
   internal Session(GlobalSystemMediaTransportControlsSession value){session=value;}
   public string Source{get{return session.SourceAppUserModelId;}}
   public SpotifyPlayback ReadPlayback(){
    var info=session.GetPlaybackInfo();var controls=info==null?null:info.Controls;
    return new SpotifyPlayback(info!=null&&info.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
     controls!=null&&controls.IsPreviousEnabled,controls!=null&&controls.IsPlayPauseToggleEnabled,controls!=null&&controls.IsPlayEnabled,controls!=null&&controls.IsPauseEnabled,controls!=null&&controls.IsNextEnabled);
   }
   public async Task<SpotifyTrack> ReadTrack(CancellationToken token){
    var track=await session.TryGetMediaPropertiesAsync().AsTask(token).ConfigureAwait(false);
    return track==null?new SpotifyTrack("",""):new SpotifyTrack(track.Title,track.Artist);
   }
   public async Task<bool> Send(SpotifyAction action,CancellationToken token){
    token.ThrowIfCancellationRequested();
    if(!SpotifyIdentity.Matches(Source))return false;
    switch(action){
     case SpotifyAction.Previous:return await session.TrySkipPreviousAsync().AsTask(token).ConfigureAwait(false);
     case SpotifyAction.Toggle:return await session.TryTogglePlayPauseAsync().AsTask(token).ConfigureAwait(false);
     case SpotifyAction.Play:return await session.TryPlayAsync().AsTask(token).ConfigureAwait(false);
     case SpotifyAction.Pause:return await session.TryPauseAsync().AsTask(token).ConfigureAwait(false);
     case SpotifyAction.Next:return await session.TrySkipNextAsync().AsTask(token).ConfigureAwait(false);
     default:return false;
    }
   }
  }
  public async Task<IList<ISpotifyMediaSession>> Sessions(CancellationToken token){
   token.ThrowIfCancellationRequested();
   if(manager==null)manager=await GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask(token).ConfigureAwait(false);
   var result=new List<ISpotifyMediaSession>();
   if(manager!=null)foreach(var session in manager.GetSessions()){
    // Other apps are discarded before reading track/playback data.
    try{if(SpotifyIdentity.Matches(session.SourceAppUserModelId))result.Add(new Session(session));}catch{}
   }
   return result;
  }
  public void Reset(){manager=null;}
 }
 sealed class SpotifyMediaService {
  readonly ISpotifyMediaProvider provider;
  internal SpotifyMediaService(ISpotifyMediaProvider provider){this.provider=provider;}
  // Always enumerate again before dispatch. Never send to a stale or
  // arbitrarily foreground media session if Spotify closes.
  internal async Task<SpotifySnapshot> Refresh(SpotifyCommand? command,CancellationToken token){
   try{
    var sessions=await provider.Sessions(token).ConfigureAwait(false);
    ISpotifyMediaSession chosen=null;SpotifyPlayback playback=null;
    foreach(var session in sessions){
     token.ThrowIfCancellationRequested();
     try{
      if(!SpotifyIdentity.Matches(session.Source))continue;
      var state=session.ReadPlayback();if(state==null)continue;
      if(chosen==null||!playback.Playing&&state.Playing){chosen=session;playback=state;}
     }catch{}
    }
    if(chosen==null)return SpotifySnapshot.Offline();
    string notice="";
    if(command.HasValue){
     var action=playback.ActionFor(command.Value);
     if(action!=SpotifyAction.None){
      token.ThrowIfCancellationRequested();
      if(!SpotifyIdentity.Matches(chosen.Source)||!await chosen.Send(action,token).ConfigureAwait(false))notice="Command unavailable";
     }
    }
    SpotifyTrack track;
    try{track=await chosen.ReadTrack(token).ConfigureAwait(false);}catch(OperationCanceledException){throw;}catch{track=new SpotifyTrack("","");}
    token.ThrowIfCancellationRequested();
    return new SpotifySnapshot(true,track,chosen.ReadPlayback(),notice);
   }catch(OperationCanceledException){provider.Reset();return SpotifySnapshot.Offline("Session unavailable");}
    catch{provider.Reset();return SpotifySnapshot.Offline("Session unavailable");}
  }
 }
 static class SpotifyFooterLayout {
  internal static RectangleF Frame(bool classic){return new RectangleF(920,classic?329:325,218,classic?27:29);}
  internal static RectangleF Info(bool classic){RectangleF r=Frame(classic);return new RectangleF(r.X+5,r.Y+1,109,r.Height-2);}
  internal static RectangleF Control(bool classic,SpotifyCommand command){
   RectangleF r=Frame(classic);int i=command==SpotifyCommand.Previous?0:command==SpotifyCommand.PlayPause?1:2;
   return new RectangleF(r.X+116+i*33,r.Y,30,r.Height);
  }
  internal static RectangleF Clock(bool classic){return new RectangleF(1145,classic?330:325,125,classic?26:29);}
 }
 static class SpotifyGlyph {
  internal static void Draw(Graphics g,RectangleF box,SpotifyCommand command,bool playing,Color color){
   float cx=box.X+box.Width/2,cy=box.Y+box.Height/2;
   using(Brush b=new SolidBrush(color)){
    if(command==SpotifyCommand.PlayPause&&playing){
     g.FillRectangle(b,cx-5.5f,cy-6.7f,3.6f,13.4f);g.FillRectangle(b,cx+1.9f,cy-6.7f,3.6f,13.4f);
    }else if(command==SpotifyCommand.PlayPause){
     g.FillPolygon(b,new[]{new PointF(cx-4.7f,cy-7),new PointF(cx+7,cy),new PointF(cx-4.7f,cy+7)});
    }else{
     float sign=command==SpotifyCommand.Next?1:-1;
     g.FillPolygon(b,new[]{new PointF(cx-sign*6,cy-6),new PointF(cx+sign*4.5f,cy),new PointF(cx-sign*6,cy+6)});
     g.FillRectangle(b,cx+sign*5.5f-1.2f,cy-6.5f,2.4f,13f);
    }
   }
  }
 }
}
