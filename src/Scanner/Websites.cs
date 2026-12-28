using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Shushit
{
    /// <summary>The Websites page: the same table as Apps, for what the browser extension has passed on.</summary>
    sealed partial class MainWindow
    {
        Func<List<SiteNotes>> readSites;
        Func<string, bool> isRunning = b => Process.GetProcessesByName(b == "edge" ? "msedge" : b).Length > 0;
        Func<string, bool> linkIsOn = Link.IsOn;
        DispatcherTimer sitesTimer;
        DateTime sitesDrawn;
        /// <summary>What went wrong the last time the way in for the extension was set up, if anything did.</summary>
        string linkTrouble;

        string Folder { get { return Path.GetDirectoryName(Path.GetFullPath(settingsPath)); } }

        void SetLink(bool on)
        {
            linkTrouble = null;
            string program = System.Reflection.Assembly.GetExecutingAssembly().Location;
            try
            {
                if (on) { Link.TurnOn(Folder, program); linkTrouble = Link.Trouble(Folder, program); } else Link.TurnOff(Folder);
            }
            catch (IOException e) { linkTrouble = "Your connection file couldn't be saved: " + e.Message; }
            catch (UnauthorizedAccessException e) { linkTrouble = "Windows didn't allow that: " + e.Message; }
            catch (System.Security.SecurityException e) { linkTrouble = "Windows didn't allow that: " + e.Message; }
            if (linkTrouble != null) Problems.Note("Website names, turning " + (on ? "on" : "off"), linkTrouble);
        }

        /// <summary>Where the connection with the extension stands, in a line or two.</summary>
        string LinkNote()
        {
            const string what = "Shows which site used something, not just the browser. ";
            if (linkTrouble != null) return linkTrouble;
            if (!linkIsOn(Folder)) return what + "Needs the browser extension. The Websites page helps you add it.";
            string heard = HeardFrom(readSites());
            return heard ?? what + "On, but no browser has connected yet. The Websites page shows how.";
        }

        static string HeardFrom(List<SiteNotes> notes)
        {
            if (notes.Count == 0) return null;
            return "Connected to " + Wording.List(notes.Select(n => n.BrowserName).Distinct().OrderBy(n => n).ToList()) + ". Last heard from: " + Wording.When(new Use { Last = notes.Max(n => n.Heard) }, DateTime.Now, CultureInfo.CurrentCulture) + ".";
        }

        List<SiteRow> Sites(List<SiteNotes> notes)
        {
            return SiteRow.Build(notes, isRunning);
        }

        // ---------------------------------------------------------------- The page

        void ShowWebsites()
        {
            Header("Websites", true, true);
            List<SiteNotes> notes = readSites();
            KeepFresh();
            if (notes.Count == 0) { Header("Websites", false); ShowNoWebsites(); return; }
            DateTime now = DateTime.Now, cutoff = AppTable.Cutoff(period, now);
            List<SiteRow> shown = Sites(notes).Where(s => s.UsedSince(only, cutoff)).ToList();

            var filters = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var which = new Permission?[] { null }.Concat(Permissions.Select(p => (Permission?)p)).ToArray();
            Side(filters, InBox(Choices("SiteFilter", which, p => p == null ? "Everything" : p.ToString(), p => p == null ? "All" : p.ToString(), only, p => { only = p; CloseDetails(); Show(); })), Dock.Left);
            TextBlock note = Middle(Text(HeardFrom(notes), S, "Quiet"));
            note.HorizontalAlignment = HorizontalAlignment.Right;
            note.Margin = new Thickness(16, 0, 4, 0);
            Trim(note);
            Id(note, "SiteSummary");
            filters.Children.Add(note);
            page.Children.Add(filters);

            var list = new StackPanel();
            Grid head = TableHead(AppColumns, "Website");
            head.Margin = new Thickness(0, -2, 28, 0);
            list.Children.Add(head);
            foreach (SiteRow site in shown) list.Children.Add(SiteLine(site, cutoff, now));
            if (shown.Count == 0)
            {
                TextBlock none = Text("No website used your " + (only == null ? "mic, camera, location or screen" : Name(only.Value)) + Span() + ".", M, "Quiet");
                none.Margin = new Thickness(0, 12, 0, 12);
                Id(none, "NoSites");
                list.Children.Add(none);
            }
            page.Children.Add(Card(null, null, list));
        }

        /// <summary>Until a browser has connected, the page says what to do next.</summary>
        void ShowNoWebsites()
        {
            bool on = linkIsOn(Folder);
            string extension = ExtensionFolder;
            var words = new StackPanel { Width = 500, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var middle = new Grid();
            middle.Children.Add(words);
            if (on && linkTrouble == null && extension != null) { ShowSteps(words, extension); Fill(middle); return; }
            TextBlock title = Centred(Text(on ? "One step left" : "See what each website uses", L, "Ink"));
            Id(title, "SitesTitle");
            words.Children.Add(title);
            TextBlock note = Centred(Text(linkTrouble ?? (on ? "In your browser, open the Shushit extension and press Connect to the app." : "The browser extension refuses cookie banners, and tells this app which site used your mic, camera, location or screen. Nobody else gets to know."), M, "Quiet"));
            note.Margin = new Thickness(0, 6, 0, 18);
            Id(note, "SitesNote");
            words.Children.Add(note);
            if (!on || linkTrouble != null)
            {
                Button turnOn = Action(linkTrouble != null ? "Try again" : extension != null ? "Add the extension" : "Turn on website names", () => { SetLink(true); Redraw(); }, "TurnOnSites");
                turnOn.Style = (Style)window.FindResource("PrimaryButton");
                turnOn.HorizontalAlignment = HorizontalAlignment.Center;
                words.Children.Add(turnOn);
            }
            Fill(middle);
        }

        /// <summary>Where the installer puts the extension, or nothing if it isn't there. Browsers only let people add it themselves.</summary>
        static string ExtensionFolder
        {
            get
            {
                string folder = Path.Combine(Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location), "extension");
                return File.Exists(Path.Combine(folder, "manifest.json")) ? folder : null;
            }
        }

        void ShowSteps(Panel body, string extension)
        {
            TextBlock title = Centred(Text("Add the browser extension", L, "Ink"));
            Id(title, "SitesTitle");
            body.Children.Add(title);
            TextBlock note = Centred(Text("For Chrome and Edge. It isn't in their stores yet, so you add it by hand.", M, "Quiet"));
            note.Margin = new Thickness(0, 6, 0, 24);
            Id(note, "SitesNote");
            body.Children.Add(note);
            body.Children.Add(Step(1, "In your browser, go to chrome://extensions.", "Copy address", "chrome://extensions", "CopyAddress"));
            body.Children.Add(Step(2, "Turn on Developer mode, then press Load unpacked."));
            body.Children.Add(Step(3, "In the window that opens, paste the folder and press Select Folder.", "Copy folder", extension, "CopyFolder"));
            body.Children.Add(Step(4, "Open Shushit in the browser, then press Connect to the app."));
            TextBlock again = Centred(Text("Already added it? Only step 4 is left.", S, "Quiet"));
            again.Margin = new Thickness(0, 10, 0, 0);
            body.Children.Add(again);
        }

        Grid Step(int number, string text, string button = null, string copy = null, string id = null)
        {
            Grid row = Split("28,*,Auto", "*");
            row.MinHeight = 46;
            Put(row, Middle(Text(number + ".", M, "Quiet")), 0, 0);
            Put(row, Middle(Text(text, M, "Ink")), 1, 0);
            if (button == null) return row;
            Button press = null;
            press = Action(button, () => press.Content = Copy(copy) ? "Copied" : "Didn't copy", id);
            press.MinWidth = 126;
            press.Margin = new Thickness(16, 0, 0, 0);
            Put(row, Middle(press), 2, 0);
            return row;
        }

        /// <summary>Another program can be holding the clipboard.</summary>
        static bool Copy(string text)
        {
            try { Clipboard.SetDataObject(text, true); return true; }
            catch (System.Runtime.InteropServices.ExternalException e) { Problems.Note("Copying", e); return false; }
        }

        System.Windows.Controls.Primitives.ToggleButton SiteLine(SiteRow site, DateTime cutoff, DateTime now)
        {
            Grid row = Split(AppColumns, "52");
            Put(row, Middle(IconAndName(Icon((BitmapSource)null, site.Name, 32), site.Name, "In " + Wording.List(site.Browsers))), 0, 0);
            for (int i = 0; i < Permissions.Length; i++) Put(row, SiteCell(site, Permissions[i], cutoff, now), i + 1, 0);
            return Line("site " + site.Name, "Site" + site.Name, site.Name + (site.IsNow ? ", in use now" : "") + ". Details", row, () => OpenSite(site));
        }

        FrameworkElement SiteCell(SiteRow site, Permission p, DateTime cutoff, DateTime now)
        {
            SiteUse use;
            if (!site.Latest.TryGetValue(p, out use)) return new TextBlock();
            bool live = use.Ended == null;
            TextBlock words = Middle(Text(live ? "Now" : Wording.When(new Use { Last = use.Started }, now, CultureInfo.CurrentCulture), live ? S : M, live ? "OnBright" : use.Started >= cutoff ? "Ink" : "Quiet"));
            Trim(words);
            words.ToolTip = use.Started.ToString("f", CultureInfo.CurrentCulture);
            if (!live) return words;
            Border pill = Pill(words, "Lime", 9);
            pill.Margin = new Thickness(-9, 0, 0, 0);
            pill.HorizontalAlignment = HorizontalAlignment.Left;
            return pill;
        }

        void OpenSite(SiteRow site)
        {
            var body = new StackPanel();
            body.Children.Add(DetailsTop(Icon((BitmapSource)null, site.Name, 36), site.Name));
            Detail(body, "Used in", Wording.List(site.Browsers));
            const int most = 12;
            Id(Detail(body, "What it used", string.Join("\n", site.Uses.Take(most).Select(u => u.Permission + ", " + SiteTime(u))) + (site.Uses.Count > most ? "\nAnd " + (site.Uses.Count - most) + " more" : "")), "SiteUses");
            Detail(body, "To block it", "Open this site in your browser, press the Shushit icon there and choose Block.");
            ShowDetails(DetailsCard(body));
        }

        static string SiteTime(SiteUse use)
        {
            if (use.Ended == null) return "now";
            string when = Wording.When(new Use { Last = use.Started }, DateTime.Now, CultureInfo.CurrentCulture);
            int minutes = (int)Math.Round((use.Ended.Value - use.Started).TotalMinutes);
            return when + (minutes < 1 ? "" : minutes < 60 ? ", for " + minutes + " min" : ", for " + minutes / 60 + " h " + minutes % 60 + " min");
        }

        /// <summary>The websites behind a browser, at the top of its details on the Apps page.</summary>
        void AddSites(Panel body, AppRow app)
        {
            string browser = SiteNotes.BrowserOf(app.Id);
            if (browser == null) return;
            const int most = 3;
            List<SiteRow> sites = Sites(readSites().Where(n => n.Browser == browser).ToList());
            body.Children.Add(Text("Which websites", S, "Quiet"));
            var list = new StackPanel { Margin = new Thickness(0, 6, 0, 10) };
            foreach (SiteRow site in sites.Take(most))
            {
                DockPanel row = IconAndName(Icon((BitmapSource)null, site.Name, 28), site.Name, string.Join(", ", site.Latest.Values.OrderByDescending(u => u.Started).Select(u => u.Permission.ToString())) + ". " + (site.IsNow ? "Now" : Wording.When(new Use { Last = site.Newest }, DateTime.Now, CultureInfo.CurrentCulture)));
                row.Margin = new Thickness(0, 0, 0, 8);
                list.Children.Add(row);
            }
            if (sites.Count == 0) list.Children.Add(Text(LinkIsQuiet() ? "None seen yet." : "Windows can't tell. The Shushit extension can.", M, "Ink"));
            Id(list, "WhichWebsites");
            body.Children.Add(list);
            Button all = Action(sites.Count == 0 && !LinkIsQuiet() ? "Set it up" : "See all websites", () => GoTo(PageName.Websites), "SeeWebsites");
            all.HorizontalAlignment = HorizontalAlignment.Left;
            all.Margin = new Thickness(0, 0, 0, 16);
            body.Children.Add(all);
        }

        /// <summary>True when a browser is connected, so having no websites means there were none.</summary>
        bool LinkIsQuiet() { return readSites().Count > 0; }

        // ---------------------------------------------------------------- Staying up to date

        /// <summary>The extension writes to a file whenever a site starts or stops, so the open page can follow along.</summary>
        void KeepFresh()
        {
            sitesDrawn = SiteNotes.LastChange(Folder);
            if (sitesTimer == null)
            {
                sitesTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                sitesTimer.Tick += delegate
                {
                    if (current != PageName.Websites) { sitesTimer.Stop(); return; }
                    if (!window.IsVisible || SiteNotes.LastChange(Folder) == sitesDrawn) return;
                    Redraw();
                    SiteRow open = openApp == null ? null : Sites(readSites()).FirstOrDefault(s => "site " + s.Name == openApp);
                    if (open != null) OpenSite(open); else CloseDetails();
                };
            }
            sitesTimer.Start();
        }
    }
}
