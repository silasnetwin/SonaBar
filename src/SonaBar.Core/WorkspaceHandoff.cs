using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SonaBar.Core;

public sealed record WorkspacePair(string Root,string Key,IReadOnlyList<string> Files);
public sealed record IdeVocabulary(string Root,long Created,IReadOnlyList<IdeSource> Sources);
public sealed record IdeSource(string File,IReadOnlyList<WorkspaceTerm> Terms);
public sealed record SignedVocabulary(string Payload,string Mac);

/// <summary>Explicit same-user authenticated snapshot handoff. No listener or automatic import.</summary>
public sealed class WorkspaceHandoff
{
    public static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    private readonly string path;
    public WorkspaceHandoff(string dataRoot)=>path=Path.Combine(dataRoot,"workspace-pairing.json");
    public string PairingPath=>path;
    public bool Paired=>File.Exists(path);
    public void Revoke(){if(File.Exists(path))File.Delete(path);}
    public void Pair(WorkspaceSnapshot snapshot)
    {
        var pair=new WorkspacePair(snapshot.Root,Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),snapshot.Sources.Keys.ToArray());
        File.WriteAllText(path,JsonSerializer.Serialize(pair,Json));
    }
    public IdeVocabulary Verify(string packet,DateTimeOffset now,string approvedRoot)
    {
        if(packet.Length>1_000_000||!Paired)throw new InvalidDataException("Pair this workspace before importing an IDE snapshot.");
        var pair=JsonSerializer.Deserialize<WorkspacePair>(File.ReadAllText(path),Json)??throw new InvalidDataException("Invalid pairing.");
        var envelope=JsonSerializer.Deserialize<SignedVocabulary>(packet,Json)??throw new InvalidDataException("Invalid snapshot.");
        if(pair.Root is null||pair.Key is null||pair.Files is null||envelope.Payload is null||envelope.Mac is null)throw new InvalidDataException("Invalid pairing or snapshot fields.");
        var expected=HMACSHA256.HashData(Convert.FromHexString(pair.Key),Encoding.UTF8.GetBytes(envelope.Payload));
        byte[] mac;try{mac=Convert.FromHexString(envelope.Mac);}catch(FormatException){throw new InvalidDataException("Invalid snapshot signature.");}
        if(!CryptographicOperations.FixedTimeEquals(expected,mac))throw new InvalidDataException("The snapshot signature does not match this pairing.");
        var payload=JsonSerializer.Deserialize<IdeVocabulary>(envelope.Payload,Json)??throw new InvalidDataException("Invalid payload.");
        if(payload.Root!=approvedRoot||pair.Root!=approvedRoot||Math.Abs(now.ToUnixTimeSeconds()-payload.Created)>3600||payload.Sources is null||payload.Sources.Count>200)throw new InvalidDataException("Snapshot root, age or size does not match this workspace.");
        if(payload.Sources.Any(x=>x is null||x.File is null||x.Terms is null||!pair.Files.Contains(x.File,StringComparer.Ordinal)||!WorkspaceVocabulary.Allowed(x.File)||x.Terms.Count>100||x.Terms.Any(t=>t.Kind!="Symbol"||!WorkspaceVocabulary.ValidTerm(t.Text))))throw new InvalidDataException("Snapshot contains unapproved files or terms.");
        return payload;
    }
}
