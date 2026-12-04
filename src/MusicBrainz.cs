using System.Net.Http;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text;
using System.Globalization;
namespace Catalog;
public record ArtistChoice(string Name,string Id,string Disambiguation){public override string ToString()=>Name+(Disambiguation==""?"":" — "+Disambiguation)+" ("+Id+")";}
public record AlbumChoice(string Title,string Id,string Date,string Country,string Status,int Tracks){public override string ToString()=>$"{Title} • {Date} • {Country} • {Tracks} tracks";}
public record TrackChoice(string Title,string Artist,string Album,int Year,int Track,string RecordingId,string ReleaseId,string ArtistId,int Disc){public override string ToString()=>$"{Title} — {Artist} — {Album} ({Year})";}
public record Completion(string Name,string Scope,int Owned,int Total){public int Missing=>Total-Owned;public double Percent=>Total>0?100.0*Owned/Total:0;public string Display=>$"{Owned}/{Total} • {Percent:0.0}%";}
public record MissingTitle(string Title,string Detail);
public static class MusicMatch{
 public static string Norm(string s)=>new string(s.Normalize(NormalizationForm.FormD).Where(c=>char.IsLetterOrDigit(c)).Select(char.ToLowerInvariant).ToArray());
 public static bool Same(string a,string b)=>Norm(a)==Norm(b)&&Norm(a)!="";
 public static bool Track(Item i,TrackChoice t)=>i.Available&&Same(i.Title,t.Title)&&Same(i.Artist,t.Artist)&&Same(i.Album,t.Album);
}
public sealed class MusicBrainz{
 readonly HttpClient http=new(){Timeout=TimeSpan.FromSeconds(45)};
 readonly SemaphoreSlim gate=new(1,1);
 DateTime next=DateTime.MinValue;
 public MusicBrainz(){http.DefaultRequestHeaders.UserAgent.ParseAdd("MusicCatalogStudio/1.2.0 (https://github.com/combatengineer88/MusicCatalogStudio)");}
 static string S(JsonElement e,string k)=>e.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
 static int N(JsonElement e,string k)=>e.TryGetProperty(k,out var v)&&v.TryGetInt32(out var n)?n:0;
 static IEnumerable<JsonElement> A(JsonElement e,string k)=>e.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.Array?v.EnumerateArray().ToArray():[];
 static string Escape(string s)=>s.Replace("\\","\\\\").Replace("\"","\\\"");
 static string Credit(JsonElement e)=>string.Concat(A(e,"artist-credit").Select(x=>S(x,"name")+S(x,"joinphrase")));
 static string ArtistId(JsonElement e)=>A(e,"artist-credit").Select(x=>x.TryGetProperty("artist",out var ar)?S(ar,"id"):"").FirstOrDefault()??"";
 static int Year(string s)=>s.Length>=4&&int.TryParse(s[..4],out var y)?y:0;
 readonly string cacheDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MusicCatalogStudio","MusicBrainzCache");
 public Action<string>? Report{get;set;}
 public bool UsedStaleCache{get;private set;}
 public void ResetCacheNotice()=>UsedStaleCache=false;
 async Task<JsonElement> Get(string path,CancellationToken ct){
 await gate.WaitAsync(ct);try{
 Directory.CreateDirectory(cacheDir);var file=Path.Combine(cacheDir,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path)))+".json");
 JsonElement? cached=null;try{if(File.Exists(file)){using var doc=JsonDocument.Parse(await File.ReadAllTextAsync(file,ct));cached=doc.RootElement.Clone();if(DateTime.UtcNow-File.GetLastWriteTimeUtc(file)<TimeSpan.FromDays(7))return cached.Value;}}catch(JsonException){}catch(IOException){}
 Exception? last=null;
 for(int attempt=0;attempt<4;attempt++){ct.ThrowIfCancellationRequested();var wait=next-DateTime.UtcNow;if(wait>TimeSpan.Zero)await Task.Delay(wait,ct);next=DateTime.UtcNow.AddMilliseconds(1500);
 TimeSpan delay=TimeSpan.FromSeconds(3*Math.Pow(2,attempt));
 try{using var res=await http.GetAsync("https://musicbrainz.org/ws/2/"+path+(path.Contains('?')?"&":"?")+"fmt=json",ct);
 if(res.IsSuccessStatusCode){var raw=await res.Content.ReadAsStringAsync(ct);using var doc=JsonDocument.Parse(raw);try{await File.WriteAllTextAsync(file,raw,ct);}catch(IOException){}return doc.RootElement.Clone();}
 var code=(int)res.StatusCode;if(code!=429&&code!=502&&code!=503&&code!=504)res.EnsureSuccessStatusCode();
 last=new HttpRequestException("MusicBrainz temporarily unavailable (HTTP "+code+")",null,res.StatusCode);
 var retry=res.Headers.RetryAfter;if(retry?.Delta is TimeSpan d&&d>delay)delay=d;else if(retry?.Date is DateTimeOffset date&&date-DateTimeOffset.UtcNow>delay)delay=date-DateTimeOffset.UtcNow;
 }catch(HttpRequestException e) when(e.StatusCode==null){last=e;}catch(TaskCanceledException e) when(!ct.IsCancellationRequested){last=e;}
 if(attempt==3)break;Report?.Invoke($"MusicBrainz busy — retry {attempt+1}/3 in {Math.Ceiling(delay.TotalSeconds)} seconds");await Task.Delay(delay,ct);}
 if(cached.HasValue){UsedStaleCache=true;Report?.Invoke("MusicBrainz unavailable — using older cached information.");return cached.Value;}
 throw new IOException("MusicBrainz is temporarily unavailable. Retry later; no missing titles were inferred from this failure.",last);
 }finally{gate.Release();}}
 public async Task<List<ArtistChoice>> Artists(string name,CancellationToken ct){var j=await Get("artist/?query="+Uri.EscapeDataString("artist:\""+Escape(name)+"\"")+"&limit=20",ct);return A(j,"artists").Select(a=>new ArtistChoice(S(a,"name"),S(a,"id"),S(a,"disambiguation"))).ToList();}
 public async Task<List<AlbumChoice>> Albums(string artist,CancellationToken ct){var list=new List<AlbumChoice>();for(int offset=0;;offset+=100){var j=await Get($"release-group?artist={Uri.EscapeDataString(artist)}&type=album&limit=100&offset={offset}",ct);var page=A(j,"release-groups").ToList();foreach(var r in page){if(S(r,"primary-type")!="Album"||A(r,"secondary-types").Any())continue;var date=S(r,"first-release-date");if(date.Length<4||Year(date)>DateTime.Today.Year||string.CompareOrdinal(date,DateTime.Today.ToString("yyyy-MM-dd"))>0)continue;list.Add(new(S(r,"title"),S(r,"id"),date,"","Release group",0));}if(page.Count<100)break;}return list;}
 public async Task<List<AlbumChoice>> Editions(string group,CancellationToken ct){var list=new List<AlbumChoice>();for(int offset=0;;offset+=100){var j=await Get($"release?release-group={Uri.EscapeDataString(group)}&status=official&limit=100&offset={offset}",ct);var page=A(j,"releases").ToList();foreach(var r in page)if(S(r,"status")=="Official")list.Add(new(S(r,"title"),S(r,"id"),S(r,"date"),S(r,"country"),S(r,"status"),N(r,"track-count")));if(page.Count<100)break;}return list.OrderBy(x=>x.Date).ToList();}
 public async Task<List<TrackChoice>> Tracks(string release,CancellationToken ct){var j=await Get("release/"+Uri.EscapeDataString(release)+"?inc=recordings+artist-credits",ct);var list=new List<TrackChoice>();foreach(var m in A(j,"media"))foreach(var t in A(m,"tracks")){if(!t.TryGetProperty("recording",out var r))continue;var artist=Credit(t);if(artist=="")artist=Credit(r);if(artist=="")artist=Credit(j);var id=ArtistId(t);if(id=="")id=ArtistId(r);if(id=="")id=ArtistId(j);var title=S(t,"title");if(title=="")title=S(r,"title");list.Add(new(title,artist,S(j,"title"),Year(S(j,"date")),N(t,"position"),S(r,"id"),S(j,"id"),id,N(m,"position")));}return list;}
 public async Task<List<TrackChoice>> Search(Item i,CancellationToken ct){var q="recording:\""+Escape(i.Title)+"\""+(i.Artist==""?"":" AND artist:\""+Escape(i.Artist)+"\"")+(i.Album==""?"":" AND release:\""+Escape(i.Album)+"\"");var j=await Get("recording/?query="+Uri.EscapeDataString(q)+"&limit=15",ct);var list=new List<TrackChoice>();foreach(var r in A(j,"recordings")){var releases=A(r,"releases").ToList();foreach(var a in releases.Take(8))list.Add(new(S(r,"title"),Credit(r),S(a,"title"),Year(S(a,"date")),0,S(r,"id"),S(a,"id"),ArtistId(r),0));if(releases.Count==0)list.Add(new(S(r,"title"),Credit(r),"",0,0,S(r,"id"),"",ArtistId(r),0));}return list;}
}

public record LibraryCheck(string Artist,string Album,string Scope,int? Owned,int? Total,string Status,List<MissingTitle> Missing){public double Percent=>Total is >0?100.0*(Owned??0)/Total.Value:0;public string Completion=>Total is >0?$"{Owned}/{Total} • {Percent:0.0}%":"Unknown";}
public static class LibraryMatching{
 public static List<MissingTitle> MissingTracks(IEnumerable<Item> local,IEnumerable<TrackChoice> expected){var rows=local.Where(i=>i.Available).ToList();var used=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var missing=new List<MissingTitle>();foreach(var t in expected){var match=rows.FirstOrDefault(i=>!used.Contains(i.Path)&&(i.Track==0||i.Track==t.Track)&&(i.Disc==0||i.Disc==t.Disc)&&((!string.IsNullOrEmpty(i.RecordingId)&&i.RecordingId==t.RecordingId&&MusicMatch.Same(i.Album,t.Album))||MusicMatch.Track(i,t)));if(match==null)missing.Add(new(t.Title,$"Disc {t.Disc} • Track {t.Track} • {t.Artist}"));else used.Add(match.Path);}return missing;}
 public static ArtistChoice? ExactArtist(IEnumerable<ArtistChoice> options,string name){var exact=options.Where(a=>MusicMatch.Same(a.Name,name)).GroupBy(a=>a.Id).Select(g=>g.First()).ToList();return exact.Count==1?exact[0]:null;}
}
