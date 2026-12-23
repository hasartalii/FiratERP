using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using FiratERP.Core.Models;
using FiratERP.Desktop.Common;

namespace FiratERP.Desktop.Passenger
{
    /// <summary>Çift tamponlu, animasyonlu özel kontrol tabanı (30 fps).</summary>
    public abstract class AnimatedControl : Control
    {
        private readonly Timer _timer = new() { Interval = 33 };
        protected double T;   // saniye
        protected AnimatedControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            _timer.Tick += (_, __) => { T += 0.033; Invalidate(); };
            _timer.Start();
        }
        protected override void Dispose(bool disposing) { if (disposing) _timer.Dispose(); base.Dispose(disposing); }
        protected static void Txt(Graphics g, string s, float size, FontStyle st, Color c, float x, float y)
        {
            using var f = Theme.F(size, st);
            TextRenderer.DrawText(g, s, f, new Point((int)x, (int)y), c, TextFormatFlags.NoPadding);
        }
    }

    /// <summary>
    /// Ana sayfa sahnesi: uçak penceresinden gün batımı. Bulut katmanları farklı hızlarda kayar (paralaks),
    /// kanat ucu ışığı yanıp söner. Üzerinde karşılama metni yer alır.
    /// </summary>
    public class WindowSceneControl : AnimatedControl
    {
        public string Greeting { get; set; } = "İyi akşamlar";
        public string Headline { get; set; } = "Bir sonraki yolculuğunuz 18 gün sonra";
        public string Sub { get; set; } = "XY 1802 · İstanbul → Londra · 7 Ocak 07:05";

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent?.BackColor ?? Color.White);
            var r = new RectangleF(0, 0, Width - 1, Height - 1);
            using var clip = Theme.RoundRect(r, 22);
            g.SetClip(clip);

            using (var sky = new LinearGradientBrush(r, Theme.Hex("#0F2A46"), Theme.Hex("#F0A86A"), 90f))
            {
                var blend = new ColorBlend { Positions = new[] { 0f, .55f, .8f, 1f }, Colors = new[] { Theme.Hex("#0F2A46"), Theme.Hex("#3B5E86"), Theme.Hex("#E9936A"), Theme.Hex("#F6C98A") } };
                sky.InterpolationColors = blend; g.FillRectangle(sky, r);
            }
            // güneş
            float sunX = Width * 0.72f, sunY = Height * 0.78f;
            for (int i = 6; i >= 1; i--)
                using (var b = new SolidBrush(Color.FromArgb(18, 255, 220, 160))) g.FillEllipse(b, sunX - 30 * i, sunY - 30 * i, 60 * i, 60 * i);
            using (var sun = new SolidBrush(Theme.Hex("#FFE2A8"))) g.FillEllipse(sun, sunX - 34, sunY - 34, 68, 68);
            // bulut katmanları (paralaks)
            Clouds(g, Height * 0.80f, 12, 0.6, Color.FromArgb(120, 255, 236, 220));
            Clouds(g, Height * 0.88f, 26, 1.0, Color.FromArgb(170, 255, 240, 228));
            Clouds(g, Height * 0.97f, 48, 1.6, Color.FromArgb(220, 255, 246, 238));
            // kanat
            using (var wing = new SolidBrush(Theme.Hex("#1A2C40")))
                g.FillPolygon(wing, new[] { new PointF(Width * .45f, Height), new PointF(Width * .98f, Height * .70f), new PointF(Width, Height * .72f), new PointF(Width, Height) });
            if ((int)(T * 1.2) % 2 == 0) using (var led = new SolidBrush(Theme.Hex("#FF5A5A"))) g.FillEllipse(led, Width * .975f, Height * .69f, 8, 8);
            // pencere çerçevesi vinyet
            using (var vig = new PathGradientBrush(new[] { new PointF(0, 0), new PointF(Width, 0), new PointF(Width, Height), new PointF(0, Height) }) { CenterColor = Color.FromArgb(0, 0, 0, 0), SurroundColors = new[] { Color.FromArgb(90, 6, 16, 28) } })
                g.FillRectangle(vig, r);
            g.ResetClip();

            Txt(g, Greeting.ToUpperInvariant(), 9.5f, FontStyle.Bold, Color.FromArgb(220, 255, 255, 255), 40, 40);
            Txt(g, Headline, 26f, FontStyle.Bold, Color.White, 36, 64);
            Txt(g, Sub, 11.5f, FontStyle.Regular, Color.FromArgb(230, 255, 255, 255), 40, 116);
        }

        private void Clouds(Graphics g, float baseY, float size, double speed, Color c)
        {
            using var b = new SolidBrush(c);
            float span = Width + 400, offset = (float)(T * 14 * speed % span);
            for (int i = 0; i < 7; i++)
            {
                float x = (i * span / 7f - offset + span) % span - 200, y = baseY - (i % 3) * size * .35f;
                g.FillEllipse(b, x, y - size, size * 4, size * 1.6f);
                g.FillEllipse(b, x + size, y - size * 1.6f, size * 2.4f, size * 1.8f);
                g.FillEllipse(b, x + size * 2.4f, y - size * 1.1f, size * 2.6f, size * 1.5f);
            }
        }
    }

    /// <summary>Biniş kartı: yırtma çizgili, QR alanlı, parlama efekti geçen kart.</summary>
    public class BoardingPassControl : AnimatedControl
    {
        public PassengerTrip? Trip { get; set; }
        public string PassengerName { get; set; } = "";

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent?.BackColor ?? Color.White);
            if (Trip == null) return;
            var r = new RectangleF(4, 4, Width - 9, Height - 9);
            using var path = Theme.RoundRect(r, 18);
            using (var shadow = new SolidBrush(Color.FromArgb(18, 16, 40, 63))) g.FillPath(shadow, Theme.RoundRect(new RectangleF(r.X + 2, r.Y + 5, r.Width, r.Height), 18));
            using (var bg = new LinearGradientBrush(r, Theme.Navy, Theme.Hex("#174566"), 20f)) g.FillPath(bg, path);
            g.SetClip(path);
            // geçen parlama
            float sx = (float)((T * 120) % (Width + 600)) - 300;
            using (var shine = new LinearGradientBrush(new RectangleF(sx, 0, 200, Height), Color.FromArgb(0, 255, 255, 255), Color.FromArgb(28, 255, 255, 255), 0f) { WrapMode = WrapMode.TileFlipX })
                g.FillRectangle(shine, sx, 0, 200, Height);
            g.ResetClip();

            float stub = r.Right - 170;
            using (var dash = new Pen(Color.FromArgb(90, 255, 255, 255), 1.5f) { DashStyle = DashStyle.Dash }) g.DrawLine(dash, stub, r.Y + 18, stub, r.Bottom - 18);
            var bgc = Parent?.BackColor ?? Color.White;
            using (var notch = new SolidBrush(bgc)) { g.FillEllipse(notch, stub - 12, r.Y - 12, 24, 24); g.FillEllipse(notch, stub - 12, r.Bottom - 12, 24, 24); }

            var mark = Theme.Asset("firat-mark-white.png");
            if (mark != null) g.DrawImage(mark, r.X + 26, r.Y + 22, 34, 21);
            Txt(g, "BİNİŞ KARTI · " + Trip.FlightNo, 9f, FontStyle.Bold, Color.FromArgb(200, 255, 255, 255), r.X + 70, r.Y + 25);
            Txt(g, Trip.From, 34f, FontStyle.Bold, Color.White, r.X + 22, r.Y + 58);
            Txt(g, Trip.FromCity, 10f, FontStyle.Regular, Color.FromArgb(200, 255, 255, 255), r.X + 28, r.Y + 116);
            Txt(g, Trip.To, 34f, FontStyle.Bold, Color.White, stub - 140, r.Y + 58);
            Txt(g, Trip.ToCity, 10f, FontStyle.Regular, Color.FromArgb(200, 255, 255, 255), stub - 134, r.Y + 116);
            // uçuş yayı ve uçak
            float ax = r.X + 150, bx = stub - 160, ay = r.Y + 86;
            using (var arc = new Pen(Color.FromArgb(110, 255, 255, 255), 1.5f) { DashStyle = DashStyle.Dot }) g.DrawBezier(arc, ax, ay, ax + 40, ay - 40, bx - 40, ay - 40, bx, ay);
            double p = (T * 0.15) % 1;
            float px = (float)(Math.Pow(1 - p, 3) * ax + 3 * Math.Pow(1 - p, 2) * p * (ax + 40) + 3 * (1 - p) * p * p * (bx - 40) + p * p * p * bx);
            float py = (float)(Math.Pow(1 - p, 3) * ay + 3 * Math.Pow(1 - p, 2) * p * (ay - 40) + 3 * (1 - p) * p * p * (ay - 40) + p * p * p * ay);
            Txt(g, "✈", 14f, FontStyle.Regular, Theme.GoldSoft, px - 10, py - 14);

            string[] keys = { "YOLCU", "TARİH", "KALKIŞ", "KOLTUK", "KABİN" };
            string[] vals = { PassengerName, Trip.Departure.ToString("d MMM yyyy", new System.Globalization.CultureInfo("tr-TR")), Trip.Departure.ToString("HH:mm"), Trip.Seats, Trip.Cabin };
            float cx = r.X + 26, colW = (stub - r.X - 50) / 5f;
            for (int i = 0; i < 5; i++)
            {
                Txt(g, keys[i], 8f, FontStyle.Bold, Color.FromArgb(170, 255, 255, 255), cx + i * colW, r.Bottom - 62);
                Txt(g, vals[i], 10.5f, FontStyle.Bold, Color.White, cx + i * colW, r.Bottom - 42);
            }
            // QR benzeri desen (sabit tohumla, gerçek bir kod değildir)
            var qr = new RectangleF(stub + 30, r.Y + 34, 110, 110);
            using (var w = new SolidBrush(Color.White)) g.FillRectangle(w, qr);
            var rnd = new Random(Trip.Pnr.GetHashCode());
            using (var k = new SolidBrush(Theme.Navy))
                for (int y = 0; y < 13; y++) for (int x = 0; x < 13; x++)
                {
                    bool finder = (x < 3 && y < 3) || (x > 9 && y < 3) || (x < 3 && y > 9);
                    if (finder || rnd.Next(2) == 0) g.FillRectangle(k, qr.X + 6 + x * 7.5f, qr.Y + 6 + y * 7.5f, 7, 7);
                }
            Txt(g, "PNR " + Trip.Pnr, 9.5f, FontStyle.Bold, Color.White, stub + 38, r.Y + 156);
            Txt(g, "Kapı 40 dk önce kapanır", 7.5f, FontStyle.Regular, Color.FromArgb(180, 255, 255, 255), stub + 16, r.Bottom - 40);
        }
    }

    /// <summary>Fırat Miles kartı: altın gradyan, holografik parıltı, sayaç animasyonu.</summary>
    public class MilesCardControl : AnimatedControl
    {
        public string HolderName { get; set; } = "";
        public string Number { get; set; } = "";
        public string Tier { get; set; } = "Elite";
        public int Balance { get; set; }
        public int NextTierTarget { get; set; } = 60000;

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent?.BackColor ?? Color.White);
            var r = new RectangleF(4, 4, Width - 9, Height - 9);
            using var path = Theme.RoundRect(r, 20);
            using (var bg = new LinearGradientBrush(r, Theme.Hex("#1B2B3C"), Theme.Hex("#0B1622"), 35f)) g.FillPath(bg, path);
            g.SetClip(path);
            float hx = (float)(Math.Sin(T * 0.8) * 0.5 + 0.5) * Width;
            using (var holo = new PathGradientBrush(new[] { new PointF(hx - 220, -60), new PointF(hx + 220, -60), new PointF(hx + 220, Height + 60), new PointF(hx - 220, Height + 60) }) { CenterColor = Color.FromArgb(60, Theme.GoldSoft), SurroundColors = new[] { Color.FromArgb(0, Theme.Gold) } })
                g.FillRectangle(holo, r);
            using (var ring = new Pen(Color.FromArgb(40, Theme.GoldSoft), 1.2f))
                for (int i = 0; i < 6; i++) g.DrawEllipse(ring, r.Right - 160 + i * 6, r.Y - 80 + i * 6, 260 - i * 12, 260 - i * 12);
            g.ResetClip();
            using (var border = new Pen(Color.FromArgb(120, Theme.Gold), 1.2f)) g.DrawPath(border, path);

            Txt(g, "FIRAT MILES", 10f, FontStyle.Bold, Theme.GoldSoft, r.X + 26, r.Y + 24);
            Txt(g, Tier.ToUpperInvariant(), 10f, FontStyle.Bold, Theme.Gold, r.Right - 90, r.Y + 24);
            int shown = (int)(Balance * Math.Min(1, T / 1.4));
            Txt(g, shown.ToString("N0", new System.Globalization.CultureInfo("tr-TR")), 34f, FontStyle.Bold, Color.White, r.X + 20, r.Y + 58);
            Txt(g, "kullanılabilir mil", 9.5f, FontStyle.Regular, Color.FromArgb(190, 255, 255, 255), r.X + 28, r.Y + 116);
            float bw = r.Width - 52, prog = Math.Min(1f, (float)Balance / NextTierTarget);
            using (var track = new SolidBrush(Color.FromArgb(50, 255, 255, 255))) g.FillRectangle(track, r.X + 26, r.Bottom - 68, bw, 4);
            using (var fill = new LinearGradientBrush(new RectangleF(r.X + 26, 0, bw, 4), Theme.Gold, Theme.GoldSoft, 0f)) g.FillRectangle(fill, r.X + 26, r.Bottom - 68, bw * prog * (float)Math.Min(1, T / 1.4), 4);
            Txt(g, $"Elite Plus'a {Math.Max(0, NextTierTarget - Balance):N0} mil kaldı", 8.5f, FontStyle.Regular, Color.FromArgb(200, 255, 255, 255), r.X + 26, r.Bottom - 58);
            Txt(g, HolderName.ToUpperInvariant(), 10f, FontStyle.Bold, Color.White, r.X + 26, r.Bottom - 34);
            Txt(g, Number, 10f, FontStyle.Bold, Theme.GoldSoft, r.Right - 140, r.Bottom - 34);
        }
    }

    /// <summary>Destinasyon kutusu: gradyan manzara, üzerine gelince yakınlaşma ve yükselen bilgi şeridi.</summary>
    public class DestinationTile : AnimatedControl
    {
        private readonly Destination _d;
        private bool _hover;
        private double _h;
        public event EventHandler? Picked;

        public DestinationTile(Destination d) { _d = d; Cursor = Cursors.Hand; Size = new Size(260, 200); }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e) { base.OnClick(e); Picked?.Invoke(this, EventArgs.Empty); }

        protected override void OnPaint(PaintEventArgs e)
        {
            _h += ((_hover ? 1 : 0) - _h) * 0.18;
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent?.BackColor ?? Color.White);
            var r = new RectangleF(3, 3 - (float)(_h * 3), Width - 7, Height - 7);
            using var path = Theme.RoundRect(r, 16);
            g.SetClip(path);
            float z = 1 + (float)(_h * 0.06);
            var zr = new RectangleF(r.X - r.Width * (z - 1) / 2, r.Y - r.Height * (z - 1) / 2, r.Width * z, r.Height * z);
            using (var bg = new LinearGradientBrush(zr, Theme.Hex(_d.ColorTop), Theme.Hex(_d.ColorBottom), 80f)) g.FillRectangle(bg, zr);
            using (var hill = new SolidBrush(Color.FromArgb(70, 10, 20, 34)))
                g.FillPolygon(hill, new[] { new PointF(zr.X, zr.Bottom * .70f), new PointF(zr.X + zr.Width * .35f, zr.Bottom * .58f), new PointF(zr.X + zr.Width * .65f, zr.Bottom * .66f), new PointF(zr.Right, zr.Bottom * .55f), new PointF(zr.Right, zr.Bottom), new PointF(zr.X, zr.Bottom) });
            using (var shade = new LinearGradientBrush(r, Color.FromArgb(0, 0, 0, 0), Color.FromArgb(170, 6, 16, 28), 90f)) g.FillRectangle(shade, r);
            g.ResetClip();
            using (var tag = Theme.RoundRect(new RectangleF(r.X + 14, r.Y + 14, TextRenderer.MeasureText(_d.Tag, Theme.F(8f, FontStyle.Bold)).Width + 18, 22), 11))
            using (var tb = new SolidBrush(Color.FromArgb(60, 255, 255, 255))) g.FillPath(tb, tag);
            Txt(g, _d.Tag, 8f, FontStyle.Bold, Color.White, r.X + 23, r.Y + 18);
            Txt(g, _d.Name, 16f, FontStyle.Bold, Color.White, r.X + 14, r.Bottom - 64 - (float)(_h * 10));
            Txt(g, _d.Subtitle, 9f, FontStyle.Regular, Color.FromArgb(220, 255, 255, 255), r.X + 16, r.Bottom - 34 - (float)(_h * 10));
            if (_h > 0.05) Txt(g, "Uçuş ara  →", 9f, FontStyle.Bold, Color.FromArgb((int)(255 * _h), Theme.GoldSoft), r.X + 16, r.Bottom - 20);
        }
    }
}
