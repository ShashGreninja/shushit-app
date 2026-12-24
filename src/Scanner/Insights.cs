using System;
using System.Collections.Generic;
using System.Linq;

namespace PrivacyScanner
{
    /// <summary>One app's latest use of one permission.</summary>
    public sealed class LastUse
    {
        public AppRow App;
        public Permission Permission;
        public DateTime When;
        public override string ToString() { return App.Name + ", " + Permission.ToString().ToLowerInvariant(); }
    }

    public sealed class Bucket
    {
        public DateTime Start;
        public bool IsMonth;
        public readonly List<LastUse> Uses = new List<LastUse>();
    }

    /// <summary>
    /// The numbers behind the overview's charts. Windows keeps only the latest use for each app and
    /// permission, so that is all these count: they never stand for every use.
    /// </summary>
    public static class Insights
    {
        public const int HoursPerBlock = 3;

        public static List<LastUse> Uses(IEnumerable<AppRow> rows, DateTime cutoff, DateTime now)
        {
            return rows.SelectMany(r => r.Uses.Where(u => u.Value.Since(cutoff)).Select(u => new LastUse { App = r, Permission = u.Key, When = u.Value.Last ?? now })).OrderByDescending(u => u.When).ToList();
        }

        /// <summary>Days for a short stretch and months for a long one, starting no earlier than the oldest record.</summary>
        public static List<Bucket> Timeline(List<LastUse> uses, DateTime cutoff, DateTime now)
        {
            DateTime oldest = uses.Count == 0 ? now.AddDays(-7) : uses.Min(u => u.When);
            // A week or a month is always shown whole. Before the oldest record, a longer stretch would only look empty.
            DateTime start = (now - cutoff).TotalDays <= 31 ? cutoff.Date : oldest.Date;
            bool months = (now.Date - start).TotalDays > 45;
            if (months) start = new DateTime(start.Year, start.Month, 1);
            else if ((now.Date - start).TotalDays < 7) start = now.Date.AddDays(-7);
            var buckets = new List<Bucket>();
            for (DateTime at = start; at <= now; at = months ? at.AddMonths(1) : at.AddDays(1)) buckets.Add(new Bucket { Start = at, IsMonth = months });
            foreach (LastUse use in uses)
            {
                Bucket home = buckets.LastOrDefault(b => b.Start <= use.When);
                if (home != null) home.Uses.Add(use);
            }
            return buckets;
        }

        /// <summary>Uses by time of day (rows) and day of the week (columns, starting on the given day).</summary>
        public static List<LastUse>[,] Week(IEnumerable<LastUse> uses, DayOfWeek first)
        {
            var cells = new List<LastUse>[24 / HoursPerBlock, 7];
            for (int row = 0; row < cells.GetLength(0); row++) for (int day = 0; day < 7; day++) cells[row, day] = new List<LastUse>();
            foreach (LastUse use in uses) cells[use.When.Hour / HoursPerBlock, ((int)use.When.DayOfWeek - (int)first + 7) % 7].Add(use);
            return cells;
        }

        /// <summary>How many uses fell in the day (06 to 18), evening (18 to 24) and night (0 to 6).</summary>
        public static int[] DayParts(IEnumerable<LastUse> uses)
        {
            var parts = new int[3];
            foreach (LastUse use in uses) parts[use.When.Hour < 6 ? 2 : use.When.Hour < 18 ? 0 : 1]++;
            return parts;
        }

        /// <summary>Whole percentages that always add up to 100.</summary>
        public static int[] Percentages(int[] counts)
        {
            int total = counts.Sum();
            if (total == 0) return new int[counts.Length];
            int[] whole = counts.Select(c => c * 100 / total).ToArray();
            foreach (int i in Enumerable.Range(0, counts.Length).OrderByDescending(i => counts[i] * 100 % total).Take(100 - whole.Sum())) whole[i]++;
            return whole;
        }

        /// <summary>Apps by kind, most common first. Unrecognised apps come last, and small kinds are joined into one with no category.</summary>
        public static List<KeyValuePair<Category?, int>> Kinds(IEnumerable<AppRow> apps, int most)
        {
            List<KeyValuePair<Category?, int>> all = apps.GroupBy(a => a.Category).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Select(g => new KeyValuePair<Category?, int>(g.Key, g.Count())).ToList();
            List<KeyValuePair<Category?, int>> known = all.Where(k => k.Key != Category.Unknown).ToList(), unknown = all.Where(k => k.Key == Category.Unknown).ToList();
            int room = most - unknown.Count;
            if (known.Count > room)
            {
                int rest = known.Skip(room - 1).Sum(k => k.Value);
                known = known.Take(room - 1).ToList();
                known.Add(new KeyValuePair<Category?, int>(null, rest));
            }
            return known.Concat(unknown).ToList();
        }
    }
}
