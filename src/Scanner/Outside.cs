using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace Shushit
{
    /// <summary>
    /// How a second start of the app passes on what it was started for. Only one copy runs at a time, so the second one
    /// leaves a note next to the settings, wakes the first and goes away.
    /// </summary>
    public static class Note
    {
        public const string Shush = "shush", Leave = "leave", Uninstall = "uninstall";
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

    /// <summary>Reads and makes the shortcuts on the desktop and in the Start menu.</summary>
    public static class Shortcut
    {
        [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink { }

        // Every method up to the last one used has to be here, in this order
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int length, IntPtr found, uint flags);
            void GetIDList(out IntPtr list);
            void SetIDList(IntPtr list);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int length);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder folder, int length);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string folder);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder arguments, int length);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arguments);
            void GetHotkey(out short key);
            void SetHotkey(short key);
            void GetShowCmd(out int show);
            void SetShowCmd(int show);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int length, out int index);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string file, int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
            void Resolve(IntPtr window, uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
        }

        /// <summary>The program it opens, or nothing when it opens something else, such as a Store app or a web address.</summary>
        public static string Target(string shortcut)
        {
            var link = (IShellLinkW)new ShellLink();
            try
            {
                ((IPersistFile)link).Load(shortcut, 0);
                var file = new StringBuilder(1024);
                link.GetPath(file, file.Capacity, IntPtr.Zero, 0);
                return file.Length == 0 ? null : Environment.ExpandEnvironmentVariables(file.ToString());
            }
            catch (COMException) { return null; }
            catch (IOException) { return null; }
            finally { Marshal.ReleaseComObject(link); }
        }

        public static void Make(string shortcut, string program, string description)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(shortcut));
            var link = (IShellLinkW)new ShellLink();
            try
            {
                link.SetPath(program);
                link.SetWorkingDirectory(Path.GetDirectoryName(program));
                link.SetDescription(description);
                ((IPersistFile)link).Save(shortcut, true);
            }
            finally { Marshal.ReleaseComObject(link); }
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
