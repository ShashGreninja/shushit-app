using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace Shushit
{
    public enum Category { Browser, Calls, Recording, Assistant, Developer, Exam, Game, Windows, Other, Helper, Unknown }
    public enum Preset { Relaxed, Balanced, Strict, Custom }
    public enum Theme { Windows, Light, Dark }

    /// <summary>What one app is expected to use, whatever the rules for its kind say.</summary>
    public sealed class AppRule
    {
        public string Id, Name;
        public HashSet<Permission> Expected;
    }

    /// <summary>
    /// Everything the user can choose. The rules only decide what gets pointed out: nothing here blocks an app.
    /// </summary>
    public sealed class Settings
    {
        public Period Period = Period.Week;
        public Theme Theme = Theme.Dark;
        public bool ScanOnOpen = true, CloseWindowsSettings = true;
        /// <summary>Off until chosen, because it keeps the app running after its window is closed.</summary>
        public bool Watch;
        public bool WeeklySummary = true;
        public DateTime LastSummary = DateTime.MinValue;
        /// <summary>Whether a scan has ever finished. Until then the app explains itself and waits to be told.</summary>
        public bool Started;
        /// <summary>Whether the first result has been shown.</summary>
        public bool Introduced;
        /// <summary>Switch things off again when something else turns them back on.</summary>
        public bool KeepOff;
        /// <summary>Whether the charts at the bottom of the home page are open. They stay the way they were left.</summary>
        public bool MoreCharts = true;
        readonly Dictionary<Category, HashSet<Permission>> rules = new Dictionary<Category, HashSet<Permission>>();
        readonly Dictionary<string, AppRule> appRules = new Dictionary<string, AppRule>(StringComparer.OrdinalIgnoreCase);

        // What each kind of app is expected to use: m = microphone, c = camera, l = location, s = screen
        static readonly Dictionary<Preset, Dictionary<Category, string>> Presets = new Dictionary<Preset, Dictionary<Category, string>> {
            { Preset.Relaxed, Table("mcls", "mcls", "mcls", "mcls", "mcls", "mcls", "m", "mcls", "mcls", "mcls", "") },
            { Preset.Balanced, Table("mcls", "mcs", "mcs", "mc", "", "mcs", "m", "mcls", "", "", "") },
            { Preset.Strict, Table("mc", "mc", "ms", "m", "", "mcs", "", "l", "", "", "") } };

        public static readonly string DefaultPath = PathIn("Shushit");
        /// <summary>Where they were while the app was called Privacy Scanner.</summary>
        public static readonly string OldPath = PathIn("PrivacyScanner");

        static string PathIn(string folder) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), folder, "settings.txt"); }

        /// <summary>Where the file really is. Windows keeps the files of Store apps in a private folder, without telling the app.</summary>
        public static string RealPath(string path) { return RealPath(path, StoreFamily()); }

        public static string RealPath(string path, string family)
        {
            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData) + "\\";
            if (family == null || !path.StartsWith(roaming, StringComparison.OrdinalIgnoreCase)) return path;
            string mine = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages", family, @"LocalCache\Roaming", path.Substring(roaming.Length));
            return File.Exists(mine) ? mine : path;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetCurrentPackageFamilyName(ref uint length, StringBuilder name);

        /// <summary>The name Windows gives a Store app, or nothing when this isn't running as one.</summary>
        static string StoreFamily()
        {
            uint length = 256;
            var name = new StringBuilder(256);
            return GetCurrentPackageFamilyName(ref length, name) == 0 ? name.ToString() : null;
        }

        public Settings() { Use(Preset.Balanced); }

        static Dictionary<Category, string> Table(params string[] cells)
        {
            var categories = (Category[])Enum.GetValues(typeof(Category));
            return categories.Select((c, i) => new { c, i }).ToDictionary(x => x.c, x => cells[x.i]);
        }

        public Preset Preset
        {
            get
            {
                foreach (var p in Presets) if (p.Value.All(r => Letters(rules[r.Key]) == r.Value)) return p.Key;
                return Preset.Custom;
            }
        }

        public void Use(Preset preset)
        {
            if (preset == Preset.Custom) return;
            foreach (var rule in Presets[preset]) rules[rule.Key] = FromLetters(rule.Value);
        }

        public bool Expects(Category category, Permission p) { return rules[category].Contains(p); }

        public void Expect(Category category, Permission p, bool expected)
        {
            if (expected) rules[category].Add(p); else rules[category].Remove(p);
        }

        // The same app keeps its rule when an update moves it to a new version folder
        static string Key(string id) { return PageParser.IsDesktopId(id) ? PageParser.WithoutVersions(id) : id; }

        public List<AppRule> AppRules { get { return appRules.Values.OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase).ToList(); } }

        public AppRule RuleFor(string id)
        {
            AppRule rule;
            return appRules.TryGetValue(Key(id), out rule) ? rule : null;
        }

        /// <summary>Gives an app its own rule, starting from the one for its kind so that nothing changes yet.</summary>
        public AppRule AddRule(string id, string name, Category category)
        {
            AppRule rule = RuleFor(id);
            if (rule == null) appRules[Key(id)] = rule = new AppRule { Id = id, Name = name, Expected = new HashSet<Permission>(rules[category]) };
            return rule;
        }

        public void RemoveRule(string id) { appRules.Remove(Key(id)); }

        public bool Expects(AppRow app, Permission p)
        {
            AppRule rule = RuleFor(app.Id);
            return rule != null ? rule.Expected.Contains(p) : Expects(app.Category, p);
        }

        /// <summary>True when the app used this in the period and no rule expects it to.</summary>
        public bool IsWorthALook(AppRow app, Permission p, DateTime cutoff)
        {
            Use use;
            return app.Uses.TryGetValue(p, out use) && use.Since(cutoff) && !Expects(app, p);
        }

        public string ToText()
        {
            var s = new StringBuilder("# Shushit settings. Safe to delete: the app goes back to its defaults.\r\n");
            s.AppendLine("version=2").AppendLine("period=" + Period).AppendLine("look=" + Theme).AppendLine("scanOnOpen=" + ScanOnOpen).AppendLine("closeWindowsSettings=" + CloseWindowsSettings);
            s.AppendLine("watch=" + Watch).AppendLine("weeklySummary=" + WeeklySummary);
            if (LastSummary != DateTime.MinValue) s.AppendLine("lastSummary=" + LastSummary.ToString("s"));
            if (!Started) s.AppendLine("started=False");
            if (Introduced) s.AppendLine("introduced=True");
            if (KeepOff) s.AppendLine("keepOff=True");
            if (!MoreCharts) s.AppendLine("moreCharts=False");
            s.AppendLine("preset=" + Preset);
            if (Preset == Preset.Custom) foreach (var r in rules) s.AppendLine("rule." + r.Key + "=" + Letters(r.Value));
            foreach (AppRule r in AppRules) s.AppendLine("app=" + Letters(r.Expected) + "|" + r.Id + "|" + r.Name);
            return s.ToString();
        }

        /// <summary>Ignores anything it can't read, so a damaged file never stops the app.</summary>
        public static Settings Parse(string text)
        {
            // Files from before this was written down belong to people who have scanned
            var s = new Settings { Started = true };
            List<string> lines = text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] != '#' && l.Contains('=')).ToList();
            // Before version 2 there was no screen permission, so a missing "s" wasn't a choice
            bool noScreen = !lines.Any(l => l.StartsWith("version="));
            foreach (string line in lines)
            {
                string key = line.Substring(0, line.IndexOf('=')), value = line.Substring(line.IndexOf('=') + 1);
                bool on;
                Category category;
                if (key == "period") Read(value, ref s.Period);
                else if (key == "look") Read(value, ref s.Theme);
                // Up to version 0.5, "Windows" was only the default. Light and Dark were real choices.
                else if (key == "theme" && value != "Windows") Read(value, ref s.Theme);
                else if (key == "scanOnOpen" && bool.TryParse(value, out on)) s.ScanOnOpen = on;
                else if (key == "closeWindowsSettings" && bool.TryParse(value, out on)) s.CloseWindowsSettings = on;
                else if (key == "watch" && bool.TryParse(value, out on)) s.Watch = on;
                else if (key == "weeklySummary" && bool.TryParse(value, out on)) s.WeeklySummary = on;
                else if (key == "started" && bool.TryParse(value, out on)) s.Started = on;
                else if (key == "introduced" && bool.TryParse(value, out on)) s.Introduced = on;
                else if (key == "keepOff" && bool.TryParse(value, out on)) s.KeepOff = on;
                else if (key == "moreCharts" && bool.TryParse(value, out on)) s.MoreCharts = on;
                else if (key == "lastSummary") DateTime.TryParseExact(value, "s", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out s.LastSummary);
                else if (key == "preset") { var p = Preset.Balanced; Read(value, ref p); s.Use(p); }
                else if (key.StartsWith("rule.") && IsName(key.Substring(5), out category)) s.rules[category] = noScreen ? WithScreen(FromLetters(value), category) : FromLetters(value);
                else if (key == "app")
                {
                    string[] part = value.Split(new[] { '|' }, 3);
                    if (part.Length == 3 && part[1].Length > 0 && part[2].Length > 0) 
                    {
                        HashSet<Permission> expected = FromLetters(part[0]);
                        if (noScreen) WithScreen(expected, ProgramInfo.CategoryOf(new AppRow { Id = part[1], IsDesktop = PageParser.IsDesktopId(part[1]) }));
                        s.appRules[Key(part[1])] = new AppRule { Id = part[1], Name = part[2], Expected = expected };
                    }
                }
                else if (key == "fine") s.AddFine(value);
            }
            return s;
        }

        static HashSet<Permission> WithScreen(HashSet<Permission> set, Category category)
        {
            if (Presets[Preset.Balanced][category].Contains('s')) set.Add(Permission.Screen);
            return set;
        }

        // Version 0.3 saved "This is fine" as "fine=Location C:\...\app.exe"
        void AddFine(string value)
        {
            Permission p;
            int space = value.IndexOf(' ');
            if (space < 1 || space == value.Length - 1 || !IsName(value.Substring(0, space), out p)) return;
            string id = value.Substring(space + 1);
            var app = new AppRow { Id = id, IsDesktop = PageParser.IsDesktopId(id) };
            if (!app.IsDesktop && id.LastIndexOf('_') < 1) return;
            AddRule(id, ProgramInfo.NameOf(id), ProgramInfo.CategoryOf(app)).Expected.Add(p);
        }

        /// <summary>Copies the choices made under the old name, once. The old file stays where it is.</summary>
        public static void CarryOver(string from, string to)
        {
            try
            {
                if (File.Exists(to) || !File.Exists(from)) return;
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                File.Copy(from, to);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public static Settings Load(string path)
        {
            try { return File.Exists(path) ? Parse(File.ReadAllText(path)) : new Settings(); }
            catch (IOException e) { Problems.Note("Reading settings", e); return new Settings(); }
            catch (UnauthorizedAccessException e) { Problems.Note("Reading settings", e); return new Settings(); }
        }

        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, ToText());
        }

        static bool IsName<T>(string text, out T value) where T : struct { return Enum.TryParse(text, true, out value) && Enum.IsDefined(typeof(T), value); }
        static void Read<T>(string text, ref T value) where T : struct { T read; if (IsName(text, out read)) value = read; }

        static string Letters(HashSet<Permission> set)
        {
            return (set.Contains(Permission.Microphone) ? "m" : "") + (set.Contains(Permission.Camera) ? "c" : "") + (set.Contains(Permission.Location) ? "l" : "") + (set.Contains(Permission.Screen) ? "s" : "");
        }

        static HashSet<Permission> FromLetters(string s)
        {
            var set = new HashSet<Permission>();
            if (s.Contains('m')) set.Add(Permission.Microphone);
            if (s.Contains('c')) set.Add(Permission.Camera);
            if (s.Contains('l')) set.Add(Permission.Location);
            if (s.Contains('s')) set.Add(Permission.Screen);
            return set;
        }
    }
}
