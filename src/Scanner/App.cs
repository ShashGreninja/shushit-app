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

[assembly: AssemblyTitle("Privacy Scanner")]
[assembly: AssemblyVersion("0.5.0.0")]

namespace PrivacyScanner
{
    /// <summary>The window itself: scanning, saving choices, moving between pages, motion and colours. Pages.cs draws the pages.</summary>
    sealed partial class MainWindow
    {
        static readonly Permission[] Permissions = { Permission.Microphone, Permission.Camera, Permission.Location };
        enum PageName { Overview, Apps, Microphone, Camera, Location, Rules, Settings }

        sealed class ScanResult
        {
            public List<PermissionReport> Reports;
            public List<AppRow> Rows;
            public Dictionary<AppRow, BitmapSource> Icons;
        }

        readonly Window window;
        readonly TextBlock status;
        readonly StackPanel head, page;
        readonly Grid stage;
        readonly FrameworkElement body;
        readonly Image ghost;
        readonly Border details;
        readonly ScrollViewer scroller;
        readonly ProgressBar progress;
        readonly Button scan;
        readonly Dictionary<PageName, RadioButton> nav = new Dictionary<PageName, RadioButton>();
        readonly string settingsPath;
        Settings settings;
        PageName current = PageName.Overview;
        ScanResult result;
        Period period;
        string failure;
        bool windowsSettingsOpen, scanning;
        int step;

        [STAThread]
        static void Main(string[] args)
        {
            // "--settings <file>" keeps a separate set of choices, for testing
            var app = new Application();
            app.Run(new MainWindow(args.Length == 2 && args[0] == "--settings" ? args[1] : Settings.DefaultPath).window);
        }

        MainWindow(string path)
        {
            settingsPath = path;
            settings = Settings.Load(path);
            period = settings.Period;
            using (var xaml = Assembly.GetExecutingAssembly().GetManifestResourceStream("MainWindow.xaml"))
                window = (Window)XamlReader.Load(xaml);
            status = Get<TextBlock>("Status");
            head = Get<StackPanel>("Head");
            page = Get<StackPanel>("Page");
            stage = Get<Grid>("Stage");
            body = Get<FrameworkElement>("Body");
            ghost = Get<Image>("Ghost");
            details = Get<Border>("Details");
            scroller = Get<ScrollViewer>("Scroller");
            progress = Get<ProgressBar>("Progress");
            scan = Get<Button>("Scan");
            BuildNav(Get<StackPanel>("Nav"));
            scan.Click += delegate { Scan(settings.CloseWindowsSettings); };
            window.SourceInitialized += delegate { ApplyTheme(); };
            UserPreferenceChangedEventHandler themeChanged = delegate { window.Dispatcher.BeginInvoke(new Action(ApplyTheme)); };
            SystemEvents.UserPreferenceChanged += themeChanged;
            window.Closed += delegate { SystemEvents.UserPreferenceChanged -= themeChanged; };
            window.ContentRendered += delegate { if (settings.ScanOnOpen) Scan(settings.CloseWindowsSettings); };
            status.Text = "Not scanned yet";
            scan.Content = "Scan this PC";
            nav[PageName.Overview].IsChecked = true;
        }

        T Get<T>(string name) where T : class { return (T)window.FindName(name); }

        void GoTo(PageName target, bool flagged = false)
        {
            goingToFlagged = flagged;
            if (nav[target].IsChecked == true) Arrive(target); else nav[target].IsChecked = true;
        }

        void Arrive(PageName target)
        {
            current = target;
            onlyFlagged = goingToFlagged;
            goingToFlagged = picking = false;
            CloseDetails();
            Show(true);
        }

        /// <summary>Moving to another page slides a little. Changing what a page shows only fades.</summary>
        void Show(bool moving = false)
        {
            Photograph();
            head.Children.Clear();
            page.Children.Clear();
            openRow = null;
            scroller.ScrollToTop();
            bool results = current != PageName.Rules && current != PageName.Settings;
            // Pages with results show their own, larger bar during a scan
            progress.Visibility = scanning && !results ? Visibility.Visible : Visibility.Collapsed;
            UpdateNav();
            if (current == PageName.Overview) ShowOverview();
            else if (current == PageName.Rules) ShowRules();
            else if (current == PageName.Settings) ShowSettings();
            else ShowApps();
            // Starts once the old page is mostly gone, so their text never overlaps
            Animate(body, UIElement.OpacityProperty, 0, 1, 180, null, 60);
            if (moving) Animate(page.RenderTransform, TranslateTransform.YProperty, 14, 0, 260, null, 60);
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
            double[] ends = { 0.08, 0.36, 0.64, 0.92, 0.98, 1 };
            Animate(progress, System.Windows.Controls.Primitives.RangeBase.ValueProperty, progress.Value, ends[next], next == 5 ? 220 : 2600);
            status.Text = StepName;
            UpdateSteps();
        }

        string StepName { get { return step == 0 ? "Getting ready" : step <= 3 ? "Reading " + Name(Permissions[step - 1]) + " history" : "Adding app details"; } }

        void Save()
        {
            try { settings.Save(settingsPath); }
            catch (IOException e) { status.Text = "Your settings couldn't be saved: " + e.Message; }
            catch (UnauthorizedAccessException e) { status.Text = "Your settings couldn't be saved: " + e.Message; }
        }

        async void Scan(bool closeWindowsSettings)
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
            if (current == PageName.Rules || current == PageName.Settings) progress.Visibility = Visibility.Visible;
            else { CloseDetails(); Show(); }
            try
            {
                result = await Task.Run(() => Read(closeWindowsSettings));
                Reach(5);
                await Task.Delay(260);
                status.Text = "Scanned at " + DateTime.Now.ToString("t", CultureInfo.CurrentCulture);
            }
            catch (SettingsOpenException) { windowsSettingsOpen = true; failure = "The scanner needs to open it fresh."; }
            catch (ScanException e) { failure = e.Message; }
            catch (Exception e) { failure = "Something unexpected went wrong: " + e.Message; }
            if (failure != null) { result = null; status.Text = "The last scan didn't finish."; }
            scanning = false;
            progress.Visibility = Visibility.Collapsed;
            scan.IsEnabled = true;
            scan.Content = "Scan again";
            // Don't pull the page out from under someone who is changing rules or settings
            if (current == PageName.Rules || current == PageName.Settings) UpdateNav(); else Show();
            window.Activate();
        }

        /// <summary>One scan reads everything Windows still has, so changing the period never needs another.</summary>
        ScanResult Read(bool closeWindowsSettings)
        {
            List<PermissionReport> reports = SettingsReader.ReadAll(closeWindowsSettings, p => window.Dispatcher.BeginInvoke(new Action(() => Reach(Array.IndexOf(Permissions, p) + 1))));
            window.Dispatcher.BeginInvoke(new Action(() => Reach(4)));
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
            // The sidebar and window frame keep the same family of colour in both themes
            string side = dark ? "#2A112C" : "#3F0E40";
            Color("Side", side);
            Color("SideHover", dark ? "#43244A" : "#5B2B5D");
            Color("SideActive", dark ? "#6D4474" : "#F7EBFA");
            Color("SideActiveInk", dark ? "#FFFFFF" : "#39063A");
            Color("SideInk", "#EBDDEC");
            Color("SideQuiet", "#C3AEC5");
            Color("Panel", dark ? "#1A1D21" : "#FFFFFF");
            Color("Hover", dark ? "#23262A" : "#F7F7F8");
            Color("Inset", dark ? "#2C2F34" : "#F0EFF1");
            Color("Line", dark ? "#303338" : "#E6E5E7");
            Color("Edge", dark ? "#4B4F55" : "#CBC9CC");
            Color("Scroll", dark ? "#7C8087" : "#868287");
            Color("Ink", dark ? "#EAEAEB" : "#1D1C1D");
            Color("Quiet", dark ? "#ABACAF" : "#616061");
            Color("Accent", dark ? "#4CC79A" : "#00704F");
            Color("Fill", "#007A5A");
            Color("Tint", dark ? "#163B30" : "#E2F2EC");
            Color("Tab", dark ? "#D3A6D8" : "#611F69");
            Color("Warn", dark ? "#F0B94A" : "#8A5200");
            Color("WarnTint", dark ? "#3B2F16" : "#FCF1D6");
            IntPtr handle = new WindowInteropHelper(window).Handle;
            int frame = ColorRef(side), frameInk = 0xFFFFFF;
            Native.DwmSetWindowAttribute(handle, 35 /* title bar, Windows 11 only */, ref frame, 4);
            Native.DwmSetWindowAttribute(handle, 36 /* its text */, ref frameInk, 4);
            int on = 1;
            Native.DwmSetWindowAttribute(handle, 20 /* light buttons, as the title bar is dark in both */, ref on, 4);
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
