using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;

namespace Shushit
{
    /// <summary>A problem worth explaining to the user in its own words.</summary>
    public sealed class ScanException : Exception { public ScanException(string message) : base(message) { } }

    /// <summary>Windows Settings is open, and the user asked not to have it closed for them.</summary>
    public sealed class SettingsOpenException : Exception { }

    /// <summary>
    /// Reads the microphone, camera, location and screen capture pages of Windows Settings while they are off-screen.
    /// Windows no longer keeps usage times anywhere else a normal app can read. Presses nothing.
    /// </summary>
    public static class SettingsReader
    {
        sealed class SettingsPage
        {
            public Permission Permission;
            /// <summary>What Windows calls the page in its IDs and in the registry.</summary>
            public string Name;
            public string Address;
        }

        // Screen capture has two pages: capturing without asking, and capturing without the border Windows draws as a warning
        static readonly SettingsPage[] Pages = {
            new SettingsPage { Permission = Permission.Microphone, Name = "Microphone", Address = "ms-settings:privacy-microphone" },
            new SettingsPage { Permission = Permission.Camera, Name = "Camera", Address = "ms-settings:privacy-webcam" },
            new SettingsPage { Permission = Permission.Location, Name = "Location", Address = "ms-settings:privacy-location" },
            new SettingsPage { Permission = Permission.Screen, Name = "GraphicsCaptureWithoutBorder", Address = "ms-settings:privacy-graphicscapturewithoutborder" },
            new SettingsPage { Permission = Permission.Screen, Name = "GraphicsCaptureProgrammatic", Address = "ms-settings:privacy-graphicscaptureprogrammatic" } };

        public static string PageFor(Permission p) { return Pages.First(x => x.Permission == p).Address; }

        /// <summary>Makes sure there's no Settings window that the user opened.</summary>
        public static void MakeRoom(bool closeIfOpen)
        {
            // A window the user had open may be minimised, which hides its contents, or be in use. A fresh one is neither.
            // Windows pauses Settings behind the lock screen, so its pages would never load
            if (Native.IsLocked()) throw new ScanException("Your PC is locked. Unlock it, then try again.");
            if (!HiddenSettings.IsOpen()) return;
            if (!closeIfOpen) throw new SettingsOpenException();
            if (!HiddenSettings.CloseOpenWindow()) throw new ScanException("Windows Settings didn't close. Close it yourself, then try again.");
        }

        /// <summary>Opens a page by the name Windows has for it, and waits until its list is complete.</summary>
        public static bool Show(HiddenSettings settings, string name)
        {
            SettingsPage page = Pages.FirstOrDefault(x => x.Name == name);
            return page != null && ReadPage(settings, page, 2) != null;
        }

        public static List<PermissionReport> ReadAll(bool closeIfOpen, Action<Permission> onStart)
        {
            MakeRoom(closeIfOpen);
            var reports = new List<PermissionReport>();
            using (var settings = new HiddenSettings())
            {
                Permission? started = null;
                foreach (SettingsPage page in Pages)
                {
                    // Older versions of Windows don't have the screen capture pages. The rest of the scan is still worth having.
                    bool optional = page.Permission == Permission.Screen;
                    if (optional && !OlderRecords.Exists(page.Name)) continue;
                    if (onStart != null && started != page.Permission) onStart(page.Permission);
                    started = page.Permission;
                    List<PageItem> items = ReadPage(settings, page, optional ? 1 : 2);
                    if (items != null) reports.Add(PageParser.Parse(page.Permission, items, CultureInfo.CurrentCulture, page.Name));
                    else if (!optional) throw new ScanException("Windows Settings didn't load its " + page.Name.ToLowerInvariant() + " page. Try scanning again.");
                }
            }
            return reports;
        }

        static List<PageItem> ReadPage(HiddenSettings settings, SettingsPage page, int attempts)
        {
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                if (!settings.Open(page.Address)) return null;
                var clock = Stopwatch.StartNew();
                int last = -1, same = 0;
                while (clock.Elapsed.TotalSeconds < 10 && !settings.IsClosing)
                {
                    Thread.Sleep(250);
                    List<PageItem> items = TryRead(settings.Window);
                    // The list fills in gradually, so wait until it stops growing
                    bool rightPage = items.Any(i => i.Id == PageParser.SwitchId(page.Name, "SystemGlobal"));
                    int apps = rightPage ? items.Count(PageParser.IsApp) : -1;
                    same = rightPage && apps == last ? same + 1 : 0;
                    last = apps;
                    if (same >= 3) return items;
                }
            }
            return null;
        }

        static List<PageItem> TryRead(IntPtr window)
        {
            var items = new List<PageItem>();
            if (window == IntPtr.Zero) return items;
            try
            {
                var cache = new CacheRequest { AutomationElementMode = AutomationElementMode.None };
                cache.Add(AutomationElement.AutomationIdProperty);
                cache.Add(AutomationElement.NameProperty);
                cache.Add(AutomationElement.IsTogglePatternAvailableProperty);
                cache.Add(TogglePattern.ToggleStateProperty);
                AutomationElement root = AutomationElement.FromHandle(window);
                using (cache.Activate())
                    foreach (AutomationElement e in root.FindAll(TreeScope.Descendants, Condition.TrueCondition))
                    {
                        string id = e.Cached.AutomationId;
                        // Only privacy entries. The page also holds the user's account name, which is none of our business.
                        if (id.EndsWith("_EntityItem") || id.EndsWith("_ToggleSwitch") || id.EndsWith("_SubDescriptionTextBlock") || id == "DialogToggle")
                        {
                            bool? on = null;
                            if ((bool)e.GetCachedPropertyValue(AutomationElement.IsTogglePatternAvailableProperty))
                                on = (ToggleState)e.GetCachedPropertyValue(TogglePattern.ToggleStateProperty) == ToggleState.On;
                            items.Add(new PageItem(id, e.Cached.Name, on));
                        }
                    }
            }
            catch (ElementNotAvailableException) { items.Clear(); }
            catch (COMException) { items.Clear(); }
            catch (InvalidOperationException) { items.Clear(); }
            return items;
        }
    }

    /// <summary>Keeps the Settings window off-screen from the moment it appears, and closes it afterwards.</summary>
    public sealed class HiddenSettings : IDisposable
    {
        const string AppId = "windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel";
        const uint KeepSize = 0x1, KeepOrder = 0x4, NoActivate = 0x10;
        readonly Thread watcher;
        volatile bool running = true, restoring;
        Native.RECT home;
        long window;
        readonly object opening = new object(), cleaning = new object();
        volatile bool closing;
        bool opened, disposed;
        static HiddenSettings current;

        /// <summary>How long the window was actually visible. Should be zero; checked by the live test.</summary>
        public static double VisibleMs { get; private set; }

        public IntPtr Window { get { return new IntPtr(Interlocked.Read(ref window)); } }

        public bool IsClosing { get { return closing; } }

        public HiddenSettings()
        {
            VisibleMs = 0;
            current = this;
            watcher = new Thread(Watch) { IsBackground = true, Priority = ThreadPriority.Highest };
            watcher.Start();
        }

        /// <summary>Opens a page, unless the scan is being stopped.</summary>
        public bool Open(string address)
        {
            lock (opening)
            {
                if (closing) return false;
                opened = true;
                Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });
                return true;
            }
        }

        /// <summary>Puts Settings back if the scanner is closed mid-scan. Otherwise it would stay off-screen and ignore the user.</summary>
        public static void Abandon()
        {
            HiddenSettings scan = current;
            if (scan != null) scan.Dispose();
        }

        /// <summary>True if the user has Settings open, including minimised.</summary>
        public static bool IsOpen() { return Find(false) != IntPtr.Zero; }

        /// <summary>Closes the user's own Settings window, the same way its X button does.</summary>
        public static bool CloseOpenWindow()
        {
            IntPtr h = Find(false);
            // A scan that was cut off, by a crash for example, leaves Settings like this
            if (h != IntPtr.Zero && !Native.IsWindowEnabled(h))
            {
                Native.EnableWindow(h, true);
                if (!Native.IsIconic(h) && !OnDesktop(h)) Native.SetWindowPos(h, IntPtr.Zero, 60, 60, 0, 0, KeepSize | KeepOrder | NoActivate);
            }
            var clock = Stopwatch.StartNew();
            while (h != IntPtr.Zero && clock.ElapsedMilliseconds < 4000)
            {
                Native.PostMessage(h, 0x10 /* close */, IntPtr.Zero, IntPtr.Zero);
                Thread.Sleep(300);
                h = Find(false);
            }
            return h == IntPtr.Zero;
        }

        void Watch()
        {
            Native.timeBeginPeriod(1);
            var clock = Stopwatch.StartNew();
            double last = 0;
            while (running)
            {
                double now = clock.Elapsed.TotalMilliseconds;
                IntPtr h = Find(true);
                // Settings opens with a real switch focused, where a stray Space would press it, so it gets no input at all.
                // Taking the keyboard away from it instead makes it stop loading its pages.
                if (h != IntPtr.Zero && !restoring && Native.IsWindowEnabled(h)) Native.EnableWindow(h, false);
                if (h != IntPtr.Zero)
                {
                    Interlocked.Exchange(ref window, h.ToInt64());
                    if (OnDesktop(h))
                    {
                        if (IsShown(h) && !Native.IsIconic(h)) VisibleMs += now - last;
                        if (!restoring)
                        {
                            Native.GetWindowRect(h, out home);
                            int x = Native.GetSystemMetrics(76) - (home.Right - home.Left) - 1000;
                            Native.SetWindowPos(h, new IntPtr(1), x, home.Top, 0, 0, KeepSize | NoActivate);
                        }
                    }
                }
                last = now;
                Thread.Sleep(1);
            }
            Native.timeEndPeriod(1);
        }

        public void Dispose()
        {
            lock (opening) closing = true;
            // Closing the app can come here while the scan is already cleaning up, and must wait for it
            lock (cleaning)
            {
                if (disposed) return;
                disposed = true;
                CleanUp();
            }
        }

        void CleanUp()
        {
            // Settings may still be on its way
            var clock = Stopwatch.StartNew();
            while (opened && Window == IntPtr.Zero && clock.ElapsedMilliseconds < 3000) Thread.Sleep(10);
            // Windows remembers where Settings was closed, so make it invisible and put it back first
            restoring = true;
            Thread.Sleep(50);
            IntPtr h = Window;
            if (h != IntPtr.Zero) Native.EnableWindow(h, true);
            if (h != IntPtr.Zero && home.Right > home.Left)
            {
                Native.ShowWindow(h, 0 /* hide */);
                Native.SetWindowPos(h, IntPtr.Zero, home.Left, home.Top, 0, 0, KeepSize | KeepOrder | NoActivate);
            }
            clock.Restart();
            while (h != IntPtr.Zero && clock.ElapsedMilliseconds < 3000 && Native.IsWindow(h) && !IsCloaked(h))
            {
                Native.PostMessage(h, 0x10 /* close */, IntPtr.Zero, IntPtr.Zero);
                Thread.Sleep(200);
            }
            running = false;
            watcher.Join();
            if (current == this) current = null;
        }
        static IntPtr Find(bool includeHidden)
        {
            IntPtr found = IntPtr.Zero;
            var name = new StringBuilder(64);
            Native.EnumWindows((h, p) =>
            {
                name.Length = 0;
                Native.GetClassName(h, name, name.Capacity);
                if (name.ToString() != "ApplicationFrameWindow") return true;
                if (!includeHidden && !IsShown(h)) return true;
                if (!string.Equals(Native.AppIdOf(h), AppId, StringComparison.OrdinalIgnoreCase)) return true;
                found = h;
                return false;
            }, IntPtr.Zero);
            return found;
        }

        static bool IsCloaked(IntPtr h)
        {
            int cloaked;
            Native.DwmGetWindowAttribute(h, 14, out cloaked, 4);
            return cloaked != 0;
        }

        static bool IsShown(IntPtr h) { return Native.IsWindowVisible(h) && !IsCloaked(h); }

        static bool OnDesktop(IntPtr h)
        {
            Native.RECT r;
            Native.GetWindowRect(h, out r);
            int x = Native.GetSystemMetrics(76), y = Native.GetSystemMetrics(77);
            return r.Right > x && r.Bottom > y && r.Left < x + Native.GetSystemMetrics(78) && r.Top < y + Native.GetSystemMetrics(79);
        }
    }

    static class Native
    {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
        public delegate bool EnumProc(IntPtr h, IntPtr p);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc f, IntPtr p);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] public static extern bool EnableWindow(IntPtr h, bool on);
        [DllImport("user32.dll")] public static extern bool IsWindowEnabled(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int size);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int size);
        [DllImport("winmm.dll")] public static extern uint timeBeginPeriod(uint ms);
        [DllImport("winmm.dll")] public static extern uint timeEndPeriod(uint ms);

        [DllImport("wtsapi32.dll")] static extern bool WTSQuerySessionInformation(IntPtr server, int session, int what, out IntPtr buffer, out int size);
        [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr buffer);

        /// <summary>False when Windows won't say.</summary>
        public static bool IsLocked()
        {
            IntPtr info;
            int size;
            if (!WTSQuerySessionInformation(IntPtr.Zero, -1, 25 /* everything about the session */, out info, out size)) return false;
            // A level, 4 bytes of padding, the session's number and its state come before the flag. 0 means locked.
            try { return size >= 20 && Marshal.ReadInt32(info) == 1 && Marshal.ReadInt32(info, 16) == 0; }
            finally { WTSFreeMemory(info); }
        }

        [StructLayout(LayoutKind.Sequential)] struct PropertyKey { public Guid Format; public uint Id; }
        [StructLayout(LayoutKind.Sequential)] struct PropVariant { public ushort Type, R1, R2, R3; public IntPtr Value, Value2; }
        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore
        {
            void GetCount(out uint count);
            void GetAt(uint index, out PropertyKey key);
            [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
        }
        [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore store);
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVariant v);

        /// <summary>The app a window belongs to, which works even when the window is minimised or still loading.</summary>
        public static string AppIdOf(IntPtr h)
        {
            Guid iid = typeof(IPropertyStore).GUID;
            IPropertyStore store;
            if (SHGetPropertyStoreForWindow(h, ref iid, out store) != 0 || store == null) return null;
            try
            {
                var key = new PropertyKey { Format = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Id = 5 };
                PropVariant v;
                if (store.GetValue(ref key, out v) != 0) return null;
                try { return v.Type == 31 ? Marshal.PtrToStringUni(v.Value) : null; }
                finally { PropVariantClear(ref v); }
            }
            finally { Marshal.ReleaseComObject(store); }
        }
    }
}
