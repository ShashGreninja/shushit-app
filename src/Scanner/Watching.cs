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
        /// <summary>What clicking the last notice does, besides bringing the window back.</summary>
        Action onNotice;

        /// <summary>Starts or stops watching to match the setting.</summary>
        void ApplyWatching()
        {
#if !STORE
            ResumeShush();
#endif
            if (history == null) history = new LiveHistory(LiveHistory.PathFor(settingsPath));
            if (settings.Watch == (monitor != null)) return;
            if (!settings.Watch) { StopWatching(); return; }

            alerts = new Alerts();
            tray = new Forms.NotifyIcon { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location), Text = "Shushit is watching", Visible = true };
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("Open Shushit", null, delegate { Reveal(); });
#if !STORE
            AddShushItem(menu);
#endif
            menu.Items.Add("Stop watching", null, delegate { settings.Watch = false; Save(); ApplyWatching(); Reveal(); if (current == PageName.Settings) Show(); });
            menu.Items.Add("Quit", null, delegate { Quit(); });
            tray.ContextMenuStrip = menu;
            tray.MouseClick += (s, e) => { if (e.Button == Forms.MouseButtons.Left) Reveal(); };
            tray.BalloonTipClicked += delegate { Reveal(); if (onNotice != null) onNotice(); };

            monitor = new LiveMonitor();
            monitor.Changed += use => window.Dispatcher.BeginInvoke(new Action(() => Noticed(use)));
            monitor.Start();
            weekly = new DispatcherTimer { Interval = TimeSpan.FromMinutes(30) };
            weekly.Tick += delegate { SayWeek(); };
            weekly.Start();
            SayWeek();
#if !STORE
            WatchChanges();
#endif
        }

        void Quit()
        {
#if !STORE
            if (EndShushFirst(Quit)) return;
#endif
            quitting = true;
            window.Close();
            Application.Current.Shutdown();
        }

        void SetWatch(bool on)
        {
            settings.Watch = on;
            ApplyWatching();
#if !STORE
            // It would have nothing to do
            if (!on && startup.IsOn) { startup.TurnOff(); Save(); Redraw(); }
#endif
        }

        void StopWatching()
        {
            if (monitor == null) return;
#if !STORE
            changesTimer.Stop();
#endif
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
            else if (alerts.ShouldTell(use, settings)) Say(Alerts.Title(use), Alerts.Body(use), () => { opened.Add("Noticed"); GoTo(PageName.Settings); });
            if (tray != null) tray.Text = Tip(monitor.Now);
        }

        // Windows allows 63 characters here
        static string Tip(List<LiveUse> now)
        {
            string text = now.Count == 0 ? "Shushit is watching" : "In use by " + Wording.List(now.Select(u => u.Name).Distinct().ToList());
            return text.Length < 64 ? text : text.Substring(0, 60) + "...";
        }

        void Say(string title, string body, Action clicked = null)
        {
            if (tray == null) return;
            onNotice = clicked;
            tray.ShowBalloonTip(8000, title, body, Forms.ToolTipIcon.None);
        }

        void SayWeek()
        {
            DateTime now = DateTime.Now;
            if (!settings.WeeklySummary || now - settings.LastSummary < TimeSpan.FromDays(7)) return;
            int off = 0, refused = 0, cleared = 0;
#if !STORE
            off = Log.Changes.Count(c => c.State == ChangeState.Off && c.When >= now.AddDays(-7));
            List<SiteNotes> notes = readSites();
            refused = notes.Sum(n => n.Refused.Count(r => r >= now.AddDays(-7)));
            cleared = notes.Sum(n => n.Cleared.Count(r => r >= now.AddDays(-7)));
#endif
            // The first week has only just begun
            string text = settings.LastSummary == DateTime.MinValue ? null : Alerts.Week(history.Read(), settings, now, off, refused, cleared);
            settings.LastSummary = now;
            Save();
            if (text != null) Say("Your week in Shushit", text);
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
#if !STORE
            if (StayForShush(e)) return;
#endif
            if (monitor == null || quitting) return;
            e.Cancel = true;
            window.Hide();
            if (saidStillHere) return;
            saidStillHere = true;
            Say("Shushit is still watching", "To stop it, right-click its icon by the clock.");
        }

        /// <summary>The Watching card on the Settings page.</summary>
        Border WatchingCard()
        {
            var body = new StackPanel();
#if STORE
            Option(body, "Watch the microphone and camera", "Tells you when an app you wouldn't expect starts using one. It can't see location or screen use.", Switch("Watch", settings.Watch, SetWatch));
#else
            Option(body, "Watch the microphone and camera", "Tells you about unexpected use, and when something you switched off is back on. Can't see location or screen.", Switch("Watch", settings.Watch, SetWatch));
            Option(body, "Keep things off", "If something you switched off comes back on, it's switched off again. Once, and only while you're away.", Switch("KeepOff", settings.KeepOff, SetKeepOff));
            Option(body, "Start with Windows", startup.IsBlocked ? "Turned off in Task Manager, so it won't start." : "Watching goes on after a restart, as an icon by the clock.", Switch("StartWithWindows", startup.IsOn && !startup.IsBlocked, SetStartup));
#endif
            Option(body, "Weekly summary", null, Switch("WeeklySummary", settings.WeeklySummary, on => settings.WeeklySummary = on));
            int uses = history.Read().Count;
            Button clear = Action("Clear", () => { history.Clear(); Redraw(); }, "ClearHistory");
            clear.IsEnabled = uses > 0;
            Option(body, "History", uses == 0 ? "Empty." : Wording.Count(uses, "use", "uses") + ". Kept on this PC for 30 days.", clear);
            return Card("Watching", null, body);
        }

        /// <summary>What watching noticed, with anything unexpected first. Nothing at all until there is something to show.</summary>
        Expander NoticedFold()
        {
            List<LiveUse> lately = history.Read().OrderByDescending(u => u.Started).ToList();
            if (lately.Count == 0) return null;
            var body = new StackPanel();
            List<LiveUse> odd = lately.Where(u => !settings.Expects(u.ToApp(), u.Permission)).GroupBy(u => u.Permission + u.Id).Select(g => g.First()).ToList();
            foreach (LiveUse u in odd.Take(4))
            {
                LiveUse use = u;
                Option(body, use.Name + " used your " + Name(use.Permission), Wording.When(new Use { Last = use.Started }, DateTime.Now, CultureInfo.CurrentCulture) + ". Not expected by your rules.",
                    Action("This is fine", () => { settings.AddRule(use.Id, use.Name, use.ToApp().Category).Expected.Add(use.Permission); Save(); Redraw(); }, "Fine" + use.Name + use.Permission));
            }
            foreach (LiveUse use in lately.Where(u => settings.Expects(u.ToApp(), u.Permission)).Take(4))
                Fact(body, Wording.When(new Use { Last = use.Started }, DateTime.Now, CultureInfo.CurrentCulture), use.Name + ", " + Name(use.Permission), 144);
            return Fold("Noticed", "Noticed lately", odd.Count == 0 ? null : odd.Count + " not expected", body);
        }
    }
}
