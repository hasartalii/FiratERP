using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DevExpress.Utils;
using DevExpress.XtraBars;
using DevExpress.XtraBars.Docking2010;
using DevExpress.XtraBars.Docking2010.Views;
using DevExpress.XtraBars.Docking2010.Views.Tabbed;
using DevExpress.XtraBars.Navigation;
using DevExpress.XtraBars.Ribbon;
using DevExpress.XtraEditors;
using FiratERP.Core.Models;
using FiratERP.Core.Services;
using FiratERP.Desktop.Admin.Modules;
using FiratERP.Desktop.Common;

namespace FiratERP.Desktop.Admin
{
    /// <summary>
    /// Yönetim (personel) kabuğu: basit şerit menü, gruplu AccordionControl menüsü,
    /// sekmeli DocumentManager ve durum çubuğu. Her menü öğesi bir modül (XtraUserControl) açar.
    /// </summary>
    public class MainForm : RibbonForm
    {
        private readonly AppUser _user;
        private readonly IErpDataService _data = ServiceLocator.Data;
        private readonly RibbonControl _ribbon = new();
        private readonly RibbonStatusBar _status = new();
        private readonly AccordionControl _nav = new();
        private readonly DocumentManager _docs = new();
        private readonly TabbedView _tabs = new();
        private readonly Dictionary<string, BaseDocument> _open = new();
        private readonly BarStaticItem _crumb = new();

        public record ModuleDef(string Key, string Caption, string Section, Func<IErpDataService, ModuleBase> Factory, string? Badge = null);

        public static readonly ModuleDef[] Modules =
        {
            new("panel", "Ana Panel", "", d => new DashboardModule(d)),
            new("assistant", "Operasyon Asistanı", "", d => new AssistantModule(d)),
            new("plan", "Günlük Uçuş Planı", "OPERASYON", d => new FlightPlanModule(d)),
            new("live", "Canlı Uçuş Takibi", "OPERASYON", d => new LiveTrackingModule(d), "23"),
            new("crisis", "Kriz Simülatörü", "OPERASYON", d => new CrisisModule(d)),
            new("winter", "Kış Operasyon Merkezi", "OPERASYON", d => new WinterOpsModule(d)),
            new("notam", "NOTAM ve Meydan Bilgisi", "OPERASYON", d => new NotamModule(d)),
            new("shift", "Vardiya Devri", "OPERASYON", d => new ShiftHandoverModule(d)),
            new("ground", "Yer Hizmetleri", "OPERASYON", d => new GroundModule(d)),
            new("fleet", "Filo ve Bakım", "TEKNİK", d => new FleetModule(d)),
            new("safety", "Emniyet ve Kalite", "TEKNİK", d => new SafetyModule(d)),
            new("crew", "Ekip Roster", "PERSONEL", d => new CrewRosterModule(d)),
            new("hr", "İnsan Kaynakları", "PERSONEL", d => new HrModule(d)),
            new("sales", "Rezervasyonlar", "TİCARİ VE FİNANS", d => new BookingsModule(d)),
            new("finance", "Finans ve Muhasebe", "TİCARİ VE FİNANS", d => new FinanceModule(d)),
            new("reports", "Raporlar ve Analiz", "YÖNETİM", d => new ReportsModule(d)),
            new("users", "Kullanıcılar ve Yetkiler", "YÖNETİM", d => new UsersModule(d)),
            new("defs", "Sistem ve Tanımlar", "YÖNETİM", d => new DefinitionsModule(d)),
        };

        public MainForm(AppUser user)
        {
            _user = user;
            Text = "Fırat Hava Yolları · ERP";
            Size = new Size(1600, 1000);
            StartPosition = FormStartPosition.CenterScreen;
            WindowState = FormWindowState.Maximized;
            var icon = Theme.Asset("firat-mark.png");
            if (icon is Bitmap bmp) Icon = Icon.FromHandle(bmp.GetHicon());

            BuildRibbon();
            BuildStatusBar();
            BuildNavigation();

            var host = new XtraUserControl { Dock = DockStyle.Fill };
            _docs.ContainerControl = host;
            _docs.View = _tabs;
            _tabs.DocumentProperties.AllowClose = true;
            _tabs.DocumentClosed += (s, e) => { var k = _open.FirstOrDefault(p => p.Value == e.Document).Key; if (k != null) _open.Remove(k); };
            _tabs.DocumentActivated += (s, e) => { if (e.Document != null) _crumb.Caption = e.Document.Caption; };

            Controls.Add(host);
            Controls.Add(_nav);
            Controls.Add(_ribbon);
            Controls.Add(_status);
            host.BringToFront();

            Ribbon = _ribbon;
            StatusBar = _status;
            Load += (_, __) => Open("panel");
        }

        // ------------------------------------------------------------------ şerit
        private void BuildRibbon()
        {
            _ribbon.RibbonStyle = RibbonControlStyle.OfficeUniversal;
            _ribbon.ShowApplicationButton = DefaultBoolean.True;
            _ribbon.ApplicationButtonText = "Dosya";
            _ribbon.ShowToolbarCustomizeItem = false;
            _ribbon.ShowPageHeadersMode = ShowPageHeadersMode.Show;
            _ribbon.ToolbarLocation = RibbonQuickAccessToolbarLocation.Hidden;

            var home = new RibbonPage("Ana Sayfa");
            var g1 = new RibbonPageGroup("Kayıt");
            g1.ItemLinks.Add(Item("Yeni", "Add", (_, __) => Info("Yeni kayıt", "Aktif modülde yeni kayıt formu açılır.")));
            g1.ItemLinks.Add(Item("Düzenle", "Edit", (_, __) => Info("Düzenle", "Seçili kaydın düzenleme formu açılır.")));
            g1.ItemLinks.Add(Item("Yenile", "Refresh", (_, __) => ActiveModule?.RefreshData()));
            var g2 = new RibbonPageGroup("Veri");
            g2.ItemLinks.Add(Item("Excel'e aktar", "ExportToXLSX", (_, __) => ActiveModule?.ExportToExcel()));
            g2.ItemLinks.Add(Item("Yazdır", "Print", (_, __) => ActiveModule?.PrintPreview()));
            var g3 = new RibbonPageGroup("Görünüm");
            g3.ItemLinks.Add(Item("Duvar ekranı", "Monitor", (_, __) => new WallDisplayForm(_data).Show()));
            g3.ItemLinks.Add(Item("Kriz simülatörü", "Chart", (_, __) => Open("crisis")));
            home.Groups.AddRange(new[] { g1, g2, g3 });
            _ribbon.Pages.Add(home);

            var view = new RibbonPage("Görünüm");
            var skins = new RibbonPageGroup("Tema");
            var skinGallery = new SkinRibbonGalleryBarItem();
            _ribbon.Items.Add(skinGallery);
            skins.ItemLinks.Add(skinGallery);
            view.Groups.Add(skins);
            _ribbon.Pages.Add(view);

            // sağ üst: asistan, bildirimler, kullanıcı
            var ai = Item("Fırat Asistan", "Find", (_, __) => Open("assistant"));
            var bell = Item($"Bildirimler ({_data.Notifications.Count(n => n.Unread)})", "Info", (s, e) => new NotificationsForm(_data).ShowNear(this));
            var who = new BarStaticItem { Caption = $"{_user.FullName} · {_user.RoleTitle}" };
            var signOut = Item("Çıkış yap", "Close", (_, __) => (Tag as Action)?.Invoke());
            _ribbon.Items.Add(who);
            _ribbon.PageHeaderItemLinks.Add(ai);
            _ribbon.PageHeaderItemLinks.Add(bell);
            _ribbon.PageHeaderItemLinks.Add(who);
            _ribbon.PageHeaderItemLinks.Add(signOut);
        }

        private BarButtonItem Item(string caption, string imageUri, ItemClickEventHandler click)
        {
            var b = new BarButtonItem { Caption = caption, PaintStyle = BarItemPaintStyle.CaptionGlyph };
            b.ImageOptions.ImageUri.Uri = imageUri;
            b.ItemClick += click;
            _ribbon.Items.Add(b);
            return b;
        }

        private void BuildStatusBar()
        {
            _status.Ribbon = _ribbon;
            var conn = new BarStaticItem { Caption = "● SQLSRV-OPS01 · bağlı (örnek veri)" };
            conn.ItemAppearance.Normal.ForeColor = Theme.Good.Fg;
            var user = new BarStaticItem { Caption = $"Kullanıcı: {_user.FullName}" };
            var clock = new BarStaticItem { Caption = $"UTC {_data.OperationClock.AddHours(-3):HH:mm} · TRT {_data.OperationClock:HH:mm}", Alignment = BarItemLinkAlignment.Right };
            var ver = new BarStaticItem { Caption = "v0.1", Alignment = BarItemLinkAlignment.Right };
            _crumb.Caption = "Ana Panel";
            _ribbon.Items.AddRange(new BarItem[] { conn, user, _crumb, clock, ver });
            _status.ItemLinks.Add(conn); _status.ItemLinks.Add(user); _status.ItemLinks.Add(_crumb); _status.ItemLinks.Add(clock); _status.ItemLinks.Add(ver);
        }

        // ------------------------------------------------------------------ menü
        private void BuildNavigation()
        {
            _nav.Dock = DockStyle.Left;
            _nav.Width = 270;
            _nav.ShowFilterControl = ShowFilterControl.Always;
            _nav.AllowItemSelection = true;
            _nav.Appearance.Item.Normal.Font = Theme.F(9.75f);

            foreach (var m in Modules.Where(m => m.Section == ""))
                _nav.Elements.Add(NavItem(m));

            var fav = new AccordionControlElement(ElementStyle.Group) { Text = "FAVORİLER", Expanded = true };
            foreach (var key in new[] { "plan", "live", "sales" })
            {
                var m = Modules.First(x => x.Key == key);
                fav.Elements.Add(NavItem(m, "★ "));
            }
            _nav.Elements.Add(fav);

            foreach (var section in Modules.Where(m => m.Section != "").Select(m => m.Section).Distinct())
            {
                var g = new AccordionControlElement(ElementStyle.Group) { Text = section, Expanded = true };
                foreach (var m in Modules.Where(m => m.Section == section)) g.Elements.Add(NavItem(m));
                _nav.Elements.Add(g);
            }
            var wall = new AccordionControlElement(ElementStyle.Item) { Text = "Duvar Ekranı (karanlık mod)" };
            wall.Click += (_, __) => new WallDisplayForm(_data).Show();
            _nav.Elements[_nav.Elements.Count - 1].Elements.Add(wall);

            _nav.ElementClick += (s, e) => { if (e.Element.Tag is string key) Open(key); };
        }

        private AccordionControlElement NavItem(ModuleDef m, string prefix = "")
        {
            var el = new AccordionControlElement(ElementStyle.Item) { Text = prefix + m.Caption, Tag = m.Key };
            if (m.Badge != null) el.Hint = $"{m.Badge} uçak havada";
            return el;
        }

        // ------------------------------------------------------------------ modül açma
        public ModuleBase? ActiveModule => _tabs.ActiveDocument?.Control as ModuleBase;

        public void Open(string key)
        {
            if (_open.TryGetValue(key, out var existing)) { _tabs.Controller.Activate(existing); return; }
            var def = Modules.First(m => m.Key == key);
            Cursor = Cursors.WaitCursor;
            try
            {
                var module = def.Factory(_data);
                module.Navigate = Open;
                var doc = _tabs.AddDocument(module);
                doc.Caption = def.Caption;
                _open[key] = doc;
                _tabs.Controller.Activate(doc);
                _crumb.Caption = def.Caption;
            }
            finally { Cursor = Cursors.Default; }
        }

        private void Info(string title, string text) => XtraMessageBox.Show(this, text, title, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
