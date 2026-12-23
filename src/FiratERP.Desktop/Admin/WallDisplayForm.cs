using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using FiratERP.Core.Models;
using FiratERP.Core.Services;
using FiratERP.Desktop.Common;

namespace FiratERP.Desktop.Admin
{
    /// <summary>
    /// OCC duvar ekranı: koyu tema, tam ekran, büyük puntolu göstergeler. Esc ile kapanır.
    /// Tamamı özel çizim; 1 sn'de bir saat, 15 sn'de bir uçuş listesi kayar.
    /// </summary>
    public class WallDisplayForm : XtraForm
    {
        private readonly IErpDataService _data;
        private readonly Timer _timer = new() { Interval = 1000 };
        private DateTime _clock;
        private int _page;

        private static readonly Color Bg = Theme.Hex("#07111C"), Panel = Theme.Hex("#0E1C2B"), Line = Theme.Hex("#1C3045"), Dim = Theme.Hex("#8B9BAD");
        private static readonly Color Green = Theme.Hex("#3FD28B"), Amber = Theme.Hex("#F5B54A"), Red = Theme.Hex("#FF6B6B"), Cyan = Theme.Hex("#4CC9D0");

        public WallDisplayForm(IErpDataService data)
        {
            _data = data;
            _clock = data.OperationClock;
            Text = "Fırat ERP · Duvar Ekranı";
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
            BackColor = Bg;
            KeyPreview = true;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
            DoubleClick += (_, __) => Close();
            _timer.Tick += (_, __) => { _clock = _clock.AddSeconds(1); if (_clock.Second % 15 == 0) _page++; Invalidate(); };
            _timer.Start();
        }

        protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(Bg);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            int W = ClientSize.Width, H = ClientSize.Height, pad = 32;

            // başlık
            var mark = Theme.Asset("firat-mark-white.png");
            if (mark != null) g.DrawImage(mark, pad, 26, 56, 35);
            Draw(g, "FIRAT HAVA YOLLARI · OPERASYON KONTROL MERKEZİ", 13f, FontStyle.Bold, Color.White, pad + 72, 30);
            Draw(g, "Canlı · örnek veri · çıkmak için Esc", 10f, FontStyle.Regular, Dim, pad + 72, 54);
            Draw(g, _clock.ToString("HH:mm:ss"), 30f, FontStyle.Bold, Color.White, W - pad - 210, 18);
            Draw(g, $"UTC {_clock.AddHours(-3):HH:mm} · {_clock:dd.MM.yyyy}", 10f, FontStyle.Regular, Dim, W - pad - 205, 66);

            // KPI şeridi
            var kpis = new (string L, string V, string S, Color C)[]
            {
                ("HAVADA", "23", "uçak", Cyan), ("ZAMANINDA KALKIŞ", "%88,7", "hedef %90", Amber), ("RÖTARLI", "14", "ort. 32 dk", Amber),
                ("İPTAL", "1", "TZX · kar", Red), ("AOG", "1", "TC-XYF · ADB", Red), ("DOLULUK", "%86,1", "bugün", Green),
            };
            int top = 104, kh = 120, kw = (W - pad * 2 - 5 * 16) / 6;
            for (int i = 0; i < kpis.Length; i++)
            {
                var r = new Rectangle(pad + i * (kw + 16), top, kw, kh);
                Box(g, r);
                Draw(g, kpis[i].L, 9.5f, FontStyle.Bold, Dim, r.X + 20, r.Y + 16);
                Draw(g, kpis[i].V, 30f, FontStyle.Bold, kpis[i].C, r.X + 16, r.Y + 36);
                Draw(g, kpis[i].S, 10f, FontStyle.Regular, Dim, r.X + 20, r.Y + 88);
            }

            // uçuş tablosu
            int ty = top + kh + 20, tw = (int)((W - pad * 2 - 16) * 0.64), th = H - ty - pad;
            var table = new Rectangle(pad, ty, tw, th);
            Box(g, table);
            Draw(g, "KALKIŞLAR · SONRAKİ 2 SAAT", 11f, FontStyle.Bold, Color.White, table.X + 22, table.Y + 18);
            string[] heads = { "SEFER", "ROTA", "UÇAK", "STD", "ETD", "KAPI", "DURUM" };
            int[] cx = { 22, 140, 290, 520, 610, 700, 790 };
            for (int i = 0; i < heads.Length; i++) Draw(g, heads[i], 9f, FontStyle.Bold, Dim, table.X + cx[i], table.Y + 58);
            var flights = _data.DailyFlights.ToList();
            int rows = Math.Max(1, (th - 100) / 46), start = flights.Count == 0 ? 0 : (_page * rows) % flights.Count;
            for (int i = 0; i < Math.Min(rows, flights.Count); i++)
            {
                var f = flights[(start + i) % flights.Count];
                int y = table.Y + 86 + i * 46;
                using (var pen = new Pen(Line)) g.DrawLine(pen, table.X + 16, y - 6, table.Right - 16, y - 6);
                var c = f.Status.StartsWith("İptal") ? Red : f.DelayMinutes > 0 ? Amber : f.Status.Contains("Kalktı") || f.Status.Contains("Havada") ? Cyan : Green;
                Draw(g, f.FlightNo, 13f, FontStyle.Bold, Color.White, table.X + cx[0], y);
                Draw(g, f.Route, 13f, FontStyle.Regular, Color.White, table.X + cx[1], y);
                Draw(g, f.Aircraft, 11f, FontStyle.Regular, Dim, table.X + cx[2], y + 2);
                Draw(g, f.Std.ToString("HH:mm"), 13f, FontStyle.Regular, Color.White, table.X + cx[3], y);
                Draw(g, f.Etd?.ToString("HH:mm") ?? "—", 13f, FontStyle.Bold, f.DelayMinutes > 0 ? Amber : Color.White, table.X + cx[4], y);
                Draw(g, f.Gate, 13f, FontStyle.Regular, Color.White, table.X + cx[5], y);
                using (var b = new SolidBrush(c)) g.FillEllipse(b, table.X + cx[6], y + 7, 10, 10);
                Draw(g, f.Status, 12f, FontStyle.Bold, c, table.X + cx[6] + 18, y + 1);
            }

            // uyarılar ve meydanlar
            var right = new Rectangle(table.Right + 16, ty, W - pad - table.Right - 16, th);
            var alertsBox = new Rectangle(right.X, right.Y, right.Width, (int)(right.Height * 0.55) - 8);
            Box(g, alertsBox);
            Draw(g, "KRİTİK UYARILAR", 11f, FontStyle.Bold, Color.White, alertsBox.X + 22, alertsBox.Y + 18);
            int ay = alertsBox.Y + 56;
            foreach (var a in _data.Alerts.Take(5))
            {
                var c = a.Severity == "Kritik" ? Red : Amber;
                using (var b = new SolidBrush(c)) g.FillRectangle(b, alertsBox.X + 22, ay + 2, 4, 40);
                Draw(g, a.Title, 11.5f, FontStyle.Bold, Color.White, alertsBox.X + 36, ay);
                Draw(g, $"{a.Time:HH:mm} · {a.Detail}", 9.5f, FontStyle.Regular, Dim, alertsBox.X + 36, ay + 22, alertsBox.Width - 60);
                ay += 58;
                if (ay > alertsBox.Bottom - 50) break;
            }
            var wx = new Rectangle(right.X, alertsBox.Bottom + 16, right.Width, right.Bottom - alertsBox.Bottom - 16);
            Box(g, wx);
            Draw(g, "MEYDAN DURUMU", 11f, FontStyle.Bold, Color.White, wx.X + 22, wx.Y + 18);
            int wy = wx.Y + 54;
            foreach (var w in _data.WinterStatus.Take(6))
            {
                var c = w.Rwycc.Min() <= 3 ? Red : w.Rwycc.Min() <= 4 ? Amber : Green;
                Draw(g, w.Iata, 12f, FontStyle.Bold, Color.White, wx.X + 22, wy);
                Draw(g, $"RWYCC {w.RwyccText} · {w.TemperatureC}°C", 10f, FontStyle.Regular, Dim, wx.X + 80, wy + 2);
                Draw(g, w.Status, 10f, FontStyle.Bold, c, wx.Right - 150, wy + 2);
                wy += 32;
                if (wy > wx.Bottom - 30) break;
            }
        }

        private static void Box(Graphics g, Rectangle r)
        {
            using var path = Theme.RoundRect(r, 14);
            using var b = new SolidBrush(Panel); g.FillPath(b, path);
            using var p = new Pen(Line); g.DrawPath(p, path);
        }

        private static void Draw(Graphics g, string s, float size, FontStyle style, Color c, int x, int y, int maxWidth = 0)
        {
            using var f = Theme.F(size, style);
            if (maxWidth > 0) TextRenderer.DrawText(g, s, f, new Rectangle(x, y, maxWidth, (int)(size * 2)), c, TextFormatFlags.EndEllipsis);
            else TextRenderer.DrawText(g, s, f, new Point(x, y), c);
        }

        protected override void Dispose(bool disposing) { if (disposing) _timer.Dispose(); base.Dispose(disposing); }
    }

    /// <summary>Bildirim merkezi: zil düğmesinin altında açılan kenarlıksız panel.</summary>
    public class NotificationsForm : XtraForm
    {
        public NotificationsForm(IErpDataService data)
        {
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            Text = "Bildirim merkezi";
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Size = new Size(440, 560);
            BackColor = Color.White;
            Deactivate += (_, __) => Close();

            var tabs = new DevExpress.XtraTab.XtraTabControl { Dock = DockStyle.Fill };
            foreach (var group in new[] { ("Tümü", (Func<AppNotification, bool>)(_ => true)), ("Okunmamış", n => n.Unread), ("Operasyon", n => n.Kind is "delay" or "weather" or "mro"), ("Onaylar", n => n.Kind == "approval") })
            {
                var page = new DevExpress.XtraTab.XtraTabPage { Text = group.Item1, Padding = new Padding(10) };
                var items = data.Notifications.Where(group.Item2).Select(n => (n.Unread ? Theme.Teal : Theme.Border, n.Title, $"{n.Time:HH:mm} · {n.Detail}", (string?)KindText(n.Kind))).ToList();
                var list = items.Count > 0 ? Ui.List(items) : Ui.Label("Bu sekmede bildirim yok.", 9.5f, FontStyle.Regular, Theme.Muted);
                list.Dock = DockStyle.Fill;
                page.Controls.Add(list);
                tabs.TabPages.Add(page);
            }
            var foot = new Panel { Dock = DockStyle.Bottom, Height = 46, Padding = new Padding(10, 6, 10, 6), BackColor = Color.White };
            var markAll = Ui.Button("Tümünü okundu işaretle", false, (_, __) => { foreach (var n in data.Notifications) n.Unread = false; Close(); });
            markAll.Dock = DockStyle.Right; markAll.Width = 200;
            foot.Controls.Add(markAll);
            Controls.Add(tabs);
            Controls.Add(foot);
        }

        private static string KindText(string k) => k switch { "delay" => "Rötar", "weather" => "Hava", "mro" => "Teknik", "approval" => "Onay", _ => "Bilgi" };

        public void ShowNear(Form owner)
        {
            Location = new Point(owner.Right - Width - 24, owner.Top + 84);
            Show(owner);
        }
    }
}
