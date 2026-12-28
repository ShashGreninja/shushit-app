using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace Shushit
{
    /// <summary>
    /// Shush mode on the home page: one button that turns the mic, camera and location off for every app, and back on later.
    /// Shush.cs decides and remembers. This shows it, and chooses the moment. Not part of the Store version.
    /// </summary>
    sealed partial class MainWindow
    {
        /// <summary>Nothing while Shush mode is off.</summary>
        Shush shush;
        AppWatch shushApp;
        bool shushLoaded, shushBusy, shushSettingsOpen, shushSaidStay;
        ShushEnd shushEnd;
        string shushTarget, shushTargetName;
        /// <summary>What to open once everything is off, when that isn't the program itself but a shortcut to it.</summary>
        string shushOpens;
        /// <summary>True while someone turns it on from the clock, the Start menu or a right-click, without the window.</summary>
        bool shushOutside;
        /// <summary>The last thing it did, the step it is at, and why it is waiting. All in words for the card.</summary>
        string shushSaid, shushStep, shushWait;
        double shushProgress;
        string shushQuestion, shushYes;
        Action onShushYes, afterShush;
        int shushFailures;
        DateTime shushRetry;
        Grid shushHost;
        /// <summary>The choices for when it ends, and the list of apps while that is open below them.</summary>
        StackPanel shushEnds;
        FrameworkElement shushList;
        string shushDrawn;
        DispatcherTimer shushTimer;
        Forms.NotifyIcon shushIcon;
        LiveMonitor shushMonitor;
        readonly ComeBack comeBack = new ComeBack();
        Func<Permission, string> readShush = p => Shush.Stored(p);

        static string Short(Permission p) { return p == Permission.Microphone ? "mic" : Name(p); }
        static string Short(IEnumerable<Permission> all) { return Wording.List(all.Select(Short).ToList()); }
        static string Are(ICollection<Permission> all) { return all.Count == 1 ? " is " : " are "; }

        // ---------------------------------------------------------------- The card

        FrameworkElement ShushCard()
        {
            shushHost = new Grid();
            DrawShush();
            return shushHost;
        }

        /// <summary>The home page shows no cards without a scan, but what is off now has to be seen, and turned back on.</summary>
        void ShushWithoutResults()
        {
            if (current != PageName.Home || result != null && !scanning || shush == null && !shushBusy && !shushOutside || overview == null) return;
            FrameworkElement card = ShushCard(), rest = overview;
            card.Height = 170;
            card.Margin = new Thickness(0, 0, 0, 10);
            page.Children.Insert(0, card);
            overview = null;
            rest.Height = Math.Max(370, Math.Floor(scroller.ActualHeight) - 180);
        }

        void DrawShush()
        {
            if (shushHost == null) return;
            bool focused = shushHost.IsKeyboardFocusWithin;
            ForgetShushList();
            shushHost.Children.Clear();
            shushHost.Children.Add(shushBusy ? ShushBusy() : shushQuestion != null ? ShushAsks() : shush != null ? ShushIsOn() : ShushIsOff());
            shushDrawn = ShushLooks();
            // Redrawing takes the button away that was just pressed
            if (focused) shushHost.Dispatcher.BeginInvoke(new Action(() => shushHost.MoveFocus(new TraversalRequest(FocusNavigationDirection.First))), DispatcherPriority.Input);
        }

        /// <summary>Everything that can change by itself, so the card is only drawn again when there's something new.</summary>
        string ShushLooks() { return shush == null ? "" : ShushSentence() + ShushUntil() + ShushTrouble() + shushSettingsOpen; }

        /// <summary>A big line, a small one under it, and buttons at the bottom next to a note.</summary>
        Border ShushBox(string title, FrameworkElement end, string big, string small, string note, params Button[] buttons)
        {
            var body = new DockPanel();
            var words = new StackPanel();
            TextBlock line = Text(big, L, "Ink");
            Id(line, "ShushText");
            words.Children.Add(line);
            if (small != null)
            {
                TextBlock under = Text(small, M, "Quiet");
                under.Margin = new Thickness(0, 4, 0, 0);
                Id(under, "ShushUnder");
                words.Children.Add(under);
            }
            Side(body, words, Dock.Top);
            Side(body, ShushFoot(Text(note ?? "", M, "Ink"), buttons), Dock.Bottom);
            body.Children.Add(new Border());
            return Card(title, end, body);
        }

        DockPanel ShushFoot(TextBlock text, params Button[] buttons)
        {
            var foot = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom };
            foreach (Button b in buttons)
            {
                b.Margin = new Thickness(row.Children.Count == 0 ? 0 : 8, 0, 0, 0);
                row.Children.Add(b);
            }
            Side(foot, row, Dock.Right);
            text.Margin = new Thickness(0, 0, 16, 0);
            text.VerticalAlignment = VerticalAlignment.Bottom;
            Id(text, "ShushNote");
            foot.Children.Add(text);
            return foot;
        }

        Button ShushMain(string text, Action action, string id)
        {
            Button b = Action(text, action, id);
            b.Style = (Style)window.FindResource("PrimaryButton");
            return b;
        }

        Border ShushIsOff()
        {
            var body = new DockPanel();
            TextBlock line = Text(shushSaid ?? "Turns your mic, camera and location off for every app.", M, shushSaid == null ? "Quiet" : "Ink");
            Id(line, "ShushText");
            Side(body, line, Dock.Top);
            shushEnds = Choices("ShushEnd", new[] { ShushEnd.Me, ShushEnd.Hour, ShushEnd.App }, e => e == ShushEnd.Me ? "Until I stop it" : e == ShushEnd.Hour ? "1 hour" : UntilItCloses(), e => e.ToString(), shushEnd, e => { shushEnd = e; });
            // Pressing it again picks another app
            ((RadioButton)shushEnds.Children[2]).Click += delegate { if (shushList == null) OpenShushList(); else CloseShushList(); };
            Border box = InBox(shushEnds);
            box.HorizontalAlignment = HorizontalAlignment.Left;
            box.VerticalAlignment = VerticalAlignment.Top;
            box.Margin = new Thickness(0, 14, 0, 0);
            Button on = ShushMain("Turn on", () => StartShush(false, false), "ShushOn");
            AutomationProperties.SetName(on, "Turn on Shush mode");
            Side(body, ShushFoot(Text("Doesn't cover screen capture. Apps may still guess a rough location, and malware might get around it.", S, "Quiet"), on), Dock.Bottom);
            body.Children.Add(box);
            return Card("Shush mode", null, body);
        }

        string UntilItCloses() { return shushTarget == null ? "Until an app closes" : "Until " + Cut(shushTargetName, 18) + " closes"; }

        static string Cut(string name, int most) { return name.Length <= most ? name : name.Substring(0, most - 1).TrimEnd() + "\u2026"; }

        Border ShushIsOn()
        {
            var signs = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (Permission p in ShushQuiet()) signs.Children.Add(Glyph(Glyphs[p], "Ink", M, new Thickness(12, 0, 0, 0)));
            var buttons = new List<Button>();
            bool partly = !shush.Ending && !shush.Damaged && shush.NotOff.Count > 0;
            if (partly) buttons.Add(Action("Try again", () => StartShush(false, true), "ShushAgain"));
            // The end is asked for already, so there is nothing to press unless something is in the way
            if (shushSettingsOpen) buttons.Add(Action("Close it and finish", () => EndShush(true), "ShushClose"));
            else
            {
                Button off = Action(shush.Ending ? "Try now" : "Turn off", () => { shushRetry = DateTime.MinValue; AskShushToEnd(); }, "ShushOff");
                if (!shush.Ending) AutomationProperties.SetName(off, "Turn off Shush mode");
                buttons.Add(off);
            }
            buttons.Last().Style = (Style)window.FindResource("OnPrimary");
            Border card = ShushBox("Shush mode is on", signs, ShushSentence(), ShushUntil(), ShushTrouble(), buttons.ToArray());
            card.SetResourceReference(Border.BackgroundProperty, "VioletFaint");
            card.SetResourceReference(Border.BorderBrushProperty, "VioletDim");
            return card;
        }

        /// <summary>What is off at this moment. Someone may have turned one back on in Windows since.</summary>
        List<Permission> ShushQuiet() { return shush.OffNow.Where(p => !shush.For(p).IsBack(readShush)).ToList(); }

        string ShushSentence()
        {
            List<Permission> off = ShushQuiet();
            if (off.Count == 0) return shush.Damaged ? "Something may still be off." : "Nothing is off right now.";
            return "Your " + Short(off) + Are(off) + "off.";
        }

        string ShushUntil()
        {
            if (shush.Ending) return shushWait ?? "Ending.";
            if (shush.End == ShushEnd.Hour) return "Until " + shush.Until.ToLocalTime().ToString("t", CultureInfo.CurrentCulture) + ".";
            return shush.End == ShushEnd.App ? "Until " + shush.AppName + " closes." : "Until you turn it off.";
        }

        /// <summary>What isn't as it should be. Nothing, most of the time.</summary>
        string ShushTrouble()
        {
            var said = new List<string>();
            if (shushSaid != null) said.Add(shushSaid);
            if (shush.Damaged) said.Add("Shushit lost part of its notes. Turn this off, then check Windows Settings.");
            else
            {
                List<Permission> on = shush.NotOff.Where(p => shush.For(p) != null && shush.For(p).State == ShushState.StayedOn).ToList(), unsure = shush.NotOff.Except(on).ToList();
                if (on.Count > 0) said.Add("Your " + Short(on) + Are(on) + "still on.");
                if (unsure.Count > 0) said.Add("Your " + Short(unsure) + " might still be on.");
            }
            List<Permission> back = shush.OffNow.Except(ShushQuiet()).ToList();
            if (back.Count > 0) said.Add("Your " + Short(back) + (back.Count == 1 ? " was" : " were") + " turned back on.");
            LiveMonitor live = monitor ?? shushMonitor;
            if (live != null)
                foreach (var use in live.Now.Where(u => ShushQuiet().Contains(u.Permission)).GroupBy(u => u.Name))
                    said.Add(use.Key + " still has your " + Short(use.Select(u => u.Permission).Distinct()) + " open.");
            return said.Count == 0 ? null : string.Join(" ", said);
        }

        Border ShushBusy()
        {
            var body = new StackPanel();
            TextBlock step = Text(shushStep, M, "Quiet");
            Id(step, "ShushText");
            body.Children.Add(step);
            var bar = new ProgressBar { Margin = new Thickness(0, 16, 0, 16) };
            AutomationProperties.SetName(bar, "Shush mode progress");
            body.Children.Add(bar);
            Animate(bar, System.Windows.Controls.Primitives.RangeBase.ValueProperty, Math.Max(0, shushProgress - 0.3), shushProgress, 1800);
            body.Children.Add(Text("Typing may not register until it's done.", S, "Quiet"));
            return Card(shush == null || !shush.Ending ? "Turning on Shush mode" : "Turning off Shush mode", null, body);
        }

        void ShushAsk(string question, string yes, Action action)
        {
            shushQuestion = question;
            shushYes = yes;
            onShushYes = action;
            // The question needs an answer, so the window is needed after all
            if (shushOutside) RevealShush(); else DrawShush();
        }

        Border ShushAsks()
        {
            Button no = Action("Cancel", () => { shushQuestion = null; shushOutside = false; DrawShush(); }, "ShushNo");
            return ShushBox("Shush mode", null, shushQuestion, null, null, no, ShushMain(shushYes, () => { shushQuestion = null; onShushYes(); }, "ShushYes"));
        }

        /// <summary>
        /// Opens over the page, below the choice it belongs to, so nothing around it moves.
        /// Lists apps from the last scan, games first. Parts of Windows never close, so they aren't offered.
        /// </summary>
        void OpenShushList()
        {
            if (shushList != null || shushEnds == null) return;
            var choice = (RadioButton)shushEnds.Children[2];
            choice.IsChecked = true;
            var list = new StackPanel();
            List<AppRow> apps = result == null ? new List<AppRow>() : result.Rows.Where(r => r.Category != Category.Windows && r.Category != Category.Helper && (!r.IsDesktop || File.Exists(r.Id) || Pretending))
                .OrderByDescending(r => r.Category == Category.Game).ThenByDescending(r => r.Newest).Take(12).ToList();
            foreach (AppRow a in apps)
            {
                AppRow app = a;
                list.Children.Add(ShushLine(Icon(app, 24), app.Name, "ShushPick" + app.Name, () => PickShush(app.Id, app.Name)));
            }
            if (apps.Count == 0)
            {
                TextBlock none = Text("Scan first to see your apps here.", M, "Quiet");
                none.Margin = new Thickness(10, 8, 10, 8);
                list.Children.Add(none);
            }
            var inside = new DockPanel();
            TextBlock sign = Glyph("\uE8E5", "Quiet", 16);
            sign.Width = 24;
            sign.TextAlignment = TextAlignment.Center;
            var line = new Border { Height = 1, Margin = new Thickness(10, 5, 10, 5) };
            line.SetResourceReference(Border.BackgroundProperty, "Edge");
            Side(inside, ShushLine(sign, "Choose a file\u2026", "ShushFile", ChooseShushFile), Dock.Bottom);
            Side(inside, line, Dock.Bottom);
            inside.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });

            // The page may have been drawn a moment ago, and then nothing has a place yet
            window.UpdateLayout();
            Point at = choice.TransformToAncestor(shushHost).Transform(new Point(0, choice.ActualHeight + 9));
            double below = scroller.ActualHeight - choice.TransformToAncestor(scroller).Transform(new Point(0, choice.ActualHeight + 9)).Y;
            // The shadow has a layer of its own, because text under an effect gets blurry
            var shadow = new Border { CornerRadius = new CornerRadius(14), Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 28, ShadowDepth = 8, Direction = 270, Opacity = 0.35 } };
            shadow.SetResourceReference(Border.BackgroundProperty, "Raised");
            var box = new Border { CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Padding = new Thickness(6), Child = inside };
            box.SetResourceReference(Border.BackgroundProperty, "Raised");
            box.SetResourceReference(Border.BorderBrushProperty, "Edge");
            var both = new Grid { Width = 300, MaxHeight = Math.Max(170, Math.Min(330, below - 12)), RenderTransform = new TranslateTransform() };
            both.Children.Add(shadow);
            both.Children.Add(box);
            AutomationProperties.SetName(both, "Until which app closes?");
            KeyboardNavigation.SetTabNavigation(both, KeyboardNavigationMode.Cycle);
            KeyboardNavigation.SetDirectionalNavigation(both, KeyboardNavigationMode.Cycle);
            // A canvas takes up no room itself
            var layer = new Canvas { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            Canvas.SetLeft(both, Math.Min(at.X, Math.Max(0, shushHost.ActualWidth - both.Width)));
            Canvas.SetTop(both, at.Y);
            layer.Children.Add(both);
            shushHost.Children.Add(layer);
            shushList = both;
            window.PreviewMouseDown += PressBesideShushList;
            window.PreviewKeyDown += KeyInShushList;
            Animate(both, UIElement.OpacityProperty, 0, 1, 160);
            Animate(both.RenderTransform, TranslateTransform.YProperty, -8, 0, 240);
            both.Dispatcher.BeginInvoke(new Action(() => both.MoveFocus(new TraversalRequest(FocusNavigationDirection.First))), DispatcherPriority.Input);
        }

        Button ShushLine(FrameworkElement icon, string name, string id, Action action)
        {
            var line = new Button { Style = (Style)window.FindResource("Tile"), Content = IconAndName(icon, name, null), Padding = new Thickness(10, 7, 10, 7), BorderThickness = new Thickness(0), Background = Brushes.Transparent };
            AutomationProperties.SetName(line, name);
            Id(line, id);
            line.Click += delegate { action(); };
            return line;
        }

        /// <summary>A press anywhere else closes it. The choice it belongs to does that by itself.</summary>
        void PressBesideShushList(object sender, MouseButtonEventArgs e)
        {
            var at = e.OriginalSource as DependencyObject;
            if (at is Visual && (shushList.IsAncestorOf(at) || shushEnds.Children[2].IsAncestorOf(at))) return;
            CloseShushList();
        }

        void KeyInShushList(object sender, KeyEventArgs e)
        {
            if (e.Key != System.Windows.Input.Key.Escape) return;
            e.Handled = true;
            CloseShushList();
            shushEnds.Children[shushEnd == ShushEnd.App ? 2 : 0].Focus();
        }

        /// <summary>Without an app there is nothing to wait for, so the first choice comes back.</summary>
        void CloseShushList()
        {
            FrameworkElement old = shushList;
            if (old == null) return;
            ForgetShushList();
            if (shushTarget == null && shushEnd == ShushEnd.App) ((RadioButton)shushEnds.Children[0]).IsChecked = true;
            old.IsHitTestVisible = false;
            var layer = (Canvas)old.Parent;
            Animate(old.RenderTransform, TranslateTransform.YProperty, 0, -6, 140);
            Animate(old, UIElement.OpacityProperty, 1, 0, 140, () => { var host = layer.Parent as Panel; if (host != null) host.Children.Remove(layer); });
        }

        void ForgetShushList()
        {
            if (shushList == null) return;
            window.PreviewMouseDown -= PressBesideShushList;
            window.PreviewKeyDown -= KeyInShushList;
            shushList = null;
        }

        /// <summary>True only while pictures are taken, of made-up apps whose files don't exist.</summary>
        bool Pretending { get { return settingsPath.StartsWith(@"C:\Users\You\", StringComparison.Ordinal); } }

        void ChooseShushFile()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Title = "Choose a program", Filter = "Programs (*.exe)|*.exe" };
            if (dialog.ShowDialog(window) == true) PickShush(dialog.FileName, ProgramInfo.NameOf(dialog.FileName));
        }

        void PickShush(string id, string name)
        {
            shushTarget = id;
            shushTargetName = name;
            shushOpens = null;
            var choice = (RadioButton)shushEnds.Children[2];
            choice.Content = UntilItCloses();
            choice.IsChecked = true;
            CloseShushList();
            choice.Focus();
        }

        // ---------------------------------------------------------------- From outside the window

        void AddShushItem(Forms.ContextMenuStrip menu)
        {
            var item = new Forms.ToolStripMenuItem("Turn on Shush mode");
            item.Click += delegate { if (shush != null) AskShushToEnd(); else ShushFromOutside(null); };
            menu.Opening += delegate { item.Text = shush == null ? "Turn on Shush mode" : "Turn off Shush mode"; item.Enabled = !shushBusy && scan.IsEnabled; };
            menu.Items.Add(item);
        }

        /// <summary>Puts it in the menu of Shushit's icon in the Start menu and on the taskbar, which works while the app is closed too.</summary>
        static void MakeJumpList(Application app)
        {
            string program = Assembly.GetExecutingAssembly().Location;
            var list = new System.Windows.Shell.JumpList();
            list.JumpItems.Add(new System.Windows.Shell.JumpTask { Title = "Turn on Shush mode", Description = "Turns your mic, camera and location off for every app", ApplicationPath = program, Arguments = "--shush", IconResourcePath = program });
            System.Windows.Shell.JumpList.SetJumpList(app, list);
        }

        void DoAsked(string[] asked)
        {
            if (asked[0] == Note.Shush) ShushFromOutside(asked[1]); else if (asked[0] == Note.Leave) Leave(asked[1]); else Reveal();
            if (asked[0] == Note.Websites) GoTo(PageName.Websites);
        }

        /// <summary>Turns it on without the window, which only comes up if there is something to say or ask. "file" is a program or shortcut to open in it.</summary>
        void ShushFromOutside(string file)
        {
            string program = file == null ? null : PickedApp.Find(file);
            if (file != null && program == null) { shushSaid = "Shushit can't tell which app that opens. Pick it here instead."; ShowShushSaid(); return; }
            if (shush != null)
            {
                if (file != null && !shush.Ending) Open(file); else RevealShush();
                return;
            }
            if (shushBusy || !scan.IsEnabled) { RevealShush(); return; }
            shushEnd = program == null ? ShushEnd.Me : ShushEnd.App;
            shushTarget = program;
            shushTargetName = program == null ? null : PickedApp.NameOf(file, program);
            shushOpens = file;
            shushOutside = true;
            StartShush(false, false);
        }

        /// <summary>Brings the window up with the card's last words on it, even when there are no results to show around it.</summary>
        void ShowShushSaid()
        {
            shushOutside = true;
            RevealShush();
            shushOutside = false;
        }

        // ---------------------------------------------------------------- Turning it on

        /// <summary>"close" is a yes to closing Windows Settings, "warned" a yes to cutting off what's in use.</summary>
        async void StartShush(bool close, bool warned)
        {
            if (shushBusy || !scan.IsEnabled) return;
            if (shush == null && shushEnd == ShushEnd.App && shushTarget == null) { OpenShushList(); return; }
            close = close || settings.CloseWindowsSettings;
            if (!close && HiddenSettings.IsOpen()) { ShushAsk("Windows Settings has to close first.", "Close it and turn on", () => StartShush(true, warned)); return; }
            shushSaid = null;
            BeginShush("Checking what's in use", 0.1);
            if (!warned)
            {
                List<LiveUse> now = await Task.Run(() => InUse());
                if (now.Count > 0)
                {
                    StopShushWork();
                    afterShush = null;
                    string who = string.Join(" ", now.GroupBy(u => u.Name).Select(g => g.Key + " is using your " + Short(g.Select(u => u.Permission).Distinct()) + "."));
                    ShushAsk(who + (now.Select(u => u.Name).Distinct().Count() == 1 ? " It" : " They") + " will be cut off.", "Turn on anyway", () => StartShush(close, true));
                    return;
                }
            }
            bool again = shush != null;
            Shush plan = shush ?? new Shush(Shush.PathFor(settingsPath)) { Started = DateTime.UtcNow, End = shushEnd, App = shushEnd == ShushEnd.App ? shushTarget : null, AppName = shushEnd == ShushEnd.App ? shushTargetName : null };
            string problem = null;
            try
            {
                KeepComeBack();
                await Task.Run(() => { using (var windows = new MainSwitches(close)) plan.TurnOn(windows, () => SaveShush(plan, ref problem), p => ShushReaches(p, "Turning off your ")); });
            }
            catch (Exception e) { problem = ShushProblem("Turning on Shush mode", e); }
            StopShushWork();
            if (!plan.IsOn)
            {
                if (plan.Switches.Count == Shush.Covered.Length && plan.NotOff.Count == 0) shushSaid = "Your mic, camera and location were already off. Nothing to do.";
                else shushSaid = problem ?? "Nothing changed. Try again.";
                bool unseen = shushOutside;
                shushOutside = false;
                CloseShush(plan);
                if (unseen) ShowShushSaid();
                return;
            }
            shush = plan;
            shushSaid = problem;
            if (plan.NotOff.Count > 0) Problems.Note("Turning on Shush mode", "Not confirmed: " + string.Join(", ", plan.NotOff));
            if (plan.End == ShushEnd.Hour && !again) plan.Until = DateTime.UtcNow + Shush.Length;
            if (plan.End == ShushEnd.App && shushApp == null) StartShushApp(plan);
            SaveShush(plan, ref problem);
            KeepShush();
            ShushChanged();
            if (shushOutside)
            {
                shushOutside = false;
                if (ShushTrouble() != null) RevealShush(); else if (!window.IsActive) ShushSay("Shush mode is on", ShushSentence() + " " + ShushUntil());
            }
            // Someone asked to quit in the meantime
            if (afterShush != null) AskShushToEnd();
        }

        /// <summary>The app is only started once everything is off. Starting it any earlier would defeat the purpose.</summary>
        void StartShushApp(Shush plan)
        {
            if (plan.NotOff.Count > 0)
            {
                plan.End = ShushEnd.Me;
                shushSaid = plan.AppName + " wasn't started.";
                return;
            }
            shushApp = WatchShushApp(plan);
            if (shushApp.IsRunning(RunningPrograms.Now())) return;
            try
            {
                bool desktop = PageParser.IsDesktopId(plan.App);
                Package package = desktop ? null : Package.Find(plan.App);
                if (!desktop && (package == null || package.AppId == null)) throw new FileNotFoundException();
                var start = new ProcessStartInfo(shushOpens ?? (desktop ? plan.App : @"shell:AppsFolder\" + package.AppId)) { UseShellExecute = true };
                if (desktop) start.WorkingDirectory = Path.GetDirectoryName(plan.App);
                Process.Start(start);
            }
            catch (Exception e)
            {
                if (!(e is System.ComponentModel.Win32Exception) && !(e is IOException)) throw;
                // The person may have said no to Windows' own question. Without the app there's nothing to wait for.
                shushApp = null;
                plan.End = ShushEnd.Me;
                shushSaid = plan.AppName + " didn't start.";
            }
        }

        static AppWatch WatchShushApp(Shush plan)
        {
            return new AppWatch(plan.App, plan.Family, DateTime.Now, x => { KnownApp known = KnownApps.Find(x); return known != null && known.Category == Category.Browser; });
        }

        /// <summary>Who has the mic or camera open now. Windows can't say who uses the location.</summary>
        List<LiveUse> InUse()
        {
            LiveMonitor live = monitor ?? shushMonitor;
            if (live != null) return live.Now;
            using (var look = new LiveMonitor())
            {
                look.Start();
                // The camera's first report takes a moment
                Thread.Sleep(1500);
                return look.Now;
            }
        }

        // ---------------------------------------------------------------- Turning it off

        void AskShushToEnd()
        {
            if (shush == null || shushBusy) return;
            shushSaid = null;
            shush.Ending = true;
            string problem = null;
            SaveShush(shush, ref problem);
            shushFailures = 0;
            CheckShush();
            DrawShush();
        }

        /// <summary>For anything that would leave the switches off, such as quitting. False when there's nothing to end.</summary>
        bool EndShushFirst(Action then)
        {
            if (shush == null && !shushBusy) return false;
            afterShush = then;
            Reveal();
            GoTo(PageName.Home);
            AskShushToEnd();
            return true;
        }

        async void EndShush(bool close)
        {
            if (shush == null || shushBusy || !scan.IsEnabled) return;
            Shush plan = shush;
            plan.Ending = true;
            shushSettingsOpen = false;
            shushWait = null;
            BeginShush("Getting ready", 0.1);
            string problem = null;
            bool over = false;
            try { over = await Task.Run(() => { using (var windows = new MainSwitches(close)) return plan.TurnOff(windows, () => SaveShush(plan, ref problem), p => ShushReaches(p, "Turning on your ")); }); }
            catch (Exception e) { problem = ShushProblem("Turning off Shush mode", e); }
            StopShushWork();
            if (!over)
            {
                shushFailures++;
                if (shushFailures == 1 && problem == null) Problems.Note("Turning off Shush mode", "Still off: " + string.Join(", ", plan.Switches.Where(s => s.IsOurs).Select(s => s.Permission)));
                // Each try takes the keyboard for a moment, so they get further apart
                shushRetry = DateTime.Now + TimeSpan.FromSeconds(Math.Min(300, 15 * Math.Pow(2, shushFailures - 1)));
                shushSaid = problem;
                shushWait = "Not everything is back yet. Shushit keeps trying.";
                afterShush = null;
                if (shushFailures == 1) ShushSay("Shush mode didn't end yet", "Some switches are still off. Shushit keeps trying.");
                ShushChanged();
                return;
            }
            List<Permission> back = plan.Switches.Where(s => s.State == ShushState.Back).Select(s => s.Permission).ToList(), before = plan.Switches.Where(s => s.State == ShushState.WasOff).Select(s => s.Permission).ToList();
            shushSaid = (back.Count == 0 ? "" : "Your " + Short(back) + Are(back) + "back on.") + (before.Count == 0 ? "" : " Your " + Short(before) + (before.Count == 1 ? " was" : " were") + " off before, and still" + Are(before).TrimEnd() + ".");
            if (plan.Damaged) shushSaid = "Shushit lost part of its notes. Check your mic, camera and location in Windows Settings.";
            shushSaid = shushSaid.Trim();
            CloseShush(plan);
        }

        /// <summary>Nothing is off because of Shush mode any more.</summary>
        void CloseShush(Shush plan)
        {
            try { plan.Forget(); }
            catch (IOException e) { Problems.Note("Forgetting Shush mode", e); }
            catch (UnauthorizedAccessException e) { Problems.Note("Forgetting Shush mode", e); }
            comeBack.Clear();
            bool wasOn = shush != null;
            shush = null;
            shushApp = null;
            shushSettingsOpen = shushSaidStay = false;
            shushFailures = 0;
            if (shushTimer != null) shushTimer.Stop();
            if (shushMonitor != null) { shushMonitor.Dispose(); shushMonitor = null; }
            if (tray != null && monitor != null) tray.Text = Tip(monitor.Now);
            foreach (ShushSwitch s in plan.Switches.Where(x => x.State == ShushState.Back)) ShushResult(s.Permission, true, s.Desktop != false);
            ShushChanged();
            Action then = afterShush;
            afterShush = null;
            if (then != null) { DropShushIcon(); then(); return; }
            // Ending it came before the scan that opening the app starts
            if (wasOn && result == null && window.IsVisible && MayScanNow) Scan(settings.CloseWindowsSettings);
            if (wasOn && !window.IsActive) ShushSay("Shush mode is over", shushSaid);
            if (shushIcon == null) return;
            // The message by the clock goes away with its icon. If the window was closed meanwhile, that is the end of the app too.
            var later = new DispatcherTimer { Interval = TimeSpan.FromSeconds(9) };
            later.Tick += delegate
            {
                later.Stop();
                if (shush != null || shushBusy) return;
                DropShushIcon();
                if (!window.IsVisible && !settings.Watch) Quit();
            };
            later.Start();
        }

        // ---------------------------------------------------------------- While it's on

        /// <summary>Goes on with what an earlier run left behind.</summary>
        void ResumeShush()
        {
            if (shushLoaded) return;
            shushLoaded = true;
            shush = Shush.Load(Shush.PathFor(settingsPath));
            if (shush == null) return;
            shush.Settle(readShush);
            if (!shush.IsOn) { CloseShush(shush); return; }
            if (shush.End == ShushEnd.App) shushApp = WatchShushApp(shush);
            KeepComeBack();
            KeepShush();
            if (!window.IsVisible) ShushSay("Shush mode is still on", ShushSentence() + " Click to change that.");
            if (current == PageName.Home && window.IsVisible) Show();
        }

        void KeepShush()
        {
            if (shushTimer == null)
            {
                shushTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
                shushTimer.Tick += delegate { CheckShush(); };
            }
            shushTimer.Start();
            CheckShush();
        }

        /// <summary>Looks whether it should end, and whether this is a moment to do that.</summary>
        void CheckShush()
        {
            if (shush == null || shushBusy) return;
            // Its own icon and eyes, unless watching has them already
            if (monitor == null && shushMonitor == null) { shushMonitor = new LiveMonitor(); shushMonitor.Start(); }
            else if (monitor != null && shushMonitor != null) { shushMonitor.Dispose(); shushMonitor = null; }
            if (tray != null) { DropShushIcon(); if (tray.Text != "Shush mode is on") tray.Text = "Shush mode is on"; } else ShowShushIcon();

            int known = shush.Family.Count;
            bool due = shush.Ending || shush.End == ShushEnd.Hour && DateTime.UtcNow >= shush.Until || shushApp != null && shushApp.IsGone(RunningPrograms.Now(), DateTime.Now);
            if (due || known != shush.Family.Count)
            {
                bool first = due && !shush.Ending;
                shush.Ending = due;
                string problem = null;
                if (first || known != shush.Family.Count) SaveShush(shush, ref problem);
            }
            if (due)
            {
                bool open = !settings.CloseWindowsSettings && HiddenSettings.IsOpen();
                int filled;
                string wait = !scan.IsEnabled ? "Ends when the scan is done." : Native.IsLocked() ? "Ends once the PC is unlocked." : open ? "Windows Settings has to close first."
                    : DateTime.Now < shushRetry ? shushWait
                    // Opening Settings would throw someone out of a full-screen game
                    : SHQueryUserNotificationState(out filled) == 0 && filled == 3 ? "Ends when the full-screen app is done." : null;
                shushSettingsOpen = open && scan.IsEnabled;
                if (wait == null) { EndShush(settings.CloseWindowsSettings); return; }
                shushWait = wait;
            }
            if (ShushLooks() != shushDrawn && shushQuestion == null) DrawShush();
        }

        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);

        /// <summary>Closing the window would leave someone without a mic and no way to see why, so the app stays by the clock until Shush mode is over.</summary>
        bool StayForShush(System.ComponentModel.CancelEventArgs e)
        {
            if (quitting || shush == null && !shushBusy) return false;
            e.Cancel = true;
            window.Hide();
            if (!shushSaidStay) ShushSay("Shush mode is still on", (shush == null ? "" : ShushSentence() + " ") + "Click this icon to turn it off.");
            shushSaidStay = true;
            return true;
        }

        void ShowShushIcon()
        {
            if (shushIcon != null) return;
            shushIcon = new Forms.NotifyIcon { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location), Text = "Shush mode is on", Visible = true };
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("Open Shushit", null, delegate { RevealShush(); });
            AddShushItem(menu);
            shushIcon.ContextMenuStrip = menu;
            shushIcon.MouseClick += (s, e) => { if (e.Button == Forms.MouseButtons.Left) RevealShush(); };
            shushIcon.BalloonTipClicked += delegate { RevealShush(); };
        }

        void DropShushIcon()
        {
            if (shushIcon == null) return;
            shushIcon.Visible = false;
            shushIcon.Dispose();
            shushIcon = null;
        }

        void RevealShush() { Reveal(); GoTo(PageName.Home); }

        void ShushSay(string title, string body)
        {
            if (tray != null) Say(title, body, () => GoTo(PageName.Home));
            else { ShowShushIcon(); shushIcon.ShowBalloonTip(8000, title, body, Forms.ToolTipIcon.None); }
        }

        // ---------------------------------------------------------------- Small steps

        /// <summary>The scan button is what everything else that presses switches looks at, so nothing can start in between.</summary>
        void BeginShush(string step, double progress)
        {
            shushBusy = true;
            shushQuestion = null;
            scan.IsEnabled = false;
            shushStep = step;
            shushProgress = progress;
            DrawShush();
        }

        void StopShushWork() { shushBusy = false; scan.IsEnabled = true; }

        /// <summary>Comes from another thread.</summary>
        void ShushReaches(Permission p, string doing)
        {
            window.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!shushBusy) return;
                shushStep = doing + Short(p);
                shushProgress = 0.3 * (Array.IndexOf(Shush.Covered, p) + 1);
                DrawShush();
            }));
        }

        static bool SaveShush(Shush plan, ref string problem)
        {
            try { plan.Save(); return true; }
            catch (IOException e) { Problems.Note("Saving Shush mode", e); problem = "Shushit couldn't save its notes: " + e.Message; }
            catch (UnauthorizedAccessException e) { Problems.Note("Saving Shush mode", e); problem = "Shushit couldn't save its notes: " + e.Message; }
            return false;
        }

        static string ShushProblem(string where, Exception e)
        {
            if (e is SettingsOpenException) return "Windows Settings has to close first.";
            if (e is ScanException) { Problems.Note(where, e.Message); return e.Message; }
            Problems.Crash(where, e);
            return "Something unexpected went wrong: " + e.Message;
        }

        void KeepComeBack()
        {
            bool usual = string.Equals(settingsPath, Settings.DefaultPath, StringComparison.OrdinalIgnoreCase);
            comeBack.Set(ComeBack.Command(Assembly.GetExecutingAssembly().Location, usual ? null : settingsPath));
        }

        /// <summary>The last scan is still on show, so what changed since is put into it.</summary>
        void ShushResult(Permission p, bool everyone, bool desktop)
        {
            if (result == null) return;
            foreach (PermissionReport r in result.Reports.Where(x => x.Permission == p)) { r.AppsAllowed = everyone; r.DesktopAllowed = everyone && desktop; }
        }

        /// <summary>In Shush mode, Settings shows every app's own switch as off. Windows still remembers how each one really is.</summary>
        void KeepOwnSwitches(List<PermissionReport> reports)
        {
            Shush now = shush;
            if (now == null) return;
            foreach (PermissionReport r in reports.Where(x => !x.AppsAllowed && now.For(x.Permission) != null))
                foreach (AppUse a in r.Apps.Where(x => !x.IsDesktop && x.On != null))
                    a.On = Access.Stored(new AppSwitch { Permission = r.Permission, Page = r.Page, Id = a.Id }) == "Allow";
        }

        void ShushChanged()
        {
            if (shush != null) foreach (ShushSwitch s in shush.Switches) if (s.State == ShushState.Off) ShushResult(s.Permission, false, false); else if (s.State == ShushState.Back) ShushResult(s.Permission, true, s.Desktop != false);
            if (current == PageName.Home && !scanning) Redraw(); else DrawShush();
        }
    }
}
