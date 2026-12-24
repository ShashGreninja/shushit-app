using System; using System.Collections.Generic; using System.Runtime.InteropServices; using System.Text;
public static class Win {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [StructLayout(LayoutKind.Sequential)] public struct PLACEMENT { public int length, flags, showCmd, minX, minY, maxX, maxY; public RECT normal; }
  public delegate bool EnumProc(IntPtr h, IntPtr p);
  [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr p);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string name);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
  [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
  [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool GetWindowPlacement(IntPtr h, ref PLACEMENT p);
  [DllImport("user32.dll")] public static extern bool SetWindowPlacement(IntPtr h, ref PLACEMENT p);
  [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int size);
  [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms);
  [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint ms);

  public static bool HandBack = true;
  [StructLayout(LayoutKind.Sequential)] struct LASTINPUT { public uint size, time; }
  [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUT l);
  public static uint LastInput() { var l = new LASTINPUT(); l.size = 8; GetLastInputInfo(ref l); return l.time; }
  public static double IdleSeconds() { return unchecked((uint)Environment.TickCount - LastInput()) / 1000.0; }
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);

  static Dictionary<uint, bool> pids = new Dictionary<uint, bool>();
  static bool IsSettings(IntPtr h) {
    IntPtr c = FindWindowEx(h, IntPtr.Zero, "Windows.UI.Core.CoreWindow", null);
    if (c == IntPtr.Zero) return false;
    uint pid; GetWindowThreadProcessId(c, out pid); bool yes;
    if (!pids.TryGetValue(pid, out yes)) {
      try { yes = System.Diagnostics.Process.GetProcessById((int)pid).ProcessName == "SystemSettings"; } catch { yes = false; }
      pids[pid] = yes;
    }
    return yes;
  }
  static List<IntPtr> Frames() {
    var l = new List<IntPtr>(); var sb = new StringBuilder(64);
    EnumWindows(delegate(IntPtr h, IntPtr p) { sb.Length = 0; GetClassName(h, sb, 64); if (sb.ToString() == "ApplicationFrameWindow") l.Add(h); return true; }, IntPtr.Zero);
    return l;
  }
  static bool Shown(IntPtr h) { int c; DwmGetWindowAttribute(h, 14, out c, 4); return IsWindowVisible(h) && c == 0 && !IsIconic(h); }
  static bool InBounds(IntPtr h) {
    RECT r; GetWindowRect(h, out r); int x = GetSystemMetrics(76), y = GetSystemMetrics(77);
    return r.R > x && r.B > y && r.L < x + GetSystemMetrics(78) && r.T < y + GetSystemMetrics(79);
  }
  public static bool OnScreen(IntPtr h) { return Shown(h) && InBounds(h); }
  public static string Describe() {
    var sb = new StringBuilder();
    foreach (IntPtr h in Frames()) { RECT r; GetWindowRect(h, out r); int c; DwmGetWindowAttribute(h, 14, out c, 4);
      sb.AppendFormat("[settings={0} visible={1} cloaked={2} minimised={3} at {4},{5} watched={6}] ", IsSettings(h), IsWindowVisible(h), c, IsIconic(h), r.L, r.T, h == Frame); }
    return sb.Length == 0 ? "no app windows" : sb.ToString();
  }
  public static IntPtr FindAnySettings() { foreach (IntPtr h in Frames()) if (IsSettings(h)) return h; return IntPtr.Zero; }
  public static IntPtr FindSettings() { foreach (IntPtr h in Frames()) if (IsSettings(h) && Shown(h)) return h; return IntPtr.Zero; }

  // Watches on its own thread: hides Settings as soon as it exists, and times visibility and lost focus
  static volatile bool run; static System.Threading.Thread th;
  public static IntPtr Frame; public static double SeenMs, FocusMs, FocusLongest; public static int Moves;
  public static void StartWatch(bool hide, IntPtr mine) {
    Frame = IntPtr.Zero; SeenMs = 0; FocusMs = 0; FocusLongest = 0; Moves = 0; pids.Clear();
    var pre = new HashSet<IntPtr>(Frames()); var preShown = new HashSet<IntPtr>(); foreach (IntPtr h in pre) if (Shown(h)) preShown.Add(h);
    run = true;
    th = new System.Threading.Thread(delegate() {
      timeBeginPeriod(1); var sw = System.Diagnostics.Stopwatch.StartNew(); double last = 0, lost = -1;
      while (run) {
        double t = sw.Elapsed.TotalMilliseconds; bool seen = false;
        foreach (IntPtr h in Frames()) {
          if (!(IsSettings(h) || !pre.Contains(h) || (Shown(h) && !preShown.Contains(h)))) continue;
          Frame = h; if (OnScreen(h)) seen = true;
          if (hide && InBounds(h)) { SetWindowPos(h, new IntPtr(1), -4000, 100, 1200, 900, 0x10); Moves++; }
        }
        if (seen) SeenMs += t - last;
        if (GetForegroundWindow() != mine) { if (lost < 0) lost = t; if (hide && HandBack) SetForegroundWindow(mine); }
        else if (lost >= 0) { FocusMs += t - lost; FocusLongest = Math.Max(FocusLongest, t - lost); lost = -1; }
        last = t; System.Threading.Thread.Sleep(1);
      }
      if (lost >= 0) { double d = sw.Elapsed.TotalMilliseconds - lost; FocusMs += d; FocusLongest = Math.Max(FocusLongest, d); }
      timeEndPeriod(1);
    });
    th.Priority = System.Threading.ThreadPriority.Highest; th.Start();
  }
  public static void StopWatch() { run = false; if (th != null) th.Join(); }
}