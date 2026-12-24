using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using Microsoft.Win32;

[assembly: AssemblyTitle("Privacy Scanner")]
[assembly: AssemblyVersion("0.1.0.0")]

namespace PrivacyScanner
{
    sealed class MainWindow
    {
        readonly Window window;
        readonly TextBlock title, status;
        readonly StackPanel list;
        readonly ScrollViewer scroller;
        readonly Button scan, openSettings;
        readonly Dictionary<Permission, RadioButton> tabs = new Dictionary<Permission, RadioButton>();
        readonly Dictionary<Permission, TextBlock> counts = new Dictionary<Permission, TextBlock>();
        List<PermissionReport> reports;
        Permission current = Permission.Microphone;

        [STAThread]
        static void Main()
        {
            var app = new Application();
            app.Run(new MainWindow().window);
        }

        MainWindow()
        {
            using (var xaml = Assembly.GetExecutingAssembly().GetManifestResourceStream("MainWindow.xaml"))
                window = (Window)XamlReader.Load(xaml);
            title = Get<TextBlock>("Title");
            status = Get<TextBlock>("Status");
            list = Get<StackPanel>("List");
            scroller = Get<ScrollViewer>("Scroller");
            scan = Get<Button>("Scan");
            openSettings = Get<Button>("OpenSettings");
            foreach (Permission p in Enum.GetValues(typeof(Permission)))
            {
                Permission permission = p;
                tabs[p] = Get<RadioButton>(p + "Tab");
                counts[p] = Get<TextBlock>(p + "Count");
                tabs[p].Checked += delegate { current = permission; Show(); };
            }
            scan.Click += delegate { Scan(); };
            openSettings.Click += delegate { Process.Start(new ProcessStartInfo(SettingsReader.PageFor(current)) { UseShellExecute = true }); };
            window.SourceInitialized += delegate { ApplyTheme(); };
            UserPreferenceChangedEventHandler themeChanged = delegate { window.Dispatcher.BeginInvoke(new Action(ApplyTheme)); };
            SystemEvents.UserPreferenceChanged += themeChanged;
            window.Closed += delegate { SystemEvents.UserPreferenceChanged -= themeChanged; };
            window.ContentRendered += delegate { Scan(); };
            tabs[Permission.Microphone].IsChecked = true;
        }

        T Get<T>(string name) where T : class { return (T)window.FindName(name); }

        async void Scan()
        {
            if (!scan.IsEnabled) return;
            SetBusy(true);
            title.Text = "Scanning this PC";
            try
            {
                List<PermissionReport> found = await Task.Run(() => SettingsReader.ReadAll(p =>
                    window.Dispatcher.BeginInvoke(new Action(() => status.Text = "Reading " + p.ToString().ToLowerInvariant() + " history. Hold off typing for a few seconds."))));
                reports = found;
                int apps = reports.SelectMany(r => r.Apps).Where(a => a.HasBeenUsed).Select(a => a.Name).Distinct().Count();
                title.Text = apps == 0 ? "No app has used your mic, camera or location"
                    : Wording.Count(apps, "app has", "apps have") + " used your mic, camera or location";
                status.Text = "Scanned at " + DateTime.Now.ToString("t", CultureInfo.CurrentCulture) + ". Nothing was changed, and nothing left this PC.";
            }
            catch (ScanException e) { Fail(e.Message); }
            catch (Exception e) { Fail("Something unexpected went wrong: " + e.Message); }
            SetBusy(false);
            Show();
            window.Activate();
        }

        void Fail(string message)
        {
            reports = null;
            title.Text = "The scan didn't finish";
            status.Text = message;
        }

        void SetBusy(bool busy)
        {
            scan.IsEnabled = openSettings.IsEnabled = !busy;
            foreach (RadioButton tab in tabs.Values) tab.IsEnabled = !busy;
            list.Opacity = busy ? 0.4 : 1;
        }

        void Show()
        {
            list.Children.Clear();
            scroller.ScrollToTop();
            foreach (Permission p in counts.Keys)
            {
                PermissionReport r = reports == null ? null : reports.First(x => x.Permission == p);
                counts[p].Text = r == null ? " " : r.UsedCount == 0 ? "Not used" : "Used by " + Wording.Count(r.UsedCount, "app", "apps");
            }
            if (reports == null) return;
            PermissionReport report = reports.First(r => r.Permission == current);
            string thing = current == Permission.Microphone ? "microphone" : current == Permission.Camera ? "camera" : "location";

            if (!report.AppsAllowed)
                Heading("Apps are blocked from your " + thing, "It's switched off in Windows. Anything below is from before.");

            List<AppUse> desktop = report.Desktop.ToList(), on = report.StoreOn.ToList(), off = report.StoreOff.ToList();
            Heading("Desktop programs", report.DesktopAllowed
                ? "One switch covers all of these, and it's on. Any desktop program can use your " + thing + ", listed or not."
                : "One switch covers all of these, and it's off.");
            if (desktop.Count == 0) Note("None have used it so far.");
            foreach (AppUse app in desktop) Row(app);

            Heading("Store apps that are allowed", on.Count == 0 ? "None. Each Store app has its own switch."
                : report.OnButUnusedCount == 0 ? "Each has its own switch, so you can turn them off one by one."
                : "Each has its own switch. " + Wording.Count(report.OnButUnusedCount, "app is", "apps are") + " allowed but " + (report.OnButUnusedCount == 1 ? "has" : "have") + " no recorded use.");
            foreach (AppUse app in on) Row(app);

            if (off.Count > 0)
            {
                Heading("Store apps that are switched off", string.Join(", ", off.Select(a => a.Name)));
                if (current == Permission.Location) Note("Newer versions of Windows may still give these apps an approximate location.");
            }
            if (desktop.Any(IsBrowser)) Heading("About browsers", "When a browser is listed, it was most likely a website you opened in it. Windows doesn't record which one.");
        }

        static bool IsBrowser(AppUse app)
        {
            string file = System.IO.Path.GetFileName(app.Id).ToLowerInvariant();
            return app.HasBeenUsed && new[] { "chrome.exe", "msedge.exe", "firefox.exe", "brave.exe", "opera.exe", "vivaldi.exe" }.Contains(file);
        }

        void Heading(string text, string detail)
        {
            var heading = new TextBlock { Text = text, FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 20, 0, 0), TextWrapping = TextWrapping.Wrap };
            AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level2);
            list.Children.Add(heading);
            Note(detail);
        }

        void Note(string text)
        {
            var note = new TextBlock { Text = text, Margin = new Thickness(0, 3, 0, 6), TextWrapping = TextWrapping.Wrap };
            note.SetResourceReference(TextBlock.ForegroundProperty, "Quiet");
            list.Children.Add(note);
        }

        void Row(AppUse app)
        {
            var row = new DockPanel { Margin = new Thickness(0, 7, 0, 4) };
            var when = new TextBlock { Text = Wording.When(app, DateTime.Now, CultureInfo.CurrentCulture), Margin = new Thickness(16, 0, 0, 0) };
            if (!app.HasBeenUsed) when.SetResourceReference(TextBlock.ForegroundProperty, "Quiet");
            if (app.LastUsed != null) when.ToolTip = app.LastUsed.Value.ToString("f", CultureInfo.CurrentCulture);
            DockPanel.SetDock(when, Dock.Right);
            row.Children.Add(when);
            var name = new TextBlock { Text = app.Name + (app.IsPartOfWindows ? " (part of Windows)" : ""), TextTrimming = TextTrimming.CharacterEllipsis, Padding = new Thickness(0, 0, 0, 3) };
            name.ToolTip = app.IsDesktop ? app.Id : app.Name;
            row.Children.Add(name);
            list.Children.Add(row);
        }

        void ApplyTheme()
        {
            object light = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
            bool dark = light is int && (int)light == 0;
            Color("Page", dark ? "#1C1F21" : "#F5F6F6");
            Color("Raised", dark ? "#2A2E31" : "#FFFFFF");
            Color("Hover", dark ? "#33383B" : "#E9ECED");
            Color("Line", dark ? "#3B4145" : "#D5DADC");
            Color("Ink", dark ? "#F1F3F3" : "#1A1E20");
            Color("Quiet", dark ? "#A9B1B5" : "#566066");
            Color("Accent", dark ? "#F2A65A" : "#B4560B");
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
