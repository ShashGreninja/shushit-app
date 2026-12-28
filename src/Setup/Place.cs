using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

namespace Shushit
{
    /// <summary>Something that stops the installer, in words for the person in front of it.</summary>
    public sealed class SetupException : Exception
    {
        public SetupException(string message) : base(message) { }
    }

    /// <summary>What someone ticked in the installer.</summary>
    public sealed class Choices
    {
        public bool RightClick, Desktop, Watch;
    }

    /// <summary>
    /// Everything the installer puts on a PC, and how each of it is taken away again. All of it belongs to one user, so Windows
    /// never asks for an administrator. "--test (folder)" keeps every part away from a real installation.
    /// </summary>
    public sealed class Place
    {
        /// <summary>How far it is while nothing on the PC has changed yet, so that stopping is still fine.</summary>
        public const double Waiting = 0.2;
        const string App = "Shushit.exe", Remover = "Uninstall.exe";
        /// <summary>What goes in the folder. The licences have to come with every copy.</summary>
        public static readonly string[] Files = { App, "LICENSE.txt", "Outfit-OFL.txt", Remover };
        /// <summary>The browser extension, in a folder of its own. The build writes down what is in it.</summary>
        static readonly string[] Extension = ReadList("extension.txt");
        /// <summary>The only files the app keeps next to its settings. Anything else in that folder isn't ours to delete.</summary>
        static readonly string[] Data = { "settings.txt", "changes.txt", "changes.txt.new", "history.txt", "problems.txt", "shush.txt", "shush.txt.new", "browser.json", "ask.txt", "sites-*.txt" };

        readonly string test, menu, desktop, data, entry;
        readonly string[] verbs;
        public readonly string Folder;

        public Place(string testFolder)
        {
            test = testFolder == null ? null : Path.GetFullPath(testFolder);
            string mark = test == null ? "" : " test";
            Folder = test == null ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Shushit") : Path.Combine(test, "app");
            menu = Path.Combine(test ?? Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Shushit.lnk");
            desktop = Path.Combine(test == null ? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) : Path.Combine(test, "desktop"), "Shushit.lnk");
            data = test == null ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Shushit") : Path.Combine(test, "data");
            entry = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Shushit" + mark;
            verbs = new[] { @"Software\Classes\SystemFileAssociations\.exe\shell\Shushit" + mark, @"Software\Classes\lnkfile\shell\Shushit" + mark };
        }

        static string[] ReadList(string name)
        {
            using (var list = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(name)))
                return list.ReadToEnd().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        }

        string ExtensionFolder { get { return Path.Combine(Folder, "extension"); } }

        public string Program { get { return Path.Combine(Folder, App); } }

        /// <summary>What the app is started with, so that a test never uses someone's own settings.</summary>
        string Separate { get { return test == null ? "" : "--settings \"" + Path.Combine(data, "settings.txt") + "\" "; } }

        public static Version Ours { get { return Assembly.GetExecutingAssembly().GetName().Version; } }

        /// <summary>The version that is installed, or nothing.</summary>
        public Version Installed
        {
            get
            {
                if (!File.Exists(Program)) return null;
                Version v;
                return Version.TryParse(FileVersionInfo.GetVersionInfo(Program).FileVersion, out v) ? v : new Version(0, 0);
            }
        }

        public bool HasRightClick { get { using (RegistryKey key = Registry.CurrentUser.OpenSubKey(verbs[0])) return key != null; } }

        /// <summary>Ours, and not one with the same name that opens something else, such as the Store version.</summary>
        public bool HasDesktop { get { return File.Exists(desktop) && string.Equals(Shortcut.Target(desktop), Program, StringComparison.OrdinalIgnoreCase); } }

        // ---------------------------------------------------------------- Installing

        /// <summary>Nothing on the PC changes before the running copy has closed. "say" gets what is happening and how far it is.</summary>
        public void Install(Func<string, byte[]> packed, Choices choices, Action<string, double> say)
        {
            // An installer started by a 32-bit program would be told an older version by the usual question
            int build;
            int.TryParse(Convert.ToString(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber", "0")), out build);
            if (build < 22000) throw new SetupException("Shushit needs Windows 11.");

            bool wasOpen = IsOpen();
            say("Closing Shushit if it's open", 0.15);
            // The new version asks, because the one that is running may not be the installed one
            string aside = Path.Combine(Path.GetTempPath(), "Shushit setup " + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(aside);
            try
            {
                string asker = Path.Combine(aside, App);
                File.WriteAllBytes(asker, packed(App));
                if (Leave(asker, null, say) != 0) throw new SetupException("Shush mode is still on. Turn it off in Shushit, then try again.");
            }
            finally { Forget(aside); }

            say("Copying files", 0.6);
            Directory.CreateDirectory(Folder);
            int size = 0;
            foreach (string name in Files)
            {
                byte[] bytes = packed(name);
                Put(name, bytes);
                size += bytes.Length;
            }

            Directory.CreateDirectory(ExtensionFolder);
            foreach (string name in Extension)
            {
                byte[] bytes = packed("extension/" + name);
                File.WriteAllBytes(Path.Combine(ExtensionFolder, name), bytes);
                size += bytes.Length;
            }
            foreach (string file in Directory.GetFiles(ExtensionFolder).Where(f => !Extension.Contains(Path.GetFileName(f)))) TryDelete(file);

            say("Adding it to the Start menu", 0.9);
            const string about = "See and stop what your apps use";
            Shortcut.Make(menu, Program, about);
            if (choices.Desktop) { if (!File.Exists(desktop)) Shortcut.Make(desktop, Program, about); }
            else if (HasDesktop) File.Delete(desktop);
            SetRightClick(choices.RightClick);
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(entry))
            {
                string remove = "\"" + Path.Combine(Folder, Remover) + "\"" + (test == null ? "" : " --test \"" + test + "\"");
                key.SetValue("DisplayName", test == null ? "Shushit" : "Shushit (test)");
                key.SetValue("DisplayVersion", Ours.ToString(3));
                key.SetValue("Publisher", "Shushit");
                key.SetValue("DisplayIcon", Program);
                key.SetValue("InstallLocation", Folder);
                key.SetValue("UninstallString", remove);
                key.SetValue("QuietUninstallString", remove + " --silent");
                key.SetValue("EstimatedSize", size / 1024, RegistryValueKind.DWord);
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
            if (choices.Watch) Start("--begin-watching");
            // Back to its place by the clock. It closes by itself if it wasn't watching.
            else if (wasOpen) Start("--watch");
            say("Done", 1);
        }

        public void Start(string arguments = "") { Process.Start(new ProcessStartInfo(Program, (Separate + arguments).Trim()) { UseShellExecute = false, WorkingDirectory = Folder }); }

        bool IsOpen()
        {
            foreach (Process p in Process.GetProcessesByName("Shushit"))
                using (p)
                {
                    try { if (string.Equals(p.MainModule.FileName, Program, StringComparison.OrdinalIgnoreCase)) return true; }
                    catch (System.ComponentModel.Win32Exception) { }
                    catch (InvalidOperationException) { }
                }
            return false;
        }

        /// <summary>Has the app close itself, and undo what "how" says. 0 when nothing is left switched off.</summary>
        int Leave(string program, string how, Action<string, double> say)
        {
            using (Process p = Process.Start(new ProcessStartInfo(program, Separate + "--leave" + (how == null ? "" : " " + how)) { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() }))
            {
                // Ending Shush mode or turning access back on takes a while. An older copy doesn't know the question at all.
                if (!p.WaitForExit(6000)) say(how == "back" ? "Turning access back on. If Shushit asks something, answer it there" : "Waiting for Shushit to close. If it stays open, close it yourself", Waiting);
                p.WaitForExit();
                return p.ExitCode;
            }
        }

        /// <summary>Windows lets a program that is running be renamed but not replaced, and a browser may be running this one.</summary>
        void Put(string name, byte[] bytes)
        {
            string file = Path.Combine(Folder, name), fresh = file + ".new", old = file + "." + Guid.NewGuid().ToString("N") + ".old";
            Sweep();
            File.WriteAllBytes(fresh, bytes);
            bool had = File.Exists(file);
            if (had) File.Move(file, old);
            try { File.Move(fresh, file); }
            catch (Exception) { if (had) File.Move(old, file); throw; }
            Sweep();
        }

        /// <summary>Old versions that were still in use when they were replaced.</summary>
        void Sweep()
        {
            foreach (string file in Files.SelectMany(name => Directory.GetFiles(Folder, name + ".*.old").Concat(Directory.GetFiles(Folder, name + ".new")))) TryDelete(file);
        }

        void SetRightClick(bool on)
        {
            foreach (string verb in verbs)
            {
                Registry.CurrentUser.DeleteSubKeyTree(verb, false);
                if (!on) continue;
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(verb))
                {
                    key.SetValue(null, "Open in Shush mode");
                    key.SetValue("Icon", Program);
                }
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(verb + @"\command")) key.SetValue(null, "\"" + Program + "\" " + Separate + "--shush \"%1\"");
            }
            SHChangeNotify(0x08000000 /* what files open with */, 0, IntPtr.Zero, IntPtr.Zero);
        }

        [DllImport("shell32.dll")] static extern void SHChangeNotify(int what, uint flags, IntPtr one, IntPtr two);

        // ---------------------------------------------------------------- Uninstalling

        /// <summary>False when some access is still off and "back" asked for it. Then nothing has been removed yet.</summary>
        public bool Uninstall(bool back, bool forget, Action<string, double> say)
        {
            say(back ? "Turning access back on" : "Closing Shushit", Waiting);
            if (File.Exists(Program) && Leave(Program, back ? "back" : "keep", say) != 0)
            {
                if (back) return false;
                throw new SetupException("Shush mode is still on. Turn it off in Shushit, then try again.");
            }
            say("Removing Shushit", 0.8);
            SetRightClick(false);
            if (HasDesktop) File.Delete(desktop);
            foreach (string name in Files.Where(name => name != Remover)) Remove(Path.Combine(Folder, name));
            Sweep();
            RemoveExtension();
            File.Delete(menu);
            if (forget && Directory.Exists(data))
            {
                foreach (string file in Data.SelectMany(name => Directory.GetFiles(data, name))) TryDelete(file);
                TryRemove(data);
            }
            Registry.CurrentUser.DeleteSubKeyTree(entry, false);
            say("Done", 1);
            return true;
        }

        /// <summary>The uninstaller can't delete itself while it runs, so Windows does it a moment later. Only an empty folder goes.</summary>
        public void RemoveSelf()
        {
            string self = Assembly.GetExecutingAssembly().Location;
            if (!string.Equals(self, Path.Combine(Folder, Remover), StringComparison.OrdinalIgnoreCase)) return;
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/d /c \"ping -n 3 127.0.0.1 >nul & del \"" + self + "\" & rd \"" + Folder + "\"\"")
                { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.SystemDirectory });
        }

        /// <summary>Browsers add a folder of their own to it, so all of it goes. What a browser still holds stays, which does no harm.</summary>
        void RemoveExtension()
        {
            for (int attempt = 0; attempt < 10 && Directory.Exists(ExtensionFolder); attempt++)
            {
                try { Directory.Delete(ExtensionFolder, true); return; }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                Thread.Sleep(200);
            }
        }

        // ---------------------------------------------------------------- Files

        /// <summary>A program that has just closed can hold its file a moment longer.</summary>
        static void Remove(string file)
        {
            for (int attempt = 0; ; attempt++)
            {
                try { File.Delete(file); return; }
                catch (IOException) { if (attempt == 20) throw; }
                catch (UnauthorizedAccessException) { if (attempt == 20) throw; }
                Thread.Sleep(250);
            }
        }

        static bool TryDelete(string file)
        {
            try { File.Delete(file); return true; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        static void TryRemove(string folder)
        {
            try { Directory.Delete(folder); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        static void Forget(string aside)
        {
            for (int attempt = 0; attempt < 10 && !TryDelete(Path.Combine(aside, App)); attempt++) Thread.Sleep(200);
            TryRemove(aside);
        }
    }
}
