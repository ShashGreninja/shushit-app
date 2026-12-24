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
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace PrivacyScanner
{
    sealed partial class MainWindow
    {
        static readonly int[] TableColumns = { 116, 116, 116, 36 };
        static readonly Dictionary<Permission, string> Glyphs = new Dictionary<Permission, string> {
            { Permission.Microphone, "\uE720" }, { Permission.Camera, "\uE722" }, { Permission.Location, "\uE707" } };
        static readonly Dictionary<Period, string> PeriodNames = new Dictionary<Period, string> {
            { Period.Week, "7 days" }, { Period.Month, "30 days" }, { Period.Year, "1 year" }, { Period.All, "All time" } };
        static readonly Dictionary<Preset, string> PresetNotes = new Dictionary<Preset, string> {
            { Preset.Relaxed, "Flags only unrecognised apps, and games using your camera or location." },
            { Preset.Balanced, "Flags anything unusual for that kind of app." },
            { Preset.Strict, "Expects only the basics, like the mic for calls." },
            { Preset.Custom, "Your own mix." } };
        static readonly Dictionary<Category, string[]> CategoryNames = new Dictionary<Category, string[]> {
            { Category.Browser, new[] { "Browsers", "Chrome, Edge, Firefox" } },
            { Category.Calls, new[] { "Calls and messages", "Zoom, Teams, WhatsApp" } },
            { Category.Recording, new[] { "Recording and dictation", "OBS, Wispr Flow, Camera" } },
            { Category.Assistant, new[] { "AI assistants", "ChatGPT, Claude" } },
            { Category.Exam, new[] { "Exams and interviews", "Safe Exam Browser, HackerRank" } },
            { Category.Game, new[] { "Games", "Steam, Xbox, Rocket League" } },
            { Category.Windows, new[] { "Parts of Windows", "Weather, Windows Settings" } },
            { Category.Other, new[] { "Other known apps", "Spotify, Whiteboard" } },
            { Category.Helper, new[] { "Shared helpers", "COM Surrogate, WebView2" } },
            { Category.Unknown, new[] { "Unrecognised apps", "Everything else" } } };

        const double DetailsWidth = 348;
        bool onlyFlagged, goingToFlagged, picking;
        string openApp;
        ToggleButton openRow;
        TextBlock appsBadge;
        readonly Dictionary<Permission, TextBlock> navCounts = new Dictionary<Permission, TextBlock>();

        /// <summary>The permission this page is about, or null when it covers all three.</summary>
        Permission? Only
        {
            get { return current == PageName.Microphone ? Permission.Microphone : current == PageName.Camera ? Permission.Camera : current == PageName.Location ? Permission.Location : (Permission?)null; }
        }

        // ---------------------------------------------------------------- Sidebar

        void BuildNav(StackPanel list)
        {
            NavItem(list, PageName.Overview, "\uE80F", null);
            appsBadge = new TextBlock { FontSize = 11, FontWeight = FontWeights.Bold, Foreground = Brushes.White };
            NavItem(list, PageName.Apps, "\uE71D", new Border { Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#CD2553")), CornerRadius = new CornerRadius(9), Padding = new Thickness(7, 1, 7, 2), Child = appsBadge });
            NavGroup(list, "Permissions");
            foreach (Permission p in Permissions)
            {
                navCounts[p] = new TextBlock { FontSize = 13, Opacity = 0.75 };
                NavItem(list, (PageName)Enum.Parse(typeof(PageName), p.ToString()), Glyphs[p], navCounts[p]);
            }
            NavGroup(list, "Preferences");
            NavItem(list, PageName.Rules, "\uE9D5", null);
            NavItem(list, PageName.Settings, "\uE713", null);
        }

        static void NavGroup(Panel list, string title)
        {
            TextBlock t = Text(title, 12, "SideQuiet", FontWeights.SemiBold);
            t.Margin = new Thickness(12, 18, 0, 6);
            list.Children.Add(t);
        }

        void NavItem(Panel list, PageName target, string glyph, FrameworkElement end)
        {
            var row = new DockPanel();
            var icon = new TextBlock { Style = (Style)window.FindResource("Glyph"), Text = glyph, Margin = new Thickness(0, 1, 11, 0) };
            DockPanel.SetDock(icon, Dock.Left);
            row.Children.Add(icon);
            if (end != null) { end.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(end, Dock.Right); row.Children.Add(end); }
            row.Children.Add(new TextBlock { Text = target.ToString() });
            var item = new RadioButton { Style = (Style)window.FindResource("Nav"), Content = row };
            AutomationProperties.SetName(item, target.ToString());
            Id(item, "Nav" + target);
            item.Checked += delegate { Arrive(target); };
            nav[target] = item;
            list.Children.Add(item);
        }

        /// <summary>Keeps the numbers in the sidebar in step with the period and the rules.</summary>
        void UpdateNav()
        {
            DateTime cutoff = AppTable.Cutoff(period, DateTime.Now);
            int flagged = result == null ? 0 : Flagged(cutoff).Count;
            appsBadge.Text = flagged.ToString();
            ((UIElement)appsBadge.Parent).Visibility = flagged > 0 ? Visibility.Visible : Visibility.Collapsed;
            AutomationProperties.SetName(nav[PageName.Apps], flagged > 0 ? "Apps, " + flagged + " worth a look" : "Apps");
            foreach (Permission p in Permissions) navCounts[p].Text = result == null ? "" : result.Rows.Count(r => UsedSince(r, p, cutoff)).ToString();
        }

        // ---------------------------------------------------------------- Overview

        void ShowOverview()
        {
            Header("Overview", true);
            if (NothingToShow()) return;
            DateTime now = DateTime.Now, cutoff = AppTable.Cutoff(period, now);
            List<AppRow> flagged = Flagged(cutoff);

            var lead = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            if (flagged.Count > 0)
            {
                Button review = Action("Review", () => GoTo(PageName.Apps, true), "Review");
                review.Style = (Style)window.FindResource("Primary");
                review.VerticalAlignment = VerticalAlignment.Center;
                DockPanel.SetDock(review, Dock.Right);
                lead.Children.Add(review);
            }
            var finding = new StackPanel();
            TextBlock title = Text(flagged.Count == 0 ? "Nothing unusual" : Wording.Count(flagged.Count, "app is", "apps are") + " worth a look", 24, "Ink", FontWeights.Bold);
            title.FontFamily = Display;
            Id(title, "FlaggedCount");
            finding.Children.Add(title);
            finding.Children.Add(Text((flagged.Count == 0 ? "Every use matched your " : "Not what your ") + (settings.Preset == Preset.Custom ? "" : settings.Preset + " ") + "rules" + (flagged.Count == 0 ? Span() : " expect") + ".", 14, "Quiet"));
            lead.Children.Add(finding);
            page.Children.Add(lead);
            foreach (AppRow row in flagged.Take(4)) page.Children.Add(AppLine(row, cutoff, now, false));

            var totals = new Grid { Margin = new Thickness(-12, 20, 0, 4) };
            for (int i = 0; i < Permissions.Length; i++)
            {
                totals.ColumnDefinitions.Add(new ColumnDefinition());
                totals.Children.Add(PermissionTotal(Permissions[i], cutoff, now, i));
            }
            page.Children.Add(totals);

            List<AppRow> recent = result.Rows.Where(r => r.UsedSince(cutoff) && !flagged.Contains(r)).OrderByDescending(r => r.Uses.Values.Where(u => u.Happened).Max(u => u.Last ?? DateTime.MaxValue)).ToList();
            if (recent.Count > 0)
            {
                Button all = Action("See all apps", () => GoTo(PageName.Apps), "SeeAll");
                Section(flagged.Count > 0 ? "Other recent activity" : "Recent activity", null, all);
                foreach (AppRow row in recent.Take(5)) page.Children.Add(AppLine(row, cutoff, now, false));
            }

            var notes = result.Reports.Where(r => !r.AppsAllowed).Select(r => "Your " + Name(r.Permission) + " is switched off for all apps in Windows.").ToList();
            List<AppRow> unused = Unused(cutoff, null);
            if (unused.Count > 0) notes.Add("Allowed but not used" + Span() + ": " + Wording.List(unused.Select(r => r.Name).ToArray()) + ".");
            foreach (string note in notes) { TextBlock t = Text(note, 13, "Quiet"); t.Margin = new Thickness(0, 18, 0, 0); page.Children.Add(t); }
        }

        Button PermissionTotal(Permission p, DateTime cutoff, DateTime now, int column)
        {
            List<AppRow> users = result.Rows.Where(r => UsedSince(r, p, cutoff)).OrderByDescending(r => r.Uses[p].Last ?? DateTime.MaxValue).ToList();
            var text = new StackPanel();
            var label = new StackPanel { Orientation = Orientation.Horizontal };
            label.Children.Add(Glyph(Glyphs[p], "Quiet", new Thickness(0, 1, 7, 0), 14));
            label.Children.Add(Text(p.ToString(), 13, "Quiet"));
            text.Children.Add(label);
            TextBlock count = Text(Wording.Count(users.Count, "app", "apps"), 20, "Ink", FontWeights.SemiBold);
            count.FontFamily = Display;
            count.Margin = new Thickness(0, 3, 0, 1);
            Id(count, p + "Count");
            text.Children.Add(count);
            TextBlock last = Text(users.Count == 0 ? "Not used" : users[0].Name + ", " + Lower(Wording.When(users[0].Uses[p], now, CultureInfo.CurrentCulture)), 13, "Quiet");
            Trim(last);
            text.Children.Add(last);
            var total = new Button { Style = (Style)window.FindResource("Plain"), Content = text, Padding = new Thickness(12, 10, 12, 11), Margin = new Thickness(0, 0, 8, 0) };
            AutomationProperties.SetName(total, p + ", " + count.Text);
            Id(total, p + "Total");
            total.Click += delegate { GoTo((PageName)Enum.Parse(typeof(PageName), p.ToString())); };
            Grid.SetColumn(total, column);
            return total;
        }

        // ---------------------------------------------------------------- Apps, and one page for each permission

        void ShowApps()
        {
            Permission? only = Only;
            Header(current.ToString(), true);
            if (NothingToShow()) return;
            DateTime now = DateTime.Now, cutoff = AppTable.Cutoff(period, now);
            List<AppRow> used = result.Rows.Where(r => only == null ? r.UsedSince(cutoff) : UsedSince(r, only.Value, cutoff)).ToList();
            List<AppRow> flagged = used.Where(r => Permissions.Any(p => (only == null || only == p) && settings.IsWorthALook(r, p, cutoff))).ToList();
            List<AppRow> shown = onlyFlagged ? flagged : used;

            var filters = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            FrameworkElement chips = Choices("Chip", "Flagged", new[] { false, true }, f => f ? "Worth a look  " + flagged.Count : "All  " + used.Count, f => f ? "Yes" : "No", onlyFlagged, f => { onlyFlagged = f; CloseDetails(); Show(); });
            DockPanel.SetDock(chips, Dock.Left);
            filters.Children.Add(chips);
            DateTime? oldest = AppTable.Oldest(result.Rows);
            TextBlock note = Text("Latest uses" + (oldest != null && oldest >= cutoff && (period == Period.Year || period == Period.All) ? ", since " + oldest.Value.ToString("d MMM yyyy", CultureInfo.CurrentCulture) : ""), 13, "Quiet");
            note.HorizontalAlignment = HorizontalAlignment.Right;
            note.VerticalAlignment = VerticalAlignment.Center;
            note.Margin = new Thickness(16, 0, 0, 0);
            Trim(note);
            filters.Children.Add(note);
            Id(note, "Summary");
            page.Children.Add(filters);

            foreach (AppRow row in shown) page.Children.Add(AppLine(row, cutoff, now, !onlyFlagged));
            if (shown.Count == 0)
            {
                TextBlock none = Text(onlyFlagged ? "Nothing here is worth a look." : "No app used your " + (only == null ? "mic, camera or location" : Name(only.Value)) + Span() + ".", 14, "Quiet");
                none.Margin = new Thickness(0, 10, 0, 0);
                page.Children.Add(none);
            }
            List<AppRow> unused = onlyFlagged ? new List<AppRow>() : Unused(cutoff, only).Where(r => !shown.Contains(r)).ToList();
            if (unused.Count == 0) return;
            Section("Allowed, but not used" + Span(), null, null);
            foreach (AppRow row in unused) page.Children.Add(AppLine(row, cutoff, now, false));
        }

        List<AppRow> Unused(DateTime cutoff, Permission? only)
        {
            return result.Rows.Where(r => !r.IsDesktop && r.Uses.Any(u => u.Value.On == true && (only == null || u.Key == only)) && (only == null ? !r.UsedSince(cutoff) : !UsedSince(r, only.Value, cutoff))).ToList();
        }

        ToggleButton AppLine(AppRow app, DateTime cutoff, DateTime now, bool tag)
        {
            var row = new DockPanel();
            FrameworkElement icon = Icon(app, 36);
            DockPanel.SetDock(icon, Dock.Left);
            row.Children.Add(icon);
            var lines = new StackPanel { Margin = new Thickness(13, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            var name = new TextBlock { FontSize = 15 };
            name.SetResourceReference(TextBlock.ForegroundProperty, "Ink");
            Trim(name);
            name.Inlines.Add(new Run(app.Name) { FontWeight = FontWeights.Bold });
            bool flagged = Permissions.Any(p => settings.IsWorthALook(app, p, cutoff));
            if (app.Owner != null)
            {
                var owner = new Run("   " + (app.Owner == "Windows" ? "Part of Windows" : app.Owner)) { FontSize = 13 };
                owner.SetResourceReference(TextElement.ForegroundProperty, "Quiet");
                name.Inlines.Add(owner);
            }
            var top = new DockPanel();
            if (flagged && tag) { Border pill = Pill("Worth a look"); DockPanel.SetDock(pill, Dock.Right); top.Children.Add(pill); }
            top.Children.Add(name);
            lines.Children.Add(top);
            var uses = new WrapPanel { Margin = new Thickness(0, 2, 0, 0) };
            foreach (Permission p in Permissions.OrderByDescending(p => p == Only)) { FrameworkElement use = UseText(app, p, cutoff, now); if (use != null) uses.Children.Add(use); }
            lines.Children.Add(uses);
            row.Children.Add(lines);

            var line = new ToggleButton { Style = (Style)window.FindResource("Row"), Content = row, IsChecked = app.Id == openApp };
            AutomationProperties.SetName(line, app.Name + (flagged ? ", worth a look" : "") + ". Details");
            Id(line, "App" + app.Name);
            if (app.Id == openApp) openRow = line;
            line.Checked += delegate
            {
                ToggleButton before = openRow;
                openRow = line;
                openApp = app.Id;
                if (before != null) before.IsChecked = false;
                OpenDetails(app);
            };
            line.Unchecked += delegate { if (openRow == line) CloseDetails(); };
            return line;
        }

        static Border Pill(string text)
        {
            TextBlock t = Text(text, 11, "Warn", FontWeights.SemiBold);
            var pill = new Border { CornerRadius = new CornerRadius(9), Padding = new Thickness(8, 1, 8, 2), Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Child = t };
            pill.SetResourceReference(Border.BackgroundProperty, "WarnTint");
            return pill;
        }

        FrameworkElement UseText(AppRow app, Permission p, DateTime cutoff, DateTime now)
        {
            Use use;
            if (!app.Uses.TryGetValue(p, out use) || (!use.Happened && (app.IsDesktop || use.On == null))) return null;
            string colour = use.Happened && settings.IsWorthALook(app, p, cutoff) ? "Warn" : "Quiet";
            string when = use.Happened ? Lower(Wording.When(use, now, CultureInfo.CurrentCulture)) + (!app.IsDesktop && use.On == false ? ", now off" : "") : use.On == true ? "allowed" : "off";
            var part = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 18, 0), Background = Brushes.Transparent };
            part.Children.Add(Glyph(Glyphs[p], colour, new Thickness(0, 1, 6, 0), 13));
            part.Children.Add(Text(p + " " + when, 13, colour));
            if (use.Last != null) part.ToolTip = use.Last.Value.ToString("f", CultureInfo.CurrentCulture);
            return part;
        }

        // ---------------------------------------------------------------- One app's details, at the side

        async void OpenDetails(AppRow app)
        {
            ProgramDetails d = await Task.Run(() => ProgramInfo.Describe(app));
            if (openApp != app.Id) return;
            UIElement panel = Explain(app, d, AppTable.Cutoff(period, DateTime.Now));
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
            var top = new DockPanel { Margin = new Thickness(0, 0, 0, 20) };
            Button close = Action(null, CloseDetails, "CloseDetails");
            close.Style = (Style)window.FindResource("Plain");
            close.Content = Glyph("\uE711", "Quiet", new Thickness(0), 13);
            close.Padding = new Thickness(8);
            close.VerticalAlignment = VerticalAlignment.Top;
            AutomationProperties.SetName(close, "Close details");
            DockPanel.SetDock(close, Dock.Right);
            top.Children.Add(close);
            FrameworkElement icon = Icon(app, 40);
            DockPanel.SetDock(icon, Dock.Left);
            top.Children.Add(icon);
            TextBlock name = Text(app.Name, 18, "Ink", FontWeights.Bold);
            name.FontFamily = Display;
            name.Margin = new Thickness(13, 0, 8, 0);
            name.VerticalAlignment = VerticalAlignment.Center;
            top.Children.Add(name);

            var body = new StackPanel { Margin = new Thickness(20, 16, 14, 24) };
            body.Children.Add(top);
            Permission[] used = Permissions.Where(p => app.Uses.ContainsKey(p) && app.Uses[p].Happened).ToArray();
            Permission[] odd = used.Where(p => settings.IsWorthALook(app, p, cutoff)).ToArray();
            if (d.What != null) Detail(body, "What it is", d.What);
            if (odd.Length > 0) Id(Detail(body, "Why it's flagged", WhyFlagged(app, own, odd)), "WhyFlagged");
            else if (d.What == null) Detail(body, "What it is", "Not recognised yet.");
            string reason;
            if (d.Known != null) foreach (Permission p in used) if (d.Known.Reasons.TryGetValue(p, out reason)) Detail(body, "Why it uses your " + Name(p), reason);
            if (app.Category == Category.Helper) FindWhoAsked(app, Detail(body, "Who asked for it", "Looking\u2026"));
            Detail(body, "Made by", d.MadeBy);
            if (app.IsDesktop) Detail(body, "Where it is", d.Where);

            var main = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            if (odd.Length > 0)
            {
                Button fine = Small("This is fine", () => MarkFine(app, odd), "MarkFine");
                fine.Style = (Style)window.FindResource("Primary");
                main.Children.Add(fine);
            }
            main.Children.Add(Small(own == null ? "Set rules" : "Change rules", () => { AddRule(app.Id, app.Name, app.Category); GoTo(PageName.Rules); }, "SetRules"));
            main.Children.Add(Small("Search the web", () => Open("https://duckduckgo.com/?q=" + Uri.EscapeDataString(d.Query))));
            if (app.IsDesktop && File.Exists(app.Id)) main.Children.Add(Small("Show the file", () => Process.Start("explorer.exe", "/select,\"" + app.Id + "\"")));
            foreach (Permission p in Permissions.Where(p => used.Contains(p) || (!app.IsDesktop && app.Uses.ContainsKey(p) && app.Uses[p].On == true)))
            {
                Permission permission = p;
                main.Children.Add(Small("Windows " + Name(p) + " settings", () => Open(SettingsReader.PageFor(permission))));
            }
            body.Children.Add(main);
            var panel = new Border { Width = DetailsWidth, HorizontalAlignment = HorizontalAlignment.Left, BorderThickness = new Thickness(1, 0, 0, 0), Child = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false } };
            panel.SetResourceReference(Border.BorderBrushProperty, "Line");
            Id(panel, "DetailsPanel");
            return panel;
        }

        static TextBlock Detail(Panel body, string label, string text)
        {
            body.Children.Add(Text(label, 12, "Quiet"));
            TextBlock value = Text(text, 14, "Ink");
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
            catch (Exception e) { target.Text = limit + "Looking for clues didn't work: " + e.Message; }
        }

        /// <summary>The rule behind the flag, in a few words.</summary>
        static string WhyFlagged(AppRow app, AppRule own, Permission[] odd)
        {
            string things = Wording.List(odd.Select(p => Name(p)).ToArray()), kind = CategoryNames[app.Category][0];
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

        /// <summary>Draws the page again without losing the user's place on it.</summary>
        void Redraw()
        {
            double at = scroller.VerticalOffset;
            Show();
            scroller.ScrollToVerticalOffset(at);
        }

        // ---------------------------------------------------------------- Rules

        void ShowRules()
        {
            Header("Rules", false);
            page.Children.Add(Text("Rules decide what gets flagged. They don't block anything.", 14, "Quiet"));

            var cards = new Dictionary<Preset, RadioButton>();
            var toggles = new List<Action>();
            Action refresh = null;
            bool refreshing = false;
            Section("Preset", null, null);
            foreach (Preset p in new[] { Preset.Relaxed, Preset.Balanced, Preset.Strict })
            {
                Preset choice = p;
                var words = new StackPanel();
                words.Children.Add(Text(p.ToString(), 14, "Ink", FontWeights.SemiBold));
                words.Children.Add(Text(PresetNotes[p], 13, "Quiet"));
                var card = new RadioButton { Style = (Style)window.FindResource("PresetRow"), Content = words };
                AutomationProperties.SetName(card, p + ". " + PresetNotes[p]);
                Id(card, "Preset" + p);
                card.Checked += delegate { if (refreshing) return; settings.Use(choice); Save(); refresh(); };
                cards[p] = card;
                page.Children.Add(card);
            }

            YourApps();

            TextBlock mix = Section("Kinds of app", "", null);
            Id(mix, "PresetState");
            page.Children.Add(TableHead("Expected to use"));
            foreach (Category c in Enum.GetValues(typeof(Category)))
            {
                Grid row = TableRow();
                var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                names.Children.Add(Text(CategoryNames[c][0], 14, "Ink", FontWeights.SemiBold));
                names.Children.Add(Text(CategoryNames[c][1], 12, "Quiet"));
                row.Children.Add(names);
                for (int i = 0; i < Permissions.Length; i++)
                {
                    Category category = c;
                    Permission permission = Permissions[i];
                    ToggleButton toggle = RuleToggle(CategoryNames[c][0], c.ToString(), permission,
                        on => { if (refreshing) return; settings.Expect(category, permission, on); Save(); refresh(); });
                    toggles.Add(() => toggle.IsChecked = settings.Expects(category, permission));
                    Place(row, toggle, i + 1);
                }
                page.Children.Add(Ruled(row));
            }

            refresh = () =>
            {
                refreshing = true;
                foreach (var card in cards) card.Value.IsChecked = settings.Preset == card.Key;
                foreach (Action t in toggles) t();
                mix.Text = settings.Preset == Preset.Custom ? "Custom. Anything not ticked gets flagged." : "Anything not ticked gets flagged.";
                refreshing = false;
                UpdateNav();
            };
            refresh();
        }

        ToggleButton RuleToggle(string who, string id, Permission p, Action<bool> change)
        {
            var toggle = new ToggleButton { Style = (Style)window.FindResource("Check"), VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(toggle, who + " may use your " + Name(p));
            Id(toggle, "Rule" + id + p);
            RoutedEventHandler changed = delegate { change(toggle.IsChecked == true); };
            toggle.Checked += changed;
            toggle.Unchecked += changed;
            return toggle;
        }

        void YourApps()
        {
            List<AppRule> own = settings.AppRules;
            Section("Your apps", "Rules for one app. These win over its kind.", Small(picking ? "Cancel" : "Add an app", () => { picking = !picking; Redraw(); }, "AddApp"));
            if (picking) page.Children.Add(AppPicker());
            if (own.Count == 0) return;
            page.Children.Add(TableHead("Expected to use"));
            foreach (AppRule r in own)
            {
                AppRule rule = r;
                Grid row = TableRow();
                var first = new DockPanel();
                FrameworkElement icon = Icon(rule.Id, rule.Name, 28);
                DockPanel.SetDock(icon, Dock.Left);
                first.Children.Add(icon);
                TextBlock name = Text(rule.Name, 14, "Ink", FontWeights.SemiBold);
                Trim(name);
                name.ToolTip = rule.Id;
                name.Margin = new Thickness(14, 0, 12, 0);
                name.VerticalAlignment = VerticalAlignment.Center;
                first.Children.Add(name);
                row.Children.Add(first);
                for (int i = 0; i < Permissions.Length; i++)
                {
                    Permission permission = Permissions[i];
                    ToggleButton toggle = RuleToggle(rule.Name, rule.Name, permission,
                        on => { if (on) rule.Expected.Add(permission); else rule.Expected.Remove(permission); Save(); UpdateNav(); });
                    // Set before it can be clicked, so this only saves what is already saved
                    toggle.IsChecked = rule.Expected.Contains(permission);
                    Place(row, toggle, i + 1);
                }
                Button remove = Small(null, () => { settings.RemoveRule(rule.Id); Save(); Redraw(); }, "Remove" + rule.Name);
                remove.Style = (Style)window.FindResource("Plain");
                remove.Content = Glyph("\uE711", "Quiet", new Thickness(0), 13);
                remove.Padding = new Thickness(8);
                remove.Margin = new Thickness(0);
                remove.HorizontalAlignment = HorizontalAlignment.Right;
                remove.VerticalAlignment = VerticalAlignment.Center;
                remove.ToolTip = "Remove";
                AutomationProperties.SetName(remove, "Remove the rules for " + rule.Name);
                Place(row, remove, 4);
                page.Children.Add(Ruled(row));
            }
        }

        FrameworkElement AppPicker()
        {
            var body = new StackPanel();
            TextBlock label = Text("Find an app", 13, "Quiet");
            label.Margin = new Thickness(2, 0, 0, 8);
            body.Children.Add(label);
            var bar = new DockPanel();
            Button browse = Small("Choose a program file\u2026", ChooseFile, "ChooseFile");
            browse.Margin = new Thickness(10, 0, 0, 0);
            DockPanel.SetDock(browse, Dock.Right);
            bar.Children.Add(browse);
            var search = new TextBox { FontSize = 14, ToolTip = "Type to find an app" };
            AutomationProperties.SetName(search, "Find an app");
            Id(search, "FindApp");
            bar.Children.Add(search);
            body.Children.Add(bar);
            var list = new StackPanel();
            // Apps the scanner knows least about are the likeliest reason to be here
            List<AppRow> choices = result == null ? new List<AppRow>() : result.Rows.Where(r => settings.RuleFor(r.Id) == null)
                .OrderByDescending(r => r.Category == Category.Unknown).ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            Action fill = () =>
            {
                list.Children.Clear();
                List<AppRow> matches = choices.Where(r => r.Name.IndexOf(search.Text.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
                foreach (AppRow r in matches) list.Children.Add(PickRow(r));
                if (matches.Count == 0) list.Children.Add(Text(result == null ? "Scan first to list apps here, or choose a program file."
                    : "Not in the last scan. Choose its program file instead.", 13, "Quiet"));
            };
            search.TextChanged += delegate { fill(); };
            fill();
            body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 270, Margin = new Thickness(0, 10, 0, 0), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
            var panel = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(14), Margin = new Thickness(0, 10, 0, 0), BorderThickness = new Thickness(1), Child = body };
            panel.SetResourceReference(Border.BorderBrushProperty, "Line");
            panel.Loaded += delegate { search.Focus(); };
            return panel;
        }

        Button PickRow(AppRow app)
        {
            var row = new DockPanel();
            FrameworkElement icon = Icon(app, 26);
            DockPanel.SetDock(icon, Dock.Left);
            row.Children.Add(icon);
            TextBlock kind = Text(app.Category == Category.Unknown ? "Not recognised" : CategoryNames[app.Category][0], 13, "Quiet");
            kind.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(kind, Dock.Right);
            row.Children.Add(kind);
            TextBlock name = Text(app.Name, 14, "Ink");
            Trim(name);
            name.Margin = new Thickness(12, 0, 12, 0);
            name.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(name);
            var pick = new Button { Style = (Style)window.FindResource("Plain"), Content = row, Padding = new Thickness(10, 7, 10, 7) };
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
            Section("Scanning", null, null);
            Option("Scan when the app opens", null, Switch("ScanOnOpen", settings.ScanOnOpen, on => settings.ScanOnOpen = on));
            Option("Close Windows Settings before a scan", "If it's open, a scan has to restart it. Turn this off to be asked first.", Switch("CloseWindowsSettings", settings.CloseWindowsSettings, on => settings.CloseWindowsSettings = on));

            Section("Display", null, null);
            Option("Starting period", null, Choices("Chip", "StartPeriod", (Period[])Enum.GetValues(typeof(Period)), p => PeriodNames[p], p => p.ToString(), settings.Period, p => { settings.Period = period = p; Save(); UpdateNav(); }));
            Option("Theme", null, Choices("Chip", "Theme", (Theme[])Enum.GetValues(typeof(Theme)), t => t == Theme.Windows ? "Same as Windows" : t.ToString(), t => t.ToString(), settings.Theme, t => { settings.Theme = t; Save(); Photograph(); ApplyTheme(); }));

            Section("Rules", null, null);
            Option("Preset: " + settings.Preset, PresetNotes[settings.Preset], Small("Change rules", () => GoTo(PageName.Rules)));

            Section("Privacy", null, null);
            Fact("Reads", "Which apps can use your mic, camera and location, and when they last did.");
            Fact("Sends", "Nothing, unless you search the web for an app.");
            Fact("Changes", "Nothing in Windows. It can't block an app.");
            Fact("Saves", "Your choices, in " + settingsPath);

            Section("Limits in Windows", null, null);
            Fact("Desktop apps", "Share one switch per permission, so they can't be turned off one by one.");
            Fact("Location", "Turning it off hides your exact position. Apps may still get a rough one.");

            Button reset = Small("Reset all settings", ResetAll, "ResetAll");
            reset.HorizontalAlignment = HorizontalAlignment.Left;
            reset.Margin = new Thickness(0, 26, 0, 0);
            page.Children.Add(reset);
        }

        void ResetAll()
        {
            if (MessageBox.Show(window, "This puts every setting and rule back to how it started, and removes the rules for your own apps.", "Reset all settings?", MessageBoxButton.OKCancel) != MessageBoxResult.OK) return;
            settings = new Settings();
            period = settings.Period;
            Save();
            ApplyTheme();
            Show();
        }

        /// <summary>Starts a new part of the page. Returns its note, so it can change later.</summary>
        TextBlock Section(string title, string note, FrameworkElement end)
        {
            var row = new DockPanel { Margin = new Thickness(0, page.Children.Count == 0 ? 0 : 26, 0, 8) };
            if (end != null) { DockPanel.SetDock(end, Dock.Right); end.Margin = new Thickness(12, 0, 0, 0); end.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(end); }
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            TextBlock heading = Text(title, 16, "Ink", FontWeights.Bold);
            AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level2);
            words.Children.Add(heading);
            TextBlock under = null;
            if (note != null) words.Children.Add(under = Text(note, 13, "Quiet"));
            row.Children.Add(words);
            page.Children.Add(row);
            return under;
        }

        void Option(string title, string note, FrameworkElement control)
        {
            var row = new DockPanel { MinHeight = 44 };
            control.VerticalAlignment = VerticalAlignment.Center;
            control.Margin = new Thickness(0);
            DockPanel.SetDock(control, Dock.Right);
            if (control is ToggleButton) AutomationProperties.SetName(control, title);
            row.Children.Add(control);
            var words = new StackPanel { Margin = new Thickness(0, 4, 28, 4), VerticalAlignment = VerticalAlignment.Center };
            words.Children.Add(Text(title, 14, "Ink"));
            if (note != null) words.Children.Add(Text(note, 13, "Quiet"));
            row.Children.Add(words);
            page.Children.Add(row);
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

        // ---------------------------------------------------------------- Shared pieces

        static readonly FontFamily Display = new FontFamily("Segoe UI Variable Display, Segoe UI");

        TextBlock stepText;
        readonly TextBlock[] stepMarks = new TextBlock[3], stepNames = new TextBlock[3];

        /// <summary>What a page shows in place of results: the scan in progress, or why there are none.</summary>
        bool NothingToShow()
        {
            if (result != null && !scanning) return false;
            var words = new StackPanel { MaxWidth = 380, Margin = new Thickness(0, 120, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
            TextBlock title = Text(scanning ? "Scanning your PC" : windowsSettingsOpen ? "Close Windows Settings?" : failure != null ? "The scan didn't finish" : "Ready to scan", 24, "Ink", FontWeights.Bold);
            title.FontFamily = Display;
            title.TextAlignment = TextAlignment.Center;
            Id(title, "EmptyTitle");
            words.Children.Add(title);
            if (scanning) Loader(words);
            else
            {
                TextBlock note = Text(failure ?? "See which apps have used your mic, camera and location.", 14, "Quiet");
                note.Margin = new Thickness(0, 6, 0, 18);
                note.TextAlignment = TextAlignment.Center;
                Id(note, "EmptyNote");
                words.Children.Add(note);
                var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
                Button start = Action(windowsSettingsOpen ? "Close it and scan" : failure != null ? "Try again" : "Scan this PC", () => Scan(windowsSettingsOpen || settings.CloseWindowsSettings), "CloseAndScan");
                start.Style = (Style)window.FindResource("Primary");
                buttons.Children.Add(start);
                if (windowsSettingsOpen)
                {
                    Button always = Action("Always do this", () => { settings.CloseWindowsSettings = true; Save(); Scan(true); });
                    always.Margin = new Thickness(8, 0, 0, 0);
                    buttons.Children.Add(always);
                }
                words.Children.Add(buttons);
            }
            page.Children.Add(words);
            return true;
        }

        void Loader(Panel body)
        {
            stepText = Text(null, 14, "Quiet");
            stepText.TextAlignment = TextAlignment.Center;
            stepText.Margin = new Thickness(0, 6, 0, 20);
            Id(stepText, "StepText");
            body.Children.Add(stepText);
            var bar = new ProgressBar { Width = 340, Maximum = 1 };
            bar.SetBinding(RangeBase.ValueProperty, new Binding("Value") { Source = progress, Mode = BindingMode.OneWay });
            AutomationProperties.SetName(bar, "Scan progress");
            Id(bar, "ScanProgress");
            body.Children.Add(bar);
            var steps = new Grid { Margin = new Thickness(0, 16, 0, 26) };
            for (int i = 0; i < Permissions.Length; i++)
            {
                var one = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = i == 0 ? HorizontalAlignment.Left : i == 1 ? HorizontalAlignment.Center : HorizontalAlignment.Right };
                one.Children.Add(stepMarks[i] = Glyph(null, "Quiet", new Thickness(0, 1, 7, 0), 14));
                one.Children.Add(stepNames[i] = Text(Permissions[i].ToString(), 13, "Quiet"));
                steps.Children.Add(one);
            }
            body.Children.Add(steps);
            TextBlock ask = Text("Please don't type until it's done.", 13, "Quiet");
            ask.TextAlignment = TextAlignment.Center;
            body.Children.Add(ask);
            UpdateSteps();
        }

        /// <summary>Ticks off each permission once it has been read.</summary>
        void UpdateSteps()
        {
            if (stepText == null) return;
            stepText.Text = StepName;
            for (int i = 0; i < Permissions.Length; i++)
            {
                bool done = step > i + 1;
                stepMarks[i].Text = done ? "\uE73E" : Glyphs[Permissions[i]];
                stepMarks[i].SetResourceReference(TextBlock.ForegroundProperty, done ? "Accent" : step == i + 1 ? "Ink" : "Quiet");
                stepNames[i].SetResourceReference(TextBlock.ForegroundProperty, step >= i + 1 ? "Ink" : "Quiet");
            }
        }

        List<AppRow> Flagged(DateTime cutoff) { return result.Rows.Where(r => Permissions.Any(p => settings.IsWorthALook(r, p, cutoff))).ToList(); }

        static bool UsedSince(AppRow row, Permission p, DateTime cutoff)
        {
            Use use;
            return row.Uses.TryGetValue(p, out use) && use.Since(cutoff);
        }

        string Span() { return period == Period.Week ? " in the last 7 days" : period == Period.Month ? " in the last 30 days" : period == Period.Year ? " in the last year" : ""; }

        static string Lower(string when) { return when.StartsWith("Today") || when.StartsWith("Yesterday") ? char.ToLowerInvariant(when[0]) + when.Substring(1) : when; }

        void Header(string title, bool periods)
        {
            TextBlock text = Text(title, 20, "Ink", FontWeights.Bold);
            text.FontFamily = Display;
            Id(text, "PageTitle");
            AutomationProperties.SetHeadingLevel(text, AutomationHeadingLevel.Level1);
            head.Children.Add(text);
            if (periods && !scanning && result != null)
            {
                FrameworkElement tabs = Choices("PageTab", "Period", (Period[])Enum.GetValues(typeof(Period)), p => PeriodNames[p], p => p.ToString(), period, p => { period = p; CloseDetails(); Show(); });
                tabs.Margin = new Thickness(0, 4, 0, 0);
                head.Children.Add(tabs);
            }
            else text.Margin = new Thickness(0, 0, 0, 13);
        }

        FrameworkElement Choices<T>(string style, string id, T[] choices, Func<T, string> label, Func<T, string> key, T chosen, Action<T> choose)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (T c in choices)
            {
                T choice = c;
                var one = new RadioButton { Style = (Style)window.FindResource(style), Content = label(c), GroupName = id, IsChecked = Equals(c, chosen) };
                Id(one, id + key(c));
                one.Checked += delegate { choose(choice); };
                row.Children.Add(one);
            }
            ((FrameworkElement)row.Children[row.Children.Count - 1]).Margin = new Thickness(0);
            return row;
        }

        static Border Ruled(UIElement row)
        {
            var line = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Child = row };
            line.SetResourceReference(Border.BorderBrushProperty, "Line");
            return line;
        }

        static Grid TableRow()
        {
            var grid = new Grid { MinHeight = 52 };
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            foreach (int width in TableColumns) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width) });
            return grid;
        }

        Grid TableHead(string first)
        {
            Grid head = TableRow();
            head.MinHeight = 34;
            TextBlock name = Text(first, 13, "Quiet");
            name.VerticalAlignment = VerticalAlignment.Center;
            head.Children.Add(name);
            for (int i = 0; i < Permissions.Length; i++)
            {
                TextBlock cell = Text(Permissions[i].ToString(), 13, "Quiet");
                cell.VerticalAlignment = VerticalAlignment.Center;
                Place(head, cell, i + 1);
            }
            return head;
        }

        static void Place(Grid grid, FrameworkElement child, int column)
        {
            Grid.SetColumn(child, column);
            grid.Children.Add(child);
        }

        static TextBlock Text(string text, double size, string colour, FontWeight? weight = null)
        {
            var t = new TextBlock { FontSize = size, TextWrapping = TextWrapping.Wrap, FontWeight = weight ?? FontWeights.Normal };
            if (text != null) t.Text = text;
            t.SetResourceReference(TextBlock.ForegroundProperty, colour);
            return t;
        }

        static void Trim(TextBlock t) { t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; }

        TextBlock Glyph(string glyph, string colour, Thickness margin, double size = 16)
        {
            var t = new TextBlock { Style = (Style)window.FindResource("Glyph"), Margin = margin, FontSize = size };
            if (glyph != null) t.Text = glyph;
            t.SetResourceReference(TextBlock.ForegroundProperty, colour);
            return t;
        }

        FrameworkElement Icon(string id, string name, double size)
        {
            AppRow seen = result == null ? null : result.Rows.FirstOrDefault(r => r.Id == id);
            return seen != null ? Icon(seen, size) : Icon(AppIcon.For(new AppRow { Id = id, IsDesktop = PageParser.IsDesktopId(id) }), name, size);
        }

        FrameworkElement Icon(AppRow app, double size) { return Icon(result.Icons[app], app.Name, size); }

        FrameworkElement Icon(BitmapSource image, string name, double size)
        {
            if (image != null)
            {
                var picture = new Image { Source = image, Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center, ToolTip = name };
                RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
                // Some logos are plain white or black, to suit the Windows theme. Give those a backing they show up on.
                double brightness = AppIcon.Brightness(image);
                if (IsDark ? brightness > 0.12 : brightness < 0.85) return picture;
                picture.Width = picture.Height = size * 0.72;
                picture.HorizontalAlignment = HorizontalAlignment.Center;
                var backing = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size / 4), VerticalAlignment = VerticalAlignment.Center, Child = picture };
                backing.SetResourceReference(Border.BackgroundProperty, "Ink");
                return backing;
            }
            // No icon usually means the app is gone, so its initial stands in
            TextBlock letter = Text(name.Substring(0, 1).ToUpper(CultureInfo.CurrentCulture), size * 0.42, "Quiet", FontWeights.SemiBold);
            letter.HorizontalAlignment = HorizontalAlignment.Center;
            letter.VerticalAlignment = VerticalAlignment.Center;
            var tile = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size / 4), VerticalAlignment = VerticalAlignment.Center, Child = letter, ToolTip = name };
            tile.SetResourceReference(Border.BackgroundProperty, "Inset");
            return tile;
        }

        void Fact(string label, string text)
        {
            var row = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
            TextBlock name = Text(label, 14, "Quiet");
            name.Width = 118;
            DockPanel.SetDock(name, Dock.Left);
            row.Children.Add(name);
            row.Children.Add(Text(text, 14, "Ink"));
            page.Children.Add(row);
        }

        Button Action(string text, Action action, string id = null)
        {
            var b = new Button { Content = text };
            if (id != null) Id(b, id);
            b.Click += delegate
            {
                try { action(); }
                catch (System.ComponentModel.Win32Exception e) { status.Text = "Windows couldn't open that: " + e.Message; }
            };
            return b;
        }

        Button Small(string text, Action action, string id = null)
        {
            Button b = Action(text, action, id);
            b.Margin = new Thickness(0, 0, 8, 8);
            return b;
        }

        static void Id(DependencyObject element, string id) { AutomationProperties.SetAutomationId(element, id); }
        static void Open(string address) { Process.Start(new ProcessStartInfo(address) { UseShellExecute = true }); }
    }
}
