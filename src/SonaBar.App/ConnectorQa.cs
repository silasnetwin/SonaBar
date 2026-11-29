using System.Diagnostics;
using System.Text.Json;
using System.Windows.Automation;
using SonaBar.Storage;

namespace SonaBar.App;

internal static class ConnectorQa
{
    internal static async Task RunAsync(MainWindow window,AppController c,DesktopTrayMenu tray,string root,bool live=false)
    {
        var checks=new Dictionary<string,bool>();window.Title="SonaBar · DEVELOPMENT PREVIEW — public calendar fixture";window.Width=1060;window.Height=770;window.Show();window.Activate();
        checks["connectors-default-disconnected"]=!c.Calendar.Status.Connected&&!c.GitHub.Status.Connected;checks["network-checks-default-off"]=!c.Settings.GithubUpdateChecks;checks["mcp-default-off"]=!c.Settings.McpEnabled;
        var today=DateTime.UtcNow.Date.AddDays(1).ToString("yyyyMMdd");var path=Path.Combine(root,"public-calendar.ics");await File.WriteAllTextAsync(path,$"BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//SonaBar QA//EN\r\nBEGIN:VEVENT\r\nUID:public-review\r\nDTSTART:{today}T100000Z\r\nDTEND:{today}T110000Z\r\nSUMMARY:Product design review\r\nRRULE:FREQ=DAILY;COUNT=3\r\nEND:VEVENT\r\nEND:VCALENDAR\r\n");
        using var process=Process.GetCurrentProcess();process.Refresh();var before=process.WorkingSet64;var clock=Stopwatch.StartNew();await c.Calendar.ConnectAsync(path,default);clock.Stop();checks["calendar-imported"]=c.Calendar.Upcoming(DateTimeOffset.UtcNow).Count==3;checks["calendar-restart-persistence"]=new CalendarConnector(root).Upcoming(DateTimeOffset.UtcNow).Count==3;checks["reminders-off-after-import"]=!c.Calendar.Connection!.Reminders;
        if(live){try{await c.GitHub.ConnectAsync("silasnetwin/SonaBar",default);checks["official-public-repository-live"]=c.GitHub.Repository?.FullName=="silasnetwin/SonaBar";}catch(Exception error){await File.WriteAllTextAsync(Path.Combine(root,"live-repository-unavailable.txt"),error.GetType().Name);checks["official-public-repository-live"]=false;}}
        foreach(var theme in new[]{"Light","Dark"})
        {
            Theme.Apply(theme);
            foreach(var page in new[]{"Connectors","Updates","Overview","Meetings","Mini","General","About"})
            {
                window.Navigate(page);await Task.Delay(160);window.UpdateLayout();WindowCapture.Save(window,Path.Combine(root,$"e-{page}-{theme}.png"));
                if(page=="Connectors"){var scroll=DesktopQa.Descendants<ScrollViewer>(window).Single(x=>AutomationProperties.GetName(x)=="Settings content");scroll.ScrollToBottom();await Task.Delay(80);WindowCapture.Save(window,Path.Combine(root,"e-connectors-details-"+theme+".png"));}
                if(page=="Overview"||page=="Meetings"||page=="Mini")checks[$"calendar-visible-{page}-{theme}"]=DesktopQa.Descendants<TextBlock>(window).Any(x=>x.Text=="Product design review");
                if(page=="Updates")checks["install-safety-"+theme]=DesktopQa.Descendants<TextBlock>(window).Any(x=>x.Text.Contains("In-app installation is unavailable"));
            }
            var menu=tray.Build();var upcoming=menu.Items.OfType<MenuItem>().Single(x=>x.Header is string name&&name=="Upcoming meetings");checks["tray-meetings-"+theme]=upcoming.Items.OfType<MenuItem>().Count()==4;
            menu.StaysOpen=true;menu.PlacementTarget=(UIElement)window.Content;menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Center;menu.IsOpen=true;await Task.Delay(100);WindowCapture.SaveHandle(((System.Windows.Interop.HwndSource)PresentationSource.FromVisual(menu)).Handle,Path.Combine(root,"e-tray-"+theme+".png"));upcoming.Focus();upcoming.IsSubmenuOpen=true;upcoming.ApplyTemplate();upcoming.UpdateLayout();await Task.Delay(160);var submenu=upcoming.Items.OfType<MenuItem>().First();var submenuSource=PresentationSource.FromVisual(submenu) as System.Windows.Interop.HwndSource;if(submenuSource is null){window.Activate();menu.IsOpen=true;upcoming.Focus();upcoming.IsSubmenuOpen=true;await Task.Delay(200);submenuSource=PresentationSource.FromVisual(submenu) as System.Windows.Interop.HwndSource;}if(submenuSource is null)throw new InvalidOperationException("The tray submenu closed before capture.");WindowCapture.SaveHandle(submenuSource.Handle,Path.Combine(root,"e-tray-meetings-"+theme+".png"));menu.IsOpen=false;
            using(var panel=new ClosingWindow(new MiniPanelWindow(c,window))){panel.Window.Show();await Task.Delay(100);WindowCapture.Save(panel.Window,Path.Combine(root,"e-mini-panel-"+theme+".png"));}
        }
        window.Navigate("Connectors");window.Width=900;window.Height=650;await Task.Delay(150);WindowCapture.Save(window,Path.Combine(root,"e-connectors-small.png"));window.Width=1060;window.Height=770;
        if(live){foreach(var channel in new[]{"stable","development"}){c.Settings.ReleaseChannel=channel;await window.CheckReleasesAsync();var result=Path.Combine(root,"release-check.json");checks["official-releases-live-"+channel]=File.Exists(result)&&System.Text.Json.JsonDocument.Parse(await File.ReadAllTextAsync(result)).RootElement.GetProperty("Channel").GetString()==channel;if(File.Exists(result))File.Copy(result,Path.Combine(root,"official-releases-"+channel+".json"),true);foreach(var theme in new[]{"Light","Dark"}){Theme.Apply(theme);window.Navigate("Updates");await Task.Delay(100);WindowCapture.Save(window,Path.Combine(root,"e-updates-checked-"+channel+"-"+theme+".png"));}}}
        c.GitHub.Disconnect();checks["repository-disconnected"]=c.GitHub.Repository is null;
        c.Calendar.SetPermissions(false,false);checks["display-permission-enforced"]=c.Calendar.Upcoming(DateTimeOffset.UtcNow).Count==0;c.Calendar.Disconnect();checks["disconnect-deletes-local-data"]=!File.Exists(Path.Combine(root,"calendar-connector.json"));await c.Calendar.ConnectAsync(path,default);c.Calendar.SetPermissions(true,true);window.RefreshCalendarReminders();window.StopConnectorWork();checks["no-microphone"]=!c.Audio.IsCapturing;checks["dictation-metrics-unchanged"]=c.History.Insights().Lifetime.Count==0;
        window.Navigate("Connectors");await Task.Delay(150);process.Refresh();var cpuStart=process.TotalProcessorTime;var residentStart=process.WorkingSet64;var idle=Stopwatch.StartNew();await Task.Delay(15000);process.Refresh();await File.WriteAllTextAsync(Path.Combine(root,"e-performance.json"),JsonSerializer.Serialize(new{scope="Isolated desktop with no speech model loaded; local calendar imported; no connector workers or microphone; 15-second idle observation after UI QA",importMs=clock.Elapsed.TotalMilliseconds,initialResidentBytes=before,residentStartBytes=residentStart,residentEndBytes=process.WorkingSet64,totalCapacityCpuPercent=(process.TotalProcessorTime-cpuStart).TotalSeconds/idle.Elapsed.TotalSeconds/Environment.ProcessorCount*100,threads=process.Threads.Count},new JsonSerializerOptions{WriteIndented=true}));
        await File.WriteAllTextAsync(Path.Combine(root,"e-qa-checks.json"),JsonSerializer.Serialize(checks,new JsonSerializerOptions{WriteIndented=true}));if(checks.Any(x=>!x.Value))throw new InvalidOperationException("Connector QA failed: "+string.Join(",",checks.Where(x=>!x.Value).Select(x=>x.Key)));
    }
    private sealed class ClosingWindow(Window window):IDisposable{internal Window Window=>window;public void Dispose()=>window.Close();}
}
