using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Shushit
{
    public enum Permission { Microphone, Camera, Location, Screen }

    /// <summary>One element read from a Settings page.</summary>
    public sealed class PageItem
    {
        public string Id;
        public string Name;
        public bool? On;

        public PageItem(string id, string name, bool? on) { Id = id ?? ""; Name = name ?? ""; On = on; }
    }

    public sealed class AppUse
    {
        public string Name;
        public string Id;
        public bool IsDesktop;
        /// <summary>The app's own switch. Always null for desktop programs, which share one.</summary>
        public bool? On;
        public DateTime? LastUsed;
        /// <summary>What Windows showed, kept for dates that could not be understood.</summary>
        public string LastUsedText;

        public bool HasBeenUsed { get { return LastUsedText != null; } }
    }

    public sealed class PermissionReport
    {
        public Permission Permission;
        /// <summary>What Windows calls the page this came from. The screen has two.</summary>
        public string Page;
        /// <summary>Whether the permission is on for the PC and for this user.</summary>
        public bool AppsAllowed;
        /// <summary>The one switch shared by every desktop program.</summary>
        public bool DesktopAllowed;
        public List<AppUse> Apps = new List<AppUse>();

        public IEnumerable<AppUse> Desktop { get { return Apps.Where(a => a.IsDesktop); } }
        public int UsedCount { get { return Apps.Count(a => a.HasBeenUsed); } }
    }

    /// <summary>Turns the raw elements of a Settings page into a report. Relies on element IDs, never on English text.</summary>
    public static class PageParser
    {
        const string Item = "_EntityItem", Switch = "_ToggleSwitch", Detail = "_SubDescriptionTextBlock";
        static readonly Regex StoreId = new Regex(@"^[A-Za-z0-9.\-]+_[a-z0-9]{13}$");
        static readonly Regex DesktopId = new Regex(@"^([A-Za-z]:|\\)\\");
        static readonly Regex VersionFolder = new Regex(@"^(app-|v)?\d+(\.\d+)+$", RegexOptions.IgnoreCase);

        /// <summary>The ID of a main switch. "page" is Windows' own name for it, which is usually the permission's.</summary>
        public static string SwitchId(string page, string scope) { return "SystemSettings_CapabilityAccess_" + page + "_" + scope + Switch; }
        public static string SwitchId(Permission p, string scope) { return SwitchId(p.ToString(), scope); }

        public static string AppSwitchId(string id) { return id + Switch; }
        public static bool IsStoreId(string id) { return StoreId.IsMatch(id); }

        public static bool IsApp(PageItem i) { return AppId(i.Id, Item) != null; }

        public static PermissionReport Parse(Permission permission, IList<PageItem> items, CultureInfo culture, string page = null)
        {
            page = page ?? permission.ToString();
            var report = new PermissionReport { Permission = permission, Page = page };
            bool system = SwitchState(items, SwitchId(page, "SystemGlobal")) ?? SwitchState(items, "DialogToggle") ?? false;
            report.AppsAllowed = system && (SwitchState(items, SwitchId(page, "UserGlobal")) ?? false);
            report.DesktopAllowed = report.AppsAllowed && (SwitchState(items, SwitchId(page, "ClassicGlobal")) ?? false);

            var found = new Dictionary<string, AppUse>(StringComparer.OrdinalIgnoreCase);
            foreach (PageItem item in items)
            {
                string id = AppId(item.Id, Item);
                if (id == null) continue;
                PageItem detail = items.FirstOrDefault(i => i.Id == id + Detail && i.Name.Trim().Length > 0);
                var app = new AppUse { Id = id, IsDesktop = DesktopId.IsMatch(id) };
                app.Name = CleanName(item.Name, detail == null ? null : detail.Name, id);
                if (!app.IsDesktop) app.On = SwitchState(items, id + Switch);
                if (detail != null)
                {
                    app.LastUsedText = Clean(detail.Name);
                    app.LastUsed = ParseTime(detail.Name, culture);
                }
                string key = app.IsDesktop ? WithoutVersions(id) : id;
                AppUse other;
                if (!found.TryGetValue(key, out other) || IsNewer(app, other)) found[key] = app;
            }
            report.Apps = found.Values
                .OrderByDescending(a => a.HasBeenUsed)
                .ThenByDescending(a => a.LastUsed ?? DateTime.MinValue)
                .ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            return report;
        }

        /// <summary>Reads "Last accessed 24-12-2026  |  16:57:17", in whatever language and date order Windows uses.</summary>
        public static DateTime? ParseTime(string text, CultureInfo culture)
        {
            string[] halves = Clean(text).Split('|');
            if (halves.Length != 2) return null;
            Match date = Regex.Match(halves[0], @"\d.*\d");
            if (!date.Success) return null;
            foreach (string candidate in new[] { halves[0].Substring(date.Index).Trim(), date.Value })
            {
                DateTime value;
                if (DateTime.TryParse(candidate + " " + halves[1].Trim(), culture, DateTimeStyles.None, out value)) return value;
            }
            return null;
        }

        static bool IsNewer(AppUse a, AppUse b)
        {
            if (a.HasBeenUsed != b.HasBeenUsed) return a.HasBeenUsed;
            return (a.LastUsed ?? DateTime.MinValue) > (b.LastUsed ?? DateTime.MinValue);
        }

        static string AppId(string id, string suffix)
        {
            if (!id.EndsWith(suffix, StringComparison.Ordinal)) return null;
            string core = id.Substring(0, id.Length - suffix.Length);
            return StoreId.IsMatch(core) || DesktopId.IsMatch(core) ? core : null;
        }

        static bool? SwitchState(IEnumerable<PageItem> items, string id)
        {
            PageItem item = items.FirstOrDefault(i => i.Id == id && i.On != null);
            return item == null ? null : item.On;
        }

        // Desktop entries repeat the "last accessed" text inside their name
        static string CleanName(string name, string detail, string id)
        {
            string n = Clean(name);
            if (detail != null && n.EndsWith(Clean(detail), StringComparison.Ordinal)) n = n.Substring(0, n.Length - Clean(detail).Length).Trim();
            return n.Length > 0 ? n : Path.GetFileNameWithoutExtension(id);
        }

        public static bool IsDesktopId(string id) { return DesktopId.IsMatch(id); }

        /// <summary>The same for every version of a program that installs each one in its own folder.</summary>
        public static string WithoutVersions(string path)
        {
            return string.Join("\\", path.Split('\\').Select(p => VersionFolder.IsMatch(p) ? "*" : p));
        }

        // Windows puts invisible text-direction marks between the parts of a date
        static string Clean(string s) { return Regex.Replace(s, "[\u200e\u200f\u202a-\u202e]", "").Trim(); }
    }

    public static class Wording
    {
        public static string When(Use use, DateTime now, CultureInfo culture)
        {
            if (use.Last == null) return use.Text ?? "";
            DateTime t = use.Last.Value;
            int days = (now.Date - t.Date).Days;
            if (days == 0) return "Today, " + t.ToString("t", culture);
            if (days == 1) return "Yesterday, " + t.ToString("t", culture);
            if (days > 1 && days < 7) return days + " days ago";
            return t.ToString(t.Year == now.Year ? "d MMM" : "d MMM yyyy", culture);
        }

        public static string List(IList<string> names)
        {
            return names.Count < 2 ? string.Concat(names) : string.Join(", ", names.Take(names.Count - 1)) + " and " + names.Last();
        }

        public static string Count(int n, string one, string many) { return n + " " + (n == 1 ? one : many); }
    }
}
