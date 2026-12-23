using System;
using System.Collections.Generic;
using System.Linq;
using FiratERP.Core.Logic;
using FiratERP.Core.Models;

namespace FiratERP.Core.Services
{
    /// <summary>
    /// Erken aşama için bellek içi örnek veri. Tüm isim ve rakamlar kurgudur.
    /// Operasyon saati tasarımlarla uyumlu olsun diye 19.12.2026 19:52 (TRT) sabitlenmiştir.
    /// </summary>
    public sealed class SampleErpDataService : IErpDataService
    {
        public DateTime OperationClock { get; } = DateTime.Today.AddHours(19).AddMinutes(52);
        private DateTime T(int h, int m) => OperationClock.Date.AddHours(h).AddMinutes(m);

        public SampleErpDataService()
        {
            foreach (var a in Fleet) a.HealthScore = Logic.AircraftHealth.Score(a);
        }

        // ------------------------------------------------------------------ kimlik
        public IReadOnlyList<AppUser> Users { get; } = new List<AppUser>
        {
            new() { Id = "10482", FullName = "Okan K.", Initials = "OK", Role = UserRole.OccOperator, RoleTitle = "OCC · Operasyon", RequiresTwoFactor = true },
            new() { Id = "90001", FullName = "Ayşe D.", Initials = "AD", Role = UserRole.SystemAdmin, RoleTitle = "Sistem yöneticisi", RequiresTwoFactor = true },
            new() { Id = "elif@ornek.com", FullName = "Elif Yılmaz", Initials = "EY", Role = UserRole.Passenger, RoleTitle = "Fırat Miles Elite", MilesNumber = "FM20486631", MilesTier = "Elite", MilesBalance = 48250 },
            new() { Id = "FM20486631", FullName = "Elif Yılmaz", Initials = "EY", Role = UserRole.Passenger, RoleTitle = "Fırat Miles Elite", MilesNumber = "FM20486631", MilesTier = "Elite", MilesBalance = 48250 },
        };

        public IReadOnlyList<RoleDef> Roles { get; } = new List<RoleDef>
        {
            new() { Name = "Sistem yöneticisi", Description = "Tam yetki", UserCount = 4 },
            new() { Name = "OCC operatörü", Description = "Operasyon kontrol", UserCount = 38 },
            new() { Name = "Vardiya amiri", Description = "OCC + onay", UserCount = 9 },
            new() { Name = "MRO planlama", Description = "Filo ve bakım", UserCount = 22 },
            new() { Name = "Ekip planlama", Description = "Roster ve FTL", UserCount = 14 },
            new() { Name = "Satış temsilcisi", Description = "Rezervasyon ve bilet", UserCount = 120 },
            new() { Name = "Finans uzmanı", Description = "Finans modülü", UserCount = 18 },
            new() { Name = "Emniyet uzmanı", Description = "Olay bildirimi", UserCount = 7 },
            new() { Name = "Yolcu (self servis)", Description = "Fırat Miles hesabı", UserCount = 0 },
        };

        public IReadOnlyList<PermissionRow> PermissionsFor(string role) => new List<PermissionRow>
        {
            P("Günlük uçuş planı", "✓", "✓", "✓", "—", "✓"),
            P("Canlı uçuş takibi", "✓", "—", "—", "—", "✓"),
            P("Kriz simülatörü", "✓", "✓", "✓", "Kısıtlı", "✓"),
            P("Filo ve bakım", "✓", "—", "—", "—", "—"),
            P("Ekip roster", "✓", "—", "Kısıtlı", "—", "—"),
            P("Rezervasyonlar", "Kısıtlı", "—", "—", "—", "—"),
            P("Finans", "—", "—", "—", "—", "—"),
            P("Kullanıcı ve yetkiler", "—", "—", "—", "—", "—"),
        };
        private static PermissionRow P(string m, string v, string c, string e, string a, string x) => new() { Module = m, View = v, Create = c, Edit = e, Approve = a, Export = x };

        public IReadOnlyList<AuditEntry> AuditLog => new List<AuditEntry>
        {
            new() { Time = T(19, 52), User = "Okan K.", Action = "Kurtarma planı onaya gönderildi", Record = "Senaryo #KS-118", Client = "OCC-PC-14", Result = "Başarılı" },
            new() { Time = T(19, 47), User = "Sistem", Action = "SIGMET alındı, uyarı oluşturuldu", Record = "TZX", Client = "Entegrasyon", Result = "Başarılı" },
            new() { Time = T(19, 41), User = "Murat T.", Action = "Finans modülüne erişim denemesi", Record = "—", Client = "OCC-PC-07", Result = "Reddedildi" },
            new() { Time = T(19, 33), User = "Selin A.", Action = "Oturum açıldı (MFA)", Record = "—", Client = "Entra ID", Result = "Başarılı" },
            new() { Time = T(19, 20), User = "Ayşe D.", Action = "Rol yetkisi değiştirildi", Record = "Satış temsilcisi", Client = "ADMIN-01", Result = "Onay bekliyor" },
        };

        // ------------------------------------------------------------------ operasyon
        private List<Flight>? _daily;
        public IReadOnlyList<Flight> DailyFlights => _daily ??= new List<Flight>
        {
            F("XY 2118", "IST", "ESB", "TC-XYA", "A321neo", T(19, 15), T(19, 21), "B12", "Kpt. M. Aydın", 212, 220, "Uçuşta"),
            new() { FlightNo = "XY 2231", From = "IST", To = "ADB", Registration = "TC-XYD", AircraftType = "A320", Std = T(19, 40), Etd = T(20, 25), Gate = "B07", Captain = "Kpt. S. Kaya", Pax = 168, Capacity = 180,
                    Status = "Rötarlı", DelayMinutes = 45, DelayCode = "93", DelayReason = "Önceki seferden (XY 2230) geç geliş", MissedConnections = 4 },
            F("XY 1806", "IST", "LHR", "TC-XYK", "B737-8", T(19, 30), T(19, 34), "D3", "Kpt. A. Demir", 176, 189, "Uçuşta"),
            F("XY 1914", "IST", "FRA", "TC-XYL", "B737-8", T(20, 5), T(20, 5), "D7", "Kpt. B. Arslan", 154, 189, "Biniş"),
            new() { FlightNo = "XY 2410", From = "ESB", To = "TZX", Registration = "TC-XYE", AircraftType = "A320", Std = T(20, 20), Gate = "—", Captain = "—", Pax = 0, Capacity = 180, Status = "İptal · Kar" },
            F("XY 1450", "SAW", "AYT", "TC-XYB", "A321neo", T(20, 30), T(20, 30), "204", "Kpt. E. Yıldız", 198, 220, "Zamanında"),
            F("XY 2650", "ADB", "IST", "TC-XYC", "A321neo", T(21, 0), T(21, 0), "11", "Kpt. Z. Koç", 187, 220, "Planlı"),
            F("XY 3110", "IST", "DXB", "TC-XZB", "A330-300", T(21, 10), T(21, 10), "F5", "Kpt. H. Çelik", 281, 289, "Planlı"),
            F("XY 1291", "IST", "TZX", "TC-XYN", "A320", T(19, 38), T(19, 38), "B04", "Kpt. C. Er", 164, 180, "Uçuşta"),
            F("XY 1292", "TZX", "IST", "TC-XYN", "A320", T(21, 40), T(21, 40), "3", "Kpt. C. Er", 171, 180, "Planlı"),
            F("XY 1295", "IST", "TZX", "TC-XYS", "B737-8", T(22, 10), T(22, 10), "B09", "Kpt. N. Tan", 150, 189, "Planlı"),
        };
        private Flight F(string no, string f, string t, string reg, string type, DateTime std, DateTime? etd, string gate, string cpt, int pax, int cap, string st)
            => new() { FlightNo = no, From = f, To = t, Registration = reg, AircraftType = type, Std = std, Etd = etd, Gate = gate, Captain = cpt, Pax = pax, Capacity = cap, Status = st };

        private LiveTraffic? _traffic; public LiveTraffic Traffic => _traffic ??= new LiveTraffic(this);
        public IReadOnlyList<LiveFlight> LiveFlights { get { Traffic.Update(false); return Traffic.Airborne; } }

        public IReadOnlyList<Airport> Airports { get; } = new List<Airport>
        {
            new() { Icao = "LTCG", Iata = "TZX", Name = "Trabzon", City = "Trabzon", TimeZone = "UTC+3", Category = "Destinasyon", Feature = "Kış meydanı", Lat = 40.99, Lon = 39.79, Alternate = "LTCE", MinConnectionMinutes = 45, WinterOps = true },
            new() { Icao = "LTFM", Iata = "IST", Name = "İstanbul", City = "İstanbul", TimeZone = "UTC+3", Category = "Ana üs", Lat = 41.26, Lon = 28.75 },
            new() { Icao = "LTFJ", Iata = "SAW", Name = "Sabiha Gökçen", City = "İstanbul", TimeZone = "UTC+3", Category = "Üs", Lat = 40.90, Lon = 29.31 },
            new() { Icao = "LTAC", Iata = "ESB", Name = "Esenboğa", City = "Ankara", TimeZone = "UTC+3", Category = "Üs", Lat = 40.13, Lon = 32.99 },
            new() { Icao = "LTCI", Iata = "VAN", Name = "Ferit Melen", City = "Van", TimeZone = "UTC+3", Category = "Destinasyon", Feature = "Kış meydanı", Lat = 38.47, Lon = 43.33, WinterOps = true },
            new() { Icao = "LTCE", Iata = "ERZ", Name = "Erzurum", City = "Erzurum", TimeZone = "UTC+3", Category = "Destinasyon", Feature = "Kış meydanı", Lat = 39.96, Lon = 41.17, WinterOps = true },
            new() { Icao = "LTBJ", Iata = "ADB", Name = "Adnan Menderes", City = "İzmir", TimeZone = "UTC+3", Category = "Destinasyon", Lat = 38.29, Lon = 27.16 },
            new() { Icao = "LTAI", Iata = "AYT", Name = "Antalya", City = "Antalya", TimeZone = "UTC+3", Category = "Destinasyon", Lat = 36.90, Lon = 30.80 },
            new() { Icao = "EGLL", Iata = "LHR", Name = "Heathrow", City = "Londra", TimeZone = "UTC+0", Category = "Destinasyon", Feature = "Slot kontrollü", Lat = 51.47, Lon = -0.46 },
            new() { Icao = "OMDB", Iata = "DXB", Name = "Dubai Intl", City = "Dubai", TimeZone = "UTC+4", Category = "Destinasyon", Lat = 25.25, Lon = 55.36 },
        };

        public IReadOnlyList<Alert> Alerts => new List<Alert>
        {
            new() { Time = T(19, 47), Severity = "Kritik", Title = "TZX · SIGMET, kar", Detail = "Pist 20:00–23:00 kapalı · B kurtarma planı onayda", Module = "Kış" },
            new() { Time = T(19, 44), Severity = "Yüksek", Title = "XY 2317 · 14 dk rötar", Detail = "VAN yaklaşmasında bekleme paterni", Module = "Operasyon" },
            new() { Time = T(19, 39), Severity = "Bilgi", Title = "XY 1806 · LHR slotu güncellendi", Detail = "21:40 → 21:55, ATC talimatı", Module = "Operasyon" },
            new() { Time = T(10, 40), Severity = "Kritik", Title = "TC-XYF · AOG", Detail = "Hidrolik pompa · servise dönüş 20.12 18:00", Module = "MRO" },
        };

        public IReadOnlyList<Notam> Notams => new List<Notam>
        {
            new() { Id = "A0412/26", AirportIcao = "LTCG", Category = "Pist kapalı", Critical = true, ValidFromUtc = new DateTime(2026, 12, 19, 17, 0, 0), ValidToUtc = new DateTime(2026, 12, 20, 3, 0, 0),
                    RawText = "A0412/26 NOTAMN\r\nQ) LTAA/QMRLC/IV/NBO/A/000/999/4100N03947E005\r\nA) LTCG B) 2612191700 C) 2612200300\r\nE) RWY 11/29 CLSD DUE SNOW REMOVAL.",
                    PlainText = "Kar temizliği nedeniyle pist 20:00–06:00 (TRT) arasında kapalı.", AffectedFlights = "XY 1291, XY 1292, XY 1295" },
            new() { Id = "A0398/26", AirportIcao = "LTCG", Category = "ILS arızalı", Critical = true, ValidFromUtc = new DateTime(2026, 12, 18, 9, 0, 0), ValidToUtc = new DateTime(2026, 12, 22, 15, 0, 0),
                    RawText = "A0398/26 NOTAMN\r\nQ) LTAA/QICAS/I/NBO/A/000/999/4100N03947E005\r\nA) LTCG B) 2612180900 C) 2612221500 EST\r\nE) ILS RWY 29 U/S.",
                    PlainText = "Pist 29 için ILS çalışmıyor; düşük görüşte iniş minimumları yükselir.", AffectedFlights = "Tüm TZX inişleri" },
            new() { Id = "A0405/26", AirportIcao = "LTCG", Category = "Taksi yolu", ValidFromUtc = new DateTime(2026, 12, 19, 6, 0, 0), ValidToUtc = new DateTime(2026, 12, 26, 18, 0, 0),
                    RawText = "A0405/26 NOTAMN\r\nQ) LTAA/QMXLC/IV/M/A/000/999/4100N03947E005\r\nA) LTCG B) 2612190600 C) 2612261800\r\nE) TWY B CLSD DUE WIP.",
                    PlainText = "B taksi yolu çalışma nedeniyle kapalı; taksi süresi yaklaşık 4 dk uzar.", AffectedFlights = "Tüm TZX hareketleri" },
            new() { Id = "A1187/26", AirportIcao = "LTFM", Category = "Pist bakımı", ValidFromUtc = new DateTime(2026, 12, 19, 23, 0, 0), ValidToUtc = new DateTime(2026, 12, 20, 1, 0, 0),
                    RawText = "A1187/26 NOTAMN\r\nA) LTFM B) 2612192300 C) 2612200100\r\nE) RWY 16L/34R CLSD DUE MAINT.", PlainText = "16L/34R pisti 02:00–04:00 (TRT) bakımda.", AffectedFlights = "Etki yok" },
            new() { Id = "A0233/26", AirportIcao = "LTCI", Category = "Apron", ValidFromUtc = new DateTime(2026, 12, 19, 12, 0, 0), ValidToUtc = new DateTime(2026, 12, 21, 12, 0, 0),
                    RawText = "A0233/26 NOTAMN\r\nA) LTCI B) 2612191200 C) 2612211200\r\nE) APRON STANDS 3 AND 4 CLSD.", PlainText = "Apron park yerleri 3 ve 4 kapalı.", AffectedFlights = "XY 2318" },
        };

        public IReadOnlyList<WinterAirportStatus> WinterStatus => new List<WinterAirportStatus>
        {
            new() { Iata = "TZX", Name = "Trabzon", Status = "Kapanma riski", Rwycc = new[] { 2, 2, 3 }, TemperatureC = -2, Visibility = "1.200 m", Note = "Kar temizliği 20:00–23:00", FluidStockPercent = 38, FluidType = "Type IV" },
            new() { Iata = "VAN", Name = "Van Ferit Melen", Status = "Kısıtlı", Rwycc = new[] { 3, 4, 4 }, TemperatureC = -9, Visibility = "4 km", Note = "Kar küreme 20:30", FluidStockPercent = 64, FluidType = "Type II" },
            new() { Iata = "ERZ", Name = "Erzurum", Status = "Açık", Rwycc = new[] { 5, 5, 5 }, TemperatureC = -14, Visibility = "10 km", Note = "Yedek meydan olarak hazır", FluidStockPercent = 81, FluidType = "Type IV" },
            new() { Iata = "KSY", Name = "Kars Harakani", Status = "Kısıtlı", Rwycc = new[] { 4, 4, 3 }, TemperatureC = -12, Visibility = "6 km", Note = "Buzlanma uyarısı 22:00'ye kadar", FluidStockPercent = 29, FluidType = "Type II" },
            new() { Iata = "ESB", Name = "Ankara Esenboğa", Status = "Açık", Rwycc = new[] { 6, 6, 6 }, TemperatureC = 1, Visibility = "800 m sis", Note = "Düşük görüş prosedürü aktif", FluidStockPercent = 72, FluidType = "Type IV" },
            new() { Iata = "SZF", Name = "Samsun Çarşamba", Status = "Açık", Rwycc = new[] { 5, 6, 6 }, TemperatureC = 3, Visibility = "10 km", Note = "Islak pist", FluidStockPercent = 66, FluidType = "Type II" },
        };

        public IReadOnlyList<DeicingJob> DeicingQueue => new List<DeicingJob>
        {
            new() { FlightNo = "XY 1295", Aircraft = "TC-XYN · A320", Airport = "TZX", Pad = "Pad 1", Fluid = "Type IV", Start = T(20, 42), Status = "Bekliyor" },
            new() { FlightNo = "XY 2318", Aircraft = "TC-XYM · A320", Airport = "VAN", Pad = "Pad 2", Fluid = "Type II", Start = T(20, 15), HoldoverRemainingMin = 18, Status = "İşlemde" },
            new() { FlightNo = "XY 2204", Aircraft = "TC-XYT · A320", Airport = "ERZ", Pad = "Pad A", Fluid = "Type IV", Start = T(20, 5), HoldoverRemainingMin = 42, Status = "Tamamlandı" },
            new() { FlightNo = "XY 2950", Aircraft = "TC-XYP · A320", Airport = "KSY", Pad = "Pad 1", Fluid = "Type II", Start = T(19, 58), HoldoverRemainingMin = 6, Status = "Süre azalıyor" },
            new() { FlightNo = "XY 1702", Aircraft = "TC-XYS · B737-8", Airport = "TZX", Pad = "Pad 2", Fluid = "Type IV", Start = T(21, 10), Status = "Planlı" },
        };

        public IReadOnlyList<ShiftItem> ShiftItems => new List<ShiftItem>
        {
            new() { Section = "Açık sorunlar", Severity = "Kritik", Title = "TZX kar · pist 20:00–23:00 kapalı", Detail = "B kurtarma planı onayda · XY 1291 havada, ERZ yedek", Owner = "Kriz masası" },
            new() { Section = "Açık sorunlar", Severity = "Yüksek", Title = "TC-XYF AOG · hidrolik pompa", Detail = "Parça 20.12 14:00 · yedek uçak TC-XYH sabah dalgasında", Owner = "MRO" },
            new() { Section = "Açık sorunlar", Severity = "Yüksek", Title = "F/O C. Yalçın FTL sınırında", Detail = "24.12 LHR görevi için yedek ekip gerekli", Owner = "Ekip planlama" },
            new() { Section = "Sabah ilk dalga riskleri", Severity = "Yüksek", Title = "TZX, VAN, KSY 06:00–09:00 kar riski", Detail = "6 sefer · buzlanma rezervasyonu yapıldı", Owner = "Kış masası" },
            new() { Section = "Sabah ilk dalga riskleri", Severity = "Bilgi", Title = "ESB düşük görüş (LVP)", Detail = "Sis 08:00'e kadar bekleniyor", Owner = "Meteoroloji" },
            new() { Section = "Bekleyen kararlar", Severity = "Kritik", Title = "B kurtarma planı onayı", Detail = "Genel Müdür Yrd. onayı bekleniyor · son karar 20:30", Owner = "Okan K." },
            new() { Section = "Bekleyen kararlar", Severity = "Yüksek", Title = "A320 roster yayını", Detail = "Son tarih 20.12 18:00 · 3 uyarı", Owner = "Ekip planlama" },
        };

        public IReadOnlyList<TurnaroundTask> TurnaroundTasks => new List<TurnaroundTask>
        {
            Tt(1, "Yolcu indirme", "Kabin + köprü", 25, 9, 1, "done"),
            Tt(2, "Bagaj boşaltma", "Ramp ekibi 3", 26, 12, 1, "done"),
            Tt(3, "Kabin temizliği", "Temizlik ekibi 1", 34, 11, 1, "done"),
            Tt(4, "Yakıt ikmali", "Yakıt tankeri T-07", 33, 15, 1, "done"),
            Tt(5, "İkram yükleme", "İkram aracı C-12", 36, 14, .6, "now"),
            Tt(6, "Bagaj yükleme", "Ramp ekibi 3 · bant arızası", 40, 20, .45, "late", true),
            Tt(7, "Yolcu binişi", "Kapı D7", 45, 15, .6, "now"),
            Tt(8, "Kapı kapanış ve pushback", "Pushback P-04", 60, 5, 0, "todo"),
        };
        private TurnaroundTask Tt(int id, string n, string o, int startMin, int dur, double p, string state, bool crit = false)
            => new() { Id = id, Name = n, Owner = o, Start = T(19, 0).AddMinutes(startMin), Finish = T(19, 0).AddMinutes(startMin + dur), Progress = p * 100, State = state, Critical = crit };

        public IReadOnlyList<ActiveTurnaround> ActiveTurnarounds => new List<ActiveTurnaround>
        {
            new() { FlightNo = "XY 1914", Aircraft = "TC-XYL · B737-8", Gate = "D7", Start = "19:25", TargetOffBlock = T(20, 5), ProgressPercent = 72, Status = "Risk +5 dk" },
            new() { FlightNo = "XY 2231", Aircraft = "TC-XYD · A320", Gate = "B07", Start = "19:48", TargetOffBlock = T(20, 25), ProgressPercent = 20, Status = "Rötarlı uçak" },
            new() { FlightNo = "XY 1450", Aircraft = "TC-XYB · A321neo", Gate = "204", Start = "19:50", TargetOffBlock = T(20, 30), ProgressPercent = 15, Status = "Zamanında" },
            new() { FlightNo = "XY 2650", Aircraft = "TC-XYC · A321neo", Gate = "11", Start = "—", TargetOffBlock = T(21, 0), ProgressPercent = 0, Status = "Bekliyor" },
            new() { FlightNo = "XY 3110", Aircraft = "TC-XZB · A330-300", Gate = "F5", Start = "20:10", TargetOffBlock = T(21, 10), ProgressPercent = 0, Status = "Bekliyor" },
        };

        public IReadOnlyList<Equipment> GroundEquipment => new List<Equipment>
        {
            new() { Name = "Pushback aracı", Total = 8, Ready = 8 }, new() { Name = "Yer güç ünitesi (GPU)", Total = 14, Ready = 13 },
            new() { Name = "Bagaj bandı", Total = 10, Ready = 9 }, new() { Name = "Yakıt tankeri", Total = 6, Ready = 6 },
            new() { Name = "Yolcu merdiveni", Total = 9, Ready = 9 }, new() { Name = "Buzlanma önleme aracı", Total = 4, Ready = 4 },
        };

        public IReadOnlyList<double> OtpLast14Days { get; } = new[] { 91.2, 92.5, 90.1, 88.4, 89.9, 93.0, 92.2, 90.8, 87.6, 89.3, 91.5, 90.2, 89.1, 88.7 };

        // ------------------------------------------------------------------ teknik
        public IReadOnlyList<Aircraft> Fleet { get; } = new List<Aircraft>
        {
            new() { Registration = "TC-XYF", Type = "A320-200", Msn = "5472", Location = "SAW", Status = "AOG", FlightHours = 38214, FlightCycles = 24906, NextCheck = "A-Check", RemainingPercent = 70, Remaining = "180 FH", RecurringDefects = 3, DeferredItems = 2, EgtMarginDrop = 8, LandingGearLifeUsedPercent = 82 },
            new() { Registration = "TC-XYA", Type = "A321neo", Msn = "10233", Location = "Uçuşta", Status = "Servise hazır", FlightHours = 9402, FlightCycles = 4118, NextCheck = "A-Check", RemainingPercent = 92, Remaining = "48 FH", RecurringDefects = 0, DeferredItems = 0, EgtMarginDrop = 1, LandingGearLifeUsedPercent = 20 },
            new() { Registration = "TC-XYD", Type = "A320-200", Msn = "6118", Location = "IST", Status = "Servise hazır", FlightHours = 31770, FlightCycles = 20512, NextCheck = "A-Check", RemainingPercent = 55, Remaining = "340 FH", RecurringDefects = 1, DeferredItems = 0, EgtMarginDrop = 3, LandingGearLifeUsedPercent = 61 },
            new() { Registration = "TC-XYG", Type = "A320-200", Msn = "5810", Location = "Hangar 2", Status = "C-Check · %62", FlightHours = 35008, FlightCycles = 22874, NextCheck = "C-Check", RemainingPercent = 62, Remaining = "çıkış 27.12", RecurringDefects = 1, DeferredItems = 1, EgtMarginDrop = 4, LandingGearLifeUsedPercent = 70 },
            new() { Registration = "TC-XYK", Type = "B737-8", Msn = "64311", Location = "Uçuşta", Status = "Servise hazır", FlightHours = 7215, FlightCycles = 3904, NextCheck = "A-Check", RemainingPercent = 30, Remaining = "420 FH", RecurringDefects = 0, DeferredItems = 0, EgtMarginDrop = 1, LandingGearLifeUsedPercent = 15 },
            new() { Registration = "TC-XZA", Type = "A330-300", Msn = "1544", Location = "Uçuşta", Status = "MEL · 2 kalem", FlightHours = 52660, FlightCycles = 11207, NextCheck = "A-Check", RemainingPercent = 45, Remaining = "440 FH", RecurringDefects = 1, DeferredItems = 2, EgtMarginDrop = 5, LandingGearLifeUsedPercent = 66 },
            new() { Registration = "TC-XYL", Type = "B737-8", Msn = "64519", Location = "IST", Status = "Servise hazır", FlightHours = 6880, FlightCycles = 3611, NextCheck = "A-Check", RemainingPercent = 20, Remaining = "480 FH", RecurringDefects = 0, DeferredItems = 0, EgtMarginDrop = 0, LandingGearLifeUsedPercent = 14 },
            new() { Registration = "TC-XYC", Type = "A321neo", Msn = "10477", Location = "ADB", Status = "Servise hazır", FlightHours = 8115, FlightCycles = 3540, NextCheck = "Haftalık", RemainingPercent = 85, Remaining = "2 gün", RecurringDefects = 0, DeferredItems = 1, EgtMarginDrop = 2, LandingGearLifeUsedPercent = 18 },
        }.Concat(MoreFleet()).ToList();

        /// <summary>Tarifeyi karşılayan ek örnek uçaklar.</summary>
        public static IEnumerable<Aircraft> MoreFleet()
        {
            var r = new Random(41); int n = 0;
            foreach (var (type, count) in new[] { ("A320neo", 14), ("B737-8", 8), ("A321neo", 8), ("A330-300", 2) })
                for (int i = 0; i < count; i++, n++)
                {
                    int left = r.Next(12, 88), fh = type == "A330-300" ? r.Next(18000, 42000) : r.Next(2400, 21000);
                    yield return new Aircraft { Registration = "TC-Y" + (char)('A' + n / 8) + "ABCDEFGH"[n % 8], Type = type, Msn = (10500 + n * 137).ToString(), Location = new[] { "IST", "IST", "SAW", "ESB" }[n % 4], Status = "Servise hazır", FlightHours = fh, FlightCycles = (int)(fh / (type == "A330-300" ? 4.4 : 1.9)), NextCheck = "A-Check", RemainingPercent = left, Remaining = (int)((100 - left) * 6) + " FH", RecurringDefects = r.Next(8) == 0 ? 1 : 0, DeferredItems = r.Next(6) == 0 ? 1 : 0, EgtMarginDrop = r.Next(0, 4), LandingGearLifeUsedPercent = r.Next(8, 60) };
                }
        }

        public IReadOnlyList<WorkOrderStep> AogSteps { get; } = new List<WorkOrderStep>
        {
            new() { Title = "Arıza bildirildi", Detail = "19.12 10:40 · SAW hat bakım", Done = true },
            new() { Title = "AOG parça siparişi", Detail = "19.12 11:25 · tedarikçi onayı alındı", Done = true },
            new() { Title = "Parça kargoda", Detail = "Tahmini varış 20.12 14:00", Current = true },
            new() { Title = "Montaj ve fonksiyon testi", Detail = "Planlanan 20.12 14:30–17:30" },
            new() { Title = "Servise dönüş (CRS)", Detail = "Tahmini 20.12 18:00" },
        };

        public IReadOnlyList<SafetyReport> SafetyReports => new List<SafetyReport>
        {
            new() { No = "ESR-2612-041", Date = new DateTime(2026, 12, 19), Type = "Kuş çarpması", AircraftOrFlight = "TC-XYB · ESB", Likelihood = 3, Severity = 3, Owner = "A. Kılıç", Status = "İnceleniyor" },
            new() { No = "ESR-2612-040", Date = new DateTime(2026, 12, 19), Type = "Kabinde duman kokusu", AircraftOrFlight = "TC-XYD · XY 2230", Likelihood = 3, Severity = 4, Owner = "M. Er", Status = "Açık" },
            new() { No = "ESR-2612-038", Date = new DateTime(2026, 12, 18), Type = "Pist ihlali (taksi)", AircraftOrFlight = "TC-XYL · IST", Likelihood = 2, Severity = 4, Owner = "A. Kılıç", Status = "Faaliyet planlandı" },
            new() { No = "ESR-2612-035", Date = new DateTime(2026, 12, 17), Type = "Yakıt ikmali gecikmesi", AircraftOrFlight = "TC-XYM · VAN", Likelihood = 3, Severity = 1, Owner = "S. Tunç", Status = "Kapandı" },
            new() { No = "ESR-2612-031", Date = new DateTime(2026, 12, 15), Type = "Yer ekipmanı teması", AircraftOrFlight = "TC-XYC · ADB", Likelihood = 2, Severity = 3, Owner = "M. Er", Status = "İnceleniyor" },
        }.Select(r => { r.Risk = Logic.SafetyRisk.Classify(r.Likelihood, r.Severity); return r; }).ToList();

        // ------------------------------------------------------------------ personel
        public IReadOnlyList<CrewMember> Crew { get; } = new List<CrewMember>
        {
            new() { Id = 1, Name = "Kpt. S. Kaya", Role = "Kaptan", Fleet = "A320", Duty7Days = 42, Flight28Days = 86, FlightYear = 812 },
            new() { Id = 2, Name = "F/O D. Şahin", Role = "İkinci pilot", Fleet = "A320", Duty7Days = 34, Flight28Days = 71, FlightYear = 640 },
            new() { Id = 3, Name = "Kpt. M. Aydın", Role = "Kaptan", Fleet = "A321neo", Duty7Days = 18, Flight28Days = 62, FlightYear = 702 },
            new() { Id = 4, Name = "F/O C. Yalçın", Role = "İkinci pilot", Fleet = "A320", Duty7Days = 47, Flight28Days = 97, FlightYear = 871, FtlWarning = true },
            new() { Id = 5, Name = "K/A N. Ekinci", Role = "Kabin amiri", Fleet = "A320", Duty7Days = 36, Flight28Days = 80, FlightYear = 760 },
            new() { Id = 6, Name = "Kab. Mem. T. Öz", Role = "Kabin memuru", Fleet = "A320", Duty7Days = 39, Flight28Days = 84, FlightYear = 690 },
            new() { Id = 7, Name = "Kpt. E. Yıldız", Role = "Kaptan", Fleet = "A321neo", Duty7Days = 30, Flight28Days = 66, FlightYear = 655 },
        };

        private List<CrewDuty>? _duties;
        public IReadOnlyList<CrewDuty> CrewDuties => _duties ??= BuildDuties();
        private List<CrewDuty> BuildDuties()
        {
            var monday = new DateTime(2026, 12, 21);
            var list = new List<CrewDuty>();
            int id = 1;
            void D(int crew, int day, string kind, string subject, int sh = 6, int sm = 40, int eh = 11, int em = 30, int days = 1)
            {
                var start = monday.AddDays(day).AddHours(sh).AddMinutes(sm);
                var end = days > 1 ? monday.AddDays(day + days - 1).AddHours(23).AddMinutes(59) : monday.AddDays(day).AddHours(eh).AddMinutes(em);
                list.Add(new CrewDuty { Id = id++, CrewId = crew, Kind = kind, Subject = subject, Start = start, End = end });
            }
            D(1, 0, "Flight", "IST–ADB–IST"); D(1, 1, "Flight", "SAW–AYT–SAW", 7, 30, 12, 50); D(1, 2, "Standby", "Yedek (SBY)", 5, 0, 13, 0); D(1, 5, "Flight", "IST–ESB–IST", 6, 15, 10, 40); D(1, 6, "Flight", "IST–TZX–IST", 13, 20, 18, 10);
            D(2, 0, "Flight", "IST–ADB–IST"); D(2, 1, "Training", "Simülatör · OPC", 9, 0, 13, 0); D(2, 3, "Flight", "IST–DLM–IST", 8, 0, 13, 10); D(2, 4, "Flight", "SAW–ADB–SAW", 15, 30, 20, 0); D(2, 5, "Standby", "Yedek (SBY)", 13, 0, 21, 0);
            D(3, 0, "Leave", "Yıllık izin", 0, 0, 0, 0, 3); D(3, 3, "Flight", "IST–ESB–IST", 6, 15, 10, 40); D(3, 4, "Flight", "IST–ADB–IST", 11, 0, 15, 50); D(3, 6, "Standby", "Yedek (SBY)", 5, 0, 13, 0);
            D(4, 0, "Flight", "IST–DXB", 8, 10, 12, 40); D(4, 1, "Layover", "Konaklama DXB", 0, 0, 23, 0); D(4, 2, "Flight", "DXB–IST", 14, 30, 19, 20); D(4, 3, "Risk", "IST–LHR–IST · FTL aşım riski", 7, 5, 16, 30); D(4, 6, "Flight", "IST–FRA–IST", 8, 45, 15, 20);
            D(5, 0, "Flight", "IST–ADB–IST"); D(5, 1, "Flight", "SAW–AYT–SAW", 7, 30, 12, 50); D(5, 2, "Training", "Emniyet eğitimi", 9, 0, 17, 0); D(5, 4, "Flight", "IST–ESB–IST", 6, 15, 10, 40); D(5, 5, "Flight", "IST–DLM–IST", 8, 0, 13, 10);
            D(6, 0, "Standby", "Yedek (SBY)", 5, 0, 13, 0); D(6, 1, "Flight", "IST–LHR–IST", 7, 5, 16, 30); D(6, 4, "Flight", "SAW–ADB–SAW", 15, 30, 20, 0); D(6, 5, "Flight", "IST–TZX–IST", 13, 20, 18, 10); D(6, 6, "Flight", "IST–ADB–IST");
            D(7, 0, "Flight", "SAW–AYT–SAW", 7, 30, 12, 50); D(7, 1, "Flight", "IST–ESB–IST", 6, 15, 10, 40); D(7, 2, "Flight", "IST–ADB–IST", 11, 0, 15, 50); D(7, 3, "Standby", "Yedek (SBY)", 13, 0, 21, 0); D(7, 5, "Open", "Atanmamış · XY 2650", 21, 0, 23, 0);
            return list;
        }

        public IReadOnlyList<Employee> Employees => new List<Employee>
        {
            new() { Sicil = "10482", Name = "Kpt. Serkan Kaya", Department = "Uçuş operasyonları", Title = "Kaptan pilot · A320", Base = "IST", Training = "Tamam", Status = "Aktif" },
            new() { Sicil = "20117", Name = "Nurcan Ekinci", Department = "Kabin hizmetleri", Title = "Kabin amiri", Base = "IST", Training = "SEP 12 gün", Status = "Aktif" },
            new() { Sicil = "10356", Name = "Kpt. Mehmet Aydın", Department = "Uçuş operasyonları", Title = "Kaptan pilot · A321neo", Base = "IST", Training = "Tamam", Status = "Yıllık izin" },
            new() { Sicil = "10611", Name = "Cem Yalçın", Department = "Uçuş operasyonları", Title = "İkinci pilot · A320", Base = "SAW", Training = "OPC 15 gün", Status = "Aktif" },
            new() { Sicil = "30044", Name = "Ali Kılıç", Department = "Emniyet ve kalite", Title = "Emniyet uzmanı", Base = "ESB", Training = "Tamam", Status = "Aktif" },
            new() { Sicil = "40219", Name = "Zeynep Tunç", Department = "Yer hizmetleri", Title = "Ramp şefi", Base = "VAN", Training = "DG süresi doldu", Status = "Aktif" },
            new() { Sicil = "50087", Name = "Burak Koç", Department = "Teknik", Title = "B1 lisanslı teknisyen", Base = "IST", Training = "Tamam", Status = "Raporlu" },
        };

        public IReadOnlyList<LeaveRequest> LeaveRequests => new List<LeaveRequest>
        {
            new() { Name = "Deniz Şahin", Type = "Yıllık izin", Period = "28.12–03.01 · 6 gün" },
            new() { Name = "Tuğba Öz", Type = "Mazeret izni", Period = "24.12 · 1 gün" },
            new() { Name = "Kpt. Emre Yıldız", Type = "Yıllık izin", Period = "05–12.01 · 7 gün", RosterWarning = "Onaylanırsa A321neo filosunda 05.01 için yedek kaptan kalmıyor." },
        };

        // ------------------------------------------------------------------ ticari / finans
        public IReadOnlyList<Booking> Bookings => new List<Booking>
        {
            new() { Pnr = "K7Q2LM", LeadPassenger = "YILMAZ / ELIF MS", Pax = 2, Itinerary = "IST ⇄ LHR", FirstFlight = "XY 1802 · 07.01", Cabin = "Y", Channel = "Web", Amount = 24300, Status = "Opsiyonlu" },
            new() { Pnr = "P3MX8A", LeadPassenger = "DEMIRCI / OKAN MR", Pax = 1, Itinerary = "IST → DXB", FirstFlight = "XY 3106 · 22.12", Cabin = "C", Channel = "Acente (GDS)", Amount = 41850, Status = "Biletli" },
            new() { Pnr = "ZT4WQ9", LeadPassenger = "ARSLAN / MERVE MRS", Pax = 4, Itinerary = "SAW ⇄ AYT", FirstFlight = "XY 1450 · 27.12", Cabin = "Y", Channel = "Mobil", Amount = 13480, Status = "Biletli" },
            new() { Pnr = "H8KD2R", LeadPassenger = "KOC / ALI MR", Pax = 1, Itinerary = "ESB → TZX", FirstFlight = "XY 2410 · 19.12", Cabin = "Y", Channel = "Çağrı merkezi", Amount = 2140, Status = "Uçuş iptal" },
            new() { Pnr = "B6NV1E", LeadPassenger = "SCHMIDT / JONAS MR", Pax = 1, Itinerary = "FRA → IST", FirstFlight = "XY 1915 · 03.01", Cabin = "Y", Channel = "Web", Amount = 189, Currency = "EUR", Status = "Biletli" },
            new() { Pnr = "R2CJ7T", LeadPassenger = "OZTURK / SEDA MS", Pax = 3, Itinerary = "IST ⇄ ADB", FirstFlight = "XY 2231 · 19.12", Cabin = "Y", Channel = "Web", Amount = 7920, Status = "Check-in yapıldı" },
            new() { Pnr = "V9LA3P", LeadPassenger = "CELIK / BURAK MR", Pax = 2, Itinerary = "IST → ESB", FirstFlight = "XY 2104 · 20.12", Cabin = "Y", Channel = "Mobil", Amount = 3760, Status = "İade edildi" },
            new() { Pnr = "M5TE6K", LeadPassenger = "AKSOY / DENIZ MS", Pax = 1, Itinerary = "IST → FRA", FirstFlight = "XY 1914 · 23.12", Cabin = "W", Channel = "Web", Amount = 11250, Status = "Biletli" },
        };

        public IReadOnlyList<CostCenter> CostCenters { get; } = new List<CostCenter>
        {
            new() { Name = "Yakıt", ActualM = 118.0m, BudgetM = 110.4m }, new() { Name = "Ekip giderleri", ActualM = 62.5m, BudgetM = 63.0m },
            new() { Name = "Bakım ve onarım", ActualM = 48.2m, BudgetM = 45.0m }, new() { Name = "Meydan ve yer hizmeti", ActualM = 41.7m, BudgetM = 42.5m },
            new() { Name = "Uçak kiralama", ActualM = 52.0m, BudgetM = 52.0m }, new() { Name = "Satış ve dağıtım", ActualM = 21.4m, BudgetM = 22.8m },
            new() { Name = "Rötar ve tazminat", ActualM = 12.2m, BudgetM = 9.0m },
        };

        public IReadOnlyList<MonthlyFinance> MonthlyFinance { get; } = new List<MonthlyFinance>
        {
            new() { Month = "Tem", RevenueM = 468, ExpenseM = 389 }, new() { Month = "Ağu", RevenueM = 492, ExpenseM = 401 }, new() { Month = "Eyl", RevenueM = 431, ExpenseM = 372 },
            new() { Month = "Eki", RevenueM = 398, ExpenseM = 351 }, new() { Month = "Kas", RevenueM = 371, ExpenseM = 338 }, new() { Month = "Ara", RevenueM = 412, ExpenseM = 356 },
        };

        public IReadOnlyList<(string Channel, decimal RevenueM)> RevenueByChannel { get; } = new List<(string, decimal)>
        {
            ("Web", 7.5m), ("Mobil uygulama", 4.4m), ("Acente (GDS)", 4.0m), ("Çağrı merkezi", 1.5m), ("Kurumsal", 1.0m)
        };

        public IReadOnlyList<ReportDef> Reports { get; } = new List<ReportDef>
        {
            new() { Title = "Günlük operasyon raporu", Category = "Operasyon", Description = "Sefer, zamanında kalkış, rötar ve iptaller", Formats = "PDF, Excel", Schedule = "Her gün 06:00", LastRun = "bugün 06:00", Favorite = true },
            new() { Title = "Rötar nedeni analizi", Category = "Operasyon", Description = "IATA gecikme kodlarına göre dağılım ve maliyet", Formats = "PDF, Excel", Schedule = "Her gün 23:00", LastRun = "dün 23:00", Favorite = true },
            new() { Title = "Rota kârlılığı", Category = "Ticari", Description = "Rota bazında gelir, maliyet ve yük faktörü", Formats = "Excel", Schedule = "Haftalık · Pzt", LastRun = "18.12", Favorite = true },
            new() { Title = "Ekip uçuş ve görev saatleri", Category = "Ekip", Description = "7 gün, 28 gün ve yıllık limit kullanımı", Formats = "PDF, Excel", Schedule = "Her gün 05:00", LastRun = "bugün 05:00" },
            new() { Title = "Filo kullanım ve güvenilirlik", Category = "Teknik ve bakım", Description = "Blok saat, teknik dispeç güvenilirliği, AOG süresi", Formats = "PDF", Schedule = "Aylık", LastRun = "15.12" },
            new() { Title = "SHGM aylık istatistik bildirimi", Category = "Mevzuat", Description = "Yolcu, kargo ve sefer sayıları", Formats = "Excel, XML", Schedule = "Aylık · 5'i", LastRun = "01.12", Favorite = true },
            new() { Title = "Yakıt verimliliği ve karbon", Category = "Operasyon", Description = "Sefer başına yakıt, CO₂; CORSIA'ya hazır", Formats = "PDF, Excel", Schedule = "Aylık", LastRun = "30.11" },
            new() { Title = "Satış kanalı performansı", Category = "Ticari", Description = "Kanal bazında satış, komisyon ve dönüşüm", Formats = "Excel", Schedule = "Her gün 08:00", LastRun = "bugün 08:00" },
            new() { Title = "Emniyet göstergeleri (SPI)", Category = "Emniyet", Description = "Bildirim oranları ve risk dağılımı", Formats = "PDF", Schedule = "Elle", LastRun = "01.12", Favorite = true },
        };

        public IReadOnlyList<Approval> Approvals { get; } = new List<Approval>
        {
            new() { Title = "Roster yayını · A320 ailesi", Module = "Ekip", Meta = "son tarih 20.12 18:00", Amount = "—", Urgent = true },
            new() { Title = "AOG parça siparişi · TC-XYF", Module = "MRO", Meta = "tedarikçi teklifi", Amount = "[TUTAR]", Urgent = true },
            new() { Title = "Bilet iadesi · P3MX8A", Module = "Satış", Meta = "Business, IST→DXB", Amount = "₺41.850" },
            new() { Title = "Charter teklifi · AYT", Module = "Ticari", Meta = "3 sefer, Ocak", Amount = "€62.400" },
        };

        public IReadOnlyList<AppNotification> Notifications => new List<AppNotification>
        {
            new() { Time = T(19, 52), Title = "Onayınız bekleniyor: B kurtarma planı", Detail = "Okan K. gönderdi · maliyet ₺0,96 M", Kind = "approval", Unread = true },
            new() { Time = T(19, 47), Title = "TZX için SIGMET yayımlandı", Detail = "Kar yağışı · 3 sefer etkilenebilir", Kind = "weather", Unread = true },
            new() { Time = T(19, 44), Title = "XY 2317 · 14 dk rötar", Detail = "Rötar maliyeti ₺11.200", Kind = "delay", Unread = true },
            new() { Time = T(19, 39), Title = "XY 1806 LHR slotu güncellendi", Detail = "21:40 → 21:55", Kind = "info" },
            new() { Time = T(19, 25), Title = "TC-XYF parçası kargoya verildi", Detail = "Tahmini varış 20.12 14:00", Kind = "mro" },
        };

        // ------------------------------------------------------------------ yolcu
        public IReadOnlyList<PassengerTrip> TripsFor(string userId) => new List<PassengerTrip>
        {
            new() { Pnr = "K7Q2LM", FlightNo = "XY 1802", From = "IST", FromCity = "İstanbul", To = "LHR", ToCity = "Londra", Departure = new DateTime(2027, 1, 7, 7, 5, 0), Arrival = new DateTime(2027, 1, 7, 9, 10, 0), Cabin = "Ekonomi", Seats = "14C · 14D", Passengers = 2, Upcoming = true, Status = "Onaylı" },
            new() { Pnr = "W2HF8C", FlightNo = "XY 2316", From = "ESB", FromCity = "Ankara", To = "VAN", ToCity = "Van", Departure = new DateTime(2027, 2, 21, 6, 50, 0), Arrival = new DateTime(2027, 2, 21, 8, 45, 0), Cabin = "Ekonomi", Seats = "8A", Passengers = 1, Upcoming = true, Status = "Onaylı" },
            new() { Pnr = "D4KM1Z", FlightNo = "XY 1450", From = "IST", FromCity = "İstanbul", To = "AYT", ToCity = "Antalya", Departure = new DateTime(2026, 8, 3, 9, 30, 0), Arrival = new DateTime(2026, 8, 3, 10, 50, 0), Cabin = "Ekonomi", Seats = "12F", Passengers = 1, Status = "Tamamlandı" },
            new() { Pnr = "J8TP4N", FlightNo = "XY 2104", From = "IST", FromCity = "İstanbul", To = "ESB", ToCity = "Ankara", Departure = new DateTime(2026, 6, 12, 6, 15, 0), Arrival = new DateTime(2026, 6, 12, 7, 20, 0), Cabin = "Ekonomi", Seats = "5C", Passengers = 1, Status = "Tamamlandı" },
        };

        public IReadOnlyList<Destination> Destinations { get; } = new List<Destination>
        {
            new() { Name = "Van Gölü", Subtitle = "Van · VAN", Tag = "Haftanın rotası", Domestic = true, ColorTop = "#5FB8BC", ColorBottom = "#10283F" },
            new() { Name = "Kapadokya", Subtitle = "Nevşehir · NAV", Tag = "Balon sezonu", Domestic = true, ColorTop = "#F2C68F", ColorBottom = "#5A3A38" },
            new() { Name = "Londra", Subtitle = "Birleşik Krallık · LHR", Tag = "Yeni rota", Domestic = false, ColorTop = "#9AA9B8", ColorBottom = "#1E2A3A" },
            new() { Name = "Nemrut Dağı", Subtitle = "Adıyaman · ADF", Tag = "Fırat'ın kıyısından", Domestic = true, ColorTop = "#F4C891", ColorBottom = "#3B2A33" },
            new() { Name = "Dubai", Subtitle = "BAE · DXB", Tag = "Kış güneşi", Domestic = false, ColorTop = "#F6D7A0", ColorBottom = "#5E3B2B" },
            new() { Name = "Uzungöl", Subtitle = "Trabzon · TZX", Tag = "Karadeniz'in yeşili", Domestic = true, ColorTop = "#8FD6A8", ColorBottom = "#10283F" },
            new() { Name = "Frankfurt", Subtitle = "Almanya · FRA", Tag = "İş seyahati", Domestic = false, ColorTop = "#B8C4D0", ColorBottom = "#202C3B" },
            new() { Name = "İstanbul", Subtitle = "Türkiye · IST", Tag = "İki kıtanın şehri", Domestic = true, ColorTop = "#7FB0C8", ColorBottom = "#10283F" },
            new() { Name = "Ankara", Subtitle = "Anıtkabir · ESB", Tag = "Başkent", Domestic = true, ColorTop = "#D9C49A", ColorBottom = "#10283F" },
            new() { Name = "İzmir", Subtitle = "Efes · ADB", Tag = "Ege'nin incisi", Domestic = true, ColorTop = "#9CC7D8", ColorBottom = "#10283F" },
            new() { Name = "Antalya", Subtitle = "Kaleiçi · AYT", Tag = "Yıl boyu deniz", Domestic = true, ColorTop = "#6FC3D6", ColorBottom = "#10283F" },
            new() { Name = "Erzurum", Subtitle = "Palandöken · ERZ", Tag = "Kayak sezonu", Domestic = true, ColorTop = "#B9CBD8", ColorBottom = "#10283F" },
            new() { Name = "Gaziantep", Subtitle = "Lezzet şehri · GZT", Tag = "Gastronomi", Domestic = true, ColorTop = "#D9B07A", ColorBottom = "#10283F" },
            new() { Name = "Diyarbakır", Subtitle = "On Gözlü Köprü · DIY", Tag = "Surların şehri", Domestic = true, ColorTop = "#B79A7A", ColorBottom = "#10283F" },
            new() { Name = "Kars", Subtitle = "Ani Harabeleri · KSY", Tag = "Doğu Ekspresi'nin sonu", Domestic = true, ColorTop = "#B9CBD8", ColorBottom = "#10283F" },
            new() { Name = "Samsun", Subtitle = "Karadeniz · SZF", Tag = "Karadeniz kıyısı", Domestic = true, ColorTop = "#8FC7B0", ColorBottom = "#10283F" },
            new() { Name = "Paris", Subtitle = "Fransa · CDG", Tag = "Işıklar şehri", Domestic = false, ColorTop = "#C7B7A6", ColorBottom = "#10283F" },
            new() { Name = "Amsterdam", Subtitle = "Hollanda · AMS", Tag = "Kanallar şehri", Domestic = false, ColorTop = "#9DB7A8", ColorBottom = "#10283F" },
            new() { Name = "Roma", Subtitle = "İtalya · FCO", Tag = "Açık hava müzesi", Domestic = false, ColorTop = "#D9B48A", ColorBottom = "#10283F" },
            new() { Name = "Barselona", Subtitle = "İspanya · BCN", Tag = "Gaudí'nin şehri", Domestic = false, ColorTop = "#E0B98A", ColorBottom = "#10283F" },
        };

        public IReadOnlyList<MilesActivity> MilesActivityFor(string userId) => new List<MilesActivity>
        {
            new() { Title = "XY 2104 İstanbul → Ankara", Date = new DateTime(2026, 6, 12), Miles = 1240 },
            new() { Title = "Kabin yükseltme (mil ile)", Date = new DateTime(2026, 5, 3), Miles = -8000 },
            new() { Title = "XY 1914 İstanbul → Frankfurt", Date = new DateTime(2026, 5, 2), Miles = 2860 },
            new() { Title = "Elite statü bonusu", Date = new DateTime(2026, 4, 1), Miles = 5000 },
            new() { Title = "XY 1450 İstanbul → Antalya", Date = new DateTime(2026, 8, 3), Miles = 980 },
        };
    }
}
