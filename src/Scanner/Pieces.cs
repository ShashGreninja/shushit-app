using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Shushit
{
    /// <summary>The parts every page is built from, so they all share the same sizes, corners and spacing.</summary>
    sealed partial class MainWindow
    {
        /// <summary>The only text sizes: labels, everything else, titles, and the one number a card is about.</summary>
        const double S = 12, M = 14, L = 20, XL = 34;

        // ---------------------------------------------------------------- Before there are results

        TextBlock stepText;
        readonly TextBlock[] stepMarks = new TextBlock[Permissions.Length], stepNames = new TextBlock[Permissions.Length];

        /// <summary>What a page shows in place of results: the scan in progress, or why there are none. "above" is what the page already has over it.</summary>
        bool NothingToShow(double above = 0)
        {
            if (result != null && !scanning) return false;
            var words = new StackPanel { Width = 417, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            if (scanning) Loader(words);
            else if (Welcoming) Welcome(words);
            else
            {
                TextBlock title = Centred(Text(windowsSettingsOpen ? "Close Windows Settings?" : failure != null ? "The scan didn't finish" : "Ready to scan", L, "Ink"));
                Id(title, "EmptyTitle");
                words.Children.Add(title);
                TextBlock note = Centred(Text(failure ?? "See which apps have used your mic, camera, location and screen.", M, "Quiet"));
                note.Margin = new Thickness(0, 6, 0, 18);
                Id(note, "EmptyNote");
                words.Children.Add(note);
                var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
                Button start = Action(windowsSettingsOpen ? "Close it and scan" : failure != null ? "Try again" : "Scan this PC", () => Scan(windowsSettingsOpen || settings.CloseWindowsSettings), "CloseAndScan");
                start.Style = (Style)window.FindResource("PrimaryButton");
                buttons.Children.Add(start);
                if (windowsSettingsOpen)
                {
                    Button always = Action("Always do this", () => { settings.CloseWindowsSettings = true; Save(); Scan(true); });
                    always.Margin = new Thickness(10, 0, 0, 0);
                    buttons.Children.Add(always);
                }
                words.Children.Add(buttons);
            }
            Fill(Card(null, null, words), above);
            return true;
        }

        /// <summary>True until the first scan. Nothing happens before the person has read what it does and pressed the button.</summary>
        bool Welcoming { get { return !settings.Started && result == null && !scanning && failure == null && !windowsSettingsOpen && !Alone; } }

        void Welcome(Panel body)
        {
            TextBlock title = Centred(Text("See which apps use your mic, camera, location and screen", L, "Ink"));
            title.LineHeight = 27;
            Id(title, "EmptyTitle");
            body.Children.Add(title);
#if STORE
            const string what = "Shushit only looks. It never changes anything.";
#else
            const string what = "Turn off what you don't want.\nNothing changes until you say so.";
#endif
            TextBlock note = Centred(Text(what, M, "Quiet"));
            note.Margin = new Thickness(0, 8, 0, 20);
            Id(note, "EmptyNote");
            body.Children.Add(note);
            Button start = Action("Scan this PC", () => Scan(settings.CloseWindowsSettings), "CloseAndScan");
            start.Style = (Style)window.FindResource("PrimaryButton");
            start.HorizontalAlignment = HorizontalAlignment.Center;
            body.Children.Add(start);
            TextBlock how = Centred(Text("It reads this from Windows Settings, out of sight.\nIf you have Settings open, it closes first.", S, "Quiet"));
            how.Margin = new Thickness(0, 18, 0, 0);
            body.Children.Add(how);
        }

        void Loader(Panel body)
        {
            var top = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            TextBlock number = Text("0%", XL, "Ink");
            number.VerticalAlignment = VerticalAlignment.Bottom;
            Side(top, number, Dock.Right);
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 4) };
            TextBlock title = Text(changing ?? "Scanning your PC", L, "Ink");
            Id(title, "EmptyTitle");
            words.Children.Add(title);
            words.Children.Add(stepText = Text(null, M, "Quiet"));
            Id(stepText, "StepText");
            top.Children.Add(words);
            body.Children.Add(top);

            var bar = new ProgressBar();
            bar.ValueChanged += delegate { number.Text = Math.Floor(bar.Value * 100) + "%"; };
            bar.SetBinding(RangeBase.ValueProperty, new Binding("Value") { Source = progress, Mode = BindingMode.OneWay });
            AutomationProperties.SetName(bar, "Scan progress");
            Id(bar, "ScanProgress");
            body.Children.Add(bar);

            Grid steps = Split("Auto,*,Auto,*,Auto,*,Auto", "Auto");
            steps.Margin = new Thickness(0, 16, 0, 28);
            for (int i = 0; i < Permissions.Length; i++)
            {
                var one = new StackPanel { Orientation = Orientation.Horizontal };
                one.Children.Add(stepMarks[i] = Glyph(null, "Quiet", M, new Thickness(0, 0, 8, 0)));
                one.Children.Add(stepNames[i] = Text(Permissions[i].ToString(), M, "Quiet"));
                Put(steps, one, i * 2, 0);
            }
            body.Children.Add(steps);
            body.Children.Add(Centred(Text("Typing may not register until it's done.", S, "Quiet")));
            UpdateSteps();
        }

        /// <summary>Ticks off each permission once it has been read.</summary>
        void UpdateSteps()
        {
            if (stepText == null) return;
            stepText.Text = StepName;
            for (int i = 0; i < Permissions.Length; i++)
            {
                bool done = step > i + 1;
                stepMarks[i].Text = done ? "\uE73E" : Glyphs[Permissions[i]];
                stepMarks[i].SetResourceReference(TextBlock.ForegroundProperty, done ? "Violet" : step == i + 1 ? "Ink" : "Quiet");
                stepNames[i].SetResourceReference(TextBlock.ForegroundProperty, step >= i + 1 ? "Ink" : "Quiet");
            }
        }

        // ---------------------------------------------------------------- Cards, tables and pills

        /// <summary>Every card on every page: a title, something at its end, and what it holds.</summary>
        Border Card(string title, FrameworkElement end, FrameworkElement body)
        {
            var inside = new DockPanel();
            if (title != null)
            {
                // 14 is half a pixel out at 125% scaling, which trims the bottom off a button
                var top = new DockPanel { MinHeight = 20, Margin = new Thickness(0, 0, 0, end is Button ? 12 : 14) };
                if (end != null) Side(top, Middle(end), Dock.Right);
                TextBlock heading = Middle(Text(title, M, "Ink"));
                AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level2);
                top.Children.Add(heading);
                Side(inside, top, Dock.Top);
            }
            inside.Children.Add(body);
            return new Border { Style = (Style)window.FindResource("CardBox"), Child = inside };
        }

        readonly HashSet<string> opened = new HashSet<string>();

        /// <summary>Something most people don't need, behind its title. "hint" says what is in there while it is closed. It stays open until it is closed, even when the page is drawn again.</summary>
        Expander Fold(string id, string title, string hint, FrameworkElement body)
        {
            var top = new DockPanel();
            if (hint != null)
            {
                TextBlock end = Middle(Text(hint, S, "Quiet"));
                Trim(end);
                Side(top, end, Dock.Right);
            }
            TextBlock name = Middle(Text(title, M, "Ink"));
            AutomationProperties.SetHeadingLevel(name, AutomationHeadingLevel.Level2);
            top.Children.Add(name);
            var fold = new Expander { Style = (Style)window.FindResource("Fold"), Header = top, Content = body, IsExpanded = opened.Contains(id), Margin = new Thickness(0, 10, 0, 0) };
            AutomationProperties.SetName(fold, hint == null ? title : title + ", " + hint);
            Id(fold, id);
            fold.Expanded += delegate
            {
                opened.Add(id);
                Animate(body, UIElement.OpacityProperty, 0, 1, 200);
                // Most of these are at the bottom of a page, where opening one would otherwise show nothing
                window.Dispatcher.BeginInvoke(new Action(fold.BringIntoView), DispatcherPriority.Loaded);
            };
            fold.Collapsed += delegate { opened.Remove(id); };
            return fold;
        }

        static Grid TableHead(string columns, string first)
        {
            Grid head = Split(columns, "26");
            Put(head, Text(first, S, "Quiet"), 0, 0);
            for (int i = 0; i < Permissions.Length; i++) Put(head, Text(Permissions[i].ToString(), S, "Quiet"), i + 1, 0);
            return head;
        }

        static DockPanel IconAndName(FrameworkElement icon, string name, string under)
        {
            var both = new DockPanel();
            Side(both, icon, Dock.Left);
            var words = new StackPanel { Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            TextBlock title = Text(name, M, "Ink");
            Trim(title);
            words.Children.Add(title);
            if (under != null)
            {
                TextBlock small = Text(under, S, "Quiet");
                Trim(small);
                words.Children.Add(small);
            }
            both.Children.Add(words);
            return both;
        }

        StackPanel Choices<T>(string id, T[] choices, Func<T, string> label, Func<T, string> key, T chosen, Action<T> choose)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (T c in choices)
            {
                T choice = c;
                var one = new RadioButton { Style = (Style)window.FindResource("Seg"), Content = label(c), GroupName = id, IsChecked = Equals(c, chosen) };
                Id(one, id + key(c));
                one.Checked += delegate { choose(choice); };
                row.Children.Add(one);
            }
            return row;
        }

        /// <summary>Puts a dot before a choice, so the colour it stands for explains itself.</summary>
        static void AddKey(RadioButton choice, string colour)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            Border dot = Swatch(colour);
            dot.Margin = new Thickness(0, 0, 8, 0);
            row.Children.Add(dot);
            row.Children.Add(Middle(new TextBlock { Text = (string)choice.Content }));
            AutomationProperties.SetName(choice, (string)choice.Content);
            choice.Content = row;
        }

        Border InBox(UIElement choices) { return new Border { Style = (Style)window.FindResource("SegBox"), Child = choices }; }

        static Border Pill(TextBlock words, string colour, double side)
        {
            var pill = new Border { Height = 20, CornerRadius = new CornerRadius(10), Padding = new Thickness(side, 0, side, 0), VerticalAlignment = VerticalAlignment.Center, Child = Middle(words) };
            pill.SetResourceReference(Border.BackgroundProperty, colour);
            return pill;
        }

        // ---------------------------------------------------------------- Layout

        /// <summary>A grid from sizes such as "*,10,290".</summary>
        static Grid Split(string columns, string rows)
        {
            var sizes = new GridLengthConverter();
            var grid = new Grid();
            foreach (string c in columns.Split(',')) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = (GridLength)sizes.ConvertFromInvariantString(c) });
            foreach (string r in rows.Split(',')) grid.RowDefinitions.Add(new RowDefinition { Height = (GridLength)sizes.ConvertFromInvariantString(r) });
            return grid;
        }

        static void Put(Grid grid, UIElement child, int column, int row)
        {
            Grid.SetColumn(child, column);
            Grid.SetRow(child, row);
            grid.Children.Add(child);
        }

        static void Side(DockPanel panel, UIElement child, Dock side)
        {
            DockPanel.SetDock(child, side);
            panel.Children.Add(child);
        }

        static T Middle<T>(T element) where T : FrameworkElement { element.VerticalAlignment = VerticalAlignment.Center; return element; }
        static TextBlock Centred(TextBlock t) { t.TextAlignment = TextAlignment.Center; return t; }

        /// <summary>Draws the page again without losing the user's place on it.</summary>
        void Redraw()
        {
            double at = scroller.VerticalOffset;
            Show();
            scroller.ScrollToVerticalOffset(at);
        }

        // ---------------------------------------------------------------- Words and icons

        List<AppRow> Flagged(DateTime cutoff) { return result.Rows.Where(r => Permissions.Any(p => settings.IsWorthALook(r, p, cutoff))).ToList(); }

        static bool UsedSince(AppRow row, Permission p, DateTime cutoff)
        {
            Use use;
            return row.Uses.TryGetValue(p, out use) && use.Since(cutoff);
        }

        string Span() { return period == Period.Week ? " in the last 7 days" : period == Period.Month ? " in the last 30 days" : period == Period.Year ? " in the last year" : ""; }

        static TextBlock Text(string text, double size, string colour)
        {
            var t = new TextBlock { FontSize = size, TextWrapping = TextWrapping.Wrap };
            if (text != null) t.Text = text;
            t.SetResourceReference(TextBlock.ForegroundProperty, colour);
            return t;
        }

        static void Trim(TextBlock t) { t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; }

        TextBlock Glyph(string glyph, string colour, double size, Thickness margin = default(Thickness))
        {
            var t = new TextBlock { Style = (Style)window.FindResource("Glyph"), Margin = margin, FontSize = size };
            if (glyph != null) t.Text = glyph;
            t.SetResourceReference(TextBlock.ForegroundProperty, colour);
            return t;
        }

        FrameworkElement Icon(string id, string name, double size)
        {
            AppRow seen = result == null ? null : result.Rows.FirstOrDefault(r => r.Id == id);
            return seen != null ? Icon(seen, size) : Icon(AppIcon.For(new AppRow { Id = id, IsDesktop = PageParser.IsDesktopId(id) }), name, size);
        }

        FrameworkElement Icon(AppRow app, double size) { return Icon(result.Icons[app], app.Name, size); }

        FrameworkElement Icon(BitmapSource image, string name, double size)
        {
            if (image != null)
            {
                var picture = new Image { Source = image, Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center, ToolTip = name };
                RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
                // Some logos are plain white or black, to suit the Windows theme. Give those a backing they show up on.
                double brightness = AppIcon.Brightness(image);
                if (IsDark ? brightness > 0.12 : brightness < 0.85) return picture;
                picture.Width = picture.Height = size * 0.72;
                picture.HorizontalAlignment = HorizontalAlignment.Center;
                var backing = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size / 4), VerticalAlignment = VerticalAlignment.Center, Child = picture };
                backing.SetResourceReference(Border.BackgroundProperty, "Ink");
                return backing;
            }
            // No icon usually means the app is gone, so its initial stands in
            TextBlock letter = Middle(Text(name.Substring(0, 1).ToUpper(CultureInfo.CurrentCulture), M, "Quiet"));
            letter.HorizontalAlignment = HorizontalAlignment.Center;
            var tile = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size / 4), VerticalAlignment = VerticalAlignment.Center, Child = letter, ToolTip = name };
            tile.SetResourceReference(Border.BackgroundProperty, "Off");
            return tile;
        }

        // ---------------------------------------------------------------- Buttons

        Button Action(string text, Action action, string id = null)
        {
            var b = new Button { Content = text };
            if (id != null) Id(b, id);
            b.Click += delegate
            {
                try { action(); }
                catch (System.ComponentModel.Win32Exception e) { status.Text = "Windows couldn't open that: " + e.Message; }
            };
            return b;
        }

        Button Small(string text, Action action, string id = null)
        {
            Button b = Action(text, action, id);
            b.Margin = new Thickness(0, 0, 8, 8);
            return b;
        }

        Button IconButton(string glyph, string name, Action action, string id)
        {
            Button b = Action(null, action, id);
            b.Style = (Style)window.FindResource("Round");
            b.Width = b.Height = 28;
            b.VerticalAlignment = VerticalAlignment.Center;
            b.Content = Glyph(glyph, "Quiet", 10);
            AutomationProperties.SetName(b, name);
            return b;
        }

        static void Id(DependencyObject element, string id) { AutomationProperties.SetAutomationId(element, id); }
        static void Open(string address) { Process.Start(new ProcessStartInfo(address) { UseShellExecute = true }); }
    }
}
