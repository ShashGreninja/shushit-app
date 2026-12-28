using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace Shushit
{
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
}
