using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Shushit
{
    /// <summary>What each page shows. Pieces.cs has the parts they are all built from.</summary>
    sealed partial class MainWindow
    {
        const double DetailsWidth = 350;

        static readonly Dictionary<Permission, string> Glyphs = new Dictionary<Permission, string> {
            { Permission.Microphone, "\uE720" }, { Permission.Camera, "\uE722" }, { Permission.Location, "\uE707" }, { Permission.Screen, "\uE7F4" } };
        static readonly Dictionary<Period, string> PeriodNames = new Dictionary<Period, string> {
            { Period.Week, "7 days" }, { Period.Month, "30 days" }, { Period.Year, "1 year" }, { Period.All, "All time" } };
        static readonly Dictionary<Preset, string> PresetNotes = new Dictionary<Preset, string> {
            { Preset.Relaxed, "Flags only unrecognised apps, and games using more than your mic." },
            { Preset.Balanced, "Flags anything unusual for that kind of app." },
            { Preset.Strict, "Expects only the basics, like the mic for calls." },
            { Preset.Custom, "Your own mix." } };
        static readonly Dictionary<Category, string[]> CategoryNames = new Dictionary<Category, string[]> {
            { Category.Browser, new[] { "Browsers", "Chrome, Edge, Firefox" } },
            { Category.Calls, new[] { "Calls and messages", "Zoom, Teams, WhatsApp" } },
            { Category.Recording, new[] { "Recording and dictation", "OBS, Wispr Flow, Camera" } },
            { Category.Assistant, new[] { "AI assistants", "ChatGPT, Claude" } },
            { Category.Developer, new[] { "Developer tools", "Docker, VS Code, PowerShell" } },
            { Category.Exam, new[] { "Exams and interviews", "Safe Exam Browser, HackerRank" } },
            { Category.Game, new[] { "Games", "Steam, Xbox, Rocket League" } },
            { Category.Windows, new[] { "Parts of Windows", "Weather, Windows Settings" } },
            { Category.Other, new[] { "Other known apps", "Spotify, Whiteboard" } },
            { Category.Helper, new[] { "Shared helpers", "COM Surrogate, WebView2" } },
            { Category.Unknown, new[] { "Unrecognised apps", "Everything else" } } };

        bool onlyFlagged, goingToFlagged, picking;
        /// <summary>True on the rules table that opens from Access. The Store version has a Rules page instead.</summary>
        bool tuning, goingToTune;
        /// <summary>Where the arrow beside the title leads. It only shows when there is somewhere to go.</summary>
        Action goBack, goingBack;
        Button back;
        /// <summary>The app whose details open as soon as its page is there.</summary>
        string openNext;
        Permission? only, goingTo;
        string openApp;
        ToggleButton openRow;
        TextBlock appsBadge;
        /// <summary>The one thing on a page that fills the window exactly, if there is one.</summary>
        FrameworkElement overview;
        /// <summary>The room it leaves for whatever is above or below it.</summary>
        double beside;

        // ---------------------------------------------------------------- Header

        void BuildNav(StackPanel list)
        {
            NavItem(list, PageName.Home, "\uE80F", null);
            appsBadge = Text(null, S, "OnBright");
            NavItem(list, PageName.Apps, "\uE71D", Pill(appsBadge, "Hot", 7));
#if !STORE
            NavItem(list, PageName.Websites, "\uE774", null);
            NavItem(list, PageName.Access, "\uE72E", null);
#else
            NavItem(list, PageName.Rules, "\uE9D5", null);
#endif
            NavItem(list, PageName.Settings, "\uE713", null);
            back = Get<Button>("Back");
            back.Click += delegate { if (goBack != null) goBack(); };
        }

        void NavItem(Panel list, PageName target, string glyph, FrameworkElement end)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new TextBlock { Style = (Style)window.FindResource("Glyph"), Text = glyph, Margin = new Thickness(0, 0, 8, 0) });
            row.Children.Add(Middle(new TextBlock { Text = target.ToString() }));
            if (end != null) { end.Margin = new Thickness(8, 0, -6, 0); row.Children.Add(end); }
            var item = new RadioButton { Style = (Style)window.FindResource("Seg"), GroupName = "Nav", Content = row };
            AutomationProperties.SetName(item, target.ToString());
            Id(item, "Nav" + target);
            item.Checked += delegate { Arrive(target); };
            // Pressing Access again leaves its rules table
            item.Click += delegate { if (tuning && current == target) Arrive(target); };
            nav[target] = item;
            list.Children.Add(item);
        }

        void BuildWindowButtons(Panel list)
        {
            WindowButton(list, "Minimise", "\uE921", () => SystemCommands.MinimizeWindow(window));
            Button size = WindowButton(list, "Maximise", "\uE922", () => { if (window.WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(window); else SystemCommands.MaximizeWindow(window); });
            WindowButton(list, "Close", "\uE8BB", () => SystemCommands.CloseWindow(window));
            window.StateChanged += delegate
            {
                bool full = window.WindowState == WindowState.Maximized;
                // Windows places the edges of a maximised window just off the screen
                root.Margin = new Thickness(full ? 7 : 0);
                ((TextBlock)size.Content).Text = full ? "\uE923" : "\uE922";
                AutomationProperties.SetName(size, full ? "Restore" : "Maximise");
            };
        }

        Button WindowButton(Panel list, string name, string glyph, Action action)
        {
            Button b = IconButton(glyph, name, action, "Window" + name);
            b.Width = 36;
            b.Background = Brushes.Transparent;
            b.BorderThickness = new Thickness(0);
            list.Children.Add(b);
            return b;
        }

        /// <summary>Keeps the number in the menu in step with the period and the rules.</summary>
        void UpdateNav()
        {
            int flagged = result == null ? 0 : Flagged(AppTable.Cutoff(period, DateTime.Now)).Count;
            appsBadge.Text = flagged.ToString();
            ((UIElement)appsBadge.Parent).Visibility = flagged > 0 ? Visibility.Visible : Visibility.Collapsed;
            AutomationProperties.SetName(nav[PageName.Apps], flagged > 0 ? "Apps, " + flagged + " to check" : "Apps");
        }

        void Header(string title, bool byPeriod, bool withoutScan = false)
        {
            pageTitle.Text = title;
            back.Visibility = goBack != null ? Visibility.Visible : Visibility.Collapsed;
            byPeriod = byPeriod && (withoutScan || !scanning && result != null);
            periods.Visibility = byPeriod ? Visibility.Visible : Visibility.Collapsed;
            if (byPeriod) periods.Child = Choices("Period", (Period[])Enum.GetValues(typeof(Period)), p => PeriodNames[p], p => p.ToString(), period, p => { period = p; CloseDetails(); Show(); });
        }

        // ---------------------------------------------------------------- Home

        void ShowHome()
        {
            Header("Home", true);
            if (NothingToShow()) return;
            DateTime now = DateTime.Now, cutoff = AppTable.Cutoff(period, now);
            List<AppRow> used = result.Rows.Where(r => r.UsedSince(cutoff)).ToList(), flagged = Flagged(cutoff);
            List<LastUse> uses = Insights.Uses(result.Rows, cutoff, now);

            Grid board = Split("*", "Auto,10,112,10,*");
            board.RowDefinitions[0].MinHeight = 190;
#if STORE
            Put(board, FindingCard(used, flagged), 0, 0);
#else
            Grid top = Split("*,10,*", "*");
            Put(top, FindingCard(used, flagged), 0, 0);
            Put(top, ShushCard(), 2, 0);
            Put(board, top, 0, 0);
            // The list of apps for Shush mode opens over the cards below
            Panel.SetZIndex(top, 1);
#endif
            Grid totals = Split("*,10,*,10,*,10,*", "*");
            for (int i = 0; i < Permissions.Length; i++) Put(totals, PermissionTotal(Permissions[i], cutoff, flagged), i * 2, 0);
            Put(board, totals, 0, 2);
            List<Bucket> buckets = Insights.Timeline(uses, cutoff, now);
            Put(board, Card("Latest uses", Text(buckets[0].IsMonth ? "By month" : "By day", S, "Quiet"), new Timeline(buckets)), 0, 4);
            Fill(board, FoldHeight);

            Grid more = Split("*,40,1.25*,40,*", "320");
            Put(more, Bare(AllowedCard(cutoff)), 0, 0);
            Put(more, Bare(KindsCard(used)), 2, 0);
            Put(more, Bare(TimesCard(uses)), 4, 0);
            if (settings.MoreCharts) opened.Add("MoreCharts"); else opened.Remove("MoreCharts");
            Expander charts = Fold("MoreCharts", "More charts", null, more);
            charts.Expanded += delegate { settings.MoreCharts = true; Save(); };
            charts.Collapsed += delegate { settings.MoreCharts = false; Save(); };
            page.Children.Add(charts);
        }

        /// <summary>A closed fold, with the gap above it.</summary>
        const double FoldHeight = 64;

        /// <summary>A card without its box, for inside another one.</summary>
        static Border Bare(Border card) { card.Style = null; return card; }

        /// <summary>Makes one element as tall as the window allows, but never too small to read.</summary>
        void Fill(FrameworkElement one, double rest = 0)
        {
            beside = rest;
            page.Children.Add(overview = one);
            FitOverview();
        }

        void FitOverview() { if (overview != null) overview.Height = Math.Max(580, Math.Floor(scroller.ActualHeight)) - beside; }

        Button PermissionTotal(Permission p, DateTime cutoff, List<AppRow> flagged)
        {
            int count = result.Rows.Count(r => UsedSince(r, p, cutoff)), odd = flagged.Count(r => settings.IsWorthALook(r, p, cutoff));
            bool missing = IsMissing(p), off = !missing && result.Reports.Where(r => r.Permission == p).All(r => !r.AppsAllowed), quiet = missing || off || count == 0;
            var text = new DockPanel();
            var top = new DockPanel { VerticalAlignment = VerticalAlignment.Top };
            Side(text, top, Dock.Top);
            var line = new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,8 L8,0 M1.5,0 L8,0 L8,6.5"), StrokeThickness = 1.4, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            line.SetResourceReference(Shape.StrokeProperty, "Ink");
            var arrow = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Child = line };
            arrow.SetResourceReference(Border.BackgroundProperty, "Raised");
            arrow.SetResourceReference(Border.BorderBrushProperty, "Edge");
            Side(top, arrow, Dock.Right);
            Side(top, Glyph(Glyphs[p], "Quiet", M, new Thickness(0, 0, 8, 0)), Dock.Left);
            top.Children.Add(Middle(Text(p.ToString(), M, "Quiet")));

            var bottom = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, -6) };
            TextBlock number = Text(null, M, "Quiet");
            // A zero would say that nothing happened, when really nobody knows
            var big = new Run(missing ? "\u2013" : count.ToString()) { FontSize = XL };
            big.SetResourceReference(TextElement.ForegroundProperty, "Ink");
            number.Inlines.Add(big);
            if (!missing) number.Inlines.Add(new Run(count == 1 ? " app" : " apps"));
            Id(number, p + "Count");
            bottom.Children.Add(number);
            string state = missing ? "Not available" : off ? "Off" : count == 0 ? "Not used" : odd > 0 ? odd + " to check" : "Expected";
            if (quiet || odd > 0)
            {
                Border pill = Pill(Text(state, S, quiet ? "Quiet" : "OnBright"), quiet ? "Off" : "Hot", 9);
                pill.Margin = new Thickness(10, 4, 0, 0);
                bottom.Children.Add(pill);
            }
            text.Children.Add(bottom);

            var total = new Button { Style = (Style)window.FindResource("Tile"), Content = text };
            AutomationProperties.SetName(total, p + ", " + (missing ? "" : Wording.Count(count, "app", "apps") + ", ") + state);
            Id(total, p + "Total");
            total.Click += delegate { GoTo(PageName.Apps, false, p); };
            return total;
        }

        /// <summary>True when this version of Windows had no page to read for a permission.</summary>
        bool IsMissing(Permission p) { return result.Reports.All(r => r.Permission != p); }

        /// <summary>The answer to "is anything wrong?", with the apps behind it.</summary>
        Border FindingCard(List<AppRow> used, List<AppRow> flagged)
        {
            var body = new DockPanel();
            var words = new TextBlock { FontSize = L, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, LineHeight = 27 };
            string sentence;
            if (flagged.Count == 0) words.Text = sentence = used.Count == 0 ? "No app used your mic, camera, location or screen" + Span() + "." : "Nothing unusual. Every app did what your rules expect.";
            else
            {
                string rest = (flagged.Count == 1 ? " app" : " apps") + " did something your rules don't expect.";
                var count = new TextBlock { Text = flagged.Count.ToString(), FontSize = L, Foreground = Paint("#5B2BE0") };
                words.Inlines.Add(new InlineUIContainer(new Border { Background = Brushes.White, CornerRadius = new CornerRadius(13), Padding = new Thickness(10, 0, 10, 1), Child = count }) { BaselineAlignment = BaselineAlignment.Center });
                words.Inlines.Add(new Run(rest));
                sentence = flagged.Count + rest;
            }
            AutomationProperties.SetName(words, sentence);
            Id(words, "FlaggedCount");
            Side(body, words, Dock.Top);
            if (flagged.Count > 0)
            {
                string[] names = flagged.Select(a => a.Name).ToArray();
                var who = new TextBlock { Text = names.Length > 3 ? names[0] + ", " + names[1] + " and " + (names.Length - 2) + " more" : Wording.List(names), FontSize = M, Foreground = Paint("#D9FFFFFF"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
                Side(body, who, Dock.Top);
            }

            var foot = new DockPanel();
            Button review = Action(flagged.Count == 0 ? "See all apps" : "Review", () => GoTo(PageName.Apps, flagged.Count > 0), "Review");
            review.Style = (Style)window.FindResource("OnPrimary");
            Side(foot, review, Dock.Right);
            var icons = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (AppRow app in (flagged.Count == 0 ? used : flagged).Take(4))
            {
                FrameworkElement icon = Icon(app, 28);
                icon.Margin = new Thickness(0, 0, 8, 0);
                icons.Children.Add(icon);
            }
            foot.Children.Add(icons);
            body.Children.Add(foot);
            foot.VerticalAlignment = VerticalAlignment.Bottom;
            foot.Margin = new Thickness(0, 16, 0, 0);
            var card = new Border { Style = (Style)window.FindResource("CardBox"), BorderThickness = new Thickness(0), Child = body };
            card.SetResourceReference(Border.BackgroundProperty, "Primary");
            return card;
        }

        /// <summary>Access that apps with their own switch still have, against what they used. Windows has no such switch for each desktop app.</summary>
        Border AllowedCard(DateTime cutoff)
        {
            List<AppRow> unused = Unused(cutoff, null);
            int active = result.Rows.Count(r => !r.IsDesktop && r.Uses.Any(u => u.Value.On == true) && r.UsedSince(cutoff));
            var body = new DockPanel();
            string note = unused.Count == 0 ? "All of them have used their access."
                : unused[0].Name + (unused.Count == 1 ? " hasn't used its access." : " and " + (unused.Count - 1) + " more haven't used their access.");
            var box = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 8, 12, 9), Margin = new Thickness(0, 12, 0, 0), Child = Text(note, S, "Quiet") };
            box.SetResourceReference(Border.BackgroundProperty, "Raised");
            Side(body, box, Dock.Bottom);
            Grid pair = Split("*,12,*", "*");
            int most = Math.Max(active, unused.Count);
            Put(pair, Tower("Used", active, most, "Lime"), 0, 0);
            Put(pair, Tower("Unused", unused.Count, most, "Hot"), 2, 0);
            body.Children.Add(pair);
            return Card("Apps with their own switch", null, body);
        }

        static FrameworkElement Tower(string label, int value, int most, string colour)
        {
            var tower = new DockPanel();
            Side(tower, Text(value.ToString(), L, "Ink"), Dock.Top);
            TextBlock under = Text(label, S, "Quiet");
            under.Margin = new Thickness(0, 0, 0, 8);
            Side(tower, under, Dock.Top);
            tower.Children.Add(new Stack(value, most, colour, label));
            return tower;
        }

        Border TimesCard(List<LastUse> uses)
        {
            DayOfWeek first = CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
            var body = new DockPanel();
            var legend = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            string[] keys = { "Hatch", "None", "VioletDim", "One", "Violet", "Two or more" };
            for (int i = 0; i < keys.Length; i += 2)
            {
                legend.Children.Add(Swatch(keys[i]));
                TextBlock t = Text(keys[i + 1], S, "Quiet");
                t.Margin = new Thickness(7, 0, 16, 0);
                legend.Children.Add(t);
            }
            Side(body, legend, Dock.Top);

            int[] shares = Insights.Percentages(Insights.DayParts(uses));
            string[] names = { "Day", "Evening", "Night" }, colours = { "Violet", "Lime", "VioletDim" };
            Grid split = Split("*,*,*", "5"), words = Split("*,*,*", "Auto");
            for (int i = 0; i < 3; i++)
            {
                split.ColumnDefinitions[i].Width = new GridLength(uses.Count == 0 ? 1 : shares[i], GridUnitType.Star);
                var bar = new Border { CornerRadius = new CornerRadius(2.5), Margin = new Thickness(0, 0, i < 2 && shares[i] > 0 ? 3 : 0, 0) };
                bar.SetResourceReference(Border.BackgroundProperty, uses.Count == 0 ? "Off" : colours[i]);
                Put(split, bar, i, 0);
                var one = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
                one.Children.Add(Text(shares[i] + "%", M, "Ink"));
                var name = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 0, 0) };
                Border dot = Swatch(colours[i]);
                dot.Margin = new Thickness(0, 0, 7, 0);
                name.Children.Add(dot);
                name.Children.Add(Text(names[i], S, "Quiet"));
                one.Children.Add(name);
                Put(words, one, i, 0);
            }
            var foot = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };
            foot.Children.Add(split);
            foot.Children.Add(words);
            Side(body, foot, Dock.Bottom);
            body.Children.Add(new Heatmap(Insights.Week(uses, first), first));
            return Card("Time of day", null, body);
        }

        static Border Swatch(string colour)
        {
            var dot = new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(3), VerticalAlignment = VerticalAlignment.Center };
            dot.SetResourceReference(Border.BackgroundProperty, colour);
            return dot;
        }

        Border KindsCard(List<AppRow> used)
        {
            List<KeyValuePair<Category?, int>> kinds = Insights.Kinds(used, 6);
            string[] tints = { "Violet", "Lime", "VioletDim", "Ink", "VioletFaint", "Mark" };
            string[] colours = kinds.Select((k, i) => k.Key == Category.Unknown ? "Hatch" : tints[i]).ToArray();
            Grid body = Split("0.8*,24,*", "*");
            Put(body, new Ring(kinds.Select(k => k.Value).ToArray(), colours, used.Count == 1 ? "app" : "apps"), 0, 0);
            var legend = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            for (int i = 0; i < kinds.Count; i++)
            {
                var row = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
                Side(row, Swatch(colours[i]), Dock.Left);
                Side(row, Text(kinds[i].Value.ToString(), M, "Ink"), Dock.Right);
                TextBlock name = Text(kinds[i].Key == null ? "Other kinds" : CategoryNames[kinds[i].Key.Value][0], M, "Quiet");
                name.Margin = new Thickness(10, 0, 12, 0);
                Trim(name);
                row.Children.Add(name);
                legend.Children.Add(row);
            }
            Put(body, legend, 2, 0);
            return Card("Kinds of app", null, body);
        }

        // ---------------------------------------------------------------- Apps

        void ShowApps()
        {
            Header("Apps", true);
            if (NothingToShow()) return;
            DateTime now = DateTime.Now, cutoff = AppTable.Cutoff(period, now);
            List<AppRow> used = result.Rows.Where(r => only == null ? r.UsedSince(cutoff) : UsedSince(r, only.Value, cutoff)).ToList();
            List<AppRow> flagged = used.Where(r => Permissions.Any(p => (only == null || only == p) && settings.IsWorthALook(r, p, cutoff))).ToList();
            List<AppRow> shown = onlyFlagged ? flagged : used;

            var filters = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var which = new Permission?[] { null }.Concat(Permissions.Select(p => (Permission?)p)).ToArray();
            Side(filters, InBox(Choices("Filter", which, p => p == null ? "Everything" : p.ToString(), p => p == null ? "All" : p.ToString(), only, p => { only = p; CloseDetails(); Show(); })), Dock.Left);
            StackPanel both = Choices("Flagged", new[] { false, true }, f => f ? "To check  " + flagged.Count : "All  " + used.Count, f => f ? "Yes" : "No", onlyFlagged, f => { onlyFlagged = f; CloseDetails(); Show(); });
            AddKey((RadioButton)both.Children[1], "Hot");
            Border look = InBox(both);
            look.Margin = new Thickness(10, 0, 0, 0);
            Side(filters, look, Dock.Left);
            DateTime? oldest = AppTable.Oldest(result.Rows);
            TextBlock note = Middle(Text(only == Permission.Screen ? "Not every capture is logged." : oldest != null && oldest >= cutoff && (period == Period.Year || period == Period.All) ? "Since " + oldest.Value.ToString("d MMM yyyy", CultureInfo.CurrentCulture) : "", S, "Quiet"));
            note.HorizontalAlignment = HorizontalAlignment.Right;
            note.Margin = new Thickness(16, 0, 4, 0);
            Trim(note);
            Id(note, "Summary");
            filters.Children.Add(note);
            page.Children.Add(filters);

            var list = new StackPanel();
            list.Children.Add(AppHead());
            foreach (AppRow row in shown) list.Children.Add(AppLine(row, cutoff, now));
            if (shown.Count == 0)
            {
                TextBlock none = Text(only != null && IsMissing(only.Value) ? "This version of Windows doesn't log " + Doing(only.Value) + "." : onlyFlagged ? "Nothing to check here." : "No app used your " + (only == null ? "mic, camera, location or screen" : Name(only.Value)) + Span() + ".", M, "Quiet");
                none.Margin = new Thickness(0, 12, 0, 12);
                list.Children.Add(none);
            }
            page.Children.Add(Card(null, null, list));

            List<AppRow> unused = onlyFlagged ? new List<AppRow>() : Unused(cutoff, only).Where(r => !shown.Contains(r)).ToList();
            if (unused.Count == 0) return;
            var rest = new StackPanel();
            foreach (AppRow row in unused) rest.Children.Add(AppLine(row, cutoff, now));
            page.Children.Add(Fold("UnusedApps", "Allowed, but not used" + Span(), Wording.Count(unused.Count, "app", "apps"), rest));
        }

        List<AppRow> Unused(DateTime cutoff, Permission? which)
        {
            return result.Rows.Where(r => !r.IsDesktop && r.Uses.Any(u => u.Value.On == true && (which == null || u.Key == which)) && (which == null ? !r.UsedSince(cutoff) : !UsedSince(r, which.Value, cutoff))).ToList();
        }

        const string AppColumns = "*,112,112,112,112";

        static Grid AppHead()
        {
            Grid head = TableHead(AppColumns, "App");
            head.Margin = new Thickness(0, -2, 28, 0);
            return head;
        }

        ToggleButton AppLine(AppRow app, DateTime cutoff, DateTime now)
        {
            Grid row = Split(AppColumns, "52");
            bool flagged = Permissions.Any(p => settings.IsWorthALook(app, p, cutoff));
            Put(row, Middle(IconAndName(Icon(app, 32), app.Name, app.Owner == "Windows" ? "Part of Windows" : app.Owner)), 0, 0);
            for (int i = 0; i < Permissions.Length; i++) Put(row, UseCell(app, Permissions[i], cutoff, now), i + 1, 0);
            return Line(app.Id, "App" + app.Name, app.Name + (flagged ? ", to check" : "") + ". Details", row, () => OpenDetails(app));
        }

        /// <summary>A row of a table that opens its details at the side. "key" is what tells it apart from every other row.</summary>
        ToggleButton Line(string key, string id, string name, Grid row, Action open)
        {
            var line = new ToggleButton { Style = (Style)window.FindResource("Row"), Content = row, IsChecked = key == openApp };
            AutomationProperties.SetName(line, name);
            Id(line, id);
            if (key == openApp) openRow = line;
            line.Checked += delegate
            {
                ToggleButton before = openRow;
                openRow = line;
                openApp = key;
                if (before != null) before.IsChecked = false;
                open();
            };
            line.Unchecked += delegate { if (openRow == line) CloseDetails(); };
            return line;
        }

        FrameworkElement UseCell(AppRow app, Permission p, DateTime cutoff, DateTime now)
        {
            Use use;
            bool known = app.Uses.TryGetValue(p, out use);
            string when = !known ? "" : use.Happened ? Wording.When(use, now, CultureInfo.CurrentCulture) : app.IsDesktop || use.On == null ? "" : use.On == true ? "Allowed" : "Off";
            bool odd = known && settings.IsWorthALook(app, p, cutoff);
            TextBlock words = Middle(Text(when, odd ? S : M, odd ? "OnBright" : known && use.Since(cutoff) ? "Ink" : "Quiet"));
            Trim(words);
            FrameworkElement cell = words;
            if (odd)
            {
                // Pulled left so that its words still line up with the rest of the column
                cell = Pill(words, "Hot", 9);
                cell.Margin = new Thickness(-9, 0, 0, 0);
                cell.HorizontalAlignment = HorizontalAlignment.Left;
            }
            if (known && use.Last != null) cell.ToolTip = use.Last.Value.ToString("f", CultureInfo.CurrentCulture) + (odd ? "\nNot expected by your rules" : "") + (!app.IsDesktop && use.On == false ? "\nNow off" : "");
            return cell;
        }

        // ---------------------------------------------------------------- One app's details, at the side

        async void OpenDetails(AppRow app)
        {
            ProgramDetails d = await Task.Run(() => ProgramInfo.Describe(app));
            if (openApp != app.Id) return;
            ShowDetails(Explain(app, d, AppTable.Cutoff(period, DateTime.Now)));
        }

        void ShowDetails(UIElement panel)
        {
            details.Child = panel;
            Animate(panel, UIElement.OpacityProperty, 0, 1, 200);
            if (details.ActualWidth < DetailsWidth) Animate(details, FrameworkElement.WidthProperty, details.ActualWidth, DetailsWidth, 220);
        }

        void CloseDetails()
        {
            ToggleButton row = openRow;
            openRow = null;
            openApp = null;
            if (row != null) row.IsChecked = false;
            if (details.Child != null) Animate(details, FrameworkElement.WidthProperty, details.ActualWidth, 0, 180, () => { if (openApp == null) details.Child = null; });
        }

        FrameworkElement Explain(AppRow app, ProgramDetails d, DateTime cutoff)
        {
            AppRule own = settings.RuleFor(app.Id);
            var body = new StackPanel();
            body.Children.Add(DetailsTop(Icon(app, 36), app.Name));
#if !STORE
            AddSites(body, app);
#endif
            Permission[] used = Permissions.Where(p => app.Uses.ContainsKey(p) && app.Uses[p].Happened).ToArray();
            Permission[] odd = used.Where(p => settings.IsWorthALook(app, p, cutoff)).ToArray();
            if (d.What != null) Detail(body, "What it is", d.What);
            if (odd.Length > 0) Id(Detail(body, "Why it's flagged", WhyFlagged(app, own, odd)), "WhyFlagged");
            else if (d.What == null) Detail(body, "What it is", "Not recognised yet.");
            string reason;
            if (d.Known != null) foreach (Permission p in used) if (d.Known.Reasons.TryGetValue(p, out reason)) Detail(body, (p == Permission.Screen ? "Why it captures your " : "Why it uses your ") + Name(p), reason);
            if (app.Category == Category.Helper) FindWhoAsked(app, Detail(body, "Who asked for it", "Looking\u2026"));
            Detail(body, "Made by", d.MadeBy);

            // What helps most comes first. Only switching something off is ever purple, so nobody is nudged into waving a flag through.
            // Three are enough to choose from, and the rest waits behind "More".
            var actions = new List<Button>();
#if !STORE
            AddSwitches(actions, app, odd);
#endif
            if (odd.Length > 0) actions.Add(Small("This is fine", () => MarkFine(app, odd), "MarkFine"));
#if !STORE
            AddSwitches(actions, app, Permissions.Except(odd));
#endif
            actions.Add(Small(own == null ? "Set rules" : "Change rules", () => { AddRule(app.Id, app.Name, app.Category); GoToRulesFor(app); }, "SetRules"));
            if (odd.Length > 0 && AutomationProperties.GetAutomationId(actions[0]).StartsWith("SwitchOff", StringComparison.Ordinal)) actions[0].Style = (Style)window.FindResource("PrimaryButton");
            var main = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            foreach (Button b in actions.Take(3)) main.Children.Add(b);
            body.Children.Add(main);

            var more = new StackPanel();
            if (app.IsDesktop) Detail(more, "Where it is", d.Where);
            var others = new WrapPanel { Margin = new Thickness(0, 0, 0, -8) };
            foreach (Button b in actions.Skip(3)) others.Children.Add(b);
            others.Children.Add(Small("Search the web", () => Open("https://duckduckgo.com/?q=" + Uri.EscapeDataString(d.Query))));
            if (app.IsDesktop && File.Exists(app.Id)) others.Children.Add(Small("Show the file", () => Process.Start("explorer.exe", "/select,\"" + app.Id + "\"")));
            foreach (Permission p in Permissions.Where(p => used.Contains(p) || (!app.IsDesktop && app.Uses.ContainsKey(p) && app.Uses[p].On == true)))
            {
                Permission permission = p;
                others.Children.Add(Small("Windows " + Doing(p) + " settings", () => Open(SettingsReader.PageFor(permission))));
            }
            more.Children.Add(others);
            Expander fold = Fold("MoreDetails", "More", null, more);
            fold.Background = Brushes.Transparent;
            fold.BorderThickness = new Thickness(0);
            fold.Padding = new Thickness(0);
            fold.Margin = new Thickness(0);
            body.Children.Add(fold);            return DetailsCard(body);
        }

        DockPanel DetailsTop(FrameworkElement icon, string title)
        {
            var top = new DockPanel { Margin = new Thickness(0, 0, 0, 18) };
            Side(top, IconButton("\uE711", "Close details", CloseDetails, "CloseDetails"), Dock.Right);
            Side(top, icon, Dock.Left);
            TextBlock name = Middle(Text(title, L, "Ink"));
            name.Margin = new Thickness(12, 0, 8, 0);
            top.Children.Add(name);
            return top;
        }

        Border DetailsCard(FrameworkElement body)
        {
            Border panel = Card(null, null, new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
            // One less than the space, so rounding never cuts off its right edge
            panel.Width = DetailsWidth - 11;
            panel.Margin = new Thickness(10, 0, 0, 0);
            panel.HorizontalAlignment = HorizontalAlignment.Left;
            Id(panel, "DetailsPanel");
            return panel;
        }

        static TextBlock Detail(Panel body, string label, string text)
        {
            body.Children.Add(Text(label, S, "Quiet"));
            TextBlock value = Text(text, M, "Ink");
            value.Margin = new Thickness(0, 2, 0, 14);
            body.Children.Add(value);
            return value;
        }

        static async void FindWhoAsked(AppRow app, TextBlock target)
        {
            Id(target, "WhoAsked");
            const string limit = "Windows doesn't record this. ";
            try
            {
                List<string> clues = await Task.Run(() => Clues.For(app));
                target.Text = limit + (clues.Count == 0 ? "No clues in its logs either." : string.Join(" ", clues));
            }
            catch (Exception e) { Problems.Crash("Looking for clues", e); target.Text = limit + "Looking for clues didn't work: " + e.Message; }
        }

        /// <summary>The rule behind the flag, in a few words.</summary>
        static string WhyFlagged(AppRow app, AppRule own, Permission[] odd)
        {
            string things = Wording.List(odd.Select(p => Doing(p)).ToArray()), kind = CategoryNames[app.Category][0];
            if (own != null) return "Your own rule for its " + things + " use.";
            return char.ToUpperInvariant(things[0]) + things.Substring(1) + (odd.Length == 1 ? " isn't" : " aren't") + " expected for " + (char.IsLower(kind[1]) ? char.ToLowerInvariant(kind[0]) + kind.Substring(1) : kind) + ".";
        }

        void AddRule(string id, string name, Category category)
        {
            settings.AddRule(id, name, category);
            Save();
        }

        void MarkFine(AppRow app, IEnumerable<Permission> permissions)
        {
            AppRule rule = settings.AddRule(app.Id, app.Name, app.Category);
            foreach (Permission p in permissions) rule.Expected.Add(p);
            Save();
            Redraw();
            // It may have just left a list of only flagged apps
            if (openRow == null) CloseDetails(); else OpenDetails(app);
        }

        // ---------------------------------------------------------------- Rules

        const string RuleColumns = "*,104,104,104,104,36";

        /// <summary>Opens the rules, with a way back to the page that asked for them.</summary>
        void GoToRules(string from, Action leave)
        {
            goingBack = leave;
            AutomationProperties.SetName(back, "Back to " + from);
            back.ToolTip = "Back to " + from;
#if STORE
            GoTo(PageName.Rules);
#else
            goingToTune = true;
            GoTo(PageName.Access);
#endif
            back.Focus();
        }

        /// <summary>From an app's details. Going back finds the same filters, and the same app open.</summary>
        void GoToRulesFor(AppRow app)
        {
            bool flagged = onlyFlagged;
            Permission? which = only;
            GoToRules("Apps", () => { openNext = app.Id; GoTo(PageName.Apps, flagged, which); });
        }

        /// <summary>Opens the details that were open before. With different rules, the app may have left the list since.</summary>
        void Reopen()
        {
            if (openApp == null) return;
            ToggleButton row = openRow;
            if (row == null) { openApp = null; return; }
            OpenDetails(result.Rows.First(r => r.Id == openApp));
            window.Dispatcher.BeginInvoke(new Action(() => row.Focus()), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        /// <summary>How careful to be, in one line. "show" brings it up to date after a rule was changed.</summary>
        DockPanel PresetBar(string id, FrameworkElement end, Action<Preset> choose, out Action show)
        {
            bool showing = false;
            var bar = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            StackPanel choices = Choices(id, new[] { Preset.Relaxed, Preset.Balanced, Preset.Strict }, p => p.ToString(), p => p.ToString(), settings.Preset, p => { if (!showing) choose(p); });
            Side(bar, InBox(choices), Dock.Left);
            if (end is TextBlock) end.Margin = new Thickness(0, 0, 4, 0);
            Side(bar, Middle(end), Dock.Right);
            TextBlock about = Middle(Text(PresetNotes[settings.Preset], S, "Quiet"));
            about.Margin = new Thickness(16, 0, 16, 0);
            Trim(about);
            Id(about, id + "Note");
            bar.Children.Add(about);
            show = () =>
            {
                showing = true;
                foreach (RadioButton one in choices.Children) one.IsChecked = Equals(one.Content, settings.Preset.ToString());
                about.Text = PresetNotes[settings.Preset];
                showing = false;
            };
            return bar;
        }

        void ShowRules()
        {
            Header("Rules", false);
            var toggles = new List<Action>();
            Action refresh = null;
            bool refreshing = false;
#if STORE
            Action showPreset;
            page.Children.Add(PresetBar("Preset", Text("Rules decide what gets flagged. They don't block anything.", S, "Quiet"), p => { settings.Use(p); Save(); refresh(); }, out showPreset));
#endif
            var kinds = new StackPanel();
            kinds.Children.Add(TableHead(RuleColumns, "Expected to use"));
            foreach (Category c in Enum.GetValues(typeof(Category)))
            {
                Grid row = Split(RuleColumns, "52");
                var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                names.Children.Add(Text(CategoryNames[c][0], M, "Ink"));
                names.Children.Add(Text(CategoryNames[c][1], S, "Quiet"));
                Put(row, names, 0, 0);
                for (int i = 0; i < Permissions.Length; i++)
                {
                    Category category = c;
                    Permission permission = Permissions[i];
                    ToggleButton toggle = RuleToggle(CategoryNames[c][0], c.ToString(), permission, settings.Expects(c, permission),
                        on => { if (refreshing) return; settings.Expect(category, permission, on); Save(); refresh(); });
                    toggles.Add(() => toggle.IsChecked = settings.Expects(category, permission));
                    Put(row, toggle, i + 1, 0);
                }
                kinds.Children.Add(row);
            }
            TextBlock mix = Text("", S, "Quiet");
            Id(mix, "PresetState");
            Border all = Card("Kinds of app", mix, kinds);
            all.Margin = new Thickness(0, 10, 0, 0);
            page.Children.Add(YourApps());
            page.Children.Add(all);

            refresh = () =>
            {
                refreshing = true;
#if STORE
                showPreset();
#endif
                foreach (Action t in toggles) t();
                mix.Text = settings.Preset == Preset.Custom ? "Custom. Anything not ticked gets flagged." : "Anything not ticked gets flagged.";
                refreshing = false;
                UpdateNav();
            };
            refresh();
        }

        ToggleButton RuleToggle(string who, string id, Permission p, bool now, Action<bool> change)
        {
            var toggle = new ToggleButton { Style = (Style)window.FindResource("Check"), IsChecked = now, VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(toggle, who + (p == Permission.Screen ? " may capture your " : " may use your ") + Name(p));
            Id(toggle, "Rule" + id + p);
            RoutedEventHandler changed = delegate { change(toggle.IsChecked == true); };
            toggle.Checked += changed;
            toggle.Unchecked += changed;
            return toggle;
        }

        Border YourApps()
        {
            var body = new StackPanel();
            if (picking) body.Children.Add(AppPicker());
            else if (settings.AppRules.Count == 0) body.Children.Add(Text("Give one app its own rules. They win over its kind.", M, "Quiet"));
            if (settings.AppRules.Count > 0) body.Children.Add(TableHead(RuleColumns, "Expected to use"));
            foreach (AppRule r in settings.AppRules)
            {
                AppRule rule = r;
                Grid row = Split(RuleColumns, "52");
                DockPanel name = IconAndName(Icon(rule.Id, rule.Name, 32), rule.Name, null);
                name.ToolTip = rule.Id;
                Put(row, Middle(name), 0, 0);
                for (int i = 0; i < Permissions.Length; i++)
                {
                    Permission permission = Permissions[i];
                    ToggleButton toggle = RuleToggle(rule.Name, rule.Name, permission, rule.Expected.Contains(permission),
                        on => { if (on) rule.Expected.Add(permission); else rule.Expected.Remove(permission); Save(); UpdateNav(); });
                    Put(row, toggle, i + 1, 0);
                }
                Button remove = IconButton("\uE711", "Remove the rules for " + rule.Name, () => { settings.RemoveRule(rule.Id); Save(); Redraw(); }, "Remove" + rule.Name);
                remove.ToolTip = "Remove";
                remove.HorizontalAlignment = HorizontalAlignment.Right;
                Put(row, remove, Permissions.Length + 1, 0);
                body.Children.Add(row);
            }
            return Card("Your apps", Action(picking ? "Cancel" : "Add an app", () => { picking = !picking; Redraw(); }, "AddApp"), body);
        }

        FrameworkElement AppPicker()
        {
            var body = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
            var bar = new DockPanel();
            Button browse = Action("Choose a program file\u2026", ChooseFile, "ChooseFile");
            browse.Margin = new Thickness(10, 0, 0, 0);
            Side(bar, browse, Dock.Right);
            var search = new TextBox();
            AutomationProperties.SetName(search, "Find an app");
            Id(search, "FindApp");
            TextBlock hint = Middle(Text("Find an app", M, "Quiet"));
            hint.Margin = new Thickness(17, 0, 0, 0);
            hint.IsHitTestVisible = false;
            var field = new Grid();
            field.Children.Add(search);
            field.Children.Add(hint);
            bar.Children.Add(field);
            body.Children.Add(bar);
            var list = new StackPanel();
            // Apps the scanner knows least about are the likeliest reason to be here
            List<AppRow> choices = result == null ? new List<AppRow>() : result.Rows.Where(r => settings.RuleFor(r.Id) == null)
                .OrderByDescending(r => r.Category == Category.Unknown).ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            Action fill = () =>
            {
                hint.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
                list.Children.Clear();
                List<AppRow> matches = choices.Where(r => r.Name.IndexOf(search.Text.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
                foreach (AppRow r in matches) list.Children.Add(PickRow(r));
                if (matches.Count == 0) list.Children.Add(Text(result == null ? "Scan first to list apps here, or choose a program file."
                    : "Not in the last scan. Choose its program file instead.", M, "Quiet"));
            };
            search.TextChanged += delegate { fill(); };
            fill();
            body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 264, Margin = new Thickness(0, 10, 0, 0), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
            body.Loaded += delegate { search.Focus(); };
            return body;
        }

        Button PickRow(AppRow app)
        {
            var row = new DockPanel();
            Side(row, Middle(Text(app.Category == Category.Unknown ? "Not recognised" : CategoryNames[app.Category][0], S, "Quiet")), Dock.Right);
            row.Children.Add(IconAndName(Icon(app, 28), app.Name, null));
            var pick = new Button { Style = (Style)window.FindResource("Tile"), Content = row, Padding = new Thickness(10, 8, 14, 8), BorderThickness = new Thickness(0) };
            AutomationProperties.SetName(pick, "Add " + app.Name);
            pick.Click += delegate { AddRule(app.Id, app.Name, app.Category); picking = false; Redraw(); };
            return pick;
        }

        void ChooseFile()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Title = "Choose a program", Filter = "Programs (*.exe)|*.exe" };
            if (dialog.ShowDialog(window) != true) return;
            var app = new AppRow { Id = dialog.FileName, IsDesktop = true };
            AddRule(app.Id, ProgramInfo.NameOf(app.Id), ProgramInfo.CategoryOf(app));
            picking = false;
            Redraw();
        }

        // ---------------------------------------------------------------- Settings

        void ShowSettings()
        {
            Header("Settings", false);
            Grid board = Split("*,10,*", "*");
            page.Children.Add(board);

            var general = new StackPanel();
            Option(general, "Theme", null, InBox(Choices("Theme", new[] { Theme.Dark, Theme.Light, Theme.Windows }, t => t == Theme.Windows ? "Same as Windows" : t.ToString(), t => t.ToString(), settings.Theme, t => { settings.Theme = t; Save(); Photograph(); ApplyTheme(); })));
            Option(general, "Starting period", null, InBox(Choices("StartPeriod", (Period[])Enum.GetValues(typeof(Period)), p => PeriodNames[p], p => p.ToString(), settings.Period, p => { settings.Period = period = p; Save(); UpdateNav(); })));
            Option(general, "Scan when the app opens", null, Switch("ScanOnOpen", settings.ScanOnOpen, on => settings.ScanOnOpen = on));
            Option(general, "Close Windows Settings before a scan", "Turn off to be asked first.", Switch("CloseWindowsSettings", settings.CloseWindowsSettings, on => settings.CloseWindowsSettings = on));
#if !STORE
            Option(general, "Website names", LinkNote(), Switch("SiteNames", Link.IsOn(Folder), on => { SetLink(on); Redraw(); }));
#endif
            Put(board, Card("General", null, general), 0, 0);

            if (history == null) history = new LiveHistory(LiveHistory.PathFor(settingsPath));
            Put(board, WatchingCard(), 2, 0);
            Border about = AboutCard();
            about.Margin = new Thickness(0, 10, 0, 0);
            page.Children.Add(about);
            Expander noticed = NoticedFold();
            if (noticed != null) page.Children.Add(noticed);

            var privacy = new StackPanel();
            Fact(privacy, "Reads", "Which apps can use your mic, camera, location and screen, and when they last did.");
            Fact(privacy, "Sends", "Nothing by itself. Searching the web, feedback and updates open outside Shushit, when you press them.");
#if STORE
            Fact(privacy, "Changes", "Nothing in Windows. It can't block an app.");
#else
            Fact(privacy, "Changes", "Only the switches you tell it to, in Windows Settings. While Shush mode is on, Shushit also opens after a restart.");
#endif
            string kept = "Your choices, in " + Settings.RealPath(settingsPath) + ". ";
#if STORE
            Fact(privacy, "Saves", kept + "Next to it: what went wrong, and if you turn on watching, its history for 30 days.");
#else
            Fact(privacy, "Saves", kept + "Next to it: what you switched off, what went wrong, and if you turn them on, the watching history and website names, for 30 days.");
#endif
            var limits = new StackPanel();
            Fact(limits, "Charts", "Count each app's latest use, which is all Windows keeps.");
            Fact(limits, "Shared switch", "Most apps you installed yourself, like Chrome, Discord and most games, share one per permission, so they can't be turned off one by one.");
            Fact(limits, "Location", "Turning it off hides your exact position. Apps may still get a rough one.");
            Fact(limits, "Screen", "Windows logs only some kinds of capture, so apps can be missing.");
            Grid facts = Split("*,40,*", "Auto");
            Put(facts, privacy, 0, 0);
            Put(facts, limits, 2, 0);
            page.Children.Add(Fold("Privacy", "Privacy and limits", null, facts));

            var reset = new StackPanel();
            List<Problem> problems = Problems.Read();
            Button open = Action("Open", () => Open(Problems.Path), "OpenProblems");
            open.IsEnabled = problems.Count > 0;
            Option(reset, "Problem log", problems.Count == 0 ? "Empty." : "Last: " + Wording.When(new Use { Last = problems.Last().When }, DateTime.Now, CultureInfo.CurrentCulture) + ". Never sent.", open);
#if STORE
            Option(reset, "Start over", "Clears your settings and rules.", Sure("Reset", "Reset", "Yes, reset", ResetAll));
            page.Children.Add(Fold("Reset", "Problems and reset", problems.Count == 0 ? null : Wording.Count(problems.Count, "problem", "problems"), reset));
#else
            Option(reset, "Start over", "Clears your settings and rules. What you switched off stays off.", Sure("Reset", "Reset", "Yes, reset", ResetAll));
            Option(reset, "Before you uninstall", "Turns back on what Shushit switched off, and stops everything it started.", Sure("PutBack", "Put it all back", "Yes, put it back", PutBack));
            page.Children.Add(Fold("Reset", "Problems, reset and uninstall", problems.Count == 0 ? null : Wording.Count(problems.Count, "problem", "problems"), reset));
#endif
        }

        internal static string Version { get { return System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString(3); } }

        /// <summary>Everything here opens in another app, so Shushit itself never uses the internet.</summary>
        Border AboutCard()
        {
            const string address = "helloanswer12346@gmail.com";
#if STORE
            const string updates = "ms-windows-store://downloadsandupdates", where = "Updates open the Microsoft Store.";
#else
            const string updates = "https://github.com/ShashGreninja/shushit-site/releases", where = "Updates open the download page.";
#endif
            // The two things worth knowing about a problem. The person sees them, and can take them out.
            string windows = "Windows " + Convert.ToString(Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber", "")),
                mail = "mailto:" + address + "?subject=" + Uri.EscapeDataString("Shushit feedback") + "&body=" + Uri.EscapeDataString("\r\n\r\n\r\nShushit " + Version + ", " + windows);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            buttons.Children.Add(Action("Send feedback", () => Open(mail), "SendFeedback"));
            Button check = Action("Check for updates", () => Open(updates), "CheckUpdates");
            check.Margin = new Thickness(8, 0, 0, 0);
            buttons.Children.Add(check);
            var body = new StackPanel();
            Option(body, "Shushit " + Version, "Feedback opens your email app. " + where, buttons);
            return Card(null, null, body);
        }

        /// <summary>One button that asks "are you sure?" where it stands.</summary>
        FrameworkElement Sure(string id, string text, string yes, Action action)
        {
            var both = new StackPanel { Orientation = Orientation.Horizontal, Visibility = Visibility.Collapsed };
            Button ask = null, cancel = null;
            Button sure = Action(yes, action, id + "Sure");
            sure.Style = (Style)window.FindResource("PrimaryButton");
            cancel = Action("Cancel", () => { both.Visibility = Visibility.Collapsed; ask.Visibility = Visibility.Visible; ask.Focus(); }, id + "Cancel");
            cancel.Margin = new Thickness(0, 0, 8, 0);
            both.Children.Add(cancel);
            both.Children.Add(sure);
            ask = Action(text, () => { ask.Visibility = Visibility.Collapsed; both.Visibility = Visibility.Visible; cancel.Focus(); }, id + "All");
            var place = new Grid();
            place.Children.Add(ask);
            place.Children.Add(both);
            return place;
        }

        void ResetAll()
        {
            settings = new Settings { Started = true };
            period = settings.Period;
            Save();
            ApplyWatching();
            ApplyTheme();
            Show();
        }

        static void Option(Panel body, string title, string note, FrameworkElement control)
        {
            var row = new DockPanel { MinHeight = 52 };
            if (control is ToggleButton) AutomationProperties.SetName(control, title);
            Side(row, Middle(control), Dock.Right);
            var words = new StackPanel { Margin = new Thickness(0, 5, 24, 5), VerticalAlignment = VerticalAlignment.Center };
            words.Children.Add(Text(title, M, "Ink"));
            if (note != null) words.Children.Add(Text(note, S, "Quiet"));
            row.Children.Add(words);
            body.Children.Add(row);
        }

        ToggleButton Switch(string id, bool on, Action<bool> change)
        {
            var toggle = new ToggleButton { Style = (Style)window.FindResource("Switch"), IsChecked = on };
            Id(toggle, id);
            RoutedEventHandler changed = delegate { change(toggle.IsChecked == true); Save(); };
            toggle.Checked += changed;
            toggle.Unchecked += changed;
            return toggle;
        }

        static void Fact(Panel body, string label, string text, double width = 108)
        {
            var row = new DockPanel { Margin = new Thickness(0, 5, 0, 5) };
            TextBlock name = Text(label, M, "Quiet");
            name.Width = width;
            Side(row, name, Dock.Left);
            row.Children.Add(Text(text, M, "Ink"));
            body.Children.Add(row);
        }
    }
}
