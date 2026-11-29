namespace SonaBar.Core;

public sealed record MeetingNote(string Id,string Title,string Folder,string Tags,string Transcript,string Summary,string KeyPoints,string Decisions,string ActionItems,double Duration,DateTimeOffset Created,DateTimeOffset Updated,bool Shared=false)
{
    public override string ToString()=>$"{Title} · {Folder} · {Updated.LocalDateTime:g}";
    public static MeetingNote Create()=>new(Guid.NewGuid().ToString("N"),"Untitled note","","","","","","","",0,DateTimeOffset.UtcNow,DateTimeOffset.UtcNow);
    public string Export(bool markdown)=>$"{(markdown?"# ":"")}{Title}\n{Created.LocalDateTime:g} · {TimeSpan.FromSeconds(Duration):g}\n\n{Transcript}\n\nSummary\n{Summary}\n\nKey points\n{KeyPoints}\n\nDecisions\n{Decisions}\n\nAction items\n{ActionItems}";
}
public sealed record NoteSummary(string Summary,string[] KeyPoints,string[] Decisions,string[] ActionItems);
public static class McpPolicy
{
    public static readonly string[] Diagnostics=["sonabar_get_status","sonabar_get_version","sonabar_get_statistics","sonabar_get_performance","sonabar_list_models","sonabar_get_settings_summary","sonabar_get_diagnostics","sonabar_get_workspace_status"];
    public static readonly string[] Notes=["sonabar_list_notes","sonabar_search_notes","sonabar_get_note","sonabar_get_summary","sonabar_get_action_items"];
    public static bool Permitted(bool enabled,IEnumerable<string> permissions,string tool)=>enabled&&(Diagnostics.Contains(tool)||Notes.Contains(tool))&&permissions.Contains(tool,StringComparer.Ordinal);
}
public sealed record LocalToolRequest(string Tool,string? Id=null,string? Query=null);
public sealed record LocalToolResponse(bool Success,object? Data=null,string? Error=null);
