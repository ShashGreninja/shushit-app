using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;

namespace Shushit
{
    public sealed class Problem
    {
        public DateTime When;
        public string Version, Where, What;
    }

    /// <summary>
    /// What went wrong, and why, in a text file next to the settings. It stays on this PC.
    /// People may pass it on to get help, so callers never put the name of an app or website in it.
    /// </summary>
    public static class Problems
    {
        public const int Days = 30, Most = 200;
        const int Longest = 1500;
        const string Between = " | ";

        /// <summary>Nothing is written until this is set.</summary>
        public static string Path { get; private set; }

        public static void KeepIn(string folder) { Path = folder == null ? null : System.IO.Path.Combine(folder, "problems.txt"); }

        /// <summary>For things that should never happen: also says where in the code it was.</summary>
        public static void Crash(string where, Exception e) { Note(where, e == null ? "Unknown" : e.ToString()); }
        public static void Note(string where, Exception e) { Note(where, e.GetType().Name + ": " + e.Message); }

        /// <summary>Never fails itself. A browser may have started a second copy of the app, so only one at a time gets the file.</summary>
        public static void Note(string where, string what)
        {
            string path = Path;
            if (path == null) return;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                    using (var file = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                    {
                        string old = new StreamReader(file, Encoding.UTF8).ReadToEnd();
                        byte[] text = new UTF8Encoding(false).GetBytes(Add(old, where, what, DateTime.Now));
                        file.SetLength(0);
                        file.Write(text, 0, text.Length);
                    }
                    return;
                }
                catch (IOException) { Thread.Sleep(40); }
                catch (UnauthorizedAccessException) { return; }
            }
        }

        /// <summary>The file with one more line. The same thing again within an hour is left out, and so is anything old.</summary>
        public static string Add(string old, string where, string what, DateTime now)
        {
            List<Problem> all = Parse(old, now);
            what = Clean(what);
            Problem last = all.LastOrDefault();
            if (last == null || last.Where != where || last.What != what || now - last.When > TimeSpan.FromHours(1))
                all.Add(new Problem { When = now, Version = Assembly.GetExecutingAssembly().GetName().Version.ToString(), Where = where, What = what });
            return string.Concat(all.Skip(all.Count - Most).Select(p => p.When.ToString("s") + Between + p.Version + Between + p.Where + Between + p.What + "\r\n"));
        }

        public static List<Problem> Read()
        {
            try { return Path != null && File.Exists(Path) ? Parse(File.ReadAllText(Path), DateTime.Now) : new List<Problem>(); }
            catch (IOException) { return new List<Problem>(); }
            catch (UnauthorizedAccessException) { return new List<Problem>(); }
        }

        static List<Problem> Parse(string text, DateTime now)
        {
            var all = new List<Problem>();
            foreach (string line in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] part = line.Split(new[] { Between }, 4, StringSplitOptions.None);
                DateTime when;
                if (part.Length != 4 || !DateTime.TryParseExact(part[0], "s", CultureInfo.InvariantCulture, DateTimeStyles.None, out when) || when < now.AddDays(-Days)) continue;
                all.Add(new Problem { When = when, Version = part[1], Where = part[2], What = part[3] });
            }
            return all;
        }

        /// <summary>One line, without the name of the person's own folder.</summary>
        static string Clean(string what)
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            for (int at; home.Length > 3 && (at = what.IndexOf(home, StringComparison.OrdinalIgnoreCase)) >= 0;) what = what.Substring(0, at) + "%USERPROFILE%" + what.Substring(at + home.Length);
            what = string.Join(" / ", what.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()));
            return what.Length > Longest ? what.Substring(0, Longest) : what;
        }
    }
}
