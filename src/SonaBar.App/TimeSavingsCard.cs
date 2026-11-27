using System.Globalization;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;

namespace SonaBar.App;

public sealed partial class MainWindow
{
    private string savingsPeriod="All time";
    private DateOnly? savingsCustomStart,savingsCustomEnd;
    private SavingsRange CurrentSavingsRange()=>savingsPeriod=="Custom"?new(savingsCustomStart??DateOnly.FromDateTime(DateTime.Today.AddDays(-6)),savingsCustomEnd??DateOnly.FromDateTime(DateTime.Today)):SavingsRange.For(savingsPeriod,DateOnly.FromDateTime(DateTime.Today));
    private UIElement BuildTimeSavingsCard(bool initiallyExpanded=false)
    {
        var today=DateOnly.FromDateTime(DateTime.Today);
        var days=c.History.TimeSavingsDays();
        var result=Ui.Text("—",28);var coverage=Ui.Text("",12,true);var comparison=Ui.Text("",12,true);
        AutomationProperties.SetName(result,"Estimated time saved value");AutomationProperties.SetName(coverage,"Time saved measurement coverage");
        var chart=new StackPanel();
        var from=Ui.Input((savingsCustomStart??today.AddDays(-6)).ToString("yyyy-MM-dd"));from.Width=120;
        var through=Ui.Input((savingsCustomEnd??today).ToString("yyyy-MM-dd"));through.Width=120;
        from.Height=through.Height=34;from.Margin=new Thickness(8,0,12,0);through.Margin=new Thickness(8,0,0,0);
        AutomationProperties.SetName(from,"Start date, year-month-day");AutomationProperties.SetName(through,"End date, year-month-day");
        var custom=Ui.Row(Ui.Text("From",12,true),from,Ui.Text("Through",12,true),through);
        var baseline=Ui.Input(c.Settings.TypingWordsPerMinute.ToString(CultureInfo.InvariantCulture));baseline.Width=64;
        baseline.Height=34;baseline.Margin=new Thickness(12,0,8,0);
        foreach(var input in new[]{from,through,baseline}){input.Padding=new Thickness(8,4,8,4);input.VerticalScrollBarVisibility=ScrollBarVisibility.Disabled;input.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;}
        AutomationProperties.SetName(baseline,"Personal typing speed in words per minute");
        static string SignedSeconds(double seconds)=>$"{(seconds<0?"−":"+")}{(Math.Abs(seconds)>=60?Math.Abs(seconds)/60:Math.Abs(seconds)):N1} {(Math.Abs(seconds)>=60?"min":"s")}";
        void Refresh()
        {
            custom.Visibility=savingsPeriod=="Custom"?Visibility.Visible:Visibility.Collapsed;
            SavingsRange range;
            if(savingsPeriod=="Custom")
            {
                if(!DateOnly.TryParseExact(from.Text,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var first)||
                   !DateOnly.TryParseExact(through.Text,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var last)||first>last||last>today)
                {result.Text="—";coverage.Text="Enter a valid date range through today: YYYY-MM-DD.";comparison.Text="";return;}
                range=new(first,last);
                savingsCustomStart=first;savingsCustomEnd=last;
            }
            else range=SavingsRange.For(savingsPeriod,today);
            var estimate=TimeSavings.Calculate(days,range,c.Settings.TypingWordsPerMinute);
            result.Text=estimate.MeasuredDictations==0?"—":SignedSeconds(estimate.SavedSeconds);
            coverage.Text=estimate.MeasuredDictations==0?"No timed dictations in this period. New confirmed dictations will appear here.":
                $"{estimate.MeasuredDictations:N0} timed dictations · {estimate.MeasuredWords:N0} words · {estimate.MissingDictations:N0} known untimed dictations excluded";
            if(estimate.MeasuredDictations==0&&estimate.MissingDictations>0)coverage.Text+=$" {estimate.MissingDictations:N0} untimed dictations excluded.";
            if(!InsightsMetrics.HasEnoughSavingsData(estimate))coverage.Text="Collecting data · measured estimate shown above. At least 10 timed dictations and 100 words are required for a headline. "+coverage.Text;
            var length=range.End.DayNumber-range.Start.DayNumber+1;
            comparison.Text="";
            if(estimate.MeasuredDictations>0&&range.Start.DayNumber>=length)
            {
                var previous=TimeSavings.Calculate(days,new(range.Start.AddDays(-length),range.Start.AddDays(-1)),c.Settings.TypingWordsPerMinute);
                if(previous.MeasuredDictations>0)comparison.Text=$"Previous equal-length period: {SignedSeconds(previous.SavedSeconds)} (timed subset only).";
            }
            chart.Children.Clear();
            var monthStart=new DateOnly(today.Year,today.Month,1);
            var months=Enumerable.Range(-5,6).Select(offset=>
            {
                var start=monthStart.AddMonths(offset);var end=start.AddMonths(1).AddDays(-1);
                return (Start:start,Estimate:TimeSavings.Calculate(days,new(start,end),c.Settings.TypingWordsPerMinute));
            }).ToArray();
            var max=Math.Max(1,months.Max(x=>Math.Abs(x.Estimate.SavedSeconds)));
            foreach(var month in months)
            {
                var row=new Grid{Margin=new Thickness(0,4,0,0)};
                foreach(var width in new[]{new GridLength(68),new GridLength(1,GridUnitType.Star),new GridLength(1,GridUnitType.Star),new GridLength(100)})row.ColumnDefinitions.Add(new ColumnDefinition{Width=width});
                row.Children.Add(Ui.Text(month.Start.ToString("MMM yy"),12,true));
                var track=new Border{Height=6,Margin=new Thickness(0,5,0,0)};track.SetResourceReference(Border.BackgroundProperty,"Border");Grid.SetColumn(track,1);Grid.SetColumnSpan(track,2);row.Children.Add(track);
                var seconds=month.Estimate.SavedSeconds;
                var half=new Grid();Grid.SetColumn(half,seconds<0?1:2);row.Children.Add(half);
                var bar=new Border{Height=6,Margin=new Thickness(0,5,0,0),HorizontalAlignment=seconds<0?HorizontalAlignment.Right:HorizontalAlignment.Left};
                bar.SetResourceReference(Border.BackgroundProperty,seconds<0?"Muted":"Accent");half.Children.Add(bar);
                half.SizeChanged+=(_,_)=>bar.Width=half.ActualWidth*Math.Abs(seconds)/max;
                var value=Ui.Text(month.Estimate.MeasuredDictations==0?"—":SignedSeconds(seconds),12,true);value.TextAlignment=TextAlignment.Right;Grid.SetColumn(value,3);row.Children.Add(value);
                row.ToolTip=$"{month.Estimate.MeasuredDictations} timed dictations; {month.Estimate.MissingDictations} untimed excluded. Left: slower than typing. Right: estimated time saved.";
                AutomationProperties.SetName(row,$"{month.Start:MMMM yyyy}: {value.Text}; {row.ToolTip}");chart.Children.Add(row);
            }
        }
        var period=Ui.Choice(new[]{"Today","This week","This month","This year","All time","Custom"},savingsPeriod,value=>{savingsPeriod=value;Refresh();});period.Width=150;
        AutomationProperties.SetName(period,"Time saved period");
        var save=Ui.Button("Save baseline",()=>
        {
            if(!int.TryParse(baseline.Text,out var wpm)||wpm is <10 or >300){coverage.Text="Choose a typing speed from 10 to 300 words per minute.";return;}
            var old=c.Settings.TypingWordsPerMinute;
            try{c.Settings.TypingWordsPerMinute=wpm;SaveInsightsPreferences();Refresh();}
            catch{c.Settings.TypingWordsPerMinute=old;throw;}
        });
        save.Height=34;save.VerticalAlignment=VerticalAlignment.Top;
        from.TextChanged+=(_,_)=>Refresh();through.TextChanged+=(_,_)=>Refresh();Refresh();
        var details=Ui.Stack(Ui.Text("Successfully inserted words ÷ personal typing speed − the measured start-to-insertion interval. Overlapping recording and processing count once. Negative means slower than typing. Older untimed totals are not reconstructed.",12,true),
            Ui.Row(Ui.Text("Typing speed (WPM)",12,true),baseline,save),Ui.Text("Monthly estimates · timed dictations only · slower ← 0 → saved",12,true),chart,
            Ui.Text("Dates use the PC’s local calendar day at delivery. Transcript history can remain off.",12,true));
        details.Visibility=initiallyExpanded?Visibility.Visible:Visibility.Collapsed;
        var expand=Ui.Button("Calculation & monthly history",()=>details.Visibility=details.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible);
        AutomationProperties.SetHelpText(expand,"Show or hide the formula, personal typing-speed baseline and six monthly estimates.");
        var header=new DockPanel{Margin=new Thickness(0,0,0,12)};DockPanel.SetDock(period,Dock.Right);header.Children.Add(period);
        var title=Ui.Text("Estimated time saved",16);title.Margin=new Thickness(0,0,16,0);title.VerticalAlignment=VerticalAlignment.Center;header.Children.Add(title);
        var card=InsightCard(Ui.Stack(header,custom,result,coverage,comparison,expand,details));card.Margin=new Thickness(0,0,0,16);return card;
    }
}
