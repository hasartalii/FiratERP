using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using FiratERP.Core.Models;
using FiratERP.Desktop.Data;

namespace FiratERP.Desktop.Design
{
    /// <summary>Alt menü sayfası: hangi ana ekranın menüsünde durur, hangi veriyi gösterir, hangi göstergeleri hesaplar.</summary>
    public sealed class SubPage
    {
        public string Label { get; init; } = "";
        public string Parent { get; init; } = "";
        public string Group { get; init; } = "";
        public string Subtitle { get; init; } = "";
        public ScreenSpec Spec { get; init; } = new();
        public Func<DbErpDataService, (string Title, string Value, string Note)[]> Kpis { get; init; } = _ => Array.Empty<(string Title, string Value, string Note)>();
    }

    public static class SubPages
    {
        private static GridCol C(string f, string c, int w = 0, string? fmt = null, bool right = false, bool status = false) => new(f, c, w, fmt, right, status);

        private static ScreenSpec Spec<T>(string screen, string newLabel, GridCol[] cols, Func<object, bool>? filter = null, bool readOnly = false, Func<object>? create = null)
        {
            var fields = new Dictionary<string, string>();
            foreach (var c in cols)
            {
                var p = typeof(T).GetProperty(c.Field);
                if (p != null && p.CanWrite) fields[c.Field] = c.Caption;
            }
            return new ScreenSpec { Screen = screen, Entity = typeof(T), TableIndex = 0, Cols = cols, Fields = fields, NewLabel = newLabel, Filter = filter, ReadOnly = readOnly, Create = create };
        }

        private static string N(double v, string f = "N0") => v.ToString(f, new System.Globalization.CultureInfo("tr-TR"));

        public static readonly SubPage[] All =
        {
            // ---------------- Uçuş operasyonları
            new() { Label = "OCC Paneli", Parent = "Main", Group = "Uçuş Operasyonları", Subtitle = "Operasyon kontrol merkezi · açık uyarılar ve olay akışı",
                Spec = Spec<Alert>("OCC", "Yeni uyarı", new[] { C("Time","Zaman",70,"HH:mm"), C("Severity","Önem",100,null,false,true), C("Title","Başlık",260), C("Detail","Ayrıntı",420), C("Module","Modül",110) },
                    create: () => new Alert { Time = DateTime.Now, Severity = "Bilgi", Module = "Operasyon" }),
                Kpis = db => new[] {
                    ("Açık uyarı", N(db.Set<Alert>().Count), "tüm modüller"),
                    ("Kritik", N(db.Set<Alert>().Count(a => a.Severity == "Kritik")), "anında aksiyon"),
                    ("Havadaki uçak", N(db.Set<LiveFlight>().Count), "canlı takip"),
                    ("Rötarlı sefer", N(db.Set<Flight>().Count(f => f.DelayMinutes > 0)), "bugün") } },
            new() { Label = "Gecikme Yönetimi", Parent = "Main", Group = "Uçuş Operasyonları", Subtitle = "Rötarlı seferler, IATA gecikme kodları ve kaçan aktarmalar",
                Spec = Spec<Flight>("Gecikme", "Yeni sefer", new[] { C("FlightNo","Sefer",80), C("Route","Rota",100), C("Std","STD",70,"HH:mm"), C("Etd","ETD",70,"HH:mm"), C("DelayMinutes","Rötar (dk)",90,null,true),
                    C("DelayCode","Kod",60), C("DelayReason","Neden",280), C("MissedConnections","Kaçan aktarma",110,null,true), C("Status","Durum",120,null,false,true) }, o => ((Flight)o).DelayMinutes > 0),
                Kpis = db => { var d = db.Set<Flight>().Where(f => f.DelayMinutes > 0).ToList(); return new[] {
                    ("Rötarlı sefer", N(d.Count), "bugün"),
                    ("Ortalama rötar", d.Count == 0 ? "0 dk" : N(d.Average(f => f.DelayMinutes)) + " dk", "rötarlı seferlerde"),
                    ("En uzun rötar", d.Count == 0 ? "—" : N(d.Max(f => f.DelayMinutes)) + " dk", d.OrderByDescending(f => f.DelayMinutes).FirstOrDefault()?.FlightNo ?? ""),
                    ("Kaçan aktarma", N(d.Sum(f => f.MissedConnections)), "yolcu") }; } },
            new() { Label = "Sezon Planı & Slotlar", Parent = "Main", Group = "Uçuş Operasyonları", Subtitle = "Planlanan seferler, slot saatleri ve kapasite",
                Spec = Spec<Flight>("Sezon", "Yeni sefer", new[] { C("FlightNo","Sefer",80), C("From","Kalkış",70), C("To","Varış",70), C("AircraftType","Uçak tipi",110), C("Std","Slot (STD)",120,"dd.MM.yyyy HH:mm"),
                    C("Gate","Kapı",60), C("Capacity","Kapasite",80,null,true), C("Pax","Satılan",80,null,true), C("Status","Durum",120,null,false,true) },
                    create: () => new Flight { FlightNo = "XY ", From = "IST", Std = DateTime.Today.AddDays(1).AddHours(9), Status = "Planlı", Capacity = 180 }),
                Kpis = db => { var f = db.Set<Flight>(); return new[] {
                    ("Planlı sefer", N(f.Count), "sezon"),
                    ("Arz edilen koltuk", N(f.Sum(x => x.Capacity)), "toplam"),
                    ("Doluluk", f.Sum(x => x.Capacity) == 0 ? "%0" : "%" + N(100.0 * f.Sum(x => x.Pax) / f.Sum(x => x.Capacity), "N1"), "satılan / arz"),
                    ("Meydan", N(f.Select(x => x.From).Concat(f.Select(x => x.To)).Distinct().Count()), "aktif istasyon") }; } },
            new() { Label = "Rota & Hat Tanımları", Parent = "Main", Group = "Uçuş Operasyonları", Subtitle = "Meydanlar, minimum aktarma süreleri ve kış operasyonu",
                Spec = Spec<Airport>("Rota", "Meydan ekle", new[] { C("Iata","IATA",60), C("Icao","ICAO",70), C("Name","Meydan",260), C("City","Şehir",120), C("Category","Kategori",100),
                    C("MinConnectionMinutes","MCT (dk)",80,null,true), C("WinterOps","Kış op.",70), C("TimeZone","Saat dilimi",110) }),
                Kpis = db => { var a = db.Set<Airport>(); return new[] {
                    ("Meydan", N(a.Count), "tanımlı"),
                    ("Kış operasyonu", N(a.Count(x => x.WinterOps)), "meydan"),
                    ("Ortalama MCT", a.Count == 0 ? "—" : N(a.Average(x => x.MinConnectionMinutes)) + " dk", "aktarma süresi"),
                    ("Şehir", N(a.Select(x => x.City).Distinct().Count()), "farklı") }; } },

            // ---------------- Filo ve bakım
            new() { Label = "Bakım Programı", Parent = "Filo", Group = "Filo & Bakım", Subtitle = "Yaklaşan A/C-Check'ler ve kalan ömür",
                Spec = Spec<Aircraft>("Bakim", "Uçak ekle", new[] { C("Registration","Tescil",80), C("Type","Tip",100), C("NextCheck","Sonraki kontrol",130), C("Remaining","Kalan",100), C("RemainingPercent","Kalan %",80,null,true),
                    C("FlightHours","FH",80,"N0",true), C("FlightCycles","FC",80,"N0",true), C("Status","Durum",130,null,false,true) }),
                Kpis = db => { var a = db.Set<Aircraft>(); return new[] {
                    ("Uçak", N(a.Count), "filo"),
                    ("Bakımda", N(a.Count(x => x.Status.Contains("Check") || x.Status.Contains("Bakım"))), "hangarda"),
                    ("Kritik eşik", N(a.Count(x => x.RemainingPercent < 15)), "kalan < %15"),
                    ("Servise hazır", N(a.Count(x => x.Status.Contains("hazır"))), "uçak") }; } },
            new() { Label = "İş Emirleri", Parent = "Filo", Group = "Filo & Bakım", Subtitle = "Açık iş emri adımları ve ilerleme",
                Spec = Spec<WorkOrderStep>("IsEmri", "İş emri adımı ekle", new[] { C("Title","Adım",260), C("Detail","Ayrıntı",420), C("Current","Devam ediyor",110), C("Done","Tamamlandı",100) }),
                Kpis = db => { var w = db.Set<WorkOrderStep>(); return new[] {
                    ("Adım", N(w.Count), "toplam"),
                    ("Tamamlanan", N(w.Count(x => x.Done)), "adım"),
                    ("Devam eden", N(w.Count(x => x.Current)), "adım"),
                    ("İlerleme", w.Count == 0 ? "%0" : "%" + N(100.0 * w.Count(x => x.Done) / w.Count), "tamamlanma") }; } },
            new() { Label = "Parça & Stok", Parent = "Filo", Group = "Filo & Bakım", Subtitle = "Ekipman ve parça stokları, kullanılabilirlik",
                Spec = Spec<Equipment>("Stok", "Kalem ekle", new[] { C("Name","Kalem",320), C("Total","Toplam",100,null,true), C("Ready","Kullanılabilir",120,null,true), C("Faults","Arızalı",100,null,true) }),
                Kpis = db => { var e = db.Set<Equipment>(); return new[] {
                    ("Kalem", N(e.Count), "stok kartı"),
                    ("Toplam adet", N(e.Sum(x => x.Total)), "stokta"),
                    ("Kullanılabilir", e.Sum(x => x.Total) == 0 ? "%0" : "%" + N(100.0 * e.Sum(x => x.Ready) / e.Sum(x => x.Total), "N1"), "oran"),
                    ("Arızalı", N(e.Sum(x => x.Faults)), "adet") }; } },
            new() { Label = "AD / SB Uyumluluğu", Parent = "Filo", Group = "Filo & Bakım", Subtitle = "Ertelenmiş arızalar, tekrarlayan bulgular ve uyumluluk",
                Spec = Spec<Aircraft>("ADSB", "Uçak ekle", new[] { C("Registration","Tescil",80), C("Type","Tip",100), C("Msn","MSN",80), C("DeferredItems","Ertelenmiş (MEL)",120,null,true),
                    C("RecurringDefects","Tekrarlayan",100,null,true), C("HealthScore","Sağlık skoru",100,null,true), C("Status","Durum",130,null,false,true) }),
                Kpis = db => { var a = db.Set<Aircraft>(); return new[] {
                    ("Ertelenmiş kalem", N(a.Sum(x => x.DeferredItems)), "MEL"),
                    ("Tekrarlayan arıza", N(a.Sum(x => x.RecurringDefects)), "bulgu"),
                    ("Ortalama sağlık", a.Count == 0 ? "—" : N(a.Average(x => x.HealthScore)), "/ 100"),
                    ("Uyumlu uçak", N(a.Count(x => x.DeferredItems == 0)), "açık kalem yok") }; } },
            new() { Label = "Motor & APU Takibi", Parent = "Filo", Group = "Filo & Bakım", Subtitle = "Motor trendi, EGT marjı ve iniş takımı ömrü",
                Spec = Spec<Aircraft>("Motor", "Uçak ekle", new[] { C("Registration","Tescil",80), C("Type","Tip",100), C("FlightHours","FH",80,"N0",true), C("FlightCycles","FC",80,"N0",true),
                    C("EgtMarginDrop","EGT marj düşüşü (°C)",150,"N1",true), C("LandingGearLifeUsedPercent","İniş takımı ömrü %",140,null,true), C("HealthScore","Sağlık",80,null,true) }),
                Kpis = db => { var a = db.Set<Aircraft>(); return new[] {
                    ("Toplam FH", N(a.Sum(x => x.FlightHours)), "filo"),
                    ("Toplam FC", N(a.Sum(x => x.FlightCycles)), "filo"),
                    ("En yüksek EGT düşüşü", a.Count == 0 ? "—" : N(a.Max(x => x.EgtMarginDrop), "N1") + " °C", a.OrderByDescending(x => x.EgtMarginDrop).FirstOrDefault()?.Registration ?? ""),
                    ("Trend uyarısı", N(a.Count(x => x.EgtMarginDrop > 10)), "uçak") }; } },

            // ---------------- Ekip
            new() { Label = "Ekip Listesi", Parent = "Ekip", Group = "Ekip Yönetimi", Subtitle = "Kokpit ve kabin ekibi, filo ve uçuş süreleri",
                Spec = Spec<CrewMember>("EkipListe", "Ekip üyesi ekle", new[] { C("Id","Sicil",70), C("Name","Ad soyad",200), C("Role","Görev",120), C("Fleet","Filo",100),
                    C("Duty7Days","7 gün görev (sa)",120,null,true), C("Flight28Days","28 gün uçuş (sa)",130,null,true), C("FlightYear","Yıllık uçuş (sa)",120,null,true), C("FtlWarning","FTL uyarısı",100) }),
                Kpis = db => { var c = db.Set<CrewMember>(); return new[] {
                    ("Ekip üyesi", N(c.Count), "aktif"),
                    ("Kokpit", N(c.Count(x => x.Role.Contains("Kaptan") || x.Role.Contains("F/O") || x.Role.Contains("Pilot"))), "pilot"),
                    ("FTL uyarısı", N(c.Count(x => x.FtlWarning)), "limite yakın"),
                    ("Ort. 28 gün", c.Count == 0 ? "—" : N(c.Average(x => x.Flight28Days)) + " sa", "uçuş") }; } },
            new() { Label = "Pairing Oluşturma", Parent = "Ekip", Group = "Ekip Yönetimi", Subtitle = "Görev eşleştirmeleri, yedek ve eğitim blokları",
                Spec = Spec<CrewDuty>("Pairing", "Görev ekle", new[] { C("CrewId","Ekip sicil",90), C("Kind","Tür",110), C("Subject","Görev",320), C("Start","Başlangıç",140,"dd.MM.yyyy HH:mm"), C("End","Bitiş",140,"dd.MM.yyyy HH:mm") },
                    create: () => new CrewDuty { Kind = "Flight", Start = DateTime.Today.AddDays(1).AddHours(8), End = DateTime.Today.AddDays(1).AddHours(14) }),
                Kpis = db => { var d = db.Set<CrewDuty>(); return new[] {
                    ("Görev", N(d.Count), "planlı"),
                    ("Uçuş görevi", N(d.Count(x => x.Kind == "Flight")), "pairing"),
                    ("Yedek", N(d.Count(x => x.Kind == "Standby")), "standby"),
                    ("Açık görev", N(d.Count(x => x.Kind == "Open")), "atanmamış") }; } },
            new() { Label = "Eğitim & Lisanslar", Parent = "Ekip", Group = "Ekip Yönetimi", Subtitle = "Personel eğitim durumu ve lisans geçerlilikleri",
                Spec = Spec<Employee>("Egitim", "Personel ekle", new[] { C("Sicil","Sicil",80), C("Name","Ad soyad",200), C("Department","Birim",140), C("Title","Unvan",160), C("Training","Eğitim / lisans",200), C("Status","Durum",120,null,false,true) }),
                Kpis = db => { var e = db.Set<Employee>(); return new[] {
                    ("Personel", N(e.Count), "kayıtlı"),
                    ("Eğitimi süren", N(e.Count(x => !string.IsNullOrEmpty(x.Training) && !x.Training.Contains("Tamam"))), "kişi"),
                    ("Birim", N(e.Select(x => x.Department).Distinct().Count()), "farklı"),
                    ("Üs", N(e.Select(x => x.Base).Distinct().Count()), "lokasyon") }; } },
            new() { Label = "Uçuş Süre Limitleri", Parent = "Ekip", Group = "Ekip Yönetimi", Subtitle = "EASA ORO.FTL limitlerine göre birikimli süreler",
                Spec = Spec<CrewMember>("FTL", "Ekip üyesi ekle", new[] { C("Name","Ad soyad",200), C("Role","Görev",120), C("Duty7Days","7 gün görev (limit 60 sa)",180,null,true),
                    C("Flight28Days","28 gün uçuş (limit 100 sa)",190,null,true), C("FlightYear","Yıllık uçuş (limit 900 sa)",190,null,true), C("FtlWarning","Uyarı",80) }),
                Kpis = db => { var c = db.Set<CrewMember>(); return new[] {
                    ("Limite yakın", N(c.Count(x => x.FtlWarning)), "ekip üyesi"),
                    ("En yüksek 7 gün", c.Count == 0 ? "—" : N(c.Max(x => x.Duty7Days)) + " sa", "limit 60 sa"),
                    ("En yüksek 28 gün", c.Count == 0 ? "—" : N(c.Max(x => x.Flight28Days)) + " sa", "limit 100 sa"),
                    ("En yüksek yıllık", c.Count == 0 ? "—" : N(c.Max(x => x.FlightYear)) + " sa", "limit 900 sa") }; } },
            new() { Label = "Değişim Talepleri", Parent = "Ekip", Group = "Ekip Yönetimi", Subtitle = "İzin ve görev değişim talepleri",
                Spec = Spec<LeaveRequest>("Degisim", "Talep oluştur", new[] { C("Name","Ad soyad",200), C("Type","Talep türü",160), C("Period","Dönem",200), C("RosterWarning","Roster uyarısı",360) }),
                Kpis = db => { var l = db.Set<LeaveRequest>(); return new[] {
                    ("Bekleyen talep", N(l.Count), "onay bekliyor"),
                    ("Roster çakışması", N(l.Count(x => !string.IsNullOrEmpty(x.RosterWarning))), "uyarılı"),
                    ("Talep türü", N(l.Select(x => x.Type).Distinct().Count()), "farklı"),
                    ("Sorunsuz", N(l.Count(x => string.IsNullOrEmpty(x.RosterWarning))), "onaya hazır") }; } },

            // ---------------- Ticari
            new() { Label = "Biletleme & EMD", Parent = "Ticari", Group = "Ticari", Subtitle = "Biletli rezervasyonlar ve ek hizmet belgeleri",
                Spec = Spec<Booking>("Bilet", "Yeni rezervasyon", new[] { C("Pnr","PNR",80), C("LeadPassenger","Yolcu",180), C("Pax","Kişi",60,null,true), C("Itinerary","Güzergâh",130), C("FirstFlight","İlk uçuş",140),
                    C("Cabin","Kabin",60), C("Channel","Kanal",100), C("AmountText","Tutar",100,null,true), C("Status","Durum",120,null,false,true) }),
                Kpis = db => { var b = db.Set<Booking>(); return new[] {
                    ("Rezervasyon", N(b.Count), "toplam"),
                    ("Biletli", N(b.Count(x => x.Status.Contains("Bilet"))), "PNR"),
                    ("Yolcu", N(b.Sum(x => x.Pax)), "kişi"),
                    ("Satış", "₺" + N((double)b.Where(x => x.Currency == "TRY").Sum(x => x.Amount)), "TRY") }; } },
            new() { Label = "Ücret & Tarifeler", Parent = "Ticari", Group = "Ticari", Subtitle = "Destinasyonlar ve yayınlanan başlangıç ücretleri",
                Spec = Spec<Destination>("Tarife", "Destinasyon ekle", new[] { C("Name","Destinasyon",180), C("Subtitle","Açıklama",300), C("Tag","Etiket",120), C("Domestic","Yurt içi",80), C("PriceText","Başlangıç ücreti",130,null,true) }),
                Kpis = db => { var d = db.Set<Destination>(); return new[] {
                    ("Destinasyon", N(d.Count), "satışta"),
                    ("Yurt içi", N(d.Count(x => x.Domestic)), "hat"),
                    ("Yurt dışı", N(d.Count(x => !x.Domestic)), "hat"),
                    ("Kampanyalı", N(d.Count(x => !string.IsNullOrEmpty(x.Tag))), "etiketli") }; } },
            new() { Label = "Gelir Yönetimi", Parent = "Ticari", Group = "Ticari", Subtitle = "Aylık gelir ve gider (milyon ₺)",
                Spec = Spec<MonthlyFinance>("Gelir", "Ay ekle", new[] { C("Month","Ay",160), C("RevenueM","Gelir (M₺)",140,"N1",true), C("ExpenseM","Gider (M₺)",140,"N1",true) }),
                Kpis = db => { var m = db.Set<MonthlyFinance>(); var r = m.Sum(x => x.RevenueM); var e = m.Sum(x => x.ExpenseM); return new[] {
                    ("Toplam gelir", "₺" + N((double)r, "N1") + " M", "dönem"),
                    ("Toplam gider", "₺" + N((double)e, "N1") + " M", "dönem"),
                    ("Net", "₺" + N((double)(r - e), "N1") + " M", "gelir − gider"),
                    ("Marj", r == 0 ? "%0" : "%" + N((double)((r - e) / r * 100), "N1"), "faaliyet") }; } },
            new() { Label = "Check-in & DCS", Parent = "Ticari", Group = "Ticari", Subtitle = "Yolcu seyahatleri, check-in ve koltuk durumu",
                Spec = Spec<PassengerTrip>("DCS", "Seyahat ekle", new[] { C("Pnr","PNR",80), C("FlightNo","Sefer",80), C("FromCity","Nereden",110), C("ToCity","Nereye",110), C("Departure","Kalkış",130,"dd.MM.yyyy HH:mm"),
                    C("Cabin","Kabin",90), C("Seats","Koltuk",90), C("Passengers","Yolcu",70,null,true), C("Status","Durum",140,null,false,true) }),
                Kpis = db => { var t = db.Set<PassengerTrip>(); return new[] {
                    ("Seyahat", N(t.Count), "kayıt"),
                    ("Check-in yapılan", N(t.Count(x => x.Status.Contains("Check"))), "PNR"),
                    ("Yaklaşan", N(t.Count(x => x.Upcoming)), "uçuş"),
                    ("İptal", N(t.Count(x => x.Status == "İptal")), "PNR") }; } },
            new() { Label = "Acente & Kanallar", Parent = "Ticari", Group = "Ticari", Subtitle = "Satış kanallarına göre gelir dağılımı",
                Spec = Spec<ChannelRevenue>("Kanal", "Kanal ekle", new[] { C("Channel","Kanal",260), C("RevenueM","Gelir (M₺)",160,"N1",true) }),
                Kpis = db => { var c = db.Set<ChannelRevenue>(); var top = c.OrderByDescending(x => x.RevenueM).FirstOrDefault(); return new[] {
                    ("Kanal", N(c.Count), "aktif"),
                    ("Toplam gelir", "₺" + N((double)c.Sum(x => x.RevenueM), "N1") + " M", "tüm kanallar"),
                    ("En güçlü kanal", top?.Channel ?? "—", top == null ? "" : "₺" + N((double)top.RevenueM, "N1") + " M"),
                    ("Doğrudan pay", c.Sum(x => x.RevenueM) == 0 ? "%0" : "%" + N((double)(c.Where(x => x.Channel.Contains("Web") || x.Channel.Contains("Mobil")).Sum(x => x.RevenueM) / c.Sum(x => x.RevenueM) * 100), "N1"), "web + mobil") }; } },
        };

        public static SubPage? Find(string label) => All.FirstOrDefault(p => string.Equals(p.Label, label, StringComparison.CurrentCultureIgnoreCase));

        /// <summary>
        /// Sol menüde etkin öğeyi değiştirir: tasarımdaki etkin satırın stili (zemin, renk, sol vurgu çizgisi)
        /// mevcut etkin öğeden kaldırılıp verilen etikete uygulanır.
        /// </summary>
        public static string ActivateMenu(string html, string label)
        {
            const string activeBg = "background-color:rgb(228, 242, 242);";
            const string itemSig = "width:228px;height:30px;";
            // 1) mevcut etkin öğe
            int a = html.IndexOf(activeBg, StringComparison.Ordinal);
            while (a >= 0)
            {
                int start = html.LastIndexOf("<div class=\"n\" id=\"c", a, StringComparison.Ordinal);
                if (start >= 0 && html.IndexOf(itemSig, start, StringComparison.Ordinal) is int sig && sig > 0 && sig < a) break;
                a = html.IndexOf(activeBg, a + 1, StringComparison.Ordinal);
            }
            string bar = "";
            if (a >= 0)
            {
                html = html.Remove(a, activeBg.Length);
                int textAt = html.IndexOf("color:rgb(14, 86, 92);font-weight:600", a, StringComparison.Ordinal);
                if (textAt > 0 && textAt - a < 400) html = html.Remove(textAt, "color:rgb(14, 86, 92);font-weight:600".Length).Insert(textAt, "color:rgb(27, 31, 36)");
                int barAt = html.IndexOf("width:3px;height:16px;background-color:rgb(21, 124, 131)", a, StringComparison.Ordinal);
                if (barAt > 0 && barAt - a < 700)
                {
                    int bs = html.LastIndexOf("<div", barAt, StringComparison.Ordinal);
                    int be = html.IndexOf("</div>", barAt, StringComparison.Ordinal) + 6;
                    bar = html[bs..be];
                    html = html.Remove(bs, be - bs);
                }
            }
            // 2) hedef öğe
            var needle = ">" + label.Replace("<", "&lt;").Replace(">", "&gt;") + "</div>";
            int idx = html.IndexOf(needle, StringComparison.Ordinal);
            while (idx >= 0)
            {
                int start = html.LastIndexOf("<div class=\"n\" id=\"c", idx, StringComparison.Ordinal);
                int sig = start >= 0 ? html.IndexOf(itemSig, start, StringComparison.Ordinal) : -1;
                if (sig > 0 && sig < idx && idx - start < 600)
                {
                    int tStart = html.LastIndexOf("<div class=\"t\"", idx, StringComparison.Ordinal);
                    int colorAt = html.IndexOf("color:rgb(27, 31, 36)", tStart, StringComparison.Ordinal);
                    if (colorAt > 0 && colorAt < idx)
                    {
                        html = html.Remove(colorAt, "color:rgb(27, 31, 36)".Length).Insert(colorAt, "color:rgb(14, 86, 92);font-weight:600");
                        idx = html.IndexOf(needle, start, StringComparison.Ordinal);
                    }
                    if (bar.Length > 0) html = html.Insert(idx + needle.Length, bar);
                    html = html.Insert(sig + itemSig.Length, activeBg);
                    break;
                }
                idx = html.IndexOf(needle, idx + 1, StringComparison.Ordinal);
            }
            return html;
        }
    }

    /// <summary>
    /// Alt menü sayfasının gövdesi (DevExpress denetimleriyle): başlık, eylem düğmeleri, gösterge kartları ve veri tablosu.
    /// Tasarım sisteminin renk, yazı ve köşe yarıçaplarıyla çizilir; pencere ölçeğine göre büyür.
    /// </summary>
    public sealed class ModulePage : XtraUserControl
    {
        public SubPage Page { get; }
        public DataGridOverlay Grid { get; }
        private readonly float _z;
        private readonly DbErpDataService? _db;
        private readonly List<Tile> _tiles = new();
        private readonly Card _card;
        private readonly SimpleButton _new, _excel, _refresh, _print;
        public event Action<string>? Command;

        private int Z(double px) => (int)Math.Round(px * _z);
        private Font F(float px, FontStyle st = FontStyle.Regular, string fam = "Segoe UI") => new(fam, (float)(px * _z * 72.0 / DesignRegion.ScreenDpi), st);

        public ModulePage(SubPage page, DbErpDataService? db, float zoom)
        {
            Page = page; _db = db; _z = zoom;
            DoubleBuffered = true;
            BackColor = Color.FromArgb(245, 246, 248);
            Appearance.BackColor = BackColor; Appearance.Options.UseBackColor = true;

            var crumb = new LabelControl { UseMnemonic = false, Text = page.Group + "  ›  " + page.Label, Location = new Point(Z(32), Z(26)) };
            crumb.Appearance.Font = F(12f); crumb.Appearance.ForeColor = Color.FromArgb(110, 119, 129);
            var title = new LabelControl { UseMnemonic = false, Text = page.Label, Location = new Point(Z(31), Z(46)) };
            title.Appearance.Font = F(22f, FontStyle.Bold); title.Appearance.ForeColor = Color.FromArgb(27, 31, 36);
            var sub = new LabelControl { UseMnemonic = false, Text = page.Subtitle + (db != null ? $" · {db.Database.Database} veritabanı" : ""), Location = new Point(Z(32), Z(80)) };
            sub.Appearance.Font = F(13f); sub.Appearance.ForeColor = Color.FromArgb(87, 96, 106);
            Controls.AddRange(new Control[] { crumb, title, sub });

            _new = Btn("+  " + page.Spec.NewLabel, true, "new");
            _excel = Btn("Excel'e aktar", false, "excel");
            _print = Btn("Yazdır", false, "print");
            _refresh = Btn("Yenile", false, "refresh");
            if (page.Spec.ReadOnly || db == null) _new.Enabled = false;

            for (int i = 0; i < 4; i++) { var t = new Tile(_z); _tiles.Add(t); Controls.Add(t); }

            _card = new Card(_z);
            Grid = new DataGridOverlay(page.Spec, db, zoom) { Dock = DockStyle.Fill };
            _card.Padding = new Padding(Z(1), Z(10), Z(1), Z(Math.Max(6, 8)));
            _card.Controls.Add(Grid);
            Controls.Add(_card);
            RefreshKpis();
            Resize += (_, __) => DoLayout();
        }

        private SimpleButton Btn(string text, bool primary, string cmd)
        {
            var b = new SimpleButton { Text = text, Height = Z(36), Cursor = Cursors.Hand };
            b.Appearance.Font = F(13f, primary ? FontStyle.Bold : FontStyle.Regular);
            b.Appearance.BackColor = primary ? Color.FromArgb(21, 124, 131) : Color.White;
            b.Appearance.ForeColor = primary ? Color.White : Color.FromArgb(27, 31, 36);
            b.Appearance.BorderColor = primary ? Color.FromArgb(21, 124, 131) : Color.FromArgb(208, 213, 219);
            b.Appearance.Options.UseBackColor = b.Appearance.Options.UseForeColor = b.Appearance.Options.UseBorderColor = b.Appearance.Options.UseFont = true;
            b.AppearanceHovered.BackColor = primary ? Color.FromArgb(14, 100, 106) : Color.FromArgb(240, 247, 247);
            b.AppearanceHovered.Options.UseBackColor = true;
            b.ButtonStyle = DevExpress.XtraEditors.Controls.BorderStyles.Simple;
            using (var g = CreateGraphics()) b.Width = (int)g.MeasureString(text, b.Appearance.Font).Width + Z(36);
            b.Click += (_, __) => Command?.Invoke(cmd);
            Controls.Add(b);
            return b;
        }

        public void RefreshKpis()
        {
            var k = _db != null ? Page.Kpis(_db) : Array.Empty<(string Title, string Value, string Note)>();
            for (int i = 0; i < _tiles.Count; i++)
            {
                _tiles[i].Visible = i < k.Length;
                if (i < k.Length) { _tiles[i].Title = k[i].Title; _tiles[i].Value = k[i].Value; _tiles[i].Note = k[i].Note; _tiles[i].Accent = i == 1 && k[i].Title.Contains("Kritik") ? Color.FromArgb(196, 43, 28) : Color.FromArgb(21, 124, 131); _tiles[i].Invalidate(); }
            }
        }

        private void DoLayout()
        {
            int pad = Z(32), w = ClientSize.Width - pad * 2;
            int x = ClientSize.Width - pad;
            foreach (var b in new[] { _new, _print, _excel, _refresh }) { x -= b.Width; b.Location = new Point(x, Z(46)); x -= Z(10); }
            int n = _tiles.Count(t => t.Visible), gap = Z(16);
            int tw = n == 0 ? 0 : (w - gap * (n - 1)) / n, ty = Z(118), th = Z(112);
            int i = 0;
            foreach (var t in _tiles.Where(t => t.Visible)) { t.Bounds = new Rectangle(pad + i * (tw + gap), ty, tw, th); i++; }
            int cy = ty + th + Z(20);
            _card.Bounds = new Rectangle(pad, cy, w, Math.Max(Z(240), ClientSize.Height - cy - Z(28)));
        }

        /// <summary>Gösterge kartı: başlık, büyük değer, açıklama; yuvarlatılmış beyaz kart.</summary>
        private sealed class Tile : Control
        {
            private readonly float _z;
            public string Title = "", Value = "", Note = "";
            public Color Accent = Color.FromArgb(21, 124, 131);
            public Tile(float z) { _z = z; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true); BackColor = Color.Transparent; }
            private float P(float px) => (float)(px * _z * 72.0 / DesignRegion.ScreenDpi);
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                var r = new Rectangle(0, 0, Width - 1, Height - 1);
                using (var path = Card.Round(r, (int)(8 * _z))) { using var b = new SolidBrush(Color.White); g.FillPath(b, path); using var p = new Pen(Color.FromArgb(226, 229, 233)); g.DrawPath(p, path); }
                using (var acc = new SolidBrush(Accent)) g.FillEllipse(acc, 20 * _z, 24 * _z, 8 * _z, 8 * _z);
                using var ft = new Font("Segoe UI", P(13f)); using var fv = new Font("Segoe UI Semibold", P(26f)); using var fn = new Font("Segoe UI", P(12f));
                TextRenderer.DrawText(g, Title, ft, new Point((int)(36 * _z), (int)(18 * _z)), Color.FromArgb(87, 96, 106));
                TextRenderer.DrawText(g, Value, fv, new Point((int)(17 * _z), (int)(40 * _z)), Accent == Color.FromArgb(196, 43, 28) ? Accent : Color.FromArgb(27, 31, 36));
                TextRenderer.DrawText(g, Note, fn, new Point((int)(20 * _z), (int)(82 * _z)), Color.FromArgb(110, 119, 129));
            }
        }

        /// <summary>Tablo kartı: yuvarlatılmış kenarlı beyaz zemin.</summary>
        private sealed class Card : Panel
        {
            private readonly float _z;
            public Card(float z) { _z = z; DoubleBuffered = true; BackColor = Color.White; }
            public static GraphicsPath Round(Rectangle r, int rad)
            {
                var p = new GraphicsPath(); int d = rad * 2;
                p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
                p.CloseFigure(); return p;
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var p = new Pen(Color.FromArgb(226, 229, 233));
                using var path = Round(new Rectangle(0, 0, Width - 1, Height - 1), (int)(8 * _z));
                e.Graphics.DrawPath(p, path);
            }
            protected override void OnResize(EventArgs e)
            {
                base.OnResize(e);
                if (Width > 0 && Height > 0) using (var path = Round(new Rectangle(0, 0, Width, Height), (int)(8 * _z))) Region = new Region(path);
                Invalidate();
            }
        }
    }
}
