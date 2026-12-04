using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Catalog;
public sealed class Providers{
 readonly MusicBrainz mb=new();
 readonly HttpClient http=new(){Timeout=TimeSpan.FromSeconds(18)};
 readonly Dictionary<string,DateTime> blocked=new();
 readonly Dictionary<string,DateTime> next=new();
 public string Preferred{get;set;}="Automatic";
 public string Token{get;set;}="";
 public Action<string>? Report{get;set;}
 public bool UsedStaleCache=>mb.UsedStaleCache;
 public void ResetCacheNotice(){mb.ResetCacheNotice();mb.Report=s=>Report?.Invoke(s);}
 public Providers(){http.DefaultRequestHeaders.UserAgent.ParseAdd("MusicCatalogStudio/1.3.0 (+https://github.com/combatengineer88/MusicCatalogStudio)");}
 static string S(JsonElement e,string key)=>e.TryGetProperty(key,out var v)?v.ValueKind==JsonValueKind.String?v.GetString()??"":v.ValueKind==JsonValueKind.Number?v.GetRawText():"":"";
 static int N(JsonElement e,string key)=>int.TryParse(S(e,key),out var n)?n:0;
 static IEnumerable<JsonElement> A(JsonElement e,string key)=>e.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.Array?v.EnumerateArray().ToArray():[];
 static string E(string s)=>Uri.EscapeDataString(s);
 static string Kind(string id)=>id.StartsWith("apple:")?"iTunes":id.StartsWith("discogs:")?"Discogs":"MusicBrainz";
 static string Raw(string id)=>id.Contains(':')?id[(id.LastIndexOf(':')+1)..]:id;
 public static string Source(string id)=>Kind(id);
 static int Year(string s)=>s.Length>=4&&int.TryParse(s[..4],out var y)?y:0;
 IEnumerable<string> Order(){if(Preferred!="Automatic"){if(Preferred!="Discogs"||Token.Length>0)yield return Preferred;yield break;}if(Token.Length>0)yield return "Discogs";yield return "iTunes";yield return "MusicBrainz";}
 async Task<JsonElement> Get(string provider,string url,CancellationToken ct){
 if(next.TryGetValue(provider,out var time)&&time>DateTime.UtcNow)await Task.Delay(time-DateTime.UtcNow,ct);
 next[provider]=DateTime.UtcNow.AddMilliseconds(provider=="iTunes"?3300:1500);
 using var request=new HttpRequestMessage(HttpMethod.Get,url);
 if(provider=="Discogs"&&Token.Length>0)request.Headers.TryAddWithoutValidation("Authorization","Discogs token="+Token);
 using var response=await http.SendAsync(request,ct);
 if(!response.IsSuccessStatusCode){var retry=response.Headers.RetryAfter;var delay=retry?.Delta??(retry?.Date is DateTimeOffset dt?dt-DateTimeOffset.UtcNow:TimeSpan.FromMinutes(5));if(delay<TimeSpan.FromSeconds(30))delay=TimeSpan.FromSeconds(30);if((int)response.StatusCode is 429 or 503 or 502 or 504)blocked[provider]=DateTime.UtcNow+delay;throw new HttpRequestException(provider+" HTTP "+(int)response.StatusCode);}
 using var j=JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));return j.RootElement.Clone();
 }
 bool Available(string provider)=>!blocked.TryGetValue(provider,out var t)||t<=DateTime.UtcNow;
 async Task<List<T>> TrySources<T>(Func<string,Task<List<T>>> action,CancellationToken ct){
 var errors=new List<string>();bool succeeded=false;
 foreach(var provider in Order()){ct.ThrowIfCancellationRequested();if(!Available(provider)){errors.Add(provider+" cooling down");continue;}try{Report?.Invoke("Searching "+provider+"…");var r=await action(provider);succeeded=true;if(r.Count>0)return r;}catch(OperationCanceledException) when(ct.IsCancellationRequested){throw;}catch(Exception ex){errors.Add(provider+": "+ex.Message);if(!blocked.ContainsKey(provider)||blocked[provider]<DateTime.UtcNow)blocked[provider]=DateTime.UtcNow.AddMinutes(2);Report?.Invoke(provider+" unavailable — trying next provider.");}}
 if(!succeeded)throw new IOException("Online providers unavailable: "+string.Join("; ",errors));return [];
 }
 async Task<JsonElement> Apple(string path,CancellationToken ct)=>await Get("iTunes","https://itunes.apple.com/"+path+"&country=US",ct);
 async Task<JsonElement> Disc(string path,CancellationToken ct)=>await Get("Discogs","https://api.discogs.com/"+path,ct);
 async Task<List<ArtistChoice>> FindArtists(string provider,string name,CancellationToken ct){
 if(provider=="MusicBrainz")return await mb.Artists(name,ct);
 if(provider=="iTunes"){var j=await Apple("search?term="+E(name)+"&entity=musicArtist&media=music&limit=25",ct);return A(j,"results").Where(x=>S(x,"artistId")!="").Select(x=>new ArtistChoice(S(x,"artistName"),"apple:"+S(x,"artistId"),"iTunes • "+S(x,"primaryGenreName"))).ToList();}
 var d=await Disc("database/search?type=artist&q="+E(name)+"&per_page=25",ct);return A(d,"results").Select(x=>new ArtistChoice(Regex.Replace(S(x,"title"),@" \(\d+\)$",""),"discogs:"+S(x,"id"),"Discogs • "+S(x,"title"))).ToList();
 }
 public Task<List<ArtistChoice>> Artists(string name,CancellationToken ct)=>TrySources(p=>FindArtists(p,name,ct),ct);
 public async Task<(ArtistChoice? Artist,List<AlbumChoice> Albums)> ArtistAlbums(string name,CancellationToken ct){
 ArtistChoice? picked=null;List<AlbumChoice> albums=[];
 await TrySources(async p=>{var found=await FindArtists(p,name,ct);var a=LibraryMatching.ExactArtist(found,name);if(a==null)return new List<AlbumChoice>();var list=await Albums(a.Id,ct);if(list.Count>0){picked=a;albums=list;}return list;},ct);
 return(picked,albums);
 }
 public async Task<List<AlbumChoice>> Albums(string artist,CancellationToken ct){
 var p=Kind(artist);if(p=="MusicBrainz"){try{return await mb.Albums(artist,ct);}catch(OperationCanceledException) when(ct.IsCancellationRequested){throw;}catch{blocked[p]=DateTime.UtcNow.AddMinutes(2);throw;}}
 if(p=="iTunes"){var j=await Apple("lookup?id="+E(Raw(artist))+"&entity=album&limit=200",ct);return A(j,"results").Where(x=>S(x,"wrapperType")=="collection"&&S(x,"collectionType")=="Album"&&S(x,"artistId")==Raw(artist)&&Year(S(x,"releaseDate"))<=DateTime.Today.Year).Select(AppleAlbum).GroupBy(x=>x.Id).Select(g=>g.First()).ToList();}
 var list=new List<AlbumChoice>();for(int page=1;page<=20;page++){var j=await Disc("artists/"+E(Raw(artist))+"/releases?sort=year&sort_order=asc&per_page=100&page="+page,ct);var releases=A(j,"releases").ToList();foreach(var x in releases){if(S(x,"role")!="Main"||S(x,"type")!="master"||N(x,"year")>DateTime.Today.Year||N(x,"year")<=0)continue;list.Add(new(S(x,"title"),"discogs:master:"+S(x,"id"),S(x,"year"),"","Discogs master (mixed release types)",0));}if(releases.Count<100)break;}return list.GroupBy(x=>x.Id).Select(g=>g.First()).ToList();
 }
 static AlbumChoice AppleAlbum(JsonElement x)=>new(S(x,"collectionName"),"apple:"+S(x,"collectionId"),S(x,"releaseDate").Split('T')[0],"US","iTunes edition",N(x,"trackCount"));
 public async Task<List<AlbumChoice>> Editions(string group,CancellationToken ct){
 var p=Kind(group);if(p=="MusicBrainz")return await mb.Editions(group,ct);
 if(p=="iTunes"){var j=await Apple("lookup?id="+E(Raw(group)),ct);return A(j,"results").Where(x=>S(x,"wrapperType")=="collection").Select(AppleAlbum).ToList();}
 var list=new List<AlbumChoice>();for(int page=1;page<=10;page++){var j=await Disc("masters/"+E(Raw(group))+"/versions?per_page=100&page="+page,ct);var v=A(j,"versions").ToList();foreach(var x in v)list.Add(new(S(x,"title"),"discogs:release:"+S(x,"id"),S(x,"released"),S(x,"country"),S(x,"format"),0));if(v.Count<100)break;}return list;
 }
 static TrackChoice AppleTrack(JsonElement x)=>new(S(x,"trackName"),S(x,"artistName"),S(x,"collectionName"),Year(S(x,"releaseDate")),N(x,"trackNumber"),"apple:"+S(x,"trackId"),"apple:"+S(x,"collectionId"),"apple:"+S(x,"artistId"),N(x,"discNumber"));
 public async Task<List<TrackChoice>> Tracks(string release,CancellationToken ct){
 var p=Kind(release);if(p=="MusicBrainz")return await mb.Tracks(release,ct);
 if(p=="iTunes"){var j=await Apple("lookup?id="+E(Raw(release))+"&entity=song&limit=200",ct);var result=A(j,"results").ToList();var tracks=result.Where(x=>S(x,"kind")=="song"&&S(x,"collectionId")==Raw(release)).Select(AppleTrack).ToList();var expected=result.Where(x=>S(x,"wrapperType")=="collection").Select(x=>N(x,"trackCount")).FirstOrDefault();if(expected<=0||tracks.Count!=expected)throw new IOException("iTunes returned an incomplete track list; completeness unknown.");return tracks;}
 var d=await Disc("releases/"+E(Raw(release)),ct);var credits=A(d,"artists").ToList();var artist=string.Join(" & ",credits.Select(x=>S(x,"name")));var artistId=credits.Count==1?"discogs:"+S(credits[0],"id"):"";var list=new List<TrackChoice>();foreach(var x in A(d,"tracklist")){if(S(x,"type_")!="track")continue;if(A(x,"sub_tracks").Any())throw new IOException("Discogs nested track listing requires review.");var trackArtist=string.Join(" & ",A(x,"artists").Select(a=>S(a,"name")));var position=S(x,"position");int.TryParse(position,out var track);list.Add(new(S(x,"title"),trackArtist==""?artist:trackArtist,S(d,"title"),N(d,"year"),track,"",release,artistId,0));}return list;
 }
 public Task<List<TrackChoice>> Search(Item i,CancellationToken ct)=>TrySources(async p=>{
 if(p=="MusicBrainz")return await mb.Search(i,ct);
 if(p=="iTunes"){var j=await Apple("search?term="+E(i.Artist+" "+i.Title)+"&media=music&entity=song&limit=50",ct);return A(j,"results").Where(x=>S(x,"kind")=="song"&&MusicMatch.Same(S(x,"trackName"),i.Title)&&(i.Artist==""||MusicMatch.Same(S(x,"artistName"),i.Artist))).Select(AppleTrack).ToList();}
 if(i.Album=="")return [];var d=await Disc("database/search?type=release&artist="+E(i.Artist)+"&release_title="+E(i.Album)+"&per_page=5",ct);var results=new List<TrackChoice>();foreach(var x in A(d,"results").Take(5)){var tracks=await Tracks("discogs:release:"+S(x,"id"),ct);results.AddRange(tracks.Where(t=>MusicMatch.Same(t.Title,i.Title)&&(i.Artist==""||MusicMatch.Same(t.Artist,i.Artist))));}return results;
 },ct);
 public async Task<string> Test(CancellationToken ct){var lines=new List<string>();foreach(var p in new[]{"iTunes","Discogs","MusicBrainz"}){if(p=="Discogs"&&Token==""){lines.Add("Discogs: token not configured");continue;}try{var a=await FindArtists(p,"Bon Jovi",ct);lines.Add(p+": "+(a.Count>0?"responded":"responded, no matches"));blocked.Remove(p);}catch(OperationCanceledException) when(ct.IsCancellationRequested){throw;}catch(Exception e){lines.Add(p+": "+e.Message);}}return string.Join("\n",lines);}
}
