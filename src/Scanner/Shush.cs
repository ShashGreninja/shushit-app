using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace Shushit
{
    /// <summary>When Shush mode ends without being asked.</summary>
    public enum ShushEnd { Me, Hour, App }

    public enum ShushState
    {
        /// <summary>Its page couldn't be read, so nothing was tried.</summary>
        Unread,
        /// <summary>It was off before Shush mode, and stays that way afterwards.</summary>
        WasOff,
        /// <summary>Written down before the switch is pressed, so a crash can't hide that it may be off.</summary>
        Pending,
        Off,
        /// <summary>Windows still shows it as on.</summary>
        StayedOn,
        Back
    }

    /// <summary>One permission in Shush mode: how its two shared switches were, and what has happened to it since.</summary>
    public sealed class ShushSwitch
    {
        public Permission Permission;
        /// <summary>For every app of this user, and the one below it for desktop apps. Null when the page didn't show it.</summary>
        public bool? Everyone, Desktop;
        public ShushState State;
        /// <summary>Whether someone has turned it on in Windows since. Nothing says so for one that is off for the whole PC.</summary>
        public bool IsBack(Func<Permission, string> stored) { return (State == ShushState.Off || State == ShushState.WasOff && Everyone == false) && stored(Permission) == "Allow"; }
        /// <summary>Shush mode may have turned this off, so it has to be put back.</summary>
        public bool IsOurs { get { return State == ShushState.Off || State == ShushState.Pending; } }
    }

    /// <summary>The shared switches in Windows Settings. The tests put a pretend one here.</summary>
    public interface IMainSwitches
    {
        /// <summary>Null when the switch isn't there or the page didn't load.</summary>
        bool? IsOn(Permission p, string scope);
        /// <summary>Whether it worked is only known by asking again.</summary>
        void Press(Permission p, string scope, bool on);
    }

    /// <summary>
    /// Shush mode as it is written down: how every switch was, and when it ends. It is in a small file next to the settings
    /// from before the first switch is pressed until the last one is back, so no crash or restart can lose it.
    /// </summary>
    public sealed class Shush
    {
        public const string Everyone = "UserGlobal", Desktop = "ClassicGlobal", WholePc = "SystemGlobal";
        /// <summary>Windows has no shared switch that stops desktop apps from capturing the screen.</summary>
        public static readonly Permission[] Covered = { Permission.Microphone, Permission.Camera, Permission.Location };
        public static readonly TimeSpan Length = TimeSpan.FromHours(1);
        const string LastLine = "complete";

        readonly string path;
        public readonly List<ShushSwitch> Switches = new List<ShushSwitch>();
        public ShushEnd End;
        /// <summary>In UTC, so a new time zone or summer time doesn't move it.</summary>
        public DateTime Started, Until = DateTime.MaxValue;
        /// <summary>The program it waits for, and every program that turned out to belong to it.</summary>
        public string App, AppName;
        public readonly HashSet<string> Family = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>It should be over, but isn't yet. Kept, so a restart goes on with it.</summary>
        public bool Ending;
        /// <summary>Part of the file couldn't be read, so a switch may be off that nobody remembers.</summary>
        public bool Damaged;

        public Shush(string path) { this.path = path; }

        public static string PathFor(string settingsPath) { return Path.Combine(Path.GetDirectoryName(Path.GetFullPath(settingsPath)), "shush.txt"); }

        public ShushSwitch For(Permission p) { return Switches.FirstOrDefault(s => s.Permission == p); }

        /// <summary>True while anything still has to be put back.</summary>
        public bool IsOn { get { return Damaged || Switches.Any(s => s.IsOurs); } }

        /// <summary>What Windows confirmed is off, whoever turned it off.</summary>
        public List<Permission> OffNow { get { return Switches.Where(s => s.State == ShushState.Off || s.State == ShushState.WasOff).Select(s => s.Permission).ToList(); } }
        public List<Permission> NotOff { get { return Covered.Except(OffNow).ToList(); } }

        // ---------------------------------------------------------------- On and off

        /// <summary>
        /// Turns off what is on. The switch for all apps also stops desktop apps, tried with a real one, so it is the only one pressed.
        /// Can be run again for the ones that didn't work. Stops before pressing anything it couldn't write down.
        /// </summary>
        public void TurnOn(IMainSwitches windows, Func<bool> save, Action<Permission> onStart)
        {
            foreach (Permission p in Covered)
            {
                ShushSwitch s = For(p);
                if (s == null) Switches.Add(s = new ShushSwitch { Permission = p });
                if (s.State == ShushState.Off || s.State == ShushState.WasOff) continue;
                if (onStart != null) onStart(p);
                bool? on = windows.IsOn(p, Everyone);
                if (on == null) continue;
                // One that is still pending was on before, whatever it shows now
                if (s.State != ShushState.Pending)
                {
                    s.Everyone = on;
                    s.Desktop = windows.IsOn(p, Desktop);
                    s.State = on == false || windows.IsOn(p, WholePc) == false ? ShushState.WasOff : ShushState.Pending;
                    if (!save()) { s.State = ShushState.StayedOn; return; }
                    if (s.State == ShushState.WasOff) continue;
                }
                if (on == true) windows.Press(p, Everyone, false);
                on = windows.IsOn(p, Everyone);
                if (on != null) s.State = on == true ? ShushState.StayedOn : ShushState.Off;
                save();
            }
        }

        /// <summary>Puts back only what Shush mode turned off. True once nothing is left to do.</summary>
        public bool TurnOff(IMainSwitches windows, Func<bool> save, Action<Permission> onStart)
        {
            foreach (ShushSwitch s in Switches.Where(x => x.IsOurs).ToList())
            {
                if (onStart != null) onStart(s.Permission);
                if (!Restore(windows, s.Permission, Everyone, true)) continue;
                // Windows brings this one back by itself. Checked anyway, because "as it was" includes it.
                if (s.Desktop == true && !Restore(windows, s.Permission, Desktop, false)) continue;
                s.State = ShushState.Back;
                save();
            }
            return !Switches.Any(s => s.IsOurs);
        }

        static bool Restore(IMainSwitches windows, Permission p, string scope, bool needed)
        {
            bool? on = windows.IsOn(p, scope);
            if (on == false) { windows.Press(p, scope, true); on = windows.IsOn(p, scope); }
            return on == true || on == null && !needed;
        }

        /// <summary>After a crash, a pending switch is what Windows has stored. Turning off still looks at the real one.</summary>
        public void Settle(Func<Permission, string> stored)
        {
            foreach (ShushSwitch s in Switches.Where(x => x.State == ShushState.Pending))
            {
                string value = stored(s.Permission);
                if (value == "Deny") s.State = ShushState.Off; else if (value == "Allow") s.State = ShushState.StayedOn;
            }
        }

        /// <summary>What Windows has written down for a permission, for this user or the whole PC. Quick, but only a hint.</summary>
        public static string Stored(Permission p, bool wholePc = false)
        {
            return Registry.GetValue((wholePc ? "HKEY_LOCAL_MACHINE" : "HKEY_CURRENT_USER") + @"\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\" + (p == Permission.Camera ? "webcam" : p.ToString().ToLowerInvariant()), "Value", null) as string;
        }

        // ---------------------------------------------------------------- The file

        /// <summary>Nothing when Shush mode isn't on.</summary>
        public static Shush Load(string path)
        {
            if (!File.Exists(path)) return null;
            try { return Parse(path, File.ReadAllLines(path)); }
            catch (IOException e) { Problems.Note("Reading Shush mode", e); }
            catch (UnauthorizedAccessException e) { Problems.Note("Reading Shush mode", e); }
            return new Shush(path) { Damaged = true };
        }

        public static bool IsOnAt(string path) { return File.Exists(path); }

        /// <summary>Writes a new file first, so being cut off halfway never loses the old one.</summary>
        public void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string next = path + ".new";
            File.WriteAllLines(next, ToLines());
            if (File.Exists(path)) File.Replace(next, path, null); else File.Move(next, path);
        }

        public void Forget() { File.Delete(path); }

        public List<string> ToLines()
        {
            var lines = new List<string> { "# Shush mode is on. Shushit needs this file to put your switches back.", "started=" + Time(Started), "end=" + End };
            if (Until != DateTime.MaxValue) lines.Add("until=" + Time(Until));
            if (App != null) lines.Add("app=" + App);
            if (AppName != null) lines.Add("name=" + AppName.Replace('\r', ' ').Replace('\n', ' '));
            foreach (string f in Family) lines.Add("family=" + f);
            if (Ending) lines.Add("ending=True");
            foreach (ShushSwitch s in Switches) lines.Add("switch=" + s.Permission + "|" + s.State + "|" + State(s.Everyone) + "|" + State(s.Desktop));
            lines.Add(LastLine);
            return lines;
        }

        /// <summary>Keeps every line that makes sense. What's missing is said, not guessed.</summary>
        public static Shush Parse(string path, IEnumerable<string> lines)
        {
            var s = new Shush(path) { Damaged = true };
            bool odd = false;
            foreach (string line in lines.Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] != '#'))
            {
                if (line == LastLine) { s.Damaged = odd; continue; }
                int at = line.IndexOf('=');
                string key = at < 0 ? "" : line.Substring(0, at), value = line.Substring(at + 1);
                DateTime when;
                if (key == "started" && Read(value, out when)) s.Started = when;
                else if (key == "until" && Read(value, out when)) s.Until = when;
                else if (key == "end" && Enum.TryParse(value, out s.End) && Enum.IsDefined(typeof(ShushEnd), s.End)) { }
                else if (key == "app") s.App = value;
                else if (key == "name") s.AppName = value;
                else if (key == "family") s.Family.Add(value);
                else if (key == "ending") s.Ending = true;
                else if (key == "switch" && Add(s, value.Split('|'))) { }
                else odd = true;
            }
            // Without its end it would never be over
            if (s.End == ShushEnd.App && s.App == null || s.End == ShushEnd.Hour && s.Until == DateTime.MaxValue || !Enum.IsDefined(typeof(ShushEnd), s.End)) s.End = ShushEnd.Me;
            if (s.Switches.Count == 0) s.Damaged = true;
            return s;
        }

        static bool Add(Shush s, string[] part)
        {
            Permission p;
            ShushState state;
            if (part.Length != 4 || !Enum.TryParse(part[0], out p) || !Covered.Contains(p) || s.For(p) != null || !Enum.TryParse(part[1], out state) || !Enum.IsDefined(typeof(ShushState), state)) return false;
            s.Switches.Add(new ShushSwitch { Permission = p, State = state, Everyone = State(part[2]), Desktop = State(part[3]) });
            return true;
        }

        static string Time(DateTime t) { return t.ToString("s", CultureInfo.InvariantCulture); }
        static bool Read(string text, out DateTime t) { return DateTime.TryParseExact(text, "s", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out t); }
        static string State(bool? on) { return on == null ? "?" : on == true ? "on" : "off"; }
        static bool? State(string text) { return text == "on" ? true : text == "off" ? (bool?)false : null; }
    }

    /// <summary>The real switches, on the hidden pages of Windows Settings.</summary>
    public sealed class MainSwitches : IMainSwitches, IDisposable
    {
        const int Attempts = 3;
        readonly HiddenSettings settings;
        Permission? shown;

        public MainSwitches(bool closeIfOpen)
        {
            SettingsReader.MakeRoom(closeIfOpen);
            settings = new HiddenSettings();
        }

        static string Id(Permission p, string scope)
        {
            // Only ever these. The switch for the whole PC needs an administrator, and single apps aren't Shush mode's business.
            if (!Shush.Covered.Contains(p) || scope != Shush.Everyone && scope != Shush.Desktop && scope != Shush.WholePc) throw new ArgumentException("Not a switch Shush mode uses.");
            string id = PageParser.SwitchId(p, scope);
            return id.Substring(0, id.Length - PageParser.AppSwitchId("").Length);
        }

        bool Show(Permission p)
        {
            if (shown == p) return true;
            shown = null;
            if (!SettingsReader.Show(settings, p.ToString())) return false;
            shown = p;
            return true;
        }

        public bool? IsOn(Permission p, string scope)
        {
            string id = Id(p, scope);
            if (!Show(p)) return null;
            bool? on = Switcher.IsOn(settings, id);
            // The location page has a different kind of switch for the whole PC
            return on ?? (scope == Shush.WholePc && Shush.Stored(p, true) == "Deny" ? (bool?)false : null);
        }

        public void Press(Permission p, string scope, bool on)
        {
            string id = Id(p, scope);
            if (scope == Shush.WholePc) throw new ArgumentException("That one needs an administrator.");
            if (!Show(p)) return;
            // Windows greys this one out while the one above it is off, and brings it back a moment later
            if (scope == Shush.Desktop && on) for (int i = 0; i < 8 && IsOn(p, scope) != true; i++) Thread.Sleep(250);
            for (int i = 0; i < Attempts && !settings.IsClosing && !Switcher.Set(settings, id, on); i++) Thread.Sleep(400);
        }

        public void Dispose() { settings.Dispose(); }
    }

    /// <summary>One running program.</summary>
    public sealed class Running
    {
        public int Id, Parent;
        /// <summary>Its path, or the family name of a Store app. Null when Windows won't say.</summary>
        public string What;
    }

    /// <summary>
    /// Whether an app and everything it started is closed. Games often start through a small program that starts the real one and
    /// leaves, so programs from the same folder, and programs started by any of these, count as the app too.
    /// It can't follow a game that another program starts from another folder: then it's over once the launcher is closed.
    /// </summary>
    public sealed class AppWatch
    {
        /// <summary>A launcher may be gone a while before the game appears.</summary>
        public static readonly TimeSpan Pause = TimeSpan.FromSeconds(60), FirstWait = TimeSpan.FromMinutes(3);
        readonly string app, folder;
        readonly HashSet<string> family;
        readonly Func<string, bool> isStranger;
        /// <summary>Its programs, and when each was last seen.</summary>
        readonly Dictionary<int, DateTime> followed = new Dictionary<int, DateTime>();
        readonly HashSet<int> background = new HashSet<int>();
        DateTime last;
        bool seen;

        /// <summary>"family" is added to. "isStranger" is for things a launcher may open that aren't the app, such as a browser.</summary>
        public AppWatch(string app, HashSet<string> family, DateTime now, Func<string, bool> isStranger)
        {
            this.app = app;
            this.family = family;
            this.isStranger = isStranger;
            last = now;
            folder = FolderOf(app);
        }

        /// <summary>Nothing for a program in a folder that other programs share.</summary>
        public static string FolderOf(string app)
        {
            if (!PageParser.IsDesktopId(app)) return null;
            string home = Path.GetDirectoryName(app);
            if (home == null || Path.GetDirectoryName(home) == null) return null;
            home += "\\";
            if (Inside(home, Folder(Environment.SpecialFolder.Windows))) return null;
            // A folder that contains one of these is shared as well
            var shared = new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.CommonApplicationData, Environment.SpecialFolder.ApplicationData, Environment.SpecialFolder.LocalApplicationData,
                Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments }.Select(Folder).Concat(new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @"Downloads\"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\") });
            return shared.Any(s => Inside(s, home)) ? null : home;
        }

        static string Folder(Environment.SpecialFolder f) { return Environment.GetFolderPath(f).TrimEnd('\\') + "\\"; }
        static bool Inside(string path, string folder) { return folder.Length > 1 && path.StartsWith(folder, StringComparison.OrdinalIgnoreCase); }

        bool Belongs(Running r)
        {
            if (r.What == null || background.Contains(r.Id)) return false;
            if (string.Equals(r.What, app, StringComparison.OrdinalIgnoreCase) || family.Contains(r.What)) return true;
            if (Inside(r.What, Folder(Environment.SpecialFolder.Windows)) || isStranger(r.What)) return false;
            return folder != null && Inside(r.What, folder) || followed.ContainsKey(r.Parent);
        }

        /// <summary>Takes what is running now. True once nothing of the app has been running for a while.</summary>
        public bool IsGone(IList<Running> all, DateTime now)
        {
            bool found = false;
            // A program can be listed before the one that started it
            for (bool more = true; more;)
            {
                more = false;
                foreach (Running r in all.Where(x => Belongs(x)))
                {
                    found = true;
                    family.Add(r.What);
                    if (!followed.ContainsKey(r.Id)) more = true;
                    followed[r.Id] = now;
                }
            }
            // One that has left is still named as the parent of what it started. Not for ever, because Windows gives its number out again.
            foreach (int old in followed.Where(f => now - f.Value > Pause).Select(f => f.Key).ToList()) followed.Remove(old);
            if (found) { seen = true; last = now; }
            return now - last >= (seen ? Pause : FirstWait);
        }

        /// <summary>Whether the app itself is running. If not, anything from its folder that is, such as an updater, was there first and isn't waited for.</summary>
        public bool IsRunning(IList<Running> all)
        {
            if (all.Any(r => string.Equals(r.What, app, StringComparison.OrdinalIgnoreCase))) return true;
            background.UnionWith(all.Where(Belongs).Select(r => r.Id).ToList());
            return false;
        }
    }

    /// <summary>Lists what is running, and which program started which.</summary>
    public static class RunningPrograms
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Entry
        {
            public int Size; public uint Usage; public int Id; public IntPtr Heap; public uint Module, Threads; public int Parent, Priority; public uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string File;
        }
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateToolhelp32Snapshot(uint what, int process);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr list, ref Entry e);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr list, ref Entry e);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

        public static List<Running> Now()
        {
            var all = new List<Running>();
            IntPtr list = CreateToolhelp32Snapshot(2 /* programs */, 0);
            if (list == new IntPtr(-1)) return all;
            try
            {
                var e = new Entry { Size = Marshal.SizeOf(typeof(Entry)) };
                for (bool more = Process32FirstW(list, ref e); more; more = Process32NextW(list, ref e))
                    if (e.Id != 0) all.Add(new Running { Id = e.Id, Parent = e.Parent, What = ProcessIdentity.Of(e.Id) });
            }
            finally { CloseHandle(list); }
            return all;
        }
    }

    /// <summary>Has Windows start Shushit once after a restart while Shush mode is on, so nobody is left wondering where their mic went.</summary>
    public sealed class ComeBack
    {
        const string Name = "Shushit Shush mode";
        readonly string key;

        public ComeBack(string key = @"Software\Microsoft\Windows\CurrentVersion\RunOnce") { this.key = key; }

        public static string Command(string program, string settingsPath) { return "\"" + program + "\" " + (settingsPath == null ? "" : "--settings \"" + settingsPath + "\" ") + "--watch"; }

        public string Current { get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(key)) return k == null ? null : k.GetValue(Name) as string; } }

        public void Set(string command) { using (RegistryKey k = Registry.CurrentUser.CreateSubKey(key)) k.SetValue(Name, command); }

        public void Clear() { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(key, true)) if (k != null) k.DeleteValue(Name, false); }
    }
}
