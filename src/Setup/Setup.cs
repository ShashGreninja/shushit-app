using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;

#if UNINSTALL
[assembly: AssemblyTitle("Shushit uninstaller")]
#else
[assembly: AssemblyTitle("Shushit setup")]
#endif

namespace Shushit
{
    /// <summary>
    /// The installer, and with UNINSTALL the uninstaller: one small window that says what will happen, does it, and says how it went.
    ///   --silent           no window. Ends with 0 when it worked
    ///   --test (folder)    a separate installation inside that folder
    /// </summary>
    static class Setup
    {
        static Place place;
        static Window window;
        static TextBlock title, note, foot;
        static StackPanel options;
        static ProgressBar progress;
        static Button go, close;
        static Action onGo;
        /// <summary>False only while closing the window would leave things half done.</summary>
        static bool mayClose = true, finished;

        [STAThread]
        static int Main(string[] args)
        {
            int at = Array.IndexOf(args, "--test");
            place = new Place(at >= 0 && at + 1 < args.Length ? args[at + 1] : null);
            if (args.Any(a => new[] { "--silent", "/silent", "/s", "/S" }.Contains(a))) return Silent();

            var app = new Application();
            using (Stream xaml = Assembly.GetExecutingAssembly().GetManifestResourceStream("Setup.xaml")) window = (Window)XamlReader.Load(xaml);
            window.FontFamily = new FontFamily(new Uri("pack://application:,,,/"), "./fonts/#Outfit, Segoe UI");
            title = Get<TextBlock>("SetupTitle");
            note = Get<TextBlock>("SetupNote");
            foot = Get<TextBlock>("SetupFoot");
            options = Get<StackPanel>("Options");
            progress = Get<ProgressBar>("Progress");
            go = Get<Button>("Go");
            close = Get<Button>("Close");
            go.Click += delegate { onGo(); };
            close.Click += delegate { window.Close(); };
            Get<Button>("Shut").Click += delegate { window.Close(); };
            window.Closing += (s, e) => e.Cancel = !mayClose;
            First();
            app.Run(window);
#if UNINSTALL
            if (finished) place.RemoveSelf();
#endif
            return finished ? 0 : 1;
        }

        static T Get<T>(string name) where T : class { return (T)window.FindName(name); }

        // ---------------------------------------------------------------- The one page

        static void Say(string heading, string text, string button, Action action, string small = null, string leave = null)
        {
            title.Text = heading;
            note.Text = text;
            foot.Inlines.Clear();
            if (small != null) foot.Inlines.Add(small);
            foot.Visibility = small == null ? Visibility.Collapsed : Visibility.Visible;
            progress.Visibility = Visibility.Collapsed;
            options.Children.Clear();
            go.Content = button;
            onGo = action;
            go.Visibility = button == null ? Visibility.Collapsed : Visibility.Visible;
            close.Content = leave;
            close.Visibility = leave == null ? Visibility.Collapsed : Visibility.Visible;
            go.Focus();
        }

        static CheckBox Option(string text, string about, bool on, string id)
        {
            var words = new StackPanel();
            words.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap });
            if (about != null) words.Children.Add(new TextBlock { Text = about, FontSize = 12, Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap, Foreground = (Brush)window.FindResource("Quiet") });
            var box = new CheckBox { Content = words, IsChecked = on, Margin = new Thickness(0, 0, 0, 12) };
            AutomationProperties.SetName(box, text);
            AutomationProperties.SetAutomationId(box, id);
            options.Children.Add(box);
            return box;
        }

        /// <summary>Shows how far it is while the work is done away from the window.</summary>
        static async Task<bool> Work(string heading, Action<Action<string, double>> work)
        {
            Say(heading, "", null, null);
            progress.BeginAnimation(RangeBase.ValueProperty, null);
            progress.Value = 0;
            progress.Visibility = Visibility.Visible;
            mayClose = false;
            string problem = null;
            try { await Task.Run(() => work((text, part) => window.Dispatcher.BeginInvoke(new Action(() => Reach(text, part))))); }
            catch (SetupException e) { problem = e.Message; }
            catch (IOException e) { problem = e.Message; }
            catch (UnauthorizedAccessException e) { problem = e.Message; }
            catch (Exception e) { problem = "Something unexpected went wrong: " + e.Message; }
            mayClose = true;
            if (problem == null) return true;
            Failed(problem);
            return false;
        }

        static void Reach(string text, double part)
        {
            note.Text = text + ".";
            mayClose = part <= Place.Waiting;
            progress.BeginAnimation(RangeBase.ValueProperty, new DoubleAnimation(part, TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? 220 : 1)));
        }

#if !UNINSTALL
        // ---------------------------------------------------------------- Installing

        static byte[] Packed(string name)
        {
            using (Stream from = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (var to = new MemoryStream())
            {
                from.CopyTo(to);
                return to.ToArray();
            }
        }

        static void First()
        {
            Version old = place.Installed;
            if (old != null && old > Place.Ours)
            {
                Say("You have a newer version", "Shushit " + old.ToString(3) + " is installed. This is " + Place.Ours.ToString(3) + ".", null, null, null, "Close");
                return;
            }
            if (old == null) Say("Install Shushit", "See which apps use your mic, camera, location and screen, and turn off what you don't want.", "Install", Install, "No administrator needed. ");
            else if (old == Place.Ours) Say("Shushit is already installed", "You have version " + old.ToString(3) + ". Installing it again keeps your settings.", "Install again", Install, "");
            else Say("Update Shushit", "From " + old.ToString(3) + " to " + Place.Ours.ToString(3) + ". Your settings stay.", "Update", Install, "");
            foot.Inlines.Add("Read the ");
            foot.Inlines.Add(Linked("privacy policy", "https://shashgreninja.github.io/shushit-site/privacy/"));
            foot.Inlines.Add(" and the ");
            foot.Inlines.Add(Linked("licence", "https://www.gnu.org/licenses/gpl-3.0.html"));
            foot.Inlines.Add(".");
            // An update leaves everything the way it was. Watching has its own switch in the app by then.
            watch = old != null ? null : Option("Watch my mic and camera", "Tells you about unexpected use, and starts with Windows.", false, "Watch");
            desktop = Option("Add a desktop shortcut", null, place.HasDesktop, "Desktop");
            rightClick = Option("Add \"Open in Shush mode\" to the right-click menu", "Opens an app with your mic, camera and location off. In Windows 11 it's under \"Show more options\".", old == null || place.HasRightClick, "RightClick");
        }

        static CheckBox rightClick, desktop, watch;

        static Hyperlink Linked(string text, string address)
        {
            return Linked(text, () =>
            {
                try { Process.Start(new ProcessStartInfo(address) { UseShellExecute = true }); }
                catch (System.ComponentModel.Win32Exception) { note.Text = "Windows couldn't open " + address; }
            });
        }

        static Hyperlink Linked(string text, Action action)
        {
            var link = new Hyperlink(new Run(text)) { Foreground = (Brush)window.FindResource("Ink") };
            link.Click += delegate { action(); };
            return link;
        }

        static async void Install()
        {
            var choices = new Choices { RightClick = rightClick.IsChecked == true, Desktop = desktop.IsChecked == true, Watch = watch != null && watch.IsChecked == true };
            if (!await Work("Installing Shushit", say => place.Install(Packed, choices, say))) return;
            finished = true;
            Say("Shushit is installed", choices.Watch ? "It's watching now, as an icon by the clock. You'll also find it in the Start menu." : "You'll find it in the Start menu.", "Open Shushit", () => { place.Start(); window.Close(); }, "Want it to refuse cookie banners too? ", "Close");
            Hyperlink extension = Linked("Add the browser extension", () => { place.Start("--websites"); window.Close(); });
            AutomationProperties.SetAutomationId(extension, "Extension");
            foot.Inlines.Add(extension);
        }

        static void Failed(string problem) { Say("It didn't install", problem, "Try again", First, null, "Close"); }

        static int Silent()
        {
            try
            {
                if (place.Installed != null && place.Installed > Place.Ours) return 1;
                place.Install(Packed, new Choices { RightClick = place.Installed == null || place.HasRightClick, Desktop = place.HasDesktop }, (text, part) => { });
                return 0;
            }
            catch (Exception) { return 1; }
        }
#else
        // ---------------------------------------------------------------- Uninstalling

        static CheckBox putBack, forget;

        static void First()
        {
            Say("Uninstall Shushit?", "Shush mode ends first if it's on.", "Uninstall", () => Uninstall(putBack.IsChecked == true, forget.IsChecked == true), null, "Cancel");
            putBack = Option("Turn back on what I switched off with Shushit", "Otherwise those apps stay off.", true, "PutBack");
            forget = Option("Delete my settings, rules and history", null, false, "Forget");
        }

        static async void Uninstall(bool back, bool delete)
        {
            bool done = false;
            if (!await Work("Uninstalling Shushit", say => done = place.Uninstall(back, delete, say))) return;
            if (!done)
            {
                Say("Some access is still off", "Shushit couldn't turn everything back on. You can also do that yourself in Windows Settings, under Privacy & security.", "Uninstall anyway", () => Uninstall(false, delete), null, "Cancel");
                return;
            }
            finished = true;
            Say("Shushit is gone", delete ? "Your settings are deleted too." : "Your settings are still here in case you come back.", "Close", () => window.Close());
        }

        static void Failed(string problem) { Say("It didn't uninstall", problem, "Try again", First, null, "Close"); }

        /// <summary>Without a window nobody can be asked, so access that was switched off stays off, as with any other uninstall.</summary>
        static int Silent()
        {
            try
            {
                if (!place.Uninstall(false, false, (text, part) => { })) return 1;
                place.RemoveSelf();
                return 0;
            }
            catch (Exception) { return 1; }
        }
#endif
    }
}
