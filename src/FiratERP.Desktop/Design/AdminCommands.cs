using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using FiratERP.Core.Logic;
using FiratERP.Core.Models;
using FiratERP.Core.Services;
using FiratERP.Desktop.Admin.Modules;
using FiratERP.Desktop.Common;
using FiratERP.Desktop.Data;

namespace FiratERP.Desktop.Design
{
    /// <summary>
    /// Yönetim ekranlarındaki her düğme, sekme, çip ve bağlantının karşılığı.
    /// <see cref="Resolve"/> tıklanan etiketi çalıştırılacak işe çevirir; karşılığı olmayan etiket için null döner
    /// (otomatik test tüm ekranları tarayıp null dönen etiket kalmadığını doğrular).
    /// </summary>
    public partial class AdminWindow
    {
        private static IErpDataService D => ServiceLocator.Data;
        private static string Low(string s) => s.Replace("\n", " ").Trim().ToLower(Tr);
        private static GridCol C(string f, string c, int w = 0, string? fmt = null, bool r = false, bool st = false) => new(f, c, w, fmt, r, st);

        internal Action? Resolve(DesignRegion region, ClickMeta click)
        {
            var key = Key(click);
            var k = Low(key);
            var raw = Low(click.label);
            bool top = region == _top;

            // ---------------- gezinme
            if (raw.StartsWith("fırat hava yolları")) return () => Open("Panel");
            if (raw == "filo listesi" || !top && click.x < SidebarWidth)
            {
                if (Routes.TryGetValue(key, out var r0)) return () => Open(r0);
                if (SubPages.Find(key) is SubPage s0) return () => Open(s0.Parent, s0);
                if (k == "duvar ekranı") return () => new WallWindow().Show(this);
                if (k.StartsWith("menüyü daralt")) return ToggleGroup;
                if (k == "düzenle") return Favorites;
            }

            // ---------------- başlık ve şerit (tüm ekranlarda ortak)
            if (top)
            {
                if (raw.StartsWith("uygulama başlatıcı")) return Launcher;
                if (raw.StartsWith("bildirimler")) return () => new NotifyWindow(this).ShowNear(this);
                if (raw.StartsWith("ekip mesajları")) return () => Items("Mesaj", "Yeni mesaj", "Ekip mesajları", "Ekipler arası mesajlar · veritabanında saklanır");
                if (raw == "yardım") return Help;
                if (raw == "ayarlar" || raw.StartsWith("ok ")) return UserMenu;
                if (raw == "ana sayfa") return () => { _top.Mark(click); ScrollTo(0); };
                if (raw == "dosya") return () => Dlg.Menu(this, FileMenu());
                if (raw is "görünüm" or "şerit görünümü" or "harita") return () => Dlg.Menu(this, ViewMenu());
                if (raw == "diğer komutlar") return () => Dlg.Menu(this, ScreenMenu(null));
                if (TabGroups.TryGetValue(raw, out var words)) return () => Dlg.Menu(this, ScreenMenu(words));
            }
            if (raw == "sekmeyi kapat") return () => { if (_cap?.Meta.screen == "Panel") Dlg.Info(this, "Ana Panel", "Ana Panel sabit sekmedir, kapatılamaz."); else Open("Panel"); };
            if (raw == "favorilerden çıkar") return ToggleFavorite;
            if (raw == "paylaş") return () => Dlg.Menu(this, new (string, Action)[] { ("PDF olarak hazırla", () => Export(true)), ("Excel'e aktar", () => Export(false)), ("Ekip arkadaşına gönder…", () => AddItem("Mesaj", "Mesaj gönder", Text.Replace("Fırat ERP · ", "") + " ekranını inceleyin", "")) });
            if (raw == "gruplama alanı") return () => WithGrid(g => g.View.OptionsView.ShowGroupPanel = !g.View.OptionsView.ShowGroupPanel);
            if (raw == "sütun seçici") return () => WithGrid(g => g.View.ShowCustomization());
            if (raw == "filtre düzenleyici") return () => WithGrid(g => g.View.ShowFilterEditor(g.View.Columns[0]));

            // Alt sayfadayken şeritteki "Yeni…" ana ekranın kaydını oluşturur.
            if (top && _page != null && k.StartsWith("yeni ")) { var parent = _page.Page.Parent; return () => { Open(parent); New(); }; }

            // ---------------- ekrana özel
            var own = ScreenCommand(_cap?.Meta.screen ?? "", k, raw, click);
            if (own != null) return own;

            // ---------------- genel kayıt komutları
            if (k.Contains("excel") || k.Contains("dışa aktar")) return () => Export(false);
            if (k.Contains("yazdır") || k == "pdf") return () => Export(true);
            if (k.StartsWith("yenile")) return RefreshAll;
            if (k == "düzenle") return EditSelected;
            if (IsNew(k)) return New;
            if (Routes.TryGetValue(key, out var r1)) return () => Open(r1);
            if (SubPages.Find(key) is SubPage s1) return () => Open(s1.Parent, s1);
            return null;
        }

        /// <summary>Şerit sekmesi → o sekmenin komutlarını seçen anahtar kelimeler (boş: tüm ekran komutları).</summary>
        private static readonly Dictionary<string, string[]> TabGroups = new()
        {
            ["uçuş"] = new[] { "sefer", "kapı", "uçak", "gecikme", "yolcu" }, ["raporlar"] = new[] { "rapor", "excel", "pdf", "yazdır" }, ["sefer araçlarısefer"] = new[] { "sefer", "kapı", "uçak", "gecikme", "yolcu" },
            ["planlama"] = new[] { "roster", "görev", "yayınla", "taslağ", "yedek" }, ["denetim"] = new[] { "denetim", "risk", "düzeltici", "bildirim" }, ["bakım"] = new[] { "iş emri", "bakım", "ad / sb", "teknik", "ertelenen" },
            ["malzeme"] = new[] { "parça", "stok", "rotable" }, ["muhasebe"] = new[] { "fiş", "ödeme", "mutabakat", "masraf", "bütçe" }, ["bordro"] = new[] { "personel", "izin", "içe aktar", "organizasyon" },
            ["meydan"] = new[] { "snowtam", "meydan", "buzlanma", "sıvı", "pad" }, ["senaryo"] = new[] { "senaryo", "hesapla", "plan", "onay" }, ["biletleme"] = new[] { "pnr", "bilet", "değişiklik", "iade" },
            ["gelir"] = new[] { "tahsilat", "emd", "koltuk" }, ["apron"] = new[] { "görev", "ekipman", "kapı", "gantt", "apron" }, ["güvenlik"] = new[] { "oturum", "erişim", "denetim", "rol" },
        };

        private Action? ScreenCommand(string s, string k, string raw, ClickMeta c)
        {
            switch (s)
            {
                case "Panel":
                    if (raw is "bugün" or "7 gün" or "30 gün" or "bu çeyrek") return () => { _body.Mark(c, "dönem"); Period(c.label.Trim(), raw switch { "bugün" => 1, "7 gün" => 7, "30 gün" => 30, _ => 90 }); };
                    if (raw == "incele") return () => Approvals(null);
                    if (raw == "tümü") return Events;
                    if (raw == "ayrıntı") return DelayCosts;
                    if (raw == "rapor") return () => RunReport("Gelir raporu");
                    if (raw == "rapor oluştur") return PickReport;
                    if (raw is "paneli düzenle" or "düzeni kaydet") return () => Items("Panel penceresi", "Pencere ekle", "Panel düzeni", "Kayıtlı canlı pencereler · açmak için seçip \"Pencereyi aç\"a basın", new WorkAction("Pencereyi aç", r => { Chart(((ActionItem)r!).Title); return false; }, true));
                    if (raw == "pencere ekle") return () => Dlg.Menu(this, ChartNames.Select(n => (n, (Action)(() => { Save(new ActionItem { Kind = "Panel penceresi", Title = n, Status = "Kayıtlı" }); Chart(n); }))));
                    if (raw == "varsayılana dön") return () => { if (_db != null && Dlg.Ask(this, "Varsayılana dön", "Eklediğiniz panel pencereleri kaldırılsın mı?")) foreach (var i in _db.Set<ActionItem>().Where(x => x.Kind == "Panel penceresi").ToList()) _db.Delete(i); };
                    if (raw is "zamanla" or "e-posta ile gönder") return Schedule;
                    break;

                case "Asistan":
                    if (k is "gönder" or "yeni sohbet") return () => Assistant(k == "gönder" ? InputOf(_body, "in2") : null);
                    if (raw is "geçmiş" or "sohbet geçmişi") return () => Items("Asistan sorusu", "Soru ekle", "Sohbet geçmişi", "Asistana sorduğunuz sorular", new WorkAction("Yeniden sor", r => { Assistant(((ActionItem)r!).Title); return false; }, true));
                    if (raw == "taslak oluştur") return () => AddItem("Taslak", "Taslak oluştur", "Asistan önerisi", "Onaylanana kadar uygulanmaz");
                    if (raw == "veri erişimi") return DatabaseInfo;
                    if (raw.EndsWith("?") || raw.StartsWith("ftl") || raw.Contains("son 1 saat")) return () => Assistant(c.label.Trim());
                    break;

                case "Canli":
                    if (raw is "tam ekran" or "uçuşa odaklan") return () => { var lm = new LiveMap(D, _liveMap?.Selected, Zoom, true, true, D.WinterStatus.Where(w => w.Status != "Açık").Select(w => w.Iata)); lm.ShowAll(); ShowHost("Canlı harita", lm.Map); lm.Dispose(); };
                    if (raw is "rotalar" or "hava durumu" or "hava sahası (fır)" or "hava sahası (fir)" or "havalimanları" or "yerdeki uçaklar") return () => ToggleLayer(raw);
                    if (raw == "yakınlaştır") return () => ZoomMap(1);
                    if (raw == "uzaklaştır") return () => ZoomMap(-1);
                    if (raw == "seçili uçağa odaklan") return CenterMap;
                    if (raw == "haritayı yenile") return () => { RefreshAll(); BuildMap(); };
                    if (raw == "takibi duraklat") return () => _liveMap?.SetSpeed(D.Traffic.Paused ? 1 : 0);
                    if (raw == "acars mesajı") return () => AddItem("ACARS", "ACARS mesajı", (Row<LiveFlight>()?.FlightNo ?? "") + " · ", "Mesaj metni", "Kuyrukta");
                    if (raw == "uyarı kuralları") return () => Items("Uyarı kuralı", "Kural ekle", "Uyarı kuralları", "Rötar, irtifa ve rota sapması için tanımlı kurallar");
                    if (raw == "sefer detayı") return () => FlightDetail(null);
                    break;

                case "Main":
                    if (raw.StartsWith("tümü ")) return () => Filter(c, "");
                    if (raw.StartsWith("uçuşta ")) return () => Filter(c, "Contains([Status], 'Uçuşta')");
                    if (raw.StartsWith("rötarlı ")) return () => Filter(c, "[DelayMinutes] > 0");
                    if (raw.StartsWith("iptal ")) return () => Filter(c, "Contains([Status], 'İptal')");
                    if (raw == "seferi iptal et") return () => DeleteSelected(true);
                    if (raw is "gecikme kodu" or "gecikme kodu ekle") return () => EditFields<Flight>("Gecikme kodu", ("DelayMinutes", "Rötar (dk)"), ("DelayCode", "Gecikme kodu"), ("DelayReason", "Gecikme nedeni"), ("Etd", "Tahmini kalkış"), ("Status", "Durum"));
                    if (raw == "kapı değiştir") return () => EditFields<Flight>("Kapı değiştir", ("Gate", "Kapı"));
                    if (raw == "uçak değiştir") return () => EditFields<Flight>("Uçak değiştir", ("Registration", "Tescil"), ("AircraftType", "Uçak tipi"), ("Capacity", "Kapasite"));
                    if (raw == "yolculara bildir") return () => { var f = Need<Flight>(); if (f != null) AddItem("Yolcu bildirimi", "Yolculara bildir", $"{f.FlightNo} {f.Route}", f.DelayMinutes > 0 ? $"Seferiniz {f.DelayMinutes} dk gecikmeli kalkacaktır." : "Seferiniz planlandığı gibi kalkacaktır.", "Kuyrukta"); };
                    if (raw == "zaman çizelgesi") return FlightTimeline;
                    if (raw == "hareket tablosu") return Movements;
                    if (raw == "harita görünümü") return () => Open("Canli");
                    if (raw == "görünümü kaydet") return SaveView;
                    if (raw is "genel" or "ekip" or "yük & yakıt" or "kayıt") return () => { _body.Mark(c, "detay"); FlightDetail(raw); };
                    if (raw == "bağlantıları gör") return Connections;
                    break;

                case "Filo":
                    if (raw.StartsWith("tümü ")) return () => Filter(c, "");
                    if (raw.StartsWith("servise hazır")) return () => Filter(c, "Contains([Status], 'hazır')");
                    if (raw.StartsWith("bakımda")) return () => Filter(c, "Contains([Status], 'Check') Or Contains([Status], 'Bakım')");
                    if (raw.StartsWith("aog")) return () => Filter(c, "[Status] = 'AOG'");
                    if (raw is "iş emri aç" or "iş emrini aç" || raw.StartsWith("i̇e-") || raw.StartsWith("ie-") || raw.StartsWith("işe-") || raw.Contains("-04811")) return () => OpenSub("İş Emirleri");
                    if (raw is "bakım planı" or "bakım takvimi") return () => OpenSub("Bakım Programı");
                    if (raw is "ad / sb takibi" or "ertelenen arızalar") return () => OpenSub("AD / SB Uyumluluğu");
                    if (raw.StartsWith("teknik kayıt")) return AircraftHealthWindow;
                    if (raw == "parça talebi") return () => Items("Parça talebi", "Talep aç", "Parça talepleri", "Bakım için açılan parça talepleri");
                    if (raw == "stok durumu") return () => OpenSub("Parça & Stok");
                    if (raw == "rotable takibi") return () => Items("Rotable", "Bileşen ekle", "Rotable takibi", "Onarıma giden ve dönen döner bileşenler");
                    if (raw == "tedarikçiyi ara") return () => AddItem("Tedarikçi görüşmesi", "Tedarikçi görüşmesi", "TC-XYF hidrolik pompa", "Görüşme notu");
                    if (raw == "tümü") return AircraftHealthWindow;
                    break;

                case "Ekip":
                    if (raw is "otomatik roster") return AutoRoster;
                    if (raw is "yayınla" or "roster'ı yayınla") return () => { if (_db != null && Dlg.Ask(this, "Roster'ı yayınla", $"{D.CrewDuties.Count} görev ekiplere yayınlansın mı?")) { Save(new ActionItem { Kind = "Roster sürümü", Title = $"Yayın {DateTime.Now:dd.MM.yyyy HH:mm}", Detail = $"{D.CrewDuties.Count} görev", Status = "Yayınlandı" }); Notify("Roster yayınlandı", "Yeni sürüm kaydedildi."); } };
                    if (raw == "taslağı kaydet") return () => { Save(new ActionItem { Kind = "Roster sürümü", Title = $"Taslak {DateTime.Now:dd.MM.yyyy HH:mm}", Detail = $"{D.CrewDuties.Count} görev", Status = "Taslak" }); Notify("Taslak kaydedildi", "Önceki sürümler listesinden görebilirsiniz."); };
                    if (raw is "önceki sürümler" or "geçmiş") return () => Items("Roster sürümü", "Sürüm notu", "Roster sürümleri", "Taslak ve yayınlanan sürümler");
                    if (raw == "değişim talepleri") return () => OpenSub("Değişim Talepleri");
                    if (raw == "yedek ekip çağır") return CallStandby;
                    if (raw is "yorgunluk riski" or "ftl kontrolü" or "ftl kontrolü çalıştır" or "limitler") return () => OpenSub("Uçuş Süre Limitleri");
                    if (raw is "lisans uyarıları" or "lisanslar" or "simülatör planla") return () => OpenSub("Eğitim & Lisanslar");
                    if (raw is "önceki hafta" or "sonraki hafta" or "gün" or "hafta" or "ay" or "zaman çizelgesi") return () => { if (raw is "gün" or "hafta" or "ay") _body.Mark(c, "görünüm"); if (raw == "önceki hafta") _rosterWeek--; if (raw == "sonraki hafta") _rosterWeek++; Roster(raw); };
                    if (raw == "profili aç") return () => OpenSub("Ekip Listesi");
                    if (raw.Contains("excel")) return () => OpenSub("Pairing Oluşturma");
                    break;

                case "Emniyet":
                    if (raw is "bildirim oluştur") return New;
                    if (raw == "risk değerlendir") return () => { EditFields<SafetyReport>("Risk değerlendir", ("Likelihood", "Olasılık (1-5)"), ("Severity", "Şiddet (1-5)")); if (Row<SafetyReport>() is { } r && _db != null) { var risk = SafetyRisk.Classify(r.Likelihood, r.Severity); if (risk != r.Risk) { r.Risk = risk; _db.Update(r, r.No + " risk: " + risk); } } };
                    if (raw == "düzeltici faaliyet") return () => Items("Düzeltici faaliyet", "Faaliyet ekle", "Düzeltici ve önleyici faaliyetler", "Emniyet raporlarına bağlı faaliyetler");
                    if (raw == "gizli bildirim kutusu") return () => Items("Gizli bildirim", "Gizli bildirim yaz", "Gizli bildirim kutusu", "Bildiren adı kaydedilmez", null, true);
                    if (raw == "denetim planı" || raw.StartsWith("esr-")) return raw == "denetim planı" ? () => Items("Denetim", "Denetim planla", "Denetim planı", "İç ve dış denetimler") : EditSelected;
                    if (raw == "shgm raporu") return () => RunReport("Emniyet raporu (SHGM)");
                    break;

                case "Finans":
                    if (raw == "yeni fiş") return () => AddItem("Muhasebe fişi", "Yeni fiş", "", "Tutar ve açıklama");
                    if (raw is "ödeme onayı" or "ödemeler") return () => Approvals(null);
                    if (raw == "banka mutabakatı") return () => Items("Banka mutabakatı", "Kalem ekle", "Banka mutabakatı", "Eşleşmeyen hareketler");
                    if (raw == "masraf merkezi") return New;
                    if (raw is "bütçe vs gerçekleşen") return () => Chart("Bütçe ve gerçekleşen");
                    if (raw == "bütçe raporu") return () => RunReport("Bütçe raporu");
                    break;

                case "IK":
                    if (raw == "izin talebi") return () => OpenSub("Değişim Talepleri");
                    if (raw == "izin talepleri") return Leaves;
                    if (raw is "reddet" or "onayla") return () => LeaveDecision(c, raw == "onayla");
                    if (raw == "toplu içe aktar") return () => ImportCsv<Employee>("Sicil");
                    if (raw == "organizasyon şeması") return OrgChart;
                    if (raw is "eğitim planla" or "sertifika takibi") return () => OpenSub("Eğitim & Lisanslar");
                    break;

                case "Kis":
                    if (raw is "snowtam al" or "notam'lar" or "notam") return () => Open("Notam");
                    if (raw == "yedek meydan planla") return Alternates;
                    if (raw == "buzlanma sırası") return () => Deicing();
                    if (raw == "sıvı stok girişi") return FluidStock;
                    if (raw == "pad atama") return () => EditFields<DeicingJob>("Pad atama", ("Pad", "Pad"), ("Fluid", "Sıvı tipi"), ("Status", "Durum"));
                    if (raw.StartsWith("kar tahmini")) return Alternates;
                    if (raw == "planı onayla") return () => { if (Dlg.Ask(this, "Planı onayla", "Kış operasyon planı onaylansın mı?")) { Save(new ActionItem { Kind = "Kış planı", Title = "Kış operasyon planı", Status = "Onaylandı" }); Notify("Plan onaylandı", "Onay kaydı oluşturuldu."); } };
                    if (raw == "kriz simülatöründe aç") return () => Open("Kriz");
                    break;

                case "Kriz":
                    if (raw is "1 sa" or "3 sa" or "6 sa" or "tüm gece") return () => { _crisisHours = raw switch { "1 sa" => 1, "3 sa" => 3, "6 sa" => 6, _ => 10 }; _body.Mark(c, "süre"); CrisisChanged(); };
                    if (raw is "etkiyi hesapla" or "yeniden hesapla") return () => { CrisisChanged(); Notify("Kriz simülatörü", CrisisSummary()); };
                    if (raw == "planları karşılaştır") return Crisis;
                    if (raw == "yeni senaryo") return () => ShowHost("Kriz simülatörü", new CrisisModule(D));
                    if (raw == "senaryoyu kaydet") return () => { Save(new ActionItem { Kind = "Kriz senaryosu", Title = $"{CrisisAirport()} · {_crisisHours} sa kapanma", Detail = CrisisSummary(), Status = "Kayıtlı" }); Notify("Senaryo kaydedildi", "Kayıtlı senaryolar listesine eklendi."); };
                    if (raw == "kayıtlı senaryolar") return () => Items("Kriz senaryosu", "Senaryo ekle", "Kayıtlı senaryolar", "Kaydedilen simülasyon sonuçları");
                    if (raw is "onaya gönder" or "b planını onaya gönder") return () => SendPlan(_crisisPlan);
                    if (raw == "bu planı seç") return () => { _crisisPlan = PlanAt(c); _body.Mark(c, "plan"); Notify("Plan " + _crisisPlan, "Plan seçildi. \"Onaya Gönder\" ile onaya sunabilirsiniz."); };
                    if (raw == "ayrıntı") return Crisis;
                    if (raw.StartsWith("rapor")) return () => RunReport("Kriz etki raporu");
                    break;

                case "Notam":
                    if (raw == "şimdi güncelle") return () => { _db?.Reload(typeof(Notam)); Notify("NOTAM", $"{D.Notams.Count} NOTAM veritabanından okundu. Canlı NOTAM servisi bağlı değil."); };
                    if (raw is "brifing paketi" or "brifing paketi oluştur" or "paketi oluştur" or "pdf") return Briefing;
                    if (raw == "abonelikler") return () => Items("NOTAM aboneliği", "Abonelik ekle", "NOTAM abonelikleri", "Meydan bazlı takip listesi");
                    if (raw == "filtreyi kaydet") return () => AddItem("Kayıtlı filtre", "Filtreyi kaydet", "Kritik NOTAM'lar", "");
                    if (raw.Contains("excel")) return () => Notams(null, null);
                    if (raw.StartsWith("tümü")) return () => { _body.Mark(c, "tür"); Notams(null, null); };
                    if (raw.StartsWith("kritik")) return () => { _body.Mark(c, "tür"); Notams(null, "Kritik"); };
                    foreach (var cat in new[] { "Pist", "Seyrüsefer", "Meydan" }) if (raw.StartsWith(cat.ToLower(Tr))) return () => { _body.Mark(c, "tür"); Notams(null, cat); };
                    if (System.Text.RegularExpressions.Regex.Match(c.label, @"\bLT[A-Z]{2}\b") is { Success: true } m) return () => { _body.Mark(c, "meydan"); Notams(m.Value, null); };
                    break;

                case "Raporlar":
                    if (raw is "rapor tasarımcısı" or "tasarımcıyı aç") return Designer;
                    if (raw == "zamanla") return Schedule;
                    if (raw is "çalıştır" or "raporu aç") return PickReport;
                    if (raw == "pdf") return PickReport;
                    if (raw == "favori") return () => Reports("Favori");
                    if (raw == "yeni rapor") return New;
                    if (raw.StartsWith("tümü")) return () => { _body.Mark(c, "kategori"); Reports(null); };
                    if (raw.StartsWith("favoriler")) return () => { _body.Mark(c, "kategori"); Reports("Favori"); };
                    foreach (var cat in new[] { "Operasyon", "Ticari", "Teknik", "Ekip", "Finans", "Emniyet", "Mevzuat" }) if (raw.StartsWith(cat.ToLower(Tr))) return () => { _body.Mark(c, "kategori"); Reports(cat); };
                    break;

                case "Tanimlar":
                    if (raw is "yeni kayıt" or "yeni havalimanı") return New;
                    if (raw == "içe aktar") return () => ImportCsv<Airport>("Icao");
                    if (raw == "değişiklik geçmişi") return () => AuditWindow("Meydan");
                    if (raw == "kaydet") return SaveAirport;
                    if (raw == "vazgeç") return FillAirport;
                    if (raw.StartsWith("havalimanları")) return () => { _body.Mark(c, "tanım"); Filter(null, ""); };
                    if (raw.StartsWith("uçak tipleri")) return () => ShowList("Uçak tipleri", "Filodaki tipler", () => D.Fleet.GroupBy(a => a.Type).Select(g => new { Tip = g.Key, Adet = g.Count(), Saat = g.Sum(a => a.FlightHours) }).ToList(), new[] { C("Tip", "Tip", 200), C("Adet", "Uçak", 100, null, true), C("Saat", "Toplam FH", 120, "N0", true) });
                    if (raw.StartsWith("uçaklar")) return () => Open("Filo");
                    foreach (var (p, kind, add) in new[] { ("kabin", "Kabin sınıfı", "Sınıf ekle"), ("tarifeler", "Ücret sınıfı", "Ücret sınıfı ekle"), ("gecikme kodları", "Gecikme kodu", "Kod ekle"), ("onay akış", "Onay akışı", "Akış ekle"), ("bildirim kural", "Bildirim kuralı", "Kural ekle"), ("para birim", "Para birimi", "Para birimi ekle"), ("tatil", "Tatil", "Gün ekle") })
                        if (raw.StartsWith(p)) return () => { _body.Mark(c, "tanım"); SeedDefinitions(kind); Items(kind, add, c.label.Split('\n')[0].Trim(), "Sistem tanımları"); };
                    break;

                case "Ticari":
                    if (raw.StartsWith("tümü ")) return () => Filter(c, "");
                    if (raw.StartsWith("opsiyonlu")) return () => Filter(c, "[Status] = 'Opsiyonlu'");
                    if (raw.StartsWith("biletli")) return () => Filter(c, "Contains([Status], 'Biletli')");
                    if (raw.StartsWith("iptal/")) return () => Filter(c, "Contains([Status], 'İptal') Or Contains([Status], 'İade')");
                    if (raw is "bilet kes" or "tahsilat" or "tahsil et ve bilet kes") return () => SetBooking("Biletli", "Tahsilat ve biletleme", "tahsil edilip bilet kesilsin mi?");
                    if (raw.StartsWith("değişiklik")) return () => EditFields<Booking>("Değişiklik / reissue", ("Itinerary", "Güzergâh"), ("FirstFlight", "İlk uçuş"), ("Cabin", "Sınıf"), ("Amount", "Tutar"));
                    if (raw == "iade") return () => SetBooking("İade edildi", "İade", "iade edilsin mi?");
                    if (raw == "pnr iptal") return () => SetBooking("İptal", "PNR iptal", "iptal edilsin mi?");
                    if (raw.StartsWith("ek hizmet")) return () => { var b = Need<Booking>(); if (b != null) AddItem("EMD", "Ek hizmet (EMD)", b.Pnr + " · ek bagaj", "", "Açık"); };
                    if (raw is "koltuk seçimi" or "koltuk seç") return () => { var b = Need<Booking>(); if (b != null) AddItem("Koltuk", "Koltuk seçimi", b.Pnr, "Koltuk: 12A", "Atandı"); };
                    if (raw == "gelişmiş arama") return () => WithGrid(g => g.View.ShowFilterEditor(g.View.Columns[0]));
                    if (raw is "özet" or "yolcular" or "ödeme" or "geçmiş") return () => { _body.Mark(c, "detay"); BookingDetail(raw); };
                    if (raw.StartsWith("pnr ")) return () => BookingDetail("özet");
                    break;

                case "Vardiya":
                    if (raw == "özeti yenile") return RefreshAll;
                    if (raw == "not ekle") return NewShift;
                    if (raw.Contains("devraldım")) return AcknowledgeShift;
                    if (raw == "önceki devirler") return () => Items("Vardiya devri", "Devir notu", "Önceki devirler", "Tamamlanan vardiya devirleri");
                    if (raw == "özeti yazdır") return () => Export(true);
                    break;

                case "Yer":
                    if (raw == "gecikme bildir") return () => EditFields<ActiveTurnaround>("Gecikme bildir", ("TargetOffBlock", "Hedef kalkış"), ("Status", "Durum"));
                    if (raw == "kapı değişikliği") return () => EditFields<ActiveTurnaround>("Kapı değişikliği", ("Gate", "Kapı"));
                    if (raw == "ekipman talebi") return () => Items("Ekipman talebi", "Talep aç", "Ekipman talepleri", "GSE talepleri");
                    if (raw == "görev ata") return () => AddItem("Yer hizmeti görevi", "Görev ata", (Row<ActiveTurnaround>()?.FlightNo ?? "") + " · ", "Görev açıklaması");
                    if (raw == "gantt" || raw.Contains("turnaround")) return () => ShowHost("Turnaround Gantt", new GroundModule(D));
                    if (raw == "apron haritası") return Stands;
                    if (raw is "ıst" or "ist" or "saw" or "esb" or "tümü") return () => Filter(c, raw == "tümü" ? "" : StationFilter(c.label.Trim()));
                    break;

                case "Yetki":
                    if (raw is "rol oluştur") return New;
                    if (raw == "kullanıcı davet et") return Users;
                    if (raw == "toplu içe aktar") return () => ImportCsv<AppUser>("Id");
                    if (raw == "oturumları sonlandır") return () => { if (Dlg.Ask(this, "Oturum", "Oturumunuz kapatılıp giriş ekranına dönülsün mü?")) SignOut(); };
                    if (raw is "erişim incelemesi" or "incele") return Users;
                    if (raw == "denetim kaydı") return () => AuditWindow(null);
                    if (raw == "değişiklikleri kaydet") return () => Permissions(_role);
                    foreach (var r in D.Roles.Select(x => x.Name).Append("Yolcu (self servis)")) if (raw.StartsWith(Low(r))) return () => { _role = r; _body.Mark(c, "rol"); Permissions(r); };
                    break;
            }
            return null;
        }

        // ================================================================== yardımcılar
        private int _crisisHours = 3, _rosterWeek;
        private string _crisisPlan = "B", _role = "Sistem yöneticisi";

        private void ScrollTo(int y) => _scroll.AutoScrollPosition = new Point(0, y);
        private T? Row<T>() where T : class => ActiveGrid?.Selected as T;
        private T? Need<T>() where T : class { if (_page != null && _page.Page.Spec.Entity != typeof(T)) Open(_page.Page.Parent); var r = Row<T>(); if (r == null) Dlg.Info(this, "Kayıt seçin", "Bu işlem için önce tablodan bir satır seçin."); return r; }
        private void WithGrid(Action<DataGridOverlay> a) { var g = ActiveGrid; if (g != null) a(g); else Dlg.Info(this, "Tablo yok", "Bu ekranda veri tablosu bulunmuyor."); }
        private static string? InputOf(DesignRegion r, string n) => r.InputText(n) is { Length: > 0 } s ? s : null;

        private void Filter(ClickMeta? c, string expr)
        {
            if (c != null) _body.Mark(c, "filtre");
            WithGrid(g => g.View.ActiveFilterString = expr);
        }

        /// <summary>IST, SAW, ESB kapı biçimlerine göre değil, seferin kalkış meydanına göre süzer.</summary>
        private static string StationFilter(string iata)
        {
            var nos = D.DailyFlights.Where(f => f.From == iata).Select(f => $"'{f.FlightNo}'").ToList();
            return nos.Count == 0 ? "[FlightNo] = '—'" : $"[FlightNo] In ({string.Join(", ", nos)})";
        }

        private void ShowList(string title, string sub, Func<IList> rows, GridCol[] cols, params WorkAction[] a) { using var w = new WorkWindow(title, sub, rows, cols, a); w.ShowDialog(this); }
        private void ShowHost(string title, Control c, bool big = true) { using var w = new HostWindow(title, c, big); w.ShowDialog(this); }

        private bool NoDb() { if (_db != null) return false; Dlg.Info(this, "Veritabanı", "SQL Server bağlantısı olmadığı için bu işlem kaydedilemez."); return true; }
        private void Save(ActionItem i) { if (NoDb()) return; i.CreatedBy = _user.FullName; if (i.Assignee == "") i.Assignee = _user.FullName; _db!.Insert(i, $"{i.Kind} · {i.Title}"); }

        private static ScreenSpec ItemSpec(string kind, string label, bool anonymous = false) => new()
        {
            Entity = typeof(ActionItem), NewLabel = label, Filter = o => ((ActionItem)o).Kind == kind,
            Cols = new[] { C("Title", "Başlık", 260), C("Detail", "Ayrıntı", 320), C("Assignee", "Sorumlu", 120), C("Due", "Tarih", 100, "dd.MM.yyyy HH:mm"), C("Status", "Durum", 100, null, false, true), C("CreatedAt", "Oluşturma", 110, "dd.MM.yyyy HH:mm") },
            Fields = new() { ["Title"] = "Başlık", ["Detail"] = "Ayrıntı", ["Assignee"] = "Sorumlu", ["Due"] = "Tarih", ["Status"] = "Durum" },
        };

        private void Items(string kind, string newLabel, string title, string sub, WorkAction? extra = null, bool anonymous = false)
        {
            if (NoDb()) return;
            var spec = ItemSpec(kind, newLabel);
            var who = anonymous ? "Gizli" : _user.FullName;
            var full = new ScreenSpec { Entity = spec.Entity, NewLabel = newLabel, Filter = spec.Filter, Cols = spec.Cols, Fields = spec.Fields, Create = () => new ActionItem { Kind = kind, Assignee = who, CreatedBy = who } };
            var acts = new List<WorkAction>();
            if (extra != null) acts.Add(extra);
            acts.Add(new("Tamamlandı", r => { var i = (ActionItem)r!; i.Status = "Tamamlandı"; _db!.Update(i, $"{i.Kind} · {i.Title} tamamlandı"); return true; }));
            using var w = WorkWindow.Entity(title, sub, _db!, full, acts.ToArray());
            w.ShowDialog(this);
        }

        private void AddItem(string kind, string label, string title, string detail, string status = "Açık")
        {
            if (NoDb()) return;
            var i = new ActionItem { Kind = kind, Title = title, Detail = detail, Status = status, Assignee = _user.FullName, CreatedBy = _user.FullName };
            using var f = new EditForm(ItemSpec(kind, label), i, true);
            if (f.ShowDialog(this) != DialogResult.OK) return;
            _db!.Insert(i, $"{kind} · {i.Title}");
            Notify(label, status == "Kuyrukta" ? "Kaydedildi ve gönderim kuyruğuna alındı. Dış gönderim servisi henüz bağlı değil." : "Kaydedildi.");
        }

        private void EditSelected() { var g = ActiveGrid; if (g?.Selected != null) Edit(g.Spec, g.Selected); else Dlg.Info(this, "Düzenle", "Önce tablodan bir kayıt seçin."); }

        private void EditFields<T>(string label, params (string, string)[] fields) where T : class
        {
            var r = Need<T>(); if (r == null || NoDb()) return;
            using var f = new EditForm(new ScreenSpec { Entity = typeof(T), NewLabel = label, Fields = fields.ToDictionary(x => x.Item1, x => x.Item2) }, r, false) { Text = label };
            if (f.ShowDialog(this) == DialogResult.OK) _db!.Update(r, DbErpDataService.Describe(r) + " · " + label);
        }

        // ================================================================== menüler
        private void Launcher()
        {
            var l = Routes.GroupBy(r => r.Value).Select(g => (g.First().Key, (Action)(() => Open(g.Key)))).ToList();
            l.Add(("-", () => { }));
            l.AddRange(SubPages.All.Select(p => (p.Group + " › " + p.Label, (Action)(() => Open(p.Parent, p)))));
            Dlg.Menu(this, l);
        }

        private IEnumerable<(string, Action)> FileMenu() => new (string, Action)[]
        {
            ("Yeni kayıt", New), ("Excel'e aktar", () => Export(false)), ("Yazdır / PDF", () => Export(true)), ("Yenile", RefreshAll), ("-", () => { }),
            ("Veritabanı bilgisi", DatabaseInfo), ("Şifremi değiştir", ChangePassword), ("-", () => { }), ("Oturumu kapat", SignOut), ("Çıkış", Close),
        };

        private IEnumerable<(string, Action)> ViewMenu() => new (string, Action)[]
        {
            ("Filtre satırını göster / gizle", () => WithGrid(g => g.View.OptionsView.ShowAutoFilterRow = !g.View.OptionsView.ShowAutoFilterRow)),
            ("Gruplama panelini göster / gizle", () => WithGrid(g => g.View.OptionsView.ShowGroupPanel = !g.View.OptionsView.ShowGroupPanel)),
            ("Sütun seçici", () => WithGrid(g => g.View.ShowCustomization())),
            ("Sütunları sığdır", () => WithGrid(g => g.View.BestFitColumns())),
            ("Filtreleri temizle", () => WithGrid(g => { g.View.ActiveFilterString = ""; g.View.ApplyFindFilter(""); })),
            ("-", () => { }), ("Sayfa başına dön", () => ScrollTo(0)), ("Yenile", RefreshAll),
        };

        /// <summary>Bu ekranın şeritteki komutları; words verilirse yalnız o sekmeye ait olanlar.</summary>
        private IEnumerable<(string, Action)> ScreenMenu(string[]? words)
        {
            var skip = new HashSet<string> { "dosya", "ana sayfa", "görünüm", "şerit görünümü", "diğer komutlar", "yardım", "ayarlar", "harita" };
            var res = new List<(string, Action)>();
            foreach (var c in _cap!.Meta.clicks.Where(c => c.y >= 80 && c.y < Header))
            {
                var l = Low(c.label);
                if (skip.Contains(l) || TabGroups.ContainsKey(l) || res.Any(r => r.Item1 == c.label.Trim())) continue;
                if (words != null && !words.Any(l.Contains)) continue;
                if (Resolve(_top, c) is { } a) res.Add((c.label.Replace("\n", " ").Trim(), a));
            }
            if (res.Count == 0 || words == null) res.AddRange(new (string, Action)[] { ("-", () => { }), ("Excel'e aktar", () => Export(false)), ("Yazdır / PDF", () => Export(true)), ("Yenile", RefreshAll) });
            return res;
        }

        private void UserMenu() => Dlg.Menu(this, new (string, Action)[]
        {
            ("Şifremi değiştir", ChangePassword), ("Bildirim tercihleri", () => Items("Bildirim tercihi", "Tercih ekle", "Bildirim tercihleri", "Hangi olaylarda uyarılacağınızı belirler")),
            ("Etkinlik geçmişim", () => AuditWindow(_user.FullName)), ("Veritabanı bilgisi", DatabaseInfo), ("-", () => { }), ("Oturumu kapat", SignOut),
        });

        internal void SignOut() { _db?.Audit(_user.FullName, "Oturum kapatma", "Kimlik doğrulama", "Başarılı"); (Tag as Action)?.Invoke(); }

        /// <summary>Etkin ekranın menü grubunu kapatıp ana panele döner (menü tam ekran düzende sabit genişliktedir).</summary>
        private void ToggleGroup() => Launcher();

        private void ToggleFavorite()
        {
            if (NoDb()) return;
            var name = Text.Replace("Fırat ERP · ", "");
            var f = _db!.Set<ActionItem>().FirstOrDefault(i => i.Kind == "Favori" && i.Title == name && i.CreatedBy == _user.FullName);
            if (f != null) { _db.Delete(f); Notify("Favoriler", name + " favorilerden çıkarıldı."); }
            else { Save(new ActionItem { Kind = "Favori", Title = name, Status = "Aktif" }); Notify("Favoriler", name + " favorilere eklendi."); }
        }

        private void Favorites() => Items("Favori", "Favori ekle", "Favoriler", "Sık kullandığınız ekranlar", new WorkAction("Ekranı aç", r => { var t = ((ActionItem)r!).Title; BeginInvoke(new Action(() => MenuSearch(t))); return false; }, true));

        private void Help() => ShowList("Yardım", "Sık kullanılan işlemler", () => new[]
        {
            new { Konu = "Kayıt ekleme", Aciklama = "Şeritteki \"Yeni…\" düğmesi veya Dosya › Yeni kayıt" }, new { Konu = "Kayıt düzenleme", Aciklama = "Tabloda satıra çift tıklayın" },
            new { Konu = "Filtreleme", Aciklama = "Sütun başlığının altındaki satıra yazın veya üstteki çiplere tıklayın" }, new { Konu = "Gruplama", Aciklama = "Sütun başlığını tablonun üstüne sürükleyin" },
            new { Konu = "Genel arama", Aciklama = "Üstteki kutuya sefer, PNR, tescil veya personel yazıp Enter'a basın (Ctrl+K)" }, new { Konu = "Pencere kapatma", Aciklama = "Açılan pencereler Esc ile kapanır" },
        }.ToList(), new[] { C("Konu", "Konu", 200), C("Aciklama", "Nasıl yapılır", 640) });

        private void DatabaseInfo()
        {
            if (NoDb()) return;
            ShowList("Veritabanı", $"{_db!.Database.Server} / {_db.Database.Database}", () => DbErpDataService.EntityTypes.Where(t => t != typeof(Credential) && t != typeof(TwoFactorLink)).Select(t => new { Tablo = t.Name, Ad = DbErpDataService.Label(t), Kayit = _db.Set(t).Count }).ToList(),
                new[] { C("Tablo", "Tablo", 220), C("Ad", "Açıklama", 260), C("Kayit", "Kayıt", 100, "N0", true) });
        }

        private void ChangePassword()
        {
            if (NoDb()) return;
            using var f = new PasswordForm();
            if (f.ShowDialog(this) != DialogResult.OK) return;
            if (!_db!.VerifyPassword(_user.Id, f.Current)) { Dlg.Info(this, "Şifre", "Mevcut şifre hatalı."); return; }
            _db.SetPassword(_user.Id, f.New); Dlg.Info(this, "Şifre", "Şifreniz değiştirildi.");
        }

        // ================================================================== panel
        private void Approvals(string? module) => ShowList("Onay bekleyenler", "Kararlar denetim kaydına işlenir", () => D.Approvals.ToList(),
            new[] { C("Title", "Talep", 320), C("Module", "Modül", 120), C("Meta", "Bilgi", 260), C("Amount", "Tutar", 120, null, true), C("Urgent", "Acil", 60) },
            new WorkAction("Onayla", r => Decide((Approval)r!, true), true), new WorkAction("Reddet", r => Decide((Approval)r!, false)));

        private bool Decide(Approval a, bool ok)
        {
            if (NoDb() || !Dlg.Ask(this, ok ? "Onayla" : "Reddet", $"{a.Title} talebi {(ok ? "onaylansın" : "reddedilsin")} mı?")) return false;
            _db!.Delete(a, a.Title + (ok ? " · onaylandı" : " · reddedildi"));
            Save(new ActionItem { Kind = "Onay kararı", Title = a.Title, Detail = $"{a.Module} · {a.Amount}", Status = ok ? "Onaylandı" : "Reddedildi" });
            return true;
        }

        internal void MarkRead(bool firstOnly)
        {
            if (NoDb()) return;
            var l = _db!.Set<AppNotification>().Where(n => n.Unread).OrderByDescending(n => n.Time).ToList();
            foreach (var n in firstOnly ? l.Take(1) : l) { n.Unread = false; _db.Update(n, n.Title + " okundu"); }
            Notify("Bildirimler", l.Count == 0 ? "Okunmamış bildirim yok." : firstOnly ? "Bildirim yoksayıldı." : $"{l.Count} bildirim okundu işaretlendi.");
        }
        internal void ShowNotifications(string tab) => ShowList("Bildirimler", tab, () => D.Notifications.Where(n => tab == "tümü" || (tab == "bana atanan" ? n.Kind is "approval" or "delay" : n.Kind is "info" or "weather" or "mro")).OrderByDescending(n => n.Time).ToList(),
            new[] { C("Time", "Zaman", 90, "HH:mm"), C("Title", "Bildirim", 380), C("Detail", "Ayrıntı", 380), C("Unread", "Okunmadı", 80) },
            new WorkAction("Okundu işaretle", r => { if (NoDb()) return false; var n = (AppNotification)r!; n.Unread = false; _db!.Update(n, n.Title + " okundu"); return true; }, true));
        internal void NotificationSettings() => Items("Bildirim tercihi", "Tercih ekle", "Bildirim tercihleri", "Hangi olaylarda uyarılacağınızı belirler");
        internal void ShowApprovals() => Approvals(null);

        private void Events() => ShowList("Son olaylar", "Tüm modüllerden uyarılar", () => D.Alerts.OrderByDescending(a => a.Time).ToList(),
            new[] { C("Time", "Zaman", 90, "HH:mm"), C("Severity", "Önem", 90, null, false, true), C("Title", "Olay", 260), C("Detail", "Ayrıntı", 380), C("Module", "Modül", 110) });

        private void DelayCosts() => ShowList("Rötar maliyeti", "Örnek katsayılarla anlık hesap", () => D.DailyFlights.Where(f => f.DelayMinutes > 0).Select(f => new { f.FlightNo, f.Route, f.DelayMinutes, Kod = f.DelayCode, B = DelayCost.Calculate(f) })
                .Select(x => new { x.FlightNo, x.Route, x.DelayMinutes, x.Kod, Aktarma = x.B.MissedConnections, Ekip = x.B.CrewOvertime, Yer = x.B.GroundHandling, Yakit = x.B.ExtraFuel, Toplam = x.B.Total }).ToList(),
            new[] { C("FlightNo", "Sefer", 90), C("Route", "Rota", 110), C("DelayMinutes", "Rötar (dk)", 90, null, true), C("Kod", "Kod", 60), C("Aktarma", "Kaçan aktarma", 120, "₺#,##0", true), C("Ekip", "Ekip", 100, "₺#,##0", true), C("Yer", "Yer hizmeti", 100, "₺#,##0", true), C("Yakit", "Yakıt", 100, "₺#,##0", true), C("Toplam", "Toplam", 120, "₺#,##0", true) });

        private void Period(string name, int days)
        {
            var f = D.DailyFlights; var otp = D.OtpLast14Days; int n = Math.Min(days, otp.Count);
            int months = days >= 90 ? 3 : 1; var fin = D.MonthlyFinance.TakeLast(months).ToList();
            ShowList("Dönem özeti · " + name, "Veritabanındaki kayıtlardan hesaplanır", () => new[]
            {
                new { Gosterge = "Zamanında kalkış", Deger = n == 0 ? "—" : "%" + otp.TakeLast(n).Average().ToString("0.0", Tr), Not = $"son {n} günün ortalaması" + (n < days ? $" (kayıtlı {otp.Count} gün)" : "") },
                new { Gosterge = "Planlı sefer", Deger = f.Count.ToString(), Not = "günlük plandaki kayıt" }, new { Gosterge = "Rötarlı sefer", Deger = f.Count(x => x.DelayMinutes > 0).ToString(), Not = "günlük plan" },
                new { Gosterge = "Doluluk", Deger = "%" + (100.0 * f.Sum(x => x.Pax) / Math.Max(1, f.Sum(x => x.Capacity))).ToString("0.0", Tr), Not = "yolcu / kapasite" },
                new { Gosterge = "Gelir", Deger = "₺" + fin.Sum(x => x.RevenueM).ToString("N1", Tr) + " M", Not = string.Join(", ", fin.Select(x => x.Month)) }, new { Gosterge = "Gider", Deger = "₺" + fin.Sum(x => x.ExpenseM).ToString("N1", Tr) + " M", Not = "aynı dönem" },
            }.ToList(), new[] { C("Gosterge", "Gösterge", 240), C("Deger", "Değer", 160, null, true), C("Not", "Açıklama", 400) });
        }

        private static readonly string[] ChartNames = { "Zamanında kalkış (14 gün)", "Gelir ve gider", "Satış kanalları", "Bütçe ve gerçekleşen", "Uçak sağlık skoru" };
        private void Chart(string name)
        {
            Control c = name switch
            {
                "Gelir ve gider" => Charts.GroupedBars(D.MonthlyFinance.Select(m => (m.Month, (double)m.RevenueM, (double)m.ExpenseM)), "Gelir (M₺)", "Gider (M₺)", Theme.Teal, Theme.Gold),
                "Satış kanalları" => Charts.HorizontalBars("Gelir", D.RevenueByChannel.Select(x => (x.Channel, (double)x.RevenueM)), "{V:0.0} M₺"),
                "Bütçe ve gerçekleşen" => Charts.GroupedBars(D.CostCenters.Select(m => (m.Name, (double)m.ActualM, (double)m.BudgetM)), "Gerçekleşen (M₺)", "Bütçe (M₺)", Theme.Teal, Theme.Gold),
                "Uçak sağlık skoru" => Charts.HorizontalBars("Skor", D.Fleet.Select(a => (a.Registration, (double)a.HealthScore))),
                _ => Charts.Line("OTP", D.OtpLast14Days.Select((v, i) => ((i - D.OtpLast14Days.Count + 1).ToString(), v)), 70, 100, 90, "Hedef %90"),
            };
            ShowHost(name, c, false);
        }

        private void Schedule() => Items("Rapor zamanlama", "Zamanlama ekle", "Zamanlanmış raporlar", "Seçili raporu \"Şimdi üret\" ile PDF olarak alabilirsiniz · otomatik e-posta gönderimi bağlı değil", new WorkAction("Şimdi üret", r => { RunReport(((ActionItem)r!).Title); return false; }, true));

        // ================================================================== asistan
        private void ChatCommand(string cmd) { if (cmd.StartsWith("open:")) BeginInvoke(new Action(() => Open(cmd[5..]))); else if (cmd == "approvals") ShowApprovals(); }
        private void Assistant(string? question)
        {
            if (question != null && _db != null) Save(new ActionItem { Kind = "Asistan sorusu", Title = question, Status = "Yanıtlandı" });
            var chat = new ChatPanel(new AssistantEngine(AssistantEngine.Mode.Operations, D, _user), null, "Operasyon Asistanı", "Uçuş, filo, ekip, NOTAM ve maliyet verilerine erişir", false);
            using var w = new HostWindow("Operasyon Asistanı", chat, false) { Height = 760 };
            chat.Command += c => { w.Close(); BeginInvoke(new Action(() => ChatCommand(c))); };
            if (question != null) w.Shown += (_, __) => chat.Ask(question);
            w.ShowDialog(this);
        }

        // ================================================================== uçuş
        private void FlightDetail(string? tab)
        {
            Flight? f = Row<Flight>();
            if (f == null && Row<LiveFlight>() is { } l)
            {
                f = D.Traffic.Board.FirstOrDefault(x => x.FlightNo == l.FlightNo);
                if (f == null) { Props("Canlı uçuş · " + l.FlightNo, ("Rota", l.Route), ("Uçak", l.Aircraft), ("Kalkış", l.Atd.ToString("HH:mm")), ("Tahmini varış", l.Eta.ToString("HH:mm")), ("Seviye", l.FlightLevel), ("Hız", l.GroundSpeedKt + " kt"), ("İlerleme", l.Progress.ToString("P0", Tr)), ("Faz", l.Phase)); return; }
            }
            if (f == null) { Need<Flight>(); return; }
            var title = $"{f.FlightNo} · {f.Route}";
            switch (tab)
            {
                case "ekip": Props(title + " · Ekip", ("Kaptan", f.Captain), ("Uçak tipi", f.AircraftType), ("Filoda uygun ekip", D.Crew.Count(c => !c.FtlWarning) + " kişi"), ("FTL uyarılı", D.Crew.Count(c => c.FtlWarning) + " kişi")); break;
                case "yük & yakıt": Props(title + " · Yük ve yakıt", ("Yolcu", f.PaxText), ("Doluluk", f.LoadFactor.ToString("P0", Tr)), ("Tahmini yolcu ağırlığı", (f.Pax * 84).ToString("N0", Tr) + " kg (84 kg/yolcu)"), ("Yakıt", "Yakıt planı kaydı yok")); break;
                case "kayıt": AuditWindow(f.FlightNo); break;
                default:
                    var d = DelayCost.Calculate(f);
                    Props(title, ("Durum", f.Status), ("Uçak", f.Aircraft), ("STD", f.Std.ToString("dd.MM.yyyy HH:mm")), ("ETD", f.Etd?.ToString("HH:mm") ?? "—"), ("Kapı", f.Gate), ("Kaptan", f.Captain), ("Yolcu", f.PaxText), ("Rötar", f.DelayMinutes + " dk"), ("Gecikme kodu", $"{f.DelayCode} {f.DelayReason}"), ("Kaçan aktarma", f.MissedConnections.ToString()), ("Rötar maliyeti", "₺" + d.Total.ToString("N0", Tr)));
                    break;
            }
        }

        private void Props(string title, params (string K, string V)[] rows) => ShowList(title, "Kayıt ayrıntısı", () => rows.Select(r => new { Alan = r.K, Deger = r.V }).ToList(), new[] { C("Alan", "Alan", 240), C("Deger", "Değer", 520) });

        private void FlightTimeline() => ShowList("Zaman çizelgesi", "Uçak rotasyonuna göre sıralı seferler", () => D.DailyFlights.OrderBy(f => f.Registration).ThenBy(f => f.Std).Select(f => new { f.Registration, f.FlightNo, f.Route, f.Std, Etd = f.Etd ?? f.Std, f.Gate, f.Status }).ToList(),
            new[] { C("Registration", "Uçak", 110), C("FlightNo", "Sefer", 90), C("Route", "Rota", 120), C("Std", "Planlanan", 110, "HH:mm"), C("Etd", "Tahmini", 110, "HH:mm"), C("Gate", "Kapı", 70), C("Status", "Durum", 140, null, false, true) });

        private void Movements() => ShowList("Hareket tablosu", "Meydan bazında kalkış ve varışlar", () => D.DailyFlights.SelectMany(f => new[] { new { Meydan = f.From, Yon = "Kalkış", f.FlightNo, Karsi = f.To, Saat = f.Etd ?? f.Std, f.Status }, new { Meydan = f.To, Yon = "Varış", f.FlightNo, Karsi = f.From, Saat = f.Etd ?? f.Std, f.Status } }).OrderBy(x => x.Meydan).ThenBy(x => x.Saat).ToList(),
            new[] { C("Meydan", "Meydan", 90), C("Yon", "Yön", 90), C("FlightNo", "Sefer", 90), C("Karsi", "Karşı meydan", 110), C("Saat", "Kalkış saati", 110, "HH:mm"), C("Status", "Durum", 140, null, false, true) });

        private void Connections() => ShowList("Aktarmalı yolcular", "Rötardan etkilenen bağlantılar", () => D.DailyFlights.Where(f => f.MissedConnections > 0).Select(f => new { f.FlightNo, f.Route, f.DelayMinutes, f.MissedConnections, Maliyet = f.MissedConnections * DelayCost.RebookCostPerPassenger }).ToList(),
            new[] { C("FlightNo", "Sefer", 100), C("Route", "Rota", 130), C("DelayMinutes", "Rötar (dk)", 100, null, true), C("MissedConnections", "Kaçan aktarma", 130, null, true), C("Maliyet", "Yeniden rezervasyon", 150, "₺#,##0", true) });

        private string ViewFile => Path.Combine(AppContext.BaseDirectory, $"gorunum_{_screen}.xml");
        private void SaveView() => WithGrid(g => { g.View.SaveLayoutToXml(ViewFile); Notify("Görünüm kaydedildi", "Sütun, sıralama ve filtre düzeni bu ekran her açıldığında uygulanır."); });
        private void RestoreView(DataGridOverlay g) { try { if (!Dlg.Test && File.Exists(ViewFile)) g.View.RestoreLayoutFromXml(ViewFile); } catch { } }

        // ================================================================== harita (Canlı)
        private DevExpress.XtraMap.MapControl? _map;
        private readonly HashSet<string> _layers = new() { "rotalar", "hava durumu", "havalimanları" };
        private static readonly RectangleF MapRect = new(275, 449, 796, 370);

        private void BuildMap()
        {
            if (_map != null) { _scroll.Controls.Remove(_map); _liveMap?.Dispose(); _map = null; if (!Dlg.Test || _cap?.Meta.screen != "Canli") D.Traffic.ToNow(); }
            if (_page != null || _cap?.Meta.screen != "Canli") return;
            _liveMap = new LiveMap(D, _liveMap?.Selected ?? Row<LiveFlight>()?.FlightNo, Zoom, _layers.Contains("rotalar"), _layers.Contains("havalimanları"), _layers.Contains("hava durumu") ? D.WinterStatus.Where(w => w.Status != "Açık").Select(w => w.Iata) : null, _layers.Contains("yerdeki uçaklar") ? D.Fleet : null, _layers.Any(l => l.StartsWith("hava sahası")));
            _map = _liveMap.Map; _liveMap.Picked += FocusLive; _liveMap.Ticked += LiveTick;
            _map.Dock = DockStyle.None;
            int bs = S(30), by = 0;
            foreach (var (t, run) in new (string, Action)[] { ("+", () => ZoomMap(1)), ("−", () => ZoomMap(-1)), ("◎", CenterMap), ("⛶", () => _liveMap?.ShowAll()) })
            {
                var b = new SimpleButton { Text = t, Size = new Size(bs, bs), Anchor = AnchorStyles.Top | AnchorStyles.Right, Location = new Point(_map.Width - bs - 10, 10 + by * (bs + 3)) };
                b.Appearance.Font = new Font("Segoe UI", 12f); b.Appearance.Options.UseFont = true; var r = run; b.Click += (_, __) => r(); _map.Controls.Add(b); by++;
            }
            _scroll.Controls.Add(_map); _map.BringToFront();
            LayoutRegions();
        }
        internal void LiveSpeed(double v) => _liveMap?.SetSpeed(v);
        internal void LiveAll() => _liveMap?.ShowAll();
        private LiveMap? _liveMap; private int _liveCount = -1; private DateTime _liveHead;
        /// <summary>Haritada tıklanan uçağı tabloda seçer.</summary>
        private void FocusLive(string no) => WithGrid(g => { var h = g.View.LocateByValue("FlightNo", no); if (h >= 0) g.View.FocusedRowHandle = h; });
        /// <summary>Her simülasyon adımında tabloyu ve uçuş kartını günceller; göstergeleri uçak sayısı değişince yeniler.</summary>
        private void LiveTick()
        {
            if (IsDisposed || _page != null || _cap?.Meta.screen != "Canli") return; var g = _grids.Select(x => x.Grid).FirstOrDefault(x => x.Spec.Entity == typeof(LiveFlight)); if (g == null) return; var live = D.LiveFlights; var cur = _liveMap?.Selected;
            if (g.View.DataRowCount != live.Count && string.IsNullOrEmpty(g.View.ActiveFilterString) || _liveCount != live.Count) { g.Reload(); if (cur != null) FocusLive(cur); } else g.View.RefreshData();
            foreach (var c in _cards.Take(1)) c.Rebuild(); if (_liveCount != live.Count && (DateTime.Now - _liveHead).TotalSeconds > 20) { _liveHead = DateTime.Now; QueueBody(); } _liveCount = live.Count;
        }
        private void ToggleLayer(string l) { if (!_layers.Remove(l)) _layers.Add(l); BuildMap(); Notify("Harita katmanı", l + (_layers.Contains(l) ? " açık" : " kapalı")); }
        private void ZoomMap(int d) { if (_map != null) _map.ZoomLevel = Math.Clamp(_map.ZoomLevel + d, 3, 12); }
        private void CenterMap() => _liveMap?.Center();

        // ================================================================== filo, ekip, ik
        private void AircraftHealthWindow() => ShowList("Teknik kayıt ve sağlık", "Skoru düşüren etkenler", () => D.Fleet.OrderBy(a => a.HealthScore).Select(a => new { a.Registration, a.Type, a.Status, a.HealthScore, Bant = AircraftHealth.Band(a.HealthScore), Etken = string.Join(" · ", AircraftHealth.Factors(a).Select(x => $"{x.Factor} {x.Points}")) }).ToList(),
            new[] { C("Registration", "Tescil", 90), C("Type", "Tip", 100), C("Status", "Durum", 140, null, false, true), C("HealthScore", "Skor", 70, null, true), C("Bant", "Değerlendirme", 120), C("Etken", "Etkenler", 480) });

        private DateTime RosterStart => new DateTime(2026, 12, 21).AddDays(7 * _rosterWeek);
        private void Roster(string view)
        {
            int days = view == "gün" ? 1 : view == "ay" ? 31 : 7;
            var a = RosterStart; var b = a.AddDays(days);
            ShowList($"Roster · {a:dd MMMM} – {b.AddDays(-1):dd MMMM yyyy}", "Ekip görevleri", () => D.CrewDuties.Where(d => d.Start < b && d.End >= a).OrderBy(d => d.Start).Select(d => new { Ekip = D.Crew.FirstOrDefault(c => c.Id == d.CrewId)?.Name ?? d.CrewId.ToString(), Tur = KindName(d.Kind), d.Subject, d.Start, d.End }).ToList(),
                new[] { C("Ekip", "Ekip üyesi", 200), C("Tur", "Tür", 120), C("Subject", "Görev", 300), C("Start", "Başlangıç", 140, "dd.MM HH:mm"), C("End", "Bitiş", 140, "dd.MM HH:mm") },
                new WorkAction("Takvim görünümü", _ => { ShowHost("Roster takvimi", new CrewRosterModule(D)); return false; }, false, false));
        }
        private static string KindName(string k) => k switch { "Flight" => "Uçuş", "Standby" => "Yedek", "Training" => "Eğitim", "Leave" => "İzin", "Off" => "Boş gün", "Layover" => "Konaklama", "Risk" => "Riskli", "Open" => "Açık görev", _ => k };

        private void AutoRoster()
        {
            if (NoDb()) return;
            var open = _db!.Set<CrewDuty>().Where(d => d.Kind == "Open").ToList();
            var plan = new List<(CrewDuty D, CrewMember C)>();
            foreach (var d in open)
            {
                var c = D.Crew.Where(x => !Ftl.NearLimit(x) && !_db.Set<CrewDuty>().Any(y => y.CrewId == x.Id && y.Start < d.End && y.End > d.Start) && plan.All(p => p.C.Id != x.Id)).OrderBy(x => x.Flight28Days).FirstOrDefault();
                if (c != null) plan.Add((d, c));
            }
            if (plan.Count == 0) { Dlg.Info(this, "Otomatik roster", open.Count == 0 ? "Atanmamış görev yok." : $"{open.Count} açık görev için uygun ve limiti uygun ekip bulunamadı."); return; }
            if (!Dlg.Ask(this, "Otomatik roster", string.Join("\n", plan.Select(p => $"{p.D.Subject} → {p.C.Name}")) + "\n\nBu atamalar kaydedilsin mi?")) return;
            foreach (var (d, c) in plan) { d.CrewId = c.Id; d.Kind = "Flight"; _db.Update(d, $"{d.Subject} → {c.Name}"); }
            Notify("Otomatik roster", plan.Count + " görev atandı.");
        }

        private void CallStandby() => ShowList("Yedek ekip", "Yedek görevdeki ekip üyeleri", () => D.CrewDuties.Where(d => d.Kind == "Standby").Select(d => new { Ad = D.Crew.FirstOrDefault(c => c.Id == d.CrewId)?.Name ?? d.CrewId.ToString(), d.Subject, d.Start, d.End, Gorev = d }).ToList(),
            new[] { C("Ad", "Ekip üyesi", 220), C("Subject", "Görev", 260), C("Start", "Başlangıç", 140, "dd.MM HH:mm"), C("End", "Bitiş", 140, "dd.MM HH:mm") },
            new WorkAction("Göreve çağır", r => { var ad = (string)r!.GetType().GetProperty("Ad")!.GetValue(r)!; AddItem("Yedek çağrısı", "Göreve çağır", ad, "Çağrı nedeni", "Çağrıldı"); return false; }, true));

        private void Leaves() => ShowList("İzin talepleri", "Onaylanan talepler personel durumuna işlenir", () => D.LeaveRequests.ToList(), new[] { C("Name", "Ad soyad", 200), C("Type", "Tür", 140), C("Period", "Dönem", 200), C("RosterWarning", "Roster uyarısı", 360) },
            new WorkAction("Onayla", r => Leave((LeaveRequest)r!, true), true), new WorkAction("Reddet", r => Leave((LeaveRequest)r!, false)));

        private bool Leave(LeaveRequest l, bool ok)
        {
            if (NoDb() || !Dlg.Ask(this, ok ? "İzni onayla" : "İzni reddet", $"{l.Name} · {l.Type} · {l.Period}\n\nTalep {(ok ? "onaylansın" : "reddedilsin")} mı?")) return false;
            _db!.Delete(l, $"{l.Name} izin {(ok ? "onaylandı" : "reddedildi")}");
            Save(new ActionItem { Kind = "İzin kararı", Title = l.Name, Detail = $"{l.Type} · {l.Period}", Status = ok ? "Onaylandı" : "Reddedildi" });
            return true;
        }
        /// <summary>Sağdaki kartta kaçıncı talebin düğmesine basıldıysa o talep; kart örnek sırayı gösterdiği için ad onay kutusunda yazar.</summary>
        private void LeaveDecision(ClickMeta c, bool ok)
        {
            var ys = _cap!.Meta.clicks.Where(x => Low(x.label) == "onayla").Select(x => x.y).OrderBy(y => y).ToList();
            int i = ys.FindIndex(y => Math.Abs(y - c.y) < 8);
            var list = D.LeaveRequests;
            if (i < 0 || i >= list.Count) { Leaves(); return; }
            Leave(list[i], ok);
        }

        private void OrgChart() => ShowList("Organizasyon", "Birimlere göre personel", () => D.Employees.GroupBy(e => e.Department).Select(g => new { Birim = g.Key, Kisi = g.Count(), Unvan = string.Join(", ", g.Select(e => e.Title).Distinct()), Us = string.Join(", ", g.Select(e => e.Base).Distinct()) }).ToList(),
            new[] { C("Birim", "Birim", 220), C("Kisi", "Kişi", 80, null, true), C("Unvan", "Unvanlar", 440), C("Us", "Üsler", 160) });

        /// <summary>İlk satırı alan adları olan ; veya , ayraçlı CSV dosyasını tabloya ekler (anahtar alanı var olanlar atlanır).</summary>
        private void ImportCsv<T>(string keyField) where T : class, new()
        {
            if (NoDb()) return;
            var props = Db.Columns(typeof(T)).Where(p => p.PropertyType == typeof(string) || p.PropertyType == typeof(int) || p.PropertyType == typeof(double) || p.PropertyType == typeof(bool)).ToList();
            Dlg.Info(this, "İçe aktar", "CSV dosyasının ilk satırı alan adlarını içermeli:\n" + string.Join("; ", props.Select(p => p.Name)));
            var path = Dlg.OpenFile(this, "CSV dosyası (*.csv)|*.csv"); if (path == null) return;
            var lines = File.ReadAllLines(path, Encoding.UTF8).Where(l => l.Trim().Length > 0).ToList(); if (lines.Count < 2) { Dlg.Info(this, "İçe aktar", "Dosyada veri satırı yok."); return; }
            char sep = lines[0].Contains(';') ? ';' : ',';
            var heads = lines[0].Split(sep).Select(h => h.Trim()).ToArray();
            var key = typeof(T).GetProperty(keyField)!;
            var have = _db!.Set<T>().Select(x => key.GetValue(x)?.ToString()).ToHashSet();
            int ok = 0, skip = 0;
            foreach (var line in lines.Skip(1))
            {
                var cells = line.Split(sep); var o = new T();
                try
                {
                    for (int i = 0; i < heads.Length && i < cells.Length; i++)
                        if (props.FirstOrDefault(p => p.Name.Equals(heads[i], StringComparison.OrdinalIgnoreCase)) is { } p) p.SetValue(o, Convert.ChangeType(cells[i].Trim(), p.PropertyType, Tr));
                    var kv = key.GetValue(o)?.ToString();
                    if (string.IsNullOrWhiteSpace(kv) || !have.Add(kv)) { skip++; continue; }
                    _db.Insert(o); ok++;
                }
                catch (FormatException) { skip++; }
            }
            Dlg.Info(this, "İçe aktar", $"{ok} kayıt eklendi, {skip} satır atlandı.");
        }

        // ================================================================== kış ve kriz
        private void Alternates() => ShowList("Meydan durumu ve yedekler", "Kış operasyonu", () => D.WinterStatus.Select(w => new { w.Iata, w.Name, w.Status, w.RwyccText, Sicaklik = w.TemperatureC + " °C", w.Visibility, w.Note, Yedek = CrisisSimulator.AlternateFor(w.Iata) }).ToList(),
            new[] { C("Iata", "IATA", 70), C("Name", "Meydan", 180), C("Status", "Durum", 110, null, false, true), C("RwyccText", "RWYCC", 80), C("Sicaklik", "Sıcaklık", 90), C("Visibility", "Görüş", 90), C("Note", "Not", 260), C("Yedek", "Yedek meydan", 130) });

        private void Deicing()
        {
            if (NoDb()) return;
            using var w = WorkWindow.Entity("Buzlanma sırası", "Buz giderme işleri", _db!, ScreenData.For("Kis").First());
            w.ShowDialog(this);
        }

        private void FluidStock() => ShowList("Buz giderme sıvısı", "Meydan bazında stok yüzdesi", () => D.WinterStatus.ToList(), new[] { C("Iata", "IATA", 80), C("Name", "Meydan", 240), C("FluidType", "Sıvı", 140), C("FluidStockPercent", "Stok %", 100, null, true) },
            new WorkAction("Stok gir", r =>
            {
                var w = (WinterAirportStatus)r!; if (NoDb()) return false;
                var t = Dlg.Text("Stok girişi", $"{w.Name} yeni stok yüzdesi (0–100):", w.FluidStockPercent.ToString());
                if (!int.TryParse(t, out var v) || v < 0 || v > 100) return false;
                w.FluidStockPercent = v; _db!.Update(w, $"{w.Iata} sıvı stoku %{v}"); return true;
            }, true));

        private string CrisisAirport() { var t = _body.InputText("in3") ?? "TZX"; return t.Length >= 3 ? t[..3].ToUpperInvariant() : "TZX"; }
        private CrisisImpact RunCrisis()
        {
            var start = TimeSpan.TryParse(_body.InputText("in4"), out var ts) ? ts : TimeSpan.FromHours(20);
            return CrisisSimulator.Simulate(new CrisisScenario { Airport = CrisisAirport(), StartLocal = D.OperationClock.Date + start, DurationHours = _crisisHours }, D.DailyFlights, D.Crew);
        }
        private string CrisisSummary() { var i = RunCrisis(); var p = i.Plans.First(x => x.Recommended); return $"{i.AffectedFlights.Count} sefer, {i.PassengersAffected} yolcu · önerilen plan {p.Code} (₺{p.CostTry:N0})"; }
        private static string PlanAt(ClickMeta c) => c.x < 640 ? "A" : c.x < 1020 ? "B" : "C";

        private void Crisis()
        {
            var i = RunCrisis();
            ShowList($"Kriz etkisi · {CrisisAirport()} · {_crisisHours} sa", $"{i.AffectedFlights.Count} sefer · {i.AffectedAircraft.Count} uçak · {i.PassengersAffected:N0} yolcu · {i.MissedConnections} kaçan aktarma · {i.CrewFtlBreaches} FTL ihlali", () => i.Plans.ToList(),
                new[] { C("Code", "Plan", 60), C("Title", "Çözüm", 260), C("CostTry", "Maliyet", 120, "₺#,##0", true), C("AverageDelayMinutes", "Ort. rötar (dk)", 120, null, true), C("PassengersAffected", "Yolcu", 90, null, true), C("CrewBreaches", "FTL ihlali", 90, null, true), C("SatisfactionScore", "Memnuniyet", 100, null, true), C("Recommended", "Önerilen", 80) },
                new WorkAction("Onaya gönder", r => { SendPlan(((RecoveryPlan)r!).Code); return false; }, true),
                new WorkAction("Etkilenen seferler", _ => { ShowList("Etkilenen seferler", CrisisAirport() + " kapanması", () => i.AffectedFlights.ToList(), ScreenData.For("Main").First().Cols); return false; }, false, false));
        }

        private void SendPlan(string code)
        {
            if (NoDb()) return;
            var p = RunCrisis().Plans.First(x => x.Code == code);
            if (!Dlg.Ask(this, "Onaya gönder", $"Plan {p.Code} · {p.Title}\nMaliyet: ₺{p.CostTry:N0}\n\nOnaya gönderilsin mi?")) return;
            _db!.Insert(new Approval { Title = $"Kriz planı {p.Code} · {CrisisAirport()}", Module = "Operasyon", Meta = p.Title, Amount = $"₺{p.CostTry:N0}", Urgent = true });
            Notify("Onaya gönderildi", "Ana Panel › Onay bekleyenler listesinde görünür.");
        }

        // ================================================================== notam, rapor
        private void Notams(string? icao, string? cat)
        {
            if (NoDb()) return;
            var baseSpec = ScreenData.For("Notam").First();
            var spec = new ScreenSpec { Entity = typeof(Notam), NewLabel = "NOTAM ekle", Fields = baseSpec.Fields, Create = baseSpec.Create,
                Filter = o => { var n = (Notam)o; return (icao == null || n.AirportIcao.Contains(icao)) && (cat == null || (cat == "Kritik" ? n.Critical : n.Category.Contains(cat, StringComparison.CurrentCultureIgnoreCase))); },
                Cols = new[] { C("Id", "No", 100), C("AirportIcao", "Meydan", 80), C("Category", "Tür", 100), C("Critical", "Kritik", 60), C("Validity", "Geçerlilik", 200), C("PlainText", "Açıklama", 420), C("AffectedFlights", "Etkilenen seferler", 160) } };
            using var w = WorkWindow.Entity("NOTAM" + (icao != null ? " · " + icao : "") + (cat != null ? " · " + cat : ""), "Veritabanındaki kayıtlar", _db!, spec,
                new WorkAction("ICAO metni", r => { Dlg.Info(this, ((Notam)r!).Id, ((Notam)r).RawText); return false; }));
            w.ShowDialog(this);
        }

        private void Briefing()
        {
            var path = ReportRunner.Print("NOTAM brifing paketi", D.Notams.OrderByDescending(n => n.Critical).ToList(), ("AirportIcao", "Meydan"), ("Id", "No"), ("Category", "Tür"), ("Validity", "Geçerlilik"), ("PlainText", "Açıklama"), ("AffectedFlights", "Etkilenen seferler"));
            Notify("Brifing paketi hazır", path); Dlg.Launch(path);
        }

        private void Reports(string? cat)
        {
            if (NoDb()) return;
            var b = ScreenData.For("Raporlar").First();
            var spec = new ScreenSpec { Entity = typeof(ReportDef), NewLabel = "Yeni rapor", Fields = b.Fields, Create = b.Create, Filter = o => { var r = (ReportDef)o; return cat == null || (cat == "Favori" ? r.Favorite : r.Category.Contains(cat, StringComparison.CurrentCultureIgnoreCase)); },
                Cols = new[] { C("Title", "Rapor", 280), C("Category", "Kategori", 130), C("Description", "Açıklama", 340), C("Schedule", "Zamanlama", 130), C("LastRun", "Son çalışma", 130), C("Favorite", "Favori", 60) } };
            using var w = WorkWindow.Entity("Raporlar" + (cat != null ? " · " + cat : ""), "PDF üretmek için seçip \"Çalıştır\"a basın", _db!, spec,
                new WorkAction("Çalıştır (PDF)", r => { var d = (ReportDef)r!; RunReport(d.Title); d.LastRun = DateTime.Now.ToString("dd.MM.yyyy HH:mm"); _db!.Update(d); return true; }, true),
                new WorkAction("Favori", r => { var d = (ReportDef)r!; d.Favorite = !d.Favorite; _db!.Update(d); return true; }));
            w.ShowDialog(this);
        }
        private void PickReport() => Reports(null);

        /// <summary>Rapor tasarımcısı: tablo seçilir, sütunlar/gruplar sürüklenir, sonuç PDF veya Excel olur.</summary>
        private void Designer()
        {
            if (NoDb()) return;
            Dlg.Menu(this, DbErpDataService.EntityTypes.Where(t => t != typeof(Credential) && t != typeof(TwoFactorLink) && t != typeof(ActionItem)).Select(t => (DbErpDataService.Label(t), (Action)(() =>
            {
                WorkWindow w = null!;
                w = new WorkWindow("Rapor tasarımcısı · " + DbErpDataService.Label(t), "Sütunları sürükleyip gruplayın, süzün; sonra yazdırın veya Excel'e aktarın", () => _db!.Set(t),
                    Db.Columns(t).Where(p => p.PropertyType == typeof(string) || p.PropertyType.IsValueType).Select(p => C(p.Name, p.Name)).ToArray(), new WorkAction("Yazdır / PDF", _ => { w.Preview(); return false; }, true, false));
                w.View.OptionsView.ShowGroupPanel = true;
                w.ShowDialog(this);
            }))));
        }

        // ================================================================== tanımlar, ticari, yer, yetki
        private void SeedDefinitions(string kind)
        {
            if (_db == null || _db.Set<ActionItem>().Any(i => i.Kind == kind)) return;
            var rows = kind switch
            {
                "Kabin sınıfı" => new[] { ("Y · Ekonomi", ""), ("W · Premium ekonomi", ""), ("C · Business", "") },
                "Para birimi" => new[] { ("TRY", "Türk lirası"), ("EUR", "Euro"), ("USD", "ABD doları"), ("GBP", "İngiliz sterlini") },
                "Gecikme kodu" => new[] { ("93", "Uçak rotasyonu, önceki seferden geç geliş"), ("81", "Hava trafik akış yönetimi"), ("71", "Kalkış meydanında hava koşulları"), ("41", "Uçak arızası"), ("15", "Biniş gecikmesi") },
                "Tatil" => new[] { ("1 Ocak", "Yılbaşı"), ("23 Nisan", "Ulusal Egemenlik ve Çocuk Bayramı"), ("1 Mayıs", "Emek ve Dayanışma Günü"), ("19 Mayıs", "Atatürk'ü Anma, Gençlik ve Spor Bayramı"), ("15 Temmuz", "Demokrasi ve Milli Birlik Günü"), ("30 Ağustos", "Zafer Bayramı"), ("29 Ekim", "Cumhuriyet Bayramı") },
                _ => Array.Empty<(string, string)>(),
            };
            foreach (var (t, d) in rows) Save(new ActionItem { Kind = kind, Title = t, Detail = d, Status = "Aktif" });
        }

        private void FillAirport()
        {
            if (_cap?.Meta.screen != "Tanimlar" || Row<Airport>() is not { } a) return;
            foreach (var (n, v) in new[] { ("in10", a.Icao), ("in11", a.Iata), ("in12", a.Name), ("in13", a.Alternate ?? ""), ("in14", a.MinConnectionMinutes + " dk") }) if (_body.Inputs.TryGetValue(n, out var e)) e.Text = v;
        }

        private void SaveAirport()
        {
            var a = Need<Airport>(); if (a == null || NoDb()) return;
            string V(string n) => (_body.InputText(n) ?? "").Trim();
            if (V("in10").Length != 4 || V("in11").Length != 3 || V("in12") == "") { Dlg.Info(this, "Kaydet", "ICAO 4, IATA 3 harf olmalı; ad boş bırakılamaz."); return; }
            if (!Dlg.Ask(this, "Kaydet", $"{a.Name} kaydı güncellensin mi?")) return;
            a.Icao = V("in10").ToUpperInvariant(); a.Iata = V("in11").ToUpperInvariant(); a.Name = V("in12"); a.Alternate = V("in13");
            if (int.TryParse(new string(V("in14").TakeWhile(char.IsDigit).ToArray()), out var m)) a.MinConnectionMinutes = m;
            _db!.Update(a); Notify("Kaydedildi", a.Name);
        }

        private void SetBooking(string status, string title, string q)
        {
            var b = Need<Booking>(); if (b == null || NoDb()) return;
            if (b.Status == status) { Dlg.Info(this, title, $"{b.Pnr} zaten \"{status}\" durumunda."); return; }
            if (!Dlg.Ask(this, title, $"{b.Pnr} · {b.LeadPassenger} · {b.AmountText}\n\nRezervasyon {q}")) return;
            b.Status = status; _db!.Update(b, $"{b.Pnr} · {status}"); Notify(title, $"{b.Pnr} durumu: {status}");
        }

        private void BookingDetail(string tab)
        {
            var b = Need<Booking>(); if (b == null) return;
            if (tab == "geçmiş") { AuditWindow(b.Pnr); return; }
            if (tab == "ödeme") Props(b.Pnr + " · Ödeme", ("Tutar", b.AmountText), ("Durum", b.Status), ("Kanal", b.Channel));
            else if (tab == "yolcular") Props(b.Pnr + " · Yolcular", ("Ana yolcu", b.LeadPassenger), ("Yolcu sayısı", b.Pax.ToString()), ("Sınıf", b.Cabin));
            else Props(b.Pnr, ("Yolcu", b.LeadPassenger), ("Güzergâh", b.Itinerary), ("İlk uçuş", b.FirstFlight), ("Sınıf", b.Cabin), ("Kanal", b.Channel), ("Tutar", b.AmountText), ("Durum", b.Status));
        }

        private void Stands() => ShowList("Apron", "Kapı ve park durumu", () => D.ActiveTurnarounds.Select(t => new { t.Gate, t.FlightNo, t.Aircraft, t.TargetOffBlock, t.ProgressPercent, t.Status }).OrderBy(t => t.Gate).ToList(),
            new[] { C("Gate", "Kapı / park", 110), C("FlightNo", "Sefer", 100), C("Aircraft", "Uçak", 200), C("TargetOffBlock", "Hedef kalkış", 120, "HH:mm"), C("ProgressPercent", "İlerleme %", 100, null, true), C("Status", "Durum", 140, null, false, true) });

        private void AuditWindow(string? contains) => ShowList("Denetim kaydı" + (contains != null ? " · " + contains : ""), "Kim, neyi, ne zaman değiştirdi", () => D.AuditLog.Where(a => contains == null || a.Record.Contains(contains, StringComparison.CurrentCultureIgnoreCase) || a.User.Contains(contains, StringComparison.CurrentCultureIgnoreCase)).ToList(),
            new[] { C("Time", "Zaman", 150, "dd.MM.yyyy HH:mm:ss"), C("User", "Kullanıcı", 140), C("Action", "İşlem", 160), C("Record", "Kayıt", 360), C("Client", "İstemci", 120), C("Result", "Sonuç", 100, null, false, true) });

        private void Permissions(string role)
        {
            if (NoDb()) return;
            var spec = new ScreenSpec { Entity = typeof(PermissionRow), NewLabel = "Yetki ekle", Filter = o => ((PermissionRow)o).Role == role, Create = () => new PermissionRow { Role = role },
                Cols = new[] { C("Module", "Modül", 240), C("View", "Görüntüle", 110), C("Create", "Oluştur", 110), C("Edit", "Düzenle", 110), C("Approve", "Onayla", 110), C("Export", "Dışa aktar", 110) },
                Fields = new() { ["Module"] = "Modül", ["View"] = "Görüntüle", ["Create"] = "Oluştur", ["Edit"] = "Düzenle", ["Approve"] = "Onayla", ["Export"] = "Dışa aktar" } };
            using var w = WorkWindow.Entity("Yetkiler · " + role, "Satıra çift tıklayıp yetkiyi değiştirin", _db!, spec); w.ShowDialog(this);
        }

        private void Users()
        {
            if (NoDb()) return;
            var spec = new ScreenSpec { Entity = typeof(AppUser), NewLabel = "Kullanıcı davet et", Create = () => new AppUser { Role = UserRole.OccOperator, RequiresTwoFactor = true },
                Cols = new[] { C("Id", "Sicil / e-posta", 200), C("FullName", "Ad soyad", 200), C("Role", "Rol", 140), C("RoleTitle", "Unvan", 200), C("RequiresTwoFactor", "İki adımlı", 90) },
                Fields = new() { ["Id"] = "Sicil / e-posta", ["FullName"] = "Ad soyad", ["Initials"] = "Baş harfler", ["Role"] = "Rol", ["RoleTitle"] = "Unvan", ["RequiresTwoFactor"] = "İki adımlı doğrulama" } };
            using var w = WorkWindow.Entity("Kullanıcılar", "Yeni kullanıcı şifre belirlenene kadar giriş yapamaz", _db!, spec, new WorkAction("Şifre belirle", r =>
            {
                using var f = new PasswordForm(false); if (f.ShowDialog(this) != DialogResult.OK) return false;
                _db!.SetPassword(((AppUser)r!).Id, f.New); Dlg.Info(this, "Şifre", "Şifre belirlendi."); return false;
            }));
            w.ShowDialog(this);
        }
    }

    /// <summary>Şifre belirleme penceresi (en az 8 karakter, iki kez yazılır).</summary>
    public sealed class PasswordForm : XtraForm
    {
        private readonly TextEdit _cur = new(), _a = new(), _b = new();
        public string Current => _cur.Text;
        public string New => _a.Text;
        public PasswordForm(bool askCurrent = true)
        {
            Text = "Şifre belirle"; StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false;
            int y = 20;
            foreach (var (t, e) in new[] { ("Mevcut şifre", _cur), ("Yeni şifre (en az 8 karakter)", _a), ("Yeni şifre tekrar", _b) })
            {
                if (e == _cur && !askCurrent) continue;
                Controls.Add(new LabelControl { Text = t, Location = new Point(24, y) });
                e.Location = new Point(24, y + 20); e.Width = 340; e.Properties.UseSystemPasswordChar = true; Controls.Add(e); y += 62;
            }
            var ok = new SimpleButton { Text = "Kaydet", Location = new Point(264, y), Size = new Size(100, 34) };
            ok.Click += (_, __) =>
            {
                if (_a.Text.Length < 8 || _a.Text != _b.Text) { Dlg.Info(this, "Şifre", "Yeni şifre en az 8 karakter olmalı ve iki alan aynı olmalı."); return; }
                DialogResult = DialogResult.OK; Close();
            };
            Controls.Add(ok); AcceptButton = ok; ClientSize = new Size(388, y + 54); ModalBox.Style(this, "Şifre belirle");
        }
    }
}
