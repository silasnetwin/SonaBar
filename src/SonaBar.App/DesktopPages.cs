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
        ("General","General"),("SonaBar Mini","Mini"),("Vibe Coding","Vibe Coding"),("MCP","MCP"),("Dictation","Dictation"),("Audio & feedback","Audio"),("Shortcuts","Shortcuts"),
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
        var navScroll=new ScrollViewer{Content=navigation,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        var bodyScroll=new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Padding=new Thickness(0,0,8,12)};
        System.Windows.Automation.AutomationProperties.SetName(navScroll,"Settings categories");System.Windows.Automation.AutomationProperties.SetName(bodyScroll,"Settings content");
        grid.Children.Add(navScroll);Grid.SetColumn(bodyScroll,1);grid.Children.Add(bodyScroll);return grid;
    }

    private HistoryEntry? deletedHistoryUndo;
    private UIElement MiniWorkspace()=>Ui.Stack(
        Ui.Card(Ui.Text("Always within reach",20),Ui.Text("A quiet companion for dictation. Hover over the idle capsule to reveal controls; recording stays in the window you were using.",13,true),
            Ui.SettingRow("Show Mini while idle","Off by default. Uses static dots and no microphone capture or continuous animation.",Ui.Check("",c.Settings.ShowMiniWhenIdle,value=>{c.Settings.ShowMiniWhenIdle=value;c.SaveDesktopPreferences();})),
            Ui.SettingRow("Automatically hide Mini","Hide after eight seconds away from its controls. Show it again from the tray.",Ui.Check("",c.Settings.AutoHideMini,value=>{c.Settings.AutoHideMini=value;c.SaveDesktopPreferences();})),
            Ui.Row(Ui.Button("Show Mini",c.ShowMini),Ui.Button("Reset position",()=>{c.Settings.OverlayPixelLeft=null;c.Settings.OverlayPixelTop=null;c.SaveDesktopPreferences();c.ShowMini();}))),
        Ui.Card(Ui.Text("Upcoming meetings",18),Ui.Text("No calendar connected",14),Ui.Text("Calendar connections are not available in this build. SonaBar does not read your calendars or start meeting recordings automatically.",13,true),Ui.Button("Open Notetaker",()=>Navigate("Meetings"))),
        Ui.Card(Ui.Text("Your dictation setup",18),Ui.Text(c.Settings.PlainHotkey+" · "+c.SpeechModelName,14),Ui.Text(c.PresenceLabel,13,true),Ui.Row(Ui.Button("Microphone",()=>Navigate("Audio")),Ui.Button("Shortcuts",()=>Navigate("Shortcuts")))));

    private UIElement DesktopHome()
    {
        var snapshot=c.History.Insights();var totals=snapshot.Lifetime.Where(x=>InsightsMetrics.IsDictation(x.Application)).ToArray();
        var daily=snapshot.Daily.Where(x=>InsightsMetrics.IsDictation(x.Application)).ToArray();var today=DateOnly.FromDateTime(DateTime.Today);
        var words=totals.Sum(x=>x.Words);var seconds=totals.Sum(x=>x.RecordingSeconds);var count=totals.Sum(x=>x.Dictations);
        var streak=InsightsMetrics.Streaks(daily.Where(x=>x.Dictations>0).Select(x=>x.Day),today).Current;
        var savings=TimeSavings.Calculate(snapshot.Savings,SavingsRange.For("All time",today),c.Settings.TypingWordsPerMinute);
        var columns=new Grid{MaxWidth=1040,HorizontalAlignment=HorizontalAlignment.Stretch};columns.ColumnDefinitions.Add(new ColumnDefinition());columns.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(236)});columns.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});columns.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        var main=new StackPanel{Margin=new Thickness(0,0,24,0)};
        main.Children.Add(Ui.Text(DateTime.Now.Hour<12?"Good morning.":DateTime.Now.Hour<18?"Good afternoon.":"Good evening.",24));
        var keycap=new Border{CornerRadius=new CornerRadius(6),Padding=new Thickness(10,6,10,6),HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,8,0,16),Child=Ui.Text(c.Settings.PlainHotkey.ToString(),13)};
        keycap.SetResourceReference(Border.BackgroundProperty,"Card");main.Children.Add(keycap);
        main.Children.Add(Ui.Text(daily.Where(x=>x.Day==today).Sum(x=>x.Dictations).ToString("N0")+" dictations today",13,true));
        var start=Ui.Button("Start dictation",DictationAction);var startStyle=new Style(typeof(Button),(Style)FindResource(typeof(Button)));var pausedTrigger=new DataTrigger{Binding=new System.Windows.Data.Binding(nameof(AppController.Paused)),Value=true};pausedTrigger.Setters.Add(new Setter(IsEnabledProperty,false));startStyle.Triggers.Add(pausedTrigger);start.Style=startStyle;
        main.Children.Add(Ui.Row(start,Ui.Button("Open Notetaker",()=>Navigate("Meetings"))));
        var search=new TextBox{Height=32,MinHeight=32,Width=280,MaxWidth=320,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,6,0,12),ToolTip="Search retained dictations"};
        AutomationProperties.SetName(search,"Search dictation history");search.Visibility=c.Settings.StoreHistory?Visibility.Visible:Visibility.Collapsed;
        var history=new StackPanel();var undo=Ui.Button("Undo delete",()=>{if(c.Settings.StoreHistory&&deletedHistoryUndo is {} entry&&c.History.RestoreRetainedEntry(entry)){deletedHistoryUndo=null;Navigate("Overview");}});undo.IsEnabled=c.Settings.StoreHistory&&deletedHistoryUndo is not null;undo.Visibility=undo.IsEnabled?Visibility.Visible:Visibility.Collapsed;
        void Export(string text){var dialog=new Microsoft.Win32.SaveFileDialog{Filter="Text file|*.txt|Markdown|*.md",FileName="SonaBar-dictation.txt"};if(dialog.ShowDialog(this)==true)File.WriteAllText(dialog.FileName,text);}
        void Refresh()
        {
            history.Children.Clear();
            if(!c.Settings.StoreHistory)
            {
                history.Children.Add(InsightCard(Ui.Stack(Ui.Text("Your words can stay transient.",18),Ui.Text("Transcript history is off. Usage counts are saved without retaining your dictated text. Previously saved text stays private until you open Saved history.",13,true),Ui.Button("Enable history…",()=>{if(Confirm("Save future dictation transcripts locally on this PC?")){c.Settings.StoreHistory=true;c.SaveDesktopPreferences();Navigate("Overview");}}))));return;
            }
            var entries=c.History.Search(search.Text).Where(x=>InsightsMetrics.IsDictation(x.Application)).OrderByDescending(x=>x.Timestamp).ThenByDescending(x=>x.Id).Take(100).ToArray();
            if(entries.Length==0)history.Children.Add(InsightCard(Ui.Stack(Ui.Text(search.Text.Length>0?"No matching dictations":"Ready for your first saved dictation",18),Ui.Text("Use your shortcut in a text field. Your retained dictations will appear here.",13,true))));
            foreach(var group in entries.GroupBy(x=>x.Timestamp.LocalDateTime.Date))
            {
                var label=Ui.Text(group.Key==DateTime.Today?"Today":group.Key.ToString("dddd, d MMMM"),13,true);label.Margin=new Thickness(0,16,0,8);history.Children.Add(label);
                foreach(var entry in group)
                {
                    var text=string.IsNullOrEmpty(entry.Enhanced)?entry.Original:entry.Enhanced;
                    void Delete(){if(Confirm("Delete this saved dictation? Undo is available in this session.")){c.History.Delete(entry.Id);deletedHistoryUndo=entry;undo.IsEnabled=true;undo.Visibility=Visibility.Visible;Refresh();}}
                    void Edit()
                    {
                        var dialog=new ThemedWindow{Owner=this,Title="Edit saved dictation",Width=620,Height=420,MinWidth=420,MinHeight=300,WindowStartupLocation=WindowStartupLocation.CenterOwner};
                        var editor=Ui.Input(text,true);editor.AcceptsReturn=true;editor.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
                        var layout=new DockPanel{Margin=new Thickness(24)};var buttons=Ui.Row(Ui.Button("Save",()=>{c.History.UpdateRetainedText(entry.Id,editor.Text);dialog.Close();Refresh();}),Ui.Button("Cancel",dialog.Close));DockPanel.SetDock(buttons,Dock.Bottom);layout.Children.Add(buttons);layout.Children.Add(editor);dialog.Content=layout;dialog.ShowDialog();
                    }
                    var menu=new ContextMenu();void Action(string title,Action action){var item=new MenuItem{Header=title};item.Click+=(_,_)=>action();menu.Items.Add(item);}
                    Action("Copy",()=>c.Clipboard.SetText(text));Action("Edit…",Edit);Action("Export…",()=>Export(text));menu.Items.Add(new Separator());Action("Delete",Delete);
                    Button? more=null;more=Ui.Button("More",()=>{menu.PlacementTarget=more;menu.Placement=PlacementMode.Bottom;menu.IsOpen=true;});AutomationProperties.SetName(more,"Actions for dictation at "+entry.Timestamp.LocalDateTime.ToString("HH:mm"));
                    var excerpt=Ui.Text(text,14);excerpt.TextWrapping=TextWrapping.Wrap;excerpt.MaxHeight=54;excerpt.LineHeight=18;excerpt.TextTrimming=TextTrimming.CharacterEllipsis;excerpt.ToolTip=text;
                    var row=Ui.Stack(Ui.Text(entry.Timestamp.LocalDateTime.ToString("HH:mm")+" · "+ApplicationLabel(entry.Application),12,true),excerpt,Ui.Row(Ui.Button("Copy",()=>c.Clipboard.SetText(text)),more));
                    var border=new Border{Child=row,Padding=new Thickness(0,8,0,12),BorderThickness=new Thickness(0,0,0,1),ContextMenu=menu};border.SetResourceReference(Border.BorderBrushProperty,"Line");history.Children.Add(border);
                }
            }
            if(entries.Length==100)history.Children.Add(Ui.Text("Showing the latest 100 matches. Use search or Saved history for older entries.",12,true));
        }
        search.TextChanged+=(_,_)=>Refresh();Refresh();main.Children.Add(Ui.Row(Ui.Text("Dictation history",16),undo));if(c.Settings.StoreHistory)main.Children.Add(Ui.Text("Search saved dictations",12,true));main.Children.Add(search);main.Children.Add(history);columns.Children.Add(main);
        var presence=Ui.Text(c.PresenceLabel,12,true);presence.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding(nameof(AppController.PresenceLabel)));
        var side=Ui.Stack(InsightCard(Ui.Stack(Ui.Text(words.ToString("N0"),24),Ui.Text("Words dictated",13,true),Ui.Text(count.ToString("N0")+" dictations",12,true))),
            InsightCard(Ui.Stack(Ui.Text((seconds>0?words/(seconds/60):0).ToString("N0"),24),Ui.Text("Words per minute",13,true),Ui.Text(streak+" day streak",12,true))),
            InsightCard(Ui.Stack(Ui.Text(InsightsMetrics.HasEnoughSavingsData(savings)?TimeSpan.FromSeconds(Math.Abs(savings.SavedSeconds)).TotalMinutes.ToString("N1")+" min":"Collecting data",20),Ui.Text(savings.SavedSeconds<0&&InsightsMetrics.HasEnoughSavingsData(savings)?"Estimated additional time":"Estimated time saved",13,true),Ui.Button("View Insights",()=>Navigate("Statistics")))),
            InsightCard(Ui.Stack(Ui.Text("Your voice",16),Ui.Text(count>0?Math.Round((double)words/count)+" words per dictation":"Your profile grows with use.",13,true),Ui.Text(c.SpeechModelName,12,true),presence,Ui.Button("SonaBar Mini",()=>Navigate("Mini")))));
        foreach(FrameworkElement card in side.Children)card.Margin=new Thickness(0,0,0,12);Grid.SetColumn(side,1);columns.Children.Add(side);
        columns.SizeChanged+=(_,_)=>{var narrow=columns.ActualWidth<680;columns.ColumnDefinitions[1].Width=narrow?new GridLength(0):new GridLength(236);Grid.SetColumn(side,narrow?0:1);Grid.SetRow(side,narrow?1:0);main.Margin=new Thickness(0,0,narrow?0:24,narrow?16:0);};
        return columns;
    }
    private static string ApplicationLabel(string executable) => executable.ToLowerInvariant() switch
    {
        "discordcanary.exe"=>"Discord Canary","discord.exe"=>"Discord","chrome.exe"=>"Google Chrome","notepad.exe"=>"Notepad","searchhost.exe"=>"Windows Search",
        "chatgpt.exe"=>"ChatGPT","code.exe"=>"Visual Studio Code","msedge.exe"=>"Microsoft Edge","meeting"=>"Meetings",
        _=>System.IO.Path.GetFileNameWithoutExtension(executable)
    };

    private static UIElement HeatLegend()
    {
        var row=new StackPanel{Orientation=Orientation.Horizontal};
        var less=SmallText("Less",11);less.Margin=new Thickness(0,0,4,0);row.Children.Add(less);
        for(var i=0;i<5;i++){var swatch=new Border{Width=8,Height=8,CornerRadius=new CornerRadius(2),Margin=new Thickness(2,4,2,0),Opacity=.2+i*.2};swatch.SetResourceReference(Border.BackgroundProperty,"Accent");row.Children.Add(swatch);}
        var more=SmallText("More",11);more.Margin=new Thickness(4,0,0,0);row.Children.Add(more);return row;
    }
    private UIElement DesktopInsights()=>BuildInsightsV3();
}
