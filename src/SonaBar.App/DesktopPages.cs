using System.Windows.Automation;
using System.Windows.Controls.Primitives;

namespace SonaBar.App;

public sealed partial class MainWindow
{
    private UIElement BuildNavigationRail()
    {
        var items = new StackPanel { Margin = new Thickness(8, 16, 8, 16) };
        items.Children.Add(Ui.Logo(32));
        foreach (var (label, key, glyph) in new[]
        {
            ("Home", "Overview", "\uE80F"), ("Insights", "Statistics", "\uE9D9"),
            ("Dictionary", "Custom Words", "\uE82D"), ("Snippets", "Snippets", "\uE8C8"),
            ("Writing", "Writing", "\uE70F"), ("Files", "Files", "\uE8A5"),
            ("Meetings", "Meetings", "\uE716"), ("Settings", "General", "\uE713")
        })
        {
            var button = Ui.Button("", () => Navigate(key));
            button.Content = new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe Fluent Icons"), FontSize = 18 };
            button.Width = 44; button.Height = 44; button.Padding = new Thickness(0);
            button.Margin = new Thickness(0, 12, 0, 0); button.ToolTip = label;
            AutomationProperties.SetName(button, label);
            items.Children.Add(button);
        }
        var more = Ui.Button("…", () => { });
        var menu = new ContextMenu();
        var pin = new MenuItem { Header = "Keep SonaBar on top", IsCheckable = true, IsChecked = Topmost };
        pin.Click += (_, _) => Topmost = pin.IsChecked;
        menu.Items.Add(pin);
        foreach (var destination in PageCatalog)
        {
            var item = new MenuItem { Header = destination.Label };
            item.Click += (_, _) => Navigate(destination.Key); menu.Items.Add(item);
        }
        more.Click += (_, _) => { menu.PlacementTarget = more; menu.IsOpen = true; };
        more.ToolTip = "All pages"; AutomationProperties.SetName(more, "All pages");
        items.Children.Add(more);
        var rail = new Border { Child = new ScrollViewer { Content = items, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, BorderThickness = new Thickness(0, 0, 1, 0) };
        rail.SetResourceReference(Border.BackgroundProperty, "Sidebar");
        rail.SetResourceReference(Border.BorderBrushProperty, "Border");
        return rail;
    }

    private UIElement DesktopHome()
    {
        var history = new StackPanel();
        void Refresh(string query)
        {
            history.Children.Clear();
            var entries = c.History.Search(query);
            if (entries.Count == 0) history.Children.Add(Ui.Text(c.Settings.StoreHistory ? "Your saved dictations will appear here." : "History is off. Enable it in Privacy to keep your dictations.", 14, true));
            foreach (var group in entries.GroupBy(entry => entry.Timestamp.LocalDateTime.Date))
            {
                var date = Ui.Text(group.Key == DateTime.Today ? "Today" : group.Key.ToString("dddd, d MMMM"), 14, true);
                date.Margin = new Thickness(0, 24, 0, 12); history.Children.Add(date);
                foreach (var entry in group)
                {
                    var copy = Ui.Button("Copy", () => c.Clipboard.SetText(string.IsNullOrEmpty(entry.Enhanced) ? entry.Original : entry.Enhanced));
                    var delete = Ui.Button("Delete", () => { if (Confirm("Delete this dictation?")) { c.History.Delete(entry.Id); Refresh(query); } });
                    history.Children.Add(Ui.Stack(Ui.Text(entry.Timestamp.LocalDateTime.ToString("HH:mm") + "  ·  " + entry.Application, 12, true), Ui.Text(string.IsNullOrEmpty(entry.Enhanced) ? entry.Original : entry.Enhanced, 15), Ui.Row(copy, delete)));
                }
            }
        }
        var title = Ui.Text(DateTime.Now.Hour < 12 ? "Good morning." : DateTime.Now.Hour < 18 ? "Good afternoon." : "Good evening.", 28);
        title.FontWeight = FontWeights.SemiBold;
        var search = new TextBox { Margin = new Thickness(0, 24, 0, 0), MaxWidth = 480, HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 280 };
        AutomationProperties.SetName(search, "Search dictation history");
        search.ToolTip = "Search dictation history"; search.TextChanged += (_, _) => Refresh(search.Text);
        Refresh("");
        return Ui.Stack(title, Ui.Text("Dictate with " + c.Settings.PlainHotkey, 16, true),
            Ui.Text(c.SpeechEngineName + " · " + c.ProcessingSummary, 13, true), Ui.Text("Search history", 13, true), search, history);
    }

    private UIElement DesktopInsights()
    {
        var totals = c.History.Statistics();
        var words = totals.Sum(item => item.Words);
        var seconds = totals.Sum(item => item.Duration);
        var metrics = new UniformGrid { Columns = 3, Margin = new Thickness(0, 8, 0, 32) };
        metrics.Children.Add(Ui.Stack(Ui.Text(words.ToString("N0"), 32), Ui.Text("Words dictated", 13, true)));
        metrics.Children.Add(Ui.Stack(Ui.Text(totals.Sum(item => item.Dictations).ToString("N0"), 32), Ui.Text("Dictations", 13, true)));
        metrics.Children.Add(Ui.Stack(Ui.Text((seconds > 0 ? words / (seconds / 60) : 0).ToString("N0"), 32), Ui.Text("Words per minute", 13, true)));
        var activity = c.History.DailyActivity();
        var calendar = new Grid { Margin = new Thickness(0, 12, 0, 8), HorizontalAlignment = HorizontalAlignment.Left };
        calendar.RowDefinitions.Add(new RowDefinition { Height = new GridLength(24) });
        calendar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for(var index=0; index<28; index++) calendar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        var weekIndex=0;
        var today = DateOnly.FromDateTime(DateTime.Today);
        var start = today.AddDays(-181);
        start = start.AddDays(-(int)start.DayOfWeek);
        string? previousMonth = null;
        for (var week = start; week <= today; week = week.AddDays(7))
        {
            var column = new StackPanel();
            var month = week.ToString("MMM");
            var label = new TextBlock { Text = month != previousMonth ? month : "", Height = 24, FontSize = 11, Width = 48, HorizontalAlignment = HorizontalAlignment.Left, TextWrapping = TextWrapping.NoWrap };
            label.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary"); Grid.SetColumn(label,weekIndex);Grid.SetColumnSpan(label,3);calendar.Children.Add(label);
            previousMonth = month;
            for (var day = 0; day < 7; day++)
            {
                var date = week.AddDays(day);
                var count = activity.GetValueOrDefault(date);
                var cell = new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 0, 4, 4), Opacity = count == 0 ? 1 : Math.Min(1, .35 + count / 20d), ToolTip = $"{date:dddd, d MMMM yyyy} · {count} dictations" };
                cell.SetResourceReference(Border.BackgroundProperty, count == 0 ? "Border" : "Accent");
                if (date > today) cell.Visibility = Visibility.Hidden;
                AutomationProperties.SetName(cell, cell.ToolTip.ToString()); column.Children.Add(cell);
            }
            Grid.SetRow(column,1);Grid.SetColumn(column,weekIndex++);calendar.Children.Add(column);
        }
        var usage = new StackPanel();
        var maximum = Math.Max(1, totals.GroupBy(item => item.Application).Select(group => group.Sum(item => item.Words)).DefaultIfEmpty().Max());
        foreach (var group in totals.GroupBy(item => item.Application).OrderByDescending(group => group.Sum(item => item.Words)))
        {
            var count = group.Sum(item => item.Words);
            var bar = new ProgressBar { Minimum = 0, Maximum = maximum, Value = count, Height = 4, Margin = new Thickness(0, 4, 0, 16), IsTabStop = false };
            bar.SetResourceReference(Control.ForegroundProperty, "Accent");
            usage.Children.Add(Ui.Text(group.Key + "  ·  " + count.ToString("N0") + " words", 13)); usage.Children.Add(bar);
        }
        if (totals.Count == 0) usage.Children.Add(Ui.Text("Application usage appears after your first dictation.", 14, true));
        return Ui.Stack(metrics, Ui.Text("Daily activity", 18),
            new ScrollViewer { Content = calendar, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled },
            Ui.Text("Last six months · daily counts begin with this version", 12, true),
            Ui.Text("Desktop usage", 18), usage);
    }
}
