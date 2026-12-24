using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using Microsoft.Win32;

namespace PrivacyScanner
{
    /// <summary>An entry from KnownApps.txt.</summary>
    public sealed class KnownApp
    {
        public string What;
        public Category Category;
        /// <summary>Why the app would normally need each permission. Missing means no obvious reason.</summary>
        public readonly Dictionary<Permission, string> Reasons = new Dictionary<Permission, string>();
    }

    public static class KnownApps
    {
        static readonly Lazy<Dictionary<string, KnownApp>> All = new Lazy<Dictionary<string, KnownApp>>(() =>
        {
            using (var r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("KnownApps.txt"), Encoding.UTF8))
                return Parse(r.ReadToEnd());
        });

        public static KnownApp Find(string id)
        {
            string key = PageParser.IsDesktopId(id) ? Path.GetFileName(id) : id.Substring(0, id.LastIndexOf('_') < 0 ? id.Length : id.LastIndexOf('_'));
            KnownApp app;
            return All.Value.TryGetValue(key, out app) ? app : null;
        }

        public static Dictionary<string, KnownApp> Parse(string text)
        {
            var apps = new Dictionary<string, KnownApp>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] != '#'))
            {
                string[] part = line.Split('|').Select(p => p.Trim()).ToArray();
                if (part.Length != 6) throw new FormatException("KnownApps.txt needs 6 parts: " + line);
                var app = new KnownApp { Category = (Category)Enum.Parse(typeof(Category), part[1]), What = part[2] };
                if (part[3].Length > 0) app.Reasons[Permission.Microphone] = part[3];
                if (part[4].Length > 0) app.Reasons[Permission.Camera] = part[4];
                if (part[5].Length > 0) app.Reasons[Permission.Location] = part[5];
                foreach (string name in part[0].Split(',')) apps.Add(name.Trim(), app);
            }
            return apps;
        }
    }

    public sealed class ProgramDetails
    {
        public string What, MadeBy, Where, Query;
        public KnownApp Known;
    }

    /// <summary>Works out what a program is from what's already on this PC. Never goes online.</summary>
    public static class ProgramInfo
    {
        sealed class Installed { public string Name, Folder; }
        static readonly Lazy<List<Installed>> Programs = new Lazy<List<Installed>>(ReadInstalled);

        public static ProgramDetails Describe(AppRow app)
        {
            var d = new ProgramDetails { Known = KnownApps.Find(app.Id) };
            if (d.Known != null) d.What = d.Known.What;
            if (app.IsDesktop) DescribeFile(app, d); else DescribePackage(app, d);
            return d;
        }

        static void DescribeFile(AppRow app, ProgramDetails d)
        {
            d.Where = app.Id;
            string file = Path.GetFileName(app.Id);
            if (!File.Exists(app.Id))
            {
                d.MadeBy = "Can't tell. The file is gone, so it was probably updated or uninstalled.";
                d.Query = SearchQuery(file, null);
                return;
            }
            FileVersionInfo v = FileVersionInfo.GetVersionInfo(app.Id);
            string company = (v.CompanyName ?? "").Trim(), signer = Signer(app.Id);
            if (IsPartOfWindows(app.Id)) d.MadeBy = "Microsoft. It's in the Windows folder.";
            else if (signer != null) d.MadeBy = signer.TrimEnd('.') + ". Its digital signature is valid.";
            else if (company.Length > 0) d.MadeBy = "It says " + company + ", but it isn't signed, so Windows can't confirm that.";
            else d.MadeBy = "Unknown. It isn't signed and doesn't name a maker.";
            d.Query = SearchQuery(file, company.Length > 0 ? company : signer);
        }

        static void DescribePackage(AppRow app, ProgramDetails d)
        {
            Package p = Package.Find(app.Id);
            d.MadeBy = p == null ? "Can't tell. It's no longer installed for you." : p.Publisher ?? "Not stated.";
            d.Where = p == null ? null : p.Folder;
            d.Query = SearchQuery(app.Name + " Windows app", p == null ? null : p.Publisher);
        }

        /// <summary>Only ever the file name and its maker. Never the folder, which can hold the user's name.</summary>
        public static string SearchQuery(string name, string maker) { return "what is " + name + (string.IsNullOrEmpty(maker) ? "" : " " + maker); }

        public static bool IsPartOfWindows(string id)
        {
            // PC makers put their own programs in the Windows folder too
            return id.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\", StringComparison.OrdinalIgnoreCase)
                && File.Exists(id) && (FileVersionInfo.GetVersionInfo(id).CompanyName ?? "").StartsWith("Microsoft");
        }

        public static string NameOf(string id)
        {
            if (!PageParser.IsDesktopId(id))
            {
                Package p = Package.Find(id);
                if (p != null && p.Name != null) return p.Name;
                if (id.StartsWith("windows.immersivecontrolpanel")) return "Windows Settings";
                return id.Substring(0, id.LastIndexOf('_')).Split('.').Last();
            }
            string description = File.Exists(id) ? (FileVersionInfo.GetVersionInfo(id).FileDescription ?? "").Trim() : "";
            return description.Length > 0 ? description : Path.GetFileNameWithoutExtension(id);
        }

        public static Category CategoryOf(AppRow app)
        {
            KnownApp known = KnownApps.Find(app.Id);
            return known != null ? known.Category : app.IsDesktop && IsPartOfWindows(app.Id) ? Category.Windows : Category.Unknown;
        }

        public static string OwnerOf(AppRow app)
        {
            if (!app.IsDesktop) return null;
            if (IsPartOfWindows(app.Id)) return "Windows";
            string[] folders = Path.GetDirectoryName(app.Id).Split('\\').Select(Plain).Where(f => f.Length > 3).ToArray();
            Installed owner = Programs.Value.FirstOrDefault(p => folders.Contains(Plain(p.Name)))
                ?? Programs.Value.Where(p => p.Folder != null && app.Id.StartsWith(p.Folder + "\\", StringComparison.OrdinalIgnoreCase)).OrderByDescending(p => p.Folder.Length).FirstOrDefault();
            return owner == null || SameThing(owner.Name, app.Name) ? null : Regex.Replace(owner.Name, @"\s*\(.*?\)|\s+v?\d+(\.\d+)+.*$", "").Trim();
        }

        public static bool SameThing(string a, string b)
        {
            string x = Plain(a), y = Plain(b);
            return x.Length == 0 || y.Length == 0 || x.Contains(y) || y.Contains(x);
        }

        // "Safe Exam Browser (x64)" and "SafeExamBrowser" are the same name
        static string Plain(string s) { return Regex.Replace(Regex.Replace(s, @"\(.*?\)|\d+(\.\d+)+", "").ToLowerInvariant(), "[^a-z0-9]", ""); }

        static List<Installed> ReadInstalled()
        {
            var found = new List<Installed>();
            foreach (RegistryKey hive in new[] { Registry.LocalMachine, Registry.CurrentUser })
                foreach (string root in new[] { @"Software\", @"Software\WOW6432Node\" })
                    using (RegistryKey key = hive.OpenSubKey(root + @"Microsoft\Windows\CurrentVersion\Uninstall"))
                    {
                        if (key == null) continue;
                        foreach (string name in key.GetSubKeyNames())
                            using (RegistryKey k = key.OpenSubKey(name))
                            {
                                string title = k == null ? null : k.GetValue("DisplayName") as string, folder = k == null ? null : k.GetValue("InstallLocation") as string;
                                if (string.IsNullOrWhiteSpace(title)) continue;
                                folder = (folder ?? "").Trim(' ', '"').TrimEnd('\\');
                                found.Add(new Installed { Name = title.Trim(), Folder = folder.Length > 3 ? folder : null });
                            }
                    }
            return found;
        }

        /// <summary>Who signed the file, or null if it has no valid signature of its own.</summary>
        static string Signer(string path)
        {
            if (!Trust.IsValid(path)) return null;
            try { using (var c = new X509Certificate2(X509Certificate.CreateFromSignedFile(path))) return c.GetNameInfo(X509NameType.SimpleName, false); }
            catch (CryptographicException) { return null; }
        }
    }

    /// <summary>An app installed as a Windows package.</summary>
    public sealed class Package
    {
        public string Name, Publisher, Folder, AppId;
        static readonly Dictionary<string, Package> Seen = new Dictionary<string, Package>();

        public static Package Find(string family)
        {
            lock (Seen)
            {
                Package p;
                if (!Seen.TryGetValue(family, out p)) Seen[family] = p = Load(family);
                return p;
            }
        }

        static Package Load(string family)
        {
            uint count = 0, length = 0;
            GetPackagesByPackageFamily(family, ref count, null, ref length, null);
            if (count == 0) return null;
            var names = new IntPtr[count];
            var buffer = new char[length];
            GCHandle pin = GCHandle.Alloc(buffer, GCHandleType.Pinned);
            try
            {
                if (GetPackagesByPackageFamily(family, ref count, names, ref length, buffer) != 0) return null;
                var path = new StringBuilder(1024);
                uint size = 1024;
                if (GetPackagePathByFullName(Marshal.PtrToStringUni(names[0]), ref size, path) != 0) return null;
                var xml = new XmlDocument { XmlResolver = null };
                xml.Load(Path.Combine(path.ToString(), "AppxManifest.xml"));
                XmlNode app = xml.SelectSingleNode("//*[local-name()='Application']/@Id");
                return new Package { Folder = path.ToString(), Name = Text(xml, "DisplayName"), Publisher = Text(xml, "PublisherDisplayName"), AppId = app == null ? null : family + "!" + app.Value };
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (XmlException) { return null; }
            finally { pin.Free(); }
        }

        static string Text(XmlDocument xml, string name)
        {
            XmlNode n = xml.SelectSingleNode("/*[local-name()='Package']/*[local-name()='Properties']/*[local-name()='" + name + "']");
            return n == null || n.InnerText.StartsWith("ms-resource:") || n.InnerText.Trim().Length == 0 ? null : n.InnerText.Trim();
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetPackagesByPackageFamily(string family, ref uint count, [Out] IntPtr[] names, ref uint length, [Out] char[] buffer);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetPackagePathByFullName(string name, ref uint length, StringBuilder path);
    }

    /// <summary>Asks Windows whether a file's signature is valid, using only what's on this PC.</summary>
    static class Trust
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct FileToCheck { public uint Size; [MarshalAs(UnmanagedType.LPWStr)] public string Path; public IntPtr Handle, Subject; }
        [StructLayout(LayoutKind.Sequential)] struct Request
        {
            public uint Size; public IntPtr Policy, Sip; public uint Ui, Revocation, Choice; public IntPtr File;
            public uint Action; public IntPtr State, Url; public uint Flags, Context; public IntPtr Settings;
        }
        [DllImport("wintrust.dll")] static extern int WinVerifyTrust(IntPtr window, ref Guid action, ref Request request);

        public static bool IsValid(string path)
        {
            var file = new FileToCheck { Size = (uint)Marshal.SizeOf(typeof(FileToCheck)), Path = path };
            IntPtr memory = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(FileToCheck)));
            Marshal.StructureToPtr(file, memory, false);
            try
            {
                var genericVerify = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
                var request = new Request { Size = (uint)Marshal.SizeOf(typeof(Request)), Ui = 2 /* none */, Choice = 1 /* file */, File = memory, Flags = 0x1010 /* no online checks */ };
                return WinVerifyTrust(new IntPtr(-1), ref genericVerify, ref request) == 0;
            }
            finally
            {
                Marshal.DestroyStructure(memory, typeof(FileToCheck));
                Marshal.FreeHGlobal(memory);
            }
        }
    }
}
