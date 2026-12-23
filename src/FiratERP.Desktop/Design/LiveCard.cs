using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using FiratERP.Desktop.Common;

namespace FiratERP.Desktop.Design
{
    /// <summary>
    /// Veritabanından beslenen tasarım kartı. İçerik her çizimde <see cref="Build"/> ile güncel veriden kurulur;
    /// satırlar, sekmeler ve düğmeler tıklanabilir. İçerik karta sığmazsa fare tekeriyle kart içinde kayar.
    /// </summary>
    public sealed class LiveCard : Control
    {
        public RectangleF Area { get; }
        private readonly float _z;
        private readonly Action<Painter> _build;
        private readonly List<(Rectangle R, string Name, Action Run)> _hits = new();
        private int _off, _content;
        private BufferedGraphics? _buf; private Size _bufSize;
        private static readonly BufferedGraphicsContext Ctx = new() { MaximumBuffer = new Size(1, 1) };
        /// <summary>Veri veya seçim değişti: kart yeniden kurulur.</summary>
        public void Rebuild() { _buf?.Dispose(); _buf = null; Invalidate(); }
        protected override void Dispose(bool d) { if (d) _buf?.Dispose(); base.Dispose(d); }
        private Rectangle _hover;

        public LiveCard(RectangleF area, float zoom, Action<Painter> build)
        {
            Area = area; _z = zoom; _build = build;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
        }

        public bool CanScroll(int delta) => delta > 0 ? _off > 0 : _off < _content - Height;
        protected override void OnMouseWheel(MouseEventArgs e) { _off = Math.Clamp(_off - e.Delta / 120 * (int)(60 * _z), 0, Math.Max(0, _content - Height)); Rebuild(); base.OnMouseWheel(e); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            var h = _hits.LastOrDefault(x => x.R.Contains(e.Location));
            Cursor = h.Run != null ? Cursors.Hand : Cursors.Default;
            if (h.R != _hover) { _hover = h.R; Rebuild(); }
        }
        protected override void OnMouseLeave(EventArgs e) { if (!_hover.IsEmpty) { _hover = Rectangle.Empty; Rebuild(); } }
        protected override void OnMouseClick(MouseEventArgs e) { if (e.Button == MouseButtons.Left) _hits.LastOrDefault(x => x.R.Contains(e.Location)).Run?.Invoke(); }

        /// <summary>Karttaki tüm tıklanabilir öğeler (otomatik test için).</summary>
        public List<(string Name, Action Run)> Actions()
        {
            using var b = new Bitmap(Math.Max(1, Width), Math.Max(1, Height)); using var g = Graphics.FromImage(b);
            Draw(g); return _hits.Select(h => (h.Name, h.Run)).ToList();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 2 || Height < 2) return;
            if (_buf == null || _bufSize != Size)
            {
                _buf?.Dispose(); using (var g = CreateGraphics()) _buf = Ctx.Allocate(g, ClientRectangle);
                _bufSize = Size; Draw(_buf.Graphics);
            }
            _buf.Render(e.Graphics);
        }

        private void Draw(Graphics g)
        {
            g.Clear(Color.White); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            _hits.Clear();
            var p = new Painter(g, _z, Width, _off, _hits, _hover);
            _build(p);
            _content = p.Bottom + _off;
            if (_off > Math.Max(0, _content - Height)) _off = Math.Max(0, _content - Height);
            if (_content > Height + 4)
            {
                int th = Math.Max(24, Height * Height / _content), ty = (Height - th) * _off / Math.Max(1, _content - Height);
                using var sb = new SolidBrush(Color.FromArgb(200, 206, 212)); g.FillRectangle(sb, Width - (int)(5 * _z), ty, (int)(3 * _z), th);
            }
            using var bg = new SolidBrush(Color.White); using var pen = new Pen(Color.FromArgb(226, 229, 233));
            using var path = Painter.Round(new RectangleF(0, 0, Width - 1, Height - 1), 8 * _z); g.DrawPath(pen, path);
        }
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Width > 2 && Height > 2) using (var path = Painter.Round(new RectangleF(0, 0, Width, Height), 8 * _z)) Region = new Region(path);
        }
    }

    /// <summary>Kart çizim yardımcısı; ölçüler tasarım pikselidir, yukarıdan aşağıya akar.</summary>
    public sealed class Painter
    {
        private static readonly Dictionary<(int, FontStyle), Font> Fonts = new();
        public static readonly Color Ink = Color.FromArgb(27, 31, 36), Soft = Color.FromArgb(87, 96, 106), Mute = Color.FromArgb(110, 119, 129), Teal = Color.FromArgb(21, 124, 131), Line = Color.FromArgb(236, 238, 241),
            Red = Color.FromArgb(179, 38, 30), Orange = Color.FromArgb(194, 94, 0), Green = Color.FromArgb(17, 99, 41);
        public Graphics G { get; }
        private readonly float _z; private readonly int _w; private readonly int _off;
        private readonly List<(Rectangle, string, Action)> _hits; private readonly Rectangle _hover;
        private float _y = 14, _titleY = 14; private const float Pad = 17;
        public float Y { get => _y; set => _y = value; }
        public float Inner => _w / _z - Pad * 2;
        public int Bottom => (int)((_y + 12) * _z) - _off;

        public Painter(Graphics g, float z, int w, int off, List<(Rectangle, string, Action)> hits, Rectangle hover) { G = g; _z = z; _w = w; _off = off; _hits = hits; _hover = hover; }

        private Font F(float px, bool bold = false, bool semi = false)
        {
            var k = ((int)(px * _z * 10) * 4 + (semi ? 1 : 0), bold ? FontStyle.Bold : FontStyle.Regular);
            if (!Fonts.TryGetValue(k, out var f)) Fonts[k] = f = new Font(semi ? "Segoe UI Semibold" : "Segoe UI", px * _z, k.Item2, GraphicsUnit.Pixel);
            return f;
        }
        private Rectangle R(float x, float y, float w, float h) => new((int)(x * _z), (int)(y * _z) - _off, (int)Math.Ceiling(w * _z), (int)Math.Ceiling(h * _z));
        private const TextFormatFlags Base = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        public float Measure(string s, float px, bool semi = false) => TextRenderer.MeasureText(G, s, F(px, false, semi), new Size(9999, 99), Base | TextFormatFlags.SingleLine).Width / _z;

        /// <summary>Metin yazar; wrap ise satır kırar ve kapladığı yüksekliği döner.</summary>
        public float Text(string s, float x, float y, float w, float px, Color c, bool semi = false, bool wrap = false, bool right = false)
        {
            var f = F(px, false, semi); var fl = Base | (wrap ? TextFormatFlags.WordBreak : TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis) | (right ? TextFormatFlags.Right : 0);
            float h = wrap ? TextRenderer.MeasureText(G, s, f, new Size((int)(w * _z), 9999), fl).Height / _z : px * 1.45f;
            TextRenderer.DrawText(G, s, f, R(x, y, w, h + 2), c, fl);
            return h;
        }

        private void Hit(Rectangle r, string name, Action run, bool shade = true)
        {
            _hits.Add((r, name, run));
            if (shade && r == _hover) { using var b = new SolidBrush(Color.FromArgb(24, Teal)); using var p = Round(r, 5 * _z); G.FillPath(b, p); }
        }

        public void Caption(string s) { Text(s.ToUpper(new System.Globalization.CultureInfo("tr-TR")), Pad, _y, Inner - 90, 11, Mute); _titleY = _y; _y += 18; }
        public void Title(string s, string? sub = null) { _titleY = _y; Text(s, Pad, _y, Inner - 100, 14, Ink, true); _y += 21; if (sub != null) { Text(sub, Pad, _y, Inner, 12, Mute); _y += 20; } _y += 4; }
        public void Big(string s) { Text(s, Pad, _y, Inner - 80, 18, Ink, true); _y += 27; }
        public void Sub(string s, Color? c = null) { _y += Text(s, Pad, _y, Inner, 12.5f, c ?? Soft, false, true) + 5; }
        public void TopBadge(string s) { var w = BadgeWidth(s); Badge(s, _w / _z - Pad - w, _titleY); }
        public void TopLink(string s, Action run) { var w = Measure(s, 12.5f, true); var r = R(_w / _z - Pad - w - 4, _titleY - 2, w + 8, 22); Hit(r, s, run); Text(s, _w / _z - Pad - w, _titleY, w + 4, 12.5f, Teal, true); }
        public float BadgeWidth(string s) => Measure(s, 11.5f, true) + 24;
        public void Badge(string s, float x, float y)
        {
            var c = ScreenData.StatusColor(s) ?? (Color.FromArgb(239, 241, 243), Soft); var r = R(x, y, BadgeWidth(s), 20);
            using (var p = Round(r, 10 * _z)) using (var b = new SolidBrush(c.Item1)) G.FillPath(b, p);
            using (var d = new SolidBrush(c.Item2)) G.FillEllipse(d, r.X + 8 * _z, r.Y + r.Height / 2f - 2.5f * _z, 5 * _z, 5 * _z);
            Text(s, x + 17, y + 2, BadgeWidth(s) - 18, 11.5f, c.Item2, true);
        }
        public void Rule() { _y += 5; using var p = new Pen(Line); G.DrawLine(p, Pad * _z, _y * _z - _off, _w - Pad * _z, _y * _z - _off); _y += 9; }
        public void Space(float h) => _y += h;
        public void Section(string s) { _y += 5; Text(s.ToUpper(new System.Globalization.CultureInfo("tr-TR")), Pad, _y, Inner, 11, Mute); _y += 20; }
        public void Field(string k, string v, Color? c = null)
        {
            float kw = Math.Min(118, Inner * .42f);
            float a = Text(k, Pad, _y, kw - 6, 12.5f, Mute, false, true), b = Text(string.IsNullOrWhiteSpace(v) ? "—" : v, Pad + kw, _y, Inner - kw, 12.5f, c ?? Ink, false, true);
            _y += Math.Max(a, b) + 7;
        }
        public void Money(string k, string v, Color? c = null) { Text(k, Pad, _y, Inner - 90, 12.5f, Soft); Text(v, Pad + Inner - 110, _y, 110, 12.5f, c ?? Ink, true, false, true); _y += 23; }

        /// <summary>Liste satırı: başlık, açıklama, sağda metin veya rozet; onay kutusu ve satır düğmeleri isteğe bağlı.</summary>
        public void Row(string title, string? sub = null, string? right = null, string? badge = null, Action? run = null, bool selected = false, bool? check = null, params (string T, Action A, bool P)[] btns)
        {
            float x = Pad, top = _y, rw = 0;
            float bw = btns.Sum(b => Measure(b.T, 12.5f, true) + 26);
            if (right != null) rw = Measure(right, 12.5f, true) + 8; if (badge != null) rw = Math.Max(rw, BadgeWidth(badge) + 8); rw = Math.Max(rw, bw);
            float tx = x + (check != null ? 26 : 0), tw = Inner - (tx - x) - rw;
            float h = 0;
            var probe = TextRenderer.MeasureText(G, title, F(12.8f, false, true), new Size((int)(tw * _z), 999), Base | TextFormatFlags.WordBreak).Height / _z;
            var probe2 = string.IsNullOrEmpty(sub) ? 0 : TextRenderer.MeasureText(G, sub, F(12), new Size((int)(tw * _z), 999), Base | TextFormatFlags.WordBreak).Height / _z;
            h = Math.Max(probe + probe2 + 1, btns.Length > 0 ? 30 : 20);
            var full = R(x - 8, top - 4, Inner + 16, h + 9);
            if (selected) { using var b = new SolidBrush(Color.FromArgb(228, 242, 242)); using var p = Round(full, 6 * _z); G.FillPath(b, p); }
            if (run != null) Hit(full, title, run);
            if (check != null)
            {
                var c = R(x, top + 2, 15, 15); using var p = Round(c, 3 * _z);
                if (check == true) { using var b = new SolidBrush(Teal); G.FillPath(b, p); using var w = new Pen(Color.White, 1.8f * _z); G.DrawLines(w, new[] { new PointF(c.X + 3.5f * _z, c.Y + 7.5f * _z), new PointF(c.X + 6.4f * _z, c.Y + 10.6f * _z), new PointF(c.X + 11.5f * _z, c.Y + 4.6f * _z) }); }
                else { using var pen = new Pen(Color.FromArgb(150, 158, 167), 1.2f); G.DrawPath(pen, p); }
            }
            Text(title, tx, top, tw, 12.8f, Ink, true, true);
            if (probe2 > 0) Text(sub!, tx, top + probe + 1, tw, 12, Mute, false, true);
            if (badge != null) Badge(badge, Pad + Inner - BadgeWidth(badge), top + (right != null ? 17 : 0));
            if (right != null) Text(right, Pad + Inner - rw, top, rw, 12.5f, Ink, true, false, true);
            float bx = Pad + Inner - bw + 6;
            foreach (var b in btns) bx += Btn(b.T, b.A, b.P, bx, top + 1, title) + 6;
            _y = top + h + 11;
        }
        private float Btn(string t, Action a, bool primary, float x, float y, string ctx = "")
        {
            float w = Measure(t, 12.5f, true) + 20; var r = R(x, y, w, 28); using var p = Round(r, 5 * _z);
            using (var b = new SolidBrush(primary ? Teal : Color.White)) G.FillPath(b, p);
            if (!primary) { using var pen = new Pen(Color.FromArgb(205, 210, 216)); G.DrawPath(pen, p); }
            Hit(r, (ctx == "" ? "" : ctx + " · ") + t, a); Text(t, x + 10, y + 5, w - 8, 12.5f, primary ? Color.White : Ink, true); return w;
        }
        public void Buttons(params (string T, Action A, bool P)[] b)
        {
            _y += 5; float x = Pad;
            foreach (var i in b) { float w = Measure(i.T, 12.5f, true) + 20; if (x > Pad && x + w > Pad + Inner) { x = Pad; _y += 34; } x += Btn(i.T, i.A, i.P, x, _y) + 8; }
            _y += 36;
        }
        public void Tabs(string[] names, int active, Action<int> pick)
        {
            float x = Pad;
            for (int i = 0; i < names.Length; i++)
            {
                float w = Measure(names[i], 12.5f, i == active) + 16; int n = i; var r = R(x, _y, w, 27);
                Hit(r, names[i], () => pick(n)); Text(names[i], x + 8, _y + 4, w, 12.5f, i == active ? Teal : Soft, i == active);
                if (i == active) { using var b = new SolidBrush(Teal); G.FillRectangle(b, R(x, _y + 26, w, 2)); }
                x += w + 3;
            }
            _y += 27; using var p = new Pen(Line); G.DrawLine(p, 0, _y * _z - _off, _w, _y * _z - _off); _y += 12;
        }
        public void Bar(string label, double pct, string right, Color? c = null, string? sub = null, Action? run = null)
        {
            float lw = Inner * .36f, rw = 86;
            if (run != null) Hit(R(Pad - 6, _y - 3, Inner + 12, sub != null ? 38 : 25), label, run);
            Text(label, Pad, _y, lw, 12.5f, Ink, true); if (sub != null) Text(sub, Pad, _y + 17, Inner, 11.5f, Mute);
            var t = R(Pad + lw + 6, _y + 6, Inner - lw - rw - 10, 7);
            using (var p = Round(t, 3.5f * _z)) using (var b = new SolidBrush(Color.FromArgb(236, 238, 241))) G.FillPath(b, p);
            var v = Math.Clamp(pct, 0, 1); if (v > .01) { var f = new RectangleF(t.X, t.Y, (float)Math.Max(t.Height, t.Width * v), t.Height); using var p = Round(f, 3.5f * _z); using var b = new SolidBrush(c ?? Teal); G.FillPath(b, p); }
            Text(right, Pad + Inner - rw, _y, rw, 12.5f, Ink, true, false, true); _y += sub != null ? 41 : 28;
        }
        public void Note(string s, bool warn = true)
        {
            float h = TextRenderer.MeasureText(G, s, F(12.3f), new Size((int)((Inner - 24) * _z), 999), Base | TextFormatFlags.WordBreak).Height / _z;
            using (var p = Round(R(Pad, _y, Inner, h + 16), 6 * _z)) using (var b = new SolidBrush(warn ? Color.FromArgb(255, 247, 235) : Color.FromArgb(246, 248, 250))) G.FillPath(b, p);
            Text(s, Pad + 12, _y + 8, Inner - 24, 12.3f, warn ? Color.FromArgb(138, 75, 0) : Soft, false, true); _y += h + 25;
        }
        /// <summary>Tablo hücresi / kutu: serbest konumda dolgu ve ortalı metin.</summary>
        public void Cell(float x, float y, float w, float h, Color back, string text, Color fore, string? name = null, Action? run = null, Color? border = null, float px = 12.5f, bool left = false)
        {
            var r = R(x, y, w, h); using var p = Round(r, 5 * _z); using (var b = new SolidBrush(back)) G.FillPath(b, p);
            if (border != null) { using var pen = new Pen(border.Value, 1.4f * _z); G.DrawPath(pen, p); }
            if (run != null) Hit(r, name ?? text, run);
            var fl = Base | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | (left ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter);
            var inner = Rectangle.Inflate(r, -(int)(6 * _z), -(int)(4 * _z)); var th = TextRenderer.MeasureText(G, text, F(px, false, true), inner.Size, fl).Height;
            if (!left) inner = new Rectangle(inner.X, r.Y + Math.Max(0, (r.Height - th) / 2), inner.Width, Math.Min(th, r.Height)); 
            TextRenderer.DrawText(G, text, F(px, false, true), inner, fore, fl);
        }
        public void VLine(float x, float y1, float y2, Color c, float w = 1) { using var p = new Pen(c, w * _z); G.DrawLine(p, x * _z, y1 * _z - _off, x * _z, y2 * _z - _off); }

        /// <summary>Yan yana iki bilgi: üstte küçük etiket, altta değer.</summary>
        public void Pair((string K, string V) a, (string K, string V) b)
        {
            float w = Inner / 2 - 4; foreach (var (i, x) in new[] { (a, Pad), (b, Pad + w + 8) }) { Text(i.K, x, _y, w, 11.5f, Mute); Text(i.V, x, _y + 15, w, 13, Ink, true); } _y += 38;
        }
        /// <summary>Dikey uçuş profili: tırmanış, düz uçuş, alçalma ve uçağın bulunduğu nokta.</summary>
        public void Profile(FiratERP.Core.Logic.FlightProfile f, double min, float h)
        {
            float x0 = Pad, w = Inner, y0 = _y + 10; PointF P(double m) => new((float)(x0 + w * m / f.AirMinutes) * _z, (float)(y0 + h * (1 - f.Altitude(m) / (f.CruiseFt * 1.12))) * _z - _off); var all = Enumerable.Range(0, 81).Select(i => P(f.AirMinutes * i / 80)).ToList(); var done = all.Take((int)(80 * Math.Clamp(min / f.AirMinutes, 0, 1)) + 1).Append(P(min)).ToList(); float bot = (y0 + h) * _z - _off;
            using (var b = new SolidBrush(Color.FromArgb(18, Teal))) G.FillPolygon(b, all.Append(new PointF(all[^1].X, bot)).Append(new PointF(all[0].X, bot)).ToArray()); if (done.Count > 1) { using var b = new SolidBrush(Color.FromArgb(48, Teal)); G.FillPolygon(b, done.Append(new PointF(done[^1].X, bot)).Append(new PointF(done[0].X, bot)).ToArray()); }
            using (var p = new Pen(Color.FromArgb(150, 170, 180), 1.4f * _z) { DashStyle = DashStyle.Dash }) G.DrawLines(p, all.ToArray()); if (done.Count > 1) using (var p = new Pen(Teal, 2.4f * _z)) G.DrawLines(p, done.ToArray()); var q = P(min); using (var b = new SolidBrush(Color.White)) G.FillEllipse(b, q.X - 7 * _z, q.Y - 7 * _z, 14 * _z, 14 * _z); using (var b = new SolidBrush(Teal)) G.FillEllipse(b, q.X - 5 * _z, q.Y - 5 * _z, 10 * _z, 10 * _z); using (var p = new Pen(Line)) G.DrawLine(p, x0 * _z, bot, (x0 + w) * _z, bot);
            float c1 = (float)(w * f.ClimbMin / f.AirMinutes), c2 = (float)(w * f.DescentMin / f.AirMinutes); Text("Tırmanış", x0, y0 + h + 4, 70, 11, Mute); if (w - c1 - c2 > 60) Text("Düz uçuş", x0 + c1 + (w - c1 - c2) / 2 - 26, y0 + h + 4, 60, 11, Mute); Text("Alçalma", x0 + w - 60, y0 + h + 4, 60, 11, Mute, false, false, true); _y = y0 + h + 28;
        }
        /// <summary>Çizgi grafik (0..n değer) ve hedef çizgisi.</summary>
        public void LineChart(IReadOnlyList<(string L, double V)> d, double min, double max, double target, float h)
        {
            if (d.Count < 2) return; float x0 = Pad + 38, w = Inner - 60, y0 = _y + 8;
            float X(int i) => (x0 + w * i / (d.Count - 1)) * _z; float Yp(double v) => (float)((y0 + h * (1 - (v - min) / (max - min))) * _z) - _off;
            for (int k = 0; k <= 3; k++) { var v = min + (max - min) * k / 3; using var p = new Pen(Line); G.DrawLine(p, x0 * _z, Yp(v), (x0 + w) * _z, Yp(v)); Text("%" + v.ToString("0"), Pad, (Yp(v) + _off) / _z - 9, 34, 12, Mute); }
            using (var p = new Pen(Color.FromArgb(150, 158, 167), 1.2f) { DashStyle = DashStyle.Dash }) G.DrawLine(p, x0 * _z, Yp(target), (x0 + w) * _z, Yp(target));
            var pts = d.Select((v, i) => new PointF(X(i), Yp(Math.Clamp(v.V, min, max)))).ToArray();
            using (var b = new SolidBrush(Color.FromArgb(26, Teal))) G.FillPolygon(b, pts.Append(new PointF(X(d.Count - 1), Yp(min))).Append(new PointF(X(0), Yp(min))).ToArray());
            using (var p = new Pen(Teal, 2.2f * _z)) G.DrawLines(p, pts);
            foreach (var q in pts) { G.FillEllipse(Brushes.White, q.X - 4 * _z, q.Y - 4 * _z, 8 * _z, 8 * _z); using var p = new Pen(Teal, 2 * _z); G.DrawEllipse(p, q.X - 3.5f * _z, q.Y - 3.5f * _z, 7 * _z, 7 * _z); }
            for (int i = 0; i < d.Count; i += 2) Text(d[i].L, X(i) / _z - 16, y0 + h + 7, 40, 12, Mute);
            Text("%" + d[^1].V.ToString("0.0"), X(d.Count - 1) / _z - 14, (pts[^1].Y + _off) / _z - 25, 48, 12.5f, Ink, true);
            _y = y0 + h + 30;
        }
        /// <summary>İkili sütun grafik.</summary>
        public void Columns(IReadOnlyList<(string L, double A, double B)> d, float h)
        {
            if (d.Count == 0) return; var max = d.Max(v => Math.Max(v.A, v.B)) * 1.12; float x0 = Pad + 10, w = Inner - 20, y0 = _y + 14, s = w / d.Count, bw = Math.Min(34, s * .3f);
            for (int i = 0; i < d.Count; i++)
            {
                float cx = x0 + s * (i + .5f); float ha = (float)(h * d[i].A / max), hb = (float)(h * d[i].B / max);
                using (var b = new SolidBrush(Teal)) G.FillRectangle(b, R(cx - bw - 2, y0 + h - ha, bw, ha)); using (var b = new SolidBrush(Color.FromArgb(173, 181, 189))) G.FillRectangle(b, R(cx + 2, y0 + h - hb, bw, hb));
                Text(d[i].A.ToString("0"), cx - bw - 4, y0 + h - ha - 18, 50, 11.5f, Ink, true); Text(d[i].L, cx - 24, y0 + h + 6, 70, 12, Mute);
            }
            _y = y0 + h + 28;
        }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath(); float d = Math.Max(1, Math.Min(rad * 2, Math.Min(r.Width, r.Height)));
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
        }
    }
}
