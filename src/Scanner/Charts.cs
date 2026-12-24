using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace PrivacyScanner
{
    /// <summary>Shared drawing for the overview's charts. Colours come from the window, so they follow the theme.</summary>
    abstract class Chart : FrameworkElement
    {
        ToolTip tip;

        /// <summary>What a screen reader says in place of the picture.</summary>
        public string Summary { set { AutomationProperties.SetName(this, value); AutomationProperties.SetAutomationId(this, GetType().Name); } }

        protected override AutomationPeer OnCreateAutomationPeer() { return new FrameworkElementAutomationPeer(this); }

        protected Brush Paint(string name) { return (Brush)FindResource(name); }

        protected FormattedText Words(string text, double size, string colour)
        {
            var face = new Typeface((FontFamily)GetValue(TextElementFont), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            return new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, face, size, Paint(colour), VisualTreeHelper.GetDpi(this).PixelsPerDip);
        }
        static readonly DependencyProperty TextElementFont = System.Windows.Documents.TextElement.FontFamilyProperty;

        /// <summary>A piece of a ring with softened corners. Angles run clockwise from the top.</summary>
        protected static void Wedge(DrawingContext dc, Brush fill, Point centre, double outer, double inner, double from, double to)
        {
            const double soft = 4;
            double gapOut = soft / 2 / outer * 180 / Math.PI, gapIn = soft / 2 / inner * 180 / Math.PI;
            outer -= soft / 2;
            inner += soft / 2;
            if (to - from <= 2 * gapIn) { double middle = (from + to) / 2; from = middle - gapIn - 0.1; to = middle + gapIn + 0.1; }
            bool large = to - from > 180;
            var shape = new StreamGeometry();
            using (StreamGeometryContext g = shape.Open())
            {
                g.BeginFigure(At(centre, outer, from + gapOut), true, true);
                g.ArcTo(At(centre, outer, to - gapOut), new Size(outer, outer), 0, large, SweepDirection.Clockwise, true, true);
                g.LineTo(At(centre, inner, to - gapIn), true, true);
                g.ArcTo(At(centre, inner, from + gapIn), new Size(inner, inner), 0, large, SweepDirection.Counterclockwise, true, true);
            }
            dc.DrawGeometry(fill, new Pen(fill, soft) { LineJoin = PenLineJoin.Round }, shape);
        }

        static Point At(Point centre, double radius, double degrees)
        {
            double a = degrees * Math.PI / 180;
            return new Point(centre.X + radius * Math.Sin(a), centre.Y - radius * Math.Cos(a));
        }

        /// <summary>Shows a small note by the pointer, or hides it when there is nothing to say.</summary>
        protected void Tell(string text)
        {
            if (tip == null) tip = new ToolTip { PlacementTarget = this, Placement = PlacementMode.Mouse, Style = (Style)FindResource(typeof(ToolTip)) };
            tip.IsOpen = false;
            if (text == null) return;
            tip.Background = Paint("Raised");
            tip.Foreground = Paint("Ink");
            tip.BorderBrush = Paint("Edge");
            tip.FontFamily = (FontFamily)GetValue(TextElementFont);
            tip.Content = text;
            tip.IsOpen = true;
        }

        protected override void OnMouseLeave(MouseEventArgs e) { Tell(null); base.OnMouseLeave(e); }

        protected static string Names(IEnumerable<LastUse> uses)
        {
            string[] names = uses.Select(u => u.ToString()).ToArray();
            return string.Join("\n", names.Take(6)) + (names.Length > 6 ? "\nand " + (names.Length - 6) + " more" : "");
        }
    }

    /// <summary>When apps last used a permission, as a line over time. Point at it, or use the arrow keys, to see which.</summary>
    sealed class Timeline : Chart
    {
        const double Left = 30, Top = 34, Bottom = 24;
        readonly List<Bucket> buckets;
        readonly int busiest, high;
        int at;

        public Timeline(List<Bucket> data)
        {
            buckets = data;
            int most = data.Max(b => b.Uses.Count);
            busiest = at = data.FindLastIndex(b => b.Uses.Count == most);
            high = Math.Max(2, most + most % 2);
            Focusable = true;
            Summary = "Last uses over time. " + string.Join(", ", data.Where(b => b.Uses.Count > 0).Select(b => Label(b) + ": " + b.Uses.Count));
        }

        static string Label(Bucket b) { return b.Start.ToString(b.IsMonth ? "MMM yyyy" : "ddd d MMM", CultureInfo.CurrentCulture); }

        double X(int i) { return Left + 14 + (ActualWidth - Left - 28) * (buckets.Count == 1 ? 0.5 : i / (buckets.Count - 1.0)); }
        double Y(double count) { return Top + (ActualHeight - Top - Bottom) * (1 - count / high); }

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
            if (ActualWidth < 80 || ActualHeight < 80) return;
            foreach (int mark in new[] { 0, high / 2, high })
            {
                FormattedText t = Words(mark.ToString(), 12, "Quiet");
                dc.DrawText(t, new Point(0, Y(mark) - t.Height / 2));
                dc.DrawLine(new Pen(Paint("Edge"), 1), new Point(Left, Y(mark)), new Point(ActualWidth, Y(mark)));
            }

            var line = new StreamGeometry();
            var area = new StreamGeometry();
            using (StreamGeometryContext l = line.Open())
            using (StreamGeometryContext a = area.Open())
            {
                Point last = new Point(X(0), Y(buckets[0].Uses.Count));
                l.BeginFigure(last, false, false);
                a.BeginFigure(new Point(X(0), Y(0)), true, true);
                a.LineTo(last, false, false);
                for (int i = 1; i < buckets.Count; i++)
                {
                    // Level at every point, so the curve never dips below what was counted
                    var next = new Point(X(i), Y(buckets[i].Uses.Count));
                    double middle = (last.X + next.X) / 2;
                    l.BezierTo(new Point(middle, last.Y), new Point(middle, next.Y), next, true, true);
                    a.BezierTo(new Point(middle, last.Y), new Point(middle, next.Y), next, false, true);
                    last = next;
                }
                a.LineTo(new Point(last.X, Y(0)), false, false);
            }
            dc.DrawGeometry(Paint("Area"), null, area);
            dc.DrawGeometry(null, new Pen(Paint("Violet"), 2) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, line);

            // Labels thin out until they fit, always keeping the latest
            double widest = buckets.Max(b => Words(Short(b), 12, "Quiet").Width) + 14, step = buckets.Count < 2 ? widest : X(1) - X(0);
            int every = Math.Max(1, (int)Math.Ceiling(widest / step));
            for (int i = buckets.Count - 1; i >= 0; i -= every)
            {
                FormattedText t = Words(Short(buckets[i]), 12, i == at ? "Ink" : "Quiet");
                dc.DrawText(t, new Point(Math.Min(X(i) - t.Width / 2, ActualWidth - t.Width), ActualHeight - t.Height));
            }

            int count = buckets[at].Uses.Count;
            double x = X(at), y = Y(count);
            dc.DrawRoundedRectangle(Paint("Glass"), null, new Rect(x - 11, y - 12, 22, Y(0) - y + 12), 11, 11);
            dc.DrawEllipse(Paint("Ink"), null, new Point(x, y), 3.5, 3.5);
            FormattedText value = Words(count.ToString(), 12, "OnInk");
            double wide = Math.Max(30, value.Width + 18);
            var pill = new Rect(Math.Min(x - wide / 2, ActualWidth - wide), y - 38, wide, 22);
            dc.DrawRoundedRectangle(Paint("Ink"), null, pill, 11, 11);
            dc.DrawText(value, new Point(pill.X + (wide - value.Width) / 2, pill.Y + (22 - value.Height) / 2));
            if (IsKeyboardFocused) dc.DrawRoundedRectangle(null, new Pen(Paint("Violet"), 2), new Rect(1, 1, ActualWidth - 2, ActualHeight - 2), 8, 8);
        }

        string Short(Bucket b) { return b.Start.ToString(b.IsMonth ? "MMM" : buckets.Count < 10 ? "ddd d" : "d MMM", CultureInfo.CurrentCulture); }

        void Look(int i)
        {
            if (i == at) return;
            at = i;
            InvalidateVisual();
            Tell(Label(buckets[i]) + "\n" + (buckets[i].Uses.Count == 0 ? "No last uses" : Names(buckets[i].Uses)));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            double x = e.GetPosition(this).X;
            Look(Enumerable.Range(0, buckets.Count).OrderBy(i => Math.Abs(X(i) - x)).First());
        }

        protected override void OnMouseLeave(MouseEventArgs e) { at = busiest; InvalidateVisual(); base.OnMouseLeave(e); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.Key != Key.Left && e.Key != Key.Right) return;
            Look(Math.Max(0, Math.Min(buckets.Count - 1, at + (e.Key == Key.Left ? -1 : 1))));
            e.Handled = true;
        }

        protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) { InvalidateVisual(); }
        protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) { Tell(null); InvalidateVisual(); }
    }

    /// <summary>Time of day down the side, days of the week along the bottom.</summary>
    sealed class Heatmap : Chart
    {
        const double Left = 42, Bottom = 24, Gap = 4;
        readonly List<LastUse>[,] cells;
        readonly DayOfWeek first;
        int shown = -1;

        public Heatmap(List<LastUse>[,] data, DayOfWeek firstDay)
        {
            cells = data;
            first = firstDay;
            var busy = new List<string>();
            for (int r = 0; r < Rows; r++) for (int d = 0; d < 7; d++) if (cells[r, d].Count > 0) busy.Add(Label(r, d) + ": " + cells[r, d].Count);
            Summary = "Last uses by day and time. " + string.Join(", ", busy);
        }

        int Rows { get { return cells.GetLength(0); } }
        double Wide { get { return (ActualWidth - Left + Gap) / 7; } }
        double Tall { get { return (ActualHeight - Bottom + Gap) / Rows; } }
        static string Hour(int row) { return DateTime.Today.AddHours(row * Insights.HoursPerBlock).ToString(CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Contains("H") ? "HH:mm" : "h tt", CultureInfo.CurrentCulture); }
        string Day(int column) { return CultureInfo.CurrentCulture.DateTimeFormat.AbbreviatedDayNames[((int)first + column) % 7]; }
        string Label(int row, int column) { return Day(column) + " " + Hour(row) + " to " + Hour((row + 1) % Rows); }

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
            if (ActualWidth < 80 || ActualHeight < 80) return;
            for (int r = 0; r < Rows; r++)
            {
                FormattedText t = Words(Hour(r), 12, "Quiet");
                dc.DrawText(t, new Point(0, r * Tall + (Tall - Gap - t.Height) / 2));
                for (int d = 0; d < 7; d++)
                {
                    int count = cells[r, d].Count;
                    dc.DrawRoundedRectangle(Paint(count == 0 ? "Hatch" : count == 1 ? "VioletDim" : "Violet"), null, new Rect(Left + d * Wide, r * Tall, Wide - Gap, Tall - Gap), 5, 5);
                }
            }
            for (int d = 0; d < 7; d++)
            {
                FormattedText t = Words(Day(d), 12, "Quiet");
                dc.DrawText(t, new Point(Left + d * Wide + (Wide - Gap - t.Width) / 2, ActualHeight - t.Height));
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            Point p = e.GetPosition(this);
            int column = (int)Math.Floor((p.X - Left) / Wide), row = (int)Math.Floor(p.Y / Tall);
            int now = column >= 0 && column < 7 && row >= 0 && row < Rows ? row * 7 + column : -1;
            if (now == shown) return;
            shown = now;
            Tell(now < 0 || cells[row, column].Count == 0 ? null : Label(row, column) + "\n" + Names(cells[row, column]));
        }

        protected override void OnMouseLeave(MouseEventArgs e) { shown = -1; base.OnMouseLeave(e); }
    }

    /// <summary>A ring split into parts, with a number in the middle.</summary>
    sealed class Ring : Chart
    {
        readonly int[] parts;
        readonly string[] colours;
        readonly string label;

        public Ring(int[] values, string[] paints, string under)
        {
            parts = values;
            colours = paints;
            label = under;
            Summary = parts.Sum() + " " + under;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double r = Math.Min(ActualWidth, ActualHeight) / 2;
            if (r < 30) return;
            var c = new Point(ActualWidth / 2, ActualHeight / 2);
            int total = parts.Sum();
            double from = 0;
            if (total == 0) Wedge(dc, Paint("Hatch"), c, r, r * 0.7, 0, 359.9);
            for (int i = 0; i < parts.Length; i++)
            {
                double to = from + parts[i] * 360.0 / total;
                Wedge(dc, Paint(colours[i]), c, r, r * 0.7, from + 1, Math.Min(to - 1, from + 358.9));
                from = to;
            }
            Middle(dc, this, c, total.ToString(), label);
        }

        static void Middle(DrawingContext dc, Ring owner, Point c, string number, string under)
        {
            FormattedText n = owner.Words(number, 34, "Ink"), u = owner.Words(under, 12, "Quiet");
            dc.DrawText(n, new Point(c.X - n.Width / 2, c.Y - (n.Height + u.Height) / 2 - 1));
            dc.DrawText(u, new Point(c.X - u.Width / 2, c.Y + (n.Height - u.Height) / 2 - 1));
        }
    }

    /// <summary>A half ring of pieces, filled up to a percentage.</summary>
    sealed class Gauge : Chart
    {
        const int Pieces = 19;
        readonly int percent;
        readonly string label;

        public Gauge(int value, string under) { percent = value; label = under; Summary = value + "% " + under; }

        protected override void OnRender(DrawingContext dc)
        {
            // Wider than a half circle, so the ends tuck in around the number
            const double spread = 200, each = spread / Pieces;
            double r = Math.Min(ActualWidth / 2, ActualHeight / 1.2);
            if (r < 40) return;
            var c = new Point(ActualWidth / 2, (ActualHeight - r * 1.2) / 2 + r);
            int filled = percent == 0 ? 0 : Math.Max(1, percent * Pieces / 100);
            for (int i = 0; i < Pieces; i++) Wedge(dc, Paint(i < filled ? "Violet" : "Off"), c, r, r * 0.68, -spread / 2 + i * each + 0.9, -spread / 2 + (i + 1) * each - 0.9);
            FormattedText n = Words(percent + "%", 34, "Ink"), u = Words(label, 12, "Quiet");
            dc.DrawText(n, new Point(c.X - n.Width / 2, c.Y - n.Height + 4));
            dc.DrawText(u, new Point(c.X - u.Width / 2, c.Y + 4));
        }
    }

    /// <summary>A stack of bars, one for each app until there are too many to tell apart.</summary>
    sealed class Stack : Chart
    {
        readonly int value, most;
        readonly string colour;

        public Stack(int amount, int highest, string paint, string name) { value = amount; most = highest; colour = paint; Summary = name + ": " + amount; }

        protected override void OnRender(DrawingContext dc)
        {
            const double gap = 3;
            int bars = Math.Max(4, Math.Min(10, most)), filled = value == 0 ? 0 : Math.Max(1, (int)Math.Round(value * (double)bars / Math.Max(bars, most)));
            double tall = (ActualHeight + gap) / bars;
            if (tall < gap + 1) return;
            for (int i = 0; i < bars; i++) dc.DrawRoundedRectangle(Paint(i < filled ? colour : "Off"), null, new Rect(0, ActualHeight - (i + 1) * tall + gap, ActualWidth, tall - gap), 3, 3);
        }
    }
}
