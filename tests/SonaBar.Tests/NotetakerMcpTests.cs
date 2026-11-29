using System.Text.Json;
using Microsoft.Data.Sqlite;
using SonaBar.Core;
using SonaBar.Storage;
using SonaBar.WindowsIntegration;
using Xunit;

namespace SonaBar.Tests;

public sealed class NotetakerMcpTests:IDisposable
{
    private readonly string root=Path.Combine(Path.GetTempPath(),"SonaBar-notes-"+Guid.NewGuid());
    private static SanitizedDesktopState State()=>new("Idle",true,"parakeet-tdt-0.6b-v3","Dark","auto",true,2,true,5,DateTimeOffset.UtcNow,[new("parakeet","native",true,"Apache-2.0")],1000,1);
    [Fact] public void NotesPersistSearchFoldersTagsExportAndNeverResetHistory()
    {
        var history=new HistoryRepository(root);history.Add(new(0,DateTimeOffset.Now,"private dictation canary","",2,"auto","chrome.exe","test"),true);
        var repository=new NoteRepository(root);var note=MeetingNote.Create() with{Title="Design review",Folder="Projects",Tags="design, local",Transcript="We chose local processing.",Summary="Local design",KeyPoints="Privacy",Decisions="Use local",ActionItems="Review tests"};repository.Save(note);
        var reopened=new NoteRepository(root);Assert.Equal(note.Transcript,reopened.Get(note.Id)!.Transcript);Assert.Single(reopened.Search("design","Projects"));Assert.Single(reopened.Search("local"));Assert.Contains("Review tests",note.Export(true));Assert.Contains("# Design review",note.Export(true));Assert.Equal(1,history.Insights().Lifetime.Sum(x=>x.Dictations));reopened.Delete(note.Id);Assert.Null(reopened.Get(note.Id));Assert.Single(history.Search());
    }
    [Fact] public void ContentEditsRevokeSharingAndUnchangedSavePreservesApproval()
    {var repo=new NoteRepository(root);var note=MeetingNote.Create() with{Transcript="First revision"};repo.Save(note);repo.Share(note.Id,true);repo.Save(note);Assert.True(repo.Get(note.Id)!.Shared);repo.Save(note with{Transcript="Private new revision"});Assert.False(repo.Get(note.Id)!.Shared);}
    [Fact] public void NoteToolsRequireMasterToolAndPerNotePermissionsAndCannotReadPrivateData()
    {
        var repo=new NoteRepository(root);var history=new HistoryRepository(root);var shared=MeetingNote.Create() with{Title="Approved",Transcript="Public fixture",Summary="Summary",ActionItems="Action"};var secret=MeetingNote.Create() with{Title="PRIVATE_CANARY",Transcript="PRIVATE_CANARY"};repo.Save(shared);repo.Save(secret);repo.Share(shared.Id,true);
        bool enabled=false;IReadOnlyList<string> permissions=McpPolicy.Diagnostics;var service=new ReadOnlyToolService(repo,history,()=>enabled,()=>permissions,State);
        Assert.False(service.Handle(new("sonabar_get_version")).Success);enabled=true;Assert.False(service.Handle(new("sonabar_get_note",shared.Id)).Success);permissions=McpPolicy.Diagnostics.Concat(McpPolicy.Notes).ToArray();
        foreach(var tool in McpPolicy.Diagnostics)Assert.True(service.Handle(new(tool)).Success);
        foreach(var tool in McpPolicy.Notes){var response=service.Handle(new(tool,shared.Id,""));Assert.True(response.Success);Assert.DoesNotContain("PRIVATE_CANARY",JsonSerializer.Serialize(response));}
        Assert.False(service.Handle(new("sonabar_get_note",secret.Id)).Success);Assert.False(service.Handle(new("sonabar_get_note","../sonabar.db")).Success);Assert.False(service.Handle(new("execute_command",Query:"anything")).Success);repo.RevokeAll();Assert.False(service.Handle(new("sonabar_get_note",shared.Id)).Success);Assert.Empty(repo.Search(sharedOnly:true));
    }
    [Theory][InlineData("sonabar_start_recording")][InlineData("sonabar_get_history")][InlineData("sonabar_get_clipboard")][InlineData("sonabar_get_dictionary")][InlineData("read_file")][InlineData("run_command")]
    public void ToolAllowlistNeverExposesPrivateOrWriteOperations(string tool)=>Assert.False(McpPolicy.Permitted(true,[tool],tool));
    [Fact] public async Task CurrentUserPipeUsesRealRequestFramingAndRevocationWithoutNetwork()
    {
        var repo=new NoteRepository(root);var service=new ReadOnlyToolService(repo,new(root),()=>true,()=>McpPolicy.Diagnostics,State);
        using(var server=new LocalDiagnosticsPipe(root,(r,t)=>Task.FromResult(service.Handle(r))))
        {var response=await LocalDiagnosticsPipe.CallAsync(root,new("sonabar_get_status"),CancellationToken.None);Assert.True(response.Success);var denied=await LocalDiagnosticsPipe.CallAsync(root,new("read_file",Query:"anything"),CancellationToken.None);Assert.False(denied.Success);}
    }
    [Fact] public async Task OversizedPipeMessageIsRejectedBeforeDeserialization()
    {using var stream=new MemoryStream(System.Text.Encoding.UTF8.GetBytes(new string('x',1025)+"\n"));await Assert.ThrowsAsync<InvalidDataException>(()=>LocalDiagnosticsPipe.ReadLineAsync(stream,1024,CancellationToken.None));}
    [Fact] public void NewNotesDefaultPrivateAndDisplayNeverLeaksTranscript()
    {var note=MeetingNote.Create() with{Transcript="PRIVATE_BODY"};Assert.False(note.Shared);Assert.DoesNotContain("PRIVATE_BODY",note.ToString());Assert.False(new AppSettings().McpEnabled);Assert.DoesNotContain("sonabar_get_note",new AppSettings().McpPermissions);}
    [Fact] public async Task CapturedWaveConversionDoesNotNeedExternalDecoderAndSupportsCancellation()
    {
        Directory.CreateDirectory(root);var input=Path.Combine(root,"input.wav");var output=Path.Combine(root,"output.wav");using(var writer=new NAudio.Wave.WaveFileWriter(input,new NAudio.Wave.WaveFormat(48000,16,2)))writer.Write(new byte[192000],0,192000);
        await SonaBar.Audio.AudioFiles.ConvertCapturedWaveAsync(input,output,CancellationToken.None);using(var result=new NAudio.Wave.WaveFileReader(output)){Assert.Equal(16000,result.WaveFormat.SampleRate);Assert.Equal(1,result.WaveFormat.Channels);Assert.InRange(result.TotalTime.TotalSeconds,.99,1.01);}
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>SonaBar.Audio.AudioFiles.ConvertCapturedWaveAsync(input,Path.Combine(root,"cancelled.wav"),new CancellationToken(true)));
    }
    private sealed class SummaryHandler(string mode):HttpMessageHandler
    {
        public List<string> Paths {get;}=[];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            Assert.Equal("127.0.0.1",request.RequestUri!.Host);Paths.Add(request.RequestUri.AbsolutePath);object result;
            if(request.RequestUri.AbsolutePath=="/api/tags")result=new{models=new[]{new{name="local:4b",size=2000000}}};
            else if(request.RequestUri.AbsolutePath=="/api/show")result=mode=="remote"?(object)new{remote_host="refused",model_info=new Dictionary<string,string>{{"general.architecture","test"}}}:new{model_info=new Dictionary<string,string>{{"general.architecture","test"}}};
            else{using var body=JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));Assert.False(body.RootElement.GetProperty("think").GetBoolean());Assert.Equal(0,body.RootElement.GetProperty("options").GetProperty("num_gpu").GetInt32());Assert.Equal(2,body.RootElement.GetProperty("options").GetProperty("num_thread").GetInt32());result=new{response=mode=="malformed"?"{}":JsonSerializer.Serialize(new{summary="Public result",keyPoints=new[]{"A point"},decisions=Array.Empty<string>(),actionItems=new[]{"Review tests"}})};}
            return new(System.Net.HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(result))};
        }
    }
    [Fact] public async Task LocalSummaryIsStructuredExplicitAndCpuBoundWithoutDownloads()
    {var handler=new SummaryHandler("valid");using var service=new SonaBar.Enhancement.LocalGrammarService(handler);var result=await service.SummarizeAsync("Public transcript","local:4b",true,CancellationToken.None);Assert.Equal("Public result",result.Summary);Assert.Equal("Review tests",Assert.Single(result.ActionItems));Assert.DoesNotContain("/api/pull",handler.Paths);}
    [Theory][InlineData("remote")][InlineData("malformed")]
    public async Task RemoteOrMalformedSummariesFailWithoutReplacingTheOriginal(string mode)
    {using var service=new SonaBar.Enhancement.LocalGrammarService(new SummaryHandler(mode));await Assert.ThrowsAsync<InvalidDataException>(()=>service.SummarizeAsync("Original","local:4b",true,CancellationToken.None));}
    [Fact] public void RecentNoteMetadataDoesNotLoadPrivateTranscriptBodies()
    {var repository=new NoteRepository(root);var note=MeetingNote.Create() with{Transcript="BODY_CANARY",Summary="SUMMARY_CANARY"};repository.Save(note);var row=Assert.Single(repository.Search(includeContent:false));Assert.Empty(row.Transcript);Assert.Empty(row.Summary);Assert.Equal("BODY_CANARY",repository.Get(row.Id)!.Transcript);}
    [Fact] public void DiagnosticAccessFailuresAreSanitizedWithoutPathsOrExceptions()
    {var service=new ReadOnlyToolService(new(root),new(root),()=>true,()=>McpPolicy.Diagnostics,()=>throw new UnauthorizedAccessException("PRIVATE_PATH_CANARY"));var response=service.Handle(new("sonabar_get_status"));Assert.False(response.Success);Assert.Equal("diagnostic_unavailable",response.Error);Assert.DoesNotContain("PRIVATE_PATH_CANARY",JsonSerializer.Serialize(response));}
    [Theory][InlineData("api_key = example-value")][InlineData("password: example-only")][InlineData("-----BEGIN PRIVATE KEY-----")][InlineData("sk-synthetic_example_value_for_tests_only")]
    public void DetectedCredentialsCannotBeApprovedOrRetrieved(string text)
    {var repository=new NoteRepository(root);var note=MeetingNote.Create() with{Transcript=text};repository.Save(note);Assert.Throws<InvalidDataException>(()=>repository.Share(note.Id,true));Assert.Null(repository.Get(note.Id,true));}
    public void Dispose(){SqliteConnection.ClearAllPools();if(Directory.Exists(root))Directory.Delete(root,true);}
}
