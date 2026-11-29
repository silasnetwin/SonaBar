using SonaBar.Core;

namespace SonaBar.Storage;

public sealed class ReadOnlyToolService(NoteRepository notes,HistoryRepository history,Func<bool> enabled,Func<IReadOnlyList<string>> permissions,Func<SanitizedDesktopState> state)
{
    public LocalToolResponse Handle(LocalToolRequest request)
    {
        if(!McpPolicy.Permitted(enabled(),permissions(),request.Tool))return new(false,Error:enabled()?"tool_not_permitted":"mcp_disabled");
        if(request.Query?.Length>200||request.Id?.Length>40)return new(false,Error:"invalid_arguments");
        try
        {
            object data;
            if(McpPolicy.Notes.Contains(request.Tool))
            {
                if(request.Tool is "sonabar_list_notes" or "sonabar_search_notes")data=new{untrustedData=true,notes=notes.Search(request.Tool=="sonabar_search_notes"?request.Query??"":"",sharedOnly:true,includeContent:false).Select(n=>new{n.Id,n.Title,n.Updated}).ToArray()};
                else
                {
                    if(!Guid.TryParse(request.Id,out _))return new(false,Error:"note_unavailable");var note=notes.Get(request.Id!,true);if(note is null)return new(false,Error:"note_unavailable");
                    static string Bound(string text,int limit)=>text[..Math.Min(text.Length,limit)];
                    data=request.Tool switch
                    {
                        "sonabar_get_note"=>new{untrustedData=true,note.Id,note.Title,transcript=Bound(note.Transcript,8000),truncated=note.Transcript.Length>8000},
                        "sonabar_get_summary"=>new{untrustedData=true,note.Id,summary=Bound(note.Summary,4000),keyPoints=Bound(note.KeyPoints,2000),decisions=Bound(note.Decisions,2000)},
                        _=>new{untrustedData=true,note.Id,actionItems=Bound(note.ActionItems,4000)}
                    };
                }
            }
            else
            {
                var s=state();
                data=request.Tool switch
                {
                    "sonabar_get_status"=>new{running=true,s.Operation,s.ModelReady,s.Model},
                    "sonabar_get_version"=>new{version=Brand.Version,product=Brand.Name},
                    "sonabar_get_statistics"=>Stats(),
                    "sonabar_get_performance"=>new{s.ResidentBytes,processCpuSeconds=s.CpuSeconds,scope="Desktop process instantaneous RAM and cumulative CPU; GPU/ASR resource usage not measured by this tool."},
                    "sonabar_list_models"=>s.Models,
                    "sonabar_get_settings_summary"=>new{s.Theme,s.Language,s.QuietMode,s.Threads},
                    "sonabar_get_workspace_status"=>new{connected=s.WorkspaceConnected,terms=s.WorkspaceTerms,updated=s.WorkspaceUpdated},
                    "sonabar_get_diagnostics"=>new{desktopReachable=true,localOnly=true,transport="current-user named pipe and local stdio",readOnly=true},
                    _=>throw new InvalidOperationException()
                };
            }
            return McpPolicy.Permitted(enabled(),permissions(),request.Tool)?new(true,data):new(false,Error:"access_revoked");
        }
        catch(Exception error) when(error is IOException or UnauthorizedAccessException or System.Security.SecurityException or Microsoft.Data.Sqlite.SqliteException or InvalidOperationException or ArgumentException){return new(false,Error:"diagnostic_unavailable");}
    }
    private object Stats()
    {var data=history.Insights();return new{words=data.Lifetime.Sum(x=>x.Words),dictations=data.Lifetime.Sum(x=>x.Dictations),recordingSeconds=data.Lifetime.Sum(x=>x.RecordingSeconds),changedOutputs=data.Verified.Sum(x=>x.Improved),timedDictations=data.Verified.Sum(x=>x.ProcessingCount)};}
}
