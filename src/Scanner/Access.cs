using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;

namespace Shushit
{
    /// <summary>One app's switch on one Settings page. Only Store apps have one.</summary>
    public sealed class AppSwitch
    {
        public Permission Permission;
        /// <summary>What Windows calls the page. The screen has two.</summary>
        public string Page;
        public string Id, Name;

        public bool Is(string page, string id) { return Page == page && string.Equals(Id, id, StringComparison.OrdinalIgnoreCase); }
    }

    /// <summary>A switch the rules would turn off, and why.</summary>
    public sealed class Suggestion
    {
        public AppRow App;
        public AppSwitch Switch;
        public string Reason;
        /// <summary>False when there's a fair chance it's needed. It is still listed, for the user to choose.</summary>
        public bool Ticked;
    }

    public enum ChangeState
    {
        /// <summary>Written down before the switch is pressed, so a crash can't hide a change.</summary>
        Pending,
        Off,
        Undone
    }

    /// <summary>Something Shushit turned off, kept so that it can be turned back on.</summary>
    public sealed class Change
    {
        public AppSwitch Switch;
        public DateTime When;
        public string Reason;
        public ChangeState State;
        /// <summary>It came back once and was switched off again. After a second time it is only mentioned, because somebody may want it on.</summary>
        public bool Again;
    }

    /// <summary>Works out what to turn off, and what really happened afterwards. Presses nothing.</summary>
    public static class Access
    {
        /// <summary>Whether a switch is on, off, or not there at all.</summary>
        public static bool? IsOn(IEnumerable<PermissionReport> reports, AppSwitch s)
        {
            PermissionReport page = reports.FirstOrDefault(r => r.Page == s.Page);
            AppUse app = page == null ? null : page.Apps.FirstOrDefault(a => !a.IsDesktop && s.Is(page.Page, a.Id));
            return app == null ? null : app.On;
        }

        /// <summary>Every Store app switch that is on although the rules don't expect it to be.</summary>
        public static List<Suggestion> Suggest(IEnumerable<PermissionReport> reports, IEnumerable<AppRow> rows, Settings settings, Func<AppRow, Permission, string> why)
        {
            var byId = rows.Where(x => !x.IsDesktop).ToDictionary(x => x.Id, StringComparer.OrdinalIgnoreCase);
            var found = new List<Suggestion>();
            foreach (PermissionReport page in reports.Where(x => x.AppsAllowed))
                foreach (AppUse app in page.Apps.Where(a => !a.IsDesktop && a.On == true))
                {
                    AppRow row;
                    if (!byId.TryGetValue(app.Id, out row) || settings.Expects(row, page.Permission)) continue;
                    var one = new Suggestion { App = row, Switch = new AppSwitch { Permission = page.Permission, Page = page.Page, Id = app.Id, Name = row.Name } };
                    bool own = settings.RuleFor(row.Id) != null;
                    KnownApp known = KnownApps.Find(row.Id);
                    string need = null;
                    if (known != null) known.Reasons.TryGetValue(page.Permission, out need);
                    // Someone who made a rule for this very app has already decided
                    one.Ticked = own || (need == null && !(settings.Preset == Preset.Relaxed && row.Category == Category.Unknown));
                    one.Reason = !own && need != null ? "Might need it: " + char.ToLowerInvariant(need[0]) + need.Substring(1) : why(row, page.Permission);
                    found.Add(one);
                }
            return found.OrderByDescending(s => s.Ticked).ThenBy(s => s.App.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(s => s.Switch.Permission).ToList();
        }

        /// <summary>The first thing anyone reads: the permission with the most access that isn't needed.</summary>
        public static string FirstLook(IEnumerable<Suggestion> suggestions)
        {
            var most = suggestions.Where(s => s.Ticked).GroupBy(s => s.Switch.Permission).OrderByDescending(g => g.Select(s => s.App).Distinct().Count()).FirstOrDefault();
            if (most == null) return null;
            int odd = most.Select(s => s.App).Distinct().Count();
            string verb = most.Key == Permission.Screen ? "capture" : "use";
            return Wording.Count(odd, "app", "apps") + " can " + verb + " your " + most.Key.ToString().ToLowerInvariant() + (odd == 1 ? " and doesn't" : " and don't") + " seem to need it.";
        }

        /// <summary>What Windows has written down for a switch. Quick, but only a hint: a scan has the last word.</summary>
        public static string Stored(AppSwitch s)
        {
            string name = s.Page == "Camera" ? "webcam" : s.Page;
            return Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\" + name + "\\" + s.Id, "Value", null) as string;
        }

        /// <summary>Compares the record with what Windows shows now. Only what Windows confirms is kept as turned off.</summary>
        public static void Settle(List<Change> changes, IList<PermissionReport> reports, ICollection<AppSwitch> turnedOn)
        {
            foreach (Change c in changes.ToList())
            {
                // A page this scan didn't have says nothing either way
                if (!reports.Any(x => x.Page == c.Switch.Page)) continue;
                bool? on = IsOn(reports, c.Switch);
                if (c.State == ChangeState.Pending)
                {
                    if (on == false) c.State = ChangeState.Off; else changes.Remove(c);
                }
                else if (c.State == ChangeState.Off && on == true && turnedOn.Any(s => s.Is(c.Switch.Page, c.Switch.Id))) c.State = ChangeState.Undone;
            }
        }

        /// <summary>Things Shushit turned off that something else has turned back on.</summary>
        public static List<Change> CameBack(IEnumerable<Change> changes, IList<PermissionReport> reports)
        {
            return changes.Where(c => c.State == ChangeState.Off && IsOn(reports, c.Switch) == true).ToList();
        }

        /// <summary>What Windows says is on again, and nobody has chosen to keep on.</summary>
        public static List<Change> Returned(IEnumerable<Change> changes, Settings settings, Func<AppSwitch, string> stored)
        {
            return changes.Where(c => c.State == ChangeState.Off && stored(c.Switch) == "Allow" && !(settings.RuleFor(c.Switch.Id) != null && settings.RuleFor(c.Switch.Id).Expected.Contains(c.Switch.Permission))).ToList();
        }

        public static List<Change> CanUndo(IEnumerable<Change> changes, IList<PermissionReport> reports)
        {
            return changes.Where(c => c.State == ChangeState.Off && IsOn(reports, c.Switch) == false).ToList();
        }

        /// <summary>Things that were turned off, on a page this scan couldn't read. Nobody knows how those are now.</summary>
        public static List<Change> Unseen(IEnumerable<Change> changes, IList<PermissionReport> reports)
        {
            return changes.Where(c => c.State != ChangeState.Undone && !reports.Any(r => r.Page == c.Switch.Page)).ToList();
        }

        /// <summary>Closes what there is nothing left to do for: apps that are gone, and access something else has turned back on. False when anything is still off, or may be.</summary>
        public static bool Finish(List<Change> changes, IList<PermissionReport> reports)
        {
            List<Change> open = CanUndo(changes, reports).Concat(Unseen(changes, reports)).ToList();
            foreach (Change c in changes.Except(open)) c.State = ChangeState.Undone;
            return open.Count == 0;
        }

        /// <summary>Switches that changed although nobody asked. Seen once in testing, so it is always checked.</summary>
        public static List<AppSwitch> Unasked(IEnumerable<PermissionReport> before, IList<PermissionReport> after, ICollection<AppSwitch> asked)
        {
            var found = new List<AppSwitch>();
            foreach (PermissionReport page in before)
                foreach (AppUse app in page.Apps.Where(a => !a.IsDesktop && a.On != null))
                {
                    var s = new AppSwitch { Permission = page.Permission, Page = page.Page, Id = app.Id, Name = app.Name };
                    bool? now = IsOn(after, s);
                    if (now != null && now != app.On && !asked.Any(x => x.Is(s.Page, s.Id))) found.Add(s);
                }
            return found;
        }
    }

    /// <summary>The list of changes, in a small file next to the settings. Undo depends on it, so problems saving it are not hidden.</summary>
    public sealed class ChangeLog
    {
        readonly string path;
        public readonly List<Change> Changes;

        public ChangeLog(string path)
        {
            this.path = path;
            Changes = File.Exists(path) ? File.ReadAllLines(path).Select(FromLine).Where(c => c != null).ToList() : new List<Change>();
        }

        public static string PathFor(string settingsPath) { return Path.Combine(Path.GetDirectoryName(Path.GetFullPath(settingsPath)), "changes.txt"); }

        /// <summary>Writes a new file first, so being cut off halfway never loses the old one.</summary>
        public void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string next = path + ".new";
            File.WriteAllLines(next, Changes.Select(ToLine));
            if (File.Exists(path)) File.Replace(next, path, null); else File.Move(next, path);
        }

        public static string ToLine(Change c)
        {
            return string.Join("|", c.When.ToString("s", CultureInfo.InvariantCulture), c.State, c.Switch.Permission, c.Switch.Page, c.Switch.Id, Plain(c.Switch.Name), Plain(c.Reason)) + (c.Again ? "|again" : "");
        }

        /// <summary>Nothing, for a line that is damaged.</summary>
        public static Change FromLine(string line)
        {
            string[] part = line.Split('|');
            DateTime when;
            ChangeState state;
            Permission p;
            if ((part.Length != 7 && !(part.Length == 8 && part[7] == "again")) || part[3].Length == 0 || !PageParser.IsStoreId(part[4])) return null;
            if (!DateTime.TryParseExact(part[0], "s", CultureInfo.InvariantCulture, DateTimeStyles.None, out when)) return null;
            if (!Enum.TryParse(part[1], out state) || !Enum.IsDefined(typeof(ChangeState), state)) return null;
            if (!Enum.TryParse(part[2], out p) || !Enum.IsDefined(typeof(Permission), p)) return null;
            return new Change { When = when, State = state, Reason = part[6], Again = part.Length == 8, Switch = new AppSwitch { Permission = p, Page = part[3], Id = part[4], Name = part[5] } };
        }

        static string Plain(string s) { return (s ?? "").Replace('|', '/').Replace('\r', ' ').Replace('\n', ' '); }
    }

    /// <summary>
    /// Presses switches in Windows Settings while it is off-screen. Writing to the registry instead doesn't work:
    /// Windows keeps allowing the app. Nothing here says a change worked. Only a fresh scan afterwards does.
    /// </summary>
    public static class Switcher
    {
        const int Attempts = 3;

        public static void Press(IList<AppSwitch> switches, bool on, bool closeIfOpen, Action<AppSwitch> onStart)
        {
            if (switches.Any(s => !PageParser.IsStoreId(s.Id))) throw new ArgumentException("Only apps with their own switch can be switched here.");
            SettingsReader.MakeRoom(closeIfOpen);
            using (var settings = new HiddenSettings())
                foreach (var page in switches.GroupBy(s => s.Page))
                {
                    if (!SettingsReader.Show(settings, page.Key)) continue;
                    foreach (AppSwitch s in page)
                    {
                        if (settings.IsClosing) return;
                        if (onStart != null) onStart(s);
                        for (int i = 0; i < Attempts && !Set(settings, s.Id, on); i++) Thread.Sleep(400);
                    }
                }
        }

        /// <summary>True once the switch shows what was asked for.</summary>
        internal static bool Set(HiddenSettings settings, string id, bool on)
        {
            ToggleState wanted = on ? ToggleState.On : ToggleState.Off;
            try
            {
                TogglePattern toggle = Find(settings, id);
                if (toggle == null) return false;
                if (toggle.Current.ToggleState == wanted) return true;
                toggle.Toggle();
                var clock = Stopwatch.StartNew();
                while (clock.ElapsedMilliseconds < 2000)
                {
                    if (toggle.Current.ToggleState == wanted) return true;
                    Thread.Sleep(50);
                }
            }
            // Settings redraws its list now and then, which makes the switch just found useless
            catch (ElementNotAvailableException) { }
            catch (ElementNotEnabledException) { }
            catch (InvalidOperationException) { }
            catch (COMException) { }
            return false;
        }

        /// <summary>What a switch on the page being shown says. Nothing when it isn't there.</summary>
        internal static bool? IsOn(HiddenSettings settings, string id)
        {
            for (int i = 0; i < Attempts; i++)
            {
                try
                {
                    TogglePattern toggle = Find(settings, id);
                    if (toggle != null) return toggle.Current.ToggleState == ToggleState.On;
                }
                catch (ElementNotAvailableException) { }
                catch (InvalidOperationException) { }
                catch (COMException) { }
                Thread.Sleep(200);
            }
            return null;
        }

        static TogglePattern Find(HiddenSettings settings, string id)
        {
            IntPtr window = settings.Window;
            if (window == IntPtr.Zero) return null;
            AutomationElement e = AutomationElement.FromHandle(window).FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, PageParser.AppSwitchId(id)));
            object pattern;
            return e != null && e.TryGetCurrentPattern(TogglePattern.Pattern, out pattern) ? (TogglePattern)pattern : null;
        }

        /// <summary>For the live test: whether a switch could be pressed right now, without pressing it.</summary>
        public static string Look(AppSwitch s)
        {
            SettingsReader.MakeRoom(false);
            using (var settings = new HiddenSettings())
            {
                if (!SettingsReader.Show(settings, s.Page)) return "the page didn't load";
                AutomationElement e = AutomationElement.FromHandle(settings.Window).FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, PageParser.AppSwitchId(s.Id)));
                return e == null ? "no switch" : "enabled: " + e.Current.IsEnabled + ", " + Find(settings, s.Id).Current.ToggleState;
            }
        }
    }
}
