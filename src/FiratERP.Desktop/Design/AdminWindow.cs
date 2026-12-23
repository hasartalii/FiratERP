using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using FiratERP.Core.Models;
using FiratERP.Core.Services;
using FiratERP.Desktop.Data;

namespace FiratERP.Desktop.Design
{
    /// <summary>
    /// Yönetim uygulaması. Her modül tasarımdaki ekranın kendisidir; ekrandaki veri tablosunun yerine
    /// aynı görünümde gerçek DevExpress GridControl yerleşir ve veriler MSSQL'den gelir.
    /// Şerit ve sayfa düğmeleri (Yeni, Düzenle, Sil, Excel'e aktar, Yazdır, Yenile) etkin tabloda çalışır.
    /// Üstteki arama kutusu tüm kayıtlarda arar; sol menüdeki kutu ekran adına göre gezinir.
    /// </summary>
    public partial class AdminWindow : DesignWindow, IMessageFilter
    {
        private const int Header = 124, SidebarWidth = 241;
        private static readonly CultureInfo Tr = new("tr-TR");
        private readonly AppUser _user;
        private readonly XtraScrollableControl _scroll = new() { AlwaysScrollActiveControlIntoView = false };
        private readonly DesignRegion _top, _body;
        private readonly List<(DataGridOverlay Grid, RectangleF Rect)> _grids = new();
        private readonly DbErpDataService? _db = ServiceLocator.Data as DbErpDataService;
        private string _screen = "Panel";
        private ModulePage? _page;
        private bool _liveQueued;
        private DesignState? _cap;

        /// <summary>Menü etiketi → tasarım ekranı.</summary>
        public static readonly Dictionary<string, string> Routes = new(StringComparer.CurrentCultureIgnoreCase)
        {
            ["Ana Panel"] = "Panel", ["Operasyon Asistanı"] = "Asistan",
            ["Günlük Uçuş Planı"] = "Main", ["Uçuş Operasyonları"] = "Main",
            ["Canlı Uçuş Takibi"] = "Canli", ["Canlı harita"] = "Canli",
            ["Kriz Simülatörü"] = "Kriz", ["Kış Operasyon Merkezi"] = "Kis", ["NOTAM ve Meydan Bilgisi"] = "Notam",
            ["Vardiya Devri"] = "Vardiya", ["Yer Hizmetleri"] = "Yer",
            ["Filo & Bakım"] = "Filo", ["Filo listesi"] = "Filo", ["Emniyet ve Kalite"] = "Emniyet",
            ["Ekip Yönetimi"] = "Ekip", ["Roster Planlama"] = "Ekip", ["İnsan Kaynakları"] = "IK",
            ["Ticari"] = "Ticari", ["Rezervasyonlar"] = "Ticari",
            ["Finans ve Muhasebe"] = "Finans", ["Raporlar ve Analiz"] = "Raporlar",
            ["Kullanıcılar ve Yetkiler"] = "Yetki", ["Sistem ve Tanımlar"] = "Tanimlar",
        };

        public AdminWindow(AppUser user) : base(1440, 1500, "Fırat Hava Yolları · ERP")
        {
            _user = user;
            if (_db != null) _db.CurrentUser = user.FullName;
            ChromeHeight = 48;
            _top = AddRegion(new Rectangle(0, 0, 1440, Header));
            _body = AddRegion(new Rectangle(0, Header, 1440, 1500 - Header), _scroll);
            Stage.Controls.Add(_scroll);
            _top.BringToFront();
            _top.InputEnter += (_, name) => GlobalSearch(_top.InputText(name) ?? "");
            _body.InputEnter += (_, name) => BodyInput(name, _body.InputText(name) ?? "");
            _body.HideInput = i => _sub == null && _cap != null && ScreenData.For(_cap.Meta.screen).Any(sp => sp.TableIndex >= 0 && sp.Cols.Length > 0 && sp.TableIndex < _cap.Meta.tables.Count
                && _cap.Meta.tables[sp.TableIndex] is var t && i.y >= t.table.y && i.y <= t.card.y + t.card.h && i.x >= t.card.x && i.x <= t.card.x + t.card.w);
            _body.ItemsFor = InputItems;
            _body.InputPicked += InputPicked;
            Application.AddMessageFilter(this);
            FormClosed += (_, __) => Application.RemoveMessageFilter(this);
            KeyPreview = true;
            KeyDown += (_, e) => { if (e.Control && e.KeyCode == Keys.K) { _top.Inputs.Values.FirstOrDefault()?.Focus(); e.Handled = true; } else if (e.KeyCode == Keys.F5) { RefreshAll(); e.Handled = true; } };
            if (_db != null) _db.Changed += t => { if (!IsHandleCreated || IsDisposed) return; if (_page == null && t != typeof(AuditEntry)) QueueBody(); if (t == typeof(AppNotification)) BeginInvoke(new Action(() => _top.Refresh(true))); if (_page != null && (_page.Page.Spec.Entity == t)) { _page.Grid.Reload(); _page.RefreshKpis(); } foreach (var g in _grids) if (g.Grid.Spec.Entity == t || t == typeof(AuditEntry) && g.Grid.Spec.Entity == t) g.Grid.Reload(); };
            MakeFullScreen(true);
            Open("Panel");
            var clock = new Timer { Interval = 5000 }; var minute = DateTime.Now.Minute;
            clock.Tick += (_, __) => { if (DateTime.Now.Minute == minute || _top.Inputs.Values.Any(i => i.ContainsFocus || i.Text != "")) return; minute = DateTime.Now.Minute; _top.Refresh(true); };
            clock.Start(); FormClosed += (_, __) => clock.Dispose();
            Shown += (_, __) =>
            {
                _top.Refresh(true); _body.Refresh(true);
                if (_db == null) Notify("Örnek veri modu", "SQL Server'a bağlanılamadı; değişiklikler kaydedilmeyecek. Ayrıntı: dbkur.log");
                else Notify("Hoş geldiniz, " + _user.FullName.Split(' ')[0], $"Veritabanı: {_db.Database.Server} / {_db.Database.Database}");
            };
        }

        // ------------------------------------------------------------------ ekran açma
        public void Open(string screen) => Open(screen, null);
        public void OpenSub(string label) { var sp = SubPages.Find(label) ?? throw new ArgumentException(label); Open(sp.Parent, sp); }

        /// <summary>Ekranı açar. sub verilirse ana ekranın menüsü korunur, içerik alanına alt sayfa (DevExpress) yerleşir.</summary>
        private void Open(string screen, SubPage? sub)
        {
            if (!DesignState.Exists(screen)) { Notify(screen, "Bu ekranın tasarım dosyası bulunamadı."); return; }
            Cursor = Cursors.WaitCursor;
            SuspendLayout();
            try
            {
                var cap = DesignState.Load(screen);
                _screen = sub == null ? screen : sub.Spec.Screen;
                _cap = cap;
                var title = TitleOf(cap);
                _top.TextFilter = html => TopLive(sub == null || title == null ? html : html.Replace(">" + title + "</div>", ">" + Fit(sub.Label, title.Length + 2) + "</div>"));
                _body.TextFilter = html => BodyLive(sub == null ? html : SubPages.ActivateMenu(html, sub.Label), cap.Meta.screen);
                if (_page != null) { _scroll.Controls.Remove(_page); _page.Dispose(); _page = null; }
                if (sub != null)
                {
                    _page = new ModulePage(sub, _db, Zoom);
                    _page.Grid.RowDoubleClick += row => Edit(sub.Spec, row);
                    _page.Command += c => { if (c == "new") New(); else if (c == "excel") Export(false); else if (c == "print") Export(true); else RefreshAll(); };
                    _scroll.Controls.Add(_page);
                }
                DesignHeight = cap.Meta.H;
                _top.Show(cap);
                _body.Show(cap, new Rectangle(0, Header, sub == null ? cap.Meta.W : SidebarWidth, cap.Meta.H - Header));
                _scroll.BackColor = Color.FromArgb(245, 246, 248);
                _scroll.AutoScrollPosition = Point.Empty;
                _body.Location = new Point(CenterX, 0);
                if (sub == null) { BuildGrids(cap); BuildCards(cap); } else { ClearGrids(); ClearCards(); }
                _parts.Clear();
                BuildMap();
                _page?.BringToFront();
                LayoutRegions();
                Text = "Fırat ERP · " + (sub?.Label ?? title ?? screen);
            }
            finally { ResumeLayout(true); Cursor = Cursors.Default; }
        }

        private static string Fit(string t, int n) => t.Length <= n ? t : t[..Math.Max(3, n - 1)].TrimEnd() + "…";

        /// <summary>Üst şeritteki saat ve kullanıcı adı.</summary>
        private string TopLive(string h) => System.Text.RegularExpressions.Regex.Replace(h, "(font-size:9px[^>]*>)3(</div>)", m => m.Groups[1].Value + D.Notifications.Count(n => n.Unread) + m.Groups[2].Value).Replace(">19:52 TRT<", $">{DateTime.Now:HH:mm} TRT<").Replace(">16:52 UTC<", $">{DateTime.UtcNow:HH:mm} UTC<").Replace(">Okan K.<", ">" + Fit(_user.FullName, 14) + "<");

        /// <summary>Menü rozetleri, durum çubuğu ve Günlük Uçuş Planı göstergeleri veritabanından gelir.</summary>
        private string BodyLive(string h, string screen)
        {
            string R(string html, string pat, string to) => System.Text.RegularExpressions.Regex.Replace(html, pat, m => m.Groups[1].Value + to + m.Groups[2].Value, System.Text.RegularExpressions.RegexOptions.Singleline);
            var fl = D.DailyFlights; var late = fl.Where(f => f.DelayMinutes > 0).ToList();
            int air = D.LiveFlights.Count, cancel = fl.Count(f => f.Status.Contains("İptal")), flying = fl.Count(f => f.Status.Contains("Uçuşta"));
            // Rozet, menü satırında etiketten önce gelir; yalnız o satırdaki sayı değişir.
            string Badge(string html, string label, string old, int n)
            {
                for (int at = html.IndexOf(">" + label + "</div>", StringComparison.Ordinal); at >= 0; at = html.IndexOf(">" + label + "</div>", at + 1, StringComparison.Ordinal))
                {
                    int b = html.LastIndexOf(">" + old + "</div>", at, StringComparison.Ordinal);
                    if (b >= 0 && at - b < 700) return html.Remove(b + 1, old.Length).Insert(b + 1, n.ToString());
                }
                return html;
            }
            h = Badge(h, "Canlı Uçuş Takibi", "23", air);
            h = Badge(h, "Gecikme Yönetimi", "14", late.Count);
            h = h.Replace("SQLSRV-OPS01 · bağlı", _db != null ? "SQL Server · bağlı" : "Örnek veri modu").Replace(">FiratERP_Prod<", ">" + (_db?.Database.Database ?? "—") + "<").Replace("v0.1 taslak", "sürüm 1.0")
                 .Replace("UTC 16:52 · TRT 19:52", DateTime.Now.ToString("dd.MM.yyyy", Tr)).Replace("Kullanıcı: Okan K. (OCC)", "Kullanıcı: " + _user.FullName);
            h = R(h, @"(>)\d+ / [\d.]+ kayıt(<)", ScreenData.For(screen).FirstOrDefault(x => x.TableIndex >= 0) is { } sp && _db != null ? _db.Set(sp.Entity).Count + " kayıt" : "");
            if (screen == "Panel") h = h.Replace("Veriler 19:52'de güncellendi", $"Veriler {DateTime.Now:HH:mm}'de okundu").Replace("İyi akşamlar, Okan", (DateTime.Now.Hour < 12 ? "Günaydın, " : DateTime.Now.Hour < 18 ? "İyi günler, " : "İyi akşamlar, ") + _user.FullName.Split(' ')[0]);
            if (screen == "Vardiya" && D.ShiftItems.All(x => x.Acknowledged)) h = h.Replace(">Okuma bekleniyor<", ">Devraldı<");
            if (screen == "Main") h = h.Replace(">186<", $">{fl.Count}<").Replace(">14<", $">{late.Count}<").Replace(">23<", $">{flying}<").Replace(">2<", $">{cancel}<");
            if (screen == "Filo") h = h.Replace(">42<", $">{D.Fleet.Count}<").Replace(">38<", $">{D.Fleet.Count(a => a.Status.Contains("hazır"))}<").Replace(">3<", $">{D.Fleet.Count(a => a.Status.Contains("Check") || a.Status.Contains("Bakım"))}<").Replace(">1<", $">{D.Fleet.Count(a => a.Status == "AOG")}<");
            if (screen == "Ticari") h = h.Replace(">2.418<", $">{D.Bookings.Count}<").Replace(">137<", $">{D.Bookings.Count(x => x.Status == "Opsiyonlu")}<").Replace(">2.104<", $">{D.Bookings.Count(x => x.Status.Contains("Biletli"))}<").Replace(">177<", $">{D.Bookings.Count(x => x.Status.Contains("ptal") || x.Status.Contains("ade"))}<");
            string Z(string html, string z, string text) => z == "" ? html : System.Text.RegularExpressions.Regex.Replace(html, "(z-index:" + z + "\">)[^<]*(</div>)", m => m.Groups[1].Value + text.Replace("<", "&lt;") + m.Groups[2].Value);
            if (_page == null && _cap?.Meta.screen == screen)
            {
                var k = Kpis(screen); var km = _cap.Meta.kpis;
                for (int i = 0; i < km.Count && i < k.Length; i++) { h = Z(h, km[i].label, k[i].L); h = Z(h, km[i].value, k[i].V); h = Z(h, km[i].sub, k[i].S); }
                if (HeadText(screen) is { } ht) h = Z(h, _cap.Meta.headSub, ht);
            }
            return h;
        }

        /// <summary>Göstergeleri ve kartları bir sonraki boş anda bir kez yeniler.</summary>
        private void QueueBody()
        {
            if (_liveQueued || !IsHandleCreated) return; _liveQueued = true;
            BeginInvoke(new Action(() => { _liveQueued = false; if (IsDisposed || _page != null) return; _body.Refresh(true); Repaint(); }));
        }

        internal string CurrentScreen => _page != null ? "" : _cap?.Meta.screen ?? "";
        private SubPage? _sub => _page?.Page;

        /// <summary>Ekranın sayfa başlığı (başlık şeridindeki içerik yolunun son öğesi).</summary>
        private static string? TitleOf(DesignState cap)
        {
            var m = System.Text.RegularExpressions.Regex.Match(cap.Body, @"font-size:12\.5px;color:rgb\(255, 255, 255\);font-weight:600;z-index:\d+"">([^<]+)</div>");
            return m.Success ? m.Groups[1].Value : null;
        }

        protected override void OnZoomChanged()
        {
            if (_cap == null) return;
            var sub = _sub;
            Open(_cap.Meta.screen, sub);
        }

        private void ClearGrids()
        {
            foreach (var g in _grids) { _scroll.Controls.Remove(g.Grid); g.Grid.Dispose(); }
            _grids.Clear();
        }

        private void BuildGrids(DesignState cap)
        {
            ClearGrids();
            foreach (var spec in ScreenData.For(_screen).Where(s => s.TableIndex >= 0 && s.Cols.Length > 0))
            {
                if (spec.TableIndex >= cap.Meta.tables.Count) continue;
                var t = cap.Meta.tables[spec.TableIndex];
                // Tablo başlığından kartın altına kadar: kartın başlığı ve araç çubuğu tasarımdaki gibi kalır.
                float inset = Math.Max(1f, (float)t.radius * 0.35f);
                var rect = new RectangleF((float)t.card.x + 1, (float)t.table.y, (float)t.card.w - 2, (float)(t.card.y + t.card.h - t.table.y) - inset);
                var grid = new DataGridOverlay(spec, _db, Zoom);
                grid.View.OptionsView.ShowGroupPanel = false; // tasarımdaki gruplama kutusuna tıklayınca açılır
                grid.RowDoubleClick += row => Edit(spec, row);
                _scroll.Controls.Add(grid);
                grid.BringToFront();
                _grids.Add((grid, rect));
                RestoreView(grid);
                if (_screen == "Canli") grid.View.FocusedRowChanged += (_, __) => { if (grid.View.GetFocusedRow() is LiveFlight lf) _liveMap?.Select(lf.FlightNo); };
                if (_screen == "Tanimlar") { grid.View.FocusedRowChanged += (_, __) => FillAirport(); }
            }
        }

        protected override void LayoutRegions()
        {
            if (_top == null) return;
            int x = CenterX;
            _top.Location = new Point(x, 0);
            _scroll.Bounds = new Rectangle(0, S(Header), Stage.ClientSize.Width, Math.Max(0, Stage.ClientSize.Height - S(Header)));
            _body.Location = new Point(x + _scroll.AutoScrollPosition.X, _scroll.AutoScrollPosition.Y);
            foreach (var (grid, r) in _grids)
                grid.Bounds = new Rectangle(_body.Left + S(r.X), _body.Top + S(r.Y - Header), S(r.Width), S(r.Height));
            PlaceCards();
            if (_map != null) _map.Bounds = new Rectangle(_body.Left + S(MapRect.X), _body.Top + S(MapRect.Y - Header), S(MapRect.Width), S(MapRect.Height));
            if (_page != null)
            {
                // İçerik alanı: sol menünün sağı, görünür yükseklik kadar (sayfa kaydırılsa da menü ile birlikte hareket eder).
                int left = S(SidebarWidth);
                _page.Bounds = new Rectangle(_body.Left + left, _body.Top, S(DesignWidth) - left, Math.Max(_scroll.ClientSize.Height, S(860)));
            }
            Stage.BackColor = Color.FromArgb(16, 40, 63);
        }

        private DataGridOverlay? ActiveGrid => _page?.Grid ?? _grids.Select(g => g.Grid).FirstOrDefault(g => g.ContainsFocus) ?? _grids.Select(g => g.Grid).FirstOrDefault(g => !g.Spec.ReadOnly) ?? _grids.Select(g => g.Grid).FirstOrDefault();
        private ScreenSpec? PrimarySpec => _page?.Page.Spec ?? ActiveGrid?.Spec ?? ScreenData.For(_screen).FirstOrDefault(s => !s.ReadOnly);

        // ------------------------------------------------------------------ komutlar
        protected override void OnItemClick(DesignRegion region, ClickMeta click)
        {
            var run = Resolve(region, click);
            if (run != null) run();
            else Dlg.Info(this, Key(click), "Bu öğe bilgi amaçlıdır; bağlı bir işlemi yok.");
        }

        // ------------------------------------------------------------------ hızlı kaydırma
        /// <summary>Fare tekeri: sayfa her adımda ekranın yaklaşık altıda biri kadar kayar; kendi içinde kaydırılabilen tablo ve harita kendi tekerini kullanır.</summary>
        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != 0x20A || ActiveForm != this || !_scroll.IsHandleCreated) return false;
            var pos = MousePosition;
            if (!_scroll.RectangleToScreen(_scroll.ClientRectangle).Contains(pos)) return false;
            var target = FromChildHandle(m.HWnd);
            if (target != null && target.FindForm() != this) return false;
            bool over(Control c) => c.RectangleToScreen(c.ClientRectangle).Contains(pos);
            int delta = (short)((long)m.WParam >> 16);
            if (_map != null && over(_map) || _chat != null && over(_chat)) return false;
            foreach (var c in _cards) if (over(c) && c.CanScroll(delta)) return false;
            foreach (var g in _grids.Select(x => x.Grid).Concat(_page != null ? new[] { _page.Grid } : Array.Empty<DataGridOverlay>()))
                if (over(g) && g.CanScroll(delta)) return false;
            int max = Math.Max(0, Math.Max(_body.Height, _page?.Height ?? 0) - _scroll.ClientSize.Height);
            int cur = -_scroll.AutoScrollPosition.Y;
            int next = Math.Clamp(cur - (int)(delta / 120.0 * _scroll.ClientSize.Height / 6), 0, max);
            if (next != cur) { _scroll.AutoScrollPosition = new Point(0, next); _scroll.Update(); }
            return true;
        }

        // ------------------------------------------------------------------ sayfadaki kutular
        private readonly Dictionary<string, string> _parts = new();

        private IEnumerable<string>? InputItems(InputMeta i) => (_cap?.Meta.screen, i.name) switch
        {
            ("Main", "in3") => D.DailyFlights.SelectMany(f => new[] { f.From, f.To }).Distinct().OrderBy(x => x).Prepend("Tüm istasyonlar"),
            ("Main", "in4") => D.DailyFlights.Select(f => f.AircraftType).Distinct().OrderBy(x => x).Prepend("Tümü"),
            ("Filo", "in2") => D.Fleet.Select(f => f.Type).Distinct().OrderBy(x => x).Prepend("Tümü"),
            ("Filo", "in3") => D.Fleet.Select(f => f.Location).Distinct().OrderBy(x => x).Prepend("Tüm üsler"),
            ("Ekip", "in3") => D.Crew.Select(f => f.Fleet).Distinct().OrderBy(x => x).Prepend("Tüm filolar"),
            ("Ekip", "in4") => D.Crew.Select(f => f.Role).Distinct().OrderBy(x => x).Prepend("Tümü"),
            ("Ticari", "in3") => new[] { "Tüm tarihler", "Aralık", "Ocak", "Şubat" },
            ("Ticari", "in4") => D.Bookings.Select(f => f.Channel).Distinct().OrderBy(x => x).Prepend("Tümü"),
            ("Kriz", "in2") => new[] { "Meydan kapanması" },
            ("Kriz", "in3") => D.Airports.Select(a => $"{a.Iata} · {a.City}"),
            ("Kriz", "in5") => new[] { "Kar · SNOWTAM", "Sis", "Fırtına", "Pist kapanması", "Teknik" },
            _ => null,
        };

        private void InputPicked(string name, string text)
        {
            var v = text.Replace("'", "''"); bool all = text.StartsWith("Tüm");
            string? e = (_cap?.Meta.screen, name) switch
            {
                ("Main", "in2") => DateTime.TryParse(text, Tr, DateTimeStyles.None, out var d) ? $"[Std] >= #{d:yyyy-MM-dd}# And [Std] < #{d.AddDays(1):yyyy-MM-dd}#" : "",
                ("Main", "in3") => all ? "" : $"([From] = '{v}' Or [To] = '{v}')",
                ("Main", "in4") => all ? "" : $"[AircraftType] = '{v}'",
                ("Filo", "in2") => all ? "" : $"[Type] = '{v}'",
                ("Filo", "in3") => all ? "" : $"[Location] = '{v}'",
                ("Ticari", "in3") => text switch { "Aralık" => "Contains([FirstFlight], '.12')", "Ocak" => "Contains([FirstFlight], '.01')", "Şubat" => "Contains([FirstFlight], '.02')", _ => "" },
                ("Ticari", "in4") => all ? "" : $"[Channel] = '{v}'",
                _ => null,
            };
            if (e != null) { _parts[name] = e; Filter(null, string.Join(" And ", _parts.Values.Where(x => x != ""))); return; }
            if (_cap?.Meta.screen == "Kriz") { CrisisChanged(); return; }
            if (_cap?.Meta.screen == "Ekip") BeginInvoke(new Action(() => { OpenSub("Ekip Listesi"); if (!all) Filter(null, name == "in3" ? $"[Fleet] = '{v}'" : $"[Role] = '{v}'"); }));
        }

        private void BodyInput(string name, string text)
        {
            if (name == "in1") { MenuSearch(text); return; }
            var s = _sub == null ? _cap?.Meta.screen : null;
            if (s == "Asistan") { if (text.Trim() != "") Assistant(text.Trim()); return; }
            if (s == "Raporlar") { Reports(null); return; }
            if (s == "Kriz") { CrisisChanged(); return; }
            if (s == "Tanimlar" && name != "in2") { SaveAirport(); return; }
            if (s == "Ekip") { if (name == "in2") Roster("hafta"); else BeginInvoke(new Action(() => { OpenSub("Ekip Listesi"); WithGrid(g => g.View.ApplyFindFilter(text)); })); return; }
            WithGrid(g => g.View.ApplyFindFilter(text));
        }

        private static bool IsNew(string low) =>
            low.StartsWith("yeni ") || low == "yeni" || low.Contains(" ekle") || low.EndsWith("ekle") || low.Contains("oluştur") && !low.Contains("rapor oluştur")
            || low.Contains("davet et") || low.Contains("iş emri aç") || low.StartsWith("görev ata") || low == "emniyet raporu";

        private void New()
        {
            var spec = PrimarySpec;
            if (spec == null || spec.ReadOnly || _db == null) { Notify("Yeni kayıt", _db == null ? "Örnek veri modunda kayıt eklenemez." : "Bu ekranda yeni kayıt oluşturulmaz."); return; }
            var item = spec.Create?.Invoke() ?? Activator.CreateInstance(spec.Entity)!;
            using var f = new EditForm(spec, item, true);
            if (f.ShowDialog(this) != DialogResult.OK) return;
            _db.Insert(item);
            Notify(spec.NewLabel, DbErpDataService.Label(spec.Entity) + " oluşturuldu: " + DbErpDataService.Describe(item));
            FocusRow(item);
        }

        private void Edit(ScreenSpec spec, object row)
        {
            if (_db == null) { Notify("Düzenle", "Örnek veri modunda kayıt değiştirilemez."); return; }
            if (row is LiveFlight) { FlightDetail(null); return; }
            if (spec.ReadOnly) { XtraMessageBox.Show(this, string.Join("\n", Db.Columns(row.GetType()).Select(p => $"{p.Name}: {p.GetValue(row)}")), DbErpDataService.Label(spec.Entity)); return; }
            using var f = new EditForm(spec, row, false);
            if (f.ShowDialog(this) != DialogResult.OK) return;
            _db.Update(row);
        }

        private void DeleteSelected(bool cancelFlight)
        {
            var g = ActiveGrid;
            if (g?.Selected is not object row || _db == null) { Notify("Sil", "Önce tablodan bir kayıt seçin."); return; }
            var name = DbErpDataService.Describe(row);
            if (cancelFlight && row is Flight fl)
            {
                if (XtraMessageBox.Show(this, $"{fl.FlightNo} {fl.Route} seferi iptal edilsin mi?\nYolculara bildirim ve yeniden rezervasyon süreci başlatılır.", "Seferi iptal et", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                fl.Status = "İptal"; _db.Update(fl, fl.FlightNo + " iptal edildi");
                return;
            }
            if (XtraMessageBox.Show(this, $"\"{name}\" kaydı kalıcı olarak silinsin mi?", "Kaydı sil", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            _db.Delete(row);
        }

        private void AcknowledgeShift()
        {
            if (NoDb()) return; var l = D.ShiftItems.Where(x => !x.Acknowledged).ToList();
            if (l.Count == 0) { Dlg.Info(this, "Vardiya devri", "Tüm maddeler zaten devralınmış."); return; }
            if (!Dlg.Ask(this, "Vardiya devri", $"{l.Count} açık maddeyi okuyup devraldığınızı onaylıyor musunuz?")) return;
            foreach (var s in l) { s.Acknowledged = true; _db!.Update(s, "Devralındı: " + s.Title); }
            Save(new ActionItem { Kind = "Vardiya devri", Title = D.OperationClock.ToString("dd.MM.yyyy", Tr) + " vardiyası", Detail = l.Count + " madde", Status = "Tamamlandı" });
            Notify("Vardiya devralındı", $"{_user.FullName} tüm maddeleri devraldı; denetim kaydına işlendi.");
        }

        private void RefreshAll()
        {
            if (_db != null) foreach (var g in _grids) _db.Reload(g.Grid.Spec.Entity);
            foreach (var g in _grids) g.Grid.Reload();
            QueueBody();
            if (_page != null) { _db?.Reload(_page.Page.Spec.Entity); _page.Grid.Reload(); _page.RefreshKpis(); }
            Notify("Yenilendi", "Veriler veritabanından yeniden okundu.");
        }

        private void FocusRow(object item)
        {
            foreach (var grid in _grids.Select(g => g.Grid).Concat(_page != null ? new[] { _page.Grid } : Array.Empty<DataGridOverlay>()))
            {
                for (int i = 0; i < grid.View.RowCount; i++)
                    if (ReferenceEquals(grid.View.GetRow(i), item)) { grid.View.FocusedRowHandle = i; grid.View.MakeRowVisible(i); return; }
            }
        }

        // ------------------------------------------------------------------ dışa aktarma ve raporlar
        private void Export(bool pdf)
        {
            var g = ActiveGrid;
            if (g == null) { Dlg.Info(this, pdf ? "Yazdır" : "Excel'e aktar", "Bu ekranda dışa aktarılacak tablo yok. Raporlar ekranından hazır raporları kullanabilirsiniz."); return; }
            if (pdf) { if (!Dlg.Test) g.ShowRibbonPrintPreview(); return; }
            var file = Dlg.SaveAs(this, "Excel çalışma kitabı (*.xlsx)|*.xlsx", $"{DbErpDataService.Label(g.Spec.Entity)}_{DateTime.Now:yyyyMMdd_HHmm}.xlsx");
            if (file == null) return;
            try { g.ExportToXlsx(file); }
            catch (System.IO.IOException) { Dlg.Info(this, "Excel'e aktar", "Dosya başka bir programda açık. Kapatıp yeniden deneyin veya farklı bir ad verin."); return; }
            _db?.Audit(_user.FullName, "Excel'e aktardı", DbErpDataService.Label(g.Spec.Entity), "Başarılı");
            Notify("Excel'e aktarıldı", file);
            Dlg.Launch(file);
        }

        private void RunReport(string title)
        {
            var path = ReportRunner.Run(title, ServiceLocator.Data);
            _db?.Audit(_user.FullName, "Rapor oluşturdu", title, "Başarılı");
            Notify("Rapor hazır", path);
            Dlg.Launch(path);
        }

        // ------------------------------------------------------------------ arama
        private void MenuSearch(string q)
        {
            q = q.Trim();
            if (q.Length == 0) return;
            var hit = Routes.FirstOrDefault(r => r.Key.Contains(q, StringComparison.CurrentCultureIgnoreCase));
            var sp = SubPages.All.FirstOrDefault(p => p.Label.Contains(q, StringComparison.CurrentCultureIgnoreCase));
            if (hit.Key != null) Open(hit.Value); else if (sp != null) Open(sp.Parent, sp); else Notify("Menüde ara", $"\"{q}\" ile eşleşen ekran yok.");
        }

        private void GlobalSearch(string q)
        {
            q = q.Trim();
            if (q.Length < 2) return;
            var results = SearchWindow.Find(q, ServiceLocator.Data);
            if (results.Count == 0) { Notify("Arama", $"\"{q}\" için sonuç bulunamadı."); return; }
            using var w = new SearchWindow(q, results);
            if (w.ShowDialog(this) == DialogResult.OK && w.Picked != null)
            {
                Open(w.Picked.Screen);
                FocusRow(w.Picked.Item);
            }
        }
    }
}
