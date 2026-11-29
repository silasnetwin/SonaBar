using System.Windows.Automation;
using System.Windows.Threading;
using SonaBar.Audio;
using SonaBar.Meetings;

namespace SonaBar.App;

public sealed partial class MainWindow
{
    private MeetingNote? currentNote;
    private string notePane="Transcript";
    private TaskCompletionSource? meetingStop;
    private IMeetingCapture? activeMeetingCapture;
    private MeetingIndicator? meetingIndicator;
    private CaptureMode meetingMode=CaptureMode.Microphone;
    private bool meetingConsent,noteSummarizing;
    private TextBox? noteTitle,noteFolder,noteTags,noteTranscript,noteSummary,notePoints,noteDecisions,noteActions;
    private TextBlock? noteStatus,meetingClockLabel;
    private Button? meetingStartButton,meetingStopButton,meetingPauseButton,meetingCancelButton;
    private CheckBox? meetingConsentBox;
    private ComboBox? meetingCaptureChoice;
    private DispatcherTimer? noteSaveTimer;
    internal Func<string,IMeetingCapture> MeetingCaptureFactory {get;set;}=directory=>new MeetingCapture(directory);
    internal Func<string,CancellationToken,Task<TranscriptionResult>>? MeetingTranscriber {get;set;}
    private UIElement Meetings()
    {
        noteSaveTimer?.Stop();
        var recent=new ListBox{MinHeight=160,MaxHeight=360,DisplayMemberPath="Title"};AutomationProperties.SetName(recent,"Recent meeting notes");var search=Ui.Input("");search.Height=32;search.Padding=new Thickness(8,4,8,4);search.VerticalScrollBarVisibility=ScrollBarVisibility.Disabled;AutomationProperties.SetName(search,"Search meeting notes");var folderFilter=Ui.Input("");folderFilter.Height=32;folderFilter.Padding=new Thickness(8,4,8,4);folderFilter.VerticalScrollBarVisibility=ScrollBarVisibility.Disabled;AutomationProperties.SetName(folderFilter,"Filter meeting folder");
        void Reload()=>recent.ItemsSource=c.Notes.Search(search.Text,folderFilter.Text,includeContent:false);
        search.TextChanged+=(_,_)=>Reload();folderFilter.TextChanged+=(_,_)=>Reload();Reload();
        recent.SelectionChanged+=(_,_)=>{if(c.Busy)return;if(recent.SelectedItem is MeetingNote selected){SaveNoteEdits();currentNote=c.Notes.Get(selected.Id);Navigate("Meetings");}};
        var left=new DockPanel();var upcoming=CalendarView.Upcoming(c,null,()=>Navigate("Connectors"),1);DockPanel.SetDock(upcoming,Dock.Bottom);left.Children.Add(upcoming);var filters=Ui.Stack(Ui.Text("Your notes",16),Ui.Text("Search",12,true),search,Ui.Text("Folder filter",12,true),folderFilter);DockPanel.SetDock(filters,Dock.Top);left.Children.Add(filters);var noteActionsRow=Ui.Row(Ui.Button("New note",()=>{if(c.Busy)return;SaveNoteEdits();currentNote=MeetingNote.Create();c.Notes.Save(currentNote);Navigate("Meetings");}),Ui.AsyncButton("Import…",ImportNoteAsync));DockPanel.SetDock(noteActionsRow,Dock.Bottom);left.Children.Add(noteActionsRow);recent.MaxHeight=double.PositiveInfinity;recent.MinHeight=80;left.Children.Add(recent);
        var editor=new StackPanel();noteStatus=Ui.Text("Notes stay local. MCP sharing is off for every new note.",12,true);editor.Children.Add(noteStatus);
        meetingClockLabel=Ui.Text(meetingStop is null?"Ready · recording starts only when you choose Start":activeMeetingCapture?.IsPaused==true?"Paused · microphone stopped":"Recording…",13);editor.Children.Add(meetingClockLabel);
        meetingStartButton=Ui.AsyncButton("Start Notetaker",StartMeetingAsync,true);meetingStopButton=Ui.Button("Stop",()=>meetingStop?.TrySetResult());meetingPauseButton=Ui.AsyncButton("Pause / resume",async()=>{if(activeMeetingCapture is null)return;if(activeMeetingCapture.IsPaused)activeMeetingCapture.Resume();else await activeMeetingCapture.PauseAsync();c.SetNotetakerStatus(activeMeetingCapture.IsPaused?"Notetaker paused":"Notetaker recording");UpdateMeetingClock();});
        meetingCancelButton=Ui.Button("Cancel recording",()=>{meetingStop?.TrySetResult();c.Cancel();});meetingStartButton.ToolTip="Confirm participant consent in Recording options before starting.";ToolTipService.SetShowOnDisabled(meetingStartButton,true);editor.Children.Add(Ui.Row(meetingStartButton,meetingPauseButton,meetingStopButton,meetingCancelButton));
        meetingCaptureChoice=Ui.Choice(Enum.GetValues<CaptureMode>(),meetingMode,value=>{if(meetingStop is null)meetingMode=value;});editor.Children.Add(Ui.SettingRow("Capture input","Microphone, system audio or both. Sources are labels, not verified speaker identities.",meetingCaptureChoice));
        meetingConsentBox=Ui.Check("I have informed participants and have permission to record.",meetingConsent,value=>{meetingConsent=value;RefreshMeetingControls();});var sourceRow=(UIElement)editor.Children[editor.Children.Count-1];editor.Children.RemoveAt(editor.Children.Count-1);var options=new Expander{Header="Recording options · consent & audio source",IsExpanded=currentNote is null&&meetingStop is null,Content=Ui.Stack(sourceRow,meetingConsentBox),Margin=new Thickness(0,0,0,12)};options.SetResourceReference(Control.ForegroundProperty,"TextPrimary");AutomationProperties.SetName(options,"Notetaker recording options");editor.Children.Add(options);
        if(currentNote is null)editor.Children.Add(Ui.Card(Ui.Text("A quiet place for conversations",20),Ui.Text("Create a note, import an existing transcript or explicitly start recording. Speaker separation is unavailable until verified. Live text arrives in roughly five-second batches, not token streaming.",13,true)));
        else
        {
            TextBox Field(string label,string value,int height,bool multiline=false,StackPanel? group=null)
            {var input=Ui.Input(value,multiline);input.Height=height;input.MinHeight=height;input.Padding=new Thickness(8,4,8,4);input.VerticalScrollBarVisibility=multiline?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled;AutomationProperties.SetName(input,label);var target=group??editor;target.Children.Add(Ui.Text(label,12,true));target.Children.Add(input);return input;}
            noteTitle=Field("Note title",currentNote.Title,36);noteTitle.MaxLength=160;
            var metadata=new Grid{Margin=new Thickness(0,0,0,8)};metadata.ColumnDefinitions.Add(new());metadata.ColumnDefinitions.Add(new());var folderGroup=new StackPanel{Margin=new Thickness(0,0,12,0)};var tagsGroup=new StackPanel();metadata.Children.Add(folderGroup);Grid.SetColumn(tagsGroup,1);metadata.Children.Add(tagsGroup);editor.Children.Add(metadata);
            noteFolder=Field("Folder",currentNote.Folder,32,false,folderGroup);noteFolder.MaxLength=80;noteTags=Field("Tags (comma-separated)",currentNote.Tags,32,false,tagsGroup);noteTags.MaxLength=400;
            var transcriptGroup=new StackPanel();var summaryGroup=new StackPanel();var actionsGroup=new StackPanel();
            noteTranscript=Field("Transcript",currentNote.Transcript,200,true,transcriptGroup);noteTranscript.MaxLength=1_000_000;
            noteSummary=Field("Summary",currentNote.Summary,100,true,summaryGroup);notePoints=Field("Key points",currentNote.KeyPoints,84,true,summaryGroup);noteDecisions=Field("Decisions",currentNote.Decisions,84,true,actionsGroup);noteActions=Field("Action items",currentNote.ActionItems,100,true,actionsGroup);foreach(var box in new[]{noteSummary,notePoints,noteDecisions,noteActions})box.MaxLength=50000;
            var pane=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch};var tabs=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,8)};var labels=new List<TextBlock>();
            foreach(var (name,body) in new[]{("Transcript",transcriptGroup),("Summary",summaryGroup),("Decisions & actions",actionsGroup)})
            {var label=Ui.Text(name,13);label.Margin=new Thickness(0);if(notePane==name){label.TextDecorations=TextDecorations.Underline;pane.Content=body;}var tab=Ui.Button(name,()=>{notePane=name;foreach(var existing in labels)existing.TextDecorations=null;label.TextDecorations=TextDecorations.Underline;pane.Content=body;});tab.Template=RailTemplate();tab.Content=label;tab.Height=32;tab.Margin=new Thickness(0,0,12,0);tab.Padding=new Thickness(8,4,8,4);labels.Add(label);tabs.Children.Add(tab);}
            editor.Children.Add(tabs);editor.Children.Add(pane);
            editor.Children.Add(Ui.Text("Local AI summaries are generated only on request. Review factual accuracy; the original transcript remains available.",12,true));
            editor.Children.Add(Ui.Row(Ui.Button("Save note",SaveNoteEdits),Ui.AsyncButton("Summarize locally",SummarizeCurrentNoteAsync),Ui.Button("Export TXT…",()=>ExportNote(false)),Ui.Button("Export Markdown…",()=>ExportNote(true)),Ui.Button("Export PDF…",ExportNotePdf),Ui.Button("Delete note",()=>{if(c.Busy||!Confirm("Delete this local note? This cannot be undone."))return;c.Notes.Delete(currentNote.Id);currentNote=null;Navigate("Meetings");})));
            var updatingApproval=false;var sharing=Ui.Check("Approve this note for permitted MCP tools",currentNote.Shared,value=>{if(updatingApproval)return;SaveNoteEdits();if(value&&!Confirm("Allow connected AI clients to read this note's title, transcript and summary? The client may send this content to its provider.")){Navigate("Meetings");return;}try{c.Notes.Share(currentNote.Id,value);currentNote=c.Notes.Get(currentNote.Id);noteStatus.Text=value?"This note is approved for permitted MCP tools. Edits revoke approval.":"This note is private.";}catch(Exception error)when(error is InvalidDataException or InvalidOperationException){c.Notify(error.Message);Navigate("Meetings");}});sharing.IsEnabled=meetingStop is null&&!noteSummarizing;editor.Children.Add(sharing);
            noteSaveTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(600)};noteSaveTimer.Tick+=(_,_)=>{noteSaveTimer.Stop();SaveNoteEdits();};
            foreach(var input in new[]{noteTitle,noteFolder,noteTags,noteTranscript,noteSummary,notePoints,noteDecisions,noteActions})input.TextChanged+=(_,_)=>{if(meetingStop is not null)return;if(currentNote.Shared){c.Notes.Share(currentNote.Id,false);currentNote=currentNote with{Shared=false};updatingApproval=true;sharing.IsChecked=false;updatingApproval=false;}noteStatus.Text="Saving locally · MCP approval revoked after edits";noteSaveTimer.Stop();noteSaveTimer.Start();};
        }
        var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=editor,Margin=new Thickness(16,0,0,0)};AutomationProperties.SetName(scroll,"Notetaker editor");
        var layout=new Grid{MaxWidth=1120,Height=Math.Max(280,ActualHeight-220)};layout.ColumnDefinitions.Add(new(){Width=new GridLength(224)});layout.ColumnDefinitions.Add(new());layout.RowDefinitions.Add(new());layout.Children.Add(left);Grid.SetColumn(scroll,1);layout.Children.Add(scroll);
        layout.SizeChanged+=(_,_)=>{layout.Height=Math.Max(280,ActualHeight-220);};RefreshMeetingControls();return layout;
    }
    internal void SaveNoteEdits()
    {
        noteSaveTimer?.Stop();if(currentNote is null||meetingStop is not null||noteTitle is null)return;
        if(string.IsNullOrWhiteSpace(noteTitle.Text)){if(noteStatus is not null)noteStatus.Text="Enter a note title before saving.";return;}
        currentNote=currentNote with{Title=noteTitle.Text.Trim(),Folder=noteFolder!.Text.Trim(),Tags=noteTags!.Text.Trim(),Transcript=noteTranscript!.Text,Summary=noteSummary!.Text,KeyPoints=notePoints!.Text,Decisions=noteDecisions!.Text,ActionItems=noteActions!.Text};c.Notes.Save(currentNote);currentNote=c.Notes.Get(currentNote.Id);if(noteStatus is not null)noteStatus.Text="Saved locally";
    }
    private void RefreshMeetingControls(){if(meetingCancelButton is not null)meetingCancelButton.IsEnabled=meetingStop is not null;if(meetingConsentBox is not null)meetingConsentBox.IsEnabled=meetingStop is null;if(meetingCaptureChoice is not null)meetingCaptureChoice.IsEnabled=meetingStop is null;if(meetingStartButton is not null)meetingStartButton.IsEnabled=meetingStop is null&&!c.Busy&&meetingConsent;if(meetingStopButton is not null)meetingStopButton.IsEnabled=meetingStop is not null;if(meetingPauseButton is not null)meetingPauseButton.IsEnabled=activeMeetingCapture is not null;foreach(var box in new[]{noteTitle,noteFolder,noteTags,noteTranscript,noteSummary,notePoints,noteDecisions,noteActions})if(box is not null)box.IsReadOnly=meetingStop is not null||noteSummarizing;}
    private void UpdateMeetingClock(){if(activeMeetingCapture is {} capture){meetingIndicator?.Update(capture.Elapsed,capture.IsPaused);if(meetingClockLabel is not null){meetingClockLabel.SetResourceReference(TextBlock.ForegroundProperty,capture.IsPaused?"Muted":"Danger");meetingClockLabel.Text=$"{(capture.IsPaused?"Paused · capture stopped":"● Recording locally")} · {capture.Elapsed:hh\\:mm\\:ss}";}}}
    internal async Task StartMeetingAsync()
    {
        if(c.Busy)throw new InvalidOperationException("Finish the current operation first.");if(!meetingConsent)throw new InvalidOperationException("Inform participants and confirm recording permission first.");
        SaveNoteEdits();currentNote=MeetingNote.Create() with{Title="Meeting "+DateTime.Now.ToString("g")};c.Notes.Save(currentNote);var id=currentNote.Id;
        await c.RunExclusiveAsync(async token=>
        {
            using var capture=MeetingCaptureFactory(Path.Combine(Brand.DataRoot,"Temp"));activeMeetingCapture=capture;meetingStop=new(TaskCreationOptions.RunContinuationsAsynchronously);Navigate("Meetings");
            capture.Error+=message=>Dispatcher.BeginInvoke(()=>{c.Notify(message);c.Cancel();});var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};timer.Tick+=(_,_)=>UpdateMeetingClock();
            async Task Consume()
            {
                await foreach(var chunk in capture.Chunks.ReadAllAsync())
                {
                    var wave=c.TemporaryWave();try
                    {
                        token.ThrowIfCancellationRequested();await AudioFiles.ConvertCapturedWaveAsync(chunk.Path,wave,token);var result=await (MeetingTranscriber?.Invoke(wave,token)??c.TranscribeAsync(wave,token));token.ThrowIfCancellationRequested();
                        if(!string.IsNullOrWhiteSpace(result.Text))
                        {
                            var note=c.Notes.Get(id)!;note=note with{Transcript=note.Transcript+$"[{chunk.Offset:hh\\:mm\\:ss}] {chunk.Source}\n{result.Text}\n\n",Duration=capture.Elapsed.TotalSeconds};await Task.Run(()=>c.Notes.Save(note),token);currentNote=c.Notes.Get(id);if(noteTranscript is not null)noteTranscript.Text=currentNote!.Transcript;
                        }
                    }
                    catch(OperationCanceledException){}
                    catch(Exception){c.Notify("A Notetaker section failed. Recording is stopping; completed text stays in notes.");c.Cancel();}
                    finally{try{File.Delete(wave);File.Delete(chunk.Path);}catch(IOException){}}
                }
            }
            Task? consumer=null;
            try{capture.Start(meetingMode,c.Settings.MicrophoneId);c.SetNotetakerStatus("Notetaker recording");meetingIndicator=new(()=>meetingStop?.TrySetResult());meetingIndicator.Update(capture.Elapsed,false);meetingIndicator.Show();timer.Start();UpdateMeetingClock();consumer=Consume();await meetingStop.Task.WaitAsync(token);}
            finally
            {
                timer.Stop();meetingIndicator?.Close();meetingIndicator=null;try{await capture.StopAsync();if(consumer is not null)await consumer;}finally{var saved=c.Notes.Get(id);if(saved is not null){c.Notes.Save(saved with{Duration=capture.Elapsed.TotalSeconds});currentNote=c.Notes.Get(id);}meetingStop=null;activeMeetingCapture=null;meetingConsent=false;if(meetingConsentBox is not null)meetingConsentBox.IsChecked=false;c.SetNotetakerStatus("Ready");RefreshMeetingControls();if(meetingClockLabel is not null)meetingClockLabel.Text="Stopped · temporary audio deleted; completed text retained";}
            }
        });var finished=c.Notes.Get(id);if(finished is not null&&!string.IsNullOrWhiteSpace(finished.Transcript))c.History.Add(new(0,DateTimeOffset.UtcNow,finished.Transcript,"",finished.Duration,c.Settings.Language,"Meeting",c.LastSpeechModel),c.Settings.StoreHistory,c.Settings.HistoryRetentionDays);Navigate("Meetings");
    }
    private async Task ImportNoteAsync()
    {
        if(c.Busy)return;var dialog=new Microsoft.Win32.OpenFileDialog{Filter="Transcript|*.txt;*.md"};if(dialog.ShowDialog(this)!=true)return;if(new FileInfo(dialog.FileName).Length>2_000_000)throw new InvalidDataException("Import a transcript up to 2 MB.");var text=await File.ReadAllTextAsync(dialog.FileName);if(text.Length>1_000_000)throw new InvalidDataException("Transcript exceeds one million characters.");SaveNoteEdits();currentNote=MeetingNote.Create() with{Title=Path.GetFileNameWithoutExtension(dialog.FileName)[..Math.Min(160,Path.GetFileNameWithoutExtension(dialog.FileName).Length)],Transcript=text};c.Notes.Save(currentNote);Navigate("Meetings");
    }
    private async Task SummarizeCurrentNoteAsync()
    {
        if(currentNote is null||c.Busy)return;SaveNoteEdits();var id=currentNote.Id;noteSummarizing=true;RefreshMeetingControls();try{await c.RunExclusiveAsync(async token=>{var note=c.Notes.Get(id)!;var summary=await c.SummarizeNoteAsync(note.Transcript,token);c.Notes.Save(note with{Summary=summary.Summary,KeyPoints=string.Join("\n",summary.KeyPoints),Decisions=string.Join("\n",summary.Decisions),ActionItems=string.Join("\n",summary.ActionItems)});});currentNote=c.Notes.Get(id);}finally{noteSummarizing=false;RefreshMeetingControls();}Navigate("Meetings");
    }
    private void ExportNote(bool markdown){SaveNoteEdits();if(currentNote is null)return;var dialog=new Microsoft.Win32.SaveFileDialog{Filter=markdown?"Markdown|*.md":"Text|*.txt",FileName="SonaBar-note."+(markdown?"md":"txt")};if(dialog.ShowDialog(this)==true)File.WriteAllText(dialog.FileName,currentNote.Export(markdown));}
    private void ExportNotePdf(){SaveNoteEdits();if(currentNote is null)return;var dialog=new Microsoft.Win32.SaveFileDialog{Filter="PDF|*.pdf",FileName="SonaBar-note.pdf"};if(dialog.ShowDialog(this)==true){var document=new MeetingDocument{Title=currentNote.Title,Duration=TimeSpan.FromSeconds(currentNote.Duration),Summary=currentNote.Summary+"\n\nKey points\n"+currentNote.KeyPoints+"\n\nDecisions\n"+currentNote.Decisions+"\n\nAction items\n"+currentNote.ActionItems};document.Segments.Add(new(TimeSpan.Zero,document.Duration,currentNote.Transcript));MeetingExport.Pdf(document,dialog.FileName);}}
}
