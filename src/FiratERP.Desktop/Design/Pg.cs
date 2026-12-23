using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace FiratERP.Desktop.Design
{
    /// <summary>
    /// Akışkan sayfa kurucu. Ölçüler tasarım pikselidir ve o anki ekran genişliğine göre hesaplanır;
    /// sonuç DevExpress HTML-CSS şablonudur ve <see cref="DesignRegion"/> içinde gösterilir.
    /// </summary>
    public sealed class Pg
    {
        public const string Navy = "#10283F", Ink = "#14202B", Soft = "#57606A", Mute = "#6E7781", Teal = "#157C83", TealSoft = "#E4F2F2", Line = "#E6EAEE", Bg = "#F5F7F9", White = "#FFFFFF", Red = "#B3261E", Green = "#116329", Orange = "#A85500", Gold = "#C9A35A";
        public static readonly CultureInfo Tr = new("tr-TR");
        public float W { get; } public float Z { get; }
        /// <summary>Dikey akış konumu.</summary>
        public float Y;
        private readonly StringBuilder _h = new(); private int _zi = 2;
        private readonly CaptureMeta _m = new(); private readonly Dictionary<string, Image?> _img = new();
        public Dictionary<ClickMeta, Action> Actions { get; } = new();
        /// <summary>Şablondaki kutu adı (in0…) → formdaki alan adı.</summary>
        public Dictionary<string, string> Fields { get; } = new();
        private readonly IDictionary<string, string>? _values;

        public Pg(float width, float zoom, IDictionary<string, string>? values = null) { W = width; Z = zoom; _values = values; }

        private static string N(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        private static string Esc(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("${", "$ {");
        private string Pos(float x, float y, float w, float h) => $"left:{N(x)}px;top:{N(y)}px;width:{N(w)}px;height:{N(h)}px;";

        // ------------------------------------------------------------------ temel öğeler
        public void Box(float x, float y, float w, float h, string? fill, float r = 0, string? border = null, bool shadow = false, float bw = 1)
        {
            _h.Append($"<div class=\"n\" style=\"{Pos(x, y, w, h)}{(fill != null ? "background-color:" + fill + ";" : "")}");
            if (border != null) foreach (var s in new[] { "top", "right", "bottom", "left" }) _h.Append($"border-{s}:{N(bw)}px solid {border};");
            if (r > 0) _h.Append($"border-radius:{N(r)}px {N(r)}px {N(r)}px {N(r)}px;");
            if (shadow) _h.Append("box-shadow:0px 6px 18px 0px rgba(16, 40, 63, 0.07);");
            _h.Append($"z-index:{_zi++}\"></div>");
        }
        public void Card(float x, float y, float w, float h, float r = 14) => Box(x, y, w, h, White, r, Line, true);
        public void HLine(float x, float y, float w, string c = Line) => Box(x, y, w, 1, c);

        private static readonly Dictionary<(int, bool), Font> Fonts = new();
        private static Font F(float px, bool bold) { var k = ((int)(px * 10), bold); if (!Fonts.TryGetValue(k, out var f)) Fonts[k] = f = new Font("Segoe UI", px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); return f; }
        private const TextFormatFlags TF = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        private static readonly Graphics MeasureG = Graphics.FromHwnd(IntPtr.Zero);
        public float Measure(string s, float size, bool bold = false) => string.IsNullOrEmpty(s) ? 0 : TextRenderer.MeasureText(MeasureG, s, F(size * Z, bold), new Size(99999, 999), TF).Width / Z;

        /// <summary>Tek satır metin. w verilirse sığmayan kısım üç noktayla kesilir. align: 0 sol, 1 orta, 2 sağ (w genişliğinde).</summary>
        public float T(string s, float x, float y, float size, string color = Ink, bool bold = false, float w = 0, int align = 0)
        {
            s ??= ""; if (w > 0) s = Fit(s, w, size, bold); float tw = Measure(s, size, bold); if (align == 1) x += (w - tw) / 2; else if (align == 2) x += w - tw;
            _h.Append($"<div class=\"t\" style=\"left:{N(x)}px;top:{N(y)}px;font-family:Segoe UI;font-size:{N(size)}px;color:{color};{(bold ? "font-weight:bold;" : "")}z-index:{_zi++}\">{Esc(s)}</div>"); return tw;
        }
        private string Fit(string s, float w, float size, bool bold) { if (Measure(s, size, bold) <= w + 1) return s; int n = s.Length; while (n > 1 && Measure(s[..n].TrimEnd() + "…", size, bold) > w) n--; return s[..n].TrimEnd() + "…"; }

        /// <summary>Satır kıran metin; kapladığı yüksekliği döner.</summary>
        public float Wrap(string s, float x, float y, float w, float size, string color = Soft, bool bold = false, float lh = 1.5f, int max = 99, int align = 0)
        {
            var lines = new List<string>();
            foreach (var para in (s ?? "").Split('\n'))
            {
                var cur = ""; foreach (var word in para.Split(' ')) { var t = cur == "" ? word : cur + " " + word; if (Measure(t, size, bold) > w && cur != "") { lines.Add(cur); cur = word; } else cur = t; }
                lines.Add(cur);
            }
            for (int i = 0; i < Math.Min(max, lines.Count); i++) T(lines[i] + (i == max - 1 && lines.Count > max ? "…" : ""), x, y + i * size * lh, size, color, bold, align == 0 ? 0 : w, align);
            return Math.Min(max, lines.Count) * size * lh;
        }

        public void Img(Image? im, float x, float y, float w, float h)
        {
            if (im == null) return; var k = "p" + _img.Count; _img[k] = im;
            _h.Append($"<img class=\"n\" src=\"${{{k}}}\" style=\"{Pos(x, y, w, h)}z-index:{_zi++}\"/>");
        }

        public void Hit(float x, float y, float w, float h, string label, Action run)
        {
            var c = new ClickMeta { id = "h" + _m.clicks.Count, label = label, x = x, y = y, w = w, h = h }; _m.clicks.Add(c); Actions[c] = run;
        }

        public void In(string field, float x, float y, float w, float h, string placeholder = "", string value = "", float size = 14, bool password = false, string bg = "#FFFFFF", string color = Ink)
        {
            var n = "in" + _m.inputs.Count; Fields[n] = field; if (_values != null && _values.TryGetValue(field, out var v)) value = v;
            _m.inputs.Add(new InputMeta { name = n, type = password ? "password" : "text", placeholder = placeholder, value = value, fontSize = size, color = color, bg = bg, x = x, y = y, w = w, h = h });
            _h.Append($"<input name=\"{n}\" class=\"n\" style=\"{Pos(x, y, w, h)}z-index:{_zi++}\"/>");
        }

        // ------------------------------------------------------------------ bileşenler
        /// <summary>Etiketli giriş alanı (56 px).</summary>
        public void Input(string label, string field, float x, float y, float w, string placeholder = "", string value = "", bool password = false, string? icon = null, bool error = false)
        {
            Box(x, y, w, 56, White, 10, error ? Red : "#D5DBE1"); float ix = x + 14; if (icon != null) { Ico(icon, x + 14, y + 18, 20, Mute); ix += 30; }
            T(label, ix, y + 7, 11.5f, error ? Red : Mute); In(field, ix, y + 25, x + w - ix - 12, 22, placeholder, value, 14.5f, password);
        }
        public float Btn(string text, float x, float y, Action run, bool primary = true, string? icon = null, float h = 42, float w = 0, bool enabled = true, string? label = null)
        {
            float tw = Measure(text, 14, true), iw = icon != null ? 26 : 0; if (w <= 0) w = tw + iw + 36;
            if (primary) Img(Gradient(w, h, h / 2.6f, enabled ? "#1B9097" : "#B8C2CB", enabled ? "#12405C" : "#A6B1BB", 20), x, y, w, h); else Box(x, y, w, h, White, h / 2.6f, "#CFD6DD");
            float sx = x + (w - tw - iw) / 2; var c = primary ? White : Navy; if (icon != null) Ico(icon, sx, y + h / 2 - 9, 18, c);
            T(text, sx + iw, y + h / 2 - 9.6f, 14, c, true); if (enabled) Hit(x, y, w, h, label ?? text, run); return w;
        }
        public float Link(string text, float x, float y, Action run, bool right = false, float size = 13.5f, string? label = null) { var w = Measure(text, size, true); if (right) x -= w; T(text, x, y, size, Teal, true); Hit(x - 6, y - 5, w + 12, size + 15, label ?? text, run); return w; }
        public float Chip(string text, float x, float y, bool on, Action run, string? label = null) { float w = Measure(text, 13, on) + 26; Box(x, y, w, 32, on ? Navy : White, 16, on ? Navy : "#D5DBE1"); T(text, x + 13, y + 6.5f, 13, on ? White : Soft, on); Hit(x, y, w, 32, label ?? text, run); return w; }
        public float Badge(string s, float x, float y, bool right = false)
        {
            var c = ScreenData.StatusColor(s) ?? (Color.FromArgb(239, 241, 243), Color.FromArgb(87, 96, 106)); float w = Measure(s, 12, true) + 26; if (right) x -= w;
            Box(x, y, w, 24, Css(c.Item1), 12); Box(x + 10, y + 9, 6, 6, Css(c.Item2), 3); T(s, x + 20, y + 3.5f, 12, Css(c.Item2), true); return w;
        }
        public static string Css(Color c) => $"rgb({c.R}, {c.G}, {c.B})";
        public float Note(string s, float x, float y, float w, bool warn = false, string icon = "info")
        {
            var probe = new Pg(w, Z).Wrap(s, 0, 0, w - 58, 13); Box(x, y, w, probe + 24, warn ? "#FFF7EB" : "#F1F6F8", 10); Ico(icon, x + 14, y + 12, 18, warn ? Orange : Teal); Wrap(s, x + 42, y + 12, w - 58, 13, warn ? "#7A4300" : Soft); return probe + 24;
        }
        public void Stepper(string[] steps, int cur, float x, float y, float w)
        {
            float sw = w / steps.Length;
            for (int i = 0; i < steps.Length; i++)
            {
                float cx = x + i * sw; bool done = i < cur, on = i == cur; Box(cx, y, 28, 28, done || on ? Teal : White, 14, done || on ? Teal : "#CFD6DD");
                if (done) Ico("check", cx + 6, y + 6, 16, White); else T((i + 1).ToString(), cx, y + 5, 13, on ? White : Mute, true, 28, 1);
                var tw = T(steps[i], cx + 38, y + 4.5f, 14, on ? Navy : done ? Soft : Mute, on); if (i < steps.Length - 1) Box(cx + 50 + tw, y + 13.5f, Math.Max(8, sw - tw - 64), 1.5f, done ? Teal : "#D9DFE4");
            }
        }
        public void Check(float x, float y, bool on, string label, Action run, float w)
        {
            Box(x, y, 20, 20, on ? Teal : White, 5, on ? Teal : "#AEB8C1"); if (on) Ico("check", x + 3, y + 3, 14, White); var h = Wrap(label, x + 30, y + 0.5f, w - 30, 13.5f, Ink); Hit(x, y - 4, w, Math.Max(28, h + 8), label, run);
        }

        // ------------------------------------------------------------------ hazır görseller (önbellekli)
        private static readonly Dictionary<string, Bitmap> Bmp = new();
        private Bitmap Cached(string key, float w, float h, Action<Graphics> draw)
        {
            int pw = Math.Max(1, (int)Math.Ceiling(w * Z)), ph = Math.Max(1, (int)Math.Ceiling(h * Z)); key += $"|{pw}x{ph}";
            if (Bmp.TryGetValue(key, out var b)) return b; b = new Bitmap(pw, ph, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(b)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.ScaleTransform(pw / w, ph / h); draw(g); }
            return Bmp[key] = b;
        }
        public static GraphicsPath Round(float x, float y, float w, float h, float r) { var p = new GraphicsPath(); if (r <= 0) { p.AddRectangle(new RectangleF(x, y, w, h)); return p; } float d = Math.Min(r * 2, Math.Min(w, h)); p.AddArc(x, y, d, d, 180, 90); p.AddArc(x + w - d, y, d, d, 270, 90); p.AddArc(x + w - d, y + h - d, d, d, 0, 90); p.AddArc(x, y + h - d, d, d, 90, 90); p.CloseFigure(); return p; }
        public static Color Hex(string s) => ColorTranslator.FromHtml(s);
        public Bitmap Gradient(float w, float h, float r, string a, string b, float angle = 0, bool glow = false) => Cached($"g{a}{b}{r}{angle}{glow}", w, h, g =>
        {
            using var p = Round(0, 0, w, h, r); using var br = new LinearGradientBrush(new RectangleF(-1, -1, w + 2, h + 2), Hex(a), Hex(b), angle); g.FillPath(br, p); if (!glow) return;
            g.SetClip(p); using var e = new GraphicsPath(); e.AddEllipse(w * .45f, -h * .9f, w * .8f, h * 1.8f); using var pg = new PathGradientBrush(e) { CenterColor = Color.FromArgb(120, 38, 118, 160), SurroundColors = new[] { Color.Transparent } }; g.FillPath(pg, e);
        });
        /// <summary>Şehir fotoğrafı (yuvarlatılmış, altı koyulaşan). Fotoğraf yoksa null.</summary>
        public Bitmap? Photo(string name, float w, float h, float r, bool shade = true)
        {
            var file = Path.Combine(AppContext.BaseDirectory, "Assets", "Sehirler", name + ".jpg"); if (!File.Exists(file)) return null;
            return Cached($"f{name}{r}{shade}", w, h, g =>
            {
                using var src = Image.FromFile(file); float k = Math.Max(w / src.Width, h / src.Height), sw = w / k, sh = h / k; using var p = Round(0, 0, w, h, r);
                using var full = new Bitmap((int)Math.Ceiling(w * Z), (int)Math.Ceiling(h * Z)); using (var q = Graphics.FromImage(full)) { q.InterpolationMode = InterpolationMode.HighQualityBicubic; q.DrawImage(src, new RectangleF(0, 0, full.Width, full.Height), new RectangleF((src.Width - sw) / 2, (src.Height - sh) * .4f, sw, sh), GraphicsUnit.Pixel); }
                using var tb = new TextureBrush(full, WrapMode.TileFlipXY); tb.ScaleTransform(w / full.Width, h / full.Height); g.FillPath(tb, p); if (!shade) return;
                using var lg = new LinearGradientBrush(new RectangleF(0, h * .3f, w, h * .72f), Color.FromArgb(0, 8, 20, 32), Color.FromArgb(215, 8, 20, 32), 90f); g.SetClip(p); g.FillRectangle(lg, 0, h * .31f, w, h * .7f);
            });
        }
        private static readonly Dictionary<string, Image?> Files = new();
        public static Image? FromFile(string rel) { if (!Files.TryGetValue(rel, out var i)) { var p = Path.Combine(AppContext.BaseDirectory, rel); Files[rel] = i = File.Exists(p) ? new Bitmap(new MemoryStream(File.ReadAllBytes(p))) : null; } return i; }

        /// <summary>24×24 ızgarada çizgi simgeler: P = kırık çizgi, Z = kapalı çokgen, E = elips, A = yay, R = yuvarlak dikdörtgen, D = dolu daire.</summary>
        private static readonly Dictionary<string, string> Icons = new()
        {
            ["home"] = "P3,11 12,3 21,11;P5,9.5 5,20 10,20 10,14 14,14 14,20 19,20 19,9.5", ["ticket"] = "Z3,7 21,7 21,10.5 19.5,12 21,13.5 21,17 3,17 3,13.5 4.5,12 3,10.5;P14,7 14,9;P14,11 14,13;P14,15 14,17", ["pin"] = "A5,3,14,14,150,240;P5.9,13.4 12,21 18.1,13.4;E12,10,2.5,2.5",
            ["star"] = "Z12,3 14.7,8.8 21,9.6 16.4,14 17.6,20.3 12,17.2 6.4,20.3 7.6,14 3,9.6 9.3,8.8", ["radar"] = "E12,12,9,9;E12,12,4.5,4.5;P12,12 18,6", ["help"] = "E12,12,9,9;A9,7,6,6,180,215;P12,12.6 12,14;D12,17,1.1", ["sliders"] = "P4,7 20,7;P4,17 20,17;E9,7,2.2,2.2;E15,17,2.2,2.2",
            ["search"] = "E11,11,7,7;P16.2,16.2 21,21", ["bell"] = "A6,3,12,12,180,180;P6,9 6,13 4,17 20,17 18,13 18,9;A9.5,17,5,4,0,180", ["spark"] = "Z11,3 12.8,9.2 19,11 12.8,12.8 11,19 9.2,12.8 3,11 9.2,9.2;P19,16 19,21;P16.5,18.5 21.5,18.5", ["logout"] = "P10,4 4,4 4,20 10,20;P9,12 21,12;P16.5,7.5 21,12 16.5,16.5",
            ["back"] = "P14.5,5 7.5,12 14.5,19", ["fwd"] = "P9.5,5 16.5,12 9.5,19", ["down"] = "P6,9.5 12,15.5 18,9.5", ["min"] = "P5,12 19,12", ["close"] = "P6,6 18,18;P18,6 6,18", ["swap"] = "P4,8 20,8;P16,4 20,8 16,12;P20,16 4,16;P8,12 4,16 8,20",
            ["cal"] = "R4,5,16,15,2;P4,10 20,10;P8,3 8,7;P16,3 16,7", ["users"] = "E9,8,3.5,3.5;A2.5,14,13,12,180,180;A14,4.7,6.5,6.5,250,230;A13,14,9,11,270,90", ["user"] = "E12,8,4,4;A4,14.5,16,14,180,180", ["plane"] = "Z21,12 14,10 9,3 7,3 9.5,9.8 5,9.6 3.4,7.6 2,7.8 3.2,12 2,16.2 3.4,16.4 5,14.4 9.5,14.2 7,21 9,21 14,14", ["bag"] = "R5,8,14,12,2;P9,8 9,4 15,4 15,8;P9.5,11.5 9.5,16.5;P14.5,11.5 14.5,16.5",
            ["check"] = "P4.5,12.5 9.5,17.5 19.5,7", ["plus"] = "P12,5 12,19;P5,12 19,12", ["card"] = "R3,5,18,14,2.5;P3,10 21,10;P7,15 11,15", ["bank"] = "P3,9 12,4 21,9 3,9;P6,9 6,17;P12,9 12,17;P18,9 18,17;P3,20 21,20", ["lock"] = "R5,11,14,9,2;A8,4,8,10,180,180;P8,9 8,11;P16,9 16,11;D12,15.5,1.3", ["shield"] = "Z12,3 20,6 20,12 17,17.5 12,21 7,17.5 4,12 4,6;P8.5,12 11,14.5 15.5,9.5",
            ["seat"] = "P7,4 9,13 17,13 18,20;P7,20 7.5,16.5 16,16.5;P11,9 16,9", ["clock"] = "E12,12,9,9;P12,7 12,12 15.5,14", ["food"] = "P7,3 7,21;P4,3 4,8 7,10.5 10,8 10,3;P17,21 17,3 14,8 14,13 17,13", ["key"] = "E8,15,4.5,4.5;P11.2,11.8 20,3;P16,7 19,10", ["list"] = "P8,6 21,6;P8,12 21,12;P8,18 21,18;D4,6,1.2;D4,12,1.2;D4,18,1.2",
            ["wallet"] = "R3,6,18,13,2.5;P3,10 21,10;D16.5,14.5,1.3", ["info"] = "E12,12,9,9;P12,11 12,16.5;D12,7.8,1.1", ["edit"] = "Z4,20 5,15.5 16,4.5 19.5,8 8.5,19;P13.5,7 17,10.5", ["heart"] = "P12,20 4,12;A3,5,9,9,140,220;A12,5,9,9,180,220;P20,12 12,20", ["print"] = "P7,9 7,3 17,3 17,9;R3,9,18,8,2;P7,14 17,14 17,21 7,21 7,14", ["mail"] = "R3,5,18,14,2.5;P4,7 12,13 20,7", ["phone"] = "R7,2.5,10,19,2.5;P11,18.5 13,18.5", ["chat"] = "Z4,4 20,4 20,16 11,16 6,20.5 6,16 4,16;P8,10 16,10",
        };
        public void Ico(string name, float x, float y, float size, string color) => Img(Cached($"i{name}{color}", size, size, g =>
        {
            g.ScaleTransform(size / 24f, size / 24f); var c = Hex(color); using var pen = new Pen(c, 1.9f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }; using var br = new SolidBrush(c);
            foreach (var part in Icons.GetValueOrDefault(name, "E12,12,9,9").Split(';'))
            {
                var v = part[1..].Split(' ', ',').Select(q => float.Parse(q, CultureInfo.InvariantCulture)).ToArray(); PointF[] Pts() => Enumerable.Range(0, v.Length / 2).Select(i => new PointF(v[i * 2], v[i * 2 + 1])).ToArray();
                switch (part[0]) { case 'P': g.DrawLines(pen, Pts()); break; case 'Z': g.DrawPolygon(pen, Pts()); break; case 'E': g.DrawEllipse(pen, v[0] - v[2], v[1] - v[3], v[2] * 2, v[3] * 2); break; case 'A': g.DrawArc(pen, v[0], v[1], v[2], v[3], v[4], v[5]); break; case 'R': using (var p = Round(v[0], v[1], v[2], v[3], v[4])) g.DrawPath(pen, p); break; case 'D': g.FillEllipse(br, v[0] - v[2], v[1] - v[2], v[2] * 2, v[2] * 2); break; }
            }
        }), x, y, size, size);

        public DesignState Build(float height, string back = Bg)
        {
            _m.screen = "canli"; _m.W = (int)Math.Ceiling(W); _m.H = (int)Math.Ceiling(height);
            var css = ".n{position:absolute}.t{position:absolute;white-space:nowrap}";
            return new DesignState(_m, $"<div class=\"n\" style=\"{Pos(0, 0, _m.W, _m.H)}overflow:hidden;background-color:{back};font-family:'Segoe UI';z-index:1\">{_h}</div>", css, _img);
        }
    }

    /// <summary>Bir <see cref="Pg"/> sayfasını gösteren bölge; tıklamaları sayfadaki eylemlere bağlar.</summary>
    public sealed class PgView : DesignRegion
    {
        public Pg? Page { get; private set; }
        public PgView() : base(new Rectangle(0, 0, 10, 10)) { ItemClick += (_, c) => { if (Page != null && Page.Actions.TryGetValue(c, out var a)) a(); }; }
        /// <summary>Sayfayı kurar ve gösterir; döndürdüğü değer tasarım yüksekliğidir.</summary>
        public void Render(Pg p, float height, string back = Pg.Bg) { Page = p; SetZoom(p.Z); var st = p.Build(height, back); PageBack = BackColor = Pg.Hex(back); Show(st, new Rectangle(0, 0, st.Meta.W, st.Meta.H)); }
        public BaseEditOrNull Field(string name) => new(Page?.Fields.FirstOrDefault(f => f.Value == name).Key is { } k && Inputs.TryGetValue(k, out var e) ? e : null);
        public void Harvest(IDictionary<string, string> into) { if (Page == null) return; foreach (var (k, f) in Page.Fields) if (Inputs.TryGetValue(k, out var e)) into[f] = e.Text ?? ""; }
    }
    public readonly record struct BaseEditOrNull(DevExpress.XtraEditors.BaseEdit? E);
}
