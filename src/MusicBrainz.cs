using System.Net.Http;
using System.Text.Json;
using System.Text;
using System.Globalization;
namespace Catalog;
public record ArtistChoice(string Name,string Id,string Disambiguation);
public record AlbumChoice(string Title,string Id,string Date,string Country,string Status,int Tracks);
public record TrackChoice(string Title,string Artist,string Album,int Year,int Track,string RecordingId,string ReleaseId,string ArtistId,int Disc);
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
 public MusicBrainz(){http.DefaultRequestHeaders.UserAgent.ParseAdd("MusicCatalogStudio/1.1.0 (https://github.com/combatengineer88/MusicCatalogStudio)");}
 static string S(JsonElement e,string k)=>e.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
 static int N(JsonElement e,string k)=>e.TryGetProperty(k,out var v)&&v.TryGetInt32(out var n)?n:0;
 static IEnumerable<JsonElement> A(JsonElement e,string k)=>e.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.Array?v.EnumerateArray().ToArray():[];
 static string Escape(string s)=>s.Replace("\\","\\\\").Replace("\"","\\\"");
 static string Credit(JsonElement e)=>string.Concat(A(e,"artist-credit").Select(x=>S(x,"name")+S(x,"joinphrase")));
 static string ArtistId(JsonElement e)=>A(e,"artist-credit").Select(x=>x.TryGetProperty("artist",out var ar)?S(ar,"id"):"").FirstOrDefault()??"";
 static int Year(string s)=>s.Length>=4&&int.TryParse(s[..4],out var y)?y:0;
 async Task<JsonElement> Get(string path,CancellationToken ct){await gate.WaitAsync(ct);try{var wait=next-DateTime.UtcNow;if(wait>TimeSpan.Zero)await Task.Delay(wait,ct);next=DateTime.UtcNow.AddMilliseconds(1100);using var res=await http.GetAsync("https://musicbrainz.org/ws/2/"+path+(path.Contains('?')?"&":"?")+"fmt=json",ct);res.EnsureSuccessStatusCode();using var j=JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));return j.RootElement.Clone();}finally{gate.Release();}}
 public async Task<List<ArtistChoice>> Artists(string name,CancellationToken ct){var j=await Get("artist/?query="+Uri.EscapeDataString("artist:\""+Escape(name)+"\"")+"&limit=20",ct);return A(j,"artists").Select(a=>new ArtistChoice(S(a,"name"),S(a,"id"),S(a,"disambiguation"))).ToList();}
 public async Task<List<AlbumChoice>> Albums(string artist,CancellationToken ct){var list=new List<AlbumChoice>();for(int offset=0;;offset+=100){var j=await Get($"release-group?artist={Uri.EscapeDataString(artist)}&type=album&limit=100&offset={offset}",ct);var page=A(j,"release-groups").ToList();foreach(var r in page){if(S(r,"primary-type")!="Album"||A(r,"secondary-types").Any())continue;var date=S(r,"first-release-date");if(date.Length<4||Year(date)>DateTime.Today.Year||string.CompareOrdinal(date,DateTime.Today.ToString("yyyy-MM-dd"))>0)continue;list.Add(new(S(r,"title"),S(r,"id"),date,"","Release group",0));}if(page.Count<100)break;}return list;}
 public async Task<List<AlbumChoice>> Editions(string group,CancellationToken ct){var list=new List<AlbumChoice>();for(int offset=0;;offset+=100){var j=await Get($"release?release-group={Uri.EscapeDataString(group)}&status=official&limit=100&offset={offset}",ct);var page=A(j,"releases").ToList();foreach(var r in page)if(S(r,"status")=="Official")list.Add(new(S(r,"title"),S(r,"id"),S(r,"date"),S(r,"country"),S(r,"status"),N(r,"track-count")));if(page.Count<100)break;}return list.OrderBy(x=>x.Date).ToList();}
 public async Task<List<TrackChoice>> Tracks(string release,CancellationToken ct){var j=await Get("release/"+Uri.EscapeDataString(release)+"?inc=recordings+artist-credits",ct);var list=new List<TrackChoice>();foreach(var m in A(j,"media"))foreach(var t in A(m,"tracks")){if(!t.TryGetProperty("recording",out var r))continue;var artist=Credit(t);if(artist=="")artist=Credit(r);if(artist=="")artist=Credit(j);var id=ArtistId(t);if(id=="")id=ArtistId(r);if(id=="")id=ArtistId(j);var title=S(t,"title");if(title=="")title=S(r,"title");list.Add(new(title,artist,S(j,"title"),Year(S(j,"date")),N(t,"position"),S(r,"id"),S(j,"id"),id,N(m,"position")));}return list;}
 public async Task<List<TrackChoice>> Search(Item i,CancellationToken ct){var q="recording:\""+Escape(i.Title)+"\""+(i.Artist==""?"":" AND artist:\""+Escape(i.Artist)+"\"")+(i.Album==""?"":" AND release:\""+Escape(i.Album)+"\"");var j=await Get("recording/?query="+Uri.EscapeDataString(q)+"&limit=15",ct);var list=new List<TrackChoice>();foreach(var r in A(j,"recordings")){var releases=A(r,"releases").ToList();foreach(var a in releases.Take(8))list.Add(new(S(r,"title"),Credit(r),S(a,"title"),Year(S(a,"date")),0,S(r,"id"),S(a,"id"),ArtistId(r),0));if(releases.Count==0)list.Add(new(S(r,"title"),Credit(r),"",0,0,S(r,"id"),"",ArtistId(r),0));}return list;}
}
