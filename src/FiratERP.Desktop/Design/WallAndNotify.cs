using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using FiratERP.Core.Models;

namespace FiratERP.Desktop.Design
{
    /// <summary>OCC duvar ekranı (1920×1080, tam ekran). Esc veya çift tıklama ile kapanır.</summary>
    public class WallWindow : DesignWindow
    {
        public WallWindow() : base(1920, 1080, "Fırat ERP · Duvar Ekranı")
        {
            ChromeHeight = 0;
            WindowState = FormWindowState.Maximized;
            KeyPreview = true;
            KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
            var r = AddRegion(new Rectangle(0, 0, 1920, 1080));
            r.Show(DesignState.Load("Duvar"));
            r.DoubleClick += (_, __) => Close();
            Stage.BackColor = Color.FromArgb(7, 17, 28);
        }
        protected override void LayoutRegions()
        {
            if (Regions.Count == 0) return;
            Regions[0].Location = new Point(CenterX, Math.Max(0, (Stage.ClientSize.Height - 1080) / 2));
        }
        protected override void OnSurfaceMouseDown(DesignRegion region, Point design, MouseEventArgs e) { if (e.Clicks == 2) Close(); }
    }

    /// <summary>Bildirim merkezi açılır paneli (440×900).</summary>
    public class NotifyWindow : DesignWindow
    {
        private readonly AdminWindow? _admin;
        private bool _busy;
        public NotifyWindow(AdminWindow? admin = null) : base(440, 900, "Bildirim merkezi")
        {
            _admin = admin;
            ChromeHeight = 0;
            ShowInTaskbar = false;
            var r = AddRegion(new Rectangle(0, 0, 440, 900));
            r.Show(DesignState.Load("Bildirim"));
            if (admin != null) { _list = new LiveCard(new RectangleF(0, 0, 440, 900), admin.ScreenZoom, Build); Stage.Controls.Add(_list); _list.BringToFront(); }
            Deactivate += (_, __) => { if (!_busy) Close(); };
            KeyPreview = true;
            KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
            if (admin != null) ClientSize = new Size((int)(440 * admin.ScreenZoom), (int)(900 * admin.ScreenZoom));
        }
        protected override float ComputeZoom() => _admin?.ScreenZoom ?? 1f;
        private readonly LiveCard? _list; private int _tab;
        internal IEnumerable<(string, Action)> CardActions() => _list?.Actions() ?? new();
        private void Do(Action a) { _busy = true; Close(); _admin?.BeginInvoke(a); }

        private void Build(Painter p)
        {
            var d = FiratERP.Core.Services.ServiceLocator.Data; var db = d as FiratERP.Desktop.Data.DbErpDataService; var all = d.Notifications.OrderByDescending(n => n.Time).ToList();
            p.Title("Bildirimler", $"{all.Count(n => n.Unread)} okunmamış · {d.Approvals.Count} onay bekliyor"); p.TopLink("Tümünü okundu say", () => Do(() => _admin!.MarkRead(false)));
            p.Tabs(new[] { "Tümü", "Bana atanan", "Onaylar", "Sistem" }, _tab, i => { _tab = i; _list!.Rebuild(); });
            if (_tab == 2) { if (d.Approvals.Count == 0) p.Sub("Bekleyen onay yok."); foreach (var a in d.Approvals) p.Row(a.Title, $"{a.Module} · {a.Meta}", a.Amount, null, () => Do(_admin!.ShowApprovals)); return; }
            var l = all.Where(n => _tab == 0 || (_tab == 1 ? n.Kind is "approval" or "delay" : n.Kind is not ("approval" or "delay"))).ToList(); if (l.Count == 0) p.Sub("Bildirim yok.");
            foreach (var n in l)
            {
                var x = n; p.Row((n.Unread ? "●  " : "") + n.Title, $"{n.Detail}\n{n.Time:dd.MM HH:mm}", null, null, () => { if (x.Unread && db != null) { x.Unread = false; db.Update(x, x.Title + " okundu"); } Do(() => { if (x.Kind == "approval") _admin!.ShowApprovals(); else _admin!.Open(x.Kind switch { "weather" => "Kis", "delay" => "Main", "mro" => "Filo", _ => "Main" }); }); }, n.Unread); p.Rule();
            }
            p.Buttons(("Bildirim tercihleri", () => Do(_admin!.NotificationSettings), false), ("Kapat", Close, false));
        }
        public void ShowNear(Form owner)
        {
            var wa = Screen.FromControl(owner).WorkingArea;
            Location = new Point(Math.Min(owner.Right - Width - 16, wa.Right - Width), Math.Max(wa.Top, owner.Top + (int)(52 * (_admin?.ScreenZoom ?? 1f))));
            Height = Math.Min(Height, wa.Bottom - Top);
            Show(owner);
        }
        protected override void LayoutRegions() { if (Regions.Count > 0) Regions[0].Location = Point.Empty; if (_list != null) _list.Bounds = new Rectangle(Point.Empty, Stage.ClientSize); }
        protected override void OnSurfaceMouseDown(DesignRegion region, Point design, MouseEventArgs e) { }
        protected override void OnItemClick(DesignRegion region, ClickMeta click)
        {
            var run = Resolve(click);
            _busy = true;
            Close();
            if (run != null) _admin?.BeginInvoke(run);
        }

        internal Action? Resolve(ClickMeta click)
        {
            var k = Key(click).ToLower(new System.Globalization.CultureInfo("tr-TR"));
            if (_admin == null) return null;
            if (k == "kapat") return () => { };
            if (k == "senaryoyu aç") return () => _admin.Open("Kriz");
            if (k == "yoksay") return () => _admin.MarkRead(true);
            if (k == "incele ve onayla" || k == "onaylar") return _admin.ShowApprovals;
            if (k.StartsWith("tümünü okundu")) return () => _admin.MarkRead(false);
            if (k is "tümü" or "bana atanan" or "sistem") return () => _admin.ShowNotifications(k);
            if (k is "bildirim ayarları" or "bildirim tercihleri") return _admin.NotificationSettings;
            return null;
        }
    }
}
