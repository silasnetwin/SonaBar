using Size = System.Windows.Size;
using Brush = System.Windows.Media.Brush;
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;
using System.Globalization;
using System.Windows.Automation;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace SonaBar.App;

/// <summary>Local aggregate-only artwork. No history query, transcript, app path or user identity.</summary>
internal sealed class HighlightsWindow:ThemedWindow
{
    private readonly AppController c;
    private readonly Action<BitmapSource> copy;
    private readonly Dictionary<string,ComboBox> selectors=new();
    internal bool ArtworkFits {get;private set;}
    private readonly InsightsSnapshot snapshot;
    private string period="This month",theme="Graphite",format="Square",template="Overview";
    private readonly System.Windows.Controls.Image preview=new(){Stretch=Stretch.Uniform};
    private readonly TextBlock status=Ui.Text("Images include aggregate statistics only. No transcripts or personal identifiers.",12,true);
    internal BitmapSource? PreviewImage=>preview.Source as BitmapSource;
    internal HighlightsWindow(Window owner,AppController controller,Action<BitmapSource>? copyImage=null)
    {
        copy=copyImage??(image=>System.Windows.Clipboard.SetImage(image));c=controller;snapshot=c.History.Insights();UseNativeChrome();Owner=owner;ShowInTaskbar=false;Title="SonaBar Highlights";
        Width=Math.Min(920,SystemParameters.WorkArea.Width-32);Height=Math.Min(744,SystemParameters.WorkArea.Height-32);MinWidth=600;MinHeight=560;
        RenderOptions.SetBitmapScalingMode(preview,BitmapScalingMode.HighQuality);preview.UseLayoutRounding=true;preview.SnapsToDevicePixels=true;
        var root=new DockPanel{Margin=new Thickness(24)};
        var heading=Ui.Stack(Ui.Text("Your voice, in perspective",24),Ui.Text("Create a private, local summary of your actual SonaBar usage.",13,true));DockPanel.SetDock(heading,Dock.Top);root.Children.Add(heading);
        var choices=new WrapPanel{Margin=new Thickness(0,8,0,16)};
        void Select(string label,string[] values,string selected,Action<string> changed)
        {
            var choice=Ui.Choice(values,selected,value=>{changed(value);Refresh();});choice.Width=172;choice.Height=32;choice.Margin=new Thickness(0,4,12,0);AutomationProperties.SetName(choice,label);selectors[label]=choice;
            choices.Children.Add(Ui.Stack(Ui.Text(label,12,true),choice));
        }
        Select("Period",["This week","This month","This year","All time"],period,value=>period=value);
        Select("Card",["Overview","Words dictated","Time saved","Speaking speed","Activity"],template,value=>template=value);
        Select("Visual theme",["Warm Editorial","Graphite","Teal","Monochrome","Soft Lavender"],theme,value=>theme=value);
        Select("Format",["Square","Portrait","Landscape"],format,value=>format=value);
        DockPanel.SetDock(choices,Dock.Top);root.Children.Add(choices);
        var footer=Ui.Stack(status,Ui.Row(Ui.Button("Copy image",CopyImage),Ui.Button("Export PNG…",Export),Ui.Button("Close",Close)));
        DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
        var frame=new Border{Padding=new Thickness(16),CornerRadius=new CornerRadius(8),Child=preview};frame.SetResourceReference(Border.BackgroundProperty,"Card");root.Children.Add(frame);
        Content=root;KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape)Close();};Refresh();
    }
    internal void Configure(string selectedPeriod,string selectedTheme,string selectedFormat,string selectedTemplate="Overview")
    {selectors["Period"].SelectedItem=selectedPeriod;selectors["Visual theme"].SelectedItem=selectedTheme;selectors["Format"].SelectedItem=selectedFormat;selectors["Card"].SelectedItem=selectedTemplate;}
    internal void CopyImage()=>TryOutput(()=>copy(PreviewImage!),"Image copied.");
    private void Refresh()=>preview.Source=RenderCard();
    private BitmapSource RenderCard()
    {
        var size=format switch {"Portrait"=>new Size(800,1000),"Landscape"=>new Size(1200,675),_=>new Size(960,960)};
        var colors=theme switch
        {
            "Warm Editorial"=>("#F1F0EB","#202020","#666666","#287B76"),
            "Teal"=>("#123B38","#F4FAF9","#BCD5D1","#8DD3C9"),
            "Monochrome"=>("#FAFAFA","#141416","#606066","#303035"),
            "Soft Lavender"=>("#ECE9F4","#282332","#696172","#675586"),
            _=>("#141416","#F4F4F5","#A1A1AA","#73B9B0")
        };
        Brush Brush(string hex)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        var fg=Brush(colors.Item2);var muted=Brush(colors.Item3);var accent=Brush(colors.Item4);
        TextBlock Text(string text,double font,Brush? color=null)=>new(){Text=text,FontSize=font,Foreground=color??fg,FontFamily=new FontFamily("Segoe UI Variable Text"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,format=="Landscape"?8:12)};
        var today=DateOnly.FromDateTime(DateTime.Today);var range=SavingsRange.For(period,today);
        var apps=period=="All time"?snapshot.Lifetime:snapshot.Daily.Where(x=>x.Day>=range.Start&&x.Day<=range.End).GroupBy(x=>x.Application).Select(g=>new ApplicationUsage(g.Key,g.Sum(x=>x.Words),g.Sum(x=>x.Dictations),g.Sum(x=>x.RecordingSeconds))).ToArray();
        var words=apps.Sum(x=>x.Words);var duration=apps.Sum(x=>x.RecordingSeconds);var dictations=apps.Sum(x=>x.Dictations);
        var savings=TimeSavings.Calculate(snapshot.Savings,range,c.Settings.TypingWordsPerMinute);
        var streak=InsightsMetrics.Streaks(snapshot.Daily.Where(x=>x.Day>=range.Start&&x.Day<=range.End&&x.Dictations>0).Select(x=>x.Day),range.End);
        var wpm=duration>0?words*60/duration:0;
        var root=new Border{Width=size.Width,Height=size.Height,Background=Brush(colors.Item1),Padding=new Thickness(format=="Landscape"?40:56)};
        var layout=new DockPanel();root.Child=layout;
        var header=new StackPanel{Children={Text("sonabar.",format=="Landscape"?20:28,accent),Text(period=="All time"?"All-time highlights":$"{range.Start:d MMM} — {range.End:d MMM yyyy}",16,muted)}};DockPanel.SetDock(header,Dock.Top);layout.Children.Add(header);
        var foot=Text($"Local · Private · Yours\nMeasured timing: {savings.MeasuredDictations:N0}/{dictations:N0} dictations · Typing baseline {c.Settings.TypingWordsPerMinute} WPM",16,muted);DockPanel.SetDock(foot,Dock.Bottom);layout.Children.Add(foot);
        var body=new StackPanel{VerticalAlignment=VerticalAlignment.Center};layout.Children.Add(body);
        string Saved()=>InsightsMetrics.HasEnoughSavingsData(savings)?$"{(savings.SavedSeconds<0?"−":"+")}{Math.Abs(savings.SavedSeconds)/60:N1} min":"Collecting data";
        var hero=template switch {"Time saved"=>Saved(),"Speaking speed"=>$"{wpm:N0} WPM","Activity"=>$"{dictations:N0}",_=>words.ToString("N0")};
        body.Children.Add(Text(template=="Overview"?"Your words, your momentum":template,format=="Landscape"?24:28,muted));body.Children.Add(Text(hero,hero=="Collecting data"?36:format=="Landscape"?56:88,accent));
        body.Children.Add(Text(template switch {"Time saved"=>"Estimated time saved — negative means slower than typing","Speaking speed"=>"Delivered words per recording minute","Activity"=>"Successful dictations",_=>"Words dictated"},20,muted));
        var stats=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Margin=new Thickness(0,16,0,16)};
        foreach(var (value,label) in new[]{($"{wpm:N0}","Words per minute"),(Saved(),"Estimated time saved"),($"{streak.Current:N0} / {streak.Longest:N0}","Current / longest day streak")})stats.Children.Add(new StackPanel{Children={Text(value,28),Text(label,16,muted)}});
        body.Children.Add(stats);
        var chartStart=range.Start==DateOnly.MinValue?(snapshot.Daily.Count>0?snapshot.Daily.Min(x=>x.Day):range.End):range.Start;var span=Math.Max(1,range.End.DayNumber-chartStart.DayNumber+1);var buckets=Math.Min(12,span);
        var activity=new System.Windows.Controls.Primitives.UniformGrid{Columns=buckets,Height=40,Margin=new Thickness(0,8,0,16)};
        var recent=Enumerable.Range(0,buckets).Select(i=>{var a=chartStart.AddDays(span*i/buckets);var b=chartStart.AddDays(span*(i+1)/buckets-1);return snapshot.Daily.Where(x=>x.Day>=a&&x.Day<=b).Sum(x=>x.Words);}).ToArray();var peak=Math.Max(1,recent.Max());
        foreach(var amount in recent)activity.Children.Add(new Border{Height=40d*amount/peak,VerticalAlignment=VerticalAlignment.Bottom,Background=accent,CornerRadius=new CornerRadius(2),Margin=new Thickness(0,0,8,0)});
        body.Children.Add(activity);

        var shares=InsightsMetrics.Percentages(apps.GroupBy(x=>VoiceMetrics.ShareApplication(x.Application)).Select(g=>(g.Key,(double)g.Sum(x=>x.Words))));
        body.Children.Add(Text(shares.Count>0?"Top applications · words: "+string.Join(" · ",shares.Take(3).Select(x=>$"{x.Name} {x.Percent}%")):"Your highlights grow with each dictation.",16,muted));
        if(!InsightsMetrics.HasEnoughSavingsData(savings))body.Children.Add(Text("Time-saved headline requires 10 timed dictations and 100 measured words. Untimed history is excluded.",16,muted));
        root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
        ArtworkFits=body.DesiredSize.Height<=body.ActualHeight+.5;
        var bitmap=new RenderTargetBitmap((int)size.Width*2,(int)size.Height*2,192,192,PixelFormats.Pbgra32);bitmap.Render(root);bitmap.Freeze();return bitmap;
    }
    internal void SavePng(string path)
    {var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(PreviewImage!));using var stream=File.Create(path);encoder.Save(stream);}
    private void Export()
    {
        var dialog=new SaveFileDialog{Title="Export SonaBar Highlights",Filter="PNG image|*.png",FileName="SonaBar-Highlights-"+DateTime.Today.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+".png"};
        if(dialog.ShowDialog(this)==true)TryOutput(()=>SavePng(dialog.FileName),"PNG exported locally.");
    }
    private void TryOutput(Action action,string message)
    {try{action();status.Text=message;}catch(Exception error) when(error is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.ExternalException){status.Text="Could not save or copy the image. Try again. "+error.Message;}}
}
