using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Shushit
{
    /// <summary>One app using the microphone or camera, from when it was noticed until it stopped.</summary>
    public sealed class LiveUse
    {
        public Permission Permission;
        public string Id, Name;
        public DateTime Started;
        public DateTime? Ended;

        public AppRow ToApp()
        {
            var app = new AppRow { Id = Id, Name = Name, IsDesktop = PageParser.IsDesktopId(Id) };
            app.Category = ProgramInfo.CategoryOf(app);
            app.Uses[Permission] = new Use { Last = Started };
            return app;
        }
    }

    /// <summary>Turns repeated looks at what's in use into starts and stops.</summary>
    public sealed class LiveTracker
    {
        // Apps let go of the microphone for a moment when they change device, which isn't a second use
        static readonly TimeSpan Pause = TimeSpan.FromSeconds(3);
        sealed class Seen { public LiveUse Use; public DateTime Last; }
        readonly Dictionary<string, Seen> open = new Dictionary<string, Seen>(StringComparer.OrdinalIgnoreCase);
        readonly Func<string, string> nameOf;

        public LiveTracker(Func<string, string> nameOf) { this.nameOf = nameOf; }

        public List<LiveUse> Now { get { return open.Values.Select(s => s.Use).OrderBy(u => u.Started).ToList(); } }

        /// <summary>Takes everything one permission is being used by at this moment. Returns what has changed.</summary>
        public List<LiveUse> Look(Permission p, IEnumerable<string> ids, DateTime now)
        {
            var changed = new List<LiveUse>();
            foreach (string id in ids.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                Seen seen;
                string key = p + "|" + id;
                if (open.TryGetValue(key, out seen)) { seen.Last = now; continue; }
                var use = new LiveUse { Permission = p, Id = id, Name = nameOf(id), Started = now };
                open[key] = new Seen { Use = use, Last = now };
                changed.Add(use);
            }
            foreach (var gone in open.Where(o => o.Value.Use.Permission == p && now - o.Value.Last >= Pause).ToList())
            {
                gone.Value.Use.Ended = gone.Value.Last;
                open.Remove(gone.Key);
                changed.Add(gone.Value.Use);
            }
            return changed;
        }
    }

    /// <summary>
    /// Notices when an app starts or stops using the microphone or camera. It asks Windows who is using them,
    /// and never opens either one itself. Windows offers no such list for location or the screen.
    /// </summary>
    public sealed class LiveMonitor : IDisposable
    {
        /// <summary>A start, or a stop when Ended is set. Comes on a background thread.</summary>
        public event Action<LiveUse> Changed;
        /// <summary>False when this version of Windows doesn't say who is using the camera.</summary>
        public bool SeesCamera { get; private set; }

        readonly LiveTracker tracker = new LiveTracker(ProgramInfo.NameOf);
        readonly object one = new object();
        readonly ManualResetEvent stop = new ManualResetEvent(false);
        readonly Thread thread;
        readonly CameraWatch camera = new CameraWatch();

        public LiveMonitor() { thread = new Thread(Run) { IsBackground = true, Name = "Live" }; }

        public void Start() { SeesCamera = camera.Start(); thread.Start(); }

        public List<LiveUse> Now { get { lock (one) return tracker.Now; } }

        void Run()
        {
            do
            {
                Take(Permission.Microphone, MicrophoneWatch.Processes());
                if (SeesCamera) Take(Permission.Camera, camera.Processes());
            }
            while (!stop.WaitOne(1000));
        }

        void Take(Permission p, IEnumerable<int> processes)
        {
            List<string> ids = processes.Distinct().Select(ProcessIdentity.Of).Where(id => id != null).ToList();
            List<LiveUse> changed;
            lock (one) changed = tracker.Look(p, ids, DateTime.Now);
            if (Changed != null) foreach (LiveUse use in changed) Changed(use);
        }

        public void Dispose()
        {
            stop.Set();
            if (thread.IsAlive && Thread.CurrentThread != thread) thread.Join(3000);
            camera.Dispose();
        }
    }

    /// <summary>The same ID the Settings pages use for an app: a package's family name, or a program's path.</summary>
    public static class ProcessIdentity
    {
        public static string Of(int process)
        {
            IntPtr h = OpenProcess(0x1000 /* only its name and path */, false, process);
            if (h == IntPtr.Zero) return null;
            try
            {
                uint length = 256;
                var text = new StringBuilder(1024);
                if (GetPackageFamilyName(h, ref length, text) == 0) return text.ToString();
                length = 1024;
                return QueryFullProcessImageName(h, 0, text, ref length) ? text.ToString() : null;
            }
            finally { CloseHandle(h); }
        }

        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int id);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetPackageFamilyName(IntPtr process, ref uint length, StringBuilder name);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder path, ref uint length);
    }

    /// <summary>Lists the programs with a running recording stream on any microphone.</summary>
    public static class MicrophoneWatch
    {
        public static List<int> Processes() { return Sessions(1 /* recording */); }

        /// <summary>Also takes 0, for programs playing sound, which lets a test run without touching a microphone.</summary>
        public static List<int> Sessions(int direction)
        {
            var found = new List<int>();
            object root = null;
            try
            {
                root = new DeviceEnumerator();
                IMMDeviceCollection devices;
                if (((IMMDeviceEnumerator)root).EnumAudioEndpoints(direction, 1 /* plugged in and on */, out devices) != 0) return found;
                uint count;
                devices.GetCount(out count);
                for (uint i = 0; i < count; i++)
                {
                    IMMDevice device;
                    if (devices.Item(i, out device) == 0) Add(device, found);
                }
                Marshal.ReleaseComObject(devices);
            }
            // A device can be unplugged at any moment, and the next look comes a second later
            catch (COMException) { }
            catch (InvalidCastException) { }
            finally { if (root != null) Marshal.ReleaseComObject(root); }
            return found;
        }

        static void Add(IMMDevice device, List<int> found)
        {
            object manager = null;
            IAudioSessionEnumerator sessions = null;
            try
            {
                Guid id = typeof(IAudioSessionManager2).GUID;
                if (device.Activate(ref id, 23 /* any kind of server */, IntPtr.Zero, out manager) != 0) return;
                if (((IAudioSessionManager2)manager).GetSessionEnumerator(out sessions) != 0) return;
                int count;
                sessions.GetCount(out count);
                for (int i = 0; i < count; i++)
                {
                    IAudioSessionControl2 session;
                    if (sessions.GetSession(i, out session) != 0) continue;
                    int state, process;
                    if (session.GetState(out state) == 0 && state == 1 /* running */ && session.GetProcessId(out process) == 0 && process != 0) found.Add(process);
                    Marshal.ReleaseComObject(session);
                }
            }
            finally
            {
                if (sessions != null) Marshal.ReleaseComObject(sessions);
                if (manager != null) Marshal.ReleaseComObject(manager);
                Marshal.ReleaseComObject(device);
            }
        }

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceEnumerator { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator { [PreserveSig] int EnumAudioEndpoints(int direction, uint states, out IMMDeviceCollection devices); }

        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceCollection
        {
            [PreserveSig] int GetCount(out uint count);
            [PreserveSig] int Item(uint index, out IMMDevice device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice { [PreserveSig] int Activate(ref Guid id, uint context, IntPtr options, [MarshalAs(UnmanagedType.IUnknown)] out object result); }

        [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioSessionManager2
        {
            void GetAudioSessionControl();
            void GetSimpleAudioVolume();
            [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator sessions);
        }

        [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioSessionEnumerator
        {
            [PreserveSig] int GetCount(out int count);
            [PreserveSig] int GetSession(int index, out IAudioSessionControl2 session);
        }

        // The unused methods hold the places of the ones before them, which is how Windows finds each one
        [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioSessionControl2
        {
            [PreserveSig] int GetState(out int state);
            void GetDisplayName(); void SetDisplayName(); void GetIconPath(); void SetIconPath(); void GetGroupingParam(); void SetGroupingParam();
            void RegisterAudioSessionNotification(); void UnregisterAudioSessionNotification(); void GetSessionIdentifier(); void GetSessionInstanceIdentifier();
            [PreserveSig] int GetProcessId(out int process);
        }
    }

    /// <summary>Asks Windows to report which programs are streaming from a camera.</summary>
    public sealed class CameraWatch : IDisposable
    {
        [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
        sealed class Listener : IMFSensorActivitiesReportCallback
        {
            public volatile int[] Using = new int[0];
            public volatile int Reports;

            public int OnActivitiesReport(IMFSensorActivitiesReport all)
            {
                try
                {
                    var found = new List<int>();
                    uint cameras;
                    all.GetCount(out cameras);
                    for (uint i = 0; i < cameras; i++)
                    {
                        IMFSensorActivityReport one;
                        if (all.GetActivityReport(i, out one) != 0) continue;
                        uint programs;
                        one.GetProcessCount(out programs);
                        for (uint k = 0; k < programs; k++)
                        {
                            IMFSensorProcessActivity program;
                            if (one.GetProcessActivity(k, out program) != 0) continue;
                            uint id;
                            bool streaming;
                            if (program.GetStreamingState(out streaming) == 0 && streaming && program.GetProcessId(out id) == 0) found.Add((int)id);
                        }
                    }
                    Using = found.ToArray();
                    Reports++;
                }
                catch (COMException) { }
                return 0;
            }
        }

        readonly Listener listener = new Listener();
        IMFSensorActivityMonitor monitor;

        /// <summary>How many reports have come in. The first arrives by itself soon after starting.</summary>
        public int Reports { get { return listener.Reports; } }

        public IEnumerable<int> Processes() { return listener.Using; }

        public bool Start()
        {
            try { return MFStartup(0x20070 /* version 2 */, 1 /* no networking */) == 0 && MFCreateSensorActivityMonitor(listener, out monitor) == 0 && monitor.Start() == 0; }
            catch (DllNotFoundException) { return false; }
            catch (EntryPointNotFoundException) { return false; }
            catch (InvalidCastException) { return false; }
        }

        public void Dispose()
        {
            if (monitor == null) return;
            monitor.Stop();
            Marshal.ReleaseComObject(monitor);
            monitor = null;
            MFShutdown();
        }

        [DllImport("mfplat.dll")] static extern int MFStartup(uint version, uint flags);
        [DllImport("mfplat.dll")] static extern int MFShutdown();
        [DllImport("mfsensorgroup.dll")] static extern int MFCreateSensorActivityMonitor(IMFSensorActivitiesReportCallback callback, out IMFSensorActivityMonitor monitor);

        [ComImport, Guid("D0CEF145-B3F4-4340-A2E5-7A5080CA05CB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMFSensorActivityMonitor { [PreserveSig] int Start(); [PreserveSig] int Stop(); }
    }

    [ComImport, ComVisible(true), Guid("DE5072EE-DBE3-46DC-8A87-B6F631194751"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMFSensorActivitiesReportCallback { [PreserveSig] int OnActivitiesReport(IMFSensorActivitiesReport report); }

    [ComImport, Guid("683F7A5E-4A19-43CD-B1A9-DBF4AB3F7777"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMFSensorActivitiesReport
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetActivityReport(uint index, out IMFSensorActivityReport report);
    }

    [ComImport, Guid("3E8C4BE1-A8C2-4528-90DE-2851BDE5FEAD"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMFSensorActivityReport
    {
        void GetFriendlyName(); void GetSymbolicLink();
        [PreserveSig] int GetProcessCount(out uint count);
        [PreserveSig] int GetProcessActivity(uint index, out IMFSensorProcessActivity activity);
    }

    [ComImport, Guid("39DC7F4A-B141-4719-813C-A7F46162A2B8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMFSensorProcessActivity
    {
        [PreserveSig] int GetProcessId(out uint id);
        [PreserveSig] int GetStreamingState([MarshalAs(UnmanagedType.Bool)] out bool streaming);
    }

    /// <summary>What watching has noticed, kept in a small file on this PC for 30 days.</summary>
    public sealed class LiveHistory
    {
        public const int Days = 30;
        readonly string path;
        readonly object one = new object();

        public LiveHistory(string path) { this.path = path; }

        /// <summary>Next to the settings file, wherever that is.</summary>
        public static string PathFor(string settingsPath) { return Path.Combine(Path.GetDirectoryName(Path.GetFullPath(settingsPath)), "history.txt"); }

        public static string ToLine(LiveUse u)
        {
            return u.Started.ToString("s") + "|" + (u.Ended ?? u.Started).ToString("s") + "|" + u.Permission + "|" + u.Id + "|" + (u.Name ?? "").Replace("\r", " ").Replace("\n", " ");
        }

        /// <summary>Nothing, for a line that is damaged.</summary>
        public static LiveUse FromLine(string line)
        {
            string[] part = line.Split(new[] { '|' }, 5);
            DateTime start, end;
            Permission p;
            if (part.Length != 5 || part[3].Length == 0) return null;
            if (!DateTime.TryParseExact(part[0], "s", CultureInfo.InvariantCulture, DateTimeStyles.None, out start) || !DateTime.TryParseExact(part[1], "s", CultureInfo.InvariantCulture, DateTimeStyles.None, out end)) return null;
            if (!Enum.TryParse(part[2], out p) || !Enum.IsDefined(typeof(Permission), p)) return null;
            return new LiveUse { Permission = p, Id = part[3], Name = part[4], Started = start, Ended = end };
        }

        public List<LiveUse> Read()
        {
            lock (one)
            {
                try { return File.Exists(path) ? File.ReadAllLines(path).Select(FromLine).Where(u => u != null).ToList() : new List<LiveUse>(); }
                catch (IOException e) { Problems.Note("Reading the watching history", e); return new List<LiveUse>(); }
                catch (UnauthorizedAccessException e) { Problems.Note("Reading the watching history", e); return new List<LiveUse>(); }
            }
        }

        /// <summary>Adds a finished use and drops what has grown too old.</summary>
        public void Add(LiveUse use, DateTime now)
        {
            lock (one)
            {
                List<LiveUse> kept = Read().Where(u => u.Started >= now.AddDays(-Days)).ToList();
                kept.Add(use);
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllLines(path, kept.Select(ToLine));
                }
                catch (IOException e) { Problems.Note("Saving the watching history", e); }
                catch (UnauthorizedAccessException e) { Problems.Note("Saving the watching history", e); }
            }
        }

        public void Clear()
        {
            lock (one)
            {
                try { File.Delete(path); }
                catch (IOException e) { Problems.Note("Clearing the watching history", e); }
                catch (UnauthorizedAccessException e) { Problems.Note("Clearing the watching history", e); }
            }
        }
    }

    /// <summary>Decides what is worth interrupting someone for, and what to say.</summary>
    public sealed class Alerts
    {
        static readonly TimeSpan Quiet = TimeSpan.FromHours(1);
        readonly Dictionary<string, DateTime> last = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Only for uses no rule expects, and at most once an hour for the same app and permission.</summary>
        public bool ShouldTell(LiveUse use, Settings settings)
        {
            if (use.Ended != null || settings.Expects(use.ToApp(), use.Permission)) return false;
            string key = use.Permission + "|" + use.Id;
            DateTime before;
            if (last.TryGetValue(key, out before) && use.Started - before < Quiet) return false;
            last[key] = use.Started;
            return true;
        }

        // Access has already begun by now, and the words must not suggest it was stopped
        public static string Title(LiveUse use) { return use.Name + " is using your " + use.Permission.ToString().ToLowerInvariant(); }
        public static string Body(LiveUse use) { return "Your rules don't expect that. Shushit can't stop it, but Windows Settings can."; }

        /// <summary>One line for the week, or nothing when nothing happened.</summary>
        public static string Week(IEnumerable<LiveUse> history, Settings settings, DateTime now, int switchedOff = 0, int refused = 0, int cleared = 0)
        {
            List<LiveUse> week = history.Where(u => u.Started >= now.AddDays(-7) && u.Started <= now).ToList();
            var also = new List<string>();
            if (refused > 0) also.Add(Wording.Count(refused, "cookie banner was", "cookie banners were") + " refused.");
            if (cleared > 0) also.Add(Wording.Count(cleared, "site was", "sites were") + " cleared when you left.");
            if (switchedOff > 0) also.Add("You switched off " + Wording.Count(switchedOff, "permission", "permissions") + ".");
            string rest = also.Count == 0 ? null : string.Join(" ", also);
            if (week.Count == 0) return rest;
            int odd = week.Count(u => !settings.Expects(u.ToApp(), u.Permission));
            int mic = week.Count(u => u.Permission == Permission.Microphone), camera = week.Count(u => u.Permission == Permission.Camera);
            var parts = new List<string>();
            if (mic > 0) parts.Add("your microphone " + Times(mic));
            if (camera > 0) parts.Add("your camera " + Times(camera));
            return "Apps used " + Wording.List(parts) + " this week. " + (odd == 0 ? "All of it was expected." : Wording.Count(odd, "use wasn't", "uses weren't") + " expected.") + (rest == null ? "" : " " + rest);
        }

        static string Times(int n) { return n == 1 ? "once" : n == 2 ? "twice" : n + " times"; }
    }
}
