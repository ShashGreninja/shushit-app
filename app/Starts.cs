using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Shushit
{
    /// <summary>An app that Windows starts when someone signs in. The ID is the same one the permission pages use.</summary>
    public sealed class StartingApp { public string Id, Name; }

    /// <summary>Reads what starts with Windows. It only reads: Windows has its own page for changing it.</summary>
    public static class Starts
    {
        const string Version = @"Software\Microsoft\Windows\CurrentVersion";
        const string StoreApps = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData";

        /// <summary>The program in a start-up command, or nothing when it can't be told.</summary>
        public static string ProgramIn(string command)
        {
            if (string.IsNullOrWhiteSpace(command)) return null;
            command = Environment.ExpandEnvironmentVariables(command.Trim());
            Match m = command[0] == '"' ? Regex.Match(command, "^\"([^\"]+)\"(.*)$") : Regex.Match(command, @"^(.+?\.exe)(?=\s|$)(.*)$", RegexOptions.IgnoreCase);
            if (!m.Success) return null;
            string program = m.Groups[1].Value;
            // Some apps are started by their own updater, which is told which program to open
            Match real = Regex.Match(m.Groups[2].Value, "--processStart(?:AndWait)?[ =]+\"?([^\" ]+\\.exe)", RegexOptions.IgnoreCase);
            if (real.Success && Path.GetFileName(program).Equals("Update.exe", StringComparison.OrdinalIgnoreCase))
                program = Path.Combine(Path.GetDirectoryName(program) ?? "", Path.GetFileName(real.Groups[1].Value));
            return program.IndexOfAny(Path.GetInvalidPathChars()) < 0 && Path.IsPathRooted(program) ? program : null;
        }

        /// <summary>Windows keeps a small record of what was switched off by hand. An odd first number means off.</summary>
        public static bool IsOff(byte[] record) { return record != null && record.Length > 0 && (record[0] & 1) == 1; }

        /// <summary>2 is on, and 4 is on because an organisation said so.</summary>
        public static bool IsStoreAppOn(object state) { return state is int && ((int)state == 2 || (int)state == 4); }

        public static List<StartingApp> Read(Func<string, string> nameOf)
        {
            var ids = new List<string>();
            foreach (RegistryKey hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                ids.AddRange(Programs(hive, Version + @"\Run", "Run"));
                ids.AddRange(Programs(hive, @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", "Run32"));
            }
            ids.AddRange(StoreAppIds());
            return ids.Distinct(StringComparer.OrdinalIgnoreCase).Select(id => new StartingApp { Id = id, Name = nameOf(id) }).Where(a => !string.IsNullOrEmpty(a.Name)).OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        static IEnumerable<string> Programs(RegistryKey hive, string path, string kind)
        {
            using (RegistryKey run = hive.OpenSubKey(path))
            using (RegistryKey approved = hive.OpenSubKey(Version + @"\Explorer\StartupApproved\" + kind))
            {
                if (run == null) return new string[0];
                return run.GetValueNames().Where(n => approved == null || !IsOff(approved.GetValue(n) as byte[])).Select(n => ProgramIn(run.GetValue(n) as string)).Where(p => p != null).ToList();
            }
        }

        static IEnumerable<string> StoreAppIds()
        {
            var on = new List<string>();
            using (RegistryKey all = Registry.CurrentUser.OpenSubKey(StoreApps))
            {
                if (all == null) return on;
                foreach (string family in all.GetSubKeyNames())
                    using (RegistryKey app = all.OpenSubKey(family))
                        foreach (string task in app.GetSubKeyNames())
                            using (RegistryKey one = app.OpenSubKey(task))
                                if (one != null && IsStoreAppOn(one.GetValue("State"))) on.Add(family);
            }
            return on;
        }
    }
}
