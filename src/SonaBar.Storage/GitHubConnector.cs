using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using SonaBar.Core;

namespace SonaBar.Storage;

/// <summary>Public metadata only; no tokens, private repository access, code download or background sync.</summary>
public sealed class GitHubConnector:IOptionalConnector
{
    private readonly string file;private readonly HttpClient http;private readonly object gate=new();private long revision;private PublicRepository? repository;
    public GitHubConnector(string root,HttpClient http){this.http=http;file=Path.Combine(root,"github-connector.json");try{if(File.Exists(file)&&new FileInfo(file).Length<10000)repository=JsonSerializer.Deserialize<PublicRepository>(File.ReadAllText(file));}catch(Exception error)when(error is IOException or JsonException){}}
    public PublicRepository? Repository{get{lock(gate)return repository;}}
    public ConnectorStatus Status=>new("github-public",Repository is not null,"Public metadata for one explicitly selected repository; no OAuth or code access",Repository?.Synced,Repository?.FullName??"Disconnected");
    public static bool ValidRepository(string name)=>Regex.IsMatch(name,@"\A[A-Za-z0-9](?:[A-Za-z0-9-]{0,38})/[A-Za-z0-9_.-]{1,100}\z",RegexOptions.CultureInvariant)&&!name.EndsWith("/..",StringComparison.Ordinal)&&!name.EndsWith("/.",StringComparison.Ordinal);
    public async Task ConnectAsync(string name,CancellationToken token)
    {
        if(!ValidRepository(name))throw new InvalidDataException("Enter an exact public owner/repository name.");long expected;lock(gate)expected=revision;
        using var request=new HttpRequestMessage(HttpMethod.Get,"https://api.github.com/repos/"+name);request.Headers.UserAgent.ParseAdd("SonaBar/0.1.3");request.Headers.Add("X-GitHub-Api-Version","2022-11-28");using var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token);
        if(!response.IsSuccessStatusCode)throw new InvalidDataException(response.StatusCode==System.Net.HttpStatusCode.NotFound?"Public repository not found or unavailable. Private authentication is not configured.":"GitHub is unavailable or rate limited. Cached metadata is unchanged.");
        await using var input=await response.Content.ReadAsStreamAsync(token);using var buffer=new MemoryStream();var chunk=new byte[4096];int read;while((read=await input.ReadAsync(chunk,token))>0){if(buffer.Length+read>128000)throw new InvalidDataException("Repository response exceeds the safe size limit.");buffer.Write(chunk,0,read);}using var json=JsonDocument.Parse(buffer.ToArray());var value=json.RootElement;
        if(value.GetProperty("private").GetBoolean())throw new InvalidDataException("Only public repository metadata is supported.");var full=value.GetProperty("full_name").GetString()!;if(!full.Equals(name,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Repository moved. Review and approve its exact new name.");
        var item=new PublicRepository(full,value.GetProperty("language").GetString()??"Not specified",value.GetProperty("default_branch").GetString()??"",value.GetProperty("stargazers_count").GetInt32(),DateTimeOffset.UtcNow);
        lock(gate){token.ThrowIfCancellationRequested();if(expected!=revision)throw new OperationCanceledException("Connector permission changed.");var temporary=file+".tmp";try{Directory.CreateDirectory(Path.GetDirectoryName(file)!);File.WriteAllText(temporary,JsonSerializer.Serialize(item));File.Move(temporary,file,true);repository=item;revision++;}finally{if(File.Exists(temporary))File.Delete(temporary);}}
    }
    public Task SynchronizeAsync(CancellationToken token)=>ConnectAsync(Repository?.FullName??throw new InvalidOperationException("Configure a public repository first."),token);
    public void Disconnect(){lock(gate){if(File.Exists(file))File.Delete(file);repository=null;revision++;}}
}
