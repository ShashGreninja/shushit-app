using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace PrivacyScanner
{
    public enum Period { Week, Month, Year, All }

    /// <summary>One app's record for one permission.</summary>
    public sealed class Use
    {
        public DateTime? Last;
        /// <summary>What Windows said when it gave no readable time, such as "Currently in use".</summary>
        public string Text;
        public bool? On;

        public bool Happened { get { return Last != null || Text != null; } }
        public bool Since(DateTime cutoff) { return Last == null ? Text != null : Last >= cutoff; }
    }

    public sealed class AppRow
    {
        public string Name, Id;
        public bool IsDesktop;
        /// <summary>The installed program this one is a piece of, if that isn't clear from its name.</summary>
        public string Owner;
        public Category Category = Category.Unknown;
        public readonly Dictionary<Permission, Use> Uses = new Dictionary<Permission, Use>();

        public DateTime Newest { get { return Uses.Values.Max(u => u.Last ?? (u.Text != null ? DateTime.MaxValue : DateTime.MinValue)); } }
        public bool UsedSince(DateTime cutoff) { return Uses.Values.Any(u => u.Since(cutoff)); }
    }

    public sealed class PastUse
    {
        public Permission Permission;
        public string Id;
        public DateTime When;
    }

    /// <summary>Joins the three Settings pages and Windows' older records into one row per app.</summary>
    public static class AppTable
    {
        public static List<AppRow> Build(IEnumerable<PermissionReport> reports, IEnumerable<PastUse> older, Func<string, string> nameOf)
        {
            var rows = new Dictionary<string, AppRow>(StringComparer.OrdinalIgnoreCase);
            var newestPath = new Dictionary<AppRow, DateTime>();
            foreach (PermissionReport report in reports)
                foreach (AppUse app in report.Apps)
                {
                    AppRow row = RowFor(rows, app.Id, app.IsDesktop, app.Name);
                    row.Uses[report.Permission] = new Use { Last = app.LastUsed, Text = app.LastUsed == null ? app.LastUsedText : null, On = app.IsDesktop ? report.DesktopAllowed : app.On };
                    KeepNewestPath(newestPath, row, app.Id, app.LastUsed ?? DateTime.MinValue);
                }
            foreach (PastUse past in older)
            {
                bool desktop = PageParser.IsDesktopId(past.Id);
                AppRow row = RowFor(rows, past.Id, desktop, null);
                if (row.Name == null) row.Name = nameOf(past.Id);
                Use use;
                if (!row.Uses.TryGetValue(past.Permission, out use)) row.Uses[past.Permission] = use = new Use();
                if (use.Text == null && (use.Last == null || past.When > use.Last)) use.Last = past.When;
                KeepNewestPath(newestPath, row, past.Id, past.When);
            }
            return rows.Values.OrderByDescending(r => r.Newest).ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public static DateTime Cutoff(Period period, DateTime now)
        {
            switch (period)
            {
                case Period.Week: return now.AddDays(-7);
                case Period.Month: return now.AddDays(-30);
                case Period.Year: return now.AddYears(-1);
                default: return DateTime.MinValue;
            }
        }

        public static DateTime? Oldest(IEnumerable<AppRow> rows)
        {
            return rows.SelectMany(r => r.Uses.Values).Where(u => u.Last != null).Select(u => u.Last).Min();
        }

        static AppRow RowFor(Dictionary<string, AppRow> rows, string id, bool desktop, string name)
        {
            string key = desktop ? PageParser.WithoutVersions(id) : id;
            AppRow row;
            if (!rows.TryGetValue(key, out row)) rows[key] = row = new AppRow { Id = id, IsDesktop = desktop };
            if (row.Name == null) row.Name = name;
            return row;
        }

        static void KeepNewestPath(Dictionary<AppRow, DateTime> newest, AppRow row, string id, DateTime when)
        {
            DateTime seen;
            if (newest.TryGetValue(row, out seen) && seen >= when) return;
            newest[row] = when;
            row.Id = id;
        }
    }

    /// <summary>
    /// The records Windows kept in the registry. Some versions stopped updating them in October 2026,
    /// but they still hold older uses that the Settings pages have dropped.
    /// </summary>
    public static class OlderRecords
    {
        const string Store = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\";

        public static List<PastUse> Read()
        {
            var found = new List<PastUse>();
            foreach (RegistryKey hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
                foreach (Permission p in Enum.GetValues(typeof(Permission)))
                {
                    string root = Store + (p == Permission.Camera ? "webcam" : p.ToString().ToLowerInvariant());
                    Read(hive, root, p, found);
                    Read(hive, root + @"\NonPackaged", p, found);
                }
            return found;
        }

        static void Read(RegistryKey hive, string path, Permission permission, List<PastUse> found)
        {
            using (RegistryKey key = hive.OpenSubKey(path))
            {
                if (key == null) return;
                foreach (string name in key.GetSubKeyNames())
                    using (RegistryKey app = key.OpenSubKey(name))
                    {
                        object start = app == null ? null : app.GetValue("LastUsedTimeStart");
                        if (!(start is long) || (long)start <= 0) continue;
                        found.Add(new PastUse { Permission = permission, Id = name.Replace('#', '\\'), When = DateTime.FromFileTime((long)start) });
                    }
            }
        }
    }
}
