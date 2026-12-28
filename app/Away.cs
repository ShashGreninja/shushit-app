using System;
using System.Runtime.InteropServices;

namespace Shushit
{
    /// <summary>Whether this is a moment to use the PC without getting in anyone's way.</summary>
    static class Away
    {
        const int Pause = 2 * 60 * 1000;

        [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint Size, Time; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput info);
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);

        /// <summary>Nobody has typed or moved the mouse for two minutes, and nothing fills the screen, such as a film, a game or slides.</summary>
        public static bool IsNow
        {
            get
            {
                var last = new LastInput { Size = 8 };
                int state;
                if (Native.IsLocked() || !GetLastInputInfo(ref last)) return false;
                // Both count milliseconds and start over together, so the difference stays right
                if (unchecked((uint)Environment.TickCount - last.Time) < Pause) return false;
                return SHQueryUserNotificationState(out state) == 0 && state == 5 /* nothing special going on */;
            }
        }
    }
}
