using System.Diagnostics;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.IO;
using Shushit;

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

    static AppRow App(string name, Category kind, Permission p, DateTime? last)
    {
        var app = new AppRow { Id = name, Name = name, Category = kind };
        app.Uses[p] = new Use { Last = last, Text = last == null ? "Currently in use" : null };
        return app;
    }

    static void ChartNumbers()
    {
        var now = new DateTime(2026, 12, 24, 18, 30, 0); // a Thursday
        DateTime week = AppTable.Cutoff(Period.Week, now);
        var rows = new List<AppRow> {
            App("A", Category.Browser, Permission.Microphone, now.AddMinutes(-10)),
            App("B", Category.Browser, Permission.Camera, new DateTime(2026, 12, 20, 2, 0, 0)),
            App("C", Category.Unknown, Permission.Location, new DateTime(2026, 12, 17, 19, 0, 0)),
            App("Too old", Category.Game, Permission.Microphone, new DateTime(2026, 12, 17, 18, 0, 0)),
            App("Now", Category.Calls, Permission.Microphone, null) };
        List<LastUse> uses = Insights.Uses(rows, week, now);
        Check("uses in the week", "Now, microphone|A, microphone|B, camera|C, location", string.Join("|", uses));
        Check("nothing used", 0, Insights.Uses(new AppRow[0], week, now).Count);

        List<Bucket> days = Insights.Timeline(uses, week, now);
        Check("a week shows every day it touches", "1,0,0,1,0,0,0,2", string.Join(",", days.Select(b => b.Uses.Count)));
        Check("days start at midnight", new DateTime(2026, 12, 17), days[0].Start);
        List<LastUse> all = Insights.Uses(rows.Concat(new[] { App("Old", Category.Game, Permission.Camera, new DateTime(2026, 7, 15)) }), DateTime.MinValue, now);
        List<Bucket> months = Insights.Timeline(all, DateTime.MinValue, now);
        Check("a long stretch goes by month from the oldest record", "1,0,0,0,0,5", string.Join(",", months.Select(b => b.Uses.Count)));
        Check("a long stretch with only recent uses stays in days", false, Insights.Timeline(uses, DateTime.MinValue, now)[0].IsMonth);
        Check("no use still draws a week, as many days as the week view", 8, Insights.Timeline(new List<LastUse>(), DateTime.MinValue, now).Count);
        Check("a month with nothing used", 31, Insights.Timeline(new List<LastUse>(), AppTable.Cutoff(Period.Month, now), now).Count);

        List<LastUse>[,] cells = Insights.Week(uses, DayOfWeek.Monday);
        Check("Thursday evening", 3, cells[6, 3].Count);
        Check("Sunday night comes last in a week from Monday", 1, cells[0, 6].Count);
        Check("Sunday comes first in a week from Sunday", 1, Insights.Week(uses, DayOfWeek.Sunday)[0, 0].Count);
        Check("every use has one cell", uses.Count, cells.Cast<List<LastUse>>().Sum(c => c.Count));

        Check("day, evening, night", "0,3,1", string.Join(",", Insights.DayParts(uses)));
        Check("percentages add up", "34,33,33", string.Join(",", Insights.Percentages(new[] { 1, 1, 1 })));
        Check("percentages of nothing", "0,0", string.Join(",", Insights.Percentages(new[] { 0, 0 })));

        Check("kinds, unrecognised last", "Browser 2,Calls 1,Game 1,Unknown 1", string.Join(",", Insights.Kinds(rows, 5).Select(k => k.Key + " " + k.Value)));
        Check("small kinds are joined", "Browser 2, 2,Unknown 1", string.Join(",", Insights.Kinds(rows, 3).Select(k => k.Key + " " + k.Value)));

        Check("the new look is dark to start with", Theme.Dark, new Settings().Theme);
        Check("an old default follows the new look", Theme.Dark, Settings.Parse("theme=Windows").Theme);
        Check("an old choice is kept", Theme.Light, Settings.Parse("theme=Light").Theme);
        Check("following Windows can be chosen", Theme.Windows, Settings.Parse("look=Windows").Theme);
    }

    static int Main(string[] args)
    {
        if (args.Contains("--live")) return Live();
        if (args.Contains("--look")) return Look();
        if (args.Contains("--press")) return Press();
        if (args.Length == 4 && args[0] == "--link" && args[1] == "file") { File.WriteAllText(Path.Combine(args[2], "browser.json"), Link.Manifest(args[3])); return 0; }
        if (args.Length == 4 && args[0] == "--link") { if (args[1] == "on") Link.TurnOn(args[2], args[3]); else Link.TurnOff(args[2]); Console.WriteLine("link: " + Link.IsOn(args[2])); return 0; }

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
        Check("switched off", false, r.Apps.Single(a => a.Name == "News").On);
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
        Check("Windows' own programs are recognised", true, ProgramInfo.IsPartOfWindows(windows + @"\System32\dllhost.exe"));
        Check("a folder that only starts the same is not Windows", false, ProgramInfo.IsPartOfWindows(windows + @"Tools\x.exe"));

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
        Func<DateTime, string> when = t => Wording.When(new Use { Last = t }, now, India);
        Check("today", "Today, " + new DateTime(2026, 12, 24, 9, 5, 0).ToString("t", India), when(new DateTime(2026, 12, 24, 9, 5, 0)));
        Check("late last night is yesterday", true, when(new DateTime(2026, 12, 23, 23, 59, 0)).StartsWith("Yesterday"));
        Check("this week", "6 days ago", when(new DateTime(2026, 12, 18, 9, 0, 0)));
        Check("older", "12 Nov", when(new DateTime(2026, 11, 12, 9, 0, 0)));
        Check("last year", "12 Nov 2025", when(new DateTime(2025, 11, 12, 9, 0, 0)));
        Check("unreadable time shows what Windows said", "Currently in use", Wording.When(new Use { Text = "Currently in use" }, now, India));

        // One row per app, across permissions and older records
        var mic = Page(Permission.Microphone, true, true, true);
        AddDesktop(mic, @"C:\Apps\Flow\app-2.0.1\Flow.exe", "Flow", Used("20-12-2026", "10:00:00"));
        AddStore(mic, "Contoso.Chat_1a2b3c4d5e6f7", "Chat", true, null);
        var cam = Page(Permission.Camera, true, true, false);
        AddDesktop(cam, @"C:\Apps\Flow\app-1.0.0\Flow.exe", "Flow", Used("01-12-2026", "10:00:00"));
        var older = new[] {
            new PastUse { Permission = Permission.Microphone, Id = @"C:\Apps\Flow\app-1.0.0\Flow.exe", When = new DateTime(2026, 8, 1) },
            new PastUse { Permission = Permission.Location, Id = @"C:\Apps\Flow\app-1.0.0\Flow.exe", When = new DateTime(2026, 7, 14) },
            new PastUse { Permission = Permission.Microphone, Id = @"C:\Old\gone.exe", When = new DateTime(2025, 11, 1) } };
        List<AppRow> rows = AppTable.Build(new[] { PageParser.Parse(Permission.Microphone, mic, India), PageParser.Parse(Permission.Camera, cam, India) }, older, id => "name of " + System.IO.Path.GetFileName(id));
        AppRow flow = rows[0];
        Check("versions and permissions share a row", 3, rows.Count);
        Check("an older record never replaces a newer time", new DateTime(2026, 12, 20, 10, 0, 0), flow.Uses[Permission.Microphone].Last);
        Check("an older record fills a gap", new DateTime(2026, 7, 14), flow.Uses[Permission.Location].Last);
        Check("the row points at the version used last", @"C:\Apps\Flow\app-2.0.1\Flow.exe", flow.Id);
        Check("the shared switch is kept per permission", false, flow.Uses[Permission.Camera].On);
        Check("apps only in older records get a name", "name of gone.exe", rows.Single(x => x.Id == @"C:\Old\gone.exe").Name);
        Check("oldest record", new DateTime(2025, 11, 1), AppTable.Oldest(rows));

        // Periods
        Func<Period, int> used = p => rows.Count(x => x.UsedSince(AppTable.Cutoff(p, now)));
        Check("week", 1, used(Period.Week));
        Check("month", 1, used(Period.Month));
        Check("year leaves out what is older", 1, used(Period.Year));
        Check("all time", 2, used(Period.All));
        Check("in use now counts for every period", true, new Use { Text = "Currently in use" }.Since(AppTable.Cutoff(Period.Week, now)));
        Check("exactly a week ago still counts", true, new Use { Last = now.AddDays(-7) }.Since(AppTable.Cutoff(Period.Week, now)));

        // Rules and settings
        var s = new Settings();
        Check("starts on Balanced", Preset.Balanced, s.Preset);
        DateTime week = AppTable.Cutoff(Period.Week, now);
        flow.Category = Category.Unknown;
        Check("an unknown app is pointed out", true, s.IsWorthALook(flow, Permission.Microphone, week));
        Check("not for use outside the period", false, s.IsWorthALook(flow, Permission.Location, week));
        flow.Category = Category.Recording;
        Check("an expected use is not pointed out", false, s.IsWorthALook(flow, Permission.Microphone, week));
        s.Expect(Category.Recording, Permission.Microphone, false);
        Check("changing one rule makes it Custom", Preset.Custom, s.Preset);
        Check("and takes effect", true, s.IsWorthALook(flow, Permission.Microphone, week));
        AppRule own = s.AddRule(@"C:\Apps\Flow\app-1.0.0\Flow.exe", "Flow | beta", Category.Recording);
        Check("a new app rule changes nothing yet", true, s.IsWorthALook(flow, Permission.Microphone, week));
        own.Expected.Add(Permission.Microphone);
        Check("an app rule wins over its kind, and survives an update", false, s.IsWorthALook(flow, Permission.Microphone, week));
        s.Use(Preset.Strict);
        Check("changing the preset keeps app rules", false, s.IsWorthALook(flow, Permission.Microphone, week));
        s.Expect(Category.Recording, Permission.Microphone, false);
        s.Period = Period.Year; s.Theme = Theme.Dark; s.ScanOnOpen = false; s.CloseWindowsSettings = false;
        Settings copy = Settings.Parse(s.ToText());
        Check("every setting survives saving", s.ToText(), copy.ToText());
        Check("including custom rules", false, copy.Expects(Category.Recording, Permission.Microphone));
        Check("app rules survive saving", "Flow | beta", copy.RuleFor(@"C:\Apps\Flow\app-9.9.9\Flow.exe").Name);
        s.RemoveRule(@"C:\Apps\Flow\app-3.0.0\Flow.exe");
        Check("removing it brings back the rule for its kind", true, s.IsWorthALook(flow, Permission.Microphone, week));
        s.Use(Preset.Strict);
        Check("picking a preset replaces custom rules", Preset.Strict, Settings.Parse(s.ToText()).Preset);
        Settings damaged = Settings.Parse("period=99\npreset=\nrule.Nope=m\ngarbage\ntheme=Purple\nscanOnOpen=maybe\napp=\napp=mc\napp=m||x");
        Check("a damaged file gives the defaults", new Settings().ToText(), damaged.ToText());

        Settings old = Settings.Parse("preset=Balanced\nfine=Location " + windows + @"\System32\dllhost.exe" + "\nfine=\nfine=Location\nfine=Nope x\nfine=Camera nonsense");
        Check("an old This is fine becomes an app rule", "COM Surrogate", old.AppRules.Single().Name);
        Check("that expects what was fine", true, old.AppRules.Single().Expected.Contains(Permission.Location));

        // Screen capture has two pages, and Windows has its own name for each
        Func<string, bool, List<PageItem>> capture = (name, on) => new List<PageItem> {
            new PageItem(PageParser.SwitchId(name, "SystemGlobal"), "access", true), new PageItem(PageParser.SwitchId(name, "UserGlobal"), "apps", on), new PageItem(PageParser.SwitchId(name, "ClassicGlobal"), "desktop", true) };
        var border = capture("GraphicsCaptureWithoutBorder", true);
        AddStore(border, "Contoso.Snip_8wekyb3d8bbwe", "Snip", true, Used("24-12-2026", "10:00:00"));
        AddStore(border, "Contoso.Chat_1a2b3c4d5e6f7", "Chat", false, Used("07-12-2026", "03:32:23"));
        AddDesktop(border, @"C:\Apps\notes.exe", "Notes", Used("30-11-2026", "20:07:29"));
        var silent = capture("GraphicsCaptureProgrammatic", false);
        AddStore(silent, "Contoso.Snip_8wekyb3d8bbwe", "Snip", false, null);
        AddStore(silent, "Contoso.Chat_1a2b3c4d5e6f7", "Chat", false, Used("08-12-2026", "09:00:00"));
        PermissionReport one = PageParser.Parse(Permission.Screen, border, India, "GraphicsCaptureWithoutBorder"), two = PageParser.Parse(Permission.Screen, silent, India, "GraphicsCaptureProgrammatic");
        Check("a page is read by its own name", true, one.AppsAllowed);
        Check("and its switch is its own", false, two.AppsAllowed);
        foreach (var order in new[] { new[] { one, two }, new[] { two, one } })
        {
            List<AppRow> joined = AppTable.Build(order, new PastUse[0], id => id);
            Check("both pages share one row per app", 3, joined.Count);
            Check("the newest use wins", new DateTime(2026, 12, 8, 9, 0, 0), joined.Single(x => x.Name == "Chat").Uses[Permission.Screen].Last);
            Check("a page with no use doesn't hide one", new DateTime(2026, 12, 24, 10, 0, 0), joined.Single(x => x.Name == "Snip").Uses[Permission.Screen].Last);
            Check("access through either page is access", true, joined.Single(x => x.Name == "Snip").Uses[Permission.Screen].On);
            Check("off on both is off", false, joined.Single(x => x.Name == "Chat").Uses[Permission.Screen].On);
        }
        Check("a missing permission is noticed", false, OlderRecords.Exists("NoSuchPermission"));

        // Choices saved before there was a screen permission
        Settings before = Settings.Parse("preset=Custom\nrule.Calls=m\nrule.Game=mc\napp=m|C:\\Apps\\zoom.exe|Zoom\napp=l|C:\\Apps\\mystery.exe|Mystery");
        Check("an old custom rule keeps its choices", false, before.Expects(Category.Calls, Permission.Camera));
        Check("and gets the usual one for the screen", true, before.Expects(Category.Calls, Permission.Screen));
        Check("which is not to expect it from games", false, before.Expects(Category.Game, Permission.Screen));
        Check("old app rules follow their kind", true, before.RuleFor(@"C:\Apps\zoom.exe").Expected.Contains(Permission.Screen));
        Check("unless it is unknown", false, before.RuleFor(@"C:\Apps\mystery.exe").Expected.Contains(Permission.Screen));
        before.Expect(Category.Calls, Permission.Screen, false);
        Check("turning it off is remembered", false, Settings.Parse(before.ToText()).Expects(Category.Calls, Permission.Screen));
        Check("an old preset stays that preset", Preset.Strict, Settings.Parse("preset=Strict").Preset);

        // The app used to be called Privacy Scanner, and kept its settings in a folder with that name
        string folder = Path.Combine(Path.GetTempPath(), "shushit-test-" + Guid.NewGuid().ToString("N"));
        string oldFile = Path.Combine(folder, "old", "settings.txt"), newFile = Path.Combine(folder, "new", "settings.txt");
        try
        {
            Settings.CarryOver(oldFile, newFile);
            Check("nothing to carry over leaves no file", false, File.Exists(newFile));
            Settings mine = Settings.Parse("preset=Strict\nlook=Light\nperiod=Year\napp=m|C:\\Apps\\zoom.exe|Zoom");
            mine.Save(oldFile);
            Settings.CarryOver(oldFile, newFile);
            Check("choices survive the new name", mine.ToText(), Settings.Load(newFile).ToText());
            Check("the old file is left alone", mine.ToText(), File.ReadAllText(oldFile));
            new Settings().Save(newFile);
            Settings.CarryOver(oldFile, newFile);
            Check("newer choices are never replaced", Preset.Balanced, Settings.Load(newFile).Preset);
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        Check("outside the Store, the path is the path", Settings.DefaultPath, Settings.RealPath(Settings.DefaultPath, null));
        Check("a private folder without the file isn't shown", Settings.DefaultPath, Settings.RealPath(Settings.DefaultPath, "Nobody.Nothing_0000000000000"));
        Check("the old and new folders", "PrivacyScanner Shushit", Path.GetFileName(Path.GetDirectoryName(Settings.OldPath)) + " " + Path.GetFileName(Path.GetDirectoryName(Settings.DefaultPath)));
        // Clues
        Check("log sources become names", "Windows Backup, Legion Space", string.Join(", ", Clues.Name(new[] { "Microsoft-Windows-CloudStore", "LegionSpace", "Microsoft-Windows-CloudRestoreLauncher", "Microsoft-Windows-Bits-Client", "Microsoft-Windows-Something", "BTHUSB", "Intel-SST-OED" })));
        Check("nothing useful gives nothing", 0, Clues.Name(new[] { "Microsoft-Windows-Kernel-General", "" }).Count);

        // Explaining programs
        Check("a part and its program are told apart", false, ProgramInfo.SameThing("Safe Exam Browser (x64)", "CefSharp.BrowserSubprocess"));
        Check("one name written two ways is the same", true, ProgramInfo.SameThing("Safe Exam Browser (x64)", "SafeExamBrowser.Client"));
        Check("known by file name wherever it is installed", true, KnownApps.Find(@"D:\Anything\CEFSHARP.BrowserSubprocess.exe") != null);
        Check("known by package name", true, KnownApps.Find("Microsoft.WindowsCamera_8wekyb3d8bbwe").Reasons.ContainsKey(Permission.Camera));
        Check("unknown programs are not guessed at", null, KnownApps.Find(@"C:\x\mystery.exe"));
        Check("Docker is known, by any of its programs", Category.Developer, KnownApps.Find(@"C:\Program Files\Docker\Docker\resources\com.docker.backend.exe").Category);
        Check("and by a name with a space", Category.Developer, KnownApps.Find(@"C:\Program Files\Docker\Docker\Docker Desktop.exe").Category);
        var docker = new AppRow { Id = @"C:\Program Files\Docker\Docker\Docker Desktop.exe", IsDesktop = true, Category = Category.Developer };
        Check("its location use is still pointed out", false, new Settings().Expects(docker, Permission.Location));
        Check("PowerShell isn't trusted for being part of Windows", Category.Developer, ProgramInfo.CategoryOf(new AppRow { Id = Environment.SystemDirectory + @"\WindowsPowerShell\v1.0\powershell.exe", IsDesktop = true }));
        Check("remote control apps showing the screen are pointed out", false, new Settings().Expects(KnownApps.Find(@"C:\x\AnyDesk.exe").Category, Permission.Screen));
        Settings custom = Settings.Parse("version=2\npreset=Custom\nrule.Browser=m\nrule.Exam=m\nrule.Game=c");
        Check("older choices stay with their own kinds", "True True False", custom.Expects(Category.Exam, Permission.Microphone) + " " + custom.Expects(Category.Game, Permission.Camera) + " " + custom.Expects(Category.Developer, Permission.Microphone));
        var privateRow = new AppRow { Name = "mystery", IsDesktop = true, Id = @"C:\Users\someone\secret project\mystery.exe" };
        Check("a web search never includes the folder", "what is mystery.exe", ProgramInfo.Describe(privateRow).Query);
        Check("a missing file is explained", true, ProgramInfo.Describe(privateRow).MadeBy.StartsWith("Can't tell"));
        ProgramDetails notepad = ProgramInfo.Describe(new AppRow { Name = "x", IsDesktop = true, Id = windows + @"\System32\dllhost.exe" });
        Check("Windows files are credited to Microsoft", true, notepad.MadeBy.StartsWith("Microsoft"));

        // The whole app directory
        string directory;
        using (var list = new StreamReader(System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("KnownApps.txt"), System.Text.Encoding.UTF8)) directory = list.ReadToEnd();
        var known = KnownApps.Parse(directory);
        var entries = directory.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] != '#').ToList();
        // Many programs share these file names, and matching is by name only.
        var tooCommon = new HashSet<string>("launcher game client updater update main app service start helper setup install server shipping browser agent dashboard tray player editor electron nw hl2 peak repo discovery shootergame".Split(' ').Select(n => n + ".exe"), StringComparer.OrdinalIgnoreCase);
        Check("the app directory isn't empty", true, known.Count > 500);
        Check("every app says what it is, in a full sentence", "", string.Join(", ", known.Where(a => !a.Value.What.EndsWith(".")).Select(a => a.Key)));
        Check("what an app is stays short", "", string.Join(", ", known.Where(a => a.Value.What.Length > 140).Select(a => a.Key)));
        Check("reasons are short, full sentences", "", string.Join(", ", known.Where(a => a.Value.Reasons.Values.Any(why => !why.EndsWith(".") || why.Length > 140)).Select(a => a.Key)));
        Check("every kind is a real one", "", string.Join(", ", entries.Select(l => l.Split('|')[1].Trim()).Where(kind => !Enum.GetNames(typeof(Category)).Contains(kind))));
        Check("no name that many programs share", "", string.Join(", ", known.Keys.Where(tooCommon.Contains)));
        Check("no stray spaces or empty names", "", string.Join(", ", entries.SelectMany(l => l.Split('|')[0].TrimEnd().Split(',').Select((n, i) => i == 0 ? n : n.StartsWith(" ") ? n.Substring(1) : " " + n)).Where(n => n.Length == 0 || n != n.Trim() || n.Contains("  "))));
        Check("no folders in names", "", string.Join(", ", known.Keys.Where(n => n.IndexOfAny(new[] { '\\', '/' }) >= 0)));
        Check("nothing is called safe", "", string.Join(", ", known.Where(a => System.Text.RegularExpressions.Regex.IsMatch(a.Value.What + " " + string.Join(" ", a.Value.Reasons.Values), @"\bsafe(ly)?\b")).Select(a => a.Key)));
        Check("anti-cheat looking at the screen is pointed out", false, new Settings().Expects(KnownApps.Find(@"C:\x\vgc.exe").Category, Permission.Screen));
        Check("work trackers taking screenshots are pointed out", false, new Settings().Expects(KnownApps.Find(@"C:\x\HubstaffClient.exe").Category, Permission.Screen));

        ChartNumbers();
        CommandLine();
        TurningOff();
        Websites();
        Watching();
        Console.WriteLine(passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }

    static void Watching()
    {
        DateTime now = new DateTime(2026, 12, 25, 12, 0, 0);
        const string zoom = @"C:\x\Zoom.exe", puzzle = @"C:\x\puzzle-of-mine.exe";
        var tracker = new LiveTracker(id => Path.GetFileNameWithoutExtension(id));
        Check("a new use is a start", "Zoom ", string.Join(",", tracker.Look(Permission.Microphone, new[] { zoom, zoom.ToUpperInvariant() }, now).Select(u => u.Name + " " + u.Ended)));
        Check("it is only reported once", 0, tracker.Look(Permission.Microphone, new[] { zoom }, now.AddSeconds(1)).Count);
        Check("the camera is a separate use", 1, tracker.Look(Permission.Camera, new[] { zoom }, now.AddSeconds(1)).Count);
        Check("a short gap isn't the end", 0, tracker.Look(Permission.Microphone, new string[0], now.AddSeconds(2)).Count);
        Check("nor a second start", 0, tracker.Look(Permission.Microphone, new[] { zoom }, now.AddSeconds(3)).Count);
        List<LiveUse> done = tracker.Look(Permission.Microphone, new string[0], now.AddSeconds(9));
        Check("then it ends when it was last seen", now.AddSeconds(3), done.Single().Ended);
        Check("and the camera goes on", "Camera", string.Join(",", tracker.Now.Select(u => u.Permission)));

        var settings = new Settings();
        var alerts = new Alerts();
        Func<string, DateTime, LiveUse> mic = (id, t) => new LiveUse { Permission = Permission.Microphone, Id = id, Name = "Puzzle | 2", Started = t };
        Check("a call app on the microphone is no news", false, alerts.ShouldTell(mic(zoom, now), settings));
        Check("an unknown app is", true, alerts.ShouldTell(mic(puzzle, now), settings));
        Check("but not twice in an hour", false, alerts.ShouldTell(mic(puzzle, now.AddMinutes(59)), settings));
        Check("later it is again", true, alerts.ShouldTell(mic(puzzle, now.AddMinutes(61)), settings));

        string file = Path.Combine(Path.GetTempPath(), "shushit-history-" + Guid.NewGuid().ToString("N") + ".txt");
        var history = new LiveHistory(file);
        LiveUse old = mic(puzzle, now.AddDays(-31)), recent = mic(puzzle, now.AddDays(-1));
        old.Ended = old.Started; recent.Ended = recent.Started.AddMinutes(5);
        history.Add(old, now.AddDays(-31));
        history.Add(recent, now);
        File.AppendAllText(file, "damaged line\r\n|||||\r\n");
        Check("history forgets after 30 days and skips damage", "Puzzle | 2 5", string.Join(",", history.Read().Select(u => u.Name + " " + (u.Ended.Value - u.Started).TotalMinutes)));
        Check("the week says what wasn't expected", "Apps used your microphone once this week. 1 use wasn't expected.", Alerts.Week(history.Read(), settings, now));
        Check("the week counts what was switched off", "Apps used your microphone once this week. 1 use wasn't expected. You switched off 2 permissions.", Alerts.Week(history.Read(), settings, now, 2));
        Check("and the cookie banners", "3 cookie banners were refused. 1 site was cleared when you left. You switched off 1 permission.", Alerts.Week(new List<LiveUse>(), settings, now, 1, 3, 1));
        Check("even when nothing else happened", "You switched off 1 permission.", Alerts.Week(new List<LiveUse>(), settings, now, 1));
        Check("the first result is shown once", "False True", new Settings().Introduced + " " + Settings.Parse(new Settings { Introduced = true }.ToText()).Introduced);
        Check("a quiet week says nothing", null, Alerts.Week(history.Read(), settings, now.AddDays(20)));
        history.Clear();
        Check("history can be cleared", 0, history.Read().Count);

        settings.Watch = true; settings.LastSummary = now;
        Settings read = Settings.Parse(settings.ToText());
        Check("the watching choices are kept", "True True " + now, read.Watch + " " + read.WeeklySummary + " " + read.LastSummary);
        Check("watching is off until chosen", false, Settings.Parse("version=2\npreset=Balanced").Watch);
        Check("a live use reads as text", true, CliText.Live(mic(puzzle, now), settings, India).StartsWith("! 12:00:00  Puzzle | 2 is using your microphone"));
        Check("this program can say who it is", true, ProcessIdentity.Of(Process.GetCurrentProcess().Id).EndsWith("ScannerTests.exe", StringComparison.OrdinalIgnoreCase));

        // Asks Windows for real, without opening a microphone or a camera
        MicrophoneWatch.Processes();
        using (var camera = new CameraWatch())
        {
            bool started = camera.Start();
            for (int i = 0; i < 30 && camera.Reports == 0; i++) System.Threading.Thread.Sleep(100);
            // The first report comes by itself, and says who is using a camera right now, if anyone
            Check("Windows says who uses the camera", true, started && camera.Reports > 0);
        }
    }

    static void CommandLine()
    {
        DateTime now = new DateTime(2026, 12, 25, 12, 0, 0);
        CliOptions o = CliOptions.Parse(new[] { "--period", "month", "--only", "mic", "--json" });
        Check("the command line scans unless told otherwise", "scan Month Microphone True", o.Command + " " + o.Period + " " + o.Permission + " " + o.Json);
        Check("a name can have spaces without quotes", "docker desktop", CliOptions.Parse(new[] { "why", "docker", "desktop" }).Subject);
        foreach (string wrong in new[] { "--period", "--period 1", "--period never", "--only 2", "--only sound", "--nope", "delete", "why" })
            Check("it refuses \"" + wrong + "\"", true, CliOptions.Parse(wrong.Split(' ')).Error != null);

        var settings = new Settings();
        AppRow call = App("Zoom", Category.Calls, Permission.Microphone, now.AddDays(-1)), odd = App("Block \"Puzzle\"", Category.Game, Permission.Location, now.AddDays(-2)), old = App("Old", Category.Unknown, Permission.Camera, now.AddDays(-90));
        var rows = new List<AppRow> { call, odd, old };
        List<CliText.Line> lines = CliText.Lines(rows, settings, AppTable.Cutoff(Period.Week, now), null);
        Check("what stands out comes first, and old uses stay out", "Block \"Puzzle\" True, Zoom False", string.Join(", ", lines.Select(l => l.App.Name + " " + l.Flagged)));
        string table = CliText.Table(lines, Period.Week, false, now, India);
        Check("the short table leaves out expected uses", false, table.Contains("Zoom"));
        Check("and counts what stands out", true, table.Contains("1 use is worth a look, out of 2 in the last 7 days."));
        Check("everything can be shown", true, CliText.Table(lines, Period.Week, true, now, India).Contains("Zoom"));
        Check("an empty scan says so", true, CliText.Table(new List<CliText.Line>(), Period.Month, false, now, India).StartsWith("Nothing used your"));
        string json = CliText.Json(lines, Period.Week, settings.Preset, now);
        Check("JSON escapes quotes", true, json.Contains("\"Block \\\"Puzzle\\\"\""));
        Check("JSON escapes folders and odd characters", "\"C:\\\\x\\u0009\"", CliText.Quote("C:\\x\t"));
        Check("JSON has a time a script can read", true, json.Contains("\"lastUsed\": \"2026-12-23T12:00:00\""));
        Check("part of a name finds the app", "Zoom", string.Join(",", CliText.Matching(rows, "zoo").Select(r => r.Name)));
        Check("an exact name wins", 1, CliText.Matching(new[] { call, App("Zoom Rooms", Category.Calls, Permission.Camera, now) }, "zoom").Count);
        var visited = new SiteNotes { Browser = "chrome", Id = "00000000" };
        visited.Uses.Add(new SiteUse { Site = "maps.example.com", Permission = Permission.Location, Started = now.AddHours(-1), Ended = now });
        string sites = CliText.Sites(new[] { visited }, null, false, now, India);
        Check("websites are listed", true, sites.Contains("maps.example.com  Location") && sites.EndsWith("Chrome"));
        Check("and can be narrowed down", true, CliText.Sites(new[] { visited }, Permission.Camera, false, now, India).StartsWith("No website used"));
        Check("a list can be JSON", "[\r\n  { \"app\": \"A \\\"b\\\"\", \"id\": \"C:\\\\a.exe\" }\r\n]", CliText.StartList(new[] { new StartingApp { Name = "A \"b\"", Id = @"C:\a.exe" } }, true));
        var undone = new Change { Switch = new AppSwitch { Permission = Permission.Camera, Page = "Camera", Id = "x", Name = "Undone app" }, When = now, State = ChangeState.Undone };
        var still = new Change { Switch = new AppSwitch { Permission = Permission.Camera, Page = "Camera", Id = "y", Name = "Still off" }, When = now, State = ChangeState.Off };
        Check("a page that wasn't read is never called restored", "1 0", Access.Unseen(new[] { undone, still }, new List<PermissionReport>()).Count + " " + Access.Unseen(new[] { undone, still }, new List<PermissionReport> { new PermissionReport { Page = "Camera" } }).Count);
        Func<AppSwitch, string> allowed = x => "Allow";
        var plain = new Settings();
        Check("only what is meant to be off counts as back", "Still off", string.Join(",", Access.Returned(new[] { undone, still }, plain, allowed).Select(x => x.Switch.Name)));
        Check("nothing is back while Windows says no", 0, Access.Returned(new[] { still }, plain, x => "Deny").Count);
        plain.AddRule("y", "Still off", Category.Unknown).Expected.Add(Permission.Camera);
        Check("choosing to keep it on wins", 0, Access.Returned(new[] { still }, plain, allowed).Count);
        var twice = new Change { Switch = new AppSwitch { Permission = Permission.Camera, Page = "Camera", Id = "Maker.App_8wekyb3d8bbwe", Name = "App" }, When = now, State = ChangeState.Off, Reason = "r", Again = true };
        bool kept = ChangeLog.FromLine(ChangeLog.ToLine(twice)).Again;
        twice.Again = false;
        Check("switching off again is remembered", "True False", kept + " " + ChangeLog.FromLine(ChangeLog.ToLine(twice)).Again);
        Check("an odd eighth part is refused", true, ChangeLog.FromLine(ChangeLog.ToLine(twice) + "|x") == null);
        string changed = CliText.Changes(new[] { undone, still }, false, now, India);
        Check("only what is still off is listed", "True False", changed.Contains("Still off") + " " + changed.Contains("Undone app"));
        Check("the rules show the preset", true, CliText.Rules(settings).StartsWith("Preset: Balanced"));
    }

    static PermissionReport Switches(Permission p, string page, params string[] apps)
    {
        var report = new PermissionReport { Permission = p, Page = page, AppsAllowed = true };
        foreach (string a in apps) report.Apps.Add(new AppUse { Id = a.Substring(1), Name = a.Substring(1).Split('_')[0], On = a[0] == '+' });
        return report;
    }

    static void TurningOff()
    {
        const string game = "Test.Game_0000000000000", odd = "Test.Odd_0000000000000", call = "Test.Call_0000000000000", weather = "Microsoft.BingWeather_8wekyb3d8bbwe";
        Func<AppRow, Permission, string> why = (a, p) => "why";
        Func<Suggestion, string> say = s => s.App.Name + " " + s.Switch.Page + " " + s.Ticked;
        var settings = new Settings();
        var reports = new List<PermissionReport> {
            Switches(Permission.Microphone, "Microphone", "+" + game, "+" + odd, "+" + call),
            Switches(Permission.Camera, "Camera", "-" + odd, "+" + call),
            Switches(Permission.Location, "Location", "+" + game, "+" + odd, "+" + weather),
            Switches(Permission.Screen, "GraphicsCaptureWithoutBorder", "+" + odd),
            Switches(Permission.Screen, "GraphicsCaptureProgrammatic", "+" + odd) };
        reports[0].Apps.Add(new AppUse { Id = @"C:\Apps\desktop.exe", Name = "Desktop", IsDesktop = true });
        List<AppRow> rows = AppTable.Build(reports, new List<PastUse>(), id => id);
        rows.Single(r => r.Id == game).Category = Category.Game;
        rows.Single(r => r.Id == call).Category = Category.Calls;
        rows.Single(r => r.Id == weather).Category = Category.Windows;
        List<Suggestion> all = Access.Suggest(reports, rows, settings, why);
        Check("only unexpected switches that are on are offered", "Test.Game Location True, Test.Odd Microphone True, Test.Odd Location True, Test.Odd GraphicsCaptureWithoutBorder True, Test.Odd GraphicsCaptureProgrammatic True", string.Join(", ", all.Select(say)));
        settings.Use(Preset.Relaxed);
        Check("Relaxed lists unrecognised apps without ticking them", 0, Access.Suggest(reports, rows, settings, why).Count(s => s.App.Id == odd && s.Ticked));
        settings.Use(Preset.Balanced);
        settings.Expect(Category.Windows, Permission.Location, false);
        Suggestion likely = Access.Suggest(reports, rows, settings, why).Single(s => s.App.Id == weather);
        Check("an app with a known reason isn't ticked", "False Might need it", likely.Ticked + " " + likely.Reason.Split(':')[0]);
        settings.AddRule(weather, "Weather", Category.Windows);
        Check("unless the user made a rule for it", true, Access.Suggest(reports, rows, settings, why).Single(s => s.App.Id == weather).Ticked);
        settings.RemoveRule(weather);
        settings.Use(Preset.Balanced);
        Check("the first look is about the permission with the most to turn off", "3 Store apps can use your location. 2 don't seem to need it.", Access.FirstLook(reports, Access.Suggest(reports, rows, settings, why)));
        Check("and says nothing when all is well", null, Access.FirstLook(reports, new List<Suggestion>()));
        reports[2].AppsAllowed = false;
        Check("nothing is offered for a permission that is off for everything", 0, Access.Suggest(reports, rows, settings, why).Count(s => s.Switch.Permission == Permission.Location));

        AppSwitch gone = new AppSwitch { Permission = Permission.Microphone, Page = "Microphone", Id = "Test.Gone_0000000000000", Name = "Gone" };
        Func<string, bool, List<PermissionReport>> after = (id, on) => new List<PermissionReport> { Switches(Permission.Microphone, "Microphone", (on ? "+" : "-") + id, "+" + call) };
        AppSwitch mic = all.First(s => s.Switch.Page == "Microphone").Switch;
        Func<ChangeState, Change> change = state => new Change { Switch = mic, When = new DateTime(2026, 12, 26, 23, 0, 0), Reason = "a|b\nc", State = state };
        var none = new List<AppSwitch>();
        var list = new List<Change> { change(ChangeState.Pending), new Change { Switch = gone, State = ChangeState.Pending } };
        Access.Settle(list, after(odd, false), none);
        Check("a change counts once Windows shows it", "Off", string.Join(",", list.Select(c => c.State)));
        list = new List<Change> { change(ChangeState.Pending) };
        Access.Settle(list, after(odd, true), none);
        Check("one that didn't work is forgotten", 0, list.Count);
        list = new List<Change> { change(ChangeState.Pending) };
        Access.Settle(list, new List<PermissionReport>(), none);
        Check("a page that wasn't read settles nothing", ChangeState.Pending, list[0].State);
        list = new List<Change> { change(ChangeState.Off) };
        Check("it can be undone", 1, Access.CanUndo(list, after(odd, false)).Count);
        Access.Settle(list, after(odd, true), none);
        Check("access that came back by itself isn't an undo", "Off 1 0", list[0].State + " " + Access.CameBack(list, after(odd, true)).Count + " " + Access.CanUndo(list, after(odd, true)).Count);
        Access.Settle(list, after(odd, true), new List<AppSwitch> { mic });
        Check("an undo is one", ChangeState.Undone, list[0].State);
        Check("a removed app can't be undone", 0, Access.CanUndo(new[] { new Change { Switch = gone, State = ChangeState.Off } }, after(odd, false)).Count);

        Check("other switches that moved are noticed", "Test.Odd", string.Join(",", Access.Unasked(after(odd, true), after(odd, false), none).Select(s => s.Name)));
        Check("but not the one that was asked for", 0, Access.Unasked(after(odd, true), after(odd, false), new List<AppSwitch> { mic }).Count);

        Change back = ChangeLog.FromLine(ChangeLog.ToLine(change(ChangeState.Off)));
        Check("a change survives being saved", "Off Microphone " + odd + " 2026-12-26 a/b c", back.State + " " + back.Switch.Page + " " + back.Switch.Id + " " + back.When.ToString("yyyy-MM-dd") + " " + back.Reason);
        foreach (string bad in new[] { "", "x|Off|Microphone|Microphone|" + odd + "|n|r", "2026-12-26T23:00:00|9|Microphone|Microphone|" + odd + "|n|r", "2026-12-26T23:00:00|Off|Microphone|Microphone|C:\\a.exe|n|r" })
            Check("a damaged line is skipped", null, ChangeLog.FromLine(bad));
        string file = Path.Combine(Path.GetTempPath(), "shushit-test-" + Guid.NewGuid().ToString("N"), "changes.txt");
        var log = new ChangeLog(file);
        log.Changes.Add(change(ChangeState.Off));
        log.Save();
        log.Changes.Add(change(ChangeState.Pending));
        log.Save();
        Check("the list is saved over the old one, leaving nothing behind", "2 1", new ChangeLog(file).Changes.Count + " " + Directory.GetFiles(Path.GetDirectoryName(file)).Length);
        File.Delete(file);
        Directory.Delete(Path.GetDirectoryName(file));
        bool refused = false;
        try { Switcher.Press(new[] { new AppSwitch { Id = @"C:\Apps\desktop.exe", Page = "Microphone" } }, false, false, null); } catch (ArgumentException) { refused = true; }
        Check("a desktop app is never pressed", true, refused);
    }

    static void Websites()
    {
        DateTime now = DateTime.Now;
        Func<DateTime, string> ms = t => ((long)(t.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds).ToString();
        DateTime hour = now.AddHours(-1), day = now.AddDays(-1);
        string good = "{\"browser\":\"chrome\",\"copy\":\"0a1b2c3d\",\"uses\":[{\"site\":\"meet.test\",\"what\":\"camera\",\"started\":" + ms(day) + ",\"ended\":" + ms(day.AddMinutes(9)) + "},{\"site\":\"meet.test\",\"what\":\"camera\",\"started\":" + ms(hour)
            + "},{\"site\":\"maps.test\",\"what\":\"location\",\"started\":" + ms(day) + ",\"ended\":" + ms(day) + "},{\"site\":\"a|b\\nc\",\"what\":\"camera\",\"started\":" + ms(hour) + "},{\"site\":\"old.test\",\"what\":\"camera\",\"started\":" + ms(now.AddDays(-40))
            + "},{\"site\":\"x.test\",\"what\":\"3\",\"started\":" + ms(hour) + "},{\"site\":\"y.test\",\"what\":\"camera\",\"started\":\"soon\"},7],\"refusals\":[" + ms(hour) + "," + ms(day) + ",1],\"cleared\":[" + ms(day) + "]}";
        SiteNotes notes = SiteNotes.FromMessage(good, now);
        Check("odd or old notes from the browser are left out", "3 2 1", notes.Uses.Count + " " + notes.Refused.Count + " " + notes.Cleared.Count);
        foreach (string bad in new[] { "", "7", "[]", "{", "{}", good.Replace("chrome", "..\\\\x"), good.Replace("0a1b2c3d", "../../ab") })
            Check("a message that makes no sense is refused", null, SiteNotes.FromMessage(bad, now));

        string folder = Path.Combine(Path.GetTempPath(), "shushit-test-" + Guid.NewGuid().ToString("N"));
        Func<string, string> call = message =>
        {
            var input = new MemoryStream();
            Link.Write(input, message);
            input.Position = 0;
            var output = new MemoryStream();
            int code = Link.Serve(new[] { Link.Origin, "--parent-window=0" }, input, output, folder);
            output.Position = 0;
            return code + " " + Link.Read(output);
        };
        Check("the extension is told its notes arrived", "0 {\"ok\":true}", call(good));
        Check("and when they made no sense", "1 {\"ok\":false,\"why\":\"message\"}", call("{}"));
        Check("and the log says so, without the message", "It made no sense. Length: 2.", Problems.Read().Single().What);
        call("{}");
        Check("the same thing again isn't written twice", 1, Problems.Read().Count);
        File.Delete(Problems.Path);
        call(good.Replace("0a1b2c3d", "ffffffff").Replace("meet.test", "work.test"));
        call(good);
        List<SiteNotes> all = SiteNotes.ReadAll(folder, now);
        Check("each copy of the extension has one file, saved over", 2, Directory.GetFiles(folder).Length);
        Func<SiteRow, string> about = s => s.Name + " " + string.Join("+", s.Browsers) + " " + string.Join("+", s.Latest.Select(u => u.Key + (u.Value.Ended == null ? " now" : " over"))) + " " + s.Uses.Count;
        Check("sites in use come first, then the newest", "meet.test Chrome Camera now 2, work.test Chrome Camera now 2, maps.test Chrome Location over 2", string.Join(", ", SiteRow.Build(all, b => true).Select(about)));
        Check("nothing is still in use in a browser that is closed", false, SiteRow.Build(all, b => false).Any(s => s.IsNow));
        Check("the app knows when it last heard from a browser", true, all.All(n => (DateTime.Now - n.Heard).Duration() < TimeSpan.FromMinutes(1)));
        var edge = new SiteNotes { Browser = "edge", Id = "0a1b2c3d" };
        edge.Uses.Add(new SiteUse { Site = "www.maps.test", Permission = Permission.Camera, Started = hour, Ended = hour });
        SiteRow both = SiteRow.Build(all.Concat(new[] { edge }), b => true).Single(s => s.Name == "maps.test");
        Check("one site in two browsers is one row", "maps.test Chrome+Edge Camera over+Location over 3", about(both));
        Check("a site is found by what it used, and when", "True False True", both.UsedSince(Permission.Camera, now.AddHours(-2)) + " " + both.UsedSince(Permission.Location, now.AddHours(-2)) + " " + both.UsedSince(null, now.AddHours(-2)));
        Check("refused and cleared are counted apart", "4 2", all.Sum(n => n.Refused.Count) + " " + all.Sum(n => n.Cleared.Count));
        using (File.Open(Directory.GetFiles(folder)[0], FileMode.Open, FileAccess.Read, FileShare.None)) Check("a file that can't be read is noted, not hidden", "1 Reading website names", SiteNotes.ReadAll(folder, now).Count + " " + Problems.Read().Single().Where);
        File.Delete(Problems.Path);
        SiteNotes.Forget(folder);
        Check("turning it off forgets the websites", 0, Directory.GetFiles(folder).Length);
        Directory.Delete(folder);
        Check("another extension is not let in", 1, Link.Serve(new[] { "chrome-extension://abcdefghijklmnopabcdefghijklmnop/" }, new MemoryStream(), new MemoryStream(), folder));
        Check("and the log says which", true, Problems.Read().Single().What.Contains("abcdefghijklmnop"));
        Directory.Delete(folder, true);
        Problems.KeepIn(null);
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), log = Problems.Add("", "Saving", "No access to " + home + "\\x.txt\r\n   at Somewhere", now);
        Check("the log leaves out the name of your folder", "No access to %USERPROFILE%\\x.txt / at Somewhere", log.Split(new[] { " | " }, StringSplitOptions.None)[3].Trim());
        Check("it forgets after 30 days", 1, Problems.Add(log, "Saving", "Other", now.AddDays(31)).Split('\n').Length - 1);
        for (int i = 0; i < 230; i++) log = Problems.Add(log, "Saving", "Number " + i, now);
        Check("and never grows without end", Problems.Most, log.Split('\n').Length - 1);
        Check("a cut-off message is refused", null, Link.Read(new MemoryStream(new byte[] { 9, 0, 0, 0, 65 })));
        Check("and one that says it is huge", null, Link.Read(new MemoryStream(new byte[] { 255, 255, 255, 127, 65 })));
        Check("browsers are known by their program", "chrome edge ", SiteNotes.BrowserOf(@"C:\x\Chrome.exe") + " " + SiteNotes.BrowserOf(@"C:\x\msedge.exe") + " " + SiteNotes.BrowserOf(@"C:\x\zoom.exe"));
        string root = @"Software\Shushit-test-" + Guid.NewGuid().ToString("N");
        var startup = new Startup(root);
        startup.TurnOff();
        Check("it doesn't start with Windows by itself", "False False", startup.IsOn + " " + startup.IsBlocked);
        startup.TurnOn(@"C:\A b\Shushit.exe");
        startup.Keep(@"D:\Shushit.exe");
        Check("and follows the app when it moves", "\"D:\\Shushit.exe\" --watch", startup.Current);
        using (var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(root + @"\Explorer\StartupApproved\Run")) key.SetValue("Shushit", new byte[] { 3, 0, 0, 0 });
        Check("Task Manager's off switch is noticed", true, startup.IsBlocked);
        startup.TurnOff();
        Check("and it can be turned off", false, startup.IsOn);
        Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(root);
        Check("the program is found in a start-up command", @"C:\A b\app.exe C:\A b\app.exe C:\x\Slack.exe ", Starts.ProgramIn("\"C:\\A b\\app.exe\" --hidden") + " " + Starts.ProgramIn(@"C:\A b\app.exe /quiet") + " " + Starts.ProgramIn("\"C:\\x\\Update.exe\" --processStart \"Slack.exe\"") + " " + Starts.ProgramIn("rundll32 something"));
        Check("Windows' own off switches are read", "False True False True False", Starts.IsOff(new byte[] { 2, 0 }) + " " + Starts.IsOff(new byte[] { 3, 0 }) + " " + Starts.IsOff(null) + " " + Starts.IsStoreAppOn(2) + " " + Starts.IsStoreAppOn(1));
        Check("only our extension is on the list browsers read", true, Link.Manifest(@"C:\A b\Shushit.exe").Contains("\"allowed_origins\":[\"" + Link.Origin + "\"]") && Link.Manifest(@"C:\A b\Shushit.exe").Contains(@"C:\\A b\\Shushit.exe"));
        string manifest = Path.Combine(Environment.CurrentDirectory, @"extension\manifest.json");
        if (File.Exists(manifest))
        {
            var read = (Dictionary<string, object>)new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(File.ReadAllText(manifest));
            Check("the app expects the extension's real address", Link.ExtensionId, Link.IdOf((string)read["key"]));
        }
    }

    // Snipping Tool's microphone switch, the one the first experiments used
    static readonly AppSwitch Target = new AppSwitch { Permission = Permission.Microphone, Page = "Microphone", Id = "Microsoft.ScreenSketch_8wekyb3d8bbwe", Name = "Snipping Tool" };

    static string Stored()
    {
        return Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone\" + Target.Id, "Value", null) as string;
    }

    /// <summary>Looks at one switch without pressing it.</summary>
    static int Look()
    {
        try { Console.WriteLine(Target.Name + ": " + Switcher.Look(Target) + " | stored: " + Stored() + " | seen for " + Math.Round(HiddenSettings.VisibleMs) + " ms"); return 0; }
        catch (ScanException e) { Console.WriteLine("STOPPED  " + e.Message); return 2; }
        catch (SettingsOpenException) { Console.WriteLine("STOPPED  Settings is open"); return 2; }
    }

    /// <summary>Changes a real permission: turns one switch off and back on. Always ends with it on.</summary>
    static int Press()
    {
        if (Stored() != "Allow") { Console.WriteLine("STOPPED  this test starts with the switch on"); return 2; }
        var one = new List<AppSwitch> { Target };
        List<PermissionReport> before = SettingsReader.ReadAll(false, null);
        try
        {
            Switcher.Press(one, false, false, null);
            List<PermissionReport> off = SettingsReader.ReadAll(false, null);
            Check("the switch is off", false, Access.IsOn(off, Target));
            Check("Windows stored it", "Deny", Stored());
            Check("nothing else changed", "", string.Join(", ", Access.Unasked(before, off, one).Select(s => s.Name + " " + s.Page)));
        }
        finally { for (int i = 0; i < 4 && Stored() != "Allow"; i++) Switcher.Press(one, true, true, null); }
        List<PermissionReport> on = SettingsReader.ReadAll(false, null);
        Check("the switch is back on", true, Access.IsOn(on, Target));
        Check("Windows stored that too", "Allow", Stored());
        Check("nothing else changed after undoing", "", string.Join(", ", Access.Unasked(before, on, one).Select(s => s.Name + " " + s.Page)));
        Console.WriteLine(passed + " passed, " + failed + " failed. Stored now: " + Stored());
        return failed;
    }

    static int Live()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        List<PermissionReport> all;
        try { all = SettingsReader.ReadAll(true, null); }
        catch (ScanException e) { Console.WriteLine("STOPPED  " + e.Message); return 2; }
        double seconds = clock.Elapsed.TotalSeconds;
        foreach (PermissionReport r in all)
        {
            Console.WriteLine(r.Permission + " | " + r.Apps.Count + " apps | apps allowed: " + r.AppsAllowed + " | desktop allowed: " + r.DesktopAllowed + " | used by " + r.UsedCount);
            foreach (AppUse a in r.Apps)
                Console.WriteLine("  " + (a.IsDesktop ? "desktop" : a.On == true ? "on     " : "off    ") + " " + a.Name + " | " + (a.LastUsed.HasValue ? a.LastUsed.Value.ToString("yyyy-MM-dd HH:mm:ss") : a.LastUsedText ?? "-"));
        }
        List<AppRow> table = AppTable.Build(all, OlderRecords.Read(), ProgramInfo.NameOf);
        Console.WriteLine("--- joined with older records: " + table.Count + " apps, oldest " + AppTable.Oldest(table));
        foreach (Period p in Enum.GetValues(typeof(Period))) Console.WriteLine(p + ": " + table.Count(x => x.UsedSince(AppTable.Cutoff(p, DateTime.Now))) + " used");
        foreach (AppRow x in table) { x.Category = ProgramInfo.CategoryOf(x); if (x.Category == Category.Helper) { var timer = Stopwatch.StartNew(); List<string> clues = Clues.For(x); Console.WriteLine("  clues for " + x.Name + " (" + timer.ElapsedMilliseconds + " ms): " + string.Join(" / ", clues)); } }
        foreach (AppRow x in table.Where(x => x.IsDesktop)) { ProgramDetails d = ProgramInfo.Describe(x); Console.WriteLine("  " + x.Name + " | part of: " + (ProgramInfo.OwnerOf(x) ?? "-") + " | " + (d.Known == null ? "not in list" : "known") + " | " + d.MadeBy + " | " + d.Query); }
        foreach (AppRow x in table.Where(x => !x.IsDesktop)) { ProgramDetails d = ProgramInfo.Describe(x); Console.WriteLine("  [package] " + x.Name + " | " + (d.Known == null ? "not in list" : "known") + " | " + d.MadeBy); }
        Console.WriteLine("took " + seconds.ToString("0.0") + " s, Settings visible for " + Math.Round(HiddenSettings.VisibleMs) + " ms, left open: " + HiddenSettings.IsOpen());
        return 0;
    }
}
