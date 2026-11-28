using System.Globalization;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;

namespace SonaBar.App;

public sealed partial class MainWindow
{
    private sealed class InsightsDialog:ThemedWindow {internal InsightsDialog()=>UseNativeChrome();}
    private bool insightsVoice;
    private int activityOffset;
    private string usageView="Applications",usageMeasurement="Words";
    private void OpenHighlights()
    {var existing=OwnedWindows.OfType<HighlightsWindow>().FirstOrDefault();if(existing is not null)existing.Activate();else new HighlightsWindow(this,c).Show();}
    private void SaveInsightsPreferences(){c.Settings.Validate();c.SettingsStore.Save(c.Settings);}
    private static TextBlock SmallText(string text,double size=12,bool muted=true)
    {var label=Ui.Text(text,size,muted);label.Margin=new Thickness(0);return label;}
    private UIElement BuildInsightsV3()
    {
        var body=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch};
        void Refresh()=>body.Content=BuildInsightsDashboard(c.History.Insights());
        var header=new DockPanel{Margin=new Thickness(0,0,0,12)};
        var share=Ui.Button("Share…",OpenHighlights);share.Height=32;share.Margin=new Thickness(12,0,0,0);DockPanel.SetDock(share,Dock.Right);header.Children.Add(share);
        var periods=Ui.Choice(new[]{"Today","This week","This month","This year","All time","Custom"},savingsPeriod,value=>{savingsPeriod=value;Refresh();});periods.Width=144;periods.Height=32;periods.Margin=new Thickness(0);
        AutomationProperties.SetName(periods,"Insights period");DockPanel.SetDock(periods,Dock.Right);header.Children.Add(periods);
        var tabs=new StackPanel{Orientation=Orientation.Horizontal};var labels=new List<TextBlock>();
        foreach(var (name,isVoice) in new[]{("Your usage",false),("Your voice",true)})
        {
            var label=SmallText(name,13,false);if(insightsVoice==isVoice)label.TextDecorations=TextDecorations.Underline;
            var tab=Ui.Button(name,()=>{insightsVoice=isVoice;foreach(var item in labels)item.TextDecorations=null;label.TextDecorations=TextDecorations.Underline;Refresh();});
            tab.Template=RailTemplate();tab.Content=label;tab.Background=Brushes.Transparent;tab.Width=100;tab.Height=32;tab.Margin=new Thickness(0,0,12,0);labels.Add(label);tabs.Children.Add(tab);
        }
        header.Children.Add(tabs);Refresh();
        var root=new StackPanel{MaxWidth=1040,HorizontalAlignment=HorizontalAlignment.Stretch,Children={header,body}};
        System.ComponentModel.PropertyChangedEventHandler updated=(_,args)=>{if(args.PropertyName==nameof(AppController.Busy)&&!c.Busy)Dispatcher.BeginInvoke(Refresh);};
        root.Loaded+=(_,_)=>c.PropertyChanged+=updated;root.Unloaded+=(_,_)=>c.PropertyChanged-=updated;
        return root;
    }
    private UIElement BuildInsightsDashboard(InsightsSnapshot snapshot)
    {
        var today=DateOnly.FromDateTime(DateTime.Today);var range=CurrentSavingsRange();
        if(insightsVoice)return BuildVoiceProfile(snapshot,range);
        var applications=savingsPeriod=="All time"?snapshot.Lifetime:snapshot.Daily.Where(x=>x.Day>=range.Start&&x.Day<=range.End).GroupBy(x=>x.Application,StringComparer.OrdinalIgnoreCase).Select(g=>new ApplicationUsage(g.Key,g.Sum(x=>x.Words),g.Sum(x=>x.Dictations),g.Sum(x=>x.RecordingSeconds))).ToArray();
        var words=applications.Sum(x=>x.Words);var duration=applications.Sum(x=>x.RecordingSeconds);var count=applications.Sum(x=>x.Dictations);
        var verified=snapshot.Verified.Where(x=>x.Day>=range.Start&&x.Day<=range.End).ToArray();var verifiedCount=verified.Sum(x=>x.Dictations);var processingCount=verified.Sum(x=>x.ProcessingCount);
        var savings=TimeSavings.Calculate(snapshot.Savings,range,c.Settings.TypingWordsPerMinute);
        var metrics=new UniformGrid{Columns=4,Margin=new Thickness(0,0,0,12)};
        Border Metric(string label,string value,string hint)
        {
            var number=SmallText(value,value=="Collecting data"?18:24,false);number.Height=32;AutomationProperties.SetName(number,label+" value");
            var stack=new StackPanel{Children={number,SmallText(label)}};number.Margin=new Thickness(0,0,0,8);
            var card=InsightCard(stack);card.Margin=new Thickness(0,0,8,0);card.MinHeight=96;card.ToolTip=hint;metrics.Children.Add(card);return card;
        }
        Metric("Words dictated",words.ToString("N0"),"Words in successfully delivered output. Punctuation-only tokens are excluded for new events. Historical totals are preserved.");
        Metric("Words per minute",(duration>0?words*60/duration:0).ToString("N0"),"Total delivered words ÷ total microphone recording minutes. This is a weighted rate, not the average of individual dictation speeds.");
        Metric("Text improvements",verifiedCount>0?verified.Sum(x=>x.Improved).ToString("N0")+"*":"—",$"Changed outputs among {verifiedCount:N0} dictations recorded since this upgrade. One changed output counts once, including punctuation/case. Historical combined improvements ({snapshot.LegacyImprovements:N0}) remain stored and are not attributed to dictation retroactively.");
        var timeCard=Metric("Estimated time saved",InsightsMetrics.HasEnoughSavingsData(savings)?SignedSavings(savings.SavedSeconds):"Collecting data",$"At least 10 timed dictations and 100 words are needed for the headline. Measured subset: {savings.MeasuredDictations:N0} dictations, {savings.MeasuredWords:N0} words, {SignedSavings(savings.SavedSeconds)}. Missing timing is excluded. Open details for the formula and typing baseline.");
        timeCard.Margin=new Thickness(0);
        var timeStack=(StackPanel)timeCard.Child;var details=Ui.Button("Details",OpenSavingsDetails);details.MinHeight=20;details.Height=24;details.Padding=new Thickness(0);details.BorderThickness=new Thickness(0);details.Background=Brushes.Transparent;details.Margin=new Thickness(0,4,0,0);timeStack.Children.Add(details);
        metrics.SizeChanged+=(_,_)=>
        {
            metrics.Columns=metrics.ActualWidth<720?2:4;
            for(var index=0;index<metrics.Children.Count;index++)((FrameworkElement)metrics.Children[index]).Margin=new Thickness(0,0,(index+1)%metrics.Columns==0?0:8,metrics.Columns==2&&index<2?8:0);
        };
        var split=new Grid{Margin=new Thickness(0,0,0,12)};split.ColumnDefinitions.Add(new ColumnDefinition());split.ColumnDefinitions.Add(new ColumnDefinition());split.RowDefinitions.Add(new RowDefinition());split.RowDefinitions.Add(new RowDefinition());
        var desktop=BuildDesktopUsage(applications);desktop.Margin=new Thickness(0,0,12,0);split.Children.Add(desktop);
        var activity=BuildActivityCalendar(snapshot.Daily,today);Grid.SetColumn(activity,1);split.Children.Add(activity);
        split.SizeChanged+=(_,_)=>{var narrow=split.ActualWidth<680;Grid.SetColumn(activity,narrow?0:1);Grid.SetRow(activity,narrow?1:0);Grid.SetColumnSpan(desktop,narrow?2:1);Grid.SetColumnSpan(activity,narrow?2:1);desktop.Margin=narrow?new Thickness(0,0,0,12):new Thickness(0,0,12,0);};
        var root=new StackPanel();
        if(savingsPeriod=="Custom")root.Children.Add(BuildCustomRange());
        root.Children.Add(metrics);root.Children.Add(split);
        var latency=processingCount>0?$"{verified.Sum(x=>x.ProcessingSeconds)/processingCount:0.00} s processing + insertion ({processingCount:N0} timed)":"Processing latency: collecting data";
        var summary=$"{count:N0} dictations · {verifiedCount:N0} verified since upgrade · {TimeSpan.FromSeconds(Math.Max(0,duration)):g} recorded · {latency} · Timing coverage {savings.MeasuredDictations:N0}/{count:N0}";
        root.Children.Add(BuildCompactSavingsChart(snapshot.Savings,today,summary));
        root.Children.Add(SmallText("* Improvement coverage starts with this upgrade. Meetings and file transcriptions are excluded. Older untimed records are preserved.",12));
        return root;
    }
    private UIElement BuildCustomRange()
    {
        var from=CompactInput((savingsCustomStart??DateOnly.FromDateTime(DateTime.Today.AddDays(-6))).ToString("yyyy-MM-dd"),120,"Insights start date");
        var to=CompactInput((savingsCustomEnd??DateOnly.FromDateTime(DateTime.Today)).ToString("yyyy-MM-dd"),120,"Insights end date");
        var error=SmallText("",12);error.Visibility=Visibility.Collapsed;
        var apply=Ui.Button("Apply",()=>
        {
            if(!DateOnly.TryParseExact(from.Text,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var first)||!DateOnly.TryParseExact(to.Text,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var last)||first>last||last>DateOnly.FromDateTime(DateTime.Today)){error.Text="Use YYYY-MM-DD, from earliest date through today.";error.Visibility=Visibility.Visible;return;}
            savingsCustomStart=first;savingsCustomEnd=last;Navigate("Statistics");
        });
        return Ui.Stack(Ui.Row(SmallText("From"),from,SmallText("Through"),to,apply),error);
    }
    private Border BuildDesktopUsage(IReadOnlyList<ApplicationUsage> applications)
    {
        var content=new StackPanel();content.Children.Add(SmallText(insightsVoice?"Your languages":"Desktop usage",16,false));
        var rows=new StackPanel();
        void Refresh()
        {
            rows.Children.Clear();
            IEnumerable<(string Name,double Amount)> groups;
            if(insightsVoice)
                groups=c.History.Statistics().Where(x=>InsightsMetrics.IsDictation(x.Application)).GroupBy(x=>x.Language).Select(g=>(g.Key=="auto"?"Not reported by engine":g.Key,(double)g.Sum(x=>x.Words)));
            else groups=applications.GroupBy(x=>usageView=="Applications"?x.Application:c.Settings.ApplicationCategories.GetValueOrDefault(x.Application,"Unclassified"),StringComparer.OrdinalIgnoreCase)
                .Select(g=>(g.Key,g.Sum(x=>usageMeasurement=="Words"?(double)x.Words:usageMeasurement=="Dictations"?x.Dictations:x.RecordingSeconds)));
            var shares=InsightsMetrics.Percentages(groups);var total=shares.Sum(x=>x.Amount);
            foreach(var item in shares)
            {
                var name=insightsVoice||usageView=="Categories"?item.Name:ApplicationLabel(item.Name);
                var row=new DockPanel{Margin=new Thickness(0,12,0,4)};var percent=SmallText(item.Percent+"%",12);DockPanel.SetDock(percent,Dock.Right);row.Children.Add(percent);
                if(!insightsVoice&&usageView=="Applications")
                {
                    var icon=new System.Windows.Controls.Image{Width=16,Height=16,Margin=new Thickness(0,0,8,0)};row.Children.Add(icon);
                    async void LoadIcon(){icon.Source=await ApplicationUsageIcons.GetAsync(item.Name);}
                    LoadIcon();
                }
                var title=SmallText(name,12,false);title.TextTrimming=TextTrimming.CharacterEllipsis;title.TextWrapping=TextWrapping.NoWrap;title.ToolTip=name;row.Children.Add(title);rows.Children.Add(row);
                var fill=new Border{Height=4,CornerRadius=new CornerRadius(2),HorizontalAlignment=HorizontalAlignment.Left};fill.SetResourceReference(Border.BackgroundProperty,"Accent");
                var track=new Border{Height=4,Child=fill,ToolTip=$"{name}: {item.Amount:N1} {(insightsVoice?"words":usageMeasurement.ToLowerInvariant())}; {item.Percent}% (rounded labels sum to 100%)."};track.SetResourceReference(Border.BackgroundProperty,"Border");track.SizeChanged+=(_,_)=>fill.Width=track.ActualWidth*item.Amount/total;rows.Children.Add(track);
            }
            if(shares.Count==0)rows.Children.Add(Ui.Text("No activity for this measurement and period yet.",13,true));
        }
        if(!insightsVoice)
        {
            var view=Ui.Choice(new[]{"Applications","Categories"},usageView,value=>{usageView=value;Refresh();});view.Width=132;view.Height=32;
            var measure=Ui.Choice(new[]{"Words","Dictations","Recording time"},usageMeasurement,value=>{usageMeasurement=value;Refresh();});measure.Width=152;measure.Height=32;
            view.Margin=new Thickness(0,0,8,0);measure.Margin=new Thickness(0);
            AutomationProperties.SetName(view,"Desktop usage view");AutomationProperties.SetName(measure,"Desktop usage measurement");content.Children.Add(Ui.Row(view,measure));
        }
        else
        {
            content.Children.Add(Ui.Text("All-time engine language metadata; Parakeet does not report a language ID.",12,true));
            var count=applications.Sum(x=>x.Dictations);content.Children.Add(Ui.Text($"Average dictation: {(count>0?applications.Sum(x=>x.RecordingSeconds)/count:0):N1} s · {count:N0} in selected period",12,true));
        }
        Refresh();content.Children.Add(new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=148});
        if(!insightsVoice)
        {
            var categories=Ui.Button("Edit categories…",()=>OpenApplicationCategories(applications,Refresh));categories.Height=28;categories.MinHeight=28;categories.FontSize=11;categories.Margin=new Thickness(0,12,0,0);content.Children.Add(categories);
            content.Children.Add(Ui.Text("Categories use your mappings, not browser website detection.",12,true));
        }
        var card=InsightCard(content);card.MinHeight=272;return card;
    }
    private Border BuildActivityCalendar(IReadOnlyList<DailyUsage> daily,DateOnly today)
    {
        var activity=daily.GroupBy(x=>x.Day).ToDictionary(g=>g.Key,g=>g.Sum(x=>x.Dictations));
        var streaks=InsightsMetrics.Streaks(activity.Where(x=>x.Value>0).Select(x=>x.Key),today);
        var calendar=new Grid{Height=164,MaxWidth=360,Margin=new Thickness(0,8,0,8)};calendar.RowDefinitions.Add(new RowDefinition{Height=new GridLength(24)});calendar.RowDefinitions.Add(new RowDefinition());calendar.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(32)});
        for(var week=0;week<16;week++)calendar.ColumnDefinitions.Add(new ColumnDefinition());
        var labels=new UniformGrid{Rows=7};foreach(var name in new[]{"Sun","Mon","Tue","Wed","Thu","Fri","Sat"}){var label=SmallText(name,12);label.VerticalAlignment=VerticalAlignment.Center;labels.Children.Add(label);}Grid.SetRow(labels,1);calendar.Children.Add(labels);
        var calendarEnd=today.AddDays(activityOffset*112);
        var start=calendarEnd.AddDays(-105);start=start.AddDays(-(int)start.DayOfWeek);string? previousMonth=null;
        for(var week=0;week<16;week++)
        {
            var date=start.AddDays(week*7);var month=date.ToString("MMM");
            if(month!=previousMonth){var monthLabel=SmallText(month,12);monthLabel.TextWrapping=TextWrapping.NoWrap;monthLabel.ToolTip=date.ToString("MMMM yyyy");Grid.SetColumn(monthLabel,week+1);Grid.SetColumnSpan(monthLabel,Math.Min(3,16-week));calendar.Children.Add(monthLabel);}previousMonth=month;
            var days=new UniformGrid{Rows=7};
            for(var day=0;day<7;day++)
            {
                var dateValue=date.AddDays(day);var amount=activity.GetValueOrDefault(dateValue);
                var cell=new Border{Margin=new Thickness(1),CornerRadius=new CornerRadius(2),ToolTip=$"{dateValue:dddd, d MMMM yyyy} · {amount:N0} successful dictations",Opacity=amount==0?1:Math.Min(1,.35+amount*.08)};
                cell.SetResourceReference(Border.BackgroundProperty,amount==0?"Border":"Accent");if(dateValue>today)cell.Visibility=Visibility.Hidden;AutomationProperties.SetName(cell,cell.ToolTip.ToString());days.Children.Add(cell);
            }
            Grid.SetRow(days,1);Grid.SetColumn(days,week+1);calendar.Children.Add(days);
        }
        var streak=SmallText($"{streaks.Current} day streak · Longest {streaks.Longest}",12);streak.ToolTip="Streaks use full dated dictation history. A streak remains current if you dictated yesterday but not yet today.";
        var title=new DockPanel();var navigation=Ui.Row(Ui.Button("‹",()=>{activityOffset--;Navigate("Statistics");}),Ui.Button("›",()=>{if(activityOffset<0)activityOffset++;Navigate("Statistics");}));
        foreach(var button in navigation.Children.OfType<Button>()){button.Width=28;button.Height=28;button.MinHeight=28;button.Padding=new Thickness(0);button.Margin=new Thickness(4,0,0,0);var next=(string)button.Content=="›";button.IsEnabled=!next||activityOffset<0;button.ToolTip=next?"Next 16 weeks":"Previous 16 weeks";AutomationProperties.SetName(button,(string)button.ToolTip);}
        DockPanel.SetDock(navigation,Dock.Right);title.Children.Add(navigation);title.Children.Add(SmallText("Your activity",16,false));
        var period=SmallText($"{start:d MMM yyyy} – {start.AddDays(111):d MMM yyyy}",12);period.ToolTip="Historical local calendar days are preserved in their original timezone. Streaks use all dated dictations.";
        return InsightCard(Ui.Stack(title,streak,period,calendar,HeatLegend()));
    }
    private UIElement BuildCompactSavingsChart(IReadOnlyList<SavingsDay> days,DateOnly today,string summary)
    {
        var months=Enumerable.Range(-5,6).Select(offset=>{var start=new DateOnly(today.Year,today.Month,1).AddMonths(offset);return(Start:start,Estimate:TimeSavings.Calculate(days,new(start,start.AddMonths(1).AddDays(-1)),c.Settings.TypingWordsPerMinute));}).ToArray();
        var max=Math.Max(1,months.Max(x=>Math.Abs(x.Estimate.SavedSeconds)));var chart=new UniformGrid{Columns=6};
        foreach(var month in months)
        {
            var fill=new Border{Height=4,HorizontalAlignment=month.Estimate.SavedSeconds<0?HorizontalAlignment.Right:HorizontalAlignment.Left,Opacity=InsightsMetrics.HasEnoughSavingsData(month.Estimate)?1:.4};fill.SetResourceReference(Border.BackgroundProperty,month.Estimate.SavedSeconds<0?"Muted":"Accent");
            var track=new Border{Height=4,Margin=new Thickness(0,6,12,4),Child=fill};track.SetResourceReference(Border.BackgroundProperty,"Border");track.SizeChanged+=(_,_)=>fill.Width=track.ActualWidth*Math.Abs(month.Estimate.SavedSeconds)/max;
            var item=new StackPanel{Children={SmallText(month.Start.ToString("MMM"),12),track}};item.ToolTip=$"{month.Start:MMMM yyyy}: {month.Estimate.MeasuredDictations} timed dictations, {month.Estimate.MeasuredWords} measured words. Measured estimate {SignedSavings(month.Estimate.SavedSeconds)}. Low samples are faded; negative means slower than typing.";chart.Children.Add(item);
        }
        var caption=SmallText(summary,12);caption.TextTrimming=TextTrimming.CharacterEllipsis;caption.TextWrapping=TextWrapping.NoWrap;caption.ToolTip=summary;
        return new StackPanel{Margin=new Thickness(0,0,0,8),Children={caption,chart}};
    }
    private void OpenSavingsDetails()
    {
        var existing=OwnedWindows.Cast<Window>().FirstOrDefault(x=>x.Title=="Time saved details");if(existing is not null){existing.Activate();return;}
        var dialog=new InsightsDialog{Owner=this,Title="Time saved details",Width=Math.Min(780,SystemParameters.WorkArea.Width-32),Height=Math.Min(720,SystemParameters.WorkArea.Height-32)};
        var snapshot=c.History.Insights();
        dialog.Content=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=new StackPanel{Margin=new Thickness(24),Children={BuildTimeSavingsCard(true),Ui.Text($"Verified insertion coverage since upgrade: {snapshot.Verified.Sum(x=>x.Dictations):N0} dictations, {snapshot.Verified.Sum(x=>x.Improved):N0} changed outputs. Older totals retain their original delivery assumptions. The historical combined improvement counter ({snapshot.LegacyImprovements:N0}) remains stored; its dictation/meeting/file breakdown is unknown.",13,true)}}};
        dialog.Closed+=(_,_)=>{if(currentPage=="Statistics")Navigate("Statistics");};dialog.Show();
    }
    private void OpenApplicationCategories(IReadOnlyList<ApplicationUsage> applications,Action refresh)
    {
        var map=new Dictionary<string,string>(c.Settings.ApplicationCategories,StringComparer.OrdinalIgnoreCase);var rows=new StackPanel();
        foreach(var app in applications.OrderBy(x=>ApplicationLabel(x.Application)))
        {
            var name=app.Application;var choice=Ui.Choice(InsightsMetrics.Categories,map.GetValueOrDefault(name,"Unclassified"),value=>map[name]=value);choice.Width=180;
            rows.Children.Add(Ui.SettingRow(ApplicationLabel(name),null,choice));
        }
        var dialog=new InsightsDialog{Owner=this,Title="Application categories",Width=600,Height=Math.Min(560,SystemParameters.WorkArea.Height-32)};
        var validation=Ui.Text("",12,true);
        var save=Ui.Button("Save mappings",()=>
        {
            if(c.Busy){validation.Text="Finish or cancel the current recording before saving mappings.";return;}
            var previous=c.Settings.ApplicationCategories;
            try{c.Settings.ApplicationCategories=map;SaveInsightsPreferences();refresh();dialog.Close();}catch{c.Settings.ApplicationCategories=previous;throw;}
        });
        dialog.Content=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=new StackPanel{Margin=new Thickness(24),Children={Ui.Text("Your applications, your categories",20),Ui.Text("A mapping applies to all dictations in that application. SonaBar does not inspect browser websites.",13,true),rows,validation,save}}};dialog.ShowDialog();
    }
    private static TextBox CompactInput(string text,double width,string name)
    {var input=Ui.Input(text);input.Width=width;input.Height=32;input.Padding=new Thickness(8,4,8,4);input.Margin=new Thickness(8,0,12,0);input.VerticalScrollBarVisibility=ScrollBarVisibility.Disabled;AutomationProperties.SetName(input,name);return input;}
    private static string SignedSavings(double seconds)=>$"{(seconds<0?"−":"+")}{(Math.Abs(seconds)>=60?Math.Abs(seconds)/60:Math.Abs(seconds)):N1} {(Math.Abs(seconds)>=60?"min":"s")}";
}
