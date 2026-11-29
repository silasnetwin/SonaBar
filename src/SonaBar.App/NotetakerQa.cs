using System.Diagnostics;
using System.Text.Json;
using System.Threading.Channels;
using System.Windows.Automation;
using NAudio.Wave;
using SonaBar.Meetings;
using SonaBar.Storage;
using SonaBar.WindowsIntegration;

namespace SonaBar.App;

internal static class NotetakerQa
{
    private sealed class ScriptedCapture(string directory):IMeetingCapture
    {
        private readonly Channel<AudioChunk> channel=Channel.CreateBounded<AudioChunk>(8);
        private readonly Stopwatch clock=new();
        public ChannelReader<AudioChunk> Chunks=>channel.Reader;
        public TimeSpan Elapsed=>clock.Elapsed;
        public bool IsPaused {get;private set;}
        public bool IsCapturing {get;private set;}
        public event Action<string>? Error {add{}remove{}}
        public void Start(CaptureMode mode,string? deviceId){Directory.CreateDirectory(directory);var path=Path.Combine(directory,Guid.NewGuid()+".wav");using(var writer=new WaveFileWriter(path,new WaveFormat(16000,16,1)))writer.Write(new byte[32000],0,32000);channel.Writer.TryWrite(new(path,TimeSpan.Zero,"Scripted source"));clock.Start();IsCapturing=true;}
        public Task PauseAsync(){clock.Stop();IsPaused=true;IsCapturing=false;return Task.CompletedTask;}
        public void Resume(){clock.Start();IsPaused=false;IsCapturing=true;}
        public Task StopAsync(){clock.Stop();IsCapturing=false;channel.Writer.TryComplete();return Task.CompletedTask;}
        public void Dispose(){clock.Stop();IsCapturing=false;channel.Writer.TryComplete();while(channel.Reader.TryRead(out var chunk))File.Delete(chunk.Path);}
    }
    private static Button Button(Window w,string name)=>DesktopQa.Descendants<Button>(w).Single(x=>AutomationProperties.GetName(x)==name);
    private static async Task Wait(Func<bool> condition){for(var i=0;i<100&&!condition();i++)await Task.Delay(50);if(!condition())throw new InvalidOperationException("Notetaker test timed out.");}
    internal static async Task RunAsync(MainWindow window,AppController c,string root,bool hardware,bool summary)
    {
        var checks=new Dictionary<string,bool>();checks["mcp-default-off"]=!c.Settings.McpEnabled;checks["note-tools-default-off"]=!c.Settings.McpPermissions.Intersect(McpPolicy.Notes).Any();
        c.Settings.SpeechModel="parakeet-tdt-0.6b-v3";c.Settings.AutoQuality=false;c.Settings.UseCustomSpeechModel=true;
        window.Title="SonaBar · DEVELOPMENT PREVIEW — scripted Notetaker";window.Width=1060;window.Height=770;window.Show();window.Activate();window.Navigate("Meetings");await Task.Delay(150);
        ScriptedCapture? fake=null;window.MeetingCaptureFactory=directory=>fake=new(directory);window.MeetingTranscriber=(_,_)=>Task.FromResult(new TranscriptionResult("Public fixture: We chose local processing. Alex will review the tests on Friday.","en",TimeSpan.FromSeconds(1),[]));
        DesktopQa.Descendants<Expander>(window).Single(x=>AutomationProperties.GetName(x)=="Notetaker recording options").IsExpanded=true;await Task.Delay(30);var consent=DesktopQa.Descendants<CheckBox>(window).Single(x=>x.Content is string value&&value.StartsWith("I have informed"));consent.IsChecked=true;
        var before=WindowCapture.GetForegroundWindow();var recordingTask=window.StartMeetingAsync();await Wait(()=>fake?.IsCapturing==true||recordingTask.IsCompleted);if(recordingTask.IsFaulted)throw recordingTask.Exception!.InnerException!;await Wait(()=>c.Notes.Search().Any(x=>x.Transcript.Contains("Public fixture")));checks["scripted-live-partial-persists"]=true;
        var indicator=Application.Current.Windows.OfType<MeetingIndicator>().Single(x=>x.IsVisible);checks["indicator-no-activation"]=before!=0&&before==WindowCapture.GetForegroundWindow();WindowCapture.Save(indicator,Path.Combine(root,"notetaker-recording-indicator.png"));
        Button(window,"Pause / resume").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));await Wait(()=>fake!.IsPaused);var paused=fake!.Elapsed;await Task.Delay(100);checks["scripted-pause-stops-capture"]=!fake.IsCapturing&&fake.Elapsed==paused;Button(window,"Pause / resume").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));await Wait(()=>fake.IsCapturing);checks["scripted-resume"]=!fake.IsPaused;Button(window,"Stop").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));await Wait(()=>!c.Busy);checks["scripted-stop-cleanup"]=!fake.IsCapturing&&Directory.GetFiles(Path.Combine(root,"Temp"),"*.wav").Length==0;checks["meetings-not-dictation-stats"]=c.History.Insights().Lifetime.Sum(x=>x.Dictations)==0;
        var saved=c.Notes.Search().First();checks["note-reopen"]=new NoteRepository(root).Get(saved.Id)!.Transcript.Contains("Public fixture");
        var meetingCount=c.History.Statistics().Where(x=>x.Application=="Meeting").Sum(x=>x.Dictations);
        window.Navigate("Meetings");await Task.Delay(100);DesktopQa.Descendants<Expander>(window).Single(x=>AutomationProperties.GetName(x)=="Notetaker recording options").IsExpanded=true;await Task.Delay(30);DesktopQa.Descendants<CheckBox>(window).Single(x=>x.Content is string value&&value.StartsWith("I have informed")).IsChecked=true;Button(window,"Start Notetaker").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));await Wait(()=>fake!.IsCapturing);Button(window,"Cancel recording").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));await Wait(()=>!c.Busy);checks["scripted-cancel-no-count"]=c.History.Statistics().Where(x=>x.Application=="Meeting").Sum(x=>x.Dictations)==meetingCount&&!fake!.IsCapturing;
        var note=MeetingNote.Create() with{Title="Product review",Folder="Project notes",Tags="review, local",Transcript="Am Montag besprechen wir den Prototyp. Entscheidung: Wir verwenden lokale Spracherkennung. Alex prüft bis Freitag die Tests.",Summary="Local processing was chosen.",KeyPoints="Privacy and local recognition",Decisions="Use local recognition",ActionItems="Alex: review tests by Friday"};c.Notes.Save(note);c.Notes.Share(note.Id,true);var hidden=MeetingNote.Create() with{Title="Unapproved fixture",Transcript="UNAPPROVED_CANARY"};c.Notes.Save(hidden);
        if(summary)
        {
            try{c.Settings.QuietMode=true;var clock=Stopwatch.StartNew();var result=await c.SummarizeNoteAsync(note.Transcript,CancellationToken.None);c.Notes.Save(note with{Summary=result.Summary,KeyPoints=string.Join("\n",result.KeyPoints),Decisions=string.Join("\n",result.Decisions),ActionItems=string.Join("\n",result.ActionItems)});c.Notes.Share(note.Id,true);await File.WriteAllTextAsync(Path.Combine(root,"real-local-summary.json"),JsonSerializer.Serialize(new{model=c.Settings.LocalGrammarModel,elapsedMs=clock.Elapsed.TotalMilliseconds,transcriptUnchanged=c.Notes.Get(note.Id)!.Transcript==note.Transcript,publicFixtureResult=result},new JsonSerializerOptions{WriteIndented=true}));checks["real-local-summary-structured"]=!string.IsNullOrWhiteSpace(result.Summary);}catch(Exception error){await File.WriteAllTextAsync(Path.Combine(root,"summary-unavailable.txt"),error.GetType().Name);checks["real-local-summary-structured"]=false;}
        }
        foreach(var theme in new[]{"Light","Dark"})
        {
            Theme.Apply(theme);window.Navigate("Meetings");await Task.Delay(150);var list=DesktopQa.Descendants<ListBox>(window).Single(x=>AutomationProperties.GetName(x)=="Recent meeting notes");list.SelectedItem=list.Items.OfType<MeetingNote>().Single(x=>x.Id==note.Id);await Task.Delay(150);Button(window,"Transcript").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));await Task.Delay(100);window.UpdateLayout();checks["transcript-pane-"+theme]=DesktopQa.Descendants<TextBox>(window).Any(x=>AutomationProperties.GetName(x)=="Transcript");WindowCapture.Save(window,Path.Combine(root,"notetaker-"+theme+".png"));var editor=DesktopQa.Descendants<ScrollViewer>(window).Single(x=>AutomationProperties.GetName(x)=="Notetaker editor");Button(window,"Summary").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));editor.ScrollToBottom();await Task.Delay(100);WindowCapture.Save(window,Path.Combine(root,"notetaker-summary-"+theme+".png"));
            window.Navigate("MCP");await Task.Delay(150);WindowCapture.Save(window,Path.Combine(root,"mcp-settings-"+theme+".png"));var settings=DesktopQa.Descendants<ScrollViewer>(window).Single(x=>AutomationProperties.GetName(x)=="Settings content");settings.ScrollToBottom();await Task.Delay(100);WindowCapture.Save(window,Path.Combine(root,"mcp-setup-"+theme+".png"));
        }
        if(hardware)
        {
            var microphoneChecks=new Dictionary<string,bool>();using(var capture=new MeetingCapture(Path.Combine(root,"Temp")))
            {
                var errors=new List<string>();capture.Error+=_=>errors.Add("audio_error");capture.Start(CaptureMode.Microphone,null);await Task.Delay(1000);microphoneChecks["real-capture-started"]=capture.IsCapturing;await capture.PauseAsync();var elapsed=capture.Elapsed;await Task.Delay(400);microphoneChecks["pause-stops-hardware"]=capture.IsPaused&&!capture.IsCapturing&&capture.Elapsed==elapsed;capture.Resume();await Task.Delay(1000);microphoneChecks["resume-captures"]=capture.IsCapturing&&!capture.IsPaused;await capture.StopAsync();microphoneChecks["stop-releases-capture"]=!capture.IsCapturing;microphoneChecks["no-audio-errors"]=errors.Count==0;
            }
            microphoneChecks["test-audio-deleted"]=Directory.GetFiles(Path.Combine(root,"Temp"),"*.wav").Length==0;await File.WriteAllTextAsync(Path.Combine(root,"approved-microphone-lifecycle.json"),JsonSerializer.Serialize(microphoneChecks,new JsonSerializerOptions{WriteIndented=true}));foreach(var check in microphoneChecks)checks[check.Key]=check.Value;
        }
        c.Settings.McpPermissions=McpPolicy.Diagnostics.Concat(McpPolicy.Notes).ToList();c.Settings.McpEnabled=true;window.RefreshMcpHost();var connection=await LocalDiagnosticsPipe.CallAsync(root,new("sonabar_get_status"),CancellationToken.None);checks["desktop-pipe-connected"]=connection.Success;
        await File.WriteAllTextAsync(Path.Combine(root,"d-qa-checks.json"),JsonSerializer.Serialize(checks,new JsonSerializerOptions{WriteIndented=true}));
        await File.WriteAllTextAsync(Path.Combine(root,"mcp-ready.json"),JsonSerializer.Serialize(new{root,approved=note.Id,unapproved=hidden.Id,desktopPid=Environment.ProcessId}));
        if(Environment.GetEnvironmentVariable("SONABAR_MCP_HOLD")=="1")for(var i=0;i<600&&!File.Exists(Path.Combine(root,"client-done.txt"));i++)await Task.Delay(100);
        window.StopMcpHost();
        if(checks.Any(x=>!x.Value))throw new InvalidOperationException("Notetaker verification failed: "+string.Join(",",checks.Where(x=>!x.Value).Select(x=>x.Key)));
    }
}
