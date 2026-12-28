using System;
using System.IO;
using System.Linq;
using System.Text;

namespace Shushit
{
    /// <summary>
    /// How a second start of the app passes on what it was started for. Only one copy runs at a time, so the second one
    /// leaves a note next to the settings, wakes the first and goes away.
    /// </summary>
    public static class Note
    {
        public const string Shush = "shush", Leave = "leave", Websites = "websites";
        static readonly TimeSpan Fresh = TimeSpan.FromMinutes(1);

        static string FileIn(string folder) { return Path.Combine(folder, "ask.txt"); }

        public static void Write(string folder, string what, string about = null)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllLines(FileIn(folder), new[] { what, about ?? "" }, new UTF8Encoding(false));
        }

        /// <summary>What was asked and about which file, or nothing. A note is only good once, and not for long.</summary>
        public static string[] Take(string folder, DateTime now)
        {
            string file = FileIn(folder);
            try
            {
                if (!File.Exists(file)) return null;
                bool old = now - File.GetLastWriteTime(file) > Fresh;
                string[] lines = File.ReadAllLines(file);
                File.Delete(file);
                return old || lines.Length == 0 ? null : new[] { lines[0], lines.Length > 1 && lines[1].Length > 0 ? lines[1] : null };
            }
            catch (IOException e) { Problems.Note("Reading a note from another start", e); return null; }
            catch (UnauthorizedAccessException e) { Problems.Note("Reading a note from another start", e); return null; }
        }
    }

    /// <summary>What the installer and uninstaller ask for with "--leave", so that nothing Shushit did outlives it by accident.</summary>
    public static class Leaving
    {
        /// <summary>Without either, it only closes, for an update. "keep" also stops what it started, "back" turns access back on as well.</summary>
        public const string Keep = "keep", Back = "back";

        /// <summary>Whether something would be left switched off.</summary>
        public static bool IsUnfinished(string settingsPath, string how)
        {
            return Shush.IsOnAt(Shush.PathFor(settingsPath)) || how == Back && new ChangeLog(ChangeLog.PathFor(settingsPath)).Changes.Any(c => c.State != ChangeState.Undone);
        }

        /// <summary>Takes away what starts Shushit: with Windows, and from the browser. "usual" is false for a separate set of settings, which may not touch the real one's.</summary>
        public static void Detach(string settingsPath, bool usual, string program)
        {
            var startup = new Startup();
            if (usual || startup.Current == Startup.Command(program)) startup.TurnOff();
            string folder = Path.GetDirectoryName(Path.GetFullPath(settingsPath));
            if (Link.IsOn(folder)) Link.TurnOff(folder);
        }
    }

    /// <summary>The app behind a file someone picked outside Shushit.</summary>
    public static class PickedApp
    {
        /// <summary>The program, or nothing if this file doesn't lead to one.</summary>
        public static string Find(string file)
        {
            if (string.IsNullOrEmpty(file) || !File.Exists(file)) return null;
            string program = file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? Shortcut.Target(file) : file;
            return program != null && program.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && PageParser.IsDesktopId(program) && File.Exists(program) ? program : null;
        }

        /// <summary>People know a shortcut by its own name. Its program may be called something like "Update".</summary>
        public static string NameOf(string file, string program)
        {
            return file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? Path.GetFileNameWithoutExtension(file) : ProgramInfo.NameOf(program);
        }
    }
}
