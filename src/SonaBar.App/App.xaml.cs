using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using System.Diagnostics;
using System.Threading;
using SonaBar.Audio;
using SonaBar.Enhancement;
using SonaBar.Models;
using SonaBar.Storage;
using SonaBar.Transcription;
using SonaBar.Updater;
using SonaBar.WindowsIntegration;

namespace SonaBar.App;

public partial class App : Application
{
    private Mutex? mutex;
    private EventWaitHandle? activation;
    private RegisteredWaitHandle? activationWait;
#if SONABAR_DEVELOPMENT
    private EventWaitHandle? speechCheckEvent;
    private RegisteredWaitHandle? speechCheckWait;
#endif
    private ServiceProvider? services;
    private System.Windows.Forms.NotifyIcon? tray;
    private MainWindow? window;
    private AppController? controller;
    private bool quitting;
    private bool smoke;
    private DesktopTrayMenu? desktopTray;
    private System.Windows.Forms.ContextMenuStrip? trayBridge;
    private string? downloadedUpdate;
    private System.Windows.Threading.DispatcherTimer? foregroundTracker;
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var startupClock = System.Diagnostics.Stopwatch.StartNew();
        void Mark(string stage) => SafeLog.WriteDiagnostic("Startup", ("stage", stage), ("elapsed_ms", $"{startupClock.Elapsed.TotalMilliseconds:F0}"));
        Mark("process");
#if SONABAR_DEVELOPMENT
        if(!e.Args.Contains("--smoke-test"))Environment.SetEnvironmentVariable("SONABAR_DATA_ROOT",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SilasNet","SonaBar2Development"));
#endif
        smoke=e.Args.Contains("--smoke-test");
        var development=Brand.DataRoot.EndsWith("SonaBar2Development",StringComparison.OrdinalIgnoreCase);
        var instance=smoke?"Local\\SilasNet.SonaBar.Smoke."+Environment.ProcessId:development?"Local\\SilasNet.SonaBar2Development":"Local\\SilasNet.SonaBar";
        if(smoke&&Environment.GetEnvironmentVariable("SONABAR_DATA_ROOT") is null)Environment.SetEnvironmentVariable("SONABAR_DATA_ROOT",Path.Combine(Path.GetTempPath(),"SonaBar-smoke-"+Environment.ProcessId));
        mutex = new Mutex(true, instance, out var first);
        activation = new EventWaitHandle(false, EventResetMode.AutoReset, instance+".Activate");
        if (!first)
        {
#if SONABAR_DEVELOPMENT
            if(e.Args.Contains("--arm-speech-check"))
            {
                if(!EventWaitHandle.TryOpenExisting(instance+".SpeechCheck",out var signal)){Environment.ExitCode=2;Shutdown();return;}
                using(signal)signal.Set();Shutdown();return;
            }
#endif
            var currentPath=Environment.ProcessPath ?? AppContext.BaseDirectory;
            var existingPath=ExistingSonaBarPath(currentPath);
            SafeLog.WriteDiagnostic("SecondInstance",("requested_executable",currentPath),("existing_executable",existingPath ?? "unknown"));
            activation.Set();
            // Starting the installed app again is a normal way to bring the compact
            // window back. Only warn when a second, different build is already running.
            if(!smoke&&ShouldWarnAboutOtherInstance(existingPath,currentPath))
                MessageBox.Show("SonaBar is already running from:\n"+existingPath+"\n\nQuit the existing instance before starting a different build.","SonaBar",MessageBoxButton.OK,MessageBoxImage.Information);
            Shutdown();
            return;
        }
        DispatcherUnhandledException += (_, args) => { SafeLog.Write("UI", args.Exception); controller?.Cancel(); if(!smoke)MessageBox.Show("SonaBar could not complete the operation. " + args.Exception.Message, "SonaBar", MessageBoxButton.OK, MessageBoxImage.Warning); else {Console.Error.WriteLine(args.Exception.GetType().Name+"\n"+args.Exception.StackTrace);Environment.ExitCode=1;Quit();} args.Handled = true; };
        TaskScheduler.UnobservedTaskException += (_, args) => { SafeLog.Write("Background", args.Exception); args.SetObserved(); };
        AppDomain.CurrentDomain.UnhandledException += (_, args) => { if (args.ExceptionObject is Exception error) SafeLog.Write("Fatal", error); };
        Brand.EnsureDataRoot();
        var temp = Path.Combine(Brand.DataRoot, "Temp"); Directory.CreateDirectory(temp);
        foreach (var file in Directory.GetFiles(temp)) { try { File.Delete(file); } catch (IOException) { } }
        Mark("data_ready");
        var registry = new ServiceCollection();
        registry.AddSingleton(new SettingsStore()); registry.AddSingleton(p => p.GetRequiredService<SettingsStore>().Load());
        registry.AddSingleton(new HistoryRepository()); registry.AddSingleton(new ModelManager());
        registry.AddSingleton<AudioCaptureService>(); registry.AddSingleton<AudioDucker>(); registry.AddSingleton<ClipboardService>(); registry.AddSingleton<TextInsertionService>(); registry.AddSingleton<GlobalHotkeyService>();
        registry.AddSingleton<WhisperEngine>(); registry.AddSingleton<ParakeetEngine>(); registry.AddSingleton<QwenEngine>(); registry.AddSingleton<ITranscriptionEngine, TranscriptionEngineRouter>(); registry.AddSingleton<IEnhancementEngine, LocalEnhancementEngine>(); registry.AddSingleton<AppController>();
        services = registry.BuildServiceProvider(); controller = services.GetRequiredService<AppController>();
#if SONABAR_DEVELOPMENT
        if(!smoke)
        {
            speechCheckEvent=new EventWaitHandle(false,EventResetMode.AutoReset,instance+".SpeechCheck");
            speechCheckWait=ThreadPool.RegisterWaitForSingleObject(speechCheckEvent,(_,_)=>Dispatcher.BeginInvoke(()=>controller.ArmDevelopmentSpeechCheck()),null,Timeout.Infinite,false);
        }
#endif
        // Fields inside SonaBar are inspected on the interface thread; other applications are
        // inspected on the automation thread so a busy target can never freeze the window.
        TextInsertionService.InterfaceThread = work => Dispatcher.Invoke(work);
        // Remember the last external foreground window while SonaBar is in the tray or
        // visible. The Start button in SonaBar then returns to that window before capture.
        foregroundTracker = new System.Windows.Threading.DispatcherTimer(TimeSpan.FromMilliseconds(500),System.Windows.Threading.DispatcherPriority.Background,(_,_)=>controller?.RememberForegroundWindow(),Dispatcher);
        foregroundTracker.Start();
        SafeLog.WriteDiagnostic("Startup",
            ("version",Brand.Version),
            ("executable",Environment.ProcessPath ?? "unknown"),
            ("base_directory",AppContext.BaseDirectory),
            ("pid",Environment.ProcessId),
            ("build_id",typeof(App).Assembly.ManifestModule.ModuleVersionId.ToString("N")),
            ("timing_diagnostics",controller.Settings.DebugLogging));
        Theme.Apply(controller.Settings.Theme);
        try { services.GetRequiredService<AudioDucker>().Recover(); } catch (Exception error) { SafeLog.Write("VolumeRecovery", error); }
        Mark("services_ready");
        window = new MainWindow(controller);
        if(development)window.Title="SonaBar 2.0 Development";
        if(smoke)window.Title="SonaBar · DEVELOPMENT PREVIEW — isolated data";
        window.OnboardingCompleted += ShowWindow;
        MainWindow = window;
        var overlay = new RecordingOverlay(controller); controller.AttachOverlay(overlay);
        tray = new System.Windows.Forms.NotifyIcon { Icon = new System.Drawing.Icon(Path.Combine(AppContext.BaseDirectory, "SonaBar.ico")), Text = "SonaBar · Speech to Text", Visible = !smoke };
        controller.WorkspaceRequested+=ShowWorkspace;
        desktopTray=new DesktopTrayMenu(controller,ShowWindow,Quit,()=>_ = CheckForUpdatesAsync());
        // NotifyIcon retains Explorer's mouse/keyboard context-menu dispatch. Cancel the
        // WinForms presentation before drawing, then show the themed native WPF menu.
        trayBridge=new System.Windows.Forms.ContextMenuStrip();
        trayBridge.Opening+=(_,args)=>{args.Cancel=true;Dispatcher.BeginInvoke(desktopTray.Open);};
        tray.ContextMenuStrip=trayBridge;
        tray.MouseClick+=(_,args)=>{if(args.Button==System.Windows.Forms.MouseButtons.Left)Dispatcher.Invoke(ShowWindow);};
        if(!smoke)overlay.RefreshIdle();
        controller.PropertyChanged += (_, args) => { if (args.PropertyName == nameof(AppController.Status)) { tray.Text = TrayText.ForStatus(controller.Status); } };
        activationWait = ThreadPool.RegisterWaitForSingleObject(activation, (_, _) => Dispatcher.BeginInvoke(ShowWindow), null, Timeout.Infinite, false);
        if(!smoke)controller.Initialize();
        if(!smoke&&controller.Settings.AutomaticUpdates)_=CheckForUpdatesAsync();
        SystemEvents.UserPreferenceChanged += PreferenceChanged;
        if (!smoke && !controller.Settings.Onboarded)
        {
            window.Show();
            window.Navigate("Welcome");
            window.Activate();
        }
        else if (!smoke && !e.Args.Contains("--tray")) ShowWindow();
        Mark("window_shown");
        // The models and the speech engine are prepared after the window exists. Nothing is
        // downloaded here, so the first start stays fast and a missing model is reported as
        // a state the user can act on.
        if(!smoke){window.RefreshMcpHost();await controller.InitializeAsync();}
        Mark("ready");
        if(!smoke&&e.Args.Contains("--show-mini"))controller.ShowMini();
        if(development && e.Args.Contains("--development-capture"))
        {
            var shots=Path.Combine(Brand.DataRoot,"Previews");Directory.CreateDirectory(shots);
            foreach(var theme in new[]{"Light","Dark"})
            {
                Theme.Apply(theme);
                foreach(var destination in new[]{"Overview","Mini","Statistics","Custom Words","Snippets","Writing","General","Dictation","Models","Languages","Shortcuts","Applications","Advanced","Debug","About","Help","Audio","Files","Meetings","Privacy"})
                {
                    window.Navigate(destination);await Task.Delay(200);window.UpdateLayout();
                    WindowCapture.Save(window,Path.Combine(shots,theme+"-"+destination+".png"));
                }
            }
            Theme.Apply(controller.Settings.Theme);window.Navigate("Overview");
        }
        if (e.Args.Contains("--smoke-test"))
        {
            if(e.Args.Contains("--milestone-d")){await NotetakerQa.RunAsync(window,controller,Brand.DataRoot,e.Args.Contains("--notetaker-mic"),e.Args.Contains("--verify-summary"));Quit();return;}
            if(e.Args.Contains("--milestone-c")){await CodingQa.RunAsync(window,controller,Brand.DataRoot);await InsightsQa.RunAsync(window,controller,Brand.DataRoot);Quit();return;}
            if(e.Args.Contains("--milestone-b")){await InsightsQa.RunAsync(window,controller,Brand.DataRoot,!e.Args.Contains("--milestone-b-empty"));Quit();return;}
            if(e.Args.Contains("--smoke-home-data"))
            {
                window.Title="SonaBar · DEVELOPMENT PREVIEW — scripted dictations";controller.Settings.StoreHistory=true;
                foreach(var (text,day) in new[]{("Bitte öffne das neue Dokument.",0),("We are testing local dictation in SonaBar.",0),("Morgen besprechen wir die nächsten Schritte.",1)})
                    controller.History.AddDeliveredDictation(new(0,new DateTimeOffset(DateTime.Today.AddDays(-day).AddHours(12)),text,"",4,"de","Notepad.exe","controlled-test"){DeliveryId=Guid.NewGuid().ToString(),ElapsedSeconds=4.4,ProcessingSeconds=.4},DeliveryOutcome.Confirmed,true);
            }
            if(e.Args.Contains("--smoke-insights-data"))
            {
                window.Title="SonaBar · DEVELOPMENT PREVIEW — scripted statistics";
                for(var i=0;i<30;i++)
                {
                    var text="one two three four five six seven eight nine ten eleven twelve";
                    var entry=new HistoryEntry(0,new DateTimeOffset(DateTime.Today.AddDays(-i).AddHours(12)),text,i%3==0?text.ToUpperInvariant():text,6,"de",new[]{"chrome.exe","Code.exe","DiscordCanary.exe"}[i%3],"controlled-test"){ElapsedSeconds=7.2,ProcessingSeconds=1.2,DeliveryId="insights-preview-"+i};
                    controller.History.AddDeliveredDictation(entry,DeliveryOutcome.Confirmed,false);
                }
                controller.Settings.ApplicationCategories["Code.exe"]="Documents";controller.Settings.ApplicationCategories["DiscordCanary.exe"]="Personal messages";
            }
            if(e.Args.Contains("--desktop-only"))
            {
                await DesktopQa.RunAsync(window,controller,overlay,desktopTray!,Brand.DataRoot,e.Args.Contains("--smoke-microphone"));
                await controller.SmokeTestAsync(tray is not null,true,["Overview","Mini","Advanced"],[]);Quit();return;
            }
            var content=(FrameworkElement)window.Content;content.Measure(new System.Windows.Size(430,660));content.Arrange(new Rect(0,0,430,660));content.UpdateLayout();
            // Every page is built and laid out, so a broken page is found by the smoke test
            // instead of when a user opens it for the first time.
            var rendered=new List<string>();var failed=new List<string>();
            foreach(var page in new[]{"Overview","General","Mini","Dictation","Writing","Models","Languages","Audio","Shortcuts","Custom Words","Snippets","Applications","History","Statistics","Privacy","Advanced","Debug","About","Help","Files","Meetings"})
            {
                try{window.Navigate(page);content.UpdateLayout();rendered.Add(page);}
                catch(Exception error){failed.Add(page+":"+error.GetType().Name);}
            }
            window.Navigate("Overview");content.UpdateLayout();
            void SaveElement(FrameworkElement element,string fileName,int width,int height)
            {
                element.Measure(new System.Windows.Size(width,height));element.Arrange(new Rect(0,0,width,height));element.UpdateLayout();
                var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(width,height,96,96,System.Windows.Media.PixelFormats.Pbgra32);
                bitmap.Render(element);
                var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                using var stream=File.Create(Path.Combine(Brand.DataRoot,fileName));encoder.Save(stream);
            }
            // The compact shell is the only window, so the smoke test renders it and the
            // compact settings too. A broken layout is visible without a screen recording.
            SaveElement((FrameworkElement)window.Content,"compact-shot.png",430,660);
            var compactSettings=new SettingsDialog(controller);
            SaveElement((FrameworkElement)compactSettings.Content,"settings-shot.png",480,680);
            SaveElement((FrameworkElement)compactSettings.Content,"settings-full-shot.png",480,900);
            // An optional page name writes a picture of that page, so a layout change can be
            // reviewed without a screen recording.
            var shotIndex=Array.IndexOf(e.Args,"--smoke-shot");
            if(shotIndex>=0&&shotIndex+1<e.Args.Length)
            {
                window.Navigate(e.Args[shotIndex+1]);content.UpdateLayout();
                // Let bindings and styles settle, so the picture shows the finished page.
                await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
                content.UpdateLayout();
                var width=(int)Math.Max(1,content.ActualWidth);var height=(int)Math.Max(1,content.ActualHeight);
                var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(width,height,96,96,System.Windows.Media.PixelFormats.Pbgra32);
                bitmap.Render(content);
                var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                using(var stream=File.Create(Path.Combine(Brand.DataRoot,"smoke-shot.png")))encoder.Save(stream);
                window.Navigate("Overview");
            }
            window.Show();
            foreach(var theme in new[]{"Light","Dark"})
            {
                Theme.Apply(theme);
                foreach(var destination in new[]{"Overview","Mini","Statistics","Custom Words","Snippets","Writing","General","Dictation","Models","Languages","Shortcuts","Applications","Advanced","Debug","About","Help","Audio","Files","Meetings","Privacy"})
                {
                    window.Navigate(destination);
                    await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
                    window.Width=960;window.Height=740;window.UpdateLayout();
                    await Task.Delay(180);
                    WindowCapture.Save(window,Path.Combine(Brand.DataRoot,"full-"+destination+"-"+theme+".png"));
                    if(destination is "Advanced" or "Dictation")
                    {
                        var scroller=Controls<ScrollViewer>(window).OrderByDescending(x=>x.ScrollableHeight).FirstOrDefault();
                        if(scroller is not null){scroller.ScrollToBottom();await Task.Delay(120);WindowCapture.Save(window,Path.Combine(Brand.DataRoot,"full-"+destination+"-"+theme+"-bottom.png"));}
                    }
                }
            }
            static IEnumerable<T> Controls<T>(DependencyObject parent) where T:DependencyObject
            {
                for(var i=0;i<System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);i++)
                {
                    var child=System.Windows.Media.VisualTreeHelper.GetChild(parent,i);
                    if(child is T match)yield return match;
                    foreach(var nested in Controls<T>(child))yield return nested;
                }
            }
            var personalWords=controller.Settings.CustomWords.ToArray();
            window.Width=1060;window.Height=770;
            window.Navigate("Statistics");
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);window.UpdateLayout();
            var dashboardScroller=Controls<ScrollViewer>(window).OrderByDescending(x=>x.ViewportHeight).First();
            var dashboardOverflow=dashboardScroller.ScrollableHeight;
            foreach(var theme in new[]{"Light","Dark"}){Theme.Apply(theme);await Task.Delay(200);WindowCapture.Save(window,Path.Combine(Brand.DataRoot,"full-insights-v3-"+theme+".png"));}
            var usageChoice=Controls<ComboBox>(window).Single(x=>System.Windows.Automation.AutomationProperties.GetName(x)=="Desktop usage view");usageChoice.SelectedItem="Categories";await Task.Delay(120);
            WindowCapture.Save(window,Path.Combine(Brand.DataRoot,"full-insights-v3-categories.png"));usageChoice.SelectedItem="Applications";
            var insightsPeriod=Controls<ComboBox>(window).Single(x=>System.Windows.Automation.AutomationProperties.GetName(x)=="Insights period");insightsPeriod.SelectedItem="Today";window.UpdateLayout();await Task.Delay(160);
            var collectingHeadline=Controls<TextBlock>(window).Single(x=>System.Windows.Automation.AutomationProperties.GetName(x)=="Estimated time saved value").Text=="Collecting data";
            WindowCapture.Save(window,Path.Combine(Brand.DataRoot,"full-insights-v3-collecting.png"));insightsPeriod.SelectedItem="All time";await Task.Delay(120);
            ((FrameworkElement)window.Content).LayoutTransform=new ScaleTransform(1.25,1.25);window.UpdateLayout();await Task.Delay(120);
            WindowCapture.Save(window,Path.Combine(Brand.DataRoot,"full-insights-v3-ui-scale125.png"));((FrameworkElement)window.Content).LayoutTransform=Transform.Identity;window.UpdateLayout();
            var controlledMetricsMatch=true;var categoryPersisted=true;
            if(e.Args.Contains("--smoke-insights-data"))
            {
                var audit=controller.History.Insights();controlledMetricsMatch=audit.Lifetime.Sum(x=>x.Words)==360&&audit.Lifetime.Sum(x=>x.Dictations)==30&&audit.Verified.Sum(x=>x.Improved)==10&&Math.Abs(audit.Verified.Sum(x=>x.ProcessingSeconds)-36)<.001;
                _=Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>
                {
                    var categoryWindow=Application.Current.Windows.Cast<Window>().Single(x=>x.Title=="Application categories");categoryWindow.UpdateLayout();
                    Controls<ComboBox>(categoryWindow).Single(x=>System.Windows.Automation.AutomationProperties.GetName(x)=="Google Chrome").SelectedItem="Documents";
                    WindowCapture.Save(categoryWindow,Path.Combine(Brand.DataRoot,"full-insights-category-editor.png"));
                    Controls<Button>(categoryWindow).Single(x=>x.Content?.ToString()=="Save mappings").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }));
                Controls<Button>(window).Single(x=>x.Content?.ToString()=="Edit categories…").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                categoryPersisted=services.GetRequiredService<SettingsStore>().Load().ApplicationCategories.GetValueOrDefault("chrome.exe")=="Documents";
            }
            Controls<Button>(window).Single(x=>x.Content?.ToString()=="Details").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var savingsWindow=Application.Current.Windows.Cast<Window>().Single(x=>x.Title=="Time saved details"); savingsWindow.UpdateLayout();
            var periodChoice=Controls<ComboBox>(savingsWindow).Single(x=>System.Windows.Automation.AutomationProperties.GetName(x)=="Time saved period");
            periodChoice.SelectedItem="Custom";
            var startDate=Controls<TextBox>(savingsWindow).Single(x=>System.Windows.Automation.AutomationProperties.GetName(x)=="Start date, year-month-day");
            startDate.Text="invalid";
            var customValidation=Controls<TextBlock>(savingsWindow).Any(x=>x.Text.StartsWith("Enter a valid date range"));
            startDate.Text=DateTime.Today.AddDays(-6).ToString("yyyy-MM-dd");
            var baseline=Controls<TextBox>(savingsWindow).Single(x=>System.Windows.Automation.AutomationProperties.GetName(x)=="Personal typing speed in words per minute");
            var originalBaseline=controller.Settings.TypingWordsPerMinute;
            baseline.Text="57";Controls<Button>(savingsWindow).Single(x=>x.Content?.ToString()=="Save baseline").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var baselinePersisted=services.GetRequiredService<SettingsStore>().Load().TypingWordsPerMinute==57;
            baseline.Text=originalBaseline.ToString();Controls<Button>(savingsWindow).Single(x=>x.Content?.ToString()=="Save baseline").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            savingsWindow.UpdateLayout();
            var compactFieldsVisible=Controls<TextBox>(savingsWindow).Where(x=>new[]{"Start date, year-month-day","End date, year-month-day","Personal typing speed in words per minute"}.Contains(System.Windows.Automation.AutomationProperties.GetName(x)))
                .All(x=>{var bounds=x.GetRectFromCharacterIndex(0);return !bounds.IsEmpty&&bounds.Height>0&&bounds.Y>=0&&bounds.Bottom<=x.ActualHeight;});
            foreach(var theme in new[]{"Light","Dark"})
            {
                Theme.Apply(theme);await Task.Delay(160);window.UpdateLayout();
                WindowCapture.Save(savingsWindow,Path.Combine(Brand.DataRoot,"full-time-saved-details-"+theme+".png"));
                var scroller=Controls<ScrollViewer>(savingsWindow).OrderByDescending(x=>x.ViewportHeight).First();scroller.ScrollToVerticalOffset(Math.Min(300,scroller.ScrollableHeight));await Task.Delay(160);
                WindowCapture.Save(savingsWindow,Path.Combine(Brand.DataRoot,"full-time-saved-history-"+theme+".png"));scroller.ScrollToTop();
            }
            await File.WriteAllTextAsync(Path.Combine(Brand.DataRoot,"time-saved-check.json"),System.Text.Json.JsonSerializer.Serialize(new{customValidation,baselinePersisted,compactFieldsVisible}));
            if(!customValidation||!baselinePersisted||!compactFieldsVisible)throw new InvalidOperationException("Time saved controls failed validation, persistence or layout.");
            periodChoice.SelectedItem="All time";savingsWindow.Close();
            await File.WriteAllTextAsync(Path.Combine(Brand.DataRoot,"insights-layout-check.json"),System.Text.Json.JsonSerializer.Serialize(new{dashboardOverflow,targetWidth=1060,targetHeight=770,collectingHeadline,controlledMetricsMatch,categoryPersisted,controlled=e.Args.Contains("--smoke-insights-data")}));
            if(dashboardOverflow>1||!collectingHeadline||!controlledMetricsMatch||!categoryPersisted)throw new InvalidOperationException("Insights layout, controlled metrics or category persistence check failed.");
            var packWindow=new VocabularyPackWindow(controller){Owner=window};packWindow.Show();packWindow.UpdateLayout();
            Controls<Button>(packWindow).Single(x=>x.Content?.ToString()=="Import all").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            foreach(var theme in new[]{"Light","Dark"}){Theme.Apply(theme);await Task.Delay(160);WindowCapture.Save(packWindow,Path.Combine(Brand.DataRoot,"full-vocabulary-pack-"+theme+".png"));}
            Controls<Button>(packWindow).Single(x=>x.Content?.ToString()=="Undo last import").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var packRestored=controller.Settings.CustomWords.SequenceEqual(personalWords)&&controller.Settings.VocabularyImports.Count==0;
            packWindow.Close();
            if(!packRestored)throw new InvalidOperationException("Vocabulary import undo changed personal entries.");
            var grammarWindow=new GrammarPreviewWindow(controller,"Ich möchte dass die rechtschreibung verbessert wird ohne meine Aussage zu verändern."){Owner=window};
            grammarWindow.Show();
            if(e.Args.Contains("--smoke-local-grammar"))await grammarWindow.CheckAsync();
            foreach(var theme in new[]{"Light","Dark"}){Theme.Apply(theme);await Task.Delay(160);WindowCapture.Save(grammarWindow,Path.Combine(Brand.DataRoot,"full-grammar-review-"+theme+".png"));}
            grammarWindow.Close();
            var comparisonWindow=new RecognitionComparisonWindow(controller){Owner=window};comparisonWindow.Show();
            foreach(var theme in new[]{"Light","Dark"}){Theme.Apply(theme);await Task.Delay(160);WindowCapture.Save(comparisonWindow,Path.Combine(Brand.DataRoot,"full-recognition-comparison-"+theme+".png"));}
            comparisonWindow.Close();
            var savedModel=controller.Settings.SpeechModel;var savedCustom=controller.Settings.UseCustomSpeechModel;var savedAuto=controller.Settings.AutoQuality;
            controller.Settings.SpeechModel="parakeet-tdt-0.6b-v3";controller.Settings.UseCustomSpeechModel=true;controller.Settings.AutoQuality=false;
            window.Navigate("Languages");await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);window.UpdateLayout();
            var parakeetLanguageDisabled=Controls<ComboBox>(window).Any(x=>!x.IsEnabled)&&Controls<TextBlock>(window).Any(x=>x.Text.Contains("cannot prioritize or force German"));
            foreach(var theme in new[]{"Light","Dark"}){Theme.Apply(theme);await Task.Delay(160);WindowCapture.Save(window,Path.Combine(Brand.DataRoot,"full-parakeet-language-"+theme+".png"));}
            controller.Settings.SpeechModel=savedModel;controller.Settings.UseCustomSpeechModel=savedCustom;controller.Settings.AutoQuality=savedAuto;
            await File.WriteAllTextAsync(Path.Combine(Brand.DataRoot,"language-controls-check.json"),System.Text.Json.JsonSerializer.Serialize(new{parakeetLanguageDisabled}));
            if(!parakeetLanguageDisabled)throw new InvalidOperationException("Parakeet language controls overstate model capability.");
            await File.WriteAllTextAsync(Path.Combine(Brand.DataRoot,"speech-ui-check.json"),System.Text.Json.JsonSerializer.Serialize(new{packRestored,grammarRequested=e.Args.Contains("--smoke-local-grammar")}));
            window.Width=760;window.Height=640;
            foreach(var destination in new[]{"Overview","Statistics","General"})
            {
                window.Navigate(destination);await Task.Delay(150);window.UpdateLayout();
                WindowCapture.Save(window,Path.Combine(Brand.DataRoot,"small-"+destination+".png"));
            }
            var focusBeforePill=WindowCapture.GetForegroundWindow();
            overlay.ShowPreparing();
            await Task.Delay(220);
            SaveElement((FrameworkElement)overlay.Content,"pill-idle.png",76,29);
            overlay.SetState(OperationState.Recording);
            overlay.AddLevel(.5f);
            await Task.Delay(240);
            SaveElement((FrameworkElement)overlay.Content,"pill-listening.png",76,29);
            overlay.SetState(OperationState.Transcribing);
            await Task.Delay(240);
            SaveElement((FrameworkElement)overlay.Content,"pill-processing.png",76,29);
            WindowCapture.Save(overlay,Path.Combine(Brand.DataRoot,"full-pill-processing.png"));
            overlay.ShowPreparing();await Task.Delay(200);
            WindowCapture.Save(overlay,Path.Combine(Brand.DataRoot,"full-pill-idle.png"));
            if(e.Args.Contains("--smoke-microphone"))
            {
                var audio=services.GetRequiredService<AudioCaptureService>();
                var path=Path.Combine(Brand.DataRoot,"Temp","microphone-check.wav");
                var samples=0;float peak=0;
                void OnLevel(float value){Interlocked.Increment(ref samples);peak=Math.Max(peak,value);Dispatcher.BeginInvoke(()=>overlay.AddLevel(value));}
                audio.Level+=OnLevel;
                try
                {
                    overlay.SetState(OperationState.Recording);
                    audio.Start(path,CaptureMode.Microphone,null);
                    await Task.Delay(2000);
                    WindowCapture.Save(overlay,Path.Combine(Brand.DataRoot,"full-pill-microphone.png"));
                }
                finally
                {
                    await audio.StopAsync();audio.Level-=OnLevel;
                    foreach(var file in Directory.GetFiles(Path.Combine(Brand.DataRoot,"Temp"),"microphone-check*"))File.Delete(file);
                    overlay.Dismiss();
                }
                await File.WriteAllTextAsync(Path.Combine(Brand.DataRoot,"microphone-check.json"),System.Text.Json.JsonSerializer.Serialize(new{samples,peak,capturingAfterStop=audio.IsCapturing}));
            }
            overlay.Dismiss();
            await File.WriteAllTextAsync(Path.Combine(Brand.DataRoot,"pill-focus.json"),System.Text.Json.JsonSerializer.Serialize(new{retained=focusBeforePill==WindowCapture.GetForegroundWindow(),before=focusBeforePill.ToInt64(),after=WindowCapture.GetForegroundWindow().ToInt64(),overlay=new System.Windows.Interop.WindowInteropHelper(overlay).Handle.ToInt64()}));
            var originalConfirmation=controller.Settings.ShowSuccessConfirmation;
            controller.Settings.ShowSuccessConfirmation=false;
            overlay.ShowNotice("Preview: confirmed delivery",false);
            var silentSuccess=!overlay.IsVisible;
            controller.Settings.ShowSuccessConfirmation=true;
            overlay.ShowNotice("Preview: confirmed delivery",false);
            var compactConfirmation=overlay.IsVisible&&overlay.Width==76&&overlay.Height==29;
            await Task.Delay(80);
            WindowCapture.Save(overlay,Path.Combine(Brand.DataRoot,"full-pill-confirmation-preview.png"));
            await Task.Delay(500);
            var confirmationDismissed=!overlay.IsVisible;
            overlay.ShowNotice("Preview: confirmed delivery",false);
            overlay.SetState(OperationState.Recording);
            await Task.Delay(300);
            var recordingRestored=overlay.IsVisible&&((FrameworkElement)overlay.Content).Opacity==1;
            overlay.SetState(OperationState.Idle);
            overlay.ShowNotice("Preview: test error details remain accessible. No dictation was attempted.",true);
            var errorsAvailable=overlay.IsVisible&&overlay.Width==430;
            WindowCapture.Save(overlay,Path.Combine(Brand.DataRoot,"full-error-notification-preview.png"));
            overlay.Dismiss();controller.Settings.ShowSuccessConfirmation=originalConfirmation;
            await File.WriteAllTextAsync(Path.Combine(Brand.DataRoot,"feedback-check.json"),System.Text.Json.JsonSerializer.Serialize(new{silentSuccess,compactConfirmation,confirmationDismissed,recordingRestored,errorsAvailable}));
            if(!silentSuccess||!compactConfirmation||!confirmationDismissed||!recordingRestored||!errorsAvailable)throw new InvalidOperationException("Feedback presentation regression.");
            using(var sampledProcess=Process.GetCurrentProcess())
            {
                var initialCpu=sampledProcess.TotalProcessorTime;
                var sampleClock=Stopwatch.StartNew();
                await Task.Delay(2000);
                sampledProcess.Refresh();
                var cpuPercent=(sampledProcess.TotalProcessorTime-initialCpu).TotalMilliseconds/sampleClock.Elapsed.TotalMilliseconds/Environment.ProcessorCount*100;
                await File.WriteAllTextAsync(Path.Combine(Brand.DataRoot,"overlay-idle-resources.json"),
                    System.Text.Json.JsonSerializer.Serialize(new{cpuPercent,workingSetBytes=sampledProcess.WorkingSet64,seconds=sampleClock.Elapsed.TotalSeconds,scope="Isolated smoke process after overlay dismissal; no model loaded"}));
            }
            if(e.Args.Contains("--desktop-qa"))await DesktopQa.RunAsync(window,controller,overlay,desktopTray!,Brand.DataRoot);
            await controller.SmokeTestAsync(tray is not null, content.ActualWidth>0, rendered, failed);
            Quit();
        }
    }
    internal static bool ShouldWarnAboutOtherInstance(string? existingPath, string currentPath) =>
        existingPath is not null && !string.Equals(existingPath, currentPath, StringComparison.OrdinalIgnoreCase);

    private static string? ExistingSonaBarPath(string currentPath)
    {
        try
        {
            var processName=Path.GetFileNameWithoutExtension(currentPath);
            foreach(var process in Process.GetProcessesByName(processName))
            {
                using(process)
                {
                    if(process.Id==Environment.ProcessId)continue;
                    try { return process.MainModule?.FileName; } catch (InvalidOperationException) { }
                }
            }
        }
        catch (InvalidOperationException) { }
        return null;
    }
    private void PreferenceChanged(object sender, UserPreferenceChangedEventArgs e) { if (controller?.Settings.Theme == "System") Dispatcher.BeginInvoke(() => Theme.Apply("System")); }
    private void ShowWindow()
    {
        controller?.RememberForegroundWindow();
        if (window is null) return;
        window.Show();
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        if (controller?.Settings.Onboarded == false) window.Navigate("Welcome");
        window.Activate();
    }
    private void ShowWorkspace(string page)
    {
        if (window is null) return;
        window.Show();
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        window.Activate();
        window.Navigate(page);
    }
    private void ShowSettings()
    {
        if (controller is null) return;
        if (!controller.Settings.Onboarded) { ShowWorkspace("Welcome"); return; }
        if (window is null) return;
        window.Show();
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        window.Activate();
        window.OpenSettings();
    }
    public async void Quit()
    {
        if (quitting) return;
        if (controller?.Busy == true && MessageBox.Show("An operation is still running. Cancel it and quit?", "Quit SonaBar", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        quitting = true;
        try
        {
            window?.SaveNoteEdits();window?.StopMcpHost();
            if(controller is not null)await controller.StopSafelyAsync();
            foregroundTracker?.Stop();if(desktopTray?.Current is {} activeMenu)activeMenu.IsOpen=false; tray?.Dispose();trayBridge?.Dispose(); activationWait?.Unregister(null); SystemEvents.UserPreferenceChanged -= PreferenceChanged;
#if SONABAR_DEVELOPMENT
            speechCheckWait?.Unregister(null);speechCheckEvent?.Dispose();
#endif
            services?.Dispose(); activation?.Dispose(); mutex?.Dispose();
        }
        catch(Exception error)
        {
            SafeLog.Write("Quit", error);
            if(smoke)Console.Error.WriteLine(error);
            Environment.ExitCode=1;
        }
        finally { Shutdown(); }
        var update=downloadedUpdate;
        if(update is not null&&File.Exists(update))
            Process.Start(new ProcessStartInfo(update,$"--update --wait-pid {Environment.ProcessId}"){UseShellExecute=true});
    }

    private async Task CheckForUpdatesAsync()
    {
        try
        {
            var configuration=UpdateFeedConfiguration.Load(AppContext.BaseDirectory);
            if(!Uri.TryCreate(configuration.Feed,UriKind.Absolute,out var feed)||feed.Scheme!="https")return;
            using var http=new HttpClient{Timeout=TimeSpan.FromSeconds(15)};
            var service=new UpdateService(http,feed);
            if(!Version.TryParse(Brand.Version,out var installed))return;
            var release=await service.CheckAsync(installed,configuration.Channel,CancellationToken.None);
            if(release is null)return;
            var updates=Path.Combine(Brand.DataRoot,"Updates");Directory.CreateDirectory(updates);
            var destination=Path.Combine(updates,$"SonaBar-Setup-{release.Version}.exe");
            if(!File.Exists(destination))await service.DownloadAsync(release,destination,CancellationToken.None);
            downloadedUpdate=destination;
            _ = Dispatcher.BeginInvoke(() =>
            {
                controller?.Inform($"SonaBar {release.Version} is ready and will install when you quit.");
                tray?.ShowBalloonTip(4500,"SonaBar update ready",$"Version {release.Version} will install automatically when you quit.",System.Windows.Forms.ToolTipIcon.Info);
            });
        }
        catch(Exception error)
        {
            SafeLog.Write("UpdateCheck",error);
        }
    }
}
public static class Theme
{
    private static Palette active=Palette.Light;
    internal static void ApplyWindow(Window window)
    {
        var handle=new System.Windows.Interop.WindowInteropHelper(window).Handle;
        if(window is RecordingOverlay)WindowIntegration.RemoveOverlayFrame(handle);
        else WindowIntegration.ApplyTitleBar(handle,active.IsDark,Palette.ToWindowColour(active.AppBackground));
    }
    /// <summary>
    /// Applies the colour system and keeps the native title bar in step with it. Every colour
    /// comes from <see cref="Palette"/>, so there is exactly one place that defines them.
    /// </summary>
    public static void Apply(string choice)
    {
        var palette = PaletteService.Apply(choice);active=palette;
        if (SystemParameters.HighContrast)
        {
            foreach (var key in new[] { "AppBackground", "WindowBackground", "Surface", "SurfaceElevated", "Background", "BackgroundElevated", "Sidebar", "Card", "Hover", "SurfaceHover", "SurfacePressed", "SurfaceSelected", "OverlaySurface" })
                Application.Current.Resources[key] = SystemColors.WindowBrush;
            foreach (var key in new[] { "TextPrimary", "TextSecondary", "TextTertiary", "Ink", "Muted", "OverlayInk", "Error", "OverlayError", "Danger", "Warning", "Success" })
                Application.Current.Resources[key] = SystemColors.WindowTextBrush;
            Application.Current.Resources["Accent"] = SystemColors.HighlightBrush;
            Application.Current.Resources["AccentSoft"] = SystemColors.ControlBrush;
            Application.Current.Resources["AccentInk"] = SystemColors.HighlightTextBrush;
            Application.Current.Resources["Line"] = SystemColors.WindowTextBrush;
            Application.Current.Resources["Action"] = SystemColors.HighlightBrush;
            Application.Current.Resources["ActionInk"] = SystemColors.HighlightTextBrush;
        }
        foreach (Window window in Application.Current.Windows)
        {
            ApplyWindow(window);
        }
    }
}
