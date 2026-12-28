using Microsoft.Win32;

namespace Shushit
{
    /// <summary>Whether Windows starts the app when someone signs in. It then only shows its icon by the clock.</summary>
    public sealed class Startup
    {
        public const string Quiet = "--watch";
        /// <summary>From the installer, when someone ticked it there: turns watching on, for now and after every restart.</summary>
        public const string Begin = "--begin-watching";
        const string Name = "Shushit";
        readonly string root;

        public Startup(string root = @"Software\Microsoft\Windows\CurrentVersion") { this.root = root; }

        public static string Command(string program) { return "\"" + program + "\" " + Quiet; }

        public string Current
        {
            get { using (RegistryKey key = Registry.CurrentUser.OpenSubKey(root + @"\Run")) return key == null ? null : key.GetValue(Name) as string; }
        }

        public bool IsOn { get { return Current != null; } }

        /// <summary>True when someone switched it off in Task Manager. That is theirs to change back.</summary>
        public bool IsBlocked
        {
            get
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(root + @"\Explorer\StartupApproved\Run"))
                {
                    var state = key == null ? null : key.GetValue(Name) as byte[];
                    return state != null && state.Length > 0 && (state[0] & 1) == 1;
                }
            }
        }

        public void TurnOn(string program) { using (RegistryKey key = Registry.CurrentUser.CreateSubKey(root + @"\Run")) key.SetValue(Name, Command(program)); }

        public void TurnOff() { using (RegistryKey key = Registry.CurrentUser.OpenSubKey(root + @"\Run", true)) if (key != null) key.DeleteValue(Name, false); }

        /// <summary>Follows the app when it has been moved.</summary>
        public void Keep(string program) { if (IsOn && Current != Command(program)) TurnOn(program); }
    }
}
