using System.Diagnostics;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;

namespace SonaBar.App;

public sealed partial class MainWindow
{
    private UIElement BuildVoiceProfile(InsightsSnapshot snapshot,SavingsRange range)
    {
        var all=c.History.VoiceDays();var days=all.Where(x=>x.Day>=range.Start&&x.Day<=range.End).ToArray();var voice=VoiceMetrics.Summarize(days,range);
        var apps=savingsPeriod=="All time"?snapshot.Lifetime:snapshot.Daily.Where(x=>x.Day>=range.Start&&x.Day<=range.End).GroupBy(x=>x.Application).Select(g=>new ApplicationUsage(g.Key,g.Sum(x=>x.Words),g.Sum(x=>x.Dictations),g.Sum(x=>x.RecordingSeconds))).ToArray();
        var words=apps.Sum(x=>x.Words);var duration=apps.Sum(x=>x.RecordingSeconds);var count=apps.Sum(x=>x.Dictations);
        var metrics=new UniformGrid{Columns=3,Margin=new Thickness(0,0,0,12)};
        void Metric(string value,string label,string hint)
        {var card=InsightCard(Ui.Stack(Ui.Text(value,24),Ui.Text(label,12,true)));card.ToolTip=hint;card.Margin=new Thickness(0,0,8,0);metrics.Children.Add(card);}
        var speed=duration>0?words*60/duration:0;
        Metric(count>=5&&duration>=30?$"{speed:N0} WPM":"Collecting data","Speaking speed",$"Measured weighted rate: {speed:N1} WPM across {count:N0} dictations / {duration:N1} recording seconds. Profile headline requires 5 dictations and 30 seconds.");
        Metric(count>0?$"{(double)words/count:N1}":"—","Words per dictation","Arithmetic mean of successfully delivered words per dictation, selected period.");
        Metric($"{c.Settings.TypingWordsPerMinute} WPM","Your typing baseline","Personal configurable baseline, not a measured population comparison.");
        metrics.SizeChanged+=(_,_)=>metrics.Columns=metrics.ActualWidth<600?1:3;
        var speedCard=InsightCard(Ui.Stack(Ui.Text("Your pace over time",16),VoiceTrend(snapshot.Daily,range),Ui.Text("Weighted WPM by date interval · comparison line uses your typing baseline.",12,true)));
        var latencyCard=InsightCard(Ui.Stack(Ui.Text("Recognition & insertion",16),VoiceLatency(days,range),Ui.Text($"Recognition: {(voice.RecognitionCount>0?$"{voice.RecognitionSeconds/voice.RecognitionCount:N2} s mean / {voice.RecognitionCount} timed":"collecting data")}\nInsertion: {(voice.InsertionCount>0?$"{voice.InsertionSeconds/voice.InsertionCount:N2} s mean / {voice.InsertionCount} timed":"collecting data")}",12,true)));
        var language=new StackPanel{Children={Ui.Text("Language metadata",16)}};
        var shares=InsightsMetrics.Percentages(days.GroupBy(x=>VoiceMetrics.LanguageLabel(x.Language)).Select(g=>(g.Key,(double)g.Sum(x=>x.Words))));
        foreach(var item in shares)language.Children.Add(Ui.Text($"{item.Name}   {item.Percent}%",13));
        if(shares.Count==0)language.Children.Add(Ui.Text("Collecting new engine metadata.",13,true));
        language.Children.Add(Ui.Text($"{voice.Dictations:N0}/{count:N0} dictations covered in this period. Parakeet does not report language IDs; no language is inferred from your wording.",12,true));
        var verified=snapshot.Verified.Where(x=>x.Day>=range.Start&&x.Day<=range.End).ToArray();
        var corrections=InsightCard(Ui.Stack(Ui.Text("Text changes",16),Ui.Text($"{verified.Sum(x=>x.Improved):N0} changed outputs",22),Ui.Text($"Among {verified.Sum(x=>x.Dictations):N0} covered dictations. Counts each changed output once, including punctuation or case. Grammar, spelling and filler counts are not separately measured; no invented breakdown.",12,true),Ui.Button("Calibrate typing speed…",OpenTypingCalibration)));
        Grid Pair(UIElement first,UIElement second)
        {var grid=new Grid{Margin=new Thickness(0,0,0,12)};grid.ColumnDefinitions.Add(new());grid.ColumnDefinitions.Add(new());grid.RowDefinitions.Add(new());grid.RowDefinitions.Add(new());((FrameworkElement)first).Margin=new Thickness(0,0,12,0);grid.Children.Add(first);grid.Children.Add(second);Grid.SetColumn(second,1);grid.SizeChanged+=(_,_)=>{var narrow=grid.ActualWidth<680;Grid.SetColumn(second,narrow?0:1);Grid.SetRow(second,narrow?1:0);Grid.SetColumnSpan(first,narrow?2:1);Grid.SetColumnSpan(second,narrow?2:1);((FrameworkElement)first).Margin=narrow?new Thickness(0,0,0,12):new Thickness(0,0,12,0);};return grid;}
        var root=Ui.Stack(metrics,Pair(speedCard,latencyCard),Pair(InsightCard(language),corrections));
        if(savingsPeriod=="Custom")root.Children.Insert(0,BuildCustomRange());return root;
    }
    private UIElement VoiceTrend(IReadOnlyList<DailyUsage> daily,SavingsRange range)
    {
        if(!daily.Any(x=>x.Day>=range.Start&&x.Day<=range.End))return Ui.Text("Your speaking-speed trend appears after your first successful dictation.",13,true);
        var end=range.End;var start=range.Start==DateOnly.MinValue?(daily.Count>0?daily.Min(x=>x.Day):end):range.Start;
        var n=Math.Min(8,end.DayNumber-start.DayNumber+1);
        var buckets=Enumerable.Range(0,n).Select(i=>{var a=start.AddDays((end.DayNumber-start.DayNumber+1)*i/n);var b=start.AddDays((end.DayNumber-start.DayNumber+1)*(i+1)/n-1);var rows=daily.Where(x=>x.Day>=a&&x.Day<=b).ToArray();var seconds=rows.Sum(x=>x.RecordingSeconds);return(a,b,rate:seconds>0?rows.Sum(x=>x.Words)*60/seconds:0,count:rows.Sum(x=>x.Dictations));}).ToArray();
        return TrendBars(buckets.Select(x=>(x.a.ToString("d MMM"),x.rate,$"{x.a:d MMM} – {x.b:d MMM}: {x.rate:N1} WPM · {x.count} dictations")).ToArray(),c.Settings.TypingWordsPerMinute);
    }
    private UIElement VoiceLatency(IReadOnlyList<VoiceDay> days,SavingsRange range)
    {
        var groups=days.GroupBy(x=>x.Day).OrderBy(x=>x.Key).TakeLast(8).ToArray();
        if(groups.Length==0)return Ui.Text("New confirmed dictations will build your latency history. Historical timings are not reconstructed.",13,true);
        var max=Math.Max(.01,groups.Max(g=>Math.Max(g.Sum(x=>x.RecognitionSeconds)/Math.Max(1,g.Sum(x=>x.RecognitionCount)),g.Sum(x=>x.InsertionSeconds)/Math.Max(1,g.Sum(x=>x.InsertionCount)))));
        var chart=new UniformGrid{Columns=groups.Length,Height=72};
        foreach(var group in groups)
        {
            var r=group.Sum(x=>x.RecognitionCount);var i=group.Sum(x=>x.InsertionCount);var a=r>0?group.Sum(x=>x.RecognitionSeconds)/r:0;var b=i>0?group.Sum(x=>x.InsertionSeconds)/i:0;
            var bars=new UniformGrid{Columns=2,Height=44};
            foreach(var (value,key) in new[]{(a,"Accent"),(b,"Muted")}){var bar=new Border{Height=44*value/max,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(2,0,2,0),CornerRadius=new CornerRadius(2)};bar.SetResourceReference(Border.BackgroundProperty,key);bars.Children.Add(bar);}
            var column=Ui.Stack(bars,SmallText(group.Key.ToString("d MMM"),12));column.Margin=new Thickness(0,0,8,0);column.ToolTip=$"{group.Key:d MMM yyyy}: recognition {(r>0?$"{a:N2} s / {r} timed":"unknown")}; insertion {(i>0?$"{b:N2} s / {i} timed":"unknown")}. Writing time excluded. Teal = recognition; gray = insertion.";chart.Children.Add(column);
        }
        chart.ToolTip="Teal = recognition mean; gray = insertion mean. Each stage has its own measured coverage.";return Ui.Stack(SmallText($"0 – {max:N2} s · teal recognition / gray insertion",12),chart);
    }
    private static UIElement TrendBars((string Label,double Value,string Hint)[] points,double baseline)
    {
        var max=Math.Max(1,Math.Max(baseline,points.Max(x=>x.Value)));var chart=new UniformGrid{Columns=Math.Max(1,points.Length),Height=72};
        foreach(var point in points)
        {
            var column=new Grid{Margin=new Thickness(0,0,8,0),ToolTip=point.Hint};column.RowDefinitions.Add(new(){Height=new GridLength(44)});column.RowDefinitions.Add(new(){Height=new GridLength(28)});
            var fill=new Border{Height=44*point.Value/max,VerticalAlignment=VerticalAlignment.Bottom,CornerRadius=new CornerRadius(2)};fill.SetResourceReference(Border.BackgroundProperty,"Accent");column.Children.Add(fill);
            if(baseline>0){var line=new Border{Height=1,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,44*baseline/max)};line.SetResourceReference(Border.BackgroundProperty,"Muted");column.Children.Add(line);}
            var label=SmallText(point.Label,12);label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;Grid.SetRow(label,1);column.Children.Add(label);chart.Children.Add(column);
        }
        return Ui.Stack(SmallText($"0 – {max:N0} WPM",12),chart);
    }
    private void OpenTypingCalibration()
    {
        const string sample="Today I am testing my personal typing speed. Clear words and careful punctuation help me write with confidence. This short exercise stays on my computer and never leaves SonaBar.";
        var dialog=new InsightsDialog{Owner=this,Title="Typing speed calibration",Width=640,Height=540,ShowInTaskbar=false};
        var watch=new Stopwatch();int? measured=null;bool finished=false;var input=Ui.Input("");input.AcceptsReturn=true;input.Height=128;
        var progress=new ProgressBar{Maximum=sample.Length,Height=4,Margin=new Thickness(0,8,0,8)};AutomationProperties.SetName(progress,"Typing passage completion");var live=Ui.Text("0:00 · 0 WPM · 0% complete",13,true);
        var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};
        void Update(){var correct=input.Text.Zip(sample).Count(pair=>pair.First==pair.Second);var accuracy=input.Text.Length==0?100:100d*correct/input.Text.Length;progress.Value=Math.Min(sample.Length,input.Text.Length);live.Text=$"{watch.Elapsed:mm\\:ss} · {(watch.Elapsed.TotalMinutes>0?input.Text.Length/5d/watch.Elapsed.TotalMinutes:0):N0} WPM · {accuracy:N0}% character accuracy · {100*progress.Value/sample.Length:N0}% complete";}
        timer.Tick+=(_,_)=>Update();input.TextChanged+=(_,_)=>{if(!finished&&!watch.IsRunning&&input.Text.Length>0){watch.Start();timer.Start();}Update();};dialog.Closed+=(_,_)=>{timer.Stop();watch.Stop();};AutomationProperties.SetName(input,"Type the displayed calibration passage");
        System.Windows.DataObject.AddPastingHandler(input,(_,e)=>e.CancelCommand());var result=Ui.Text("Timer begins with your first character. Type the passage exactly; no clipboard text is read.",13,true);
        var finish=Ui.Button("Measure",()=>{if(finished)return;var value=VoiceMetrics.Calibrate(sample,input.Text,watch.Elapsed);if(value is null){result.Text="Complete the exact passage in 15–300 seconds. Restart to try again.";return;}watch.Stop();timer.Stop();Update();measured=value;finished=true;input.IsReadOnly=true;result.Text=$"Measured {value} WPM using five characters per word. Choose Use result to change your baseline.";});
        var use=Ui.Button("Use result",()=>{if(measured is null){result.Text="Measure a completed passage first.";return;}if(c.Busy){result.Text="Finish recording before saving.";return;}var previous=c.Settings.TypingWordsPerMinute;try{c.Settings.TypingWordsPerMinute=measured.Value;SaveInsightsPreferences();dialog.Close();Navigate("Statistics");}catch{c.Settings.TypingWordsPerMinute=previous;throw;}});
        var restart=Ui.Button("Restart",()=>{timer.Stop();watch.Reset();input.Text="";input.IsReadOnly=false;measured=null;finished=false;result.Text="Ready. Timer begins with your first character.";});
        dialog.Content=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=new StackPanel{Margin=new Thickness(24),Children={Ui.Text("Your personal baseline",22),Ui.Text(sample,14),input,progress,live,result,Ui.Row(finish,use,restart,Ui.Button("Cancel",dialog.Close))}}};dialog.Show();
    }
}
