using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Shushit
{
    /// <summary>Photographs the real window for the Store, filled with made-up apps. Never scans, and never saves settings.</summary>
    static class Screenshots
    {
        [STAThread]
        static int Main(string[] args)
        {
            try { return MainWindow.TakeScreenshots(args[0]); }
            catch (Exception e) { File.WriteAllText(Path.Combine(args[0], "error.txt"), e.ToString()); return 1; }
        }
    }

    sealed partial class MainWindow
    {
        const double ShotWidth = 1440, ShotHeight = 810, ShotScale = 2.5; // 3600 x 2025. The Store takes up to 3840 x 2160

        internal static int TakeScreenshots(string folder)
        {
            var app = new Application();
            // Shown on the Settings page, so it can't be a real user's folder. Nothing is ever written there
            var main = new MainWindow(@"C:\Users\You\AppData\Roaming\Shushit\settings.txt");
            main.settings = new Settings { ScanOnOpen = false, Started = true };
            main.window.WindowStartupLocation = WindowStartupLocation.Manual;
            main.window.Left = main.window.Top = -6000;
            main.window.Width = ShotWidth;
            main.window.Height = ShotHeight;
            main.window.ShowInTaskbar = main.window.ShowActivated = false;
            Exception problem = null;
            main.window.ContentRendered += async delegate
            {
                try { await main.TakeAll(folder); }
                catch (Exception e) { problem = e; }
                main.window.Close();
            };
            app.Run(main.window);
            if (problem != null) throw problem;
            return 0;
        }

        async Task TakeAll(string folder)
        {
            settings.ScanOnOpen = true;
            result = Sample(DateTime.Now);
            status.Text = "Scanned at " + DateTime.Now.ToString("t", CultureInfo.CurrentCulture);
            scan.Content = "Scan again";
            Show();
            await Shoot(folder, "1-home");
            await ShootOpen(folder, "19-home-charts", "MoreCharts");

#if !STORE
            await ShootShush(folder, "33-shush-on");
            OpenShushList();
            await Shoot(folder, "36-shush-list");
            CloseShushList();
            await Task.Delay(300);
#endif

            GoTo(PageName.Apps);
            await Shoot(folder, "2-apps");

            GoTo(PageName.Apps, true);
            await Task.Delay(400);
            AppRow odd = result.Rows.First(r => r.Name == "Wallpaper Changer");
            openApp = odd.Id;
            var about = new ProgramDetails { MadeBy = "Unknown, and not signed", Where = odd.Id, Query = "" };
            details.Child = Explain(odd, about, AppTable.Cutoff(period, DateTime.Now));
            Animate(details, FrameworkElement.WidthProperty, 0, DetailsWidth, 1);
            await Shoot(folder, "3-details");
            opened.Add("MoreDetails");
            details.Child = Explain(odd, about, AppTable.Cutoff(period, DateTime.Now));
            await Shoot(folder, "20-details-more");
            AppRow puzzle = result.Rows.First(r => r.Name == "Block Puzzle");
            openApp = puzzle.Id;
            details.Child = Explain(puzzle, new ProgramDetails { MadeBy = "Puzzle Studio", Query = "" }, AppTable.Cutoff(period, DateTime.Now));
            await Shoot(folder, "21-details-store-app");
            opened.Clear();

            settings.AddRule(puzzle.Id, puzzle.Name, puzzle.Category);
            GoToRulesFor(puzzle);
            await Shoot(folder, "31-rules-from-app");
            goBack();
            await Shoot(folder, "32-back-at-app");
            settings.RemoveRule(puzzle.Id);
#if STORE
            GoTo(PageName.Rules);
#else
            GoToRules("Access", () => GoTo(PageName.Access));
#endif
            await Shoot(folder, "4-rules");
            GoTo(PageName.Settings);
            await Shoot(folder, "5-settings");
            await ShootOpen(folder, "22-settings-open", "Privacy", "Reset");

#if !STORE
            readStarts = () => result.Rows.Where(x => x.Name == "Wallpaper Changer" || x.Name == "Video Calls").Select(x => new StartingApp { Id = x.Id, Name = x.Name }).Concat(new[] { new StartingApp { Id = @"C:\Program Files\Cloud Drive\CloudDrive.exe", Name = "Cloud Drive" } }).ToList();
            // Two switches turned off yesterday, so the page shows how they are undone
            foreach (string name in new[] { "Music Player", "Photo Editor" })
            {
                AppRow app = result.Rows.First(r => r.Name == name);
                Permission p = app.Uses.Keys.First();
                result.Reports.First(r => r.Permission == p).Apps.First(a => a.Id == app.Id).On = false;
                Log.Changes.Add(new Change { Switch = new AppSwitch { Permission = p, Page = p.ToString(), Id = app.Id, Name = name }, When = DateTime.Today.AddHours(-3), State = ChangeState.Off, Reason = WhyFlagged(app, null, new[] { p }) });
            }
            GoTo(PageName.Access);
            await Shoot(folder, "7-access");
            await ShootOpen(folder, "23-access-open", "Starts", "Limits");
            settings.Use(Preset.Strict);
            Redraw();
            await Shoot(folder, "8-access-strict");
            settings.Use(Preset.Balanced);

            outcome = Access.FirstLook(Suggestions());
            Log.Changes.Clear();
            Redraw();
            await Shoot(folder, "9-first-run");
            outcome = null;
            settings.Use(Preset.Relaxed);
            foreach (Suggestion s in Suggestions()) settings.AddRule(s.App.Id, s.App.Name, s.App.Category).Expected.Add(s.Switch.Permission);
            Redraw();
            await Shoot(folder, "24-access-nothing");
            settings = new Settings { Started = true };

            string file = Path.Combine(Path.GetTempPath(), "shushit-pictures-history.txt");
            history = new LiveHistory(file);
            Action<string, string, Permission, int> noticed = (name, id, p, hours) => { DateTime t = DateTime.Now.AddHours(-hours); history.Add(new LiveUse { Name = name, Id = id, Permission = p, Started = t, Ended = t.AddMinutes(4) }, DateTime.Now); };
            noticed("Wallpaper Changer", @"C:\Program Files\Wallpaper Changer\WallpaperChanger.exe", Permission.Microphone, 26);
            noticed("Zoom", @"C:\Program Files\Zoom\Zoom.exe", Permission.Camera, 7);
            noticed("Zoom", @"C:\Program Files\Zoom\Zoom.exe", Permission.Microphone, 7);
            settings.Watch = true;
            AppRow browser = result.Rows.FirstOrDefault(x => x.Category == Category.Browser);
            if (browser != null)
            {
                browser.Id = @"C:\Program Files\Google\Chrome\Application\chrome.exe";
                GoTo(PageName.Websites);
                await Shoot(folder, "14-websites-setup");
            linkIsOn = f => true;
            Redraw();
            await Shoot(folder, "41-websites-steps");
            linkIsOn = f => false;
                DateTime today = DateTime.Now;
                var seen = new SiteNotes { Browser = "chrome", Id = "00000000", Heard = today.AddMinutes(-20) };
                var other = new SiteNotes { Browser = "edge", Id = "00000001", Heard = today.AddDays(-2) };
                Action<SiteNotes, string, Permission, double, int> visit = (n, site, p, hours, minutes) => n.Uses.Add(new SiteUse { Site = site, Permission = p, Started = today.AddHours(-hours), Ended = today.AddHours(-hours).AddMinutes(minutes) });
                visit(seen, "meet.example.com", Permission.Camera, 27, 48);
                visit(seen, "meet.example.com", Permission.Microphone, 27, 48);
                visit(seen, "meet.example.com", Permission.Screen, 26.6, 12);
                visit(seen, "weather.example.org", Permission.Location, 3, 0);
                visit(seen, "tickets.example.net", Permission.Location, 74, 0);
                visit(other, "maps.example.com", Permission.Location, 50, 0);
                visit(other, "a-very-long-website-name-that-has-to-be-cut-off.example.com", Permission.Microphone, 98, 3);
                isRunning = b => true;
                seen.Uses.Add(new SiteUse { Site = "meet.example.com", Permission = Permission.Camera, Started = today.AddMinutes(-20) });
                seen.Uses.Add(new SiteUse { Site = "meet.example.com", Permission = Permission.Microphone, Started = today.AddMinutes(-20) });
                seen.Uses.Add(new SiteUse { Site = "maps.example.com", Permission = Permission.Location, Started = today.AddDays(-1), Ended = today.AddDays(-1) });
                readSites = () => new List<SiteNotes> { seen, other };
                GoTo(PageName.Apps);
                details.Child = Explain(browser, new ProgramDetails { What = "A web browser.", MadeBy = "Google LLC", Where = browser.Id, Query = "" }, AppTable.Cutoff(period, DateTime.Now));
                Animate(details, FrameworkElement.WidthProperty, 0, DetailsWidth, 1);
                await Shoot(folder, "11-websites");
                CloseDetails();
                GoTo(PageName.Websites);
                await Shoot(folder, "15-websites");
                nav[PageName.Websites].Focus();
                SiteRow meeting = Sites(readSites()).First(s => s.Name == "meet.example.com");
                openApp = "site " + meeting.Name;
                Redraw();
                OpenSite(meeting);
                await Shoot(folder, "16-website-details");
            }
            GoTo(PageName.Settings);
            await ShootOpen(folder, "10-watching", "Noticed");
            settings.Watch = false;
            File.Delete(file);
            history = null;
#endif

            settings.Theme = Theme.Light;
            ApplyTheme();
            GoTo(PageName.Home);
            await Shoot(folder, "6-light");
#if !STORE
            await ShootShush(folder, "34-light-shush-on");
            OpenShushList();
            await Shoot(folder, "37-light-shush-list");
            CloseShushList();
            GoTo(PageName.Access);
            await Shoot(folder, "12-light-access");
            GoTo(PageName.Settings);
            await Shoot(folder, "13-light-settings");
            GoTo(PageName.Websites);
            await Shoot(folder, "17-light-websites");
            window.Width = 1100;
            await Shoot(folder, "18-narrowest");
            GoTo(PageName.Home);
            await ShootOpen(folder, "25-narrowest-home", "MoreCharts");
            await ShootShush(folder, "35-narrowest-shush-on");
            GoTo(PageName.Settings);
            await Shoot(folder, "26-narrowest-settings");
            GoTo(PageName.Access);
            await Shoot(folder, "27-narrowest-access");
            GoToRules("Access", () => GoTo(PageName.Access));
            await Shoot(folder, "29-narrowest-rules");
            GoTo(PageName.Home);
            window.Height = 600;
            await Shoot(folder, "30-smallest-home");
            OpenShushList();
            await Shoot(folder, "38-smallest-shush-list");
            CloseShushList();
            GoTo(PageName.Access);
            result = null;
            status.Text = "Not scanned yet";
            scan.Content = "Scan this PC";
            Redraw();
            await Shoot(folder, "28-not-scanned");
            settings.Started = false;
            GoTo(PageName.Home);
            await Shoot(folder, "39-welcome");
            settings.Theme = Theme.Dark;
            ApplyTheme();
            Show();
            await Shoot(folder, "40-dark-welcome");
#endif
        }

#if !STORE
        /// <summary>The home page as it is in Shush mode. No switch is touched.</summary>
        async Task ShootShush(string folder, string name)
        {
            readShush = p => "Deny";
            shush = new Shush(settingsPath) { Started = DateTime.UtcNow };
            foreach (Permission p in Shush.Covered) shush.Switches.Add(new ShushSwitch { Permission = p, Everyone = true, Desktop = true, State = ShushState.Off });
            ShushChanged();
            await Shoot(folder, name);
            foreach (ShushSwitch s in shush.Switches) s.State = ShushState.Back;
            ShushChanged();
            shush = null;
            ShushChanged();
        }
#endif

        /// <summary>The same page with some of its folds open, and closed again afterwards.</summary>
        async Task ShootOpen(string folder, string name, params string[] folds)
        {
            foreach (string f in folds) opened.Add(f);
            Show();
            await Task.Delay(100);
            scroller.ScrollToEnd();
            await Shoot(folder, name);
            opened.Clear();
            Show();
            await Task.Delay(100);
        }

        async Task Shoot(string folder, string name)
        {
            await Task.Delay(900); // let the page finish moving
            var picture = new RenderTargetBitmap((int)Math.Round(ShotWidth * ShotScale), (int)Math.Round(ShotHeight * ShotScale), 96 * ShotScale, 96 * ShotScale, PixelFormats.Pbgra32);
            picture.Render(window);
            // The Store shows see-through corners as black or white, so leave none
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(picture, PixelFormats.Bgr24, null, 0)));
            using (FileStream file = File.Create(Path.Combine(folder, name + ".png"))) png.Save(file);
        }

        static ScanResult Sample(DateTime now)
        {
            var rows = new List<AppRow>();
            var icons = new Dictionary<AppRow, BitmapSource>();
            Action<string, Category, bool, string, string, string> add = (name, kind, desktop, glyph, colour, uses) =>
            {
                string plain = name.Replace(" ", "");
                var row = new AppRow { Name = name, IsDesktop = desktop, Category = kind,
                    Id = desktop ? @"C:\Program Files\" + name + @"\" + plain + ".exe" : "Sample." + plain + "_0000000000000" };
                // Such as "m 1 14:20" for the microphone, yesterday at 14:20, or "c" for allowed but never used
                foreach (string use in uses.Split(','))
                {
                    string[] part = use.Trim().Split(' ');
                    DateTime? when = part.Length == 1 ? (DateTime?)null : now.Date.AddDays(-int.Parse(part[1])) + TimeSpan.Parse(part[2], CultureInfo.InvariantCulture);
                    if (when > now) when = now.AddMinutes(-7);
                    row.Uses[Permissions["mcls".IndexOf(part[0][0])]] = new Use { Last = when, On = true };
                }
                rows.Add(row);
                icons[row] = Tile(glyph, colour);
            };
            add("Web Browser", Category.Browser, true, "\uE774", "#2F7DE1", "m 1 15:10, c 1 15:10, l 0 12:32, s 3 16:45");
            add("Video Calls", Category.Calls, false, "\uE714", "#13A08B", "m 0 11:05, c 0 11:05, s 2 17:20");
            add("Weather", Category.Windows, false, "\uE706", "#F0A020", "l 0 09:15");
            add("Wallpaper Changer", Category.Unknown, true, "\uE8B9", "#D6457F", "m 1 21:48");
            add("Screen Recorder", Category.Recording, true, "\uE7F4", "#D9483B", "s 1 18:05, m 2 18:30");
            add("Voice Notes", Category.Recording, false, "\uE720", "#7A5AE0", "m 2 09:40");
            add("Block Puzzle", Category.Game, false, "\uE7FC", "#E8702A", "l 3 20:15, m");
            add("AI Assistant", Category.Assistant, true, "\uE8BD", "#4B5BD7", "m 4 13:25");
            add("Maps", Category.Windows, false, "\uE707", "#3C9A4E", "l 5 17:35");
            add("PDF Converter", Category.Other, true, "\uE8A5", "#B4433A", "c 5 14:10");
            add("Photo Editor", Category.Other, false, "\uE91B", "#2A9BC4", "c, l");
            add("Music Player", Category.Other, false, "\uE8D6", "#C2459E", "m");
            rows = rows.OrderByDescending(r => r.Newest).ToList();

            var reports = Permissions.Select(p => new PermissionReport { Permission = p, Page = p.ToString(), AppsAllowed = true, DesktopAllowed = true,
                Apps = rows.Where(r => r.Uses.ContainsKey(p)).Select(r => new AppUse { Name = r.Name, Id = r.Id, IsDesktop = r.IsDesktop, On = r.IsDesktop ? (bool?)null : true,
                    LastUsed = r.Uses[p].Last, LastUsedText = r.Uses[p].Last == null ? null : r.Uses[p].Last.ToString() }).ToList() }).ToList();
            return new ScanResult { Reports = reports, Rows = rows, Icons = icons };
        }

        static BitmapSource Tile(string glyph, string colour)
        {
            const double size = 96;
            var visual = new DrawingVisual();
            using (DrawingContext d = visual.RenderOpen())
            {
                d.DrawRoundedRectangle(Paint(colour), null, new Rect(0, 0, size, size), 24, 24);
#pragma warning disable 618
                var sign = new FormattedText(glyph, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe Fluent Icons, Segoe MDL2 Assets"), 50, Brushes.White);
#pragma warning restore 618
                d.DrawText(sign, new Point((size - sign.Width) / 2, (size - sign.Height) / 2));
            }
            var picture = new RenderTargetBitmap((int)size, (int)size, 96, 96, PixelFormats.Pbgra32);
            picture.Render(visual);
            picture.Freeze();
            return picture;
        }
    }
}
