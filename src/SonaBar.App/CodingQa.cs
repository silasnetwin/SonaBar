using System.Diagnostics;
using System.Text.Json;
using System.Windows.Automation;

namespace SonaBar.App;

internal static class CodingQa
{
    internal static async Task RunAsync(MainWindow window,AppController c,string root)
    {
        c.Settings.SpeechModel="parakeet-tdt-0.6b-v3";c.Settings.UseCustomSpeechModel=true;c.Settings.AutoQuality=false;
        var fixture=Path.Combine(root,"ApprovedDemo");Directory.CreateDirectory(fixture);
        var start=new ProcessStartInfo("git"){WorkingDirectory=fixture,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add("init");using(var git=Process.Start(start)!){await git.WaitForExitAsync();if(git.ExitCode!=0)throw new InvalidOperationException("Git fixture failed.");}
        await File.WriteAllTextAsync(Path.Combine(fixture,"MainWindow.cs"),"public class BuildReport { public void AppController() {} }");await File.WriteAllTextAsync(Path.Combine(fixture,"AppController.cs"),"public class ProjectEngine {}");await File.WriteAllTextAsync(Path.Combine(fixture,".gitignore"),"ignored/\n");Directory.CreateDirectory(Path.Combine(fixture,"ignored"));await File.WriteAllTextAsync(Path.Combine(fixture,"ignored","Secret.cs"),"class NotApproved {}");
        var checks=new Dictionary<string,bool>();checks["disabled-by-default"]=!c.Settings.VibeCodingEnabled;
        var clock=Stopwatch.StartNew();await c.Workspace.RefreshAsync(fixture,CancellationToken.None);var firstMs=clock.Elapsed.TotalMilliseconds;await c.Workspace.RefreshAsync(fixture,CancellationToken.None);checks["incremental-no-source-reread"]=c.Workspace.LastSourceBytesRead==0&&c.Workspace.LastReusedFiles==2;
        checks["ignored-excluded"]=!c.Workspace.Terms.Any(x=>x.Text=="NotApproved");checks["evidence-correction"]=c.Workspace.Correct("Main Window C S",[])=="MainWindow.cs";checks["prose-preserved"]=c.Workspace.Correct("Please build report tomorrow",[])=="Please build report tomorrow";
        var shortText="class Build Report";var longText=string.Join(" ",Enumerable.Repeat("Please keep my natural German and English vocabulary. class Build Report",30));
        object Measure(string text,WorkspaceVocabulary? selected=null){var index=selected??c.Workspace;for(var i=0;i<5;i++)index.Correct(text,[]);var samples=new List<double>();var before=GC.GetAllocatedBytesForCurrentThread();for(var i=0;i<100;i++){var timer=Stopwatch.StartNew();index.Correct(text,[]);samples.Add(timer.Elapsed.TotalMilliseconds);}samples.Sort();return new{Characters=text.Length,MedianMs=samples[50],P95Ms=samples[94],AllocatedBytesPerCall=(GC.GetAllocatedBytesForCurrentThread()-before)/100};}
        var shortResult=Measure(shortText);var longResult=Measure(longText);
        await File.WriteAllTextAsync(Path.Combine(root,"coding-performance.json"),JsonSerializer.Serialize(new{FirstIndexMs=firstMs,SourceFiles=c.Workspace.Snapshot!.Sources.Count,Terms=c.Workspace.Count,Short=shortResult,Long=longResult,Scope="Public fixture, pure post-recognition correction. Not ASR or insertion latency."},new JsonSerializerOptions{WriteIndented=true}));
        if(Environment.GetEnvironmentVariable("SONABAR_CODING_BENCH_ROOT") is {} benchRoot)
        {
            var real=new WorkspaceVocabulary(Path.Combine(root,"RealRepoBenchmark"));using var process=Process.GetCurrentProcess();process.Refresh();var cpuBefore=process.TotalProcessorTime;var residentBefore=process.WorkingSet64;var timing=Stopwatch.StartNew();await real.RefreshAsync(benchRoot,CancellationToken.None);var elapsed=timing.Elapsed.TotalMilliseconds;process.Refresh();var indexCpuMs=(process.TotalProcessorTime-cpuBefore).TotalMilliseconds;var residentAfter=process.WorkingSet64;var bytes=real.LastSourceBytesRead;await real.RefreshAsync(benchRoot,CancellationToken.None);
            await File.WriteAllTextAsync(Path.Combine(root,"coding-real-repository-performance.json"),JsonSerializer.Serialize(new{FirstIndexMs=elapsed,IndexProcessCpuMs=indexCpuMs,AverageTotalMachineCpuPercent=100*indexCpuMs/elapsed/Environment.ProcessorCount,ResidentBefore=residentBefore,ResidentAfter=residentAfter,SourceFiles=real.Snapshot!.Sources.Count,Terms=real.Count,FirstSourceBytes=bytes,IncrementalSourceBytes=real.LastSourceBytesRead,ReusedFiles=real.LastReusedFiles,Short=Measure("class App Controller",real),Long=Measure(longText,real),Scope="Explicit SonaBar source checkout, isolated snapshot. No personal app connection or speech/audio benchmark."},new JsonSerializerOptions{WriteIndented=true}));real.Disconnect();
        }
        window.Title="SonaBar · DEVELOPMENT PREVIEW — public coding fixture";window.Width=1060;window.Height=770;window.Show();window.Activate();
        foreach(var theme in new[]{"Light","Dark"})
        {
            Theme.Apply(theme);window.Navigate("Vibe Coding");await Task.Delay(200);WindowCapture.Save(window,Path.Combine(root,"vibe-coding-"+theme+".png"));
            var content=DesktopQa.Descendants<ScrollViewer>(window).Single(x=>AutomationProperties.GetName(x)=="Settings content");content.ScrollToBottom();await Task.Delay(100);WindowCapture.Save(window,Path.Combine(root,"vibe-coding-lower-"+theme+".png"));checks["settings-scroll-"+theme]=content.VerticalOffset>0;
            var input=DesktopQa.Descendants<TextBox>(window).Single(x=>AutomationProperties.GetName(x)=="Coding correction test phrase");input.Text="class Build Report";DesktopQa.Descendants<Button>(window).Single(x=>AutomationProperties.GetName(x)=="Preview correction").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));checks["preview-real-action-"+theme]=DesktopQa.Descendants<TextBlock>(window).Any(x=>x.Text=="class BuildReport");
            DesktopQa.Descendants<Button>(window).Single(x=>AutomationProperties.GetName(x)=="Create VS Code pairing").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));var bridge=new WorkspaceHandoff(root);checks["pairing-created-"+theme]=bridge.Paired;
            DesktopQa.Descendants<Button>(window).Single(x=>AutomationProperties.GetName(x)=="Revoke IDE pairing").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));checks["pairing-revoked-"+theme]=!bridge.Paired;
            window.Width=760;await Task.Delay(100);WindowCapture.Save(window,Path.Combine(root,"vibe-coding-narrow-"+theme+".png"));window.Width=1060;
        }
        c.Settings.VibeCodingEnabled=true;c.SaveDesktopPreferences();checks["preferences-persist"]=new SonaBar.Storage.SettingsStore(root).Load().VibeCodingEnabled;
        c.Workspace.Disconnect();checks["disconnect-removes-cache"]=new WorkspaceVocabulary(root).Snapshot is null&&c.Workspace.Count==0;
        await File.WriteAllTextAsync(Path.Combine(root,"coding-checks.json"),JsonSerializer.Serialize(checks,new JsonSerializerOptions{WriteIndented=true}));
        if(checks.Any(x=>!x.Value))throw new InvalidOperationException("Coding QA failed: "+string.Join(",",checks.Where(x=>!x.Value).Select(x=>x.Key)));
    }
}
