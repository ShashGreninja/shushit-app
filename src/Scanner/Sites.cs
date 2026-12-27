using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace Shushit
{
    /// <summary>One website using something, as the browser extension saw it.</summary>
    public sealed class SiteUse
    {
        public string Site;
        public Permission Permission;
        public DateTime Started;
        /// <summary>Nothing while it's still going on.</summary>
        public DateTime? Ended;
    }

    /// <summary>What one copy of the extension has told the app.</summary>
    public sealed class SiteNotes
    {
        public const int Days = 30, Most = 2000;
        static readonly string[] Browsers = { "chrome", "edge", "brave", "opera" };
        static readonly Regex Host = new Regex(@"^[a-z0-9][a-z0-9.\-]{0,252}$|^\[[0-9a-f:.]{2,45}\]$");
        static readonly Regex Copy = new Regex("^[0-9a-f]{8}$");
        static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public string Browser, Id;
        /// <summary>When the extension last got in touch.</summary>
        public DateTime Heard;
        public string BrowserName { get { return char.ToUpperInvariant(Browser[0]) + Browser.Substring(1); } }
        public readonly List<SiteUse> Uses = new List<SiteUse>();
        /// <summary>When a cookie banner was refused, and when a site was cleared after leaving it. Never the same thing.</summary>
        public readonly List<DateTime> Refused = new List<DateTime>(), Cleared = new List<DateTime>();

        public string FileName { get { return "sites-" + Browser + "-" + Id + ".txt"; } }

        /// <summary>Reads what the extension sent. Nothing when it makes no sense, and any single odd line is left out.</summary>
        public static SiteNotes FromMessage(string json, DateTime now)
        {
            Dictionary<string, object> message;
            try { message = new JavaScriptSerializer { MaxJsonLength = Link.Longest }.DeserializeObject(json) as Dictionary<string, object>; }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
            if (message == null) return null;
            var notes = new SiteNotes { Browser = Word(message, "browser"), Id = Word(message, "copy") };
            if (!Browsers.Contains(notes.Browser) || notes.Id == null || !Copy.IsMatch(notes.Id)) return null;
            foreach (var use in List(message, "uses").OfType<Dictionary<string, object>>())
            {
                string site = Word(use, "site");
                Permission p;
                DateTime? start = Time(use, "started", now), end = Time(use, "ended", now);
                if (site == null || !Host.IsMatch(site) || start == null || !What(Word(use, "what"), out p)) continue;
                notes.Uses.Add(new SiteUse { Site = site, Permission = p, Started = start.Value, Ended = end < start ? start : end });
            }
            notes.Refused.AddRange(List(message, "refusals").Select(r => Time(r, now)).Where(t => t != null).Select(t => t.Value));
            notes.Cleared.AddRange(List(message, "cleared").Select(r => Time(r, now)).Where(t => t != null).Select(t => t.Value));
            return notes;
        }

        static IEnumerable<object> List(Dictionary<string, object> from, string name)
        {
            object value;
            object[] list = from.TryGetValue(name, out value) ? value as object[] : null;
            return (list ?? new object[0]).Reverse().Take(Most).Reverse();
        }

        static string Word(Dictionary<string, object> from, string name)
        {
            object value;
            return from.TryGetValue(name, out value) ? value as string : null;
        }

        static DateTime? Time(Dictionary<string, object> from, string name, DateTime now)
        {
            object value;
            return from.TryGetValue(name, out value) ? Time(value, now) : null;
        }

        /// <summary>The browser counts milliseconds from 1970. Anything outside the last 30 days is dropped.</summary>
        static DateTime? Time(object value, DateTime now)
        {
            if (!(value is long || value is int || value is decimal || value is double)) return null;
            double ms = Convert.ToDouble(value, CultureInfo.InvariantCulture);
            if (!(ms > 0 && ms < 1e14)) return null;
            DateTime time = Epoch.AddMilliseconds(ms).ToLocalTime();
            return time < now.AddDays(-Days) || time > now.AddMinutes(5) ? (DateTime?)null : time;
        }

        static bool What(string word, out Permission p)
        {
            p = Permission.Microphone;
            return word != null && word.All(char.IsLetter) && Enum.TryParse(word, true, out p) && Enum.IsDefined(typeof(Permission), p);
        }

        public void Save(string folder)
        {
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, FileName), fresh = file + "." + Guid.NewGuid().ToString("N");
            File.WriteAllLines(fresh, Uses.Select(u => u.Started.ToString("s") + "|" + (u.Ended == null ? "" : u.Ended.Value.ToString("s")) + "|" + u.Permission + "|" + u.Site).Concat(Refused.Select(r => r.ToString("s") + "|refused")).Concat(Cleared.Select(r => r.ToString("s") + "|cleared")));
            try { if (File.Exists(file)) File.Replace(fresh, file, null); else File.Move(fresh, file); }
            finally { if (File.Exists(fresh)) File.Delete(fresh); }
        }

        /// <summary>Everything the extension has passed on, from every browser it's in.</summary>
        public static List<SiteNotes> ReadAll(string folder, DateTime now)
        {
            var all = new List<SiteNotes>();
            foreach (string file in Files(folder))
            {
                string[] part = Path.GetFileNameWithoutExtension(file).Split('-');
                if (part.Length != 3 || !Browsers.Contains(part[1])) continue;
                var notes = new SiteNotes { Browser = part[1], Id = part[2], Heard = File.GetLastWriteTime(file) };
                try { foreach (string line in File.ReadAllLines(file)) notes.Take(line, now); }
                catch (IOException e) { Problems.Note("Reading website names", e); continue; }
                catch (UnauthorizedAccessException e) { Problems.Note("Reading website names", e); continue; }
                all.Add(notes);
            }
            return all;
        }

        void Take(string line, DateTime now)
        {
            string[] part = line.Split('|');
            DateTime start, end;
            Permission p;
            if (!DateTime.TryParseExact(part[0], "s", CultureInfo.InvariantCulture, DateTimeStyles.None, out start) || start < now.AddDays(-Days)) return;
            if (part.Length == 2 && part[1] == "refused") { Refused.Add(start); return; }
            if (part.Length == 2 && part[1] == "cleared") { Cleared.Add(start); return; }
            if (part.Length != 4 || !What(part[2], out p) || !Host.IsMatch(part[3])) return;
            bool over = DateTime.TryParseExact(part[1], "s", CultureInfo.InvariantCulture, DateTimeStyles.None, out end);
            Uses.Add(new SiteUse { Site = part[3], Permission = p, Started = start, Ended = over ? end : (DateTime?)null });
        }

        static string[] Files(string folder) { return Directory.Exists(folder) ? Directory.GetFiles(folder, "sites-*.txt") : new string[0]; }

        public static DateTime LastChange(string folder) { return Files(folder).Select(File.GetLastWriteTimeUtc).DefaultIfEmpty().Max(); }

        public static void Forget(string folder)
        {
            foreach (string file in Files(folder))
            {
                try { File.Delete(file); }
                catch (IOException e) { Problems.Note("Forgetting website names", e); }
                catch (UnauthorizedAccessException e) { Problems.Note("Forgetting website names", e); }
            }
        }

        /// <summary>Which browser a program is, or nothing.</summary>
        public static string BrowserOf(string program)
        {
            switch (Path.GetFileName(program).ToLowerInvariant())
            {
                case "chrome.exe": return "chrome";
                case "msedge.exe": return "edge";
                case "brave.exe": return "brave";
                case "opera.exe": return "opera";
                default: return null;
            }
        }
    }

    /// <summary>One website, with everything it used in any browser.</summary>
    public sealed class SiteRow
    {
        public string Name;
        public List<string> Browsers;
        /// <summary>Newest first.</summary>
        public List<SiteUse> Uses;
        public Dictionary<Permission, SiteUse> Latest;

        public bool IsNow { get { return Uses.Any(u => u.Ended == null); } }
        public DateTime Newest { get { return Uses[0].Started; } }
        public bool UsedSince(Permission? only, DateTime cutoff) { return Uses.Any(u => (only == null || u.Permission == only) && (u.Ended == null || u.Started >= cutoff)); }

        /// <summary>Newest first. A browser that was cut off can't say that a site stopped, so nothing is still going on in one that isn't running.</summary>
        public static List<SiteRow> Build(IEnumerable<SiteNotes> all, Func<string, bool> isRunning)
        {
            Dictionary<string, bool> running = all.Select(n => n.Browser).Distinct().ToDictionary(b => b, isRunning);
            return all.SelectMany(n => n.Uses.Select(u => new { n.BrowserName, Use = u.Ended == null && !running[n.Browser] ? new SiteUse { Site = u.Site, Permission = u.Permission, Started = u.Started, Ended = u.Started } : u }))
                .GroupBy(u => u.Use.Site.StartsWith("www.", StringComparison.Ordinal) ? u.Use.Site.Substring(4) : u.Use.Site)
                .Select(g =>
                {
                    List<SiteUse> uses = g.Select(u => u.Use).OrderByDescending(u => u.Started).ToList();
                    return new SiteRow { Name = g.Key, Browsers = g.Select(u => u.BrowserName).Distinct().OrderBy(b => b).ToList(), Uses = uses,
                        Latest = uses.GroupBy(u => u.Permission).ToDictionary(p => p.Key, p => p.FirstOrDefault(u => u.Ended == null) ?? p.First()) };
                })
                .OrderByDescending(r => r.IsNow).ThenByDescending(r => r.Newest).ThenBy(r => r.Name, StringComparer.Ordinal).ToList();
        }
    }

    /// <summary>
    /// The way in for the browser extension. The browser starts the app with the extension's address, passes one message
    /// and waits for the answer. Nothing goes over the network, and no other extension or website can use it.
    /// </summary>
    public static class Link
    {
        public const string Name = "com.shushit.app";
        public const int Longest = 1 << 20;
        /// <summary>The public half of the key in the extension's manifest, which gives it the same address on every PC. Stores give it another one, to be added here.</summary>
        public const string ExtensionId = "iinjlehnafnfeaahkeddglcjnjpgiami";
        // Brave and Opera look in Chrome's place
        static readonly string[] Places = { @"Software\Google\Chrome\NativeMessagingHosts\", @"Software\Microsoft\Edge\NativeMessagingHosts\" };

        public static string Origin { get { return "chrome-extension://" + ExtensionId + "/"; } }

        /// <summary>True when a browser started the app, rather than a person.</summary>
        public static bool IsCall(string[] args) { return args.Any(a => a.StartsWith("chrome-extension://", StringComparison.Ordinal)); }

        public static int Serve(string[] args, Stream input, Stream output, string folder)
        {
            const string where = "Message from the browser";
            Problems.KeepIn(folder);
            if (!args.Contains(Origin)) { Problems.Note(where, "It came from an extension the app doesn't know: " + args.FirstOrDefault(a => a.StartsWith("chrome-extension://", StringComparison.Ordinal))); return 1; }
            string json = Read(input), why = null;
            SiteNotes notes = json == null ? null : SiteNotes.FromMessage(json, DateTime.Now);
            if (notes == null)
            {
                // Never the message itself, because it holds the names of websites
                why = "message";
                Problems.Note(where, json == null ? "It was cut off or too long." : "It made no sense. Length: " + json.Length + ".");
            }
            else
            {
                try { notes.Save(folder); }
                catch (IOException e) { why = "save"; Problems.Note(where, e); }
                catch (UnauthorizedAccessException e) { why = "save"; Problems.Note(where, e); }
            }
            Write(output, why == null ? "{\"ok\":true}" : "{\"ok\":false,\"why\":\"" + why + "\"}");
            return why == null ? 0 : 1;
        }

        // Browsers put the length in front, in four bytes
        public static string Read(Stream input)
        {
            byte[] length = Exactly(input, 4);
            if (length == null) return null;
            int n = BitConverter.ToInt32(length, 0);
            if (n <= 0 || n > Longest) return null;
            byte[] text = Exactly(input, n);
            return text == null ? null : Encoding.UTF8.GetString(text);
        }

        public static void Write(Stream output, string json)
        {
            byte[] text = Encoding.UTF8.GetBytes(json);
            output.Write(BitConverter.GetBytes(text.Length), 0, 4);
            output.Write(text, 0, text.Length);
            output.Flush();
        }

        static byte[] Exactly(Stream input, int n)
        {
            var bytes = new byte[n];
            for (int at = 0, got; at < n; at += got) if ((got = input.Read(bytes, at, n - at)) == 0) return null;
            return bytes;
        }

        static string FileIn(string folder) { return Path.Combine(folder, "browser.json"); }

        /// <summary>What browsers read to find the app, and who may use it.</summary>
        public static string Manifest(string program)
        {
            return new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "name", Name }, { "description", "Shushit" }, { "path", program }, { "type", "stdio" }, { "allowed_origins", new[] { Origin } } });
        }

        public static bool IsOn(string folder)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(Places[0] + Name))
                return key != null && string.Equals(key.GetValue(null) as string, FileIn(folder), StringComparison.OrdinalIgnoreCase) && File.Exists(FileIn(folder));
        }

        /// <summary>Lets the extension in. Also run when the app starts, in case it has been moved.</summary>
        public static void TurnOn(string folder, string program)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(FileIn(folder), Manifest(program), new UTF8Encoding(false));
            foreach (string place in Places) using (RegistryKey key = Registry.CurrentUser.CreateSubKey(place + Name)) key.SetValue(null, FileIn(folder));
        }

        /// <summary>Why browsers may not find the app, although it was just let in. Nothing when all is well.</summary>
        public static string Trouble(string folder, string program)
        {
            if (!File.Exists(FileIn(folder)) || File.ReadAllText(FileIn(folder)) != Manifest(program)) return "The connection file isn't there, so browsers can't find Shushit.";
            foreach (string place in Places)
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(place + Name))
                    if (key == null || !string.Equals(key.GetValue(null) as string, FileIn(folder), StringComparison.OrdinalIgnoreCase)) return "Windows didn't keep the entry " + (place.Contains("Edge") ? "Edge" : "Chrome") + " needs to find Shushit.";
            return null;
        }

        /// <summary>Shuts it out again, and forgets what it said.</summary>
        public static void TurnOff(string folder)
        {
            foreach (string place in Places) Registry.CurrentUser.DeleteSubKey(place + Name, false);
            File.Delete(FileIn(folder));
            SiteNotes.Forget(folder);
        }

        /// <summary>The address browsers work out from the key in the extension's manifest.</summary>
        public static string IdOf(string key)
        {
            using (SHA256 hash = SHA256.Create())
                return string.Concat(hash.ComputeHash(Convert.FromBase64String(key)).Take(16).SelectMany(b => new[] { (char)('a' + (b >> 4)), (char)('a' + (b & 15)) }));
        }
    }
}
