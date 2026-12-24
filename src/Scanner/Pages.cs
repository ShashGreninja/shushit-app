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
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace PrivacyScanner
{
    sealed partial class MainWindow
    {
        static readonly int[] TableColumns = { 134, 134, 134, 36 };
        static readonly Dictionary<Permission, string> Glyphs = new Dictionary<Permission, string> {
            { Permission.Microphone, "\uE720" }, { Permission.Camera, "\uE722" }, { Permission.Location, "\uE707" } };
        static readonly Dictionary<Period, string> PeriodNames = new Dictionary<Period, string> {
            { Period.Week, "7 days" }, { Period.Month, "30 days" }, { Period.Year, "1 year" }, { Period.All, "All time" } };
        static readonly Dictionary<Preset, string> PresetNotes = new Dictionary<Preset, string> {
            { Preset.Relaxed, "Points out only apps the scanner doesn't recognise, and games using your camera or location." },
            { Preset.Balanced, "Points out anything unusual for that kind of app, like a game using your location." },
            { Preset.Strict, "Expects only the basics, like the mic for calls. Points out everything else." },
            { Preset.Custom, "Your own mix, changed from one of the presets." } };
        static readonly Dictionary<Category, string[]> CategoryNames = new Dictionary<Category, string[]> {
            { Category.Browser, new[] { "Browsers", "Chrome, Edge, Firefox" } },
            { Category.Calls, new[] { "Calls and messages", "Zoom, Teams, WhatsApp" } },
            { Category.Recording, new[] { "Recording and dictation", "OBS, Wispr Flow, Camera" } },
            { Category.Assistant, new[] { "AI assistants", "ChatGPT, Claude" } },
            { Category.Exam, new[] { "Exams and interviews", "Safe Exam Browser, HackerRank" } },
            { Category.Game, new[] { "Games", "Steam, Xbox, Rocket League" } },
            { Category.Windows, new[] { "Parts of Windows", "Weather, Windows Settings" } },
            { Category.Other, new[] { "Other apps it recognises", "Spotify, Whiteboard" } },
            { Category.Helper, new[] { "Shared helpers", "COM Surrogate, WebView2" } },
            { Category.Unknown, new[] { "Apps it doesn't recognise", "Anything not on its list" } } };

        Permission? only;
        bool onlyFlagged, picking;

        // ---------------------------------------------------------------- Overview

        void ShowOverview()
        {
            Header("Overview", PeriodPicker());
            if (NothingToShow()) return;
            DateTime now = DateTime.Now, cutoff = AppTable.Cutoff(period, now);
            List<AppRow> flagged = Flagged(cutoff);

            Grid top = Columns(2, 1);
            var hero = new StackPanel();
            hero.Children.Add(Text("Worth a look", 15, "HeroInk", FontWeights.SemiBold));
            TextBlock number = Text(flagged.Count.ToString(), 54, "HeroInk", FontWeights.SemiBold);
            number.FontFamily = Display;
            number.Margin = new Thickness(0, 6, 0, 0);
            Id(number, "FlaggedCount");
            hero.Children.Add(number);
            hero.Children.Add(Text(flagged.Count == 0
                ? "Every use" + Span() + " was something your rules expect."
                : (flagged.Count == 1 ? "app used" : "apps used") + " something your rules don't expect" + Span() + ".", 14, "HeroQuiet"));
            if (flagged.Count > 0)
            {
                Button review = Action("Review " + (flagged.Count == 1 ? "it" : "them"), () => { GoTo(PageName.Apps); onlyFlagged = true; Show(); }, "Review");
                review.SetResourceReference(Control.BackgroundProperty, "HeroInk");
                review.SetResourceReference(Control.ForegroundProperty, "Hero");
                review.Margin = new Thickness(0, 18, 0, 0);
                review.HorizontalAlignment = HorizontalAlignment.Left;
                hero.Children.Add(review);
            }
            Border heroCard = Card(hero);
            heroCard.SetResourceReference(Border.BackgroundProperty, "Hero");
            heroCard.BorderThickness = new Thickness(0);
            Place(top, heroCard, 0);

            var rules = new DockPanel { LastChildFill = false };
            var rulesText = new StackPanel();
            rulesText.Children.Add(Text("Your rules", 15, "Ink", FontWeights.SemiBold));
            TextBlock preset = Text(settings.Preset.ToString(), 26, "Ink", FontWeights.SemiBold);
            preset.FontFamily = Display;
            preset.Margin = new Thickness(0, 8, 0, 4);
            rulesText.Children.Add(preset);
            rulesText.Children.Add(Text(PresetNotes[settings.Preset], 13, "Quiet"));
            DockPanel.SetDock(rulesText, Dock.Top);
            rules.Children.Add(rulesText);
            Button change = Action("Change rules", () => GoTo(PageName.Rules));
            change.HorizontalAlignment = HorizontalAlignment.Left;
            change.Margin = new Thickness(0, 16, 0, 0);
            DockPanel.SetDock(change, Dock.Bottom);
            rules.Children.Add(change);
            Place(top, Card(rules), 1);
            page.Children.Add(top);

            Grid three = Columns(1, 1, 1);
            for (int i = 0; i < Permissions.Length; i++) Place(three, PermissionCard(Permissions[i], cutoff, now), i);
            page.Children.Add(three);

            List<AppRow> unused = result.Rows.Where(r => !r.IsDesktop && r.Uses.Values.Any(u => u.On == true) && !r.UsedSince(cutoff)).ToList();
            if (unused.Count > 0)
            {
                var body = new StackPanel();
                body.Children.Add(Text("Allowed, but not used" + Span(), 15, "Ink", FontWeights.SemiBold));
                TextBlock names = Text("Apps that still have permission: " + Wording.List(unused.Select(r => r.Name).ToArray()) + ". You can switch off any you don't need in Windows Settings.", 14, "Quiet");
                names.Margin = new Thickness(0, 6, 0, 0);
                body.Children.Add(names);
                page.Children.Add(Spaced(Card(body)));
            }
            page.Children.Add(Spaced(Card(GoodToKnow())));
        }

        Button PermissionCard(Permission p, DateTime cutoff, DateTime now)
        {
            List<AppRow> users = result.Rows.Where(r => UsedSince(r, p, cutoff)).OrderByDescending(r => r.Uses[p].Last ?? DateTime.MaxValue).ToList();
            var body = new StackPanel();
            var title = new StackPanel { Orientation = Orientation.Horizontal };
            title.Children.Add(Glyph(Glyphs[p], "Accent", new Thickness(0, 1, 9, 0)));
            title.Children.Add(Text(p.ToString(), 15, "Ink", FontWeights.SemiBold));
            body.Children.Add(title);
            TextBlock count = Text(Wording.Count(users.Count, "app", "apps"), 26, "Ink", FontWeights.SemiBold);
            count.FontFamily = Display;
            count.Margin = new Thickness(0, 10, 0, 2);
            Id(count, p + "Count");
            body.Children.Add(count);
            body.Children.Add(Text(users.Count == 0 ? "Not used" + Span() : "Last: " + users[0].Name + ", " + Lower(Wording.When(users[0].Uses[p], now, CultureInfo.CurrentCulture)), 13, "Quiet"));
            var icons = new StackPanel { Orientation = Orientation.Horizontal, Height = 28, Margin = new Thickness(0, 14, 0, 0) };
            foreach (AppRow r in users.Take(4)) { FrameworkElement icon = Icon(r, 26); icon.Margin = new Thickness(0, 0, 8, 0); icons.Children.Add(icon); }
            if (users.Count > 4) { TextBlock more = Text("+" + (users.Count - 4), 13, "Quiet"); more.VerticalAlignment = VerticalAlignment.Center; icons.Children.Add(more); }
            body.Children.Add(icons);
            var card = new Button { Style = (Style)window.FindResource("CardButton"), Content = body, ToolTip = "Show these apps" };
            AutomationProperties.SetName(card, p + ", " + count.Text + ". Show these apps");
            Id(card, p + "Card");
            card.Click += delegate { GoTo(PageName.Apps); only = p; Show(); };
            return card;
        }

        StackPanel GoodToKnow()
        {
            var body = new StackPanel();
            body.Children.Add(Text("Good to know", 15, "Ink", FontWeights.SemiBold));
            string[] on = result.Reports.Where(r => r.DesktopAllowed).Select(r => Name(r.Permission)).ToArray();
            var notes = new List<string>();
            notes.Add(on.Length == 0 ? "Desktop programs are blocked from your mic, camera and location."
                : "Desktop programs, like browsers and games, share one Windows switch per permission. It's on for your " + Wording.List(on) + ", so any of them can use it, listed here or not.");
            notes.AddRange(result.Reports.Where(r => !r.AppsAllowed).Select(r => "Your " + Name(r.Permission) + " is switched off for all apps in Windows."));
            notes.Add("Switching off location only hides your precise position on newer versions of Windows. Apps may still get an approximate one.");
            foreach (string note in notes) { TextBlock t = Text(note, 14, "Quiet"); t.Margin = new Thickness(0, 6, 0, 0); body.Children.Add(t); }
            return body;
        }

        // ---------------------------------------------------------------- Apps

        void ShowApps()
        {
            Header("Apps", PeriodPicker());
            if (NothingToShow()) return;
            DateTime now = DateTime.Now, cutoff = AppTable.Cutoff(period, now);
            List<AppRow> flagged = Flagged(cutoff);
            List<AppRow> shown = result.Rows.Where(r => (only == null ? r.UsedSince(cutoff) : UsedSince(r, only.Value, cutoff)) && (!onlyFlagged || flagged.Contains(r))).ToList();

            string thing = only == null ? "mic, camera or location" : Name(only.Value);
            TextBlock summary = Text((shown.Count == 0 ? "No app" : Wording.Count(shown.Count, "app", "apps")) + " used your " + thing + Span()
                + (onlyFlagged ? " in a way your rules don't expect" : "") + ". " + Coverage(cutoff), 14, "Quiet");
            Id(summary, "Summary");
            page.Children.Add(summary);

            var filters = new WrapPanel { Margin = new Thickness(0, 16, 0, 0) };
            filters.Children.Add(Segments("Flagged", new[] { false, true }, f => f ? "Worth a look (" + flagged.Count + ")" : "All apps", f => f ? "Yes" : "No", onlyFlagged, f => { onlyFlagged = f; Show(); }));
            var kinds = new[] { "Any" }.Concat(Permissions.Select(p => p.ToString())).ToArray();
            FrameworkElement kindPicker = Segments("Only", kinds, k => k == "Any" ? "Any permission" : k, k => k, only == null ? "Any" : only.ToString(),
                k => { only = k == "Any" ? (Permission?)null : (Permission)Enum.Parse(typeof(Permission), k); Show(); });
            kindPicker.Margin = new Thickness(12, 0, 0, 0);
            filters.Children.Add(kindPicker);
            page.Children.Add(filters);

            if (shown.Count > 0)
            {
                var table = new StackPanel();
                table.Children.Add(TableHead("App"));
                foreach (AppRow row in shown) table.Children.Add(AppLine(row, cutoff, now));
                page.Children.Add(Spaced(Card(table)));
            }
            List<AppRow> unused = onlyFlagged ? new List<AppRow>() : result.Rows.Where(r => !r.IsDesktop && !shown.Contains(r) && r.Uses.Any(u => u.Value.On == true && (only == null || u.Key == only))).ToList();
            if (unused.Count > 0)
            {
                var table = new StackPanel();
                table.Children.Add(Text("Allowed, but not used" + Span(), 15, "Ink", FontWeights.SemiBold));
                TextBlock note = Text("These still have permission. If you don't need one of them to, switch it off in Windows Settings.", 14, "Quiet");
                note.Margin = new Thickness(0, 4, 0, 6);
                table.Children.Add(note);
                foreach (AppRow row in unused) table.Children.Add(AppLine(row, cutoff, now));
                page.Children.Add(Spaced(Card(table)));
            }
        }

        string Coverage(DateTime cutoff)
        {
            const string meaning = "Times show each app's latest use.";
            DateTime? oldest = AppTable.Oldest(result.Rows);
            if (oldest == null || oldest < cutoff || period == Period.Week || period == Period.Month) return meaning;
            return meaning + " The oldest one Windows still has is from " + oldest.Value.ToString("d MMM yyyy", CultureInfo.CurrentCulture) + ".";
        }

        Border AppLine(AppRow app, DateTime cutoff, DateTime now)
        {
            Grid grid = TableRow();
            var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 7, 12, 7) };
            TextBlock name = Text(app.Name, 14, "Ink", FontWeights.SemiBold);
            Trim(name);
            name.ToolTip = app.Name;
            names.Children.Add(name);
            bool flagged = Permissions.Any(p => settings.IsWorthALook(app, p, cutoff));
            string owner = app.Owner == null ? null : app.Owner == "Windows" ? "Part of Windows" : "Installed with " + app.Owner;
            if (flagged || owner != null)
            {
                TextBlock detail = Text(null, 12, "Quiet");
                Trim(detail);
                if (flagged) { var tag = new Run("Worth a look"); tag.SetResourceReference(TextElement.ForegroundProperty, "Warn"); detail.Inlines.Add(tag); }
                if (owner != null) detail.Inlines.Add(new Run((flagged ? "   " : "") + owner));
                names.Children.Add(detail);
            }
            var first = new DockPanel();
            FrameworkElement icon = Icon(app, 30);
            DockPanel.SetDock(icon, Dock.Left);
            first.Children.Add(icon);
            first.Children.Add(names);
            grid.Children.Add(first);
            for (int i = 0; i < Permissions.Length; i++)
            {
                FrameworkElement cell = Cell(app, Permissions[i], cutoff, now);
                if (cell != null) Place(grid, cell, i + 1);
            }

            var holder = new StackPanel();
            var help = new ToggleButton { Style = (Style)window.FindResource("Help"), ToolTip = "What is this?", HorizontalAlignment = HorizontalAlignment.Right };
            AutomationProperties.SetName(help, "What is " + app.Name + "?");
            Place(grid, help, 4);
            holder.Children.Add(grid);
            help.Checked += async delegate
            {
                ProgramDetails details = await Task.Run(() => ProgramInfo.Describe(app));
                if (help.IsChecked == true && holder.Children.Count == 1) { holder.Children.Add(Explain(app, details, cutoff)); holder.BringIntoView(); }
            };
            help.Unchecked += delegate { if (holder.Children.Count > 1) holder.Children.RemoveAt(1); };
            var line = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Child = holder };
            line.SetResourceReference(Border.BorderBrushProperty, "Line");
            return line;
        }

        FrameworkElement Cell(AppRow app, Permission p, DateTime cutoff, DateTime now)
        {
            Use use;
            if (!app.Uses.TryGetValue(p, out use)) return null;
            if (!use.Happened)
            {
                if (app.IsDesktop || use.On == null) return null;
                TextBlock state = Text(use.On == true ? "Allowed" : "Off", 13, "Quiet");
                state.Margin = new Thickness(16, 0, 0, 0);
                state.VerticalAlignment = VerticalAlignment.Center;
                return state;
            }
            bool recent = use.Since(cutoff);
            var dot = new Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            if (recent) dot.SetResourceReference(Shape.FillProperty, settings.IsWorthALook(app, p, cutoff) ? "Warn" : "Accent");
            else { dot.StrokeThickness = 1.5; dot.SetResourceReference(Shape.StrokeProperty, "Scroll"); }
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(Text(Wording.When(use, now, CultureInfo.CurrentCulture), 13, recent ? "Ink" : "Quiet"));
            if (!app.IsDesktop && use.On == false) text.Children.Add(Text("Off now", 12, "Quiet"));
            var cell = new StackPanel { Orientation = Orientation.Horizontal, Background = Brushes.Transparent };
            if (use.Last != null) cell.ToolTip = use.Last.Value.ToString("f", CultureInfo.CurrentCulture);
            cell.Children.Add(dot);
            cell.Children.Add(text);
            return cell;
        }

        FrameworkElement Explain(AppRow app, ProgramDetails d, DateTime cutoff)
        {
            var body = new StackPanel();
            AppRule own = settings.RuleFor(app.Id);
            Fact(body, "What it is", d.What ?? (own != null ? "The scanner has no description of this app, but you've set your own rules for it."
                : "The scanner doesn't recognise this app yet. The details below and a web search can help."));
            Permission[] used = Permissions.Where(p => app.Uses.ContainsKey(p) && app.Uses[p].Happened).ToArray();
            Permission[] odd = used.Where(p => settings.IsWorthALook(app, p, cutoff)).ToArray();
            if (odd.Length > 0) Id(Fact(body, "Why point it out?", WhyFlagged(app, own, odd)), "WhyFlagged");
            foreach (Permission p in used)
            {
                string reason;
                if (d.Known == null) reason = "Would you expect this app to use your " + Name(p) + "? If not, look it up.";
                else if (!d.Known.Reasons.TryGetValue(p, out reason)) reason = "There's no obvious reason for this one. It's worth checking.";
                Fact(body, "Why " + Name(p) + "?", reason);
            }
            if (app.Category == Category.Helper) FindWhoAsked(app, Fact(body, "Who asked for it?", "Checking what else was running\u2026"));
            Fact(body, "Made by", d.MadeBy);
            if (app.IsDesktop) Fact(body, "Where it is", d.Where);

            var buttons = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            if (odd.Length > 0) buttons.Children.Add(Small("This is fine", () => MarkFine(app, odd), "MarkFine"));
            buttons.Children.Add(Small(own == null ? "Set its rules" : "Change its rules", () => { AddRule(app.Id, app.Name, app.Category); GoTo(PageName.Rules); }, "SetRules"));
            buttons.Children.Add(Small("Search the web", () => Open("https://duckduckgo.com/?q=" + Uri.EscapeDataString(d.Query))));
            if (app.IsDesktop && File.Exists(app.Id)) buttons.Children.Add(Small("Show the file", () => Process.Start("explorer.exe", "/select,\"" + app.Id + "\"")));
            foreach (Permission p in Permissions.Where(p => used.Contains(p) || (!app.IsDesktop && app.Uses.ContainsKey(p) && app.Uses[p].On == true)))
            {
                Permission permission = p;
                buttons.Children.Add(Small("Windows " + Name(p) + " settings", () => Open(SettingsReader.PageFor(permission))));
            }
            body.Children.Add(buttons);
            body.Children.Add(Text("Searching opens your browser and sends only these words to DuckDuckGo: " + d.Query, 12, "Quiet"));
            var panel = new Border { CornerRadius = new CornerRadius(14), Padding = new Thickness(18, 16, 18, 14), Margin = new Thickness(0, 2, 0, 16), Child = body };
            panel.SetResourceReference(Border.BackgroundProperty, "Panel");
            return panel;
        }

        static async void FindWhoAsked(AppRow app, TextBlock target)
        {
            Id(target, "WhoAsked");
            const string limit = "Windows doesn't record who asked. ";
            try
            {
                List<string> clues = await Task.Run(() => Clues.For(app));
                target.Text = limit + (clues.Count == 0 ? "Nothing else useful was logged at the time either." : string.Join(" ", clues));
            }
            catch (Exception e) { target.Text = limit + "Looking for clues didn't work: " + e.Message; }
        }

        /// <summary>The rule behind the flag, in words.</summary>
        string WhyFlagged(AppRow app, AppRule own, Permission[] odd)
        {
            string things = Wording.List(odd.Select(p => Name(p)).ToArray());
            if (own != null) return "You set your own rule to point out this app's " + things + " use.";
            string rules = settings.Preset == Preset.Custom ? "your rules" : "the " + settings.Preset + " rules";
            return app.Category == Category.Unknown
                ? "It isn't on the scanner's list of known apps, and " + rules + " point out " + things + " use by any app that isn't. That doesn't mean it's doing anything wrong."
                : "It counts as \"" + CategoryNames[app.Category][0] + "\", and " + rules + " don't expect those to use your " + things + ". That doesn't mean it's doing anything wrong.";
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
            Header("Rules", null);
            page.Children.Add(Text("Rules decide which apps get pointed out as worth a look. They don't block anything: this version only reads, so to stop an app you still use Windows Settings.", 14, "Quiet"));

            Grid presets = Columns(1, 1, 1);
            var cards = new Dictionary<Preset, RadioButton>();
            var toggles = new List<Action>();
            TextBlock mix = Text(null, 13, "Quiet");
            Id(mix, "PresetState");
            Action refresh = null;
            bool refreshing = false;
            foreach (Preset p in new[] { Preset.Relaxed, Preset.Balanced, Preset.Strict })
            {
                Preset choice = p;
                var body = new StackPanel();
                TextBlock name = Text(p.ToString(), 18, "Ink", FontWeights.SemiBold);
                name.FontFamily = Display;
                body.Children.Add(name);
                TextBlock note = Text(PresetNotes[p], 13, "Quiet");
                note.Margin = new Thickness(0, 6, 0, 0);
                body.Children.Add(note);
                var card = new RadioButton { Style = (Style)window.FindResource("PresetCard"), Content = body };
                AutomationProperties.SetName(card, p + ". " + PresetNotes[p]);
                Id(card, "Preset" + p);
                card.Checked += delegate { if (refreshing) return; settings.Use(choice); Save(); refresh(); };
                cards[p] = card;
                Place(presets, card, (int)p);
            }
            page.Children.Add(presets);

            page.Children.Add(Spaced(Card(YourApps())));

            var table = new StackPanel();
            table.Children.Add(Text("What each kind of app may use", 15, "Ink", FontWeights.SemiBold));
            mix.Margin = new Thickness(0, 4, 0, 10);
            table.Children.Add(mix);
            table.Children.Add(TableHead("Kind of app"));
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
                var line = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Child = row };
                line.SetResourceReference(Border.BorderBrushProperty, "Line");
                table.Children.Add(line);
            }
            page.Children.Add(Spaced(Card(table)));

            refresh = () =>
            {
                refreshing = true;
                foreach (var card in cards) card.Value.IsChecked = settings.Preset == card.Key;
                foreach (Action t in toggles) t();
                mix.Text = settings.Preset == Preset.Custom
                    ? "Custom: you've changed these from a preset. Pick a preset above to go back to it."
                    : "These are the " + settings.Preset + " rules. Click any of them to change it.";
                refreshing = false;
            };
            refresh();
        }

        ToggleButton RuleToggle(string who, string id, Permission p, Action<bool> change)
        {
            var toggle = new ToggleButton { Style = (Style)window.FindResource("Rule"), VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(toggle, who + " may use your " + Name(p));
            Id(toggle, "Rule" + id + p);
            RoutedEventHandler changed = delegate { change(toggle.IsChecked == true); };
            toggle.Checked += changed;
            toggle.Unchecked += changed;
            return toggle;
        }

        StackPanel YourApps()
        {
            var body = new StackPanel();
            List<AppRule> own = settings.AppRules;
            Button add = Small(picking ? "Cancel" : "Add an app", () => { picking = !picking; Redraw(); }, "AddApp");
            add.Margin = new Thickness(0);
            Option(body, "Your apps", "Give an app its own rules. They win over the rules for its kind, and stay when you switch presets.", add, true);
            if (picking) body.Children.Add(AppPicker());
            if (own.Count == 0) return body;
            Grid head = TableHead("App");
            head.Margin = new Thickness(0, 8, 0, 0);
            body.Children.Add(head);
            foreach (AppRule r in own)
            {
                AppRule rule = r;
                Grid row = TableRow();
                var first = new DockPanel();
                FrameworkElement icon = Icon(rule.Id, rule.Name, 30);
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
                        on => { if (on) rule.Expected.Add(permission); else rule.Expected.Remove(permission); Save(); });
                    // Set before it can be clicked, so this only saves what is already saved
                    toggle.IsChecked = rule.Expected.Contains(permission);
                    Place(row, toggle, i + 1);
                }
                Button remove = Small(null, () => { settings.RemoveRule(rule.Id); Save(); Redraw(); }, "Remove" + rule.Name);
                remove.Content = Glyph("\uE711", "Quiet", new Thickness(0));
                remove.Padding = new Thickness(8);
                remove.Margin = new Thickness(0);
                remove.HorizontalAlignment = HorizontalAlignment.Right;
                remove.VerticalAlignment = VerticalAlignment.Center;
                remove.ToolTip = "Remove these rules and go back to the ones for its kind";
                AutomationProperties.SetName(remove, "Remove the rules for " + rule.Name);
                Place(row, remove, 4);
                var line = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Child = row };
                line.SetResourceReference(Border.BorderBrushProperty, "Line");
                body.Children.Add(line);
            }
            return body;
        }

        FrameworkElement AppPicker()
        {
            var body = new StackPanel();
            TextBlock label = Text("Pick an app, or type to find one", 13, "Quiet");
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
                if (matches.Count == 0) list.Children.Add(Text(result == null ? "Scan this PC to list its apps here, or choose a program file."
                    : "No other app by that name in the last scan. You can choose its program file instead.", 13, "Quiet"));
            };
            search.TextChanged += delegate { fill(); };
            fill();
            body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 270, Margin = new Thickness(0, 10, 0, 0), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
            var panel = new Border { CornerRadius = new CornerRadius(14), Padding = new Thickness(14), Margin = new Thickness(0, 14, 0, 0), Child = body };
            panel.SetResourceReference(Border.BackgroundProperty, "Panel");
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
            var pick = new Button { Style = (Style)window.FindResource("PickRow"), Content = row };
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
            Header("Settings", null);
            page.Children.Add(Text("Changes are saved as you make them.", 14, "Quiet"));

            var scanning = Section("Scanning");
            Option(scanning, "Scan when the app opens", "Off: nothing happens until you press the scan button.",
                Switch("ScanOnOpen", settings.ScanOnOpen, on => settings.ScanOnOpen = on), true);
            Option(scanning, "Close Windows Settings before a scan", "The scanner reads the history from Windows Settings, and needs to open it fresh. Changes there save by themselves, but text you're halfway through typing would be lost. Off: it asks you first.",
                Switch("CloseWindowsSettings", settings.CloseWindowsSettings, on => settings.CloseWindowsSettings = on), false);

            var display = Section("Display");
            Option(display, "Starting period", "What the app shows first. You can switch at any time without scanning again.",
                Segments("StartPeriod", (Period[])Enum.GetValues(typeof(Period)), p => PeriodNames[p], p => p.ToString(), settings.Period, p => { settings.Period = period = p; Save(); }), true);
            Option(display, "Theme", null,
                Segments("Theme", (Theme[])Enum.GetValues(typeof(Theme)), t => t == Theme.Windows ? "Same as Windows" : t.ToString(), t => t.ToString(), settings.Theme, t => { settings.Theme = t; Save(); ApplyTheme(); }), false);

            var rules = Section("Rules");
            Option(rules, "Preset: " + settings.Preset, PresetNotes[settings.Preset], Small("Change rules", () => GoTo(PageName.Rules)), true);

            var limits = Section("What this app can do");
            Fact(limits, "It reads", "Which apps used your mic, camera and location, when they last did, and whether they're allowed to.");
            Fact(limits, "It never", "Changes a permission, blocks an app, runs in the background or starts with Windows.");
            Fact(limits, "It sends", "Nothing, unless you press \"Search the web\". That sends the app's file name and maker to DuckDuckGo.");
            Fact(limits, "It keeps", "Your choices on this page and the Rules page, in " + settingsPath);
            var buttons = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            buttons.Children.Add(Small("Reset all settings", ResetAll, "ResetAll"));
            limits.Children.Add(buttons);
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

        StackPanel Section(string title)
        {
            var body = new StackPanel();
            TextBlock heading = Text(title, 15, "Ink", FontWeights.SemiBold);
            heading.Margin = new Thickness(0, 0, 0, 10);
            AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level2);
            body.Children.Add(heading);
            page.Children.Add(Spaced(Card(body)));
            return body;
        }

        void Option(Panel body, string title, string note, FrameworkElement control, bool first)
        {
            var row = new DockPanel { Margin = new Thickness(0, first ? 0 : 18, 0, 0) };
            control.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(control, Dock.Right);
            if (control is ToggleButton) AutomationProperties.SetName(control, title);
            row.Children.Add(control);
            var text = new StackPanel { Margin = new Thickness(0, 0, 28, 0), VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(Text(title, 14, "Ink", FontWeights.SemiBold));
            if (note != null) { TextBlock n = Text(note, 13, "Quiet"); n.Margin = new Thickness(0, 2, 0, 0); text.Children.Add(n); }
            row.Children.Add(text);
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

        // ---------------------------------------------------------------- Shared pieces

        static readonly FontFamily Display = new FontFamily("Segoe UI Variable Display, Segoe UI");

        /// <summary>Explains an empty page, before the first scan or after one that failed.</summary>
        bool NothingToShow()
        {
            if (result != null) return false;
            var body = new StackPanel();
            bool busy = !scan.IsEnabled;
            TextBlock title = Text(busy ? "Reading your app history" : windowsSettingsOpen ? "Close Windows Settings first?" : failure != null ? "The scan didn't finish" : "Ready when you are", 20, "Ink", FontWeights.SemiBold);
            title.FontFamily = Display;
            Id(title, "EmptyTitle");
            body.Children.Add(title);
            TextBlock note = Text(busy ? "This takes about six seconds. Hold off typing until it's done."
                : failure ?? "Press \"Scan this PC\" to see which apps have used your mic, camera and location.", 14, "Quiet");
            note.Margin = new Thickness(0, 6, 0, 0);
            Id(note, "EmptyNote");
            body.Children.Add(note);
            if (windowsSettingsOpen)
            {
                var buttons = new WrapPanel { Margin = new Thickness(0, 16, 0, 0) };
                buttons.Children.Add(Small("Close it and scan", () => Scan(true), "CloseAndScan"));
                buttons.Children.Add(Small("Always do this", () => { settings.CloseWindowsSettings = true; Save(); Scan(true); }));
                body.Children.Add(buttons);
            }
            page.Children.Add(Spaced(Card(body)));
            return true;
        }

        List<AppRow> Flagged(DateTime cutoff) { return result.Rows.Where(r => Permissions.Any(p => settings.IsWorthALook(r, p, cutoff))).ToList(); }

        static bool UsedSince(AppRow row, Permission p, DateTime cutoff)
        {
            Use use;
            return row.Uses.TryGetValue(p, out use) && use.Since(cutoff);
        }

        string Span() { return period == Period.Week ? " in the last 7 days" : period == Period.Month ? " in the last 30 days" : period == Period.Year ? " in the last year" : ""; }

        static string Lower(string when) { return when.StartsWith("Today") || when.StartsWith("Yesterday") ? char.ToLowerInvariant(when[0]) + when.Substring(1) : when; }

        void Header(string title, FrameworkElement right)
        {
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8), MinHeight = 38 };
            if (right != null) { DockPanel.SetDock(right, Dock.Right); right.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(right); }
            TextBlock text = Text(title, 28, "Ink", FontWeights.SemiBold);
            text.FontFamily = Display;
            Id(text, "PageTitle");
            AutomationProperties.SetHeadingLevel(text, AutomationHeadingLevel.Level1);
            row.Children.Add(text);
            page.Children.Add(row);
        }

        FrameworkElement PeriodPicker()
        {
            return Segments("Period", (Period[])Enum.GetValues(typeof(Period)), p => PeriodNames[p], p => p.ToString(), period, p => { period = p; Show(); });
        }

        FrameworkElement Segments<T>(string id, T[] choices, Func<T, string> label, Func<T, string> key, T chosen, Action<T> choose)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (T c in choices)
            {
                T choice = c;
                var segment = new RadioButton { Style = (Style)window.FindResource("Segment"), Content = label(c), GroupName = id, IsChecked = Equals(c, chosen) };
                Id(segment, id + key(c));
                segment.Checked += delegate { choose(choice); };
                row.Children.Add(segment);
            }
            var box = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(3), Child = row, HorizontalAlignment = HorizontalAlignment.Left };
            box.SetResourceReference(Border.BackgroundProperty, "Inset");
            return box;
        }

        static Grid TableRow()
        {
            var grid = new Grid { MinHeight = 58 };
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            foreach (int width in TableColumns) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width) });
            return grid;
        }

        Grid TableHead(string first)
        {
            Grid head = TableRow();
            head.MinHeight = 40;
            TextBlock name = Text(first, 13, "Quiet");
            name.VerticalAlignment = VerticalAlignment.Center;
            head.Children.Add(name);
            for (int i = 0; i < Permissions.Length; i++)
            {
                var cell = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                cell.Children.Add(Glyph(Glyphs[Permissions[i]], "Quiet", new Thickness(0, 1, 7, 0)));
                cell.Children.Add(Text(Permissions[i].ToString(), 13, "Quiet"));
                Place(head, cell, i + 1);
            }
            return head;
        }

        static Grid Columns(params int[] weights)
        {
            var grid = new Grid { Margin = new Thickness(-8, 16, -8, 0) };
            foreach (int w in weights) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) });
            return grid;
        }

        // Cards in a row get a gap; table cells keep whatever margin they have
        static void Place(Grid grid, FrameworkElement child, int column)
        {
            if (grid.Margin.Left < 0) child.Margin = new Thickness(8, 0, 8, 0);
            Grid.SetColumn(child, column);
            grid.Children.Add(child);
        }

        static Border Card(UIElement child)
        {
            var card = new Border { CornerRadius = new CornerRadius(20), Padding = new Thickness(22, 20, 22, 20), BorderThickness = new Thickness(1), Child = child };
            card.SetResourceReference(Border.BackgroundProperty, "Card");
            card.SetResourceReference(Border.BorderBrushProperty, "Line");
            return card;
        }

        static T Spaced<T>(T element) where T : FrameworkElement { element.Margin = new Thickness(0, 16, 0, 0); return element; }

        static TextBlock Text(string text, double size, string colour, FontWeight? weight = null)
        {
            var t = new TextBlock { FontSize = size, TextWrapping = TextWrapping.Wrap, FontWeight = weight ?? FontWeights.Normal };
            if (text != null) t.Text = text;
            t.SetResourceReference(TextBlock.ForegroundProperty, colour);
            return t;
        }

        static void Trim(TextBlock t) { t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; }

        TextBlock Glyph(string glyph, string colour, Thickness margin)
        {
            var t = new TextBlock { Style = (Style)window.FindResource("Glyph"), Text = glyph, Margin = margin };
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
                var backing = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(8), VerticalAlignment = VerticalAlignment.Center, Child = picture };
                backing.SetResourceReference(Border.BackgroundProperty, "Ink");
                return backing;
            }
            // No icon usually means the app is gone, so its initial stands in
            TextBlock letter = Text(name.Substring(0, 1).ToUpper(CultureInfo.CurrentCulture), 13, "Quiet");
            letter.HorizontalAlignment = HorizontalAlignment.Center;
            letter.VerticalAlignment = VerticalAlignment.Center;
            var tile = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(8), VerticalAlignment = VerticalAlignment.Center, Child = letter, ToolTip = name };
            tile.SetResourceReference(Border.BackgroundProperty, "Inset");
            return tile;
        }

        static TextBlock Fact(Panel body, string label, string text)
        {
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 9) };
            TextBlock name = Text(label, 14, "Quiet");
            name.Width = 138;
            DockPanel.SetDock(name, Dock.Left);
            row.Children.Add(name);
            TextBlock value = Text(text, 14, "Ink");
            row.Children.Add(value);
            body.Children.Add(row);
            return value;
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
            b.FontSize = 13;
            b.Padding = new Thickness(13, 6, 13, 7);
            b.Margin = new Thickness(0, 0, 8, 10);
            return b;
        }

        static void Id(DependencyObject element, string id) { AutomationProperties.SetAutomationId(element, id); }
        static void Open(string address) { Process.Start(new ProcessStartInfo(address) { UseShellExecute = true }); }
    }
}
