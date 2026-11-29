using System.Text.Json;
using System.Windows.Automation;
using System.Windows.Media.Imaging;

namespace SonaBar.App;

internal static class InsightsQa
{
    internal static async Task RunAsync(MainWindow window,AppController c,string root,bool seeded=true)
    {
        var checks=new Dictionary<string,bool>();window.Title="SonaBar · DEVELOPMENT PREVIEW — scripted statistics";window.Width=1060;window.Height=770;window.Show();window.Activate();
        c.Settings.SpeechModel="parakeet-tdt-0.6b-v3";c.Settings.UseCustomSpeechModel=true;c.Settings.AutoQuality=false;
        for(var i=0;i<(seeded?60:0);i++)
        {
            var text="one two three four five six seven eight nine ten eleven twelve";
            c.History.AddDeliveredDictation(new(0,new DateTimeOffset(DateTime.Today.AddDays(-i).AddHours(12)),text,i%3==0?text.ToUpperInvariant():text,6+i%4,i%3==0?"en":i%3==1?"de":"auto",new[]{"chrome.exe","Code.exe","DiscordCanary.exe"}[i%3],"controlled-test"){DeliveryId="milestone-b-"+i,ElapsedSeconds=8+i%4,ProcessingSeconds=2,RecognitionSeconds=.5+i%4*.1,InsertionSeconds=.1},DeliveryOutcome.Confirmed,false);
        }
        c.Settings.ApplicationCategories["Code.exe"]="Documents";c.Settings.ApplicationCategories["DiscordCanary.exe"]="Personal messages";
        foreach(var theme in new[]{"Light","Dark"})
        {
            Theme.Apply(theme);window.Navigate("Statistics");await Task.Delay(100);
            DesktopQa.Descendants<Button>(window).Single(x=>AutomationProperties.GetName(x)=="Your usage").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(250);window.UpdateLayout();
            WindowCapture.Save(window,Path.Combine(root,"insights-"+theme+".png"));
            var scrolls=DesktopQa.Descendants<System.Windows.Controls.ScrollViewer>(window).ToArray();checks["usage-no-page-overflow-"+theme]=scrolls.All(x=>x.ScrollableHeight<=1);
            var selector=DesktopQa.Descendants<ComboBox>(window).Single(x=>AutomationProperties.GetName(x)=="Insights period");
            foreach(var (period,expected) in new[]{("Today",12),("This week",12*(((int)DateTime.Today.DayOfWeek+6)%7+1)),("This month",12*Math.Min(60,DateTime.Today.Day)),("This year",12*Math.Min(60,DateTime.Today.DayOfYear)),("All time",720)})
            {
                selector.SelectedItem=period;await Task.Delay(30);
                var number=DesktopQa.Descendants<TextBlock>(window).Single(x=>AutomationProperties.GetName(x)=="Words dictated value");checks["period-"+period+"-"+theme]=number.Text==(seeded?expected:0).ToString("N0");
            }
            selector.SelectedItem="All time";
            var voice=DesktopQa.Descendants<Button>(window).Single(x=>AutomationProperties.GetName(x)=="Your voice");voice.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(180);WindowCapture.Save(window,Path.Combine(root,"voice-"+theme+".png"));checks["voice-no-page-overflow-"+theme]=DesktopQa.Descendants<System.Windows.Controls.ScrollViewer>(window).All(x=>x.ScrollableHeight<=1);
            var calibrate=DesktopQa.Descendants<Button>(window).Single(x=>AutomationProperties.GetName(x)=="Calibrate typing speed…");calibrate.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(100);
            var typing=window.OwnedWindows.Cast<Window>().Single(x=>x.Title=="Typing speed calibration");WindowCapture.Save(typing,Path.Combine(root,"typing-calibration-"+theme+".png"));var baseline=c.Settings.TypingWordsPerMinute;
            var typingInput=DesktopQa.Descendants<TextBox>(typing).Single(x=>AutomationProperties.GetName(x)=="Type the displayed calibration passage");typingInput.Text="Today";await Task.Delay(250);checks["calibration-live-progress-"+theme]=DesktopQa.Descendants<ProgressBar>(typing).Single().Value==5;
            DesktopQa.Descendants<Button>(typing).Single(x=>AutomationProperties.GetName(x)=="Use result").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));checks["calibration-no-implicit-save-"+theme]=baseline==c.Settings.TypingWordsPerMinute;typing.Close();
            var dialog=new HighlightsWindow(window,c,_=>checks["copy-image-command"]=_ is not null);dialog.Show();await Task.Delay(150);WindowCapture.Save(dialog,Path.Combine(root,"highlights-dialog-"+theme+".png"));dialog.CopyImage();
            foreach(var artwork in new[]{"Warm Editorial","Graphite","Teal","Monochrome","Soft Lavender"})foreach(var format in new[]{"Square","Portrait","Landscape"})
            {
                dialog.Configure("This month",artwork,format);var path=Path.Combine(root,"Highlights-"+artwork.Replace(" ","")+"-"+format+".png");dialog.SavePng(path);
                using var file=File.OpenRead(path);var frame=BitmapDecoder.Create(file,BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames[0];
                checks["export-"+artwork+"-"+format]=frame.PixelWidth==(format=="Portrait"?1600:format=="Landscape"?2400:1920)&&frame.PixelHeight==(format=="Portrait"?2000:format=="Landscape"?1350:1920)&&dialog.ArtworkFits;
            }
            foreach(var card in new[]{"Words dictated","Time saved","Speaking speed","Activity"})foreach(var shape in new[]{"Square","Portrait","Landscape"})
            {dialog.Configure("This week","Graphite",shape,card);checks["card-"+card+"-"+shape]=dialog.ArtworkFits;}
            dialog.Close();window.Width=760;window.Navigate("Statistics");await Task.Delay(180);WindowCapture.Save(window,Path.Combine(root,"insights-narrow-"+theme+".png"));window.Width=1060;
        }
        window.Navigate("Statistics");await Task.Delay(150);
        if(Environment.GetEnvironmentVariable("SONABAR_UIA_HOLD")=="1"){await File.WriteAllTextAsync(Path.Combine(root,"uia-ready.txt"),Environment.ProcessId.ToString());await Task.Delay(20000);}
        var saved=c.History.Insights();var reopened=new SonaBar.Storage.HistoryRepository(Brand.DataRoot);checks["persistence-after-reopen"]=saved.Lifetime.Sum(x=>x.Words)==reopened.Insights().Lifetime.Sum(x=>x.Words)&&reopened.VoiceDays().Sum(x=>x.Dictations)==(seeded?60:0);
        checks["controlled-words"]=saved.Lifetime.Sum(x=>x.Words)==(seeded?720:0);checks["controlled-changed"]=saved.Verified.Sum(x=>x.Improved)==(seeded?20:0);
        await File.WriteAllTextAsync(Path.Combine(root,"milestone-b-checks.json"),JsonSerializer.Serialize(checks,new JsonSerializerOptions{WriteIndented=true}));
        if(checks.Any(x=>!x.Value))throw new InvalidOperationException("Milestone B verification failed: "+string.Join(", ",checks.Where(x=>!x.Value).Select(x=>x.Key)));
    }
}
