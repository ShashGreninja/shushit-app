using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

[assembly: AssemblyTitle("Shushit")]

namespace Shushit
{
    /// <summary>The window itself: scanning, saving choices, moving between pages, motion and colours. Pages.cs draws the pages.</summary>
    sealed partial class MainWindow
    {
        static readonly Permission[] Permissions = { Permission.Microphone, Permission.Camera, Permission.Location, Permission.Screen };
        #if STORE
        enum PageName { Home, Apps, Rules, Settings }
#else
        enum PageName { Home, Apps, Websites, Access, Settings }
#endif
        /// <summary>True on a page that doesn't need a scan. It isn't replaced while one runs, or after it.</summary>
        bool Alone
        {
            get
            {
#if !STORE
                return current == PageName.Websites || current == PageName.Access && tuning || current == PageName.Settings;
#else
                return current == PageName.Rules || current == PageName.Settings;
#endif
            }
        }
        /// <summary>What a scan is part of, when it follows a change, and which switch it has got to.</summary>
        string changing, changingNow;

        sealed class ScanResult
        {
            public List<PermissionReport> Reports;
            public List<AppRow> Rows;
            public Dictionary<AppRow, BitmapSource> Icons;
        }

        readonly Window window;
        readonly TextBlock status;
        readonly TextBlock pageTitle;
        readonly StackPanel page;
        readonly Grid stage, root;
        readonly Image ghost;
        readonly Border details, periods;
        readonly ScrollViewer scroller;
        readonly ProgressBar progress;
        readonly Button scan;
        readonly Dictionary<PageName, RadioButton> nav = new Dictionary<PageName, RadioButton>();
        readonly string settingsPath;
        Settings settings;
        PageName current = PageName.Home;
        ScanResult result;
        Period period;
        string failure;
        bool windowsSettingsOpen, scanning;
        int step;

        [STAThread]
        static int Main(string[] args)
        {
#if !STORE
            if (Link.IsCall(args))
                using (Stream input = Console.OpenStandardInput(), output = Console.OpenStandardOutput())
                    return Link.Serve(args, input, output, Path.GetDirectoryName(args[0] == "--settings" ? Path.GetFullPath(args[1]) : Settings.DefaultPath));
#endif
            return Open(args);
        }

#if !STORE
        /// <summary>What this start is for, besides opening the app: "--shush", with or without a file to open in Shush mode, "--leave", from the installer, or "--websites", which opens that page.</summary>
        static string[] Asked(string[] args)
        {
            foreach (string what in new[] { Note.Shush, Note.Leave, Note.Websites })
            {
                int at = Array.IndexOf(args, "--" + what);
                if (at >= 0) return new[] { what, at + 1 < args.Length ? args[at + 1] : null };
            }
            return null;
        }

        /// <summary>Waits until the copy that is running has closed.</summary>
        static void WaitForOther(string name)
        {
            for (DateTime until = DateTime.UtcNow.AddMinutes(10); DateTime.UtcNow < until; System.Threading.Thread.Sleep(200))
            {
                System.Threading.EventWaitHandle other;
                if (!System.Threading.EventWaitHandle.TryOpenExisting(name, out other)) return;
                other.Dispose();
            }
        }
#endif

        static int Open(string[] args)
        {
            // "--settings <file>" keeps a separate set of choices, for testing
            bool separate = args.Length >= 2 && args[0] == "--settings", quiet = false;
            if (!separate) Settings.CarryOver(Settings.OldPath, Settings.DefaultPath);
            string path = separate ? Path.GetFullPath(args[1]) : Settings.DefaultPath;
            Problems.KeepIn(Path.GetDirectoryName(path));
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Problems.Crash("The app stopped", e.ExceptionObject as Exception);
#if !STORE
            if (args.Contains(Startup.Begin))
            {
                Settings begin = Settings.Load(path);
                begin.Watch = true;
                begin.Save(path);
                // A separate set of settings may not touch what really starts with Windows
                if (!separate) new Startup().TurnOn(Assembly.GetExecutingAssembly().Location);
            }
            // Started by Windows, only to watch
            quiet = args.Contains(Startup.Quiet) || args.Contains(Startup.Begin);
            if (quiet && !Settings.Load(path).Watch && !Shush.IsOnAt(Shush.PathFor(path))) return 0;
            string[] asked = Asked(args);
            string leave = asked != null && asked[0] == Note.Leave ? asked[1] ?? "" : null;
            if (!separate && leave == null) new Startup().Keep(Assembly.GetExecutingAssembly().Location);
#endif
            // While it watches, its window may be hidden. Opening Shushit again brings that window back.
            bool first;
            string name = "Shushit " + path.ToLowerInvariant().Replace('\\', '/');
            using (var show = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, name, out first))
            {
#if !STORE
                if (first && leave != null && !Leaving.IsUnfinished(path, leave))
                {
                    if (leave.Length > 0) Leaving.Detach(path, !separate, Assembly.GetExecutingAssembly().Location);
                    return 0;
                }
                if (!first && asked != null) Note.Write(Path.GetDirectoryName(path), asked[0], asked[1]);
#endif
                if (!first)
                {
                    if (!quiet) show.Set();
#if !STORE
                    if (leave != null)
                    {
                        show.Dispose();
                        WaitForOther(name);
                        return Leaving.IsUnfinished(path, leave) ? 1 : 0;
                    }
#endif
                    return 0;
                }
                var app = new Application();
                var main = new MainWindow(path);
                System.Threading.ThreadPool.RegisterWaitForSingleObject(show, delegate { main.window.Dispatcher.BeginInvoke(new Action(main.Woken)); }, null, -1, false);
#if !STORE
                if (!separate && leave == null) MakeJumpList(app);
                if (asked != null)
                {
                    quiet = asked[0] != Note.Websites;
                    main.window.Dispatcher.BeginInvoke(new Action(() => main.DoAsked(asked)));
                }
#endif
                if (!quiet) { app.Run(main.window); return 0; }
                app.MainWindow = main.window;
                // It can scan before its window is ever shown, and pages can't be drawn without their colours
                main.ApplyTheme();
                main.ApplyWatching();
                app.Run();
#if !STORE
                if (leave != null) return Leaving.IsUnfinished(path, leave) ? 1 : 0;
#endif
            }
            return 0;
        }

        /// <summary>Another start of the app wants something, or just the window.</summary>
        void Woken()
        {
#if !STORE
            string[] asked = Note.Take(Path.GetDirectoryName(settingsPath), DateTime.Now);
            if (asked != null) { DoAsked(asked); return; }
#endif
            Reveal();
        }

        MainWindow(string path)
        {
            settingsPath = path;
            settings = Settings.Load(path);
            period = settings.Period;
            using (var xaml = Assembly.GetExecutingAssembly().GetManifestResourceStream("MainWindow.xaml"))
                window = (Window)XamlReader.Load(xaml);
            window.FontFamily = new FontFamily(new Uri("pack://application:,,,/"), "./fonts/#Outfit, Segoe UI");
            root = Get<Grid>("Root");
            status = Get<TextBlock>("Status");
            pageTitle = Get<TextBlock>("PageTitle");
            periods = Get<Border>("Periods");
            page = Get<StackPanel>("Page");
            stage = Get<Grid>("Stage");
            ghost = Get<Image>("Ghost");
            details = Get<Border>("Details");
            scroller = Get<ScrollViewer>("Scroller");
            progress = Get<ProgressBar>("Progress");
            scan = Get<Button>("Scan");
            BuildNav(Get<StackPanel>("Nav"));
            BuildWindowButtons(Get<StackPanel>("WindowButtons"));
            scroller.SizeChanged += delegate { FitOverview(); };
            scan.Click += delegate { Scan(settings.CloseWindowsSettings); };
            window.SourceInitialized += delegate { ApplyTheme(); };
            UserPreferenceChangedEventHandler themeChanged = delegate { window.Dispatcher.BeginInvoke(new Action(ApplyTheme)); };
            SystemEvents.UserPreferenceChanged += themeChanged;
            window.Closed += delegate { SystemEvents.UserPreferenceChanged -= themeChanged; HiddenSettings.Abandon(); StopWatching(); };
            window.Closing += Closing;
            #if !STORE
            KeepLink();
#endif
            window.ContentRendered += delegate { ApplyWatching(); if (MayScanNow) Scan(settings.CloseWindowsSettings); };
            status.Text = "Not scanned yet";
            scan.Content = "Scan this PC";
            nav[PageName.Home].IsChecked = true;
        }

        /// <summary>Whether opening the window starts a scan. Not on the very first time, and not over a question that is waiting for an answer.</summary>
        bool MayScanNow
        {
            get
            {
#if !STORE
                if (shushQuestion != null || shushOutside || leaving) return false;
#endif
                return settings.ScanOnOpen && settings.Started;
            }
        }

        T Get<T>(string name) where T : class { return (T)window.FindName(name); }

        void GoTo(PageName target, bool flagged = false, Permission? permission = null)
        {
            goingToFlagged = flagged;
            goingTo = permission;
            if (nav[target].IsChecked == true) Arrive(target); else nav[target].IsChecked = true;
        }

        void Arrive(PageName target)
        {
            current = target;
            onlyFlagged = goingToFlagged;
            only = goingTo;
            goingTo = null;
            tuning = goingToTune;
            goingToFlagged = goingToTune = picking = false;
            CloseDetails();
            goBack = goingBack;
            goingBack = null;
            openApp = openNext;
            openNext = null;
            Show(true);
            Reopen();
        }

        /// <summary>Moving to another page slides a little. Changing what a page shows only fades.</summary>
        void Show(bool moving = false)
        {
            Photograph();
            page.Children.Clear();
            overview = null;
            openRow = null;
            scroller.ScrollToTop();
            bool results = !Alone;
            // Pages with results show their own, larger bar during a scan
            progress.Visibility = scanning && !results ? Visibility.Visible : Visibility.Collapsed;
            status.Visibility = scanning && results || Welcoming ? Visibility.Collapsed : Visibility.Visible;
            // The page has the only button then
            scan.Visibility = Welcoming ? Visibility.Collapsed : Visibility.Visible;
            UpdateNav();
            if (current == PageName.Home) ShowHome();
#if !STORE
            else if (current == PageName.Websites) ShowWebsites();
            else if (current == PageName.Access && tuning) ShowRules();
            else if (current == PageName.Access) ShowAccess();
#else
            else if (current == PageName.Rules) ShowRules();
#endif
            else if (current == PageName.Settings) ShowSettings();
            else ShowApps();
#if !STORE
            ShushWithoutResults();
#endif
            // Starts once the old page is mostly gone, so their text never overlaps
            Animate(scroller, UIElement.OpacityProperty, 0, 1, 180, null, 60);
            if (moving) Animate(page.RenderTransform, TranslateTransform.YProperty, 14, 0, 260, null, 60);
            if (moving) Animate(pageTitle, UIElement.OpacityProperty, 0, 1, 180);
        }

        // ---------------------------------------------------------------- Motion

        /// <summary>Off when Windows is set to show no animations.</summary>
        bool Moves { get { return SystemParameters.ClientAreaAnimation && window.IsVisible; } }

        void Animate(DependencyObject target, DependencyProperty property, double from, double to, int milliseconds, Action done = null, int wait = 0)
        {
            var animated = (IAnimatable)target;
            if (!Moves)
            {
                animated.BeginAnimation(property, null);
                target.SetValue(property, to);
                if (done != null) done();
                return;
            }
            var move = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(milliseconds)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            if (wait > 0)
            {
                move.BeginTime = TimeSpan.FromMilliseconds(wait);
                target.SetValue(property, from);
                animated.BeginAnimation(property, null);
            }
            if (done != null) move.Completed += delegate { done(); };
            animated.BeginAnimation(property, move);
        }

        /// <summary>Lays a picture of the current page over the next one and fades it out.</summary>
        void Photograph()
        {
            if (!Moves || stage.ActualWidth < 1 || stage.ActualHeight < 1) return;
            DpiScale dpi = VisualTreeHelper.GetDpi(stage);
            var picture = new RenderTargetBitmap((int)Math.Ceiling(stage.ActualWidth * dpi.DpiScaleX), (int)Math.Ceiling(stage.ActualHeight * dpi.DpiScaleY), dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
            picture.Render(stage);
            ghost.Source = picture;
            Animate(ghost, UIElement.OpacityProperty, 1, 0, 110, () => { if (ghost.Source == picture) ghost.Source = null; });
        }

        /// <summary>Each step of a scan has its own stretch of the bar. The bar slows towards the end of it, and moves on when the step is really done.</summary>
        void Reach(int next)
        {
            step = next;
            double[] ends = { 0.06, 0.26, 0.45, 0.64, 0.92, 0.98, 1 };
            Animate(progress, System.Windows.Controls.Primitives.RangeBase.ValueProperty, progress.Value, ends[next], next == Finished ? 220 : next == Permissions.Length ? 5200 /* the screen has two pages */ : 2600);
            status.Text = StepName;
            UpdateSteps();
        }

        // Step 0 is getting ready, then one for each permission, then looking up the apps
        static readonly int LookingUp = Permissions.Length + 1, Finished = Permissions.Length + 2;
        string StepName { get { return step == 0 ? changingNow ?? "Getting ready" : step <= Permissions.Length ? "Reading " + Doing(Permissions[step - 1]) + " history" : "Adding app details"; } }

        void Save()
        {
            try { settings.Save(settingsPath); }
            catch (IOException e) { Problems.Note("Saving settings", e); status.Text = "Your settings couldn't be saved: " + e.Message; }
            catch (UnauthorizedAccessException e) { Problems.Note("Saving settings", e); status.Text = "Your settings couldn't be saved: " + e.Message; }
        }

        /// <summary>"first" runs before the scan, away from the window. "done" runs only if the scan finished.</summary>
        async void Scan(bool closeWindowsSettings, Action<bool> first = null, Action done = null)
        {
            if (!scan.IsEnabled) return;
            scan.IsEnabled = false;
            scan.Content = "Scanning";
            scanning = true;
            failure = null;
            windowsSettingsOpen = false;
            progress.BeginAnimation(System.Windows.Controls.Primitives.RangeBase.ValueProperty, null);
            progress.Value = 0;
            Reach(0);
            if (Alone) progress.Visibility = Visibility.Visible;
            else { CloseDetails(); Show(); }
            try
            {
                result = await Task.Run(() =>
                {
                    if (first != null) first(closeWindowsSettings);
                    return Read(closeWindowsSettings);
                });
                if (!settings.Started) { settings.Started = true; Save(); }
#if !STORE
                AfterScan();
#endif
                if (done != null) done();
                Reach(Finished);
                await Task.Delay(260);
                status.Text = "Scanned at " + DateTime.Now.ToString("t", CultureInfo.CurrentCulture);
            }
            catch (SettingsOpenException) { windowsSettingsOpen = true; failure = "The scanner needs to open it fresh."; }
            catch (ScanException e) { Problems.Note("Scanning", e.Message); failure = e.Message; }
            catch (Exception e) { Problems.Crash("Scanning", e); failure = "Something unexpected went wrong: " + e.Message; }
            if (failure != null) { result = null; status.Text = "The last scan didn't finish."; }
            scanning = false;
            changing = changingNow = null;
            progress.Visibility = Visibility.Collapsed;
            scan.IsEnabled = true;
            scan.Content = "Scan again";
#if !STORE
            if (afterwards != null)
            {
                Action go = afterwards;
                afterwards = null;
                go();
                return;
            }
            // Nobody asked for this scan, so it stays in the background
            bool alone = unattended;
            unattended = false;
            if (leaving) { FinishLeaving(); return; }
            if (!alone && Introduce()) { window.Activate(); return; }
#endif
            // Don't pull the page out from under someone who is changing rules or settings
            if (Alone) UpdateNav(); else Show();
#if !STORE
            if (alone) return;
#endif
            window.Activate();
        }

        /// <summary>One scan reads everything Windows still has, so changing the period never needs another.</summary>
        ScanResult Read(bool closeWindowsSettings)
        {
            List<PermissionReport> reports = SettingsReader.ReadAll(closeWindowsSettings, p => window.Dispatcher.BeginInvoke(new Action(() => Reach(Array.IndexOf(Permissions, p) + 1))));
#if !STORE
            KeepOwnSwitches(reports);
#endif
            window.Dispatcher.BeginInvoke(new Action(() => Reach(LookingUp)));
            List<AppRow> rows = AppTable.Build(reports, OlderRecords.Read(), ProgramInfo.NameOf);
            var icons = new Dictionary<AppRow, BitmapSource>();
            foreach (AppRow row in rows)
            {
                row.Owner = ProgramInfo.OwnerOf(row);
                row.Category = ProgramInfo.CategoryOf(row);
                icons[row] = AppIcon.For(row);
            }
            return new ScanResult { Reports = reports, Rows = rows, Icons = icons };
        }

        static string Name(Permission p) { return p.ToString().ToLowerInvariant(); }
        /// <summary>For sentences about the act: apps use a microphone, but they capture a screen.</summary>
        static string Doing(Permission p) { return p == Permission.Screen ? "screen capture" : Name(p); }

        bool IsDark
        {
            get
            {
                if (settings.Theme != Theme.Windows) return settings.Theme == Theme.Dark;
                object light = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
                return light is int && (int)light == 0;
            }
        }

        void ApplyTheme()
        {
            bool dark = IsDark;
            string backdrop = dark ? "#000000" : "#EDECF1";
            Color("Base", backdrop);
            Color("Card", dark ? "#121214" : "#FFFFFF");
            Color("Raised", dark ? "#1C1C1F" : "#F4F3F7");
            Color("Edge", dark ? "#29292D" : "#DEDCE4");
            Color("Mark", dark ? "#6B6B73" : "#8D8A96");
            Color("Off", dark ? "#26262A" : "#E4E2EA");
            Color("Ink", dark ? "#F7F7F8" : "#141217");
            Color("OnInk", dark ? "#0C0C0E" : "#FFFFFF");
            Color("Quiet", dark ? "#A3A3AB" : "#625F6B");
            Color("Violet", dark ? "#9180FF" : "#6B45F0");
            Color("VioletDim", dark ? "#4A3F85" : "#B9AAFA");
            Color("VioletFaint", dark ? "#322B58" : "#DAD2FC");
            Color("Lime", dark ? "#A6E847" : "#93D632");
            Color("Hot", dark ? "#FF6B3D" : "#FF7A50");
            Color("HotText", dark ? "#FF8A64" : "#B83A12");
            Color("OnBright", "#14120F");
            Color("Glass", dark ? "#38FFFFFF" : "#2E6B45F0");
            Gradient("Primary", "#9C66FF", "#6A35F0");
            Gradient("Area", dark ? "#8C6A55E0" : "#706B45F0", dark ? "#0A6A55E0" : "#0A6B45F0");
            var stripes = new DrawingBrush(new GeometryDrawing(null, new Pen(Paint(dark ? "#3A3A40" : "#C9C6D2"), 1.2), Geometry.Parse("M-1,5 L5,-1 M-1,1 L1,-1 M3,5 L5,3"))) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 4, 4), ViewportUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, 4, 4), ViewboxUnits = BrushMappingMode.Absolute };
            stripes.Freeze();
            window.Resources["Hatch"] = stripes;

            IntPtr handle = new WindowInteropHelper(window).Handle;
            int frame = ColorRef(dark ? "#29292D" : "#C9C6D2"), darkFrame = dark ? 1 : 0;
            Native.DwmSetWindowAttribute(handle, 34 /* the thin line round the window, Windows 11 only */, ref frame, 4);
            Native.DwmSetWindowAttribute(handle, 20 /* dark frame */, ref darkFrame, 4);
            // The charts paint themselves, so they need telling
            if (overview != null) Show();
        }

        static SolidColorBrush Paint(string value) { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(value)); }

        void Gradient(string name, string top, string bottom)
        {
            var brush = new LinearGradientBrush(Paint(top).Color, Paint(bottom).Color, 90);
            brush.Freeze();
            window.Resources[name] = brush;
        }
        // Windows wants blue, green, red
        static int ColorRef(string value)
        {
            var c = (Color)ColorConverter.ConvertFromString(value);
            return c.R | c.G << 8 | c.B << 16;
        }

        void Color(string name, string value)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
            brush.Freeze();
            window.Resources[name] = brush;
        }
    }
}
