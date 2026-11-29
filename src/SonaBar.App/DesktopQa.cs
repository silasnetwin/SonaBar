using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using SonaBar.Core;

namespace SonaBar.App;

/// <summary>Explicit isolated smoke mode only. Exercises real controls on its own seeded store.</summary>
internal static class DesktopQa
{
    internal static async Task RunAsync(MainWindow window,AppController c,RecordingOverlay overlay,DesktopTrayMenu tray,string root,bool allowMicrophone=false)
    {
        window.IsVisibleChanged+=(_,_)=>File.AppendAllText(Path.Combine(root,"window-lifecycle.log"),DateTimeOffset.UtcNow+" visible="+window.IsVisible+" state="+window.WindowState+Environment.NewLine);
        window.Closing+=(_,args)=>File.AppendAllText(Path.Combine(root,"window-lifecycle.log"),DateTimeOffset.UtcNow+" closing cancel="+args.Cancel+Environment.NewLine);
        window.WindowState=WindowState.Normal;window.Width=1060;window.Height=770;window.Navigate("Overview");window.Show();window.Activate();await Task.Delay(200);
        var checks=new Dictionary<string,bool>();
        var startAction=Descendants<Button>(window).Single(x=>x.Content is string text&&text=="Start dictation");c.Paused=true;await Task.Delay(100);checks["paused-start-disabled"]=!startAction.IsEnabled&&Descendants<TextBlock>(window).Any(x=>x.Text=="Paused");c.Paused=false;await Task.Delay(100);checks["resume-start-enabled"]=startAction.IsEnabled;

        foreach(var theme in new[]{"Light","Dark"})
        {
            window.Show();window.WindowState=WindowState.Normal;window.Activate();Theme.Apply(theme);window.Navigate("Overview");await Task.Delay(250);WindowCapture.Save(window,Path.Combine(root,"desktop-home-"+theme+".png"));
            window.Navigate("Mini");await Task.Delay(150);WindowCapture.Save(window,Path.Combine(root,"desktop-mini-settings-"+theme+".png"));
            window.Navigate("Advanced");await Task.Delay(160);window.UpdateLayout();
            var content=Descendants<ScrollViewer>(window).Single(x=>AutomationProperties.GetName(x)=="Settings content");var navigation=Descendants<ScrollViewer>(window).Single(x=>AutomationProperties.GetName(x)=="Settings categories");
            content.ScrollToBottom();await Task.Delay(140);checks["settings-independent-"+theme]=content.ScrollableHeight>0&&content.VerticalOffset>0&&navigation.VerticalOffset==0;WindowCapture.Save(window,Path.Combine(root,"desktop-performance-scrolled-"+theme+".png"));content.ScrollToTop();window.Navigate("Mini");
            window.Show();window.WindowState=WindowState.Normal;window.Activate();
            var menu=tray.Build();menu.StaysOpen=true;menu.PlacementTarget=(UIElement)window.Content;menu.Placement=PlacementMode.Center;menu.IsOpen=true;await Task.Delay(180);
            var handle=((HwndSource)PresentationSource.FromVisual(menu)).Handle;WindowCapture.SaveHandle(handle,Path.Combine(root,"desktop-tray-"+theme+".png"));
            var paste=menu.Items.OfType<MenuItem>().Single(x=>(string)x.Header=="Paste last transcript");checks["empty-replay-disabled-"+theme]=!paste.IsEnabled;
            var profile=menu.Items.OfType<MenuItem>().Single(x=>(string)x.Header=="Processing profile");menu.IsOpen=true;profile.Focus();profile.IsSubmenuOpen=true;profile.ApplyTemplate();profile.UpdateLayout();await Task.Delay(220);
            var submenuSource=PresentationSource.FromVisual((Visual)profile.Items[0]) as HwndSource;
            if(submenuSource is null)
            {
                await File.WriteAllTextAsync(Path.Combine(root,"submenu-debug.json"),JsonSerializer.Serialize(new{window.IsVisible,window.WindowState,menuOpen=menu.IsOpen,submenuOpen=profile.IsSubmenuOpen,profileEnabled=profile.IsEnabled,profile.HasItems,profile.IsLoaded,busy=c.Busy}));
                window.Show();window.WindowState=WindowState.Normal;window.Activate();menu.IsOpen=true;profile.Focus();profile.IsSubmenuOpen=true;await Task.Delay(200);submenuSource=PresentationSource.FromVisual((Visual)profile.Items[0]) as HwndSource;
                if(submenuSource is null)throw new InvalidOperationException("The test submenu closed before capture.");
            }
            WindowCapture.SaveHandle(submenuSource.Handle,Path.Combine(root,"desktop-profiles-"+theme+".png"));
            profile.IsSubmenuOpen=false;menu.IsOpen=false;
        }
        window.Navigate("Mini");await Task.Delay(100);var before=WindowCapture.GetForegroundWindow();c.Settings.ShowMiniWhenIdle=true;c.Settings.AutoHideMini=false;c.SaveDesktopPreferences();await Task.Delay(250);
        overlay.ShowHoverControls();await Task.Delay(180);
        var toolbar=Application.Current.Windows.OfType<MiniToolbar>().Single(x=>x.IsVisible);
        checks["hover-does-not-activate"]=before!=0&&before==WindowCapture.GetForegroundWindow();checks["idle-waveform-stopped"]=!overlay.IsWaveformAnimating;checks["capsule-size"]=overlay.Width==76&&overlay.Height==29;
        WindowCapture.Save(overlay,Path.Combine(root,"desktop-mini-idle.png"));WindowCapture.Save(toolbar,Path.Combine(root,"desktop-mini-hover.png"));
        foreach(var theme in new[]{"Light","Dark"}){Theme.Apply(theme);await Task.Delay(100);WindowCapture.Save(toolbar,Path.Combine(root,"desktop-mini-hover-"+theme+".png"));}
        var more=Descendants<Button>(toolbar).Single(x=>AutomationProperties.GetName(x)=="SonaBar Mini panel");more.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(180);
        var panel=Application.Current.Windows.OfType<MiniPanelWindow>().Single(x=>x.IsVisible);WindowCapture.Save(panel,Path.Combine(root,"desktop-mini-panel.png"));foreach(var theme in new[]{"Light","Dark"}){Theme.Apply(theme);await Task.Delay(100);WindowCapture.Save(panel,Path.Combine(root,"desktop-mini-panel-"+theme+".png"));}checks["panel-does-not-record"]=!c.Audio.IsCapturing;panel.Close();
        var model=c.Settings.SpeechModel;var menu2=tray.Build();var profiles=menu2.Items.OfType<MenuItem>().Single(x=>(string)x.Header=="Processing profile");var eco=profiles.Items.OfType<MenuItem>().Single(x=>(string)x.Header=="Eco");eco.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        checks["eco-persists-without-model-switch"]=c.SettingsStore.Load().QuietMode&&c.Settings.SpeechModel==model;
        c.Settings.QuietMode=false;c.ApplyEngineSettings();c.SaveDesktopPreferences();
        foreach(var width in new[]{760d,1060d})
        {window.WindowState=WindowState.Normal;window.Width=width;window.Height=770;window.Navigate("Overview");await Task.Delay(250);WindowCapture.Save(window,Path.Combine(root,"desktop-home-width-"+width+".png"));}
        var targetPath=Environment.GetEnvironmentVariable("SONABAR_OWNED_TARGET");
        if(!string.IsNullOrEmpty(targetPath))
        {
            window.Show();window.WindowState=WindowState.Normal;window.Activate();await Task.Delay(150);
            var directory=Path.Combine(root,"owned-target");Directory.CreateDirectory(directory);
            using var target=Process.Start(new ProcessStartInfo(targetPath){Arguments="--owned-input-target \""+directory+"\"",UseShellExecute=false,CreateNoWindow=true})!;
            var ready=Path.Combine(directory,"target-ready.json");var watch=Stopwatch.StartNew();while(!File.Exists(ready)&&watch.Elapsed<TimeSpan.FromSeconds(10))await Task.Delay(100);
            using var info=JsonDocument.Parse(await File.ReadAllTextAsync(ready));var hwnd=(nint)info.RootElement.GetProperty("hwnd").GetInt64();
            await File.WriteAllTextAsync(Path.Combine(root,"desktop-target-focus-ready.json"),JsonSerializer.Serialize(new{pid=target.Id,hwnd=hwnd.ToInt64()}));
            var focusDeadline=Stopwatch.StartNew();while(!File.Exists(Path.Combine(root,"desktop-target-focused"))&&focusDeadline.Elapsed<TimeSpan.FromSeconds(12))await Task.Delay(100);
            GetWindowThreadProcessId(WindowCapture.GetForegroundWindow(),out var foregroundPid);
            if(foregroundPid!=target.Id)throw new InvalidOperationException("Owned target could not acquire focus; no input sent.");
            c.RememberForegroundWindow();window.Activate();await Task.Delay(100);c.SetResult("SonaBar owned replay test.");var wordsBefore=c.History.Insights().Lifetime.Sum(x=>x.Words);var timer=Stopwatch.StartNew();await c.PasteLastTranscriptAsync();timer.Stop();
            checks["replay-does-not-inflate-usage"]=wordsBefore==c.History.Insights().Lifetime.Sum(x=>x.Words);
            PostMessage(hwnd,0x0010,0,0);await target.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
            using var result=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(directory,"target-result.json")));
            checks["owned-replay-exact"]=result.RootElement.GetProperty("matched").GetBoolean();checks["owned-replay-no-enter"]=result.RootElement.GetProperty("enters").GetInt32()==0;
            await File.WriteAllTextAsync(Path.Combine(root,"desktop-replay.json"),JsonSerializer.Serialize(new{milliseconds=timer.Elapsed.TotalMilliseconds,scope="Explicit replay into a test-owned WPF field. No ASR, microphone or browser claim."}));
            c.SetResult("");
        }
        if(checks.Any(x=>!x.Value))throw new InvalidOperationException("Desktop QA failed: "+string.Join(", ",checks.Where(x=>!x.Value).Select(x=>x.Key)));
        if(allowMicrophone)
        {
            var path=Path.Combine(root,"Temp","approved-mini-microphone.wav");Directory.CreateDirectory(Path.GetDirectoryName(path)!);var samples=0;float peak=0;var levelGate=new object();
            Action<float> level=value=>{Interlocked.Increment(ref samples);lock(levelGate)peak=Math.Max(peak,value);overlay.Dispatcher.BeginInvoke(()=>overlay.AddLevel(value));};
            var focus=WindowCapture.GetForegroundWindow();c.Audio.Level+=level;
            try{overlay.SetState(OperationState.Recording);c.Audio.Start(path,CaptureMode.Microphone,c.Settings.MicrophoneId);await Task.Delay(1200);WindowCapture.Save(overlay,Path.Combine(root,"desktop-mini-real-microphone.png"));await Task.Delay(800);}
            finally{await c.Audio.StopAsync();c.Audio.Level-=level;File.Delete(path);overlay.SetState(OperationState.Idle);}
            await File.WriteAllTextAsync(Path.Combine(root,"microphone-check.json"),JsonSerializer.Serialize(new{samples,peak,capturingAfterStop=c.Audio.IsCapturing,audioDeleted=!File.Exists(path),focusRetained=focus==WindowCapture.GetForegroundWindow(),scope="One explicitly approved two-second default-microphone capture. No recognition or insertion."}));
        }
        window.WindowState=WindowState.Normal;window.Navigate("Overview");window.Width=1060;window.Activate();overlay.Dismiss();await Task.Delay(250);
        await File.WriteAllTextAsync(Path.Combine(root,"desktop-qa-ready.json"),JsonSerializer.Serialize(new{pid=Environment.ProcessId}));
        await Gate(root,"desktop-continue-baseline");
        c.ShowMini();await Task.Delay(250);checks["idle-mini-stays-static"]=!overlay.IsWaveformAnimating&&!c.Audio.IsCapturing;
        await File.WriteAllTextAsync(Path.Combine(root,"desktop-mini-ready.json"),"{}");await Gate(root,"desktop-continue-mini");
        await File.WriteAllTextAsync(Path.Combine(root,"desktop-qa.json"),JsonSerializer.Serialize(checks));
        overlay.Dismiss();if(checks.Any(x=>!x.Value))throw new InvalidOperationException("Desktop QA failed: "+string.Join(", ",checks.Where(x=>!x.Value).Select(x=>x.Key)));
    }
    private static async Task Gate(string root,string name){var watch=Stopwatch.StartNew();while(!File.Exists(Path.Combine(root,name))&&watch.Elapsed<TimeSpan.FromSeconds(90))await Task.Delay(200);}
    internal static IEnumerable<T> Descendants<T>(DependencyObject root) where T:DependencyObject
    {for(var i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){var child=VisualTreeHelper.GetChild(root,i);if(child is T value)yield return value;foreach(var nested in Descendants<T>(child))yield return nested;}}
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint handle);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint handle,out int processId);
    [DllImport("user32.dll")] private static extern bool PostMessage(nint handle,uint message,nint w,nint l);
}
