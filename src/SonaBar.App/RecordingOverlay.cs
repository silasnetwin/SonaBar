using System.Diagnostics;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using SonaBar.WindowsIntegration;
namespace SonaBar.App;

public sealed class RecordingOverlay : ThemedWindow
{
    private readonly AppController controller;
    private readonly TextBlock caption=new(){FontSize=14,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.NoWrap};
    private readonly TextBlock detail=new(){FontSize=11,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.NoWrap};
    private readonly Border recordCircle=new(){Width=44,Height=44,CornerRadius=new CornerRadius(22)};
    private readonly Waveform waveform=new(){Width=100,Height=28};
    private readonly Border pill;
    private readonly Grid compact = new();
    private readonly Grid noticeRow;
    private readonly TranslateTransform slide=new(0,8);
    private readonly Stopwatch clock=new();
    private readonly DispatcherTimer timer;
    private readonly DispatcherTimer dismiss;
    private readonly Button actions;
    private readonly Button finish;
    private bool notice;
    private MiniToolbar? miniToolbar;
    private readonly DispatcherTimer hoverDismiss=new(){Interval=TimeSpan.FromMilliseconds(300)};
    private readonly DispatcherTimer idleDismiss=new(){Interval=TimeSpan.FromSeconds(8)};
    private string? errorDetails;
    private OperationState state;
    public RecordingOverlay(AppController controller)
    {
        hoverDismiss.Tick+=(_,_)=>{hoverDismiss.Stop();if(!IsMouseOver&&miniToolbar?.IsMouseOver!=true)miniToolbar?.Hide();};
        idleDismiss.Tick+=(_,_)=>{idleDismiss.Stop();if(!IsMouseOver&&miniToolbar?.IsMouseOver!=true&&!controller.Busy){miniToolbar?.Hide();Hide();}};
        MouseEnter+=(_,_)=>{idleDismiss.Stop();if(state==OperationState.Idle&&!notice&&!controller.Busy)ShowHoverControls();};
        MouseLeave+=(_,_)=>{hoverDismiss.Start();ArmIdleHide();};
        this.controller=controller;Width=76;Height=29;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=false;Topmost=true;ShowActivated=false;ShowInTaskbar=false;
        SetResourceReference(BackgroundProperty,"OverlaySurface");
        caption.SetResourceReference(TextBlock.ForegroundProperty,"OverlayInk");
        detail.SetResourceReference(TextBlock.ForegroundProperty,"TextSecondary");
        recordCircle.SetResourceReference(Border.BackgroundProperty,"Accent");
        recordCircle.HorizontalAlignment=HorizontalAlignment.Center;
        recordCircle.VerticalAlignment=VerticalAlignment.Center;
        recordCircle.Child=Ui.EarIcon(20);
        waveform.HorizontalAlignment=HorizontalAlignment.Center;
        waveform.VerticalAlignment=VerticalAlignment.Center;
        waveform.Visibility=Visibility.Collapsed;
        var row=new Grid{VerticalAlignment=VerticalAlignment.Center};noticeRow=row;
        row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(54)});
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(108)});
        row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(60)});
        row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(32)});
        row.Children.Add(recordCircle);
        var textStack=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0)};
        textStack.Children.Add(caption);textStack.Children.Add(detail);Grid.SetColumn(textStack,1);row.Children.Add(textStack);
        waveform.Width=48;waveform.Height=22;compact.Children.Add(waveform);
        finish=Ui.Button("Stop",controller.ToggleDictation,true);finish.Style=(Style)FindResource("BlueButton");finish.ToolTip="Finish dictation";finish.MinWidth=54;finish.Width=54;finish.MinHeight=30;finish.Height=30;finish.Padding=new Thickness(0);finish.Margin=new Thickness(0);finish.FontSize=12;finish.HorizontalAlignment=HorizontalAlignment.Center;finish.Visibility=Visibility.Collapsed;Grid.SetColumn(finish,3);row.Children.Add(finish);
        actions=Ui.Button("×",()=>{if(controller.Busy)controller.Cancel();else OpenActions();});actions.Style=(Style)FindResource("IconButton");actions.ToolTip="Cancel while recording · text actions when done";actions.Width=28;actions.Height=28;actions.Padding=new Thickness(0);actions.Margin=new Thickness(0);actions.HorizontalAlignment=HorizontalAlignment.Center;actions.SetResourceReference(ForegroundProperty,"TextSecondary");Grid.SetColumn(actions,4);row.Children.Add(actions);
        pill=new Border{CornerRadius=new CornerRadius(24),Padding=new Thickness(10),Child=row,BorderThickness=new Thickness(1),RenderTransform=slide,Opacity=0};
        pill.SetResourceReference(Border.BackgroundProperty,"OverlaySurface");
        pill.SetResourceReference(Border.BorderBrushProperty,"Border");
        Content=pill;
        UseCompact();
        SourceInitialized+=(_,_)=>{var handle=new WindowInteropHelper(this).Handle;WindowIntegration.MakeNonActivating(handle);WindowIntegration.RemoveOverlayFrame(handle);ApplyShape();};
        SizeChanged+=(_,_)=>ApplyShape();
        DpiChanged+=(_,_)=>ApplyShape();
        MouseLeftButtonDown+=(_,e)=>{if(e.OriginalSource==pill||e.OriginalSource==caption||e.OriginalSource==detail){DragMove();var position=WindowIntegration.WindowPosition(new WindowInteropHelper(this).Handle);controller.Settings.OverlayPixelLeft=position.Left;controller.Settings.OverlayPixelTop=position.Top;controller.SettingsStore.Save(controller.Settings);}};
        timer=new DispatcherTimer(TimeSpan.FromMilliseconds(100),DispatcherPriority.Render,(_,_)=>{if(state==OperationState.Recording)detail.Text=$"{clock.Elapsed:mm\\:ss}  ·  On this PC";},Dispatcher);timer.Stop();
        dismiss=new DispatcherTimer{Interval=TimeSpan.FromSeconds(7)};dismiss.Tick+=(_,_)=>{dismiss.Stop();notice=false;if(!controller.Busy)Hide();};
        Closed+=(_,_)=>{timer.Stop();dismiss.Stop();hoverDismiss.Stop();idleDismiss.Stop();miniToolbar?.Close();waveform.Stop();};
    }
    /// <summary>Cuts the window into a rounded shape so the corners belong to the desktop.</summary>
    private void ApplyShape()
    {
        var handle=new WindowInteropHelper(this).Handle;
        if(handle==nint.Zero)return;
        var dpi=VisualTreeHelper.GetDpi(this);
        var width=(int)Math.Round(ActualWidth*dpi.DpiScaleX);
        var height=(int)Math.Round(ActualHeight*dpi.DpiScaleY);
        var radius=(int)Math.Round(ActualHeight/2*dpi.DpiScaleX);
        WindowIntegration.ApplyRoundedRegion(handle,width,height,radius);
    }
    internal void ShowHoverControls()
    {
        if(controller.Busy||notice||state!=OperationState.Idle)return;
        miniToolbar??=new MiniToolbar(controller,this){Entered=()=>{hoverDismiss.Stop();idleDismiss.Stop();},PointerLeft=()=>{hoverDismiss.Start();ArmIdleHide();}};
        miniToolbar.Reveal();
    }
    public void ShowMini()
    {
        if(controller.Busy)return;
        dismiss.Stop();notice=false;state=OperationState.Idle;UseCompact();waveform.Stop();Reveal();ArmIdleHide();
    }
    private void ArmIdleHide(){if(controller.Settings.AutoHideMini&&!controller.Busy){idleDismiss.Stop();idleDismiss.Start();}}
    public void RefreshIdle(){if(controller.Busy)return;if(controller.Settings.ShowMiniWhenIdle)ShowMini();else Dismiss();}
    internal bool IsWaveformAnimating=>waveform.IsAnimating;
    public void AddLevel(float value){if(state==OperationState.Recording)waveform.Add(value);}
    public void ShowPreparing(){idleDismiss.Stop();miniToolbar?.Hide();dismiss.Stop();notice=false;UseCompact();waveform.Stop();Reveal();finish.Visibility=Visibility.Collapsed;waveform.Visibility=Visibility.Visible;actions.Content="×";SetCircle("Accent",Ui.EarIcon(20));caption.Text="Getting ready…";detail.Text="On this PC";}
    public void Dismiss(){idleDismiss.Stop();hoverDismiss.Stop();miniToolbar?.Hide();dismiss.Stop();notice=false;waveform.Stop();pill.BeginAnimation(OpacityProperty,null);Hide();}
    private void Reveal()
    {
        if(IsVisible)return;
        Show();WindowIntegration.PositionOverlay(new WindowInteropHelper(this).Handle,Width,Height,controller.Settings.OverlayPixelLeft,controller.Settings.OverlayPixelTop);
        pill.Opacity=0;slide.Y=0;
        pill.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(160)));
        slide.BeginAnimation(TranslateTransform.YProperty,null);
    }
    public void SetState(OperationState value)
    {
        state=value;
        if(value==OperationState.Idle){timer.Stop();waveform.Stop();miniToolbar?.Hide();if(!notice){if(controller.Settings.ShowMiniWhenIdle)ShowMini();else Hide();}return;}
        idleDismiss.Stop();miniToolbar?.Hide();
        dismiss.Stop();notice=false;UseCompact();Reveal();actions.Content="×";finish.Visibility=value==OperationState.Recording?Visibility.Visible:Visibility.Collapsed;
        waveform.Visibility=value is OperationState.Recording or OperationState.Transcribing or OperationState.Enhancing or OperationState.Inserting?Visibility.Visible:Visibility.Collapsed;
        if(value==OperationState.Recording)
        {
            clock.Restart();waveform.BeginListening();SetCircle("Accent",Ui.EarIcon(20));caption.Text="Listening";detail.Text="00:00  ·  On this PC";
        }
        else if(value is OperationState.Transcribing or OperationState.Enhancing or OperationState.Inserting)
        {
            timer.Stop();waveform.BeginProcessing();SetCircle("Accent",Ui.EarIcon(20));
            caption.Text=value switch{OperationState.Enhancing=>"Polishing…",OperationState.Inserting=>"Inserting…",_=>"Transcribing…"};detail.Text="Working locally";
        }
        else
        {
            timer.Stop();waveform.Stop();SetCircle("Accent",Ui.EarIcon(20));
            caption.Text=value==OperationState.Cancelled?"Cancelled":"Please try again";detail.Text="On this PC";
        }
    }
    public void ShowNotice(string text,bool error)
    {
        if(!error){ShowSuccess();return;}
        errorDetails=text;
        System.Windows.Automation.AutomationProperties.SetName(this,text);
        notice=true;Width=430;Height=76;pill.Child=noticeRow;pill.Padding=new Thickness(10);SetResourceReference(BackgroundProperty,"OverlaySurface");pill.SetResourceReference(Border.BackgroundProperty,"OverlaySurface");pill.SetResourceReference(Border.BorderBrushProperty,"Border");pill.BorderThickness=new Thickness(1);Reveal();WindowIntegration.PositionOverlay(new WindowInteropHelper(this).Handle,Width,Height,controller.Settings.OverlayPixelLeft,controller.Settings.OverlayPixelTop);timer.Stop();waveform.Stop();waveform.Visibility=Visibility.Collapsed;finish.Visibility=Visibility.Collapsed;caption.Text=text;caption.ToolTip=text;detail.Text="Needs attention";
        SetCircle("OverlayError",new TextBlock{Text="!",FontSize=22,FontWeight=FontWeights.Bold,Foreground=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center});
        actions.Content="···";
        dismiss.Stop();dismiss.Interval=TimeSpan.FromSeconds(10);dismiss.Start();
    }
    private void ShowSuccess()
    {
        Dismiss();errorDetails=null;
        if(!controller.Settings.ShowSuccessConfirmation)return;
        UseCompact();notice=true;
        System.Windows.Automation.AutomationProperties.SetName(this,"SonaBar confirmation");
        Reveal();
        pill.BeginAnimation(OpacityProperty,new DoubleAnimation(.45,1,TimeSpan.FromMilliseconds(120)){AutoReverse=true});
        dismiss.Interval=TimeSpan.FromMilliseconds(360);dismiss.Start();
    }
    private void UseCompact()
    {
        pill.BeginAnimation(OpacityProperty,null);pill.Opacity=1;
        Width=76;Height=29;pill.Child=compact;pill.Padding=new Thickness(0);
        Background=Brushes.Black;pill.Background=Brushes.Black;pill.BorderBrush=Brushes.Transparent;pill.BorderThickness=new Thickness(0);
        waveform.Visibility=Visibility.Visible;
        if(IsVisible)WindowIntegration.PositionOverlay(new WindowInteropHelper(this).Handle,Width,Height,controller.Settings.OverlayPixelLeft,controller.Settings.OverlayPixelTop);
    }
    private void SetCircle(string resource,UIElement content)
    {
        recordCircle.SetResourceReference(Border.BackgroundProperty,resource);
        recordCircle.Child=content;
    }
    private void OpenActions()
    {
        dismiss.Stop();
        if(errorDetails is string message)
        {
            var details=new ContextMenu();
            var full=new MenuItem{Header=new TextBlock{Text=message,TextWrapping=TextWrapping.Wrap,MaxWidth=480},StaysOpenOnClick=true};
            System.Windows.Automation.AutomationProperties.SetName(full,message);
            details.Items.Add(full);
            var copy=new MenuItem{Header="Copy error details"};copy.Click+=(_,_)=>controller.Clipboard.SetText(message);details.Items.Add(copy);
            actions.ContextMenu=details;details.PlacementTarget=actions;details.IsOpen=true;return;
        }
        var menu=QuickActions.Create(controller);menu.Closed+=(_,_)=>dismiss.Start();actions.ContextMenu=menu;menu.PlacementTarget=actions;menu.IsOpen=true;
    }
}
public sealed class Waveform : FrameworkElement
{
    private readonly SolidColorBrush processingBrush = new(Colors.White);
    private const int BarCount=10;
    private static readonly double[] ProcessingHeights=[4,7,10,4,7,10,4,7,10,4];
    private static readonly double[] ListeningHeights=[4,7,10,14,18,11,16,8,5,3];
    private const float NoiseFloor=.012f;
    private const float FullScale=.65f;
    private readonly float[] values=new float[BarCount];
    private readonly float[] history=new float[BarCount];
    private float target;
    private readonly EventHandler rendering;
    private bool active;
    private bool processing;
    private long lastFrame;
    private double processingPhase;
    private double processingMix;
    public Waveform(){Width=94;Height=30;rendering=(_,_)=>Tick();Unloaded+=(_,_)=>Stop();}
    internal bool IsAnimating=>active;
    public void BeginListening()
    {
        processing=false;processingMix=0;target=0;Array.Fill(values,0);Array.Fill(history,0);lastFrame=Stopwatch.GetTimestamp();SetActive(true);InvalidateVisual();
    }
    public void BeginProcessing(){if(processing)return;processing=true;processingMix=0;target=0;processingPhase=0;lastFrame=Stopwatch.GetTimestamp();SetActive(true);}
    public void Stop(){processing=false;target=0;Array.Fill(values,0);Array.Fill(history,0);SetActive(false);InvalidateVisual();}
    private void SetActive(bool value)
    {
        if(active==value)return; active=value;
        if(value)CompositionTarget.Rendering+=rendering;else CompositionTarget.Rendering-=rendering;
    }
    public void Add(float sample)
    {
        if(processing)return;
        var mapped=MapAudio(sample);
        target=mapped;
        Array.Copy(history,1,history,0,BarCount-1);
        history[^1]=mapped;
    }
    private static float MapAudio(float sample)
    {
        var normalized=Math.Clamp((sample-NoiseFloor)/(FullScale-NoiseFloor),0f,1f);
        // RMS is already stable; this gentle power curve makes ordinary speech visible while
        // reserving the final headroom for genuinely loud speech.
        return MathF.Pow(normalized,.68f);
    }
    private void Tick()
    {
        var now=Stopwatch.GetTimestamp();if(lastFrame!=0&&(now-lastFrame)/(double)Stopwatch.Frequency<1d/30d)return;var elapsed=lastFrame==0?1d/60d:Math.Clamp((now-lastFrame)/(double)Stopwatch.Frequency,1d/240d,.05d);lastFrame=now;
        processingPhase+=elapsed;
        if(processing)processingMix=Math.Min(1,processingMix+elapsed/.18);
        for(var i=0;i<BarCount;i++)
        {
            var position=(i-(BarCount-1)/2f)/((BarCount-1)/2f);
            var envelope=.64f+.36f*(1f-position*position);
            // A small, deterministic trace of recent genuine samples restores the organic
            // contour of the original waveform without allowing idle bars to animate on their own.
            var texture=.88f+.12f*history[i];
            var desired=processing
                ? .12f*envelope*(.82f+.18f*(float)Math.Sin(processingPhase*5+i*.55))
                : target*envelope*texture;
            var timeConstant=desired>values[i]?.042f:.085f;
            var rate=1f-(float)Math.Exp(-elapsed/timeConstant);
            values[i]+=(desired-values[i])*rate;
        }
        InvalidateVisual();
    }
    protected override void OnRender(DrawingContext context)
    {
        var accent=(TryFindResource("OverlayAccent") as SolidColorBrush)?.Color ?? Colors.Cyan;
        processingBrush.Color=Color.FromRgb(
            (byte)Math.Round(accent.R+(180-accent.R)*processingMix),
            (byte)Math.Round(accent.G+(205-accent.G)*processingMix),
            (byte)Math.Round(accent.B+(211-accent.B)*processingMix));
        var brush=processing?processingBrush:(TryFindResource("OverlayAccent") as System.Windows.Media.Brush ?? Brushes.Cyan);
        const double minimumHeight=2,barWidth=2;
        var width=RenderSize.Width>0?RenderSize.Width:Width;
        var heightLimit=RenderSize.Height>0?RenderSize.Height:Height;
        var scale=Math.Min(width/48,heightLimit/22);
        for(var i=0;i<BarCount;i++)
        {
            var microphoneHeight=minimumHeight+values[i]*(ListeningHeights[i]-minimumHeight);
            var processingHeight=ProcessingHeights[i]*(.94+.06*Math.Sin(processingPhase*5+i*.55));
            var height=processing ? microphoneHeight*(1-processingMix)+processingHeight*processingMix : microphoneHeight;
            context.DrawRoundedRectangle(brush,null,new Rect((2+i*4.5)*scale,(heightLimit-height*scale)/2,barWidth*scale,height*scale),scale,scale);
        }
    }
}
