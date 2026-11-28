using ToolTip = System.Windows.Controls.ToolTip;
using System.Windows.Automation;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using SonaBar.WindowsIntegration;

namespace SonaBar.App;

/// <summary>Hover-only controls. Never activates or captures audio until the person clicks Start.</summary>
internal sealed class MiniToolbar:Window
{
    private readonly AppController c;
    private readonly Window anchor;
    internal Action? Entered,PointerLeft;
    private Button? startButton;
    private MiniPanelWindow? panel;
    internal MiniToolbar(AppController controller,Window anchor)
    {
        c=controller;this.anchor=anchor;Width=212;Height=40;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        ShowInTaskbar=false;ShowActivated=false;Topmost=true;Background=Brushes.Black;
        AutomationProperties.SetName(this,"SonaBar Mini controls");
        var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        Button Add(string name,string geometry,Action action,string tooltip)
        {
            var button=new Button{Content=Ui.Icon(geometry,16),Width=44,Height=28,Padding=new Thickness(10,6,10,6),Margin=new Thickness(2,0,2,0),Background=Brushes.Black,Foreground=Brushes.White,BorderThickness=new Thickness(0),ToolTip=new ToolTip{Content=tooltip,Background=Brushes.Black,Foreground=Brushes.White,BorderBrush=new SolidColorBrush(Color.FromRgb(45,45,45))}};
            AutomationProperties.SetName(button,name);button.Click+=(_,_)=>{Hide();action();};row.Children.Add(button);return button;
        }
        Add("Microphone settings","M9,3Q12,0 15,3V12Q12,16 9,12ZM6,10V12Q6,20 12,20Q18,20 18,12V10M12,20V24",()=>c.OpenWorkspace("Audio"),"Microphone · "+(c.Settings.MicrophoneId is null?"Windows default":"Selected input"));
        startButton=Add("Start dictation","M6,3L21,12L6,21Z",c.ToggleDictation,"Start dictation · "+c.Settings.PlainHotkey);
        Add("Open Notetaker","M4,3H20V21H4ZM8,8H16M8,12H16M8,16H13",()=>c.OpenWorkspace("Meetings"),"Open Notetaker · recording starts only when requested");
        Add("SonaBar Mini panel","M4,6H20M4,12H20M4,18H20",ShowPanel,"Upcoming meetings and quick actions");
        Content=row;Closed+=(_,_)=>panel?.Close();
        SourceInitialized+=(_,_)=>{var handle=new WindowInteropHelper(this).Handle;WindowIntegration.MakeNonActivating(handle);WindowIntegration.RemoveOverlayFrame(handle);var dpi=VisualTreeHelper.GetDpi(this);WindowIntegration.ApplyRoundedRegion(handle,(int)(Width*dpi.DpiScaleX),(int)(Height*dpi.DpiScaleY),(int)(Height*dpi.DpiScaleX/2));};
        SizeChanged+=(_,_)=>Shape();DpiChanged+=(_,_)=>Shape();
        MouseEnter+=(_,_)=>Entered?.Invoke();MouseLeave+=(_,_)=>PointerLeft?.Invoke();
    }
    private void Shape()
    {
        var handle=new WindowInteropHelper(this).Handle;if(handle==0)return;var dpi=VisualTreeHelper.GetDpi(this);WindowIntegration.ApplyRoundedRegion(handle,(int)(Width*dpi.DpiScaleX),(int)(Height*dpi.DpiScaleY),(int)(Height*dpi.DpiScaleX/2));
    }
    private void ShowPanel()
    {
        c.RememberForegroundWindow();
        if(panel is {IsVisible:true}){panel.Activate();return;}
        panel=new MiniPanelWindow(c,anchor);panel.Closed+=(_,_)=>panel=null;panel.Show();
    }
    internal void Reveal()
    {
        if(startButton is not null){((ToolTip)startButton.ToolTip).Content="Start dictation · "+c.Settings.PlainHotkey;startButton.IsEnabled=!c.Paused&&!c.Busy;}
        c.RememberForegroundWindow();if(IsVisible)return;Show();
        WindowIntegration.PositionMiniPanel(new WindowInteropHelper(this).Handle,new WindowInteropHelper(anchor).Handle,Width,Height);
        BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(140)));
    }
}
