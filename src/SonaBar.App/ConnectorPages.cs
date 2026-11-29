using System.Windows.Automation;
using System.Windows.Threading;
using SonaBar.Updater;

namespace SonaBar.App;

internal static class CalendarView
{
    internal static UIElement Upcoming(AppController c,Action? open,Action settings,int count=3)
    {
        var items=new StackPanel();items.Children.Add(Ui.Text("Upcoming meetings",16));var meetings=c.Calendar.Upcoming(DateTimeOffset.UtcNow,count);
        foreach(var meeting in meetings){items.Children.Add(Ui.Text(meeting.Title,13));items.Children.Add(Ui.Text(meeting.When,12,true));}
        if(meetings.Count==0)items.Children.Add(Ui.Text(c.Calendar.Connection is null?"Connect a local calendar to see meetings.":c.Calendar.Connection.Display?"No upcoming meetings in the imported period.":"Calendar presentation is disabled.",13,true));
        items.Children.Add(Ui.Text("Recording always requires your action and participant permission.",12,true));items.Children.Add(open is null?Ui.Button("Calendars",settings):Ui.Row(Ui.Button("Open Notetaker",open),Ui.Button("Calendars",settings)));return items;
    }
}

public sealed partial class MainWindow
{
    private DispatcherTimer? calendarReminderTimer;
    private readonly HashSet<string> remindedMeetings=[];
    private CancellationTokenSource? connectorOperation,releaseOperation;
    private ReleaseCheck? releaseCheck;
    private bool releaseCacheRead;
    private string releaseStatus="No release check made. Checking is optional and contacts GitHub.";
    internal void StopConnectorWork(){calendarReminderTimer?.Stop();connectorOperation?.Cancel();releaseOperation?.Cancel();}
    internal void RefreshCalendarReminders()
    {
        calendarReminderTimer?.Stop();if(c.Calendar.Connection is not{Display:true,Reminders:true})return;
        calendarReminderTimer??=new DispatcherTimer{Interval=TimeSpan.FromSeconds(30)};
        calendarReminderTimer.Tick-=CalendarReminderTick;calendarReminderTimer.Tick+=CalendarReminderTick;calendarReminderTimer.Start();
    }
    private void CalendarReminderTick(object? sender,EventArgs args)
    {
        if(c.Busy||c.Calendar.Connection is not{Display:true,Reminders:true})return;if(remindedMeetings.Count>4096)remindedMeetings.Clear();var now=DateTimeOffset.UtcNow;
        foreach(var meeting in c.Calendar.Upcoming(now,100).Where(x=>!x.AllDay&&x.Start>=now&&x.Start<=now.AddMinutes(5)))if(remindedMeetings.Add(meeting.Id)&&(Application.Current is App app))app.ShowMeetingReminder(meeting.Title+" · "+meeting.When);
    }
    private async Task ConnectorActionAsync(Func<CancellationToken,Task> action)
    {
        if(connectorOperation is not null)return;using var source=new CancellationTokenSource(TimeSpan.FromSeconds(20));connectorOperation=source;
        try{await action(source.Token);RefreshCalendarReminders();Navigate("Connectors");}
        catch(OperationCanceledException){c.Notify("Connector action cancelled or timed out. Existing data is preserved.");}
        catch(Exception error)when(error is IOException or HttpRequestException or System.Text.Json.JsonException or InvalidOperationException or UnauthorizedAccessException){c.Notify(error is InvalidDataException?error.Message:"The connector is unavailable. Check the selected file or connection; cached data is unchanged.");}
        finally{connectorOperation=null;}
    }
    private UIElement ConnectorsPage()
    {
        var calendar=c.Calendar.Connection;var repo=c.GitHub.Repository;var name=Ui.Input(repo?.FullName??"");name.Height=36;name.VerticalScrollBarVisibility=ScrollBarVisibility.Disabled;AutomationProperties.SetName(name,"Public GitHub owner/repository");
        var githubConsent=false;var connect=Ui.AsyncButton("Connect public repository",()=>ConnectorActionAsync(token=>c.GitHub.ConnectAsync(name.Text.Trim(),token)));connect.IsEnabled=false;
        var calendarActions=new StackPanel{Orientation=Orientation.Horizontal};calendarActions.Children.Add(Ui.AsyncButton(calendar is null?"Import ICS…":"Choose another ICS…",async()=>{if(!Confirm("Allow SonaBar to read this selected local ICS file and store meeting titles/times for the next 90 days? Attendees, descriptions and attachments are not retained. No recording will start."))return;var picker=new Microsoft.Win32.OpenFileDialog{Filter="Calendar|*.ics",CheckFileExists=true};if(picker.ShowDialog(this)==true)await ConnectorActionAsync(token=>c.Calendar.ConnectAsync(picker.FileName,token));}));
        if(calendar is not null){calendarActions.Children.Add(Ui.AsyncButton("Test & sync",()=>ConnectorActionAsync(c.Calendar.SynchronizeAsync)));calendarActions.Children.Add(Ui.Button("Disconnect & delete",()=>{connectorOperation?.Cancel();c.Calendar.Disconnect();remindedMeetings.Clear();RefreshCalendarReminders();Navigate("Connectors");}));}
        var calendarIcon=Ui.Icon("M3,5H21V22H3ZM7,2V8M17,2V8M3,10H21",20);((FrameworkElement)calendarIcon).Margin=new Thickness(0,0,8,0);var calendarCard=Ui.Stack(Ui.Row(calendarIcon,Ui.Text("Local calendar",18)),Ui.Text(c.Calendar.Status.Message,13,true),Ui.Text("Permission: read one selected ICS file. Manual synchronization only; no file watcher or account.",13,true),calendarActions);
        if(calendar is not null)
        {
            calendarCard.Children.Add(Ui.Text("Source: "+Path.GetFileName(calendar.Source)+" · synchronized "+calendar.Synced.ToLocalTime().ToString("g"),12,true));
            calendarCard.Children.Add(Ui.SettingRow("Show upcoming meetings","Share titles/times with Home, Mini, Notetaker and tray only.",Ui.Check("",calendar.Display,value=>{c.Calendar.SetPermissions(value,calendar.Reminders);RefreshCalendarReminders();Navigate("Connectors");})));
            calendarCard.Children.Add(Ui.SettingRow("Five-minute reminders","Opt in to a local notification. Never starts recording; no remote polling.",Ui.Check("",calendar.Reminders,value=>{c.Calendar.SetPermissions(calendar.Display,value);RefreshCalendarReminders();Navigate("Connectors");})));
        }
        var githubIcon=Ui.Icon("M4,3H18V21H4ZM8,7H14M8,11H14M8,15H12",20);((FrameworkElement)githubIcon).Margin=new Thickness(0,0,8,0);var github=Ui.Stack(Ui.Row(githubIcon,Ui.Text("GitHub · public metadata",18)),Ui.Text(repo is null?"Disconnected":repo.FullName+" · "+repo.Language+" · "+repo.Stars+" stars",13),Ui.Text("Permission: public repository name, primary language, default branch and star count. No OAuth, tokens, code, private repositories or acoustic vocabulary boosting.",13,true),name,Ui.Check("I approve reading metadata for this exact public repository.",githubConsent,value=>{githubConsent=value;connect.IsEnabled=value;}),connect);
        if(repo is not null){github.Children.Add(Ui.Text("Last synchronized "+repo.Synced.ToLocalTime().ToString("g"),12,true));github.Children.Add(Ui.Row(Ui.AsyncButton("Test & sync",()=>ConnectorActionAsync(c.GitHub.SynchronizeAsync)),Ui.Button("Disconnect & delete",()=>{connectorOperation?.Cancel();c.GitHub.Disconnect();Navigate("Connectors");})));}
        return Ui.Stack(Ui.Card(calendarCard),Ui.Card(github),Ui.Card(Ui.Text("Developer workspace",18),Ui.Text("Reuse the approved local Git workspace and command-driven VS Code adapter. No background repository scanning or cloud context collection.",13,true),Ui.Button("Vibe Coding settings",()=>Navigate("Vibe Coding"))),Ui.Card(Ui.Text("External calendars",18),Ui.Text("Google Calendar and Outlook: not configured. A registered OAuth desktop application, minimal read scopes and secure token storage are required before these providers can be enabled. CalDAV is evaluated for a later self-hosted adapter.",13,true),Ui.Text("Gmail, Notion and Slack are deferred. No credentials or message content are requested.",13,true)));
    }
    internal async Task CheckReleasesAsync(bool automatic=false)
    {
        if(releaseOperation is not null)return;
        if(automatic)
        {
            if(!c.Settings.GithubUpdateChecks)return;
            try{var path=Path.Combine(Brand.DataRoot,"release-check.json");if(File.Exists(path)){releaseCheck=System.Text.Json.JsonSerializer.Deserialize<ReleaseCheck>(await File.ReadAllTextAsync(path));if(releaseCheck?.Channel==c.Settings.ReleaseChannel&&DateTimeOffset.UtcNow-releaseCheck.Checked<TimeSpan.FromHours(24))return;}}catch(Exception error)when(error is IOException or System.Text.Json.JsonException){}
        }
        using var source=new CancellationTokenSource(TimeSpan.FromSeconds(20));releaseOperation=source;
        try
        {
            using var http=new HttpClient{Timeout=TimeSpan.FromSeconds(15)};var service=new GitHubReleaseService(http);releaseCheck=await service.CheckAsync(c.Settings.ReleaseChannel,Version.Parse(Brand.Version),source.Token);releaseStatus=releaseCheck.Message;
            var path=Path.Combine(Brand.DataRoot,"release-check.json");var temporary=path+".tmp";try{await File.WriteAllTextAsync(temporary,System.Text.Json.JsonSerializer.Serialize(releaseCheck),source.Token);File.Move(temporary,path,true);}finally{if(File.Exists(temporary))File.Delete(temporary);}
        }
        catch(Exception error)when(error is HttpRequestException or IOException or OperationCanceledException or System.Text.Json.JsonException){releaseStatus="Release check failed or timed out. You can keep using SonaBar offline. Cached information, if any, is not a fresh check.";}
        finally{releaseOperation=null;if(!automatic)Navigate("Updates");}
    }
    private UIElement UpdateCenter()
    {
        if(!releaseCacheRead){releaseCacheRead=true;try{var path=Path.Combine(Brand.DataRoot,"release-check.json");if(File.Exists(path)&&new FileInfo(path).Length<2_000_000){var cached=System.Text.Json.JsonSerializer.Deserialize<ReleaseCheck>(File.ReadAllText(path));if(cached?.Channel==c.Settings.ReleaseChannel){releaseCheck=cached;releaseStatus="Cached result · "+cached.Message;}}}catch(Exception error)when(error is IOException or System.Text.Json.JsonException){}}
#if SONABAR_DEVELOPMENT
        const string installation="Development installation · kept separate from stable releases";
#else
        const string installation="Installed build · release channels never replace development builds automatically";
#endif
        var build=System.Reflection.Assembly.GetExecutingAssembly().GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute),false).OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion??Brand.Version;
        var channel=Ui.Choice(new[]{"stable","development"},c.Settings.ReleaseChannel,value=>{c.Settings.ReleaseChannel=value;c.SaveDesktopPreferences();releaseCheck=null;releaseStatus="Channel changed. Check releases to refresh.";Navigate("Updates");});
        var stack=Ui.Stack(Ui.Card(Ui.Text("SonaBar "+Brand.Version,20),Ui.Text("Build "+build,12,true),Ui.Text(installation,13,true),Ui.SettingRow("Release channel","Stable includes published stable releases; development includes prereleases only.",channel),Ui.SettingRow("Automatic checks","Off by default. At most one startup check per 24 hours. No automatic download or installation.",Ui.Check("",c.Settings.GithubUpdateChecks,value=>{c.Settings.GithubUpdateChecks=value;c.SaveDesktopPreferences();})),Ui.Row(Ui.AsyncButton("Check for updates",()=>CheckReleasesAsync()),Ui.Button("Cancel",()=>releaseOperation?.Cancel())),Ui.Text(releaseStatus,13,true)),Ui.Card(Ui.Text("Installation safety",16),Ui.Text("GitHub SHA-256 confirms download integrity against release metadata; it does not independently authenticate the publisher. No trusted publisher signing key is configured. In-app installation is unavailable and downloaded packages are never executed, including when quitting.",13,true)));
        if(releaseCheck?.Latest is {} release)
        {
            var details=Ui.Stack(Ui.Text(release.Tag,18),Ui.Text("Last checked "+releaseCheck.Checked.ToLocalTime().ToString("g"),12,true),Ui.Text(release.Notes,13,true));
            if(release.Packages.Length==0)details.Children.Add(Ui.Text("No supported Windows package is published for this release.",13,true));
            foreach(var package in release.Packages)
            {
                var status=Ui.Text(package.Sha256 is null?"No SHA-256 digest; download unavailable.":"Not downloaded · integrity only, publisher trust unavailable",12,true);details.Children.Add(Ui.Text(package.Name,13));details.Children.Add(status);
                if(package.Sha256 is not null){var progress=new ProgressBar{Minimum=0,Maximum=1,Height=4,Margin=new Thickness(0,4,0,8)};AutomationProperties.SetName(progress,"Package download progress");details.Children.Add(progress);details.Children.Add(Ui.AsyncButton("Download package",async()=>{if(releaseOperation is not null||!Confirm("Download this package from the official SonaBar GitHub repository? It will be checked for integrity but will not be executed or installed."))return;using var source=new CancellationTokenSource(TimeSpan.FromMinutes(10));releaseOperation=source;try{using var http=new HttpClient{Timeout=TimeSpan.FromMinutes(10)};await new GitHubReleaseService(http).DownloadAsync(package,Path.Combine(Brand.DataRoot,"Updates"),new Progress<double>(value=>progress.Value=value),source.Token);status.Text="SHA-256 integrity passed · not authenticated for installation";}catch(Exception error)when(error is HttpRequestException or IOException or OperationCanceledException){status.Text="Download failed, was cancelled or failed integrity verification. Nothing was installed.";}finally{releaseOperation=null;}}));}
            }
            stack.Children.Add(Ui.Card(details));
        }
        return stack;
    }
}
