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
        Button fineTune;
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
            Action showPreset;
            page.Children.Add(PresetBar("AccessPreset", fineTune = Action("Fine-tune rules", () => GoToRules("Access", () => { GoTo(PageName.Access); fineTune.Focus(); }), "FineTune"), p => { settings.Use(p); Save(); ticks.Clear(); outcome = null; Redraw(); }, out showPreset));
            if (NothingToShow(46)) return;
            List<Suggestion> all = Suggestions();

            Button go = Action("", () => SwitchOff(all.Where(s => s.Ticked).ToList()), "SwitchOff");
            Action refresh = () =>
            {
                List<AppSwitch> chosen = all.Where(s => s.Ticked).Select(s => s.Switch).ToList();
                go.Content = chosen.Count == 0 ? "Nothing ticked" : "Switch off " + Things(chosen).Split(' ')[0];
                go.IsEnabled = chosen.Count > 0;
            };
            refresh();
            page.Children.Add(FixCard(all, go));
            if (all.Count > 0)
            {
                var list = new StackPanel();
                foreach (Suggestion s in all) list.Children.Add(SuggestionLine(s, refresh));
                // The card above says what these are, unless it's telling what the last change did
                page.Children.Add(Below(Card(outcome == null ? null : "On, but not expected by your rules", null, list)));
            }

            DateTime now = DateTime.Now;
            List<Change> undo = Access.CanUndo(Log.Changes, result.Reports), recent = Log.Changes.OrderByDescending(x => x.When).ToList();
            StackPanel off = ChangeLines(recent.Where(c => c.State != ChangeState.Undone), undo, now), undone = ChangeLines(recent.Where(c => c.State == ChangeState.Undone), undo, now);
            if (off.Children.Count > 0) page.Children.Add(Below(Card("Switched off by Shushit", undo.Count == 0 ? null : Action("Undo all", () => TurnOn(undo), "UndoAll"), off)));
            if (undone.Children.Count > 0) page.Children.Add(Fold("UndoneChanges", "Turned back on", Things(recent.Where(c => c.State == ChangeState.Undone).Select(c => c.Switch)), undone));

            page.Children.Add(StartsFold());
            page.Children.Add(LimitsFold());
        }

        static Border Below(Border card) { card.Margin = new Thickness(0, 10, 0, 0); return card; }

        Expander LimitsFold()
        {
            int desktop = result.Rows.Count(r => r.IsDesktop && r.Uses.Values.Any(u => u.On == true));
            var limits = new StackPanel();
            limits.Children.Add(Text("Windows gives most apps you installed yourself, like Chrome, Discord and most games, one shared switch for each permission. Shushit can tell you when one starts using your mic or camera.", M, "Quiet"));
            TextBlock rough = Text("Apps may still get your rough location after you switch it off.", M, "Quiet");
            rough.Margin = new Thickness(0, 6, 0, 0);
            limits.Children.Add(rough);
            if (!settings.Watch)
            {
                Button watch = Action("Turn on watching", () => { settings.Watch = true; Save(); ApplyWatching(); Redraw(); }, "AccessWatch");
                watch.HorizontalAlignment = HorizontalAlignment.Left;
                watch.Margin = new Thickness(0, 14, 0, 0);
                limits.Children.Add(watch);
            }
            return Fold("Limits", "Limits in Windows", (desktop == 0 ? "Some apps" : Wording.Count(desktop, "app", "apps")) + " can't be switched off one by one", limits);
        }

        /// <summary>Wide enough for the longest button, so both lists on the page line up.</summary>
        const string ButtonColumn = "124";

        static T AtEnd<T>(T element) where T : FrameworkElement { element.HorizontalAlignment = HorizontalAlignment.Right; return Middle(element); }

        FrameworkElement SuggestionLine(Suggestion s, Action refresh)
        {
            Grid row = Split("36,*,116," + ButtonColumn, "56");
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
            Put(row, AtEnd(keep), 3, 0);
            return row;
        }

        StackPanel SwitchName(AppSwitch s)
        {
            var both = new StackPanel { Orientation = Orientation.Horizontal };
            both.Children.Add(Glyph(Glyphs[s.Permission], "Quiet", M, new Thickness(0, 0, 8, 0)));
            both.Children.Add(Middle(Text(s.Permission.ToString(), M, "Ink")));
            return both;
        }

        /// <summary>The page's one main action. Purple only while there is something to do.</summary>
        Border FixCard(List<Suggestion> all, Button go)
        {
            bool any = all.Count > 0;
            int apps = all.Select(s => s.App).Distinct().Count();
            var body = new DockPanel();
            if (any)
            {
                go.Style = (Style)window.FindResource("OnPrimary");
                go.Margin = new Thickness(24, 0, 0, 0);
                Side(body, Middle(go), Dock.Right);
            }
            TextBlock words = Text(outcome ?? (any ? apps + (apps == 1 ? " app has" : " apps have") + " access your rules don't expect." : "Nothing to switch off."), L, "Ink"),
                under = Text(!any ? "Every app you can switch off here fits your rules." : "You can undo it at any time." + (all.Any(s => s.Switch.Permission == Permission.Location) ? " Apps may still get a rough location." : ""), M, "Quiet");
            words.LineHeight = 27;
            under.Margin = new Thickness(0, 4, 0, 0);
            Id(words, "AccessSummary");
            if (!any) Id(under, "NoSuggestions");
            var both = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            both.Children.Add(words);
            both.Children.Add(under);
            body.Children.Add(both);
            Border card = Card(null, null, body);
            if (!any) return card;
            words.Foreground = Brushes.White;
            under.Foreground = Paint("#D9FFFFFF");
            card.BorderThickness = new Thickness(0);
            card.SetResourceReference(Border.BackgroundProperty, "Primary");
            return card;
        }

        /// <summary>What starts with Windows, the ones that used something first.</summary>
        Expander StartsFold()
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
            Button change = Action("Change in Windows", () => Open("ms-settings:startupapps"), "StartupApps");
            change.HorizontalAlignment = HorizontalAlignment.Left;
            change.Margin = new Thickness(0, 10, 0, 0);
            list.Children.Add(change);
            return Fold("Starts", "Starts with Windows", apps.Count == 0 ? null : Wording.Count(apps.Count, "app", "apps"), list);
        }

        StackPanel ChangeLines(IEnumerable<Change> changes, List<Change> undo, DateTime now)
        {
            var list = new StackPanel();
            foreach (Change c in changes.Take(40))
            {
                Change change = c;
                Grid row = Split("*,116," + ButtonColumn, "56");
                string when = Wording.When(new Use { Last = c.When }, now, CultureInfo.CurrentCulture);
                DockPanel name = IconAndName(Icon(c.Switch.Id, c.Switch.Name, 32), c.Switch.Name, when + ". " + c.Reason);
                name.ToolTip = c.Reason;
                Put(row, Middle(name), 0, 0);
                Put(row, Middle(SwitchName(c.Switch)), 1, 0);
                if (undo.Contains(c))
                {
                    Button back = Action("Turn back on", () => TurnOn(new[] { change }), "Undo" + c.Switch.Page + c.Switch.Name);
                    AutomationProperties.SetName(back, "Turn " + Name(c.Switch.Permission) + " back on for " + c.Switch.Name);
                    Put(row, AtEnd(back), 2, 0);
                }
                else if (c.State != ChangeState.Undone) Put(row, AtEnd(Text(c.State == ChangeState.Pending ? "Not confirmed" : Access.IsOn(result.Reports, c.Switch) == null ? "App removed" : "Back on", S, "Quiet")), 2, 0);
                list.Children.Add(row);
            }
            return list;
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
            // In the middle of an undo, the switch is meant to come back. In Shush mode it can't be pressed.
            if (scanning || shush != null || shushBusy) return;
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
            if (settings.Introduced || result == null || Alone) return false;
            settings.Introduced = true;
            Save();
            outcome = Access.FirstLook(Suggestions());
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

        /// <summary>True once the installer or uninstaller has asked it to go.</summary>
        bool leaving;

        bool IsUsual { get { return string.Equals(settingsPath, Settings.DefaultPath, StringComparison.OrdinalIgnoreCase); } }

        void Leave(string how)
        {
            leaving = true;
            // Whatever is going on is finished first
            if (!scan.IsEnabled && shush == null && !shushBusy) { afterwards = () => Leave(how); return; }
            if (how == Leaving.Back) { Reveal(); PutBack(); return; }
            if (EndShushFirst(() => Leave(how))) return;
            if (how == Leaving.Keep) Leaving.Detach(settingsPath, IsUsual, System.Reflection.Assembly.GetExecutingAssembly().Location);
            Quit();
        }

        /// <summary>Goes if everything is back. If not, it stays and shows what isn't.</summary>
        void FinishLeaving()
        {
            leaving = false;
            if (result != null) { Access.Finish(Log.Changes, result.Reports); SaveLog(); }
            if (!Leaving.IsUnfinished(settingsPath, Leaving.Back)) { Quit(); return; }
            Show();
            window.Activate();
        }

        /// <summary>Leaves this PC as if Shushit had never changed anything.</summary>
        void PutBack()
        {
            const string Done = "Everything is back as it was. You can uninstall Shushit now.";
            if (!scan.IsEnabled || EndShushFirst(PutBack)) return;
            Leaving.Detach(settingsPath, IsUsual, System.Reflection.Assembly.GetExecutingAssembly().Location);
            linkTrouble = null;
            settings.Watch = settings.KeepOff = false;
            ApplyWatching();
            Save();
            if (Log.Changes.All(c => c.State == ChangeState.Undone)) { if (leaving) { FinishLeaving(); return; } Redraw(); status.Text = Done; return; }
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
            catch (IOException e) { Problems.Note("Saving the undo list", e); status.Text = "Nothing was changed, because the undo list couldn't be saved: " + e.Message; }
            catch (UnauthorizedAccessException e) { Problems.Note("Saving the undo list", e); status.Text = "Nothing was changed, because the undo list couldn't be saved: " + e.Message; }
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
                    if (failed.Count > 0) Problems.Note(on ? "Turning access back on" : "Switching off access", failed.Count + " of " + switches.Count + " didn't change, on: " + string.Join(", ", failed.Select(s => s.Page).Distinct()));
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

        // ---------------------------------------------------------------- Starting

        Func<List<StartingApp>> readStarts;

        void KeepLink()
        {
            readSites = () => SiteNotes.ReadAll(Folder, DateTime.Now);
            readStarts = () => Starts.Read(ProgramInfo.NameOf);
            // The app may have been moved since
            if (Link.IsOn(Folder)) SetLink(true);
        }

        /// <summary>The buttons for one Store app, in its details.</summary>
        void AddSwitches(List<Button> buttons, AppRow app, IEnumerable<Permission> which)
        {
            if (app.IsDesktop) return;
            foreach (Permission p in which)
            {
                Permission permission = p;
                List<AppSwitch> on = result.Reports.Where(r => r.Permission == permission && r.AppsAllowed).Select(r => new AppSwitch { Permission = permission, Page = r.Page, Id = app.Id, Name = app.Name })
                    .Where(s => Access.IsOn(result.Reports, s) == true).ToList();
                List<Change> off = Access.CanUndo(Log.Changes, result.Reports).Where(c => c.Switch.Permission == permission && string.Equals(c.Switch.Id, app.Id, StringComparison.OrdinalIgnoreCase)).ToList();
                if (on.Count > 0) buttons.Add(Small("Switch off " + Name(p), () => SwitchOff(on.Select(s => new Suggestion { App = app, Switch = s, Reason = "Your choice." }).ToList()), "SwitchOff" + p));
                else if (off.Count > 0) buttons.Add(Small("Turn " + Name(p) + " back on", () => TurnOn(off), "TurnOn" + p));
            }
        }
    }
}
