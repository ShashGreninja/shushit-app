using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;

namespace Shushit
{
    /// <summary>The Access page: turning off what apps don't need, and turning it back on. Not part of the Store version.</summary>
    sealed partial class MainWindow
    {
        ChangeLog log;
        /// <summary>What the last change did, in a sentence.</summary>
        string outcome;
        readonly Dictionary<string, bool> ticks = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        ChangeLog Log { get { return log ?? (log = new ChangeLog(ChangeLog.PathFor(settingsPath))); } }

        static string Key(AppSwitch s) { return s.Page + "|" + s.Id; }

        List<Suggestion> Suggestions()
        {
            List<Suggestion> all = Access.Suggest(result.Reports, result.Rows, settings, (app, p) => WhyFlagged(app, settings.RuleFor(app.Id), new[] { p }));
            foreach (Change c in Access.CameBack(Log.Changes, result.Reports))
                foreach (Suggestion s in all.Where(x => c.Switch.Is(x.Switch.Page, x.Switch.Id)))
                {
                    s.Ticked = true;
                    s.Reason = "You switched this off on " + c.When.ToString("d MMM", CultureInfo.CurrentCulture) + ", but it's back on.";
                }
            foreach (Suggestion s in all)
            {
                bool chosen;
                if (ticks.TryGetValue(Key(s.Switch), out chosen)) s.Ticked = chosen;
            }
            return all;
        }

        /// <summary>The two screen pages can each have a switch for the same app. To people that is one thing.</summary>
        static string Things(IEnumerable<AppSwitch> switches)
        {
            return Wording.Count(switches.Select(s => s.Id + s.Permission).Distinct(StringComparer.OrdinalIgnoreCase).Count(), "switch", "switches");
        }

        // ---------------------------------------------------------------- The page

        void ShowAccess()
        {
            Header("Access", false);
            if (NothingToShow()) return;
            List<Suggestion> all = Suggestions();
            Grid board = Split("*,10,320", "Auto");
            page.Children.Add(board);
            var left = new StackPanel();
            var right = new StackPanel();
            Put(board, left, 0, 0);
            Put(board, right, 2, 0);

            Button go = null;
            TextBlock count = null;
            Action refresh = () =>
            {
                List<AppSwitch> chosen = all.Where(s => s.Ticked).Select(s => s.Switch).ToList();
                go.Content = chosen.Count == 0 ? "Nothing ticked" : "Switch off " + Things(chosen).Split(' ')[0];
                go.IsEnabled = chosen.Count > 0;
                count.Text = all.Count == 0 ? "" : chosen.Count + " of " + all.Count + " ticked";
            };

            var list = new StackPanel();
            foreach (Suggestion s in all) list.Children.Add(SuggestionLine(s, refresh));
            if (all.Count == 0)
            {
                TextBlock none = Text("Nothing to switch off. Every Store app's access fits your rules.", M, "Quiet");
                Id(none, "NoSuggestions");
                list.Children.Add(none);
            }
            count = Text("", S, "Quiet");
            Id(count, "TickedCount");
            left.Children.Add(Card("On, but not expected by your rules", count, list));
            if (Log.Changes.Count > 0)
            {
                Border done = ChangesCard();
                done.Margin = new Thickness(0, 10, 0, 0);
                left.Children.Add(done);
            }

            Border starts = StartsCard();
            starts.Margin = new Thickness(0, 10, 0, 0);
            left.Children.Add(starts);

            go = Action("", () => SwitchOff(all.Where(s => s.Ticked).ToList()), "SwitchOff");
            right.Children.Add(FixCard(all, go));
            refresh();

            var presets = new StackPanel();
            Border careful = InBox(Choices("AccessPreset", new[] { Preset.Relaxed, Preset.Balanced, Preset.Strict }, p => p.ToString(), p => p.ToString(), settings.Preset, p => { settings.Use(p); Save(); ticks.Clear(); outcome = null; Redraw(); }));
            careful.HorizontalAlignment = HorizontalAlignment.Left;
            presets.Children.Add(careful);
            TextBlock about = Text(PresetNotes[settings.Preset], S, "Quiet");
            about.Margin = new Thickness(0, 12, 0, 0);
            presets.Children.Add(about);
            Border choose = Card("How careful?", null, presets);
            choose.Margin = new Thickness(0, 10, 0, 0);
            right.Children.Add(choose);

            int desktop = result.Rows.Count(r => r.IsDesktop && r.Uses.Values.Any(u => u.On == true));
            var limits = new StackPanel();
            limits.Children.Add(Text((desktop == 0 ? "Desktop apps" : Wording.Count(desktop, "desktop app", "desktop apps")) + " can't be switched off one by one. Windows gives them one shared switch. Shushit can tell you when one starts using your mic or camera.", S, "Quiet"));
            TextBlock rough = Text("Apps may still get your rough location after you switch it off.", S, "Quiet");
            rough.Margin = new Thickness(0, 8, 0, 0);
            limits.Children.Add(rough);
            if (!settings.Watch)
            {
                Button watch = Action("Turn on watching", () => { settings.Watch = true; Save(); ApplyWatching(); Redraw(); }, "AccessWatch");
                watch.HorizontalAlignment = HorizontalAlignment.Left;
                watch.Margin = new Thickness(0, 12, 0, 0);
                limits.Children.Add(watch);
            }
            Border other = Card("Limits in Windows", null, limits);
            other.Margin = new Thickness(0, 10, 0, 0);
            right.Children.Add(other);
        }

        FrameworkElement SuggestionLine(Suggestion s, Action refresh)
        {
            Grid row = Split("36,*,116,Auto", "56");
            var tick = new ToggleButton { Style = (Style)window.FindResource("Check"), IsChecked = s.Ticked, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
            AutomationProperties.SetName(tick, "Switch off " + Name(s.Switch.Permission) + " for " + s.App.Name + ". " + s.Reason);
            Id(tick, "Tick" + s.Switch.Page + s.App.Name);
            RoutedEventHandler changed = delegate { s.Ticked = ticks[Key(s.Switch)] = tick.IsChecked == true; refresh(); };
            tick.Checked += changed;
            tick.Unchecked += changed;
            Put(row, tick, 0, 0);
            DockPanel name = IconAndName(Icon(s.App, 32), s.App.Name, s.Reason);
            name.ToolTip = s.Reason;
            Put(row, Middle(name), 1, 0);
            Put(row, Middle(SwitchName(s.Switch)), 2, 0);
            Button keep = Action("Keep on", () => { MarkFine(s.App, new[] { s.Switch.Permission }); }, "Keep" + s.Switch.Page + s.App.Name);
            AutomationProperties.SetName(keep, "Keep " + Name(s.Switch.Permission) + " on for " + s.App.Name);
            Put(row, Middle(keep), 3, 0);
            return row;
        }

        StackPanel SwitchName(AppSwitch s)
        {
            var both = new StackPanel { Orientation = Orientation.Horizontal };
            both.Children.Add(Glyph(Glyphs[s.Permission], "Quiet", M, new Thickness(0, 0, 8, 0)));
            both.Children.Add(Middle(Text(s.Permission.ToString(), M, "Ink")));
            return both;
        }

        Border FixCard(List<Suggestion> all, Button go)
        {
            var body = new StackPanel();
            int apps = all.Select(s => s.App).Distinct().Count();
            string sentence = outcome ?? (all.Count == 0 ? "All tidy." : apps + (apps == 1 ? " app has" : " apps have") + " access your rules don't expect.");
            var words = new TextBlock { Text = sentence, FontSize = L, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, LineHeight = 27 };
            Id(words, "AccessSummary");
            body.Children.Add(words);
            if (all.Count > 0)
            {
                body.Children.Add(new TextBlock { Text = "You can undo it at any time.", FontSize = M, Foreground = Paint("#D9FFFFFF"), Margin = new Thickness(0, 6, 0, 0) });
                go.Style = (Style)window.FindResource("OnPrimary");
                go.HorizontalAlignment = HorizontalAlignment.Left;
                go.Margin = new Thickness(0, 18, 0, 0);
                body.Children.Add(go);
            }
            var card = new Border { Style = (Style)window.FindResource("CardBox"), BorderThickness = new Thickness(0), Child = body };
            card.SetResourceReference(Border.BackgroundProperty, "Primary");
            return card;
        }

        /// <summary>What starts with Windows, the ones that used something first.</summary>
        Border StartsCard()
        {
            var list = new StackPanel();
            var apps = readStarts().Select(a => new { App = a, Row = result.Rows.FirstOrDefault(r => string.Equals(r.Id, a.Id, StringComparison.OrdinalIgnoreCase)) })
                .Select(a => new { a.App, Used = a.Row == null ? new List<string>() : Permissions.Where(p => a.Row.Uses.ContainsKey(p) && a.Row.Uses[p].Happened).Select(Name).ToList() }).OrderByDescending(a => a.Used.Count).ToList();
            foreach (var a in apps)
            {
                DockPanel line = IconAndName(Icon(a.App.Id, a.App.Name, 32), a.App.Name, a.Used.Count == 0 ? null : "Has used your " + Wording.List(a.Used) + ".");
                line.MinHeight = 52;
                list.Children.Add(line);
            }
            if (apps.Count == 0) list.Children.Add(Text("Nothing Shushit can see.", M, "Quiet"));
            return Card("Starts with Windows", Action("Change in Windows", () => Open("ms-settings:startupapps"), "StartupApps"), list);
        }

        Border ChangesCard()
        {
            List<Change> undo = Access.CanUndo(Log.Changes, result.Reports);
            var list = new StackPanel();
            DateTime now = DateTime.Now;
            foreach (Change c in Log.Changes.OrderBy(x => x.State == ChangeState.Undone).ThenByDescending(x => x.When).Take(40))
            {
                Change change = c;
                Grid row = Split("*,116,Auto", "56");
                string when = Wording.When(new Use { Last = c.When }, now, CultureInfo.CurrentCulture);
                DockPanel name = IconAndName(Icon(c.Switch.Id, c.Switch.Name, 32), c.Switch.Name, when + ". " + c.Reason);
                name.ToolTip = c.Reason;
                Put(row, Middle(name), 0, 0);
                Put(row, Middle(SwitchName(c.Switch)), 1, 0);
                if (undo.Contains(c))
                {
                    Button back = Action("Turn back on", () => TurnOn(new[] { change }), "Undo" + c.Switch.Page + c.Switch.Name);
                    AutomationProperties.SetName(back, "Turn " + Name(c.Switch.Permission) + " back on for " + c.Switch.Name);
                    Put(row, Middle(back), 2, 0);
                }
                else Put(row, Middle(Text(c.State == ChangeState.Undone ? "Undone" : c.State == ChangeState.Pending ? "Not confirmed" : Access.IsOn(result.Reports, c.Switch) == null ? "App removed" : "Back on", S, "Quiet")), 2, 0);
                list.Children.Add(row);
            }
            return Card("Switched off by Shushit", undo.Count == 0 ? null : Action("Undo all", () => TurnOn(undo), "UndoAll"), list);
        }

        // ---------------------------------------------------------------- When it comes back

        System.Windows.Threading.DispatcherTimer changesTimer;
        readonly HashSet<string> told = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>What to do once the scan is completely over. Until then, nothing else can be started.</summary>
        Action afterwards;

        /// <summary>True while Shushit is switching something off again by itself.</summary>
        bool unattended;

        /// <summary>Windows or an app can turn a switch back on. Says so once, and changes it only for people who asked for that.</summary>
        void WatchChanges()
        {
            changesTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            changesTimer.Tick += delegate { LookForReturns(); };
            changesTimer.Start();
        }

        void LookForReturns()
        {
            // In the middle of an undo, the switch is meant to come back
            if (scanning) return;
            List<Change> back = Access.Returned(Log.Changes, settings, Access.Stored);
            told.RemoveWhere(k => !back.Any(c => Key(c.Switch) == k));
            if (SwitchOffAgain(back.Where(c => !c.Again && told.Contains(Key(c.Switch))).ToList())) return;
            foreach (Change c in back)
            {
                if (!told.Add(Key(c.Switch))) continue;
                Say(c.Switch.Name + (c.Switch.Permission == Permission.Screen ? " can capture your " : " can use your ") + Name(c.Switch.Permission) + " again", "You switched it off on " + c.When.ToString("d MMM", CultureInfo.CurrentCulture) + "." + (settings.KeepOff && !c.Again ? " Shushit will do that again when you're away. If you want it on, click." : " Click to look at it."),
                    () => { outcome = null; GoTo(PageName.Access); Scan(settings.CloseWindowsSettings); });
                return;
            }
        }

        void SetKeepOff(bool on)
        {
            settings.KeepOff = on;
            // Without watching, nobody would notice that something came back
            if (on && !settings.Watch) { settings.Watch = true; ApplyWatching(); Save(); Redraw(); }
        }

        /// <summary>Only after the person was told, only while nobody uses the PC, and only once for each switch.</summary>
        bool SwitchOffAgain(List<Change> back)
        {
            if (!settings.KeepOff || back.Count == 0 || !scan.IsEnabled || !Away.IsNow || monitor == null || monitor.Now.Count > 0 || HiddenSettings.IsOpen()) return false;
            // Written down before trying, so a failure can't turn into trying for ever
            foreach (Change c in back) c.Again = true;
            if (!SaveLog()) return false;
            unattended = true;
            Change(back.Select(c => c.Switch).ToList(), false, "", worked =>
            {
                if (worked.Count == 0) return;
                Say("Switched off again: " + Wording.List(worked.Select(w => w.Name + "'s " + Name(w.Permission)).Distinct().ToList()), "Something had turned it back on. If that was you, click to undo it.", () => GoTo(PageName.Access));
            });
            return true;
        }

        /// <summary>After the very first scan, shows what can be switched off instead of the charts.</summary>
        bool Introduce()
        {
            if (settings.Introduced || result == null || current == PageName.Rules || current == PageName.Settings) return false;
            settings.Introduced = true;
            Save();
            outcome = Access.FirstLook(result.Reports, Suggestions());
            if (outcome == null) return false;
            GoTo(PageName.Access);
            return true;
        }

        // ---------------------------------------------------------------- Doing it

        /// <summary>Written down first, so that whatever happens next, undo knows about it.</summary>
        void SwitchOff(IList<Suggestion> chosen)
        {
            if (!scan.IsEnabled || chosen.Count == 0) return;
            foreach (Suggestion s in chosen)
            {
                Log.Changes.RemoveAll(c => c.Switch.Is(s.Switch.Page, s.Switch.Id));
                Log.Changes.Add(new Change { Switch = s.Switch, When = DateTime.Now, Reason = s.Reason, State = ChangeState.Pending });
            }
            if (!SaveLog()) { log = null; return; }
            Change(chosen.Select(s => s.Switch).ToList(), false);
        }

        void TurnOn(IEnumerable<Change> changes, string then = "") { Change(changes.Select(c => c.Switch).ToList(), true, then); }

        // ---------------------------------------------------------------- Starting and leaving

        readonly Startup startup = new Startup();

        void SetStartup(bool on)
        {
            if (!on) { startup.TurnOff(); return; }
            startup.TurnOn(System.Reflection.Assembly.GetExecutingAssembly().Location);
            if (!settings.Watch) { settings.Watch = true; ApplyWatching(); Save(); Redraw(); }
        }

        /// <summary>Leaves this PC as if Shushit had never changed anything.</summary>
        void PutBack()
        {
            const string Done = "Everything is back as it was. You can uninstall Shushit now.";
            if (!scan.IsEnabled) return;
            startup.TurnOff();
            if (Link.IsOn(Folder)) SetLink(false);
            settings.Watch = settings.KeepOff = false;
            ApplyWatching();
            Save();
            if (Log.Changes.All(c => c.State == ChangeState.Undone)) { Redraw(); status.Text = Done; return; }
            GoTo(PageName.Access);
            // Only a scan knows what is still off
            Scan(settings.CloseWindowsSettings, null, () =>
            {
                List<Change> undo = Access.CanUndo(Log.Changes, result.Reports);
                List<Change> unseen = Access.Unseen(Log.Changes, result.Reports);
                string end = unseen.Count == 0 ? Done : "Windows didn't show " + Things(unseen.Select(c => c.Switch)) + " Shushit turned off. Try again before you uninstall.";
                if (undo.Count == 0) outcome = end; else afterwards = () => TurnOn(undo, " " + end);
            });
        }

        bool SaveLog()
        {
            try { Log.Save(); return true; }
            catch (IOException e) { status.Text = "Nothing was changed, because the undo list couldn't be saved: " + e.Message; }
            catch (UnauthorizedAccessException e) { status.Text = "Nothing was changed, because the undo list couldn't be saved: " + e.Message; }
            return false;
        }

        /// <summary>Presses the switches, then scans again. Only the scan decides what is reported as done.</summary>
        void Change(List<AppSwitch> switches, bool on, string then = "", Action<List<AppSwitch>> tell = null)
        {
            // Started by Windows, it may not have scanned yet
            List<PermissionReport> before = result == null ? new List<PermissionReport>() : result.Reports;
            changing = on ? "Turning access back on" : "Switching off access";
            Scan(settings.CloseWindowsSettings && !unattended,
                close => Switcher.Press(switches, on, close, s => window.Dispatcher.BeginInvoke(new Action(() => { changingNow = s.Name + ", " + Name(s.Permission); UpdateSteps(); }))),
                () =>
                {
                    if (on) { Access.Settle(Log.Changes, result.Reports, switches); SaveLog(); }
                    ticks.Clear();
                    List<AppSwitch> worked = switches.Where(s => Access.IsOn(result.Reports, s) == on).ToList(), failed = switches.Except(worked).ToList();
                    List<AppSwitch> others = Access.Unasked(before, result.Reports, switches);
                    outcome = (worked.Count == 0 ? "Nothing changed." : (on ? "Turned " + Things(worked) + " back on." : "Switched off " + Things(worked) + "."))
                        + (failed.Count == 0 ? "" : " " + Things(failed) + " didn't change. Try again.")
                        + (others.Count == 0 ? "" : " Also changed since the last scan: " + Wording.List(others.Select(s => s.Name + " (" + Name(s.Permission) + ")").ToArray()) + ".")
                        + (failed.Count == 0 ? then : "");
                    if (tell != null) tell(worked);
                });
        }

        /// <summary>Every scan also settles changes that were cut off before they could be checked.</summary>
        void AfterScan()
        {
            outcome = null;
            Access.Settle(Log.Changes, result.Reports, new List<AppSwitch>());
            if (File.Exists(ChangeLog.PathFor(settingsPath))) SaveLog();
        }

        // ---------------------------------------------------------------- Websites

        string Folder { get { return Path.GetDirectoryName(Path.GetFullPath(settingsPath)); } }

        Func<List<SiteNotes>> readSites;
        Func<List<StartingApp>> readStarts;

        void KeepLink()
        {
            readSites = () => SiteNotes.ReadAll(Folder, DateTime.Now);
            readStarts = () => Starts.Read(ProgramInfo.NameOf);
            // The app may have been moved since
            if (Link.IsOn(Folder)) SetLink(true);
        }

        void SetLink(bool on)
        {
            try { if (on) Link.TurnOn(Folder, System.Reflection.Assembly.GetExecutingAssembly().Location); else Link.TurnOff(Folder); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        /// <summary>The websites behind a browser, when its extension has told us.</summary>
        void AddSites(Panel body, AppRow app)
        {
            string browser = SiteNotes.BrowserOf(app.Id);
            if (browser == null) return;
            List<SiteUse> sites = SiteNotes.Latest(readSites(), browser);
            if (sites.Count == 0) return;
            Detail(body, "Which websites", string.Join("\n", sites.Take(6).Select(u => u.Site + ", " + Name(u.Permission) + ", " + (u.Ended == null ? "now" : Wording.When(new Use { Last = u.Started }, DateTime.Now, CultureInfo.CurrentCulture)))));
        }

        /// <summary>The buttons for one Store app, in its details.</summary>
        void AddSwitches(Panel buttons, AppRow app)
        {
            if (app.IsDesktop) return;
            foreach (Permission p in Permissions)
            {
                Permission permission = p;
                List<AppSwitch> on = result.Reports.Where(r => r.Permission == permission && r.AppsAllowed).Select(r => new AppSwitch { Permission = permission, Page = r.Page, Id = app.Id, Name = app.Name })
                    .Where(s => Access.IsOn(result.Reports, s) == true).ToList();
                List<Change> off = Access.CanUndo(Log.Changes, result.Reports).Where(c => c.Switch.Permission == permission && string.Equals(c.Switch.Id, app.Id, StringComparison.OrdinalIgnoreCase)).ToList();
                if (on.Count > 0) buttons.Children.Add(Small("Switch off " + Name(p), () => SwitchOff(on.Select(s => new Suggestion { App = app, Switch = s, Reason = "Your choice." }).ToList()), "SwitchOff" + p));
                else if (off.Count > 0) buttons.Children.Add(Small("Turn " + Name(p) + " back on", () => TurnOn(off), "TurnOn" + p));
            }
        }
    }
}
