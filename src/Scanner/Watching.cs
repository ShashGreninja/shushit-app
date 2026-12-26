using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace Shushit
{
    /// <summary>The part that stays by the clock and says something when an app starts using the microphone or camera.</summary>
    sealed partial class MainWindow
    {
        LiveMonitor monitor;
        LiveHistory history;
        Alerts alerts;
        Forms.NotifyIcon tray;
        DispatcherTimer weekly;
        bool quitting, saidStillHere;

        /// <summary>Starts or stops watching to match the setting.</summary>
        void ApplyWatching()
        {
            if (history == null) history = new LiveHistory(LiveHistory.PathFor(settingsPath));
            if (settings.Watch == (monitor != null)) return;
            if (!settings.Watch) { StopWatching(); return; }

            alerts = new Alerts();
            tray = new Forms.NotifyIcon { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location), Text = "ShushIt is watching", Visible = true };
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("Open ShushIt", null, delegate { Reveal(); });
            menu.Items.Add("Stop watching", null, delegate { settings.Watch = false; Save(); ApplyWatching(); Reveal(); if (current == PageName.Settings) Show(); });
            menu.Items.Add("Quit", null, delegate { quitting = true; window.Close(); });
            tray.ContextMenuStrip = menu;
            tray.MouseClick += (s, e) => { if (e.Button == Forms.MouseButtons.Left) Reveal(); };
            tray.BalloonTipClicked += delegate { Reveal(); };

            monitor = new LiveMonitor();
            monitor.Changed += use => window.Dispatcher.BeginInvoke(new Action(() => Noticed(use)));
            monitor.Start();
            weekly = new DispatcherTimer { Interval = TimeSpan.FromMinutes(30) };
            weekly.Tick += delegate { SayWeek(); };
            weekly.Start();
            SayWeek();
        }

        void StopWatching()
        {
            if (monitor == null) return;
            weekly.Stop();
            DateTime now = DateTime.Now;
            // What is still going on has to be written down now, or it would be lost
            foreach (LiveUse use in monitor.Now) { use.Ended = now; history.Add(use, now); }
            monitor.Dispose();
            monitor = null;
            tray.Visible = false;
            tray.Dispose();
            tray = null;
        }

        void Noticed(LiveUse use)
        {
            if (monitor == null) return;
            if (use.Ended != null) history.Add(use, DateTime.Now);
            else if (alerts.ShouldTell(use, settings)) Say(Alerts.Title(use), Alerts.Body(use));
            if (tray != null) tray.Text = Tip(monitor.Now);
        }

        // Windows allows 63 characters here
        static string Tip(List<LiveUse> now)
        {
            string text = now.Count == 0 ? "ShushIt is watching" : "In use by " + Wording.List(now.Select(u => u.Name).Distinct().ToList());
            return text.Length < 64 ? text : text.Substring(0, 60) + "...";
        }

        void Say(string title, string body) { if (tray != null) tray.ShowBalloonTip(8000, title, body, Forms.ToolTipIcon.None); }

        void SayWeek()
        {
            DateTime now = DateTime.Now;
            if (!settings.WeeklySummary || now - settings.LastSummary < TimeSpan.FromDays(7)) return;
            // The first week has only just begun
            string text = settings.LastSummary == DateTime.MinValue ? null : Alerts.Week(history.Read(), settings, now);
            settings.LastSummary = now;
            Save();
            if (text != null) Say("Your week in ShushIt", text);
        }

        void Reveal()
        {
            window.Show();
            if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
            window.Activate();
        }

        /// <summary>While it's watching, the X puts the window away instead of ending the app.</summary>
        void Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (monitor == null || quitting) return;
            e.Cancel = true;
            window.Hide();
            if (saidStillHere) return;
            saidStillHere = true;
            Say("ShushIt is still watching", "To stop it, right-click its icon by the clock.");
        }

        /// <summary>The Watching card on the Settings page.</summary>
        Border WatchingCard()
        {
            var body = new StackPanel();
            Option(body, "Watch the microphone and camera", "Tells you when an app you wouldn't expect starts using one. It can't see location or screen use.",
                Switch("Watch", settings.Watch, on => { settings.Watch = on; ApplyWatching(); }));
            Option(body, "Weekly summary", null, Switch("WeeklySummary", settings.WeeklySummary, on => settings.WeeklySummary = on));
            List<LiveUse> lately = history.Read().OrderByDescending(u => u.Started).ToList();
            Button clear = Action("Clear", () => { history.Clear(); Show(); }, "ClearHistory");
            clear.IsEnabled = lately.Count > 0;
            Option(body, "History", lately.Count == 0 ? "Empty. It's kept on this PC for 30 days." : Wording.Count(lately.Count, "use", "uses") + " noticed. Kept on this PC for 30 days.", clear);
            foreach (LiveUse use in lately.Take(4))
                Fact(body, Wording.When(new Use { Last = use.Started }, DateTime.Now, CultureInfo.CurrentCulture), use.Name + ", " + Name(use.Permission) + (settings.Expects(use.ToApp(), use.Permission) ? "" : ". Not expected by your rules."), 144);
            return Card("Watching", null, body);
        }
    }
}
