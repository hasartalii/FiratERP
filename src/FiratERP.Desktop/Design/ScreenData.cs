using System;
using System.Collections.Generic;
using System.Drawing;
using FiratERP.Core.Models;
using FiratERP.Desktop.Data;

namespace FiratERP.Desktop.Design
{
    /// <summary>Tablo sütunu: alan adı, başlık, genişlik (tasarım px), biçim ve hizalama.</summary>
    public sealed record GridCol(string Field, string Caption, int Width = 0, string? Format = null, bool Right = false, bool Status = false);

    /// <summary>
    /// Bir tasarım ekranındaki veri tablosunun gerçek DevExpress karşılığı: hangi varlık, hangi sütunlar,
    /// tasarımdaki kaçıncı tablo. Yeni/Düzenle/Sil formları bu tanımdan üretilir.
    /// </summary>
    public sealed class ScreenSpec
    {
        public string Screen { get; init; } = "";
        public Type Entity { get; init; } = typeof(object);
        public int TableIndex { get; init; }
        public GridCol[] Cols { get; init; } = Array.Empty<GridCol>();
        /// <summary>Formda gösterilecek ek alanlar (sütun olmayan) ve Türkçe başlıkları.</summary>
        public Dictionary<string, string> Fields { get; init; } = new();
        public string NewLabel { get; init; } = "Yeni kayıt";
        public Func<object>? Create { get; init; }
        public Func<object, bool>? Filter { get; init; }
        public bool ReadOnly { get; init; }
        public bool ShowGroupPanel { get; init; } = true;
    }

    public static class ScreenData
    {
        private static Dictionary<string, string> F(params (string, string)[] p)
        {
            var d = new Dictionary<string, string>();
            foreach (var (k, v) in p) d[k] = v;
            return d;
        }

        public static readonly ScreenSpec[] Specs =
        {
            new() { Screen = "Main", Entity = typeof(Flight), NewLabel = "Yeni sefer",
                Cols = new GridCol[] { new("FlightNo","Sefer",70), new("Route","Rota",86), new("Aircraft","Uçak",130), new("Std","STD",56,"HH:mm"), new("Etd","ETD",56,"HH:mm"),
                    new("Gate","Kapı",48), new("Captain","Kaptan",110), new("PaxText","Yolcu",70,null,true), new("Status","Durum",110,null,false,true) },
                Fields = F(("FlightNo","Sefer no"),("From","Kalkış (IATA)"),("To","Varış (IATA)"),("Registration","Tescil"),("AircraftType","Uçak tipi"),("Std","Planlanan kalkış"),
                    ("Etd","Tahmini kalkış"),("Gate","Kapı"),("Captain","Kaptan"),("Pax","Yolcu"),("Capacity","Kapasite"),("Status","Durum"),("DelayMinutes","Rötar (dk)"),
                    ("DelayCode","Gecikme kodu"),("DelayReason","Gecikme nedeni"),("MissedConnections","Kaçan aktarma")),
                Create = () => new Flight { FlightNo = "XY ", From = "IST", Std = DateTime.Today.AddHours(DateTime.Now.Hour + 2), Status = "Planlı", Capacity = 180 } },
            new() { Screen = "Canli", Entity = typeof(LiveFlight), NewLabel = "Uçuş ekle", ReadOnly = true,
                Cols = new GridCol[] { new("FlightNo","Sefer",64), new("Route","Rota",84), new("Aircraft","Uçak",128), new("Atd","ATD",48,"HH:mm"), new("Eta","ETA",48,"HH:mm"),
                    new("AltitudeFt","İrtifa (ft)",66,"N0",true), new("VerticalFpm","Dikey (ft/dk)",76,"+#,0;−#,0;0",true), new("GroundSpeedKt","Hız (kt)",56,null,true), new("Progress","İlerleme",60,"P0",true), new("Phase","Faz",92,null,false,true) } },
            new() { Screen = "Filo", Entity = typeof(Aircraft), NewLabel = "Uçak ekle",
                Cols = new GridCol[] { new("Registration","Tescil",64), new("Type","Tip",76), new("Msn","MSN",52), new("Location","Konum",56), new("Status","Durum",96,null,false,true),
                    new("FlightHours","FH",60,"N0",true), new("FlightCycles","FC",56,"N0",true), new("NextCheck","Sonraki kontrol",110), new("Remaining","Kalan",80), new("HealthScore","Sağlık",60,null,true) },
                Fields = F(("Registration","Tescil"),("Type","Tip"),("Msn","MSN"),("Location","Konum"),("Status","Durum"),("FlightHours","Uçuş saati"),("FlightCycles","Döngü"),
                    ("NextCheck","Sonraki kontrol"),("Remaining","Kalan"),("RemainingPercent","Kalan %"),("RecurringDefects","Tekrarlayan arıza"),("DeferredItems","Ertelenmiş arıza"),
                    ("EgtMarginDrop","EGT marj düşüşü"),("LandingGearLifeUsedPercent","İniş takımı ömrü %"),("HealthScore","Sağlık skoru")),
                Create = () => new Aircraft { Registration = "TC-", Status = "Servise hazır", HealthScore = 100 } },
            new() { Screen = "Emniyet", Entity = typeof(SafetyReport), NewLabel = "Emniyet raporu",
                Cols = new GridCol[] { new("No","No",96), new("Date","Tarih",80,"dd.MM.yyyy"), new("Type","Tür",120), new("AircraftOrFlight","Uçak / sefer",96), new("Risk","Risk",110,null,false,true),
                    new("Owner","Sorumlu",100), new("Status","Durum",90,null,false,true) },
                Fields = F(("No","Rapor no"),("Date","Tarih"),("Type","Tür"),("AircraftOrFlight","Uçak / sefer"),("Likelihood","Olasılık (1-5)"),("Severity","Şiddet (1-5)"),
                    ("Risk","Risk"),("Owner","Sorumlu"),("Status","Durum")),
                Create = () => new SafetyReport { No = $"ESR-{DateTime.Now:yyMM}-{new Random().Next(100, 999)}", Date = DateTime.Today, Status = "Açık", Likelihood = 2, Severity = 2, Risk = "Kabul edilebilir" } },
            new() { Screen = "Finans", Entity = typeof(CostCenter), NewLabel = "Maliyet merkezi",
                Cols = new GridCol[] { new("Name","Maliyet merkezi",180), new("ActualM","Gerçekleşen (M₺)",110,"N1",true), new("BudgetM","Bütçe (M₺)",100,"N1",true), new("VariancePercent","Sapma %",80,"+0.0;-0.0;0",true) },
                Fields = F(("Name","Maliyet merkezi"),("ActualM","Gerçekleşen (milyon ₺)"),("BudgetM","Bütçe (milyon ₺)")), ShowGroupPanel = false },
            new() { Screen = "IK", Entity = typeof(Employee), NewLabel = "Personel ekle",
                Cols = new GridCol[] { new("Name","Personel",160), new("Sicil","Sicil",64), new("Title","Unvan",140), new("Base","Üs",48), new("Training","Zorunlu eğitim",150), new("Status","Durum",100,null,false,true) },
                Fields = F(("Sicil","Sicil"),("Name","Ad soyad"),("Department","Birim"),("Title","Unvan"),("Base","Üs"),("Training","Zorunlu eğitim"),("Status","Durum")),
                Create = () => new Employee { Status = "Aktif", Base = "IST" } },
            new() { Screen = "Kis", Entity = typeof(DeicingJob), NewLabel = "Buzlanma işi",
                Cols = new GridCol[] { new("FlightNo","Sefer",70), new("Aircraft","Uçak",130), new("Airport","Meydan",60), new("Pad","Pad",56), new("Fluid","Sıvı",70), new("Start","Başlangıç",70,"HH:mm"),
                    new("HoldoverRemainingMin","Kalan HOT",70,null,true), new("Status","Durum",100,null,false,true) },
                Fields = F(("FlightNo","Sefer"),("Aircraft","Uçak"),("Airport","Meydan"),("Pad","Pad"),("Fluid","Sıvı tipi"),("Start","Başlangıç"),("HoldoverRemainingMin","Kalan koruma süresi (dk)"),("Status","Durum")),
                Create = () => new DeicingJob { Start = DateTime.Now, Status = "Bekliyor", Fluid = "Type IV" } },
            new() { Screen = "Tanimlar", Entity = typeof(Airport), NewLabel = "Meydan ekle",
                Cols = new GridCol[] { new("Icao","ICAO",78), new("Iata","IATA",66), new("Name","Ad",150), new("City","Şehir",90), new("Category","Tür",110), new("Feature","Özellik",120) },
                Fields = F(("Icao","ICAO"),("Iata","IATA"),("Name","Ad"),("City","Şehir"),("TimeZone","Saat dilimi"),("Category","Tür"),("Feature","Özellik"),("Lat","Enlem"),("Lon","Boylam"),
                    ("Alternate","Yedek meydan"),("MinConnectionMinutes","Asgari aktarma (dk)"),("WinterOps","Kış operasyonu")),
                Create = () => new Airport { TimeZone = "Europe/Istanbul", Category = "Yurt içi" } },
            new() { Screen = "Ticari", Entity = typeof(Booking), NewLabel = "Yeni PNR",
                Cols = new GridCol[] { new("Pnr","PNR",70), new("LeadPassenger","Yolcu",140), new("Pax","Pax",40,null,true), new("Itinerary","Güzergâh",100), new("FirstFlight","İlk uçuş",120),
                    new("Cabin","Sınıf",50), new("Channel","Kanal",90), new("AmountText","Tutar",80,null,true), new("Status","Durum",100,null,false,true) },
                Fields = F(("Pnr","PNR"),("LeadPassenger","Yolcu (soyad / ad)"),("Pax","Yolcu sayısı"),("Itinerary","Güzergâh"),("FirstFlight","İlk uçuş"),("Cabin","Sınıf"),("Channel","Kanal"),
                    ("Amount","Tutar"),("Currency","Para birimi"),("Status","Durum")),
                Create = () => new Booking { Pnr = Booking6(), Pax = 1, Cabin = "Y", Channel = "Çağrı merkezi", Currency = "TRY", Status = "Opsiyonlu" } },
            new() { Screen = "Vardiya", Entity = typeof(ActionItem), NewLabel = "Devir notu", ShowGroupPanel = false, Filter = o => ((ActionItem)o).Kind == "Vardiya devri",
                Cols = new GridCol[] { new("Title","Vardiya",220), new("Detail","İçerik",220), new("CreatedBy","Devralan",140), new("CreatedAt","Zaman",130,"dd.MM.yyyy HH:mm"), new("Status","Durum",110,null,false,true) },
                Fields = F(("Title","Vardiya"),("Detail","İçerik"),("Status","Durum")), Create = () => new ActionItem { Kind = "Vardiya devri", Status = "Tamamlandı" } },
            new() { Screen = "Vardiya", Entity = typeof(ShiftItem), TableIndex = -1, NewLabel = "Madde ekle",
                Cols = new GridCol[] { new("Section","Bölüm",120), new("Title","Madde",220), new("Owner","Sorumlu",100), new("Severity","Önem",70,null,false,true), new("Acknowledged","Devralındı",70) },
                Fields = F(("Section","Bölüm"),("Severity","Önem"),("Title","Madde"),("Detail","Ayrıntı"),("Owner","Sorumlu"),("Acknowledged","Devralındı")),
                Create = () => new ShiftItem { Section = "Operasyon", Severity = "Orta" } },
            new() { Screen = "Yer", Entity = typeof(ActiveTurnaround), NewLabel = "Turnaround ekle",
                Cols = new GridCol[] { new("FlightNo","Sefer",70), new("Aircraft","Uçak",140), new("Gate","Kapı",50), new("Start","Başlangıç",70), new("TargetOffBlock","Hedef kalkış",80,"HH:mm"),
                    new("ProgressPercent","İlerleme %",70,null,true), new("Status","Durum",100,null,false,true) },
                Fields = F(("FlightNo","Sefer"),("Aircraft","Uçak"),("Gate","Kapı"),("Start","Başlangıç"),("TargetOffBlock","Hedef kalkış"),("ProgressPercent","İlerleme %"),("Status","Durum")),
                Create = () => new ActiveTurnaround { TargetOffBlock = DateTime.Now.AddMinutes(45), Status = "Başladı", Start = DateTime.Now.ToString("HH:mm") } },
            new() { Screen = "Yetki", Entity = typeof(RoleDef), TableIndex = -1, NewLabel = "Rol oluştur",
                Fields = F(("Name","Rol adı"),("Description","Açıklama"),("UserCount","Kullanıcı sayısı")) },
            new() { Screen = "Yetki", Entity = typeof(AuditEntry), TableIndex = 1, ReadOnly = true, ShowGroupPanel = false,
                Cols = new GridCol[] { new("Time","Zaman",70,"HH:mm:ss"), new("User","Kullanıcı",90), new("Action","İşlem",140), new("Record","Kayıt",180), new("Client","İstemci",100), new("Result","Sonuç",80,null,false,true) } },
            new() { Screen = "Notam", Entity = typeof(Notam), TableIndex = -1, NewLabel = "NOTAM ekle",
                Fields = F(("Id","NOTAM no"),("AirportIcao","Meydan (ICAO)"),("Category","Kategori"),("Critical","Kritik"),("ValidFromUtc","Başlangıç (UTC)"),("ValidToUtc","Bitiş (UTC)"),
                    ("RawText","ICAO metni"),("PlainText","Sade dil"),("AffectedFlights","Etkilenen seferler")),
                Create = () => new Notam { ValidFromUtc = DateTime.UtcNow, ValidToUtc = DateTime.UtcNow.AddDays(1), Category = "Pist" } },
            new() { Screen = "Ekip", Entity = typeof(CrewDuty), TableIndex = -1, NewLabel = "Görev ata",
                Fields = F(("CrewId","Ekip üyesi no"),("Kind","Tür (Flight/Standby/Training/Leave)"),("Subject","Açıklama"),("Start","Başlangıç"),("End","Bitiş")),
                Create = () => new CrewDuty { Kind = "Flight", Start = DateTime.Today.AddDays(1).AddHours(8), End = DateTime.Today.AddDays(1).AddHours(14) } },
            new() { Screen = "Raporlar", Entity = typeof(ReportDef), TableIndex = -1, NewLabel = "Yeni rapor",
                Fields = F(("Title","Rapor adı"),("Category","Kategori"),("Description","Açıklama"),("Formats","Biçimler"),("Schedule","Zamanlama"),("Favorite","Favori")),
                Create = () => new ReportDef { Formats = "PDF · Excel", Schedule = "—", LastRun = "—" } },
        };

        private static string Booking6()
        {
            const string a = "ABCDEFGHJKLMNPRSTUVYZ23456789";
            var r = new Random();
            return new string(Enumerable(6).ConvertAll(_ => a[r.Next(a.Length)]).ToArray());
        }
        private static List<int> Enumerable(int n) { var l = new List<int>(); for (int i = 0; i < n; i++) l.Add(i); return l; }

        public static IEnumerable<ScreenSpec> For(string screen)
        {
            foreach (var s in Specs) if (s.Screen == screen) yield return s;
        }

        /// <summary>Durum metnine göre rozet renkleri (tasarımdaki chip renkleri).</summary>
        public static (Color Bg, Color Fg)? StatusColor(string? s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            var t = s.ToLowerInvariant();
            if (t.Contains("kapanma") || t.Contains("doldu") || t == "dolu" || t.Contains("iptal") || t.Contains("aog") || t.Contains("kabul edilemez") || t.Contains("kritik") || t.Contains("reddedil") || t.Contains("yüksek") || t.Contains("hatalı"))
                return (Color.FromArgb(253, 236, 238), Color.FromArgb(196, 43, 28));
            if (t.Contains("kısıt") || t is "alçalma" or "yaklaşma" or "iniş" or "satış kapandı" || t.StartsWith("son ") || t.Contains("riskli") || t.Contains("azalıyor") || t.Contains("rötar") || t.Contains("bekl") || t.Contains("opsiyon") || t.Contains("tolere") || t.Contains("orta") || t.Contains("izin") || t.Contains("check") && t.Contains("c-"))
                return (Color.FromArgb(255, 244, 229), Color.FromArgb(194, 94, 0));
            if (t.Contains("uçuşta") || t is "tırmanış" or "kalkış" or "taksi" or "kapı kapandı" || t.Contains("seyir") || t.Contains("biniş") || t.Contains("işlemde") || t.Contains("başladı") || t.Contains("inceleniyor") || t.Contains("check"))
                return (Color.FromArgb(232, 240, 252), Color.FromArgb(21, 101, 192));
            if (t.Contains("zaman") || t == "düz uçuş" || t.Contains("hazır") || t.Contains("onay") || t.Contains("aktif") || t.Contains("biletli") || t.Contains("tamam") || t.Contains("başarılı") || t.Contains("kapan") || t.Contains("kabul edilebilir") || t.Contains("düşük") || t.Contains("planlı") || t.Contains("indi"))
                return (Color.FromArgb(230, 244, 234), Color.FromArgb(16, 124, 65));
            return (Color.FromArgb(239, 241, 243), Color.FromArgb(87, 96, 106));
        }
    }
}
