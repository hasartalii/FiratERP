using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using DevExpress.Drawing;
using DevExpress.Drawing.Printing;
using DevExpress.XtraPrinting;
using DevExpress.XtraPrinting.BarCode;
using DevExpress.XtraPrinting.Drawing;
using DevExpress.XtraReports.UI;
using FiratERP.Core.Logic;
using FiratERP.Core.Models;
using FiratERP.Core.Services;

namespace FiratERP.Desktop.Design
{
    /// <summary>
    /// Biniş kartı. Ekrandaki görünüm ve PDF (DevExpress XtraReports) aynı yerleşimden üretilir.
    /// Ölçü birimi 0,1 mm'dir. PDF'te yazılar seçilebilir metin, barkod vektördür (IATA BCBP içeriği, PDF417).
    /// </summary>
    public sealed class BoardingPass
    {
        private const string Navy = "#0B1F33", Ink = "#10283F", Teal = "#157C83", Mute = "#6B7885", Gold = "#E9D5A6", White = "#FFFFFF", Soft = "#F3F7F9", Line = "#DCE4EA";
        public const float CardW = 1860, CardH = 1010; private const float Stub = 1340, Head = 170; private static readonly RectangleF Bar = new(60, 822, 840, 140);
        private sealed record Txt(string S, float X, float Y, float W, float H, float Pt, string Color, bool Bold, int Align, bool Wrap = false);

        private readonly PassengerTrip _t; private readonly AppUser _u; private readonly List<Txt> _card = new();
        private readonly string _name, _seat, _gate, _group; private readonly int _seq, _no; private readonly DateTime _board;
        private static CultureInfo Tr => Pg.Tr;

        public BoardingPass(PassengerTrip t, AppUser u, int index)
        {
            _t = t; _u = u; _no = index + 1; var seats = Seats(t); _seat = index < seats.Length ? seats[index] : "—"; _name = Names(t, u) is var n && index < n.Length ? n[index] : $"{_no}. YOLCU"; _board = t.Departure.AddMinutes(-40);
            _gate = ServiceLocator.Data.DailyFlights.FirstOrDefault(z => z.FlightNo == t.FlightNo && z.Std.Date == t.Departure.Date)?.Gate is { Length: > 0 } g ? g : "Ekranda"; int row = int.TryParse(new string(_seat.TakeWhile(char.IsDigit).ToArray()), out var r) ? r : 0;
            _seq = Math.Max(1, (row - 1) * 6 + (_seat.Length > 1 ? Math.Clamp(_seat[^1] - 'A', 0, 9) : 0) + 1); _group = t.Cabin == "Business" || u.MilesTier is "Elite" or "Gold" ? "1" : row >= 16 ? "2" : "3"; Layout();
        }
        public static string[] Seats(PassengerTrip t) => (t.Seats ?? "").Split(new[] { '·', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries).Where(s => char.IsDigit(s[0])).ToArray();
        internal static string[] Names(PassengerTrip t, AppUser u)
        {
            var lead = ServiceLocator.Data.Bookings.FirstOrDefault(b => b.Pnr == t.Pnr)?.LeadPassenger ?? ""; var l = lead.Contains('/') ? Array.Empty<string>() : lead.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return l.Length > 0 ? l.Select(x => x.ToUpper(Tr)).ToArray() : new[] { u.FullName.ToUpper(Tr) };
        }

        // ------------------------------------------------------------------ yerleşim
        private static float U(float pt) => pt * 3.5278f;
        private void T(string s, float x, float y, float w, float pt, string color = Ink, bool bold = false, int align = 0) => _card.Add(Fit(new Txt(s, x, y, w, U(pt) * 1.5f, pt, color, bold, align)));
        private static readonly Bitmap Probe = new(1, 1);
        private static Txt Fit(Txt t) { using var g = Graphics.FromImage(Probe); float pt = t.Pt; for (; pt > 6; pt -= .5f) { using var f = Face(pt, t.Bold); if (g.MeasureString(t.S, f, 9999, StringFormat.GenericTypographic).Width <= t.W - 6) break; } return t with { Pt = pt, Y = t.Y + U(t.Pt - pt) * .9f }; }
        private static Font Face(float pt, bool bold) => new("Segoe UI", U(pt), bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        private void Cell(string label, string value, float x, float y, float w, float pt = 13, string color = Ink) { T(label, x, y, w, 7.5f, Mute); T(value, x, y + 34, w, pt, color, true); }
        private void Layout()
        {
            var d = _t.Departure; var dur = _t.Arrival - d; string date = d.ToString("d MMM yyyy", Tr);
            T("BİNİŞ KARTI", 700, 32, 580, 15, White, true, 2); T("BOARDING PASS", 700, 106, 580, 8, Gold, true, 2);
            T(_t.From, 60, 196, 380, 44, Ink, true); T(_t.To, 900, 196, 380, 44, Ink, true, 2); T(_t.FromCity, 64, 392, 400, 11.5f, Mute); T(_t.ToCity, 876, 392, 400, 11.5f, Mute, false, 2); T(d.ToString("HH:mm"), 64, 436, 300, 17, Teal, true); T(_t.Arrival.ToString("HH:mm"), 976, 436, 300, 17, Teal, true, 2);
            T(d.ToString("d MMMM yyyy, dddd", Tr), 440, 212, 460, 9, Mute, false, 1); T($"{(int)dur.TotalHours} sa {dur.Minutes:00} dk · Direkt", 440, 368, 460, 9, Mute, false, 1);
            Cell("YOLCU / PASSENGER", _name, 60, 548, 620, 14); Cell("SEFER / FLIGHT", _t.FlightNo, 720, 548, 250, 14); Cell("KABİN / CLASS", _t.Cabin, 1000, 548, 280, 14);
            float x = 90; foreach (var (l, v, w, c) in new[] { ("BİNİŞ / BOARDING", _board.ToString("HH:mm"), 270f, Teal), ("KAPI / GATE", _gate, 260f, Ink), ("KOLTUK / SEAT", _seat, 240f, Ink), ("GRUP / GROUP", _group, 220f, Ink), ("SIRA / SEQ", _seq.ToString("000"), 180f, Ink) }) { Cell(l, v, x, 676, w - (v == "Ekranda" ? 70 : 16), 18, c); x += w; }
            T("REZERVASYON / PNR", 960, 822, 320, 7.5f, Mute); T(_t.Pnr, 960, 852, 320, 17, Ink, true); if (_u.MilesNumber is { Length: > 0 } mn && _no == 1) T($"Fırat Miles {mn}", 960, 938, 320, 8.5f, Mute);
            float s = Stub + 50, sw = CardW - Stub - 100; T(_t.Cabin.ToUpper(Tr), s, 36, sw, 13, Gold, true, 2); T($"YOLCU {_no}/{Math.Max(1, _t.Passengers)}", s, 106, sw, 8, White, false, 2);
            Cell("YOLCU", _name, s, 206, sw, 12); T(_t.From, s, 312, 180, 26, Ink, true); T(_t.To, s + sw - 180, 312, 180, 26, Ink, true, 2); T(_t.FromCity, s, 424, 205, 8.5f, Mute); T(_t.ToCity, s + sw - 205, 424, 205, 8.5f, Mute, false, 2);
            Cell("SEFER", _t.FlightNo, s, 510, 200); Cell("TARİH", date, s + 215, 510, sw - 215); Cell("BİNİŞ", _board.ToString("HH:mm"), s, 640, 200, 20, Teal); Cell("KOLTUK", _seat, s + 215, 640, sw - 215, 20); Cell("KAPI", _gate, s, 790, 190); Cell("SIRA", _seq.ToString("000"), s + 215, 790, sw - 215); T("PNR " + _t.Pnr, s, 912, sw, 10, Mute, true);
        }

        /// <summary>IATA Resolution 792 (BCBP) tek bacak içeriği: 60 karakter, zorunlu alanlar.</summary>
        public string BarcodeText
        {
            get
            {
                static string A(string s) { var b = new StringBuilder(); foreach (var c in s.ToUpper(Tr).Replace('İ', 'I').Normalize(NormalizationForm.FormD)) if (c is >= 'A' and <= 'Z' or ' ') b.Append(c); return b.ToString(); }
                static string P(string s, int n) => s.Length >= n ? s[..n] : s.PadRight(n); var w = A(_name).Split(' ', StringSplitOptions.RemoveEmptyEntries); var name = w.Length > 1 ? w[^1] + "/" + string.Concat(w[..^1]) : string.Concat(w); var num = new string(_t.FlightNo.Where(char.IsDigit).ToArray());
                var seat = _seat.Length > 1 && char.IsDigit(_seat[0]) ? _seat.PadLeft(4, '0') : "0000"; return "M1" + P(name, 20) + "E" + P(_t.Pnr, 7) + P(_t.From, 3) + P(_t.To, 3) + P("XY", 3) + P(num.PadLeft(4, '0'), 5) + _t.Departure.DayOfYear.ToString("000") + (_t.Cabin == "Business" ? "C" : "Y") + P(seat, 4) + P(_seq.ToString("0000"), 5) + "1" + "00";
            }
        }
        private static PDF417Generator Symbol() => new() { Columns = 8, CompactionMode = PDF417CompactionMode.Text, ErrorCorrectionLevel = ErrorCorrectionLevel.Level3 };

        // ------------------------------------------------------------------ çizim
        private static void Quality(Graphics g) { g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.TextRenderingHint = TextRenderingHint.AntiAlias; }
        private static Bitmap Draw(float w, float h, float px, Action<Graphics> a) { var b = new Bitmap(Math.Max(1, (int)Math.Round(w * px)), Math.Max(1, (int)Math.Round(h * px))); using var g = Graphics.FromImage(b); Quality(g); g.ScaleTransform(px, px); a(g); return b; }
        private static void Plane(Graphics g, float x, float y, float size, float angle, string color)
        {
            var st = g.Save(); g.TranslateTransform(x, y); g.RotateTransform(angle); g.ScaleTransform(size / 22, size / 22); using var b = new SolidBrush(Pg.Hex(color));
            g.FillPolygon(b, new[] { (0f, -11f), (1.6f, -8.5f), (1.7f, -3.2f), (10.5f, 3f), (10.5f, 5f), (1.7f, 2.4f), (1.3f, 7.4f), (4f, 9.6f), (4f, 11f), (0f, 9.9f), (-4f, 11f), (-4f, 9.6f), (-1.3f, 7.4f), (-1.7f, 2.4f), (-10.5f, 5f), (-10.5f, 3f), (-1.7f, -3.2f), (-1.6f, -8.5f) }.Select(p => new PointF(p.Item1, p.Item2)).ToArray()); g.Restore(st);
        }
        /// <summary>Kartın yazısız zemini: başlık bandı, rota çizgisi, bilgi şeridi, koçan deliği.</summary>
        private static void Art(Graphics g)
        {
            using var body = new GraphicsPath { FillMode = FillMode.Winding }; using (var r = Pg.Round(3, 3, CardW - 6, CardH - 6, 40)) body.AddPath(r, false);
            using var region = new Region(body); using (var hole = new GraphicsPath()) { hole.AddEllipse(Stub - 30, -30, 60, 60); hole.AddEllipse(Stub - 30, CardH - 30, 60, 60); region.Exclude(hole); }
            g.Clip = region; g.FillRectangle(Brushes.White, 0, 0, CardW, CardH); using (var b = new LinearGradientBrush(new RectangleF(0, 0, CardW, Head), Pg.Hex(Navy), Pg.Hex("#17717A"), 0f)) g.FillRectangle(b, 0, 0, CardW, Head);
            using (var c = new SolidBrush(Color.FromArgb(16, 255, 255, 255))) { g.FillEllipse(c, 480, -260, 520, 520); g.FillEllipse(c, 760, -120, 420, 420); g.FillEllipse(c, 1500, -200, 480, 480); } using (var b = new SolidBrush(Pg.Hex("#C9A35A"))) g.FillRectangle(b, 0, Head, CardW, 6);
            if (Pg.FromFile(Path.Combine("Assets", "firat-logo-white.png")) is { } logo) g.DrawImage(logo, 60, 40, 314, 90); if (Pg.FromFile(Path.Combine("Assets", "firat-mark-white.png")) is { } mark) g.DrawImage(mark, Stub + 50, 52, 107, 66);
            using (var pen = new Pen(Pg.Hex("#B9C9D3"), 4) { DashPattern = new[] { 3f, 3f } }) { g.DrawLine(pen, 470, 318, 870, 318); } using (var b = new SolidBrush(Pg.Hex(Teal))) { g.FillEllipse(b, 456, 308, 20, 20); g.FillEllipse(b, 864, 308, 20, 20); }
            g.FillEllipse(Brushes.White, 625, 273, 90, 90); Plane(g, 670, 318, 66, 90, Teal); g.FillEllipse(Brushes.White, (Stub + CardW) / 2 - 32, 334, 64, 64); Plane(g, (Stub + CardW) / 2, 366, 44, 90, Teal);
            using (var pen = new Pen(Pg.Hex(Line), 2)) { g.DrawLine(pen, 60, 528, Stub - 60, 528); g.DrawLine(pen, Stub + 50, 488, CardW - 50, 488); g.DrawLine(pen, 930, 838, 930, 950); } using (var r = Pg.Round(60, 660, Stub - 120, 142, 22)) using (var b = new SolidBrush(Pg.Hex("#EAF4F5"))) g.FillPath(b, r);
            using (var pen = new Pen(Pg.Hex("#9FB1BD"), 4) { DashPattern = new[] { 3f, 3.2f } }) g.DrawLine(pen, Stub, 44, Stub, CardH - 40); g.ResetClip();
            using var edge = new Pen(Pg.Hex("#CBD6DE"), 3); using (var clip = new Region(new RectangleF(0, 0, CardW, CardH))) { using var hole = new GraphicsPath(); hole.AddEllipse(Stub - 30, -30, 60, 60); hole.AddEllipse(Stub - 30, CardH - 30, 60, 60); clip.Exclude(hole); g.Clip = clip; g.DrawPath(edge, body); g.ResetClip(); } g.DrawArc(edge, Stub - 30, -30, 60, 60, 0, 180); g.DrawArc(edge, Stub - 30, CardH - 30, 60, 60, 180, 180);
        }
        /// <summary>Uygulama ekranı için kart görüntüsü.</summary>
        public Bitmap ToBitmap(int width)
        {
            float px = width / CardW; return Draw(CardW, CardH, px, g =>
            {
                Art(g); foreach (var t in _card) Put(g, t); using var bc = new DevExpress.XtraEditors.BarCodeControl { Symbology = Symbol(), ShowText = false, AutoModule = true, Text = BarcodeText, BackColor = Color.White, ForeColor = Color.Black, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Padding = new System.Windows.Forms.Padding(0), Size = new Size((int)(Bar.Width * 1.2f), (int)(Bar.Height * 1.2f)) };
                bc.CreateControl(); using var bb = new Bitmap(bc.Width, bc.Height); bc.DrawToBitmap(bb, new Rectangle(Point.Empty, bc.Size)); g.DrawImage(bb, Bar);
            });
        }
        private static void Put(Graphics g, Txt t) { using var f = Face(t.Pt, t.Bold); using var b = new SolidBrush(Pg.Hex(t.Color)); using var sf = new StringFormat(StringFormat.GenericTypographic) { Alignment = (StringAlignment)(t.Align == 0 ? 0 : t.Align == 1 ? 1 : 2), FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip }; g.DrawString(t.S, f, b, new RectangleF(t.X, t.Y, t.W, t.H), sf); }

        // ------------------------------------------------------------------ PDF
        /// <summary>Her yolcu için bir sayfa üretir, dosya yolunu döner.</summary>
        public static string ToPdf(PassengerTrip t, AppUser u)
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Fırat ERP Raporları"); Directory.CreateDirectory(dir); var file = Path.Combine(dir, $"Binis_karti_{t.Pnr}_{t.From}-{t.To}_{DateTime.Now:yyyyMMdd_HHmmss}.pdf");
            XtraReport? all = null; var parts = new List<XtraReport>(); try
            {
                for (int i = 0; i < Math.Max(1, t.Passengers); i++) { var r = new BoardingPass(t, u, i).Report(); r.CreateDocument(); parts.Add(r); if (all == null) all = r; else all.Pages.AddRange(r.Pages); }
                var o = new PdfExportOptions { ConvertImagesToJpeg = false }; o.DocumentOptions.Title = $"Biniş kartı {t.Pnr}"; o.DocumentOptions.Author = "Fırat Hava Yolları"; all!.ExportToPdf(file, o);
            }
            finally { foreach (var r in parts) r.Dispose(); }
            return file;
        }
        private XtraReport Report()
        {
            var r = new XtraReport { Dpi = 254F, ReportUnit = ReportUnit.TenthsOfAMillimeter, PaperKind = DXPaperKind.A4, Margins = new DXMargins(0, 0, 0, 0), ShowPrintMarginsWarning = false }; var band = new DetailBand { Dpi = 254F, HeightF = 2960 }; r.Bands.AddRange(new Band[] { new TopMarginBand { Dpi = 254F, HeightF = 0 }, band, new BottomMarginBand { Dpi = 254F, HeightF = 0 } }); const float px = 300 / 254f, L = 120; var pics = new List<XRControl>();
            void Pic(Bitmap b, float x, float y, float w, float h) { var c = new XRPictureBox { Dpi = 254F, ImageSource = new ImageSource(b), Sizing = ImageSizeMode.StretchImage, BoundsF = new RectangleF(x, y, w, h), Borders = BorderSide.None }; band.Controls.Add(c); pics.Add(c); }
            void Label(Txt t, float ox, float oy) => band.Controls.Add(new XRLabel { Dpi = 254F, Text = t.S, BoundsF = new RectangleF(ox + t.X, oy + t.Y, t.W, t.H), Font = new DXFont("Segoe UI", t.Pt, t.Bold ? DXFontStyle.Bold : DXFontStyle.Regular), ForeColor = Pg.Hex(t.Color), BackColor = Color.Transparent, TextAlignment = t.Align == 0 ? TextAlignment.TopLeft : t.Align == 1 ? TextAlignment.TopCenter : TextAlignment.TopRight, Padding = new PaddingInfo(0, 0, 0, 0, 254F), CanGrow = false, WordWrap = t.Wrap, Multiline = true });
            void W(string s, float x, float y, float w, float pt, string color = Ink, bool bold = false, int align = 0, float h = 0) => Label(h > 0 ? new Txt(s, x, y, w, h, pt, color, bold, align, true) : Fit(new Txt(s, x, y, w, U(pt) * 1.5f, pt, color, bold, align)), 0, 0);
            var d = _t.Departure; bool dom = Network.Cities.TryGetValue(_t.From, out var a) && Network.Cities.TryGetValue(_t.To, out var z) && a.Domestic && z.Domestic;

            // üst başlık ve kart
            if (Pg.FromFile(Path.Combine("Assets", "firat-logo.png")) is { } lg) Pic(new Bitmap(lg), L, 96, 300, 86); W("İyi uçuşlar", 1080, 70, 900, 17, Ink, true, 2); W($"{_t.FromCity} – {_t.ToCity} · {d.ToString("d MMMM yyyy", Tr)}", 1080, 156, 900, 9.5f, Mute, false, 2);
            const float cy = 240; Pic(Draw(CardW, CardH, px, Art), L, cy, CardW, CardH); foreach (var t in _card) Label(t, L, cy);
            band.Controls.Add(new XRBarCode { Dpi = 254F, Symbology = Symbol(), Text = BarcodeText, ShowText = false, AutoModule = true, BoundsF = new RectangleF(L + Bar.X, cy + Bar.Y, Bar.Width, Bar.Height), Padding = new PaddingInfo(0, 0, 0, 0, 254F), BackColor = Color.White, ForeColor = Color.Black, Alignment = TextAlignment.MiddleLeft });

            // varış şehri
            const float py = 1320, ph = 440; Pic(Draw(CardW, ph, px, g => Photo(g, CardW, ph)), L, py, CardW, ph); W("VARIŞ ŞEHRİNİZ", L + 60, py + 74, 700, 8.5f, Gold, true); W(_t.ToCity, L + 60, py + 108, 800, 30, White, true); W(AssistantEngine.CityTips.TryGetValue(_t.To, out var tip) ? tip.Split(". ")[0].TrimEnd('.') + "." : "Fırat Hava Yolları ile iyi yolculuklar.", L + 60, py + 262, 800, 10, "#E3EBF1", false, 0, 130);

            // yolculuk günü
            const float ty = 1840; W("Yolculuk günü", L, ty, 900, 14, Ink, true); float cw = CardW / 4; Pic(Draw(CardW, 40, px, g => { using var pen = new Pen(Pg.Hex("#B9C9D3"), 4); g.DrawLine(pen, 20, 20, CardW - cw + 20, 20); for (int i = 0; i < 4; i++) { using var b = new SolidBrush(Pg.Hex(i == 1 ? "#C9A35A" : Teal)); g.FillEllipse(b, i * cw, 0, 40, 40); g.FillEllipse(Brushes.White, i * cw + 12, 12, 16, 16); } }), L, ty + 104, CardW, 40);
            var steps = new[] { (-BusinessRules.CheckInClosesMinutes, "Bagaj teslimi kapanır", "Bankoya bu saatten önce gelin"), (-40, "Biniş başlar", _gate == "Ekranda" ? "Kapıyı ekranlardan izleyin" : $"Kapı {_gate}, grup {_group}"), (-15, "Kapı kapanır", "Bu saatten sonra biniş yapılmaz"), (0, "Kalkış", $"Varış {_t.Arrival:HH:mm}, {_t.ToCity}") }; for (int i = 0; i < 4; i++) { var (m, h, s) = steps[i]; float x = L + i * cw; W(d.AddMinutes(m).ToString("HH:mm"), x, ty + 158, cw - 30, 18, Ink, true); W(h, x, ty + 248, cw - 30, 10, Ink, true); W(s, x, ty + 296, cw - 30, 8.5f, Mute); }

            // bilgi kutuları
            const float by = 2270, bh = 290; float bw = (CardW - 60) / 3; Pic(Draw(CardW, bh, px, g => { for (int i = 0; i < 3; i++) { using var p = Pg.Round(i * (bw + 30) + 1, 1, bw - 2, bh - 2, 26); using var b = new SolidBrush(Pg.Hex(Soft)); g.FillPath(b, p); using var t = new SolidBrush(Pg.Hex(Teal)); g.FillRectangle(t, i * (bw + 30) + 40, 42, 50, 7); } }), L, by, CardW, bh);
            var info = new[] { ("Yanınızda bulunsun", dom ? "T.C. kimlik kartı, ehliyet veya pasaport ile bu biniş kartı." : "Geçerli pasaport, gerekiyorsa vize ve bu biniş kartı. Giriş koşullarını resmî kaynaktan kontrol edin."), ("Bagaj hakkınız", $"Kişi başı {BusinessRules.BaggageKg} kg kayıtlı bagaj ve {BusinessRules.CabinBagKg} kg kabin bagajı. Ek bagajı uygulamadan ekleyebilirsiniz."), ("Kapı değişebilir", "Kapı ve saat bilgisi değişebilir. Havalimanı ekranlarını ve uygulama bildirimlerini izleyin.") }; for (int i = 0; i < 3; i++) { float x = L + i * (bw + 30) + 40; W(info[i].Item1, x, by + 66, bw - 80, 11, Ink, true); W(info[i].Item2, x, by + 124, bw - 80, 9, "#4B5A67", false, 0, 150); }

            // alt bilgi
            Pic(Draw(CardW, 4, px, g => { using var b = new SolidBrush(Pg.Hex(Line)); g.FillRectangle(b, 0, 0, CardW, 3); }), L, 2660, CardW, 4); W("Barkod IATA biniş kartı biçimindedir (PDF417). Proje sürümü havalimanı sistemlerine bağlı değildir; bu belge gerçek bir uçuşta geçerli değildir.", L, 2686, CardW, 7.5f, Mute, false, 0, 40); W($"{Credit()}Oluşturma: {DateTime.Now:dd.MM.yyyy HH:mm} · Fırat Hava Yolları", L, 2726, CardW, 7.5f, Mute, false, 0, 40);
            foreach (var c in pics) c.SendToBack(); return r;
        }
        private string PhotoFile => PassengerWindow.PhotoOf(_t.To) + ".jpg";
        private void Photo(Graphics g, float w, float h)
        {
            using var clip = Pg.Round(0, 0, w, h, 36); g.SetClip(clip); var f = Path.Combine(AppContext.BaseDirectory, "Assets", "Sehirler", PhotoFile); if (File.Exists(f)) { using var im = Image.FromFile(f); float k = Math.Max(w / im.Width, h / im.Height); g.DrawImage(im, (w - im.Width * k) / 2, (h - im.Height * k) * .34f, im.Width * k, im.Height * k); }
            using var b = new LinearGradientBrush(new RectangleF(-1, 0, w + 2, h), Color.FromArgb(235, 11, 31, 51), Color.FromArgb(0, 11, 31, 51), 0f); g.FillRectangle(b, 0, 0, w, h); g.ResetClip();
        }
        private string Credit()
        {
            var f = Path.Combine(AppContext.BaseDirectory, "Assets", "Sehirler", "LISANS.txt"); var a = File.Exists(f) ? File.ReadAllLines(f).Select(x => x.Split('|')).FirstOrDefault(x => x.Length >= 5 && x[0].Trim() == PhotoFile) : null; return a == null ? "" : $"Fotoğraf: {a[3].Trim()}, {a[4].Trim()}, Wikimedia Commons (kırpıldı) · ";
        }
    }
}
