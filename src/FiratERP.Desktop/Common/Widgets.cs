using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using DevExpress.Utils;
using DevExpress.XtraEditors;

namespace FiratERP.Desktop.Common
{
    /// <summary>Kısa yardımcılar: etiket, düğme, rozet, kart, KPI, liste.</summary>
    public static class Ui
    {
        public static LabelControl Label(string text, float size = 9.75f, FontStyle style = FontStyle.Regular, Color? color = null, bool wrap = false)
        {
            var l = new LabelControl { Text = text, BackColor = Color.Transparent };
            l.Appearance.Font = Theme.F(size, style);
            l.Appearance.ForeColor = color ?? Theme.Text;
            if (wrap)
            {
                l.AutoSizeMode = LabelAutoSizeMode.Vertical;
                l.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
            }
            return l;
        }

        public static LabelControl Section(string text) => Label(text.ToUpper(new System.Globalization.CultureInfo("tr-TR")), 8.25f, FontStyle.Bold, Theme.Subtle);

        public static SimpleButton Button(string text, bool primary = false, EventHandler? click = null, string? imageUri = null)
        {
            var b = new SimpleButton { Text = text, Height = 34, AutoWidthInLayoutControl = true };
            b.Appearance.Font = Theme.F(9.5f, FontStyle.Bold);
            if (primary)
            {
                b.Appearance.BackColor = Theme.Teal;
                b.Appearance.ForeColor = Color.White;
                b.AppearanceHovered.BackColor = Theme.Hex("#0E565C");
                b.AppearanceHovered.ForeColor = Color.White;
            }
            if (imageUri != null) b.ImageOptions.ImageUri.Uri = imageUri;
            var size = TextRenderer.MeasureText(text, b.Appearance.Font);
            b.Width = size.Width + (imageUri != null ? 56 : 36);
            if (click != null) b.Click += click;
            return b;
        }

        /// <summary>Renkli durum rozeti.</summary>
        public static Control Chip(string text, (Color Bg, Color Fg)? colors = null)
        {
            var (bg, fg) = colors ?? Theme.StatusColors(text);
            return new ChipControl { Text = text, ChipBack = bg, ChipFore = fg };
        }

        public static RoundedPanel Card(string? title = null, string? subtitle = null, Control? content = null, Control? headerRight = null)
        {
            var card = new RoundedPanel { Padding = new Padding(16, title == null ? 12 : 50 + (subtitle != null ? 16 : 0), 16, 14) };
            if (title != null)
            {
                var t = Label(title, 11f, FontStyle.Bold);
                t.Location = new Point(16, 14);
                card.Controls.Add(t);
                if (subtitle != null)
                {
                    var s = Label(subtitle, 8.75f, FontStyle.Regular, Theme.Muted);
                    s.Location = new Point(16, 36);
                    card.Controls.Add(s);
                }
                if (headerRight != null)
                {
                    headerRight.Anchor = AnchorStyles.Top | AnchorStyles.Right;
                    card.Controls.Add(headerRight);
                    card.Layout += (_, __) => headerRight.Location = new Point(card.Width - headerRight.Width - 16, 12);
                }
            }
            if (content != null)
            {
                content.Dock = DockStyle.Fill;
                card.Controls.Add(content);
                content.BringToFront();
            }
            return card;
        }

        public static KpiCard Kpi(string label, string value, string footnote, string tone = "neutral", double[]? trend = null, string? delta = null)
            => new KpiCard(label, value, footnote, tone, trend, delta);

        public static Columns KpiRow(params KpiCard[] kpis) => new Columns(kpis);

        /// <summary>Anahtar–değer listesi (detay panelleri).</summary>
        public static Control Fields(params (string Key, string Value)[] rows)
        {
            var t = new TableLayoutPanel { ColumnCount = 2, AutoSize = false, BackColor = Color.Transparent, Dock = DockStyle.Top };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
            int y = 0;
            foreach (var (k, v) in rows)
            {
                t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                var kl = Label(k, 9.25f, FontStyle.Regular, Theme.Muted); kl.Margin = new Padding(0, 4, 8, 4);
                var vl = Label(v, 9.25f, FontStyle.Regular, Theme.Text, wrap: true); vl.Margin = new Padding(0, 4, 0, 4); vl.Dock = DockStyle.Fill;
                t.Controls.Add(kl, 0, y); t.Controls.Add(vl, 1, y); y++;
            }
            t.RowCount = y;
            t.Height = y * 28 + 4;
            return t;
        }

        /// <summary>Simge noktası, başlık, alt metin ve sağda rozet bulunan liste.</summary>
        public static Control List(IEnumerable<(Color Dot, string Title, string Sub, string? Right)> items)
        {
            var p = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Color.Transparent };
            p.Resize += (_, __) => { foreach (Control c in p.Controls) c.Width = p.ClientSize.Width - 4; };
            foreach (var (dot, title, sub, right) in items)
                p.Controls.Add(new ListRow(dot, title, sub, right) { Width = 300 });
            return p;
        }

        public static Control Spacer(int h = 8) => new Panel { Height = h, BackColor = Color.Transparent };
    }

    public class ChipControl : Control
    {
        public Color ChipBack { get; set; }
        public Color ChipFore { get; set; }
        public ChipControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent; Font = Theme.F(8.5f, FontStyle.Bold); Height = 22;
        }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Width = TextRenderer.MeasureText(Text, Font).Width + 26; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = Theme.RoundRect(new RectangleF(0, 0, Width - 1, Height - 1), Height / 2f);
            using var b = new SolidBrush(ChipBack); g.FillPath(b, path);
            using var dot = new SolidBrush(ChipFore); g.FillEllipse(dot, 9, Height / 2f - 3, 6, 6);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(18, 0, Width - 20, Height), ChipFore, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        }
    }

    public class ListRow : Control
    {
        private readonly Color _dot; private readonly string _title, _sub; private readonly string? _right;
        public ListRow(Color dot, string title, string sub, string? right)
        {
            _dot = dot; _title = title; _sub = sub; _right = right;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = 52; BackColor = Theme.Surface; Margin = new Padding(0);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Theme.Surface);
            using (var bg = new SolidBrush(Color.FromArgb(28, _dot))) g.FillEllipse(bg, 0, 10, 30, 30);
            using (var d = new SolidBrush(_dot)) g.FillEllipse(d, 11, 21, 8, 8);
            int rightW = 0;
            if (!string.IsNullOrEmpty(_right))
            {
                var (cb, cf) = Theme.StatusColors(_right);
                using var f = Theme.F(8.25f, FontStyle.Bold);
                rightW = TextRenderer.MeasureText(_right, f).Width + 16;
                var r = new RectangleF(Width - rightW - 2, 15, rightW, 20);
                using var path = Theme.RoundRect(r, 10); using var bb = new SolidBrush(cb); g.FillPath(bb, path);
                TextRenderer.DrawText(g, _right, f, Rectangle.Round(r), cf, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            using var tf = Theme.F(9.5f, FontStyle.Bold); using var sf = Theme.F(8.5f);
            var textW = Width - 42 - rightW - 8;
            TextRenderer.DrawText(g, _title, tf, new Rectangle(40, 8, textW, 20), Theme.Text, TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, _sub, sf, new Rectangle(40, 27, textW, 18), Theme.Muted, TextFormatFlags.EndEllipsis);
            using var pen = new Pen(Theme.Hex("#EEF0F2")); g.DrawLine(pen, 0, Height - 1, Width, Height - 1);
        }
    }

    /// <summary>Gösterge kartı: etiket, büyük değer, küçük trend çizgisi ve dipnot.</summary>
    public class KpiCard : RoundedPanel
    {
        private readonly string _label, _value, _foot, _tone; private readonly double[]? _trend; private readonly string? _delta;
        public KpiCard(string label, string value, string foot, string tone, double[]? trend, string? delta)
        {
            _label = label; _value = value; _foot = foot; _tone = tone; _trend = trend; _delta = delta;
            Padding = new Padding(0); Radius = 12;
        }

        private Color ValueColor => _tone switch { "good" => Theme.Good.Fg, "warn" => Theme.Warn.Fg, "bad" => Theme.Bad.Fg, _ => Theme.Text };
        private (Color, Color) Tint => _tone switch { "good" => Theme.Good, "warn" => (Theme.Warn.Bg, Theme.Hex("#C25E00")), "bad" => (Theme.Bad.Bg, Theme.Hex("#C42B1C")), _ => (Theme.TealSoft, Theme.Teal) };

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            var (tb, tf) = Tint;
            using (var b = new SolidBrush(tb)) { using var p = Theme.RoundRect(new RectangleF(16, 16, 28, 28), 8); g.FillPath(b, p); }
            using (var b = new SolidBrush(tf)) g.FillEllipse(b, 26, 26, 8, 8);
            using var lf = Theme.F(9f); using var vf = Theme.F(18f, FontStyle.Bold); using var ff = Theme.F(8.5f);
            TextRenderer.DrawText(g, _label, lf, new Rectangle(52, 14, Width - 60, 32), Theme.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, _value, vf, new Point(14, 46), ValueColor);
            int fx = 16;
            if (_delta != null)
            {
                using var df = Theme.F(8f, FontStyle.Bold);
                var w = TextRenderer.MeasureText(_delta, df).Width + 10;
                var r = new RectangleF(fx, Height - 28, w, 18);
                using var p = Theme.RoundRect(r, 4); using var bb = new SolidBrush(_delta.StartsWith("+") ? Theme.Good.Bg : Theme.Warn.Bg); g.FillPath(bb, p);
                TextRenderer.DrawText(g, _delta, df, Rectangle.Round(r), _delta.StartsWith("+") ? Theme.Good.Fg : Theme.Warn.Fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                fx += w + 6;
            }
            TextRenderer.DrawText(g, _foot, ff, new Rectangle(fx, Height - 29, Width - fx - 10, 20), Theme.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (_trend is { Length: > 1 })
            {
                var r = new RectangleF(Width - 92, 52, 76, 24);
                double lo = _trend.Min(), hi = _trend.Max(), rng = hi - lo == 0 ? 1 : hi - lo;
                var pts = _trend.Select((v, i) => new PointF(r.X + i * r.Width / (_trend.Length - 1), (float)(r.Bottom - (v - lo) / rng * r.Height))).ToArray();
                using var pen = new Pen(_tone == "warn" ? Theme.Hex("#C25E00") : Theme.Teal, 1.8f) { LineJoin = LineJoin.Round };
                g.DrawLines(pen, pts);
            }
        }
    }

    /// <summary>Sayfa başlığı: konum yolu, başlık, alt başlık ve sağda işlem düğmeleri.</summary>
    public class PageHeader : Panel
    {
        private readonly FlowLayoutPanel _actions;
        public PageHeader(string crumb, string title, string subtitle, params Control[] actions)
        {
            Height = 84; BackColor = Theme.Canvas; Dock = DockStyle.Top; Padding = new Padding(4, 0, 4, 0);
            var c = Ui.Label(crumb, 8.75f, FontStyle.Regular, Theme.Subtle); c.Location = new Point(4, 4);
            var t = Ui.Label(title, 16f, FontStyle.Bold); t.Location = new Point(2, 20);
            var s = Ui.Label(subtitle, 9.25f, FontStyle.Regular, Theme.Muted); s.Location = new Point(4, 58);
            _actions = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Right, Width = 520, BackColor = Color.Transparent, Padding = new Padding(0, 28, 0, 0), WrapContents = false };
            for (int i = actions.Length - 1; i >= 0; i--) { actions[i].Margin = new Padding(8, 0, 0, 0); _actions.Controls.Add(actions[i]); }
            Controls.AddRange(new Control[] { c, t, s, _actions });
        }
    }

    /// <summary>İnce ilerleme çubuğu (yüzde etiketiyle).</summary>
    public class ProgressLine : Control
    {
        public double Value { get; set; }
        public Color BarColor { get; set; } = Theme.Teal;
        public string? Caption { get; set; }
        public ProgressLine() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); Height = 38; BackColor = Theme.Surface; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent?.BackColor ?? Theme.Surface);
            if (Caption != null)
            {
                using var f = Theme.F(9f);
                TextRenderer.DrawText(g, Caption, f, new Point(0, 0), Theme.Text);
            }
            var r = new RectangleF(0, Height - 10, Width - 1, 7);
            using (var p = Theme.RoundRect(r, 3.5f)) using (var b = new SolidBrush(Theme.Hex("#EBEDF0"))) g.FillPath(b, p);
            var w = (float)(r.Width * Math.Clamp(Value, 0, 1));
            if (w > 2) using (var p = Theme.RoundRect(new RectangleF(r.X, r.Y, w, r.Height), 3.5f)) using (var b = new SolidBrush(BarColor)) g.FillPath(b, p);
        }
    }
}
