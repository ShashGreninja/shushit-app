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
using System.Windows.Media.Imaging;
using Microsoft.Win32;

[assembly: AssemblyTitle("Privacy Scanner")]
[assembly: AssemblyVersion("0.4.0.0")]

namespace PrivacyScanner
{
    /// <summary>The window itself: scanning, saving choices, moving between pages and colours. Pages.cs draws the pages.</summary>
    sealed partial class MainWindow
    {
        static readonly Permission[] Permissions = { Permission.Microphone, Permission.Camera, Permission.Location };
        enum PageName { Overview, Apps, Rules, Settings }

        sealed class ScanResult
        {
            public List<PermissionReport> Reports;
            public List<AppRow> Rows;
            public Dictionary<AppRow, BitmapSource> Icons;
        }

        readonly Window window;
        readonly TextBlock status;
        readonly StackPanel page;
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
        bool windowsSettingsOpen;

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
            page = Get<StackPanel>("Page");
            scroller = Get<ScrollViewer>("Scroller");
            progress = Get<ProgressBar>("Progress");
            scan = Get<Button>("Scan");
            foreach (PageName p in Enum.GetValues(typeof(PageName)))
            {
                PageName target = p;
                nav[p] = Get<RadioButton>("Nav" + p);
                nav[p].Checked += delegate { current = target; onlyFlagged = picking = false; only = null; Show(); };
            }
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

        void GoTo(PageName target)
        {
            if (nav[target].IsChecked == true) { current = target; Show(); } else nav[target].IsChecked = true;
        }

        void Show()
        {
            page.Children.Clear();
            scroller.ScrollToTop();
            if (current == PageName.Overview) ShowOverview();
            else if (current == PageName.Apps) ShowApps();
            else if (current == PageName.Rules) ShowRules();
            else ShowSettings();
        }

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
            progress.Value = 0;
            progress.Visibility = Visibility.Visible;
            status.Text = "Getting ready";
            failure = null;
            windowsSettingsOpen = false;
            if (result == null) Show();
            try
            {
                result = await Task.Run(() => Read(closeWindowsSettings));
                status.Text = "Scanned at " + DateTime.Now.ToString("t", CultureInfo.CurrentCulture) + ". Nothing was changed, and nothing left this PC.";
            }
            catch (SettingsOpenException) { windowsSettingsOpen = true; failure = "Windows Settings is open, and the scanner needs to open it fresh."; }
            catch (ScanException e) { failure = e.Message; }
            catch (Exception e) { failure = "Something unexpected went wrong: " + e.Message; }
            if (failure != null) { result = null; status.Text = "The last scan didn't finish."; }
            progress.Visibility = Visibility.Collapsed;
            scan.IsEnabled = true;
            scan.Content = "Scan again";
            // Don't pull the page out from under someone who is changing rules or settings
            if (current == PageName.Overview || current == PageName.Apps) Show();
            window.Activate();
        }

        /// <summary>One scan reads everything Windows still has, so changing the period never needs another.</summary>
        ScanResult Read(bool closeWindowsSettings)
        {
            List<PermissionReport> reports = SettingsReader.ReadAll(closeWindowsSettings, p => window.Dispatcher.BeginInvoke(new Action(() =>
            {
                progress.Value = Array.IndexOf(Permissions, p) + 0.5;
                status.Text = "Reading " + Name(p) + " history. Hold off typing for about six seconds.";
            })));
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
            Color("Side", dark ? "#181A1A" : "#E9EDEB");
            Color("Panel", dark ? "#1F2222" : "#F6F8F7");
            Color("Card", dark ? "#282B2B" : "#FFFFFF");
            Color("Inset", dark ? "#343939" : "#EAEFED");
            Color("Selected", dark ? "#313535" : "#D9E1DE");
            Color("Chosen", dark ? "#4A5150" : "#FFFFFF");
            Color("Line", dark ? "#363B3B" : "#D9E0DD");
            Color("Scroll", dark ? "#66706E" : "#8C9A96");
            Color("Ink", dark ? "#F2F5F4" : "#17211F");
            Color("Quiet", dark ? "#A9B2B0" : "#54625E");
            Color("Accent", dark ? "#8AD6C8" : "#0B7364");
            Color("Warn", dark ? "#F2B862" : "#925400");
            Color("Hero", dark ? "#0F3F39" : "#0E4A42");
            Color("HeroInk", "#F1FAF8");
            Color("HeroQuiet", "#A9D8CF");
            int on = dark ? 1 : 0;
            Native.DwmSetWindowAttribute(new WindowInteropHelper(window).Handle, 20 /* dark title bar */, ref on, 4);
        }

        void Color(string name, string value)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
            brush.Freeze();
            window.Resources[name] = brush;
        }
    }
}
