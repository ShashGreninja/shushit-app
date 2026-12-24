using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PrivacyScanner;

// Small self-contained test runner. "--live" scans this PC instead and prints what it finds.
static class ScannerTests
{
    const string Lrm = "\u200e";
    static int failed, passed;

    static void Check(string what, object expected, object actual)
    {
        if (Equals(expected, actual)) { passed++; return; }
        failed++;
        Console.WriteLine("FAIL  " + what + "\n      expected: " + (expected ?? "null") + "\n      actual:   " + (actual ?? "null"));
    }

    static CultureInfo Culture(string name, string date, string time)
    {
        var c = (CultureInfo)new CultureInfo(name).Clone();
        if (date != null) c.DateTimeFormat.ShortDatePattern = date;
        if (time != null) c.DateTimeFormat.LongTimePattern = time;
        return c;
    }

    static readonly CultureInfo India = Culture("en-IN", "dd-MM-yyyy", "HH:mm:ss");

    static string Used(string date, string time) { return "Last accessed " + Lrm + date.Replace("-", "-" + Lrm) + "  |  " + time; }

    static void AddStore(List<PageItem> page, string id, string name, bool on, string used)
    {
        page.Add(new PageItem(id + "_EntityItem", name, null));
        if (used != null) page.Add(new PageItem(id + "_SubDescriptionTextBlock", used, null));
        page.Add(new PageItem(id + "_ToggleSwitch", used == null ? name : name + " " + used, on));
    }

    static void AddDesktop(List<PageItem> page, string path, string name, string used)
    {
        page.Add(new PageItem(path + "_EntityItem", name + " " + used, null));
        if (used != null) page.Add(new PageItem(path + "_SubDescriptionTextBlock", used, null));
    }

    static List<PageItem> Page(Permission p, bool system, bool user, bool desktop)
    {
        return new List<PageItem> {
            new PageItem("SystemSettings_CapabilityAccess_" + p + "_SystemGlobal_EntityItem", "access", null),
            new PageItem(PageParser.SwitchId(p, "SystemGlobal"), "access", system),
            new PageItem(PageParser.SwitchId(p, "UserGlobal"), "apps", user),
            new PageItem(PageParser.SwitchId(p, "ClassicGlobal"), "desktop", desktop) };
    }

    static int Main(string[] args)
    {
        if (args.Contains("--live")) return Live();

        // A normal page
        var page = Page(Permission.Microphone, true, true, true);
        AddStore(page, "Contoso.Recorder_8wekyb3d8bbwe", "Recorder", true, Used("20-12-2026", "19:20:06"));
        AddStore(page, "Contoso.Chat_1a2b3c4d5e6f7", "Chat", true, null);
        AddStore(page, "Contoso.News_8wekyb3d8bbwe", "News", false, null);
        AddDesktop(page, @"C:\Program Files\Browser\browser.exe", "Browser", Used("22-12-2026", "23:28:27"));
        page.Add(new PageItem("SystemSettings_CapabilityAccess_Camera_RelatedSettings_Devices_ButtonEntityItem", "Camera device settings", null));
        var r = PageParser.Parse(Permission.Microphone, page, India);
        Check("only real apps are listed", 4, r.Apps.Count);
        Check("newest use comes first", "Browser", r.Apps[0].Name);
        Check("the time is removed from desktop names", "Browser", r.Desktop.Single().Name);
        Check("desktop programs have no switch of their own", null, r.Desktop.Single().On);
        Check("time is read", new DateTime(2026, 12, 22, 23, 28, 27), r.Apps[0].LastUsed);
        Check("used count", 2, r.UsedCount);
        Check("on but never used", 1, r.OnButUnusedCount);
        Check("switched off", "News", r.StoreOff.Single().Name);
        Check("apps allowed", true, r.AppsAllowed);
        Check("desktop allowed", true, r.DesktopAllowed);

        // Two versions of one program become one entry with the newest time, whichever comes first
        foreach (bool newestFirst in new[] { true, false })
        {
            page = Page(Permission.Microphone, true, true, true);
            var versions = new[] { Tuple.Create(@"C:\Apps\Flow\app-1.6.1959\Flow.exe", "16:57:17"), Tuple.Create(@"C:\Apps\Flow\app-1.6.1882\Flow.exe", "15:48:14") };
            foreach (var v in newestFirst ? versions : versions.Reverse()) AddDesktop(page, v.Item1, "Flow", Used("24-12-2026", v.Item2));
            r = PageParser.Parse(Permission.Microphone, page, India);
            Check("versions are merged", 1, r.Apps.Count);
            Check("newest version wins", new DateTime(2026, 12, 24, 16, 57, 17), r.Apps[0].LastUsed);
        }

        // Same name in different places stays separate
        page = Page(Permission.Camera, true, true, true);
        AddDesktop(page, @"C:\A\tool.exe", "Tool", Used("01-12-2026", "10:00:00"));
        AddDesktop(page, @"D:\B\tool.exe", "Tool", Used("02-12-2026", "10:00:00"));
        Check("different programs with one name stay apart", 2, PageParser.Parse(Permission.Camera, page, India).Apps.Count);

        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        Check("Windows' own programs are recognised", true, new AppUse { IsDesktop = true, Id = windows + @"\System32\dllhost.exe" }.IsPartOfWindows);
        Check("a folder that only starts the same is not Windows", false, new AppUse { IsDesktop = true, Id = windows + @"Tools\x.exe" }.IsPartOfWindows);

        // A program listed without a time
        page = Page(Permission.Camera, true, true, true);
        AddDesktop(page, @"C:\Apps\Flow\Flow.exe", "Flow", null);
        r = PageParser.Parse(Permission.Camera, page, India);
        Check("no time means no recorded use", false, r.Apps[0].HasBeenUsed);
        Check("trailing space is trimmed", "Flow", r.Apps[0].Name);

        // Master switches
        Check("desktop off when apps are off", false, PageParser.Parse(Permission.Camera, Page(Permission.Camera, true, false, true), India).DesktopAllowed);
        Check("everything off when the PC switch is off", false, PageParser.Parse(Permission.Camera, Page(Permission.Camera, false, true, true), India).AppsAllowed);
        page = Page(Permission.Location, true, true, true);
        page[1] = new PageItem(PageParser.SwitchId(Permission.Location, "SystemGlobal"), "Location services", null);
        page.Add(new PageItem("DialogToggle", "Location services", true));
        Check("location keeps its main switch in a different place", true, PageParser.Parse(Permission.Location, page, India).AppsAllowed);

        // Dates in other regions and languages
        var expected = new DateTime(2026, 12, 4, 15, 5, 9);
        Check("US", expected, PageParser.ParseTime("Last accessed 12/4/2026  |  3:05:09 PM", Culture("en-US", null, null)));
        Check("German", expected, PageParser.ParseTime("Letzter Zugriff 04.12.2026  |  15:05:09", Culture("de-DE", null, null)));
        Check("Japanese, text after the date", expected, PageParser.ParseTime("2026/12/04 に最終アクセス  |  15:05:09", Culture("ja-JP", null, null)));
        Check("day and month are not swapped", new DateTime(2026, 4, 12, 15, 5, 9), PageParser.ParseTime("Last accessed 12-04-2026  |  15:05:09", India));
        Check("unknown text gives no time", null, PageParser.ParseTime("Currently in use", India));

        // Wording
        var now = new DateTime(2026, 12, 24, 18, 0, 0);
        Func<DateTime, string> when = t => Wording.When(new AppUse { LastUsed = t, LastUsedText = "x" }, now, India);
        Check("today", "Today, " + new DateTime(2026, 12, 24, 9, 5, 0).ToString("t", India), when(new DateTime(2026, 12, 24, 9, 5, 0)));
        Check("late last night is yesterday", true, when(new DateTime(2026, 12, 23, 23, 59, 0)).StartsWith("Yesterday"));
        Check("this week", "6 days ago", when(new DateTime(2026, 12, 18, 9, 0, 0)));
        Check("older", "12 Nov", when(new DateTime(2026, 11, 12, 9, 0, 0)));
        Check("last year", "12 Nov 2025", when(new DateTime(2025, 11, 12, 9, 0, 0)));
        Check("never", "No use recorded", Wording.When(new AppUse(), now, India));
        Check("unreadable time shows what Windows said", "Currently in use", Wording.When(new AppUse { LastUsedText = "Currently in use" }, now, India));

        Console.WriteLine(passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }

    static int Live()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        List<PermissionReport> all;
        try { all = SettingsReader.ReadAll(null); }
        catch (ScanException e) { Console.WriteLine("STOPPED  " + e.Message); return 2; }
        double seconds = clock.Elapsed.TotalSeconds;
        foreach (PermissionReport r in all)
        {
            Console.WriteLine(r.Permission + " | apps allowed: " + r.AppsAllowed + " | desktop allowed: " + r.DesktopAllowed + " | used by " + r.UsedCount);
            foreach (AppUse a in r.Apps)
                Console.WriteLine("  " + (a.IsDesktop ? "desktop" : a.On == true ? "on     " : "off    ") + " " + a.Name + " | " + (a.LastUsed.HasValue ? a.LastUsed.Value.ToString("yyyy-MM-dd HH:mm:ss") : a.LastUsedText ?? "-"));
        }
        Console.WriteLine("took " + seconds.ToString("0.0") + " s, Settings visible for " + Math.Round(HiddenSettings.VisibleMs) + " ms, left open: " + HiddenSettings.IsOpen());
        return 0;
    }
}
