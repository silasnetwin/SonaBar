using System.Windows.Automation;
using System.Windows.Interop;
using SonaBar.WindowsIntegration;
namespace SonaBar.App;

/// <summary>An explicitly opened, keyboard-accessible panel. Showing it never starts recording.</summary>
internal sealed class MiniPanelWindow:ThemedWindow
{
    private readonly AppController controller;
    private readonly Button start;
    internal MiniPanelWindow(AppController c,Window anchor)
    {
        controller=c;
        Width=360;Height=440;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;Topmost=true;Title="SonaBar Mini";
        var closing=false;void Dismiss(){if(!closing){closing=true;Close();}}Closing+=(_,_)=>closing=true;
        var close=Ui.Button("Close",Dismiss);AutomationProperties.SetName(close,"Close SonaBar Mini panel");
        var header=new DockPanel{LastChildFill=true};DockPanel.SetDock(close,Dock.Right);header.Children.Add(close);header.Children.Add(Ui.Text("SonaBar Mini",18));
        start=Ui.Button("Start dictation",()=>{if(c.Machine.State==OperationState.Recording)c.ToggleDictation();else if(!c.Busy&&!c.Paused){c.ToggleDictation();Dismiss();}});start.ToolTip="Toggle dictation · "+c.Settings.PlainHotkey;
        UpdateDictationButton();c.PropertyChanged+=ControllerChanged;
        Content=new Border{Padding=new Thickness(20),CornerRadius=new CornerRadius(14),Child=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=Ui.Stack(header,CalendarView.Upcoming(c,()=>{Dismiss();c.OpenWorkspace("Meetings");},()=>{Dismiss();c.OpenWorkspace("Connectors");},2),start,Ui.Button("Mini settings",()=>{Dismiss();c.OpenWorkspace("Mini");}))}};
        ((FrameworkElement)Content).Name="MiniPanelContent";
        SourceInitialized+=(_,_)=>{WindowIntegration.RemoveOverlayFrame(new WindowInteropHelper(this).Handle);};
        Closed+=(_,_)=>c.PropertyChanged-=ControllerChanged;
        Loaded+=(_,_)=>{WindowIntegration.PositionMiniPanel(new WindowInteropHelper(this).Handle,new WindowInteropHelper(anchor).Handle,Width,Height);var dpi=VisualTreeHelper.GetDpi(this);WindowIntegration.ApplyRoundedRegion(new WindowInteropHelper(this).Handle,(int)(Width*dpi.DpiScaleX),(int)(Height*dpi.DpiScaleY),(int)(14*dpi.DpiScaleX));close.Focus();};
        KeyDown+=(_,args)=>{if(args.Key==System.Windows.Input.Key.Escape)Dismiss();};
        Deactivated+=(_,_)=>Dismiss();
    }
    private void ControllerChanged(object? sender,System.ComponentModel.PropertyChangedEventArgs e)
    {
        if(e.PropertyName is nameof(AppController.Busy) or nameof(AppController.Status))Dispatcher.BeginInvoke(UpdateDictationButton);
    }
    private void UpdateDictationButton()
    {
        var recording=controller.Machine.State==OperationState.Recording;
        start.Content=recording?"Stop & insert":"Start dictation";
        start.IsEnabled=recording||(!controller.Busy&&!controller.Paused);
        System.Windows.Automation.AutomationProperties.SetName(start,start.Content.ToString());
    }
}
