using System.Windows.Automation;
using System.Windows.Controls.Primitives;

namespace SonaBar.App;

public sealed partial class MainWindow
{
    private readonly Dictionary<string,Button> railButtons=new();
    private TextBlock? engineStatus,engineModel;
    private Border BuildEngineFooter()
    {
        engineStatus=Ui.Text(c.PresenceLabel,12,true);engineModel=Ui.Text(c.SpeechEngineName,12,true);
        var row=new DockPanel();DockPanel.SetDock(engineModel,Dock.Right);row.Children.Add(engineModel);
        var dot=Ui.Text("●",10);dot.Margin=new Thickness(0,0,6,0);dot.SetResourceReference(TextBlock.ForegroundProperty,"Accent");row.Children.Add(Ui.Row(dot,engineStatus));
        var footer=new Border{CornerRadius=new CornerRadius(0,0,20,20),Padding=new Thickness(20,12,20,12),Margin=new Thickness(0,0,8,8),Child=row};
        footer.SetResourceReference(Border.BackgroundProperty,"Surface");return footer;
    }
    private static ControlTemplate RailTemplate()
    {
        var template=new ControlTemplate(typeof(Button));
        var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.CornerRadiusProperty,new CornerRadius(6));
        border.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);presenter.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);border.AppendChild(presenter);template.VisualTree=border;
        foreach(var property in new[]{UIElement.IsMouseOverProperty,UIElement.IsKeyboardFocusedProperty})
        {var trigger=new Trigger{Property=property,Value=true};trigger.Setters.Add(new Setter(Control.BackgroundProperty,new DynamicResourceExtension("Border")));template.Triggers.Add(trigger);}
        return template;
    }
    private static Border InsightCard(UIElement child)
    {
        var card=new Border{CornerRadius=new CornerRadius(12),Padding=new Thickness(16),Child=child};
        card.SetResourceReference(Border.BackgroundProperty,"Card");return card;
    }

    private UIElement BuildNavigationRail()
    {
        var items = new StackPanel { Margin = new Thickness(8, 12, 8, 12) };
        items.Children.Add(Ui.Logo(24));
        foreach (var (label, key, glyph) in new[]
        {
            ("Home", "Overview", "\uE80F"), ("Insights", "Statistics", "\uE9D9"),
            ("Dictionary", "Custom Words", "\uE82D"), ("Snippets", "Snippets", "\uE8C8"),
            ("Style", "Writing", "\uE70F"),
            ("Notetaker", "Meetings", "\uE716"), ("Settings", "General", "\uE713")
        })
        {
            var button = Ui.Button("", () => Navigate(key));
            button.Content = Ui.Icon(key switch
            {
                "Overview"=>"M3,10L12,3L21,10V21H15V14H9V21H3Z",
                "Statistics"=>"M4,20V13M10,20V5M16,20V9M22,20V2",
                "Custom Words"=>"M3,4L12,6L21,4V20L12,22L3,20ZM12,6V22",
                "Snippets"=>"M8,3H21V16H8ZM3,8V21H16",
                "Writing"=>"M4,20L5,14L16,3L21,8L10,19ZM13,6L18,11",
                "Files"=>"M5,2H14L20,8V22H5ZM14,2V8H20",
                "Meetings"=>"M8,3A3,3 0 1 0 8,9A3,3 0 1 0 8,3M2,21V17Q2,12 8,12Q14,12 14,17V21M16,5Q22,5 22,10M17,13Q22,13 22,19",
                _=>Ui.SettingsIcon
            },16);
            button.Template=RailTemplate();railButtons[key]=button;button.Width = 32; button.Height = 32; button.Padding = new Thickness(0);
            button.Margin = new Thickness(0, 8, 0, 0); button.ToolTip = label;
            AutomationProperties.SetName(button, label);
            items.Children.Add(button);
        }
        var rail = new Border { Child = new ScrollViewer { Content = items, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, BorderThickness = new Thickness(0) };
        rail.SetResourceReference(Border.BackgroundProperty, "Sidebar");
        rail.SetResourceReference(Border.BorderBrushProperty, "Border");
        return rail;
    }

    private static readonly (string Label,string Key)[] SettingsDestinations=
    [
        ("General","General"),("Dictation","Dictation"),("Audio & feedback","Audio"),("Shortcuts","Shortcuts"),
        ("Speech & writing models","Models"),("Languages","Languages"),("Applications","Applications"),
        ("Privacy & history","Privacy"),("Performance","Advanced"),("Diagnostics","Debug"),
        ("File transcription","Files"),("Saved history","History"),("About","About"),("Help","Help")
    ];
    private static bool InSettingsWorkspace(string page) => SettingsDestinations.Any(x=>x.Key==page);
    private UIElement SettingsWorkspace(string selected,UIElement content)
    {
        var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(176)});grid.ColumnDefinitions.Add(new ColumnDefinition());
        var navigation=new StackPanel{Margin=new Thickness(0,0,16,0)};
        foreach(var destination in SettingsDestinations)
        {
            var button=Ui.Button(destination.Label,()=>Navigate(destination.Key));
            button.Template=RailTemplate();button.HorizontalAlignment=HorizontalAlignment.Stretch;button.Height=32;
            button.Margin=new Thickness(0,2,0,2);button.FontSize=12;button.ToolTip=destination.Label;
            button.SetResourceReference(Control.BackgroundProperty,destination.Key==selected?"SurfaceSelected":"Surface");
            navigation.Children.Add(button);
        }
        grid.Children.Add(navigation);Grid.SetColumn(content,1);grid.Children.Add(content);return grid;
    }

    private UIElement DesktopHome()
    {
        var totals=c.History.Statistics().Where(x=>x.Application!="Meeting").ToArray();
        var words=totals.Sum(x=>x.Words);var seconds=totals.Sum(x=>x.Duration);
        var columns=new Grid();columns.ColumnDefinitions.Add(new ColumnDefinition());columns.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(240)});
        var main=new StackPanel{Margin=new Thickness(0,0,24,0)};
        main.Children.Add(Ui.Text(DateTime.Now.Hour<12?"Good morning.":DateTime.Now.Hour<18?"Good afternoon.":"Good evening.",24));
        var keycap=new Border{CornerRadius=new CornerRadius(6),Padding=new Thickness(10,6,10,6),HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,8,0,20),Child=Ui.Text(c.Settings.PlainHotkey.ToString(),13)};
        keycap.SetResourceReference(Border.BackgroundProperty,"Card");main.Children.Add(keycap);
        main.Children.Add(Ui.Row(Ui.Button("Start dictation",DictationAction),Ui.Button("Privacy settings",()=>Navigate("Privacy"))));
        var search=new TextBox{Height=34,MinHeight=34,MaxWidth=320,HorizontalAlignment=HorizontalAlignment.Left,Width=280,Margin=new Thickness(0,12,0,12),ToolTip="Search retained dictations"};
        AutomationProperties.SetName(search,"Search dictation history");
        search.Visibility=c.Settings.StoreHistory?Visibility.Visible:Visibility.Collapsed;
        var history=new StackPanel();
        void Refresh()
        {
            history.Children.Clear();
            if(!c.Settings.StoreHistory)
            {
                var note=Ui.Stack(Ui.Text("Your words can stay transient.",18),Ui.Text("Transcript history is off. Usage counts are saved without retaining your dictated text.",13,true),
                    Ui.Button("Enable history…",()=>{if(Confirm("Save future dictation transcripts locally on this PC?")){c.Settings.StoreHistory=true;c.SaveSettings();Navigate("Overview");}}));
                history.Children.Add(InsightCard(note));
            }
            var entries=c.History.Search(search.Text);
            if(entries.Count==0&&c.Settings.StoreHistory)history.Children.Add(InsightCard(Ui.Stack(Ui.Text("Ready for your first saved dictation",18),Ui.Text("Use your shortcut in a text field. Your retained dictations will appear here.",13,true))));
            foreach(var group in entries.GroupBy(x=>x.Timestamp.LocalDateTime.Date))
            {
                var label=Ui.Text(group.Key==DateTime.Today?"Today":group.Key.ToString("dddd, d MMMM"),13,true);label.Margin=new Thickness(0,20,0,8);history.Children.Add(label);
                foreach(var entry in group)
                {
                    var content=string.IsNullOrEmpty(entry.Enhanced)?entry.Original:entry.Enhanced;
                    history.Children.Add(InsightCard(Ui.Stack(Ui.Text(entry.Timestamp.LocalDateTime.ToString("HH:mm")+" · "+ApplicationLabel(entry.Application),12,true),
                        Ui.Text(content,14),Ui.Row(Ui.Button("Copy",()=>c.Clipboard.SetText(content)),Ui.Button("Delete",()=>{if(Confirm("Delete this dictation?")){c.History.Delete(entry.Id);Refresh();}})))));
                }
            }
        }
        search.TextChanged+=(_,_)=>Refresh();Refresh();
        main.Children.Add(Ui.Text("Dictation history",16));
        if(c.Settings.StoreHistory)main.Children.Add(Ui.Text("Search saved dictations",12,true));
        main.Children.Add(search);main.Children.Add(history);columns.Children.Add(main);
        var days=c.History.DailyActivity(false);var today=DateOnly.FromDateTime(DateTime.Today);var streak=0;var day=days.GetValueOrDefault(today)>0?today:today.AddDays(-1);
        while(days.GetValueOrDefault(day)>0){streak++;day=day.AddDays(-1);}
        var side=Ui.Stack(InsightCard(Ui.Stack(Ui.Text(words.ToString("N0"),26),Ui.Text("Words dictated",13,true))),
            InsightCard(Ui.Stack(Ui.Text((seconds>0?words/(seconds/60):0).ToString("N0"),26),Ui.Text("Words per minute",13,true))),
            InsightCard(Ui.Stack(Ui.Text(streak+" day streak",18),Ui.Text(c.SpeechModelName,13,true),Ui.Text(c.PresenceLabel,12,true))));
        foreach(FrameworkElement card in side.Children)card.Margin=new Thickness(0,0,0,16);
        Grid.SetColumn(side,1);columns.Children.Add(side);return columns;
    }
    private static string ApplicationLabel(string executable) => executable.ToLowerInvariant() switch
    {
        "chrome.exe"=>"Google Chrome","notepad.exe"=>"Notepad","searchhost.exe"=>"Windows Search",
        "chatgpt.exe"=>"ChatGPT","code.exe"=>"Visual Studio Code","msedge.exe"=>"Microsoft Edge","meeting"=>"Meetings",
        _=>System.IO.Path.GetFileNameWithoutExtension(executable)
    };

    private static UIElement HeatLegend()
    {
        var row=new StackPanel{Orientation=Orientation.Horizontal};
        row.Children.Add(Ui.Text("Less",12,true));
        for(var i=0;i<5;i++){var swatch=new Border{Width=8,Height=8,CornerRadius=new CornerRadius(2),Margin=new Thickness(2,4,2,0),Opacity=.2+i*.2};swatch.SetResourceReference(Border.BackgroundProperty,"Accent");row.Children.Add(swatch);}
        row.Children.Add(Ui.Text("More",12,true));return row;
    }
    private UIElement DesktopInsights()
    {
        var tabs=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,20)};
        var body=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch};
        var labels=new List<TextBlock>();
        foreach(var name in new[]{"Your usage","Your voice"})
        {
            var tab=Ui.Button(name,()=>{});tab.Template=RailTemplate();tab.Background=Brushes.Transparent;tab.Width=100;tab.Height=32;tab.Margin=new Thickness(0,0,16,0);
            var text=Ui.Text(name,13);text.Margin=new Thickness(0);if(name=="Your usage")text.TextDecorations=TextDecorations.Underline;
            tab.Content=text;labels.Add(text);
            tab.Click+=(_,_)=>{foreach(var label in labels)label.TextDecorations=null;text.TextDecorations=TextDecorations.Underline;body.Content=InsightBody(name=="Your voice");};tabs.Children.Add(tab);
        }
        var line=new Border{Height=1,Margin=new Thickness(0,0,0,24)};line.SetResourceReference(Border.BackgroundProperty,"Border");
        body.Content=InsightBody(false);return Ui.Stack(tabs,line,body);
    }
    private UIElement InsightBody(bool voice)
    {
        var totals=c.History.Statistics().Where(x=>x.Application!="Meeting").ToArray();var words=totals.Sum(x=>x.Words);var seconds=totals.Sum(x=>x.Duration);var count=totals.Sum(x=>x.Dictations);
        var metrics=new UniformGrid{Columns=3,Margin=new Thickness(0,0,0,16)};
        var values=voice?new[]{((seconds>0?words/(seconds/60):0).ToString("N0"),"Words per minute"),((count>0?seconds/count:0).ToString("N0")+" s","Average dictation"),(count.ToString("N0"),"Dictations")}
            :new[]{((seconds>0?words/(seconds/60):0).ToString("N0"),"Words per minute"),(c.History.TextImprovements().ToString("N0"),"Text improvements"),(words.ToString("N0"),"Words dictated")};
        foreach(var (value,label) in values){var number=Ui.Text(value,24);number.Margin=new Thickness(0,0,0,8);var card=InsightCard(Ui.Stack(number,Ui.Text(label,13,true)));card.Margin=new Thickness(0,0,8,0);if(label=="Text improvements")card.ToolTip="Outputs changed by text processing. Legacy totals include meeting and file transcription improvements.";metrics.Children.Add(card);}
        var columns=new Grid();columns.ColumnDefinitions.Add(new ColumnDefinition());columns.ColumnDefinitions.Add(new ColumnDefinition());
        var usage=new StackPanel();usage.Children.Add(Ui.Text(voice?"Your languages":"Desktop usage",16));
        if(voice)usage.ToolTip="Language metadata is supplied by the ASR engine. Parakeet does not report language IDs. Older records may reflect a selected language instead of detected evidence.";
        var groups=totals.GroupBy(x=>voice?x.Language:x.Application).Select(g=>(Name:voice?(g.Key=="auto"?"Not reported by engine":g.Key):ApplicationLabel(g.Key),Words:g.Sum(x=>x.Words))).OrderByDescending(x=>x.Words).ToArray();
        foreach(var group in groups.Length>0?groups:voice?Array.Empty<(string,long)>():new[]{("AI prompts",0L),("Documents",0L),("Messages",0L),("Other tasks",0L)})
        {
            var percent=words>0?100d*group.Item2/words:0;
            var row=new DockPanel{Margin=new Thickness(0,12,0,4)};var value=Ui.Text(percent.ToString("N0")+"%",12,true);DockPanel.SetDock(value,Dock.Right);row.Children.Add(value);row.Children.Add(Ui.Text(group.Item1,12));usage.Children.Add(row);
            var fill=new Border{CornerRadius=new CornerRadius(3),HorizontalAlignment=HorizontalAlignment.Left};fill.SetResourceReference(Border.BackgroundProperty,"Accent");
            var bar=new Border{Height=5,CornerRadius=new CornerRadius(3),Child=fill};bar.SetResourceReference(Border.BackgroundProperty,"Border");
            bar.SizeChanged+=(_,_)=>fill.Width=bar.ActualWidth*percent/100;usage.Children.Add(bar);
        }
        if(words==0)usage.Children.Add(Ui.Text("Start dictating to see your activity.",13,true));
        var left=InsightCard(usage);left.Margin=new Thickness(0,0,8,0);left.MinHeight=340;columns.Children.Add(left);
        var activity=c.History.DailyActivity(false);var today=DateOnly.FromDateTime(DateTime.Today);
        var longest=0;var run=0;DateOnly? previous=null;
        foreach(var date in activity.Where(x=>x.Value>0).Select(x=>x.Key).Order()){run=previous.HasValue&&date==previous.Value.AddDays(1)?run+1:1;longest=Math.Max(longest,run);previous=date;}
        var current=0;var cursor=activity.GetValueOrDefault(today)>0?today:today.AddDays(-1);
        while(activity.GetValueOrDefault(cursor)>0){current++;cursor=cursor.AddDays(-1);}
        var calendar=new Grid{Margin=new Thickness(0,12,0,16)};calendar.RowDefinitions.Add(new RowDefinition{Height=new GridLength(24)});calendar.RowDefinitions.Add(new RowDefinition());
        for(var i=0;i<16;i++)calendar.ColumnDefinitions.Add(new ColumnDefinition());
        var start=today.AddDays(-105);start=start.AddDays(-(int)start.DayOfWeek);string? previousMonth=null;
        for(var week=0;week<16;week++)
        {
            var date=start.AddDays(week*7);var month=date.ToString("MMM");
            if(month!=previousMonth&&week<14){var label=Ui.Text(month,10,true);Grid.SetColumn(label,week);Grid.SetColumnSpan(label,3);calendar.Children.Add(label);}previousMonth=month;
            var days=new UniformGrid{Rows=7};
            for(var day=0;day<7;day++)
            {
                var d=date.AddDays(day);var amount=activity.GetValueOrDefault(d);
                var cell=new Border{Height=20,CornerRadius=new CornerRadius(3),Margin=new Thickness(2),ToolTip=$"{d:dddd, d MMMM yyyy} · {amount} dictations",Opacity=amount==0?1:Math.Min(1,.35+amount/20d)};
                cell.SetResourceReference(Border.BackgroundProperty,amount==0?"Border":"Accent");if(d>today)cell.Visibility=Visibility.Hidden;AutomationProperties.SetName(cell,cell.ToolTip.ToString());days.Children.Add(cell);
            }
            Grid.SetRow(days,1);Grid.SetColumn(days,week);calendar.Children.Add(days);
        }
        var right=InsightCard(Ui.Stack(Ui.Text("Your activity",16),Ui.Text($"{current} day streak · Longest {longest}",13,true),calendar,HeatLegend()));Grid.SetColumn(right,1);columns.Children.Add(right);
        return voice?Ui.Stack(metrics,columns):Ui.Stack(metrics,BuildTimeSavingsCard(),columns);
    }
}
