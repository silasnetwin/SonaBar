namespace SonaBar.Core;
public sealed record PublicModel(string Id,string Engine,bool Installed,string License);
public sealed record SanitizedDesktopState(string Operation,bool ModelReady,string Model,string Theme,string Language,bool QuietMode,int Threads,bool WorkspaceConnected,int WorkspaceTerms,DateTimeOffset? WorkspaceUpdated,IReadOnlyList<PublicModel> Models,long ResidentBytes,double CpuSeconds);
