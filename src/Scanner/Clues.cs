using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Linq;
using System.Management;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace PrivacyScanner
{
    /// <summary>
    /// Some programs only do work for others, and Windows doesn't record who asked. This looks for hints:
    /// what the helper is running for right now, and what else was logged when it used the permission.
    /// </summary>
    public static class Clues
    {
        public const int Seconds = 3;

        // Log names that people wouldn't recognise
        static readonly Dictionary<string, string> Friendly = new Dictionary<string, string> {
            { "CloudRestoreLauncher", "Windows Backup" }, { "UserSettingsBackup", "Windows Backup" }, { "CloudStore", "Windows Backup" },
            { "WLAN-AutoConfig", "Wi-Fi" }, { "WindowsUpdateClient", "Windows Update" }, { "Time-Service", "Windows time sync" } };

        // Busy all the time, so being active says nothing
        static readonly Regex Noise = new Regex("PushNotif|Push-To|Bits-Client|Security-|Kernel|DistributedCOM|Store|AppX|Shell-Core|ShellCommon|TaskScheduler|WMI|UniversalTelemetry|Diagnos|Ntfs|StateRepository|Winlogon|ESENT|PowerShell|Service Control|SMB|DNS|Dhcp|NCSI|NetworkProfile|AppModel|TWinUI|Application-Experience|Resource|User Profile|GroupPolicy|Crypto|CAPI2|Defender|CodeIntegrity|LiveId|AAD|Biometrics|HelloForBusiness|Hyper-V|VHDMP|Partition|Storage|Volume|UserPnp|DeviceSetup|Program-Compat|Liveness|Audio|WER|Error Reporting", RegexOptions.IgnoreCase);

        // Leaves out drivers and the like, which are logged as "BTHUSB" or "Intel-SST-OED"
        static readonly Regex Readable = new Regex("^[A-Z][a-z]+[A-Za-z ]*$");

        /// <summary>Plain-language sentences, or an empty list when nothing was found.</summary>
        public static List<string> For(AppRow app)
        {
            var found = new List<string>();
            Use latest = app.Uses.Values.Where(u => u.Last != null).OrderByDescending(u => u.Last).FirstOrDefault();
            if (latest != null)
            {
                List<string> active = ActiveAround(latest.Last.Value);
                if (active.Count > 0)
                    found.Add(Wording.List(active) + (active.Count == 1 ? " was" : " were") + " active within " + Seconds + " seconds of its last use, at " + latest.Last.Value.ToString("T") + ". That's a clue, not proof.");
            }
            List<string> now = RunningFor(app.Id);
            if (now.Count > 0) found.Add("Right now it's also running for " + Wording.List(now) + ", which may have nothing to do with it.");
            return found;
        }

        public static List<string> ActiveAround(DateTime when)
        {
            string from = when.AddSeconds(-Seconds).ToUniversalTime().ToString("o"), to = when.AddSeconds(Seconds).ToUniversalTime().ToString("o");
            string query = "*[System[TimeCreated[@SystemTime>='" + from + "' and @SystemTime<='" + to + "']]]";
            var providers = new ConcurrentDictionary<string, bool>();
            var clock = Stopwatch.StartNew();
            Parallel.ForEach(EventLogSession.GlobalSession.GetLogNames().ToArray(), new ParallelOptions { MaxDegreeOfParallelism = 6 }, (log, state) =>
            {
                if (clock.Elapsed.TotalSeconds > 10) { state.Stop(); return; }
                try
                {
                    using (var reader = new EventLogReader(new EventLogQuery(log, PathType.LogName, query)))
                        for (int i = 0; i < 40; i++)
                            using (EventRecord e = reader.ReadEvent())
                            {
                                if (e == null) break;
                                providers[e.ProviderName ?? ""] = true;
                            }
                }
                catch (EventLogException) { }
                catch (UnauthorizedAccessException) { }
            });
            return Name(providers.Keys);
        }

        /// <summary>Turns log sources into names, most telling first.</summary>
        public static List<string> Name(IEnumerable<string> providers)
        {
            var known = new List<string>();
            var others = new List<string>();
            foreach (string provider in providers.OrderBy(p => p))
            {
                string shortName = provider.Replace("Microsoft-Windows-", "");
                string friendly = Friendly.Where(f => shortName.StartsWith(f.Key)).Select(f => f.Value).FirstOrDefault();
                if (friendly != null) known.Add(friendly);
                else if (shortName == provider && !Noise.IsMatch(shortName) && Readable.IsMatch(shortName)) others.Add(Spaced(shortName));
            }
            return known.Concat(others).Distinct().Take(3).ToList();
        }

        static string Spaced(string s) { return Regex.Replace(s, "(?<=[a-z])(?=[A-Z])", " "); }

        sealed class Running { public int Id, Parent; public string Name, Path, Command; }

        static List<string> RunningFor(string path)
        {
            var all = new Dictionary<int, Running>();
            try
            {
                using (var search = new ManagementObjectSearcher("SELECT ProcessId, ParentProcessId, Name, ExecutablePath, CommandLine FROM Win32_Process"))
                    foreach (ManagementObject p in search.Get())
                        using (p)
                        {
                            var r = new Running { Id = Convert.ToInt32(p["ProcessId"]), Parent = Convert.ToInt32(p["ParentProcessId"]), Name = p["Name"] as string ?? "", Path = p["ExecutablePath"] as string, Command = p["CommandLine"] as string ?? "" };
                            all[r.Id] = r;
                        }
            }
            catch (ManagementException) { return new List<string>(); }
            var names = new List<string>();
            foreach (Running r in all.Values.Where(r => string.Equals(r.Path, path, StringComparison.OrdinalIgnoreCase)))
                names.Add(r.Name.Equals("dllhost.exe", StringComparison.OrdinalIgnoreCase) ? ComponentName(r.Command) : ParentName(r, all));
            return names.Where(n => n != null).Distinct().Take(3).ToList();
        }

        static string ParentName(Running r, Dictionary<int, Running> all)
        {
            Running parent = r;
            for (int i = 0; i < 10 && parent != null && parent.Name == r.Name; i++) all.TryGetValue(parent.Parent, out parent);
            if (parent == null || parent.Path == null || parent.Name == r.Name || Regex.IsMatch(parent.Name, "^(svchost|services|explorer)\\.exe$", RegexOptions.IgnoreCase)) return null;
            return Description(parent.Path) ?? parent.Name;
        }

        // COM Surrogate is started with the ID of the component it hosts
        static string ComponentName(string command)
        {
            string id = Regex.Match(command, @"\{[0-9A-Fa-f\-]{36}\}").Value;
            if (id.Length == 0) return null;
            using (RegistryKey classes = Registry.ClassesRoot.OpenSubKey("CLSID"))
                foreach (string name in classes.GetSubKeyNames())
                    try
                    {
                        using (RegistryKey k = classes.OpenSubKey(name))
                        {
                            if (k == null || !string.Equals(k.GetValue("AppID") as string, id, StringComparison.OrdinalIgnoreCase)) continue;
                            using (RegistryKey server = k.OpenSubKey("InprocServer32"))
                            {
                                string dll = server == null ? null : Environment.ExpandEnvironmentVariables(server.GetValue("") as string ?? "").Trim('"');
                                string what = string.IsNullOrEmpty(dll) ? null : Description(dll);
                                if (what != null) return what;
                            }
                        }
                    }
                    catch (System.Security.SecurityException) { }
            return null;
        }

        static string Description(string file)
        {
            if (!File.Exists(file)) return null;
            string d = (FileVersionInfo.GetVersionInfo(file).FileDescription ?? "").Trim();
            d = Regex.Replace(d, " (DLL|Library)$", "");
            return d.Length > 0 ? d : null;
        }
    }
}
