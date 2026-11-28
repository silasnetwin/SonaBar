using System.Windows.Automation;
using System.Windows.Interop;
using SonaBar.WindowsIntegration;
namespace SonaBar.App;

/// <summary>An explicitly opened, keyboard-accessible panel. Showing it never starts recording.</summary>
internal sealed class MiniPanelWindow:ThemedWindow
{
    internal MiniPanelWindow(AppController c,Window anchor)
    {
        Width=320;Height=300;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;Topmost=true;Title="SonaBar Mini";
        var closing=false;void Dismiss(){if(!closing){closing=true;Close();}}Closing+=(_,_)=>closing=true;
        var close=Ui.Button("Close",Dismiss);AutomationProperties.SetName(close,"Close SonaBar Mini panel");
        var header=new DockPanel{LastChildFill=true};DockPanel.SetDock(close,Dock.Right);header.Children.Add(close);header.Children.Add(Ui.Text("SonaBar Mini",18));
        var start=Ui.Button("Start dictation",()=>{c.ToggleDictation();Dismiss();});start.IsEnabled=!c.Paused&&!c.Busy;start.ToolTip=c.Settings.PlainHotkey.ToString();
        Content=new Border{Padding=new Thickness(20),CornerRadius=new CornerRadius(14),Child=Ui.Stack(header,Ui.Text("Upcoming meetings",13,true),Ui.Text("No calendar connected",15),Ui.Text("Calendar connections are not available yet. Nothing is recorded automatically.",13,true),start,Ui.Button("Open Notetaker",()=>{Dismiss();c.OpenWorkspace("Meetings");}),Ui.Button("Mini settings",()=>{Dismiss();c.OpenWorkspace("Mini");}))};
        ((FrameworkElement)Content).Name="MiniPanelContent";
        SourceInitialized+=(_,_)=>{WindowIntegration.RemoveOverlayFrame(new WindowInteropHelper(this).Handle);};
        Loaded+=(_,_)=>{WindowIntegration.PositionMiniPanel(new WindowInteropHelper(this).Handle,new WindowInteropHelper(anchor).Handle,Width,Height);var dpi=VisualTreeHelper.GetDpi(this);WindowIntegration.ApplyRoundedRegion(new WindowInteropHelper(this).Handle,(int)(Width*dpi.DpiScaleX),(int)(Height*dpi.DpiScaleY),(int)(14*dpi.DpiScaleX));close.Focus();};
        KeyDown+=(_,args)=>{if(args.Key==System.Windows.Input.Key.Escape)Dismiss();};
        Deactivated+=(_,_)=>Dismiss();
    }
}
