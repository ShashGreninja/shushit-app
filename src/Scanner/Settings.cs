using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace PrivacyScanner
{
    public enum Category { Browser, Calls, Recording, Assistant, Exam, Game, Windows, Other, Helper, Unknown }
    public enum Preset { Relaxed, Balanced, Strict, Custom }
    public enum Theme { Windows, Light, Dark }

    /// <summary>
    /// Everything the user can choose. The rules only decide what gets pointed out: nothing here blocks an app.
    /// </summary>
    public sealed class Settings
    {
        public Period Period = Period.Week;
        public Theme Theme = Theme.Windows;
        public bool ScanOnOpen = true, CloseWindowsSettings = true;
        readonly Dictionary<Category, HashSet<Permission>> rules = new Dictionary<Category, HashSet<Permission>>();
        readonly HashSet<string> fine = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // What each kind of app is expected to use: m = microphone, c = camera, l = location
        static readonly Dictionary<Preset, Dictionary<Category, string>> Presets = new Dictionary<Preset, Dictionary<Category, string>> {
            { Preset.Relaxed, Table("mcl", "mcl", "mcl", "mcl", "mcl", "m", "mcl", "mcl", "mcl", "") },
            { Preset.Balanced, Table("mcl", "mc", "mc", "mc", "mc", "m", "mcl", "", "", "") },
            { Preset.Strict, Table("mc", "mc", "m", "m", "mc", "", "l", "", "", "") } };

        public static readonly string DefaultPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PrivacyScanner", "settings.txt");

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

        // One app's exceptions, kept separate from the rules for its kind
        static string FineKey(string id, Permission p) { return p + " " + (PageParser.IsDesktopId(id) ? PageParser.WithoutVersions(id) : id); }
        public bool IsFine(string id, Permission p) { return fine.Contains(FineKey(id, p)); }
        public void SetFine(string id, Permission p, bool isFine) { if (isFine) fine.Add(FineKey(id, p)); else fine.Remove(FineKey(id, p)); }
        public int FineCount { get { return fine.Count; } }
        public void ForgetFine() { fine.Clear(); }

        /// <summary>True when the app used this in the period and neither a rule nor the user expects it to.</summary>
        public bool IsWorthALook(AppRow app, Permission p, DateTime cutoff)
        {
            Use use;
            return app.Uses.TryGetValue(p, out use) && use.Since(cutoff) && !Expects(app.Category, p) && !IsFine(app.Id, p);
        }

        public string ToText()
        {
            var s = new StringBuilder("# Privacy Scanner settings. Safe to delete: the app goes back to its defaults.\r\n");
            s.AppendLine("period=" + Period).AppendLine("theme=" + Theme).AppendLine("scanOnOpen=" + ScanOnOpen).AppendLine("closeWindowsSettings=" + CloseWindowsSettings);
            s.AppendLine("preset=" + Preset);
            if (Preset == Preset.Custom) foreach (var r in rules) s.AppendLine("rule." + r.Key + "=" + Letters(r.Value));
            foreach (string f in fine) s.AppendLine("fine=" + f);
            return s.ToString();
        }

        /// <summary>Ignores anything it can't read, so a damaged file never stops the app.</summary>
        public static Settings Parse(string text)
        {
            var s = new Settings();
            foreach (string line in text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] != '#' && l.Contains('=')))
            {
                string key = line.Substring(0, line.IndexOf('=')), value = line.Substring(line.IndexOf('=') + 1);
                bool on;
                Category category;
                if (key == "period") Read(value, ref s.Period);
                else if (key == "theme") Read(value, ref s.Theme);
                else if (key == "scanOnOpen" && bool.TryParse(value, out on)) s.ScanOnOpen = on;
                else if (key == "closeWindowsSettings" && bool.TryParse(value, out on)) s.CloseWindowsSettings = on;
                else if (key == "preset") { var p = Preset.Balanced; Read(value, ref p); s.Use(p); }
                else if (key.StartsWith("rule.") && IsName(key.Substring(5), out category)) s.rules[category] = FromLetters(value);
                else if (key == "fine") s.fine.Add(value);
            }
            return s;
        }

        public static Settings Load(string path)
        {
            try { return File.Exists(path) ? Parse(File.ReadAllText(path)) : new Settings(); }
            catch (IOException) { return new Settings(); }
            catch (UnauthorizedAccessException) { return new Settings(); }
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
            return (set.Contains(Permission.Microphone) ? "m" : "") + (set.Contains(Permission.Camera) ? "c" : "") + (set.Contains(Permission.Location) ? "l" : "");
        }

        static HashSet<Permission> FromLetters(string s)
        {
            var set = new HashSet<Permission>();
            if (s.Contains('m')) set.Add(Permission.Microphone);
            if (s.Contains('c')) set.Add(Permission.Camera);
            if (s.Contains('l')) set.Add(Permission.Location);
            return set;
        }
    }
}
