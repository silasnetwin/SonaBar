using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SonaBar.Core;

public sealed record WorkspaceTerm(string Text,string Kind);
public sealed record IndexedSource(long Length,long Stamp,IReadOnlyList<WorkspaceTerm> Terms);
public sealed record WorkspaceSnapshot(string Root,DateTimeOffset Updated,IReadOnlyDictionary<string,IndexedSource> Sources);

/// <summary>Explicit local Git workspace snapshots. Never watches, executes workspace code or uploads.</summary>
public sealed class WorkspaceVocabulary
{
    private readonly string path;
    private int refreshing;
    private WorkspaceSnapshot? snapshot;
    private HashSet<string> fileTerms=new(StringComparer.Ordinal);
    private Dictionary<string,string[]> aliases=new(StringComparer.OrdinalIgnoreCase);
    public WorkspaceSnapshot? Snapshot=>snapshot;
    public int Count=>Terms.Count;
    public long LastSourceBytesRead {get;private set;}
    public int LastReusedFiles {get;private set;}
    public IReadOnlyList<WorkspaceTerm> Terms {get;private set;}=[];
    public WorkspaceVocabulary(string dataRoot)
    {
        path=Path.Combine(dataRoot,"coding-workspace.json");
        try{if(File.Exists(path)&&new FileInfo(path).Length<=4_000_000){var stored=JsonSerializer.Deserialize<WorkspaceSnapshot>(File.ReadAllText(path));if(stored is not null&&stored.Root is not null&&stored.Sources is not null&&stored.Sources.Count<=2000&&stored.Sources.All(x=>Allowed(x.Key)&&x.Value is not null&&x.Value.Terms is not null&&x.Value.Terms.Count<=100&&x.Value.Terms.All(t=>t is not null&&ValidTerm(t.Text)))){snapshot=stored;Rebuild();}}}catch(Exception e) when(e is IOException or JsonException or UnauthorizedAccessException or ArgumentException){snapshot=null;}
    }
    public static bool Allowed(string relative)
    {
        var normalized=relative.Replace('\\','/');if(Path.IsPathRooted(relative)||normalized.Split('/').Any(x=>x is ".." or "."))return false;
        var parts=normalized.ToLowerInvariant().Split('/');
        if(parts.Any(x=>x.StartsWith('.')||x is "node_modules" or "bin" or "obj" or "dist" or "build" or "target" or "vendor" or "packages" or "artifacts" or "third_party" or "__pycache__" or "coverage"||x.Contains("secret")||x.Contains("credential")||x.Contains("password")||x.Contains("token")||x.Contains("privatekey")||x.Contains("private-key")))return false;
        return !new[]{".pem",".key",".pfx",".p12",".env",".db",".sqlite",".log",".lock",".map",".min.js",".g.cs",".generated.cs"}.Any(x=>normalized.EndsWith(x,StringComparison.OrdinalIgnoreCase));
    }
    private static bool SafeFile(string root,string relative)
    {
        if(!Allowed(relative))return false;
        var current=root;
        foreach(var part in relative.Split(new[]{'/','\\'},StringSplitOptions.RemoveEmptyEntries))
        {current=Path.Combine(current,part);if((File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0)return false;}
        return true;
    }
    private static async Task<string> Git(string root,string[] arguments,string? input,CancellationToken token)
    {
        var start=new ProcessStartInfo("git"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true,RedirectStandardInput=true,UseShellExecute=false,CreateNoWindow=true};
        start.ArgumentList.Add("--no-optional-locks");start.ArgumentList.Add("-c");start.ArgumentList.Add("core.fsmonitor=false");foreach(var argument in arguments)start.ArgumentList.Add(argument);
        using var process=Process.Start(start)??throw new IOException("Git could not start.");
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);deadline.CancelAfter(TimeSpan.FromSeconds(15));
        using var stop=deadline.Token.Register(()=>{try{if(!process.HasExited)process.Kill(true);}catch(InvalidOperationException){}});
        var errors=process.StandardError.ReadToEndAsync(deadline.Token);
        var write=Task.Run(async()=>{if(input is not null)await process.StandardInput.WriteAsync(input.AsMemory(),deadline.Token);process.StandardInput.Close();},deadline.Token);
        var output=new StringBuilder();var buffer=new char[4096];int n;
        while((n=await process.StandardOutput.ReadAsync(buffer.AsMemory(),deadline.Token))>0){if(output.Length+n>1_000_000){process.Kill(true);throw new InvalidDataException("Workspace listing exceeds the safe limit. Choose a smaller repository.");}output.Append(buffer,0,n);}
        await write;await process.WaitForExitAsync(deadline.Token);await errors;
        if(process.ExitCode!=0&&!(arguments[0]=="check-ignore"&&process.ExitCode==1))throw new IOException("Choose a Git workspace with Git available. No folders were scanned outside that selection.");
        return output.ToString();
    }
    public async Task RefreshAsync(string approvedRoot,CancellationToken token)
    {
        if(Interlocked.CompareExchange(ref refreshing,1,0)!=0)throw new InvalidOperationException("A workspace refresh is already running.");
        try{await RefreshCoreAsync(approvedRoot,token);}finally{Interlocked.Exchange(ref refreshing,0);}
    }
    private async Task RefreshCoreAsync(string approvedRoot,CancellationToken token)
    {
        var root=Path.TrimEndingDirectorySeparator(Path.GetFullPath(approvedRoot));
        if(root.StartsWith(@"\\",StringComparison.Ordinal)||new DriveInfo(Path.GetPathRoot(root)!).DriveType==DriveType.Network||root==Path.GetPathRoot(root)||(File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Choose a specific local repository, not a drive or linked folder.");
        var top=(await Git(root,["rev-parse","--show-toplevel"],null,token)).Trim();
        if(!Path.GetFullPath(top).Equals(root,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Select the repository root explicitly.");
        var listing=(await Git(root,["ls-files","-c","-o","--exclude-standard","-z"],null,token)).Split('\0',StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.Ordinal).ToArray();
        var ignored=(await Git(root,["check-ignore","--no-index","--stdin","-z"],string.Join('\0',listing)+"\0",token)).Split('\0',StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
        var sources=new Dictionary<string,IndexedSource>(StringComparer.Ordinal);long readBytes=0;var reused=0;
        foreach(var relative in listing.Where(x=>!ignored.Contains(x)&&Allowed(x)).Order(StringComparer.Ordinal))
        {
            token.ThrowIfCancellationRequested();if(sources.Count>=2000)break;
            var file=Path.Combine(root,relative);
            try
            {
                if(!SafeFile(root,relative)||!File.Exists(file))continue;
                var info=new FileInfo(file);
                if(snapshot?.Root==root&&snapshot.Sources.TryGetValue(relative,out var old)&&old.Length==info.Length&&old.Stamp==info.LastWriteTimeUtc.Ticks){sources[relative]=old;reused++;continue;}
                var terms=new List<WorkspaceTerm>{new(Path.GetFileName(relative),"File")};
                foreach(var directory in relative.Replace('\\','/').Split('/').SkipLast(1))terms.Add(new(directory,"Directory"));
                if(info.Length<=65536&&new[]{".cs",".ts",".tsx",".js",".py",".cpp",".h",".java",".rs",".go"}.Contains(info.Extension,StringComparer.OrdinalIgnoreCase)&&readBytes+info.Length<=4_000_000)
                {
                    readBytes+=info.Length;var code=await File.ReadAllTextAsync(file,token);
                    code=Regex.Replace(code,"(?s)/\\*.*?\\*/|(?m://[^\\r\\n]*$)|\"(?:\\\\.|[^\"\\\\])*\"", " ",RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(50));
                    foreach(Match match in Regex.Matches(code,@"\b(?:class|interface|enum|namespace|struct|function|def|fn)\s+([A-Za-z_][A-Za-z0-9_]{1,79})",RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(50)))terms.Add(new(match.Groups[1].Value,"Symbol"));
                    foreach(Match variable in Regex.Matches(code,@"\b(?:var|let|const|(?:public|private|protected|internal)\s+(?:static\s+)?[\w<>?]+)\s+([A-Za-z_][A-Za-z0-9_]{1,79})\s*(?:=|;|\{)",RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(50)))terms.Add(new(variable.Groups[1].Value,"Symbol"));
                    foreach(Match match in Regex.Matches(code,@"\b(?:public|private|protected|internal)\s+(?:static\s+|async\s+)?[\w<>?\[\]]+\s+([A-Za-z_][A-Za-z0-9_]{1,79})\s*\(",RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(50)))terms.Add(new(match.Groups[1].Value,"Symbol"));
                }
                if(info.Name=="package.json"&&info.Length<=65536&&readBytes+info.Length<=4_000_000)
                {
                    readBytes+=info.Length;
                    try{using var package=JsonDocument.Parse(await File.ReadAllTextAsync(file,token));foreach(var section in new[]{"dependencies","devDependencies","peerDependencies"})if(package.RootElement.TryGetProperty(section,out var deps)&&deps.ValueKind==JsonValueKind.Object)foreach(var dependency in deps.EnumerateObject().Take(100))if(ValidTerm(dependency.Name))terms.Add(new(dependency.Name,"Package"));}catch(JsonException){}
                }
                sources[relative]=new(info.Length,info.LastWriteTimeUtc.Ticks,terms.Where(x=>ValidTerm(x.Text)).Distinct().Take(100).ToArray());
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or RegexMatchTimeoutException){/* Inaccessible or oversized source is skipped; never followed elsewhere. */}
        }
        var next=new WorkspaceSnapshot(root,DateTimeOffset.UtcNow,sources);var json=JsonSerializer.Serialize(next);if(json.Length>4_000_000)throw new InvalidDataException("Workspace vocabulary exceeded the safe storage limit.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);var temporary=path+".tmp";try{await File.WriteAllTextAsync(temporary,json,token);File.Move(temporary,path,true);}finally{if(File.Exists(temporary))File.Delete(temporary);}
        snapshot=next;LastSourceBytesRead=readBytes;LastReusedFiles=reused;Rebuild();
    }
    public void ImportIde(IdeVocabulary payload)
    {
        if(Volatile.Read(ref refreshing)!=0)throw new InvalidOperationException("Wait for the workspace refresh to finish.");
        if(snapshot is null||payload.Root!=snapshot.Root)throw new InvalidDataException("Connect this workspace first.");
        var sources=new Dictionary<string,IndexedSource>(snapshot.Sources,StringComparer.Ordinal);
        foreach(var source in payload.Sources)
        {
            if(!sources.TryGetValue(source.File,out var approved)||!SafeFile(snapshot.Root,source.File))throw new InvalidDataException("The IDE referenced an unapproved or unavailable file.");
            sources[source.File]=approved with{Terms=approved.Terms.Where(x=>x.Kind!="Symbol").Concat(source.Terms).Distinct().Take(100).ToArray()};
        }
        var next=snapshot with{Updated=DateTimeOffset.UtcNow,Sources=sources};var json=JsonSerializer.Serialize(next);if(json.Length>4_000_000)throw new InvalidDataException("Snapshot too large.");
        var temporary=path+".tmp";try{File.WriteAllText(temporary,json);File.Move(temporary,path,true);}finally{if(File.Exists(temporary))File.Delete(temporary);}
        snapshot=next;Rebuild();
    }
    public void Disconnect(){if(Volatile.Read(ref refreshing)!=0)throw new InvalidOperationException("Wait for the workspace refresh to finish before disconnecting.");if(File.Exists(path))File.Delete(path);snapshot=null;Terms=[];fileTerms=[];aliases=new(StringComparer.OrdinalIgnoreCase);}
    public static bool ValidTerm(string? term)=>term is not null&&term.Length is >=2 and <=100&&!new[]{"secret","password","credential","privatekey","api_key","apikey","access_token"}.Any(x=>term.Contains(x,StringComparison.OrdinalIgnoreCase))&&Regex.IsMatch(term,@"^[A-Za-z_][A-Za-z0-9_.-]*$",RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(25));
    private static string Key(string value)=>Regex.Replace(Regex.Replace(value,@"(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])"," "),@"[_\-.\s]+"," ").Trim().ToLowerInvariant();
    private void Rebuild()
    {
        Terms=snapshot!.Sources.Values.SelectMany(x=>x.Terms).Where(x=>ValidTerm(x.Text)).Distinct().Take(4000).ToArray();
        fileTerms=Terms.Where(x=>x.Kind=="File").Select(x=>x.Text).ToHashSet(StringComparer.Ordinal);
        var rows=new List<(string Key,string Text)>();
        foreach(var term in Terms)
        {rows.Add((Key(term.Text),term.Text));if(term.Kind=="File"){var ext=Path.GetExtension(term.Text).TrimStart('.');if(ext.Length is >=1 and <=4)rows.Add((Key(Path.GetFileNameWithoutExtension(term.Text))+" "+string.Join(' ',ext.ToCharArray()),term.Text));}}
        aliases=rows.GroupBy(x=>x.Key,StringComparer.OrdinalIgnoreCase).ToDictionary(x=>x.Key,x=>x.Select(y=>y.Text).Distinct(StringComparer.Ordinal).ToArray(),StringComparer.OrdinalIgnoreCase);
    }
    public string PrepareCodingText(string text,AppSettings settings)
    {
        var personal=OutputPipeline.ApplyVocabulary(text,settings.VocabularyCorrections);
        personal=SpeechCleanup.UseDictionarySpelling(personal,settings.PreferredSpellings);
        return Correct(personal,settings.CustomWords.Concat(settings.VocabularyCorrections.Select(x=>x.Intended)),settings.VibeCodingFiles,settings.VibeCodingSymbols);
    }
    public string Correct(string text,IEnumerable<string> personal,bool filenames=true,bool symbols=true)
    {
        if(snapshot is null||text.Length>50000||text.IndexOfAny(['"','`','=','{','}','/','\\'])>=0)return text;
        if(Regex.IsMatch(text,@"\b(?:oder|or|entweder|either|enumeration|beispiel|example|zitiere|quote)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(25)))return text;
        var correction=Regex.Match(text,@"\b(?<prefix>(?:file|datei|class|klasse|function|funktion|symbol)\s+)(?<old>[A-Za-z_][A-Za-z0-9_ .-]{1,99}?)\s*[,.;]?\s+(?:ach\s+nein|nein|ich\s+meine|sorry|actually|i\s+mean)\s*[,;]?\s*(?<new>[A-Za-z_][A-Za-z0-9_ .-]{1,99}?)(?<end>[.!?]*)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(25));
        if(correction.Success)
        {
            var oldKey=Key(correction.Groups["old"].Value);var newKey=Key(correction.Groups["new"].Value);var personalSet=personal.Select(Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if(!personalSet.Contains(oldKey)&&!personalSet.Contains(newKey)&&aliases.TryGetValue(oldKey,out var oldTargets)&&oldTargets.Length==1&&aliases.TryGetValue(newKey,out var newTargets)&&newTargets.Length==1)
            {
                var sameType=fileTerms.Contains(oldTargets[0])==fileTerms.Contains(newTargets[0]);var enabled=fileTerms.Contains(newTargets[0])?filenames:symbols;
                if(sameType&&enabled)return text[..correction.Index]+correction.Groups["prefix"].Value+newTargets[0]+correction.Groups["end"].Value;
            }
        }
        var protectedKeys=personal.Select(Key).ToHashSet(StringComparer.OrdinalIgnoreCase);var words=Regex.Matches(text,@"[A-Za-z0-9_]+",RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(25)).Cast<Match>().ToArray();var output=new StringBuilder();var cursor=0;
        for(var i=0;i<words.Length;i++)
        {
            for(var length=Math.Min(8,words.Length-i);length>=2;length--)
            {
                var last=words[i+length-1];var span=text[words[i].Index..(last.Index+last.Length)];if(!Regex.IsMatch(span,@"^[A-Za-z0-9_\s]+$"))continue;
                var key=span.ToLowerInvariant();key=Regex.Replace(key,@"\s+"," ");
                if(protectedKeys.Contains(key)||!aliases.TryGetValue(key,out var targets)||targets.Length!=1)continue;
                var target=targets[0];var file=fileTerms.Contains(target);if(file?!filenames:!symbols)continue;
                var before=text[..words[i].Index];var after=text[(last.Index+last.Length)..];
                var whole=string.IsNullOrWhiteSpace(before)&&string.IsNullOrWhiteSpace(after.TrimEnd('.', '!', '?'));
                var context=Regex.IsMatch(before,@"\b(?:file|datei|class|klasse|function|funktion|method|methode|variable|symbol|namespace|package|paket)\s+$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(25));
                if(!whole&&!context)continue;
                output.Append(text,cursor,words[i].Index-cursor);output.Append(target);cursor=last.Index+last.Length;i+=length-1;break;
            }
        }
        return cursor==0?text:output.Append(text,cursor,text.Length-cursor).ToString();
    }
}
