using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

[assembly: AssemblyTitle("Shushit for the command line")]
[assembly: AssemblyProduct("Shushit")]
[assembly: AssemblyVersion("1.1.0.0")]

namespace Shushit
{
    /// <summary>What was typed, checked but not yet acted on.</summary>
    public sealed class CliOptions
    {
        public string Command = "scan", Subject, SettingsPath, Error;
        public Period? Period;
        public Permission? Permission;
        public bool Json, All, Close;

        static readonly string[] Commands = { "scan", "why", "know", "fine", "watch", "sites", "starts", "changes", "rules", "help", "version" };

        public static CliOptions Parse(string[] args)
        {
            var o = new CliOptions();
            var words = new List<string>();
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a == "--json") o.Json = true;
                else if (a == "--all") o.All = true;
                else if (a == "--close-settings") o.Close = true;
                else if (a == "--help" || a == "-h" || a == "/?") words.Insert(0, "help");
                else if (a == "--version") words.Insert(0, "version");
                else if (a == "--period" || a == "--only" || a == "--settings")
                {
                    if (++i == args.Length) return Wrong(a + " needs a value.");
                    Period period;
                    Permission? permission;
                    if (a == "--settings") o.SettingsPath = args[i];
                    else if (a == "--period")
                    {
                        if (!IsName(args[i], out period)) return Wrong("--period can be week, month, year or all.");
                        o.Period = period;
                    }
                    else
                    {
                        if ((permission = PermissionNamed(args[i])) == null) return Wrong("--only can be mic, camera, location or screen.");
                        o.Permission = permission;
                    }
                }
                else if (a.StartsWith("-")) return Wrong("There's no option called " + a + ".");
                else words.Add(a);
            }
            if (words.Count == 0) return o;
            o.Command = words[0].ToLowerInvariant();
            if (!Commands.Contains(o.Command)) return Wrong("There's no command called " + words[0] + ".");
            o.Subject = words.Count > 1 ? string.Join(" ", words.Skip(1)) : null;
            if (o.Subject == null && (o.Command == "why" || o.Command == "know" || o.Command == "fine")) return Wrong("Say which app, for example: shushit " + o.Command + " docker");
            return o;
        }

        static CliOptions Wrong(string error) { return new CliOptions { Error = error }; }

        static bool IsName<T>(string text, out T value) where T : struct { return Enum.TryParse(text, true, out value) && Enum.IsDefined(typeof(T), value) && !char.IsDigit(text[0]); }

        static Permission? PermissionNamed(string text)
        {
            Permission p;
            if (text.Equals("mic", StringComparison.OrdinalIgnoreCase)) return Shushit.Permission.Microphone;
            return text.Length > 0 && IsName(text, out p) ? p : (Permission?)null;
        }
    }

    /// <summary>Turns a scan into text or JSON. Knows nothing about the console, so it can be tested.</summary>
    public static class CliText
    {
        static readonly Permission[] All = { Permission.Microphone, Permission.Camera, Permission.Location, Permission.Screen };

        public sealed class Line { public AppRow App; public Permission Permission; public Use Use; public bool Flagged; }

        /// <summary>Every use in the period, the ones worth a look first.</summary>
        public static List<Line> Lines(IEnumerable<AppRow> rows, Settings settings, DateTime cutoff, Permission? only)
        {
            return rows.SelectMany(r => All.Where(p => r.Uses.ContainsKey(p) && r.Uses[p].Since(cutoff) && (only == null || only == p))
                    .Select(p => new Line { App = r, Permission = p, Use = r.Uses[p], Flagged = settings.IsWorthALook(r, p, cutoff) }))
                .OrderByDescending(l => l.Flagged).ThenByDescending(l => l.Use.Last ?? DateTime.MaxValue).ToList();
        }

        public static string Table(List<Line> lines, Period period, bool all, DateTime now, CultureInfo culture)
        {
            var s = new StringBuilder();
            int flagged = lines.Count(l => l.Flagged);
            string when = period == Period.Week ? "in the last 7 days" : period == Period.Month ? "in the last 30 days" : period == Period.Year ? "in the last year" : "on record";
            List<Line> shown = all ? lines : lines.Where(l => l.Flagged).ToList();
            if (shown.Count > 0)
            {
                var cells = shown.Select(l => new[] { l.Flagged ? "!" : " ", Short(l.App.Name, 34), l.Permission.ToString(), Wording.When(l.Use, now, culture), l.App.Owner == null ? "" : "part of " + l.App.Owner }).ToList();
                int name = Math.Max(3, cells.Max(c => c[1].Length)), last = Math.Max(9, cells.Max(c => c[3].Length));
                s.AppendLine("  " + "App".PadRight(name) + "  " + "Used".PadRight(10) + "  Last used");
                foreach (string[] c in cells) s.AppendLine((c[0] + " " + c[1].PadRight(name) + "  " + c[2].PadRight(10) + "  " + c[3].PadRight(last) + "  " + c[4]).TrimEnd());
                s.AppendLine();
            }
            s.AppendLine(lines.Count == 0 ? "Nothing used your microphone, camera, location or screen " + when + "."
                : flagged == 0 ? "Nothing unusual " + when + ". " + Wording.Count(lines.Select(l => l.App).Distinct().Count(), "app", "apps") + " did only what your rules expect."
                : Wording.Count(flagged, "use is", "uses are") + " worth a look, out of " + lines.Count + " " + when + ".");
            if (flagged > 0) s.AppendLine("To see why, type: shushit why \"" + lines[0].App.Name + "\"");
            if (!all && lines.Count > flagged) s.AppendLine("To see everything, add --all");
            return s.ToString();
        }

        /// <summary>For scripts. Times are ISO 8601, and the names of the fields won't change.</summary>
        public static string Json(List<Line> lines, Period period, Preset preset, DateTime now)
        {
            var s = new StringBuilder();
            s.Append("{\r\n  \"scanned\": ").Append(Quote(now.ToString("s"))).Append(",\r\n  \"period\": ").Append(Quote(period.ToString().ToLowerInvariant()));
            s.Append(",\r\n  \"preset\": ").Append(Quote(preset.ToString().ToLowerInvariant())).Append(",\r\n  \"uses\": [");
            for (int i = 0; i < lines.Count; i++)
            {
                Line l = lines[i];
                s.Append(i == 0 ? "\r\n" : ",\r\n").Append("    { \"app\": ").Append(Quote(l.App.Name)).Append(", \"id\": ").Append(Quote(l.App.Id));
                s.Append(", \"kind\": ").Append(Quote(l.App.Category.ToString().ToLowerInvariant())).Append(", \"permission\": ").Append(Quote(l.Permission.ToString().ToLowerInvariant()));
                s.Append(", \"lastUsed\": ").Append(l.Use.Last == null ? "null" : Quote(l.Use.Last.Value.ToString("s"))).Append(", \"worthALook\": ").Append(l.Flagged ? "true" : "false").Append(" }");
            }
            return s.Append(lines.Count == 0 ? "]\r\n}" : "\r\n  ]\r\n}").ToString();
        }

        public static string Quote(string text)
        {
            if (text == null) return "null";
            var s = new StringBuilder("\"");
            foreach (char c in text)
            {
                if (c == '"' || c == '\\') s.Append('\\').Append(c);
                else if (c < ' ') s.Append("\\u").Append(((int)c).ToString("x4"));
                else s.Append(c);
            }
            return s.Append('"').ToString();
        }

        /// <summary>The apps a few typed letters could mean. An exact name wins over names that only contain it.</summary>
        public static List<AppRow> Matching(IEnumerable<AppRow> rows, string typed)
        {
            List<AppRow> found = rows.Where(r => Contains(r.Name, typed) || Contains(r.Owner, typed) || (r.IsDesktop && Contains(Path.GetFileName(r.Id), typed))).ToList();
            List<AppRow> exact = found.Where(r => string.Equals(r.Name, typed, StringComparison.CurrentCultureIgnoreCase)).ToList();
            return exact.Count > 0 ? exact : found;
        }

        public static string Why(AppRow app, ProgramDetails d, Settings settings, DateTime now, CultureInfo culture)
        {
            var s = new StringBuilder(app.Name + "\r\n");
            if (d.What != null) s.AppendLine("  " + d.What);
            if (app.Owner != null) s.AppendLine("  Part of:   " + app.Owner);
            s.AppendLine("  Made by:   " + d.MadeBy);
            if (d.Where != null) s.AppendLine("  Where:     " + d.Where);
            foreach (Permission p in All.Where(app.Uses.ContainsKey))
            {
                Use use = app.Uses[p];
                string reason;
                s.AppendLine("  " + (p + ":").PadRight(11) + (use.Happened ? Wording.When(use, now, culture) : "allowed, never used") + (use.Happened && !settings.Expects(app, p) ? ", not expected by your rules" : ""));
                if (d.Known != null && d.Known.Reasons.TryGetValue(p, out reason)) s.AppendLine("  " + new string(' ', 11) + reason);
            }
            return s.ToString();
        }

        public static string Live(LiveUse use, Settings settings, CultureInfo culture)
        {
            string what = " your " + use.Permission.ToString().ToLowerInvariant();
            if (use.Ended != null) return "  " + use.Ended.Value.ToString("T", culture) + "  " + use.Name + " stopped using" + what;
            bool expected = settings.Expects(use.ToApp(), use.Permission);
            return (expected ? "  " : "! ") + use.Started.ToString("T", culture) + "  " + use.Name + " is using" + what + (expected ? "" : ", not expected by your rules");
        }

        /// <summary>Columns under their names, or the same as JSON.</summary>
        static string Rows(string[] names, List<string[]> cells, bool json, string empty)
        {
            if (json) return cells.Count == 0 ? "[]" : "[\r\n" + string.Join(",\r\n", cells.Select(c => "  { " + string.Join(", ", c.Select((v, i) => Quote(names[i].Substring(0, 1).ToLowerInvariant() + names[i].Substring(1).Replace(" ", "")) + ": " + Quote(v))) + " }")) + "\r\n]";
            if (cells.Count == 0) return empty;
            int[] widths = names.Select((n, i) => Math.Max(n.Length, cells.Max(c => Short(c[i] ?? "", 40).Length))).ToArray();
            return string.Join("\r\n", new[] { names }.Concat(cells).Select(c => ("  " + string.Join("  ", c.Select((v, i) => Short(v ?? "", 40).PadRight(widths[i])))).TrimEnd()));
        }

        /// <summary>The last time each website used something, as the browser extension told it.</summary>
        public static string Sites(IEnumerable<SiteNotes> notes, Permission? only, bool json, DateTime now, CultureInfo culture)
        {
            List<SiteNotes> all = notes.ToList();
            var cells = all.SelectMany(n => n.Uses.Where(u => only == null || u.Permission == only).Select(u => new { n.Browser, Use = u })).GroupBy(x => x.Browser + " " + x.Use.Site + " " + x.Use.Permission).Select(g => g.OrderByDescending(x => x.Use.Started).First()).OrderByDescending(x => x.Use.Started)
                .Select(x => new[] { x.Use.Site, json ? x.Use.Permission.ToString().ToLowerInvariant() : x.Use.Permission.ToString(), json ? x.Use.Started.ToString("s") : x.Use.Ended == null ? "now" : Wording.When(new Use { Last = x.Use.Started }, now, culture), json ? x.Browser : culture.TextInfo.ToTitleCase(x.Browser) }).ToList();
            return Rows(new[] { "Website", "Used", "Last used", "Browser" }, cells, json, all.Count == 0 ? "No website names yet. Turn them on in the app, under Settings, and add the Shushit extension." : "No website used anything in the last " + SiteNotes.Days + " days.");
        }

        public static string StartList(IEnumerable<StartingApp> apps, bool json) { return Rows(new[] { "App", "Id" }, apps.Select(a => new[] { a.Name, a.Id }).ToList(), json, "Nothing Shushit can see starts with Windows."); }

        /// <summary>What Shushit switched off and hasn't turned back on, the newest first.</summary>
        public static string Changes(IEnumerable<Change> changes, bool json, DateTime now, CultureInfo culture)
        {
            return Rows(new[] { "App", "Off", "Since" }, changes.Where(c => c.State == ChangeState.Off).OrderByDescending(c => c.When)
                .Select(c => new[] { c.Switch.Name, json ? c.Switch.Permission.ToString().ToLowerInvariant() : c.Switch.Permission.ToString(), json ? c.When.ToString("s") : Wording.When(new Use { Last = c.When }, now, culture) }).ToList(), json, "Shushit hasn't switched anything off.");
        }

        /// <summary>One line for each change, so a script can read them as they come.</summary>
        public static string LiveJson(LiveUse use, Settings settings)
        {
            return "{ \"app\": " + Quote(use.Name) + ", \"id\": " + Quote(use.Id) + ", \"permission\": " + Quote(use.Permission.ToString().ToLowerInvariant()) + ", \"started\": " + Quote(use.Started.ToString("s")) + ", \"ended\": " + (use.Ended == null ? "null" : Quote(use.Ended.Value.ToString("s"))) + ", \"worthALook\": " + (settings.Expects(use.ToApp(), use.Permission) ? "false" : "true") + " }";
        }

        public static string Rules(Settings settings)
        {
            var s = new StringBuilder("Preset: " + settings.Preset + "\r\n\r\n  " + "Expected to use".PadRight(18) + "Mic  Camera  Location  Screen\r\n");
            foreach (Category c in Enum.GetValues(typeof(Category)))
                s.AppendLine(("  " + c.ToString().PadRight(18) + Mark(settings.Expects(c, Permission.Microphone), 5) + Mark(settings.Expects(c, Permission.Camera), 8) + Mark(settings.Expects(c, Permission.Location), 10) + Mark(settings.Expects(c, Permission.Screen), 6)).TrimEnd());
            foreach (AppRule r in settings.AppRules) s.AppendLine("  " + Short(r.Name, 40) + ": " + (r.Expected.Count == 0 ? "nothing" : string.Join(", ", r.Expected.OrderBy(p => p).Select(p => p.ToString().ToLowerInvariant()))));
            return s.ToString();
        }

        static string Mark(bool yes, int width) { return (yes ? "yes" : "-").PadRight(width); }
        static bool Contains(string text, string part) { return text != null && text.IndexOf(part, StringComparison.CurrentCultureIgnoreCase) >= 0; }
        static string Short(string text, int most) { return text.Length <= most ? text : text.Substring(0, most - 3) + "..."; }
    }

    /// <summary>
    /// The command line itself. Ends with 0 when nothing stands out, 1 when something is worth a look,
    /// and 2 when it couldn't do what was asked.
    /// </summary>
    public static class Cli
    {
        const string Help = @"Shushit shows which apps used your microphone, camera, location and screen.
It reads what Windows recorded and changes no permissions. Nothing leaves this PC.

  shushit                 scan, and show what's worth a look
  shushit why <app>       scan, and explain one app
  shushit fine <app>      scan, and stop pointing out what this app did
  shushit know <app>      say what an app is, without scanning
  shushit watch           say when an app starts using the microphone or camera
  shushit sites           show which websites used something
  shushit starts          show which apps start with Windows
  shushit changes         show what the Shushit app switched off
  shushit rules           show your rules
  shushit rules <preset>  use relaxed, balanced or strict

  --all                   show every use, not only the unusual ones
  --period <time>         week, month, year or all
  --only <permission>     mic, camera, location or screen
  --json                  give the result to another program
  --close-settings        close Windows Settings if it's open

A scan reads the pages of Windows Settings, kept off the screen, for a few seconds.
It can't run while Settings is open. It uses the same rules as the Shushit app.

Ends with 0 when nothing stands out, 1 when something does, 2 if it failed.";

        [STAThread]
        static int Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            Console.CancelKeyPress += delegate { HiddenSettings.Abandon(); };
            CliOptions o = CliOptions.Parse(args);
            if (o.Error != null) return Fail(o.Error + " For help, type: shushit help");
            try { return Run(o); }
            catch (ScanException e) { return Fail(e.Message); }
            catch (SettingsOpenException) { return Fail("Windows Settings is open. Close it, or add --close-settings."); }
            catch (IOException e) { return Fail(e.Message); }
            catch (UnauthorizedAccessException e) { return Fail(e.Message); }
        }

        static int Run(CliOptions o)
        {
            string path = o.SettingsPath ?? Settings.DefaultPath;
            if (o.Command == "help") { Console.WriteLine(Help); return 0; }
            if (o.Command == "version") { Console.WriteLine("Shushit " + Assembly.GetExecutingAssembly().GetName().Version.ToString(3)); return 0; }
            if (o.Command == "know") return Know(o.Subject);
            Settings settings = Settings.Load(path);
            if (o.Command == "rules") return Rules(settings, o.Subject, path);

            if (o.Command == "watch") return Watch(settings, o.Json);
            if (o.Command == "starts") { Console.WriteLine(CliText.StartList(Starts.Read(ProgramInfo.NameOf), o.Json)); return 0; }
            if (o.Command == "sites") { Console.WriteLine(CliText.Sites(SiteNotes.ReadAll(Path.GetDirectoryName(Path.GetFullPath(path)), DateTime.Now), o.Permission, o.Json, DateTime.Now, CultureInfo.CurrentCulture)); return 0; }
            if (o.Command == "changes") { Console.WriteLine(CliText.Changes(new ChangeLog(ChangeLog.PathFor(path)).Changes, o.Json, DateTime.Now, CultureInfo.CurrentCulture)); return 0; }

            List<AppRow> rows = Scan(o.Close);
            DateTime now = DateTime.Now;
            CultureInfo culture = CultureInfo.CurrentCulture;
            Period period = o.Period ?? settings.Period;
            if (o.Command == "scan")
            {
                List<CliText.Line> lines = CliText.Lines(rows, settings, AppTable.Cutoff(period, now), o.Permission);
                Console.WriteLine(o.Json ? CliText.Json(lines, period, settings.Preset, now) : CliText.Table(lines, period, o.All, now, culture));
                return lines.Any(l => l.Flagged) ? 1 : 0;
            }

            List<AppRow> found = CliText.Matching(rows, o.Subject);
            if (found.Count == 0) return Fail("No app on record is called " + o.Subject + ".");
            if (o.Command == "why")
            {
                foreach (AppRow app in found) Console.WriteLine(CliText.Why(app, ProgramInfo.Describe(app), settings, now, culture));
                return 0;
            }
            if (found.Count > 1) return Fail("That could be " + Wording.List(found.Select(a => a.Name).ToList()) + ". Type the full name.");
            AppRule rule = settings.AddRule(found[0].Id, found[0].Name, found[0].Category);
            foreach (var use in found[0].Uses.Where(u => u.Value.Happened)) rule.Expected.Add(use.Key);
            settings.Save(path);
            Console.WriteLine(found[0].Name + " won't be pointed out for what it has used so far. You can change this under Rules in the app.");
            return 0;
        }

        /// <summary>Runs until Ctrl+C.</summary>
        static int Watch(Settings settings, bool json)
        {
            var end = new System.Threading.ManualResetEvent(false);
            Console.CancelKeyPress += (s, e) => { e.Cancel = true; end.Set(); };
            using (var monitor = new LiveMonitor())
            {
                monitor.Changed += use => Console.WriteLine(json ? CliText.LiveJson(use, settings) : CliText.Live(use, settings, CultureInfo.CurrentCulture));
                monitor.Start();
                Console.Error.WriteLine("Watching the microphone" + (monitor.SeesCamera ? " and camera" : ". This version of Windows doesn't say who uses the camera") + ". Press Ctrl+C to stop.");
                end.WaitOne();
            }
            return 0;
        }

        static List<AppRow> Scan(bool close)
        {
            // Goes to the error stream, so it never ends up in a file of results
            Console.Error.WriteLine("Scanning...");
            List<AppRow> rows = AppTable.Build(SettingsReader.ReadAll(close, null), OlderRecords.Read(), ProgramInfo.NameOf);
            foreach (AppRow row in rows) { row.Owner = ProgramInfo.OwnerOf(row); row.Category = ProgramInfo.CategoryOf(row); }
            return rows;
        }

        static int Know(string name)
        {
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return Fail("That isn't the name of an app.");
            KnownApp app = KnownApps.Find(@"C:\" + name) ?? KnownApps.Find(@"C:\" + name + ".exe");
            if (app == null) return Fail("Shushit doesn't know " + name + ". Try the name of its file, such as Zoom.exe.");
            Console.WriteLine(app.What + "\r\nKind: " + app.Category);
            foreach (var r in app.Reasons) Console.WriteLine(r.Key + ": " + r.Value);
            return 0;
        }

        static int Rules(Settings settings, string preset, string path)
        {
            if (preset != null)
            {
                Preset chosen;
                if (char.IsDigit(preset[0]) || !Enum.TryParse(preset, true, out chosen) || !Enum.IsDefined(typeof(Preset), chosen) || chosen == Preset.Custom) return Fail("The presets are relaxed, balanced and strict.");
                settings.Use(chosen);
                settings.Save(path);
            }
            Console.WriteLine(CliText.Rules(settings));
            return 0;
        }

        static int Fail(string message) { Console.Error.WriteLine(message); return 2; }
    }
}
