using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Microsoft.Win32;
using Path = System.IO.Path;

[assembly: AssemblyTitle("Privacy Scanner")]
[assembly: AssemblyVersion("0.2.0.0")]

namespace PrivacyScanner
{
    sealed class MainWindow
    {
        static readonly Permission[] Permissions = { Permission.Microphone, Permission.Camera, Permission.Location };

        sealed class ScanResult
        {
            public List<PermissionReport> Reports;
            public List<AppRow> Rows;
            public Dictionary<AppRow, BitmapSource> Icons;
        }

        readonly Window window;
        readonly TextBlock title, status, coverage;
        readonly StackPanel list;
        readonly ScrollViewer scroller;
        readonly ProgressBar progress;
        readonly Button scan;
        readonly Dictionary<Period, RadioButton> periods = new Dictionary<Period, RadioButton>();
        readonly Dictionary<Permission, ToggleButton> columns = new Dictionary<Permission, ToggleButton>();
        readonly Dictionary<Permission, TextBlock> counts = new Dictionary<Permission, TextBlock>();
        ScanResult result;
        Period period = Period.Week;
        Permission? only;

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
            coverage = Get<TextBlock>("Coverage");
            list = Get<StackPanel>("List");
            scroller = Get<ScrollViewer>("Scroller");
            progress = Get<ProgressBar>("Progress");
            scan = Get<Button>("Scan");
            foreach (Period p in Enum.GetValues(typeof(Period)))
            {
                Period choice = p;
                periods[p] = Get<RadioButton>("Period" + p);
                periods[p].IsChecked = p == period;
                periods[p].Checked += delegate { period = choice; Show(); };
            }
            foreach (Permission p in Permissions)
            {
                Permission permission = p;
                columns[p] = Get<ToggleButton>(p + "Column");
                counts[p] = Get<TextBlock>(p + "Count");
                // Not Click, which screen readers don't raise
                columns[p].Checked += delegate { if (only != permission) { only = permission; Show(); } };
                columns[p].Unchecked += delegate { if (only == permission) { only = null; Show(); } };
            }
            scan.Click += delegate { Scan(); };
            window.SourceInitialized += delegate { ApplyTheme(); };
            UserPreferenceChangedEventHandler themeChanged = delegate { window.Dispatcher.BeginInvoke(new Action(ApplyTheme)); };
            SystemEvents.UserPreferenceChanged += themeChanged;
            window.Closed += delegate { SystemEvents.UserPreferenceChanged -= themeChanged; };
            window.ContentRendered += delegate { Scan(); };
        }

        T Get<T>(string name) where T : class { return (T)window.FindName(name); }

        async void Scan()
        {
            if (!scan.IsEnabled) return;
            SetBusy(true);
            title.Text = "Scanning this PC";
            string failure = null;
            try
            {
                result = await Task.Run(() => Read());
                status.Text = "Scanned at " + DateTime.Now.ToString("t", CultureInfo.CurrentCulture) + ". Nothing was changed, and nothing left this PC.";
            }
            catch (ScanException e) { failure = e.Message; }
            catch (Exception e) { failure = "Something unexpected went wrong: " + e.Message; }
            if (failure != null) result = null;
            SetBusy(false);
            Show();
            if (failure != null) { title.Text = "The scan didn't finish"; status.Text = failure; }
            window.Activate();
        }

        /// <summary>One scan reads everything Windows still has, so changing the period never needs another.</summary>
        ScanResult Read()
        {
            List<PermissionReport> reports = SettingsReader.ReadAll(p => window.Dispatcher.BeginInvoke(new Action(() =>
            {
                progress.Value = Array.IndexOf(Permissions, p) + 0.5;
                status.Text = "Reading " + Name(p) + " history. Hold off typing for about six seconds.";
            })));
            List<AppRow> rows = AppTable.Build(reports, OlderRecords.Read(), ProgramInfo.NameOf);
            var icons = new Dictionary<AppRow, BitmapSource>();
            foreach (AppRow row in rows)
            {
                row.Owner = ProgramInfo.OwnerOf(row);
                icons[row] = AppIcon.For(row);
            }
            return new ScanResult { Reports = reports, Rows = rows, Icons = icons };
        }

        void SetBusy(bool busy)
        {
            scan.IsEnabled = !busy;
            foreach (Control c in periods.Values.Cast<Control>().Concat(columns.Values)) c.IsEnabled = !busy;
            progress.Value = 0;
            progress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            list.Opacity = busy ? 0.35 : 1;
            list.IsEnabled = !busy;
        }

        void Show()
        {
            list.Children.Clear();
            scroller.ScrollToTop();
            foreach (Permission p in Permissions) { columns[p].IsChecked = only == p; counts[p].Text = " "; }
            coverage.Text = "";
            if (result == null) return;

            DateTime now = DateTime.Now, cutoff = AppTable.Cutoff(period, now);
            foreach (Permission p in Permissions)
                counts[p].Text = Wording.Count(result.Rows.Count(r => UsedSince(r, p, cutoff)), "app", "apps");

            List<AppRow> used = result.Rows.Where(r => only == null ? r.UsedSince(cutoff) : UsedSince(r, only.Value, cutoff)).ToList();
            string thing = only == null ? "mic, camera or location" : Name(only.Value);
            string span = period == Period.Week ? " in the last 7 days" : period == Period.Month ? " in the last 30 days" : period == Period.Year ? " in the last year" : "";
            title.Text = (used.Count == 0 ? "No app" : Wording.Count(used.Count, "app", "apps")) + " used your " + thing + span;
            coverage.Text = Coverage(cutoff);

            foreach (AppRow row in used) AddRow(row, cutoff, now);

            List<AppRow> unused = result.Rows.Where(r => !r.IsDesktop && !used.Contains(r)
                && r.Uses.Any(u => u.Value.On == true && (only == null || u.Key == only))).ToList();
            if (unused.Count > 0)
            {
                Heading("Allowed, but not used" + (period == Period.All ? "" : span),
                    "These still have permission. If you don't need one of them to, switch it off.");
                foreach (AppRow row in unused) AddRow(row, cutoff, now);
            }

            Heading("Good to know", null);
            string[] on = result.Reports.Where(r => r.DesktopAllowed).Select(r => Name(r.Permission)).ToArray();
            Note(on.Length == 0 ? "Desktop programs are blocked from your mic, camera and location."
                : "Desktop programs, like browsers and games, share one switch per permission. It's on for your " + Join(on) + ", so any of them can use it, listed here or not.");
            foreach (PermissionReport r in result.Reports.Where(r => !r.AppsAllowed))
                Note("Your " + Name(r.Permission) + " is switched off for all apps in Windows.");
            Note("Switching off location only hides your precise position on newer versions of Windows. Apps may still get an approximate one.");
        }

        string Coverage(DateTime cutoff)
        {
            const string meaning = "Times show each app's latest use.";
            DateTime? oldest = AppTable.Oldest(result.Rows);
            if (oldest == null || oldest < cutoff || period == Period.Week || period == Period.Month) return meaning;
            return meaning + " The oldest one Windows still has is from " + oldest.Value.ToString("d MMM yyyy", CultureInfo.CurrentCulture) + ".";
        }

        static bool UsedSince(AppRow row, Permission p, DateTime cutoff)
        {
            Use use;
            return row.Uses.TryGetValue(p, out use) && use.Since(cutoff);
        }

        static string Name(Permission p) { return p.ToString().ToLowerInvariant(); }

        static string Join(string[] names)
        {
            return names.Length == 1 ? names[0] : string.Join(", ", names.Take(names.Length - 1)) + " and " + names.Last();
        }

        void Heading(string text, string detail)
        {
            var heading = new TextBlock { Text = text, FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 28, 0, 4), TextWrapping = TextWrapping.Wrap };
            AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level2);
            list.Children.Add(heading);
            if (detail != null) Note(detail);
        }

        void Note(string text)
        {
            TextBlock note = Quiet(text);
            note.Margin = new Thickness(0, 0, 0, 6);
            note.MaxWidth = 640;
            note.HorizontalAlignment = HorizontalAlignment.Left;
            list.Children.Add(note);
        }

        static TextBlock Quiet(string text)
        {
            var t = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
            t.SetResourceReference(TextBlock.ForegroundProperty, "Quiet");
            return t;
        }

        void AddRow(AppRow app, DateTime cutoff, DateTime now)
        {
            var grid = new Grid { MinHeight = 56 };
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            foreach (int width in new[] { 140, 140, 140, 40 }) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width) });

            var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 6, 16, 6) };
            names.Children.Add(new TextBlock { Text = app.Name, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = app.Name });
            if (app.Owner != null)
            {
                TextBlock owner = Quiet(app.Owner == "Windows" ? "Part of Windows" : "Installed with " + app.Owner);
                owner.FontSize = 12;
                owner.TextWrapping = TextWrapping.NoWrap;
                owner.TextTrimming = TextTrimming.CharacterEllipsis;
                names.Children.Add(owner);
            }
            var first = new DockPanel();
            FrameworkElement icon = Icon(app);
            DockPanel.SetDock(icon, Dock.Left);
            first.Children.Add(icon);
            first.Children.Add(names);
            grid.Children.Add(first);

            for (int i = 0; i < Permissions.Length; i++)
            {
                FrameworkElement cell = Cell(app, Permissions[i], cutoff, now);
                if (cell == null) continue;
                Grid.SetColumn(cell, i + 1);
                grid.Children.Add(cell);
            }

            var holder = new StackPanel();
            var help = new ToggleButton { Style = (Style)window.FindResource("Help"), ToolTip = "What is this?", HorizontalAlignment = HorizontalAlignment.Right };
            AutomationProperties.SetName(help, "What is " + app.Name + "?");
            Grid.SetColumn(help, 4);
            grid.Children.Add(help);
            holder.Children.Add(grid);
            help.Checked += async delegate
            {
                ProgramDetails details = await Task.Run(() => ProgramInfo.Describe(app));
                if (help.IsChecked == true && holder.Children.Count == 1) { holder.Children.Add(Explain(app, details)); holder.BringIntoView(); }
            };
            help.Unchecked += delegate { if (holder.Children.Count > 1) holder.Children.RemoveAt(1); };

            var line = new Border { BorderThickness = new Thickness(0, 0, 0, 1), Child = holder };
            line.SetResourceReference(Border.BorderBrushProperty, "Line");
            list.Children.Add(line);
        }

        FrameworkElement Icon(AppRow app)
        {
            BitmapSource image = result.Icons[app];
            if (image != null)
            {
                var picture = new Image { Source = image, Width = 28, Height = 28, VerticalAlignment = VerticalAlignment.Center };
                RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
                return picture;
            }
            // No icon usually means the app is gone, so its initial stands in
            var letter = Quiet(app.Name.Substring(0, 1).ToUpper(CultureInfo.CurrentCulture));
            letter.HorizontalAlignment = HorizontalAlignment.Center;
            letter.VerticalAlignment = VerticalAlignment.Center;
            var tile = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(6), VerticalAlignment = VerticalAlignment.Center, Child = letter };
            tile.SetResourceReference(Border.BackgroundProperty, "Inset");
            return tile;
        }

        /// <summary>A light that's on for use in the chosen period, and off for anything older.</summary>
        static FrameworkElement Cell(AppRow app, Permission permission, DateTime cutoff, DateTime now)
        {
            Use use;
            if (!app.Uses.TryGetValue(permission, out use)) return null;
            if (!use.Happened)
            {
                if (app.IsDesktop || use.On == null) return null;
                TextBlock state = Quiet(use.On == true ? "Allowed" : "Off");
                state.Margin = new Thickness(16, 0, 0, 0);
                state.VerticalAlignment = VerticalAlignment.Center;
                return state;
            }
            bool recent = use.Since(cutoff);
            var dot = new Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            if (recent) dot.SetResourceReference(Shape.FillProperty, "Accent");
            else { dot.StrokeThickness = 1.5; dot.SetResourceReference(Shape.StrokeProperty, "Scroll"); }
            var when = new TextBlock { Text = Wording.When(use, now, CultureInfo.CurrentCulture), FontSize = 13 };
            if (!recent) when.SetResourceReference(TextBlock.ForegroundProperty, "Quiet");
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(when);
            if (!app.IsDesktop && use.On == false) { TextBlock off = Quiet("Off now"); off.FontSize = 12; text.Children.Add(off); }
            var cell = new StackPanel { Orientation = Orientation.Horizontal, Background = Brushes.Transparent };
            if (use.Last != null) cell.ToolTip = use.Last.Value.ToString("f", CultureInfo.CurrentCulture);
            cell.Children.Add(dot);
            cell.Children.Add(text);
            return cell;
        }

        FrameworkElement Explain(AppRow app, ProgramDetails d)
        {
            var body = new StackPanel();
            Fact(body, "What it is", d.What ?? "This scanner doesn't know this app yet. The details below and a web search can help.");
            Fact(body, "Made by", d.MadeBy);
            Permission[] used = Permissions.Where(p => app.Uses.ContainsKey(p) && app.Uses[p].Happened).ToArray();
            foreach (Permission p in used)
            {
                string reason;
                if (d.Known == null) reason = "Would you expect this app to use your " + Name(p) + "? If not, look it up.";
                else if (!d.Known.Reasons.TryGetValue(p, out reason)) reason = "There's no obvious reason for this one. It's worth checking.";
                Fact(body, "Why " + Name(p) + "?", reason);
            }
            if (app.IsDesktop) Fact(body, "Where it is", d.Where);

            var buttons = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            AddButton(buttons, "Search the web", () => Open("https://duckduckgo.com/?q=" + Uri.EscapeDataString(d.Query)));
            if (app.IsDesktop && File.Exists(app.Id)) AddButton(buttons, "Show the file", () => Process.Start("explorer.exe", "/select,\"" + app.Id + "\""));
            foreach (Permission p in Permissions.Where(p => used.Contains(p) || (app.Uses.ContainsKey(p) && app.Uses[p].On == true && !app.IsDesktop)))
            {
                Permission permission = p;
                AddButton(buttons, "Open " + Name(p) + " settings", () => Open(SettingsReader.PageFor(permission)));
            }
            body.Children.Add(buttons);
            TextBlock privacy = Quiet("Searching opens your browser and sends only these words to DuckDuckGo: " + d.Query);
            privacy.FontSize = 12;
            body.Children.Add(privacy);

            var panel = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(18, 14, 18, 14), Margin = new Thickness(40, 0, 0, 14), Child = body };
            panel.SetResourceReference(Border.BackgroundProperty, "Inset");
            return panel;
        }

        static void Fact(Panel body, string label, string text)
        {
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            TextBlock name = Quiet(label);
            name.Width = 130;
            DockPanel.SetDock(name, Dock.Left);
            row.Children.Add(name);
            row.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap });
            body.Children.Add(row);
        }

        void AddButton(Panel panel, string text, Action action)
        {
            var b = new Button { Content = text, FontSize = 13, Padding = new Thickness(12, 5, 12, 6), Margin = new Thickness(0, 0, 8, 8) };
            b.Click += delegate
            {
                try { action(); }
                catch (System.ComponentModel.Win32Exception e) { status.Text = "Windows couldn't open that: " + e.Message; }
            };
            panel.Children.Add(b);
        }

        static void Open(string address) { Process.Start(new ProcessStartInfo(address) { UseShellExecute = true }); }

        void ApplyTheme()
        {
            object light = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
            bool dark = light is int && (int)light == 0;
            Color("Page", dark ? "#131A26" : "#E9EDF2");
            Color("Surface", dark ? "#1B2433" : "#FBFCFD");
            Color("Inset", dark ? "#242F42" : "#EEF2F6");
            Color("Hover", dark ? "#2B384D" : "#E1E7EE");
            Color("Line", dark ? "#2F3C51" : "#D5DCE5");
            Color("Scroll", dark ? "#5A6A84" : "#8D9AAD");
            Color("Ink", dark ? "#EDF1F7" : "#152033");
            Color("Quiet", dark ? "#A3B0C4" : "#526076");
            Color("Accent", dark ? "#53D3A0" : "#0B7A5B");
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
