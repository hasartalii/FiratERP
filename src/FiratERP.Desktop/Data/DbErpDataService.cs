using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using FiratERP.Core.Models;
using FiratERP.Core.Services;

namespace FiratERP.Desktop.Data
{
    /// <summary>Satış kanalı geliri (veritabanı tablosu).</summary>
    public sealed class ChannelRevenue { public string Channel { get; set; } = ""; public decimal RevenueM { get; set; } }
    /// <summary>Günlük zamanında kalkış oranı (veritabanı tablosu).</summary>
    public sealed class DailyOtp { public DateTime Day { get; set; } public double Value { get; set; } }
    /// <summary>Kullanıcı şifre özeti (PBKDF2-SHA256, 120.000 tur). Düz şifre hiçbir yerde saklanmaz.</summary>
    public sealed class Credential
    {
        public string UserId { get; set; } = "";
        public string Hash { get; set; } = "";
        public string Salt { get; set; } = "";
        public int Iterations { get; set; } = 120_000;
        public DateTime ChangedAt { get; set; }
    }

    /// <summary>Doğrulama uygulaması eşleştirmesi. Gizli anahtar Windows DPAPI ile şifrelenir, kurtarma kodları özet olarak tutulur.</summary>
    public sealed class TwoFactorLink
    {
        public string UserId { get; set; } = "";
        public string Secret { get; set; } = "";
        public string Recovery { get; set; } = "";
        public long LastStep { get; set; }
        public DateTime LinkedAt { get; set; }
    }

    /// <summary>Online check-in kaydı (yolcu başına bir satır). Belge numarasının yalnız son dört hanesi saklanır.</summary>
    public sealed class CheckInRecord
    {
        public string Pnr { get; set; } = "";
        public string FlightNo { get; set; } = "";
        public int PassengerNo { get; set; }
        public string Name { get; set; } = "";
        public string Document { get; set; } = "";
        public string Seat { get; set; } = "";
        public int BagCount { get; set; }
        public int ExtraKg { get; set; }
        public string Assistance { get; set; } = "";
        public bool SafetyAccepted { get; set; }
        public string Status { get; set; } = "";
        public DateTime UpdatedAt { get; set; }
    }

    /// <summary>
    /// MSSQL üzerinde çalışan veri servisi. Açılışta tüm tablolar belleğe yüklenir; ekranlar bu listeleri okur,
    /// değişiklikler <see cref="Insert"/>, <see cref="Update"/>, <see cref="Delete"/> ile anında veritabanına yazılır
    /// ve denetim kaydına işlenir. İlk çalıştırmada tablolar oluşturulur ve örnek veriyle doldurulur.
    /// </summary>
    public sealed class DbErpDataService : IErpDataService, FiratERP.Core.Logic.ITwoFactorStore
    {
        public const string DemoPassword = "Firat2026!";

        private readonly Db _db;
        private readonly SampleErpDataService _sample = new();
        private readonly Dictionary<Type, IList> _sets = new();
        public string CurrentUser { get; set; } = "sistem";
        public Db Database => _db;
        public event Action<Type>? Changed;

        /// <summary>Veritabanına yazılan tüm model tipleri.</summary>
        public static readonly Type[] EntityTypes =
        {
            typeof(AppUser), typeof(Credential), typeof(RoleDef), typeof(PermissionRow), typeof(AuditEntry),
            typeof(Flight), typeof(LiveFlight), typeof(Airport), typeof(Alert), typeof(Notam), typeof(WinterAirportStatus), typeof(DeicingJob),
            typeof(ShiftItem), typeof(TurnaroundTask), typeof(ActiveTurnaround), typeof(Equipment), typeof(DailyOtp),
            typeof(Aircraft), typeof(WorkOrderStep), typeof(SafetyReport),
            typeof(CrewMember), typeof(CrewDuty), typeof(Employee), typeof(LeaveRequest),
            typeof(Booking), typeof(CostCenter), typeof(MonthlyFinance), typeof(ChannelRevenue), typeof(ReportDef), typeof(Approval), typeof(AppNotification),
            typeof(PassengerTrip), typeof(Destination), typeof(MilesActivity), typeof(ActionItem),
            typeof(TwoFactorLink), typeof(CheckInRecord),
        };

        public DbErpDataService(Db db, Action<string>? progress = null)
        {
            _db = db;
            foreach (var t in EntityTypes)
            {
                progress?.Invoke(t.Name);
                // Örnek veri yalnızca tablo ilk kez oluşturulduğunda yazılır; kullanıcının boşalttığı tablo yeniden dolmaz.
                if (_db.EnsureTable(t)) _db.Seed(SeedFor(t));
                _sets[t] = _db.Load(t);
            }
            Traffic = new FiratERP.Core.Logic.LiveTraffic(this); _sets[typeof(LiveFlight)] = Traffic.Airborne; // canlı uçuşlar tablodan değil simülasyondan gelir
            ExtendNetwork(); Traffic.Update(true); Changed += t => { if (t == typeof(Flight) || t == typeof(Aircraft)) { Traffic.Invalidate(); Traffic.Update(true); } };
        }

        public FiratERP.Core.Logic.LiveTraffic Traffic { get; }

        /// <summary>Uçuş ağındaki tüm şehirler için eksik destinasyon ve meydan kayıtlarını, tarifeyi uçuracak filoyu ekler (bir kez).</summary>
        private void ExtendNetwork()
        {
            void Add<T>(T o) where T : class { _db.Insert(o); Set<T>().Add(o); }
            foreach (var d in _sample.Destinations) if (!Set<Destination>().Any(x => x.Subtitle.EndsWith(d.Subtitle[^3..]))) Add(d);
            if (!Set<Aircraft>().Any(a => a.Registration.StartsWith("TC-YA"))) foreach (var a in SampleErpDataService.MoreFleet()) { a.HealthScore = FiratERP.Core.Logic.AircraftHealth.Score(a); Add(a); }
            var icao = new Dictionary<string, string> { ["NAV"] = "LTAZ", ["ADF"] = "LTCP", ["DIY"] = "LTCC", ["GZT"] = "LTAJ", ["KSY"] = "LTCF", ["SZF"] = "LTFH", ["FRA"] = "EDDF", ["CDG"] = "LFPG", ["AMS"] = "EHAM", ["FCO"] = "LIRF", ["BCN"] = "LEBL" };
            foreach (var (k, v) in icao) if (!Set<Airport>().Any(a => a.Iata == k) && FiratERP.Core.Logic.Network.Cities[k] is { } c) Add(new Airport { Icao = v, Iata = k, Name = c.Name, City = c.Name, TimeZone = c.Domestic ? "UTC+3" : "UTC+1", Category = "Destinasyon", Lat = c.Lat, Lon = c.Lon });
        }

        /// <summary>İlk sürümden kalan [FİYAT] / [TUTAR] yer tutucularını örnek değerlerle doldurur (yalnız yer tutucu olan satırlar).</summary>
        public void FillPlaceholders(Func<string, decimal> fare)
        {
            var tr = new System.Globalization.CultureInfo("tr-TR");
            foreach (var d in Set<Destination>().Where(d => d.PriceText.Contains('['))) { var c = d.Subtitle.Length >= 3 ? d.Subtitle[^3..] : ""; var f = fare(c); d.PriceText = f > 0 ? "₺" + f.ToString("N0", tr) : "—"; _db.Update(d); }
            // İlk sürüm her role aynı yetkileri yazmıştı; hiç değiştirilmemiş roller kendi varsayılanına çekilir.
            var tpl = _sample.PermissionsFor("OCC operatörü").Select(Sig).ToList();
            foreach (var g in Set<PermissionRow>().GroupBy(p => p.Role).Where(g => g.Key != "OCC operatörü" && g.Select(Sig).SequenceEqual(tpl)).ToList())
                foreach (var r in g.ToList()) { DefaultPermission(r); _db.Update(r); }
            foreach (var a in Set<Approval>().Where(a => a.Amount.Contains('['))) { a.Amount = "teklif bekleniyor"; _db.Update(a); }
        }

        private static string Sig(PermissionRow r) => string.Join("|", r.Module, r.View, r.Create, r.Edit, r.Approve, r.Export);

        /// <summary>Rolün örnek varsayılan yetkileri: kendi modülünde tam, ilgili modüllerde görüntüleme.</summary>
        private static void DefaultPermission(PermissionRow r)
        {
            string[] all = { "Günlük uçuş planı", "Canlı uçuş takibi", "Kriz simülatörü", "Filo ve bakım", "Ekip roster", "Rezervasyonlar", "Finans", "Kullanıcı ve yetkiler" };
            (string[] full, string[] view, bool approve) = r.Role switch
            {
                "Sistem yöneticisi" => (all, all, true), "Vardiya amiri" => (new[] { all[0], all[1], all[2] }, new[] { all[3], all[4], all[5] }, true), "MRO planlama" => (new[] { all[3] }, new[] { all[0], all[1] }, false),
                "Ekip planlama" => (new[] { all[4] }, new[] { all[0], all[1] }, false), "Satış temsilcisi" => (new[] { all[5] }, new[] { all[0] }, false), "Finans uzmanı" => (new[] { all[6] }, new[] { all[5] }, true),
                "Emniyet uzmanı" => (Array.Empty<string>(), new[] { all[0], all[1], all[3] }, false), _ => (Array.Empty<string>(), Array.Empty<string>(), false),
            };
            bool f = full.Contains(r.Module), v = f || view.Contains(r.Module);
            r.View = v ? "✓" : "—"; r.Create = r.Edit = f ? "✓" : "—"; r.Approve = f && approve ? "✓" : f ? "Kısıtlı" : "—"; r.Export = f ? "✓" : v ? "Kısıtlı" : "—";
        }

        // ------------------------------------------------------------------ başlangıç verisi
        private IEnumerable SeedFor(Type t)
        {
            var s = _sample;
            if (t == typeof(AppUser)) return s.Users;
            if (t == typeof(Credential)) return s.Users.Select(u => HashPassword(u.Id, DemoPassword));
            if (t == typeof(RoleDef)) return s.Roles;
            if (t == typeof(PermissionRow)) return s.Roles.SelectMany(r => s.PermissionsFor(r.Name).Select(p => { p.Role = r.Name; return p; }));
            if (t == typeof(AuditEntry)) return s.AuditLog;
            if (t == typeof(Flight)) return s.DailyFlights;
            if (t == typeof(LiveFlight)) return s.LiveFlights;
            if (t == typeof(Airport)) return s.Airports;
            if (t == typeof(Alert)) return s.Alerts;
            if (t == typeof(Notam)) return s.Notams;
            if (t == typeof(WinterAirportStatus)) return s.WinterStatus;
            if (t == typeof(DeicingJob)) return s.DeicingQueue;
            if (t == typeof(ShiftItem)) return s.ShiftItems;
            if (t == typeof(TurnaroundTask)) return s.TurnaroundTasks;
            if (t == typeof(ActiveTurnaround)) return s.ActiveTurnarounds;
            if (t == typeof(Equipment)) return s.GroundEquipment;
            if (t == typeof(DailyOtp)) return s.OtpLast14Days.Select((v, i) => new DailyOtp { Day = s.OperationClock.Date.AddDays(i - s.OtpLast14Days.Count + 1), Value = v });
            if (t == typeof(Aircraft)) return s.Fleet;
            if (t == typeof(WorkOrderStep)) return s.AogSteps;
            if (t == typeof(SafetyReport)) return s.SafetyReports;
            if (t == typeof(CrewMember)) return s.Crew;
            if (t == typeof(CrewDuty)) return s.CrewDuties;
            if (t == typeof(Employee)) return s.Employees;
            if (t == typeof(LeaveRequest)) return s.LeaveRequests;
            if (t == typeof(Booking)) return s.Bookings;
            if (t == typeof(CostCenter)) return s.CostCenters;
            if (t == typeof(MonthlyFinance)) return s.MonthlyFinance;
            if (t == typeof(ChannelRevenue)) return s.RevenueByChannel.Select(r => new ChannelRevenue { Channel = r.Channel, RevenueM = r.RevenueM });
            if (t == typeof(ReportDef)) return s.Reports;
            if (t == typeof(Approval)) return s.Approvals;
            if (t == typeof(AppNotification)) return s.Notifications;
            if (t == typeof(PassengerTrip)) return s.Users.Where(u => !u.IsStaff).SelectMany(u => s.TripsFor(u.Id).Select(x => { x.UserId = u.Id; return x; }));
            if (t == typeof(Destination)) return s.Destinations;
            if (t == typeof(MilesActivity)) return s.Users.Where(u => !u.IsStaff).SelectMany(u => s.MilesActivityFor(u.Id).Select(x => { x.UserId = u.Id; return x; }));
            return Array.Empty<object>();
        }

        // ------------------------------------------------------------------ şifreler
        public static Credential HashPassword(string userId, string password)
        {
            var salt = RandomNumberGenerator.GetBytes(16);
            var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 120_000, HashAlgorithmName.SHA256, 32);
            return new Credential { UserId = userId, Salt = Convert.ToBase64String(salt), Hash = Convert.ToBase64String(hash), ChangedAt = DateTime.Now };
        }

        public bool VerifyPassword(string userId, string password)
        {
            var c = Set<Credential>().FirstOrDefault(x => string.Equals(x.UserId, userId, StringComparison.OrdinalIgnoreCase));
            if (c == null) return false;
            var hash = Rfc2898DeriveBytes.Pbkdf2(password, Convert.FromBase64String(c.Salt), c.Iterations, HashAlgorithmName.SHA256, 32);
            var ok = CryptographicOperations.FixedTimeEquals(hash, Convert.FromBase64String(c.Hash));
            Audit(userId, ok ? "Oturum açma" : "Hatalı şifre", "Kimlik doğrulama", ok ? "Başarılı" : "Reddedildi");
            return ok;
        }

        public void SetPassword(string userId, string password)
        {
            var list = Set<Credential>();
            var old = list.FirstOrDefault(x => string.Equals(x.UserId, userId, StringComparison.OrdinalIgnoreCase));
            var n = HashPassword(userId, password);
            if (old != null) { old.Hash = n.Hash; old.Salt = n.Salt; old.ChangedAt = n.ChangedAt; _db.Update(old); }
            else { _db.Insert(n); list.Add(n); }
            Audit(CurrentUser, "Şifre belirlendi", userId, "Başarılı");
        }

        // ------------------------------------------------------------------ doğrulama uygulaması (Microsoft Authenticator)
        private static readonly byte[] Entropy = System.Text.Encoding.UTF8.GetBytes("FiratERP.TwoFactor.v1");
        private TwoFactorLink? Link(string userId) => Set<TwoFactorLink>().FirstOrDefault(x => string.Equals(x.UserId, userId, StringComparison.OrdinalIgnoreCase));
        private static string RecoveryHash(string userId, string code) => Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(new string(code.ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray()), System.Text.Encoding.UTF8.GetBytes("FiratERP.kurtarma." + userId.ToLowerInvariant()), 50_000, HashAlgorithmName.SHA256, 24));
        public bool IsEnrolled(string userId) => Link(userId) != null;
        public string? SecretOf(string userId)
        {
            if (Link(userId) is not { } l) return null;
            try { return System.Text.Encoding.ASCII.GetString(ProtectedData.Unprotect(Convert.FromBase64String(l.Secret), Entropy, DataProtectionScope.LocalMachine)); }
            catch (CryptographicException) { return null; } // kayıt başka bir bilgisayarda oluşturulmuş; kurtarma kodu veya yöneticinin sıfırlaması gerekir
        }
        public long LastStepOf(string userId) => Link(userId)?.LastStep ?? 0;
        public void SaveLastStep(string userId, long step) { if (Link(userId) is not { } l) return; l.LastStep = step; _db.Update(l); Audit(userId, "Authenticator doğrulaması", "Kimlik doğrulama", "Başarılı"); }
        public void Enroll(string userId, string secret, long step, IReadOnlyList<string> recoveryCodes)
        {
            Unlink(userId); var l = new TwoFactorLink { UserId = userId, Secret = Convert.ToBase64String(ProtectedData.Protect(System.Text.Encoding.ASCII.GetBytes(secret), Entropy, DataProtectionScope.LocalMachine)), Recovery = string.Join(";", recoveryCodes.Select(c => RecoveryHash(userId, c))), LastStep = step, LinkedAt = DateTime.Now };
            _db.Insert(l); Set<TwoFactorLink>().Add(l); Audit(userId, "Authenticator eşleştirildi", userId, "Başarılı");
        }
        public bool UseRecovery(string userId, string code)
        {
            if (Link(userId) is not { } l) return false; var all = l.Recovery.Split(';', StringSplitOptions.RemoveEmptyEntries).ToList(); if (!all.Remove(RecoveryHash(userId, code))) { Audit(userId, "Hatalı kurtarma kodu", "Kimlik doğrulama", "Reddedildi"); return false; }
            l.Recovery = string.Join(";", all); _db.Update(l); Audit(userId, "Kurtarma koduyla giriş", $"{all.Count} kod kaldı", "Başarılı"); return true;
        }
        /// <summary>Eşleştirmeyi kaldırır; kullanıcı bir sonraki girişte yeni QR kod okutur.</summary>
        public bool Unlink(string userId) { if (Link(userId) is not { } l) return false; _db.Delete(l); Set<TwoFactorLink>().Remove(l); Audit(CurrentUser, "Authenticator eşleştirmesi kaldırıldı", userId, "Başarılı"); return true; }

        // ------------------------------------------------------------------ yazma
        public List<T> Set<T>() => (List<T>)_sets[typeof(T)];
        public IList Set(Type t) => _sets[t];

        public void Insert(object o, string? recordLabel = null)
        {
            _db.Insert(o);
            _sets[o.GetType()].Add(o);
            Audit(CurrentUser, "Kayıt oluşturdu", $"{Label(o.GetType())} · {recordLabel ?? Describe(o)}", "Başarılı");
            Changed?.Invoke(o.GetType());
        }

        public void Update(object o, string? recordLabel = null)
        {
            _db.Update(o);
            Audit(CurrentUser, "Kaydı güncelledi", $"{Label(o.GetType())} · {recordLabel ?? Describe(o)}", "Başarılı");
            Changed?.Invoke(o.GetType());
        }

        public void Delete(object o, string? recordLabel = null)
        {
            _db.Delete(o);
            _sets[o.GetType()].Remove(o);
            Audit(CurrentUser, "Kaydı sildi", $"{Label(o.GetType())} · {recordLabel ?? Describe(o)}", "Başarılı");
            Changed?.Invoke(o.GetType());
        }

        public void Reload(Type t) { _sets[t] = _db.Load(t); Changed?.Invoke(t); }

        public void Audit(string user, string action, string record, string result)
        {
            var e = new AuditEntry { Time = DateTime.Now, User = user, Action = action, Record = record, Client = Environment.MachineName, Result = result };
            try { _db.Insert(e); _sets[typeof(AuditEntry)].Insert(0, e); } catch { }
        }

        public static string Describe(object o)
        {
            foreach (var n in new[] { "FlightNo", "Pnr", "Registration", "Sicil", "No", "Id", "Code", "Name", "Title", "Icao" })
            {
                var p = o.GetType().GetProperty(n);
                if (p != null && p.GetValue(o) is object v && v.ToString() is string s && s.Length > 0) return s;
            }
            return o.GetType().Name;
        }

        public static string Label(Type t) => t.Name switch
        {
            "Flight" => "Sefer", "LiveFlight" => "Canlı uçuş", "Aircraft" => "Uçak", "Booking" => "Rezervasyon", "Employee" => "Personel",
            "SafetyReport" => "Emniyet raporu", "Notam" => "NOTAM", "Airport" => "Meydan", "DeicingJob" => "Buzlanma işi", "ShiftItem" => "Vardiya maddesi",
            "ActiveTurnaround" => "Turnaround", "CostCenter" => "Maliyet merkezi", "CrewDuty" => "Ekip görevi", "CrewMember" => "Ekip üyesi",
            "AppUser" => "Kullanıcı", "TwoFactorLink" => "Authenticator eşleştirmesi", "CheckInRecord" => "Check-in kaydı", "RoleDef" => "Rol", "PermissionRow" => "Yetki", "ReportDef" => "Rapor", "PassengerTrip" => "Seyahat",
            "LeaveRequest" => "İzin talebi", "ActionItem" => "İş kaydı", "Approval" => "Onay", "Equipment" => "Ekipman", "Alert" => "Uyarı", "WorkOrderStep" => "İş emri adımı", "Destination" => "Destinasyon", "AppNotification" => "Bildirim", "MilesActivity" => "Mil hareketi", _ => t.Name
        };

        // ------------------------------------------------------------------ IErpDataService
        public DateTime OperationClock => DateTime.Now;
        public IReadOnlyList<AppUser> Users => Set<AppUser>();
        public IReadOnlyList<RoleDef> Roles => Set<RoleDef>();
        public IReadOnlyList<PermissionRow> PermissionsFor(string role) => Set<PermissionRow>().Where(p => p.Role == role).ToList();
        public IReadOnlyList<AuditEntry> AuditLog => Set<AuditEntry>().OrderByDescending(a => a.Time).ToList();
        public IReadOnlyList<Flight> DailyFlights => Set<Flight>();
        public IReadOnlyList<LiveFlight> LiveFlights { get { Traffic.Update(false); return Traffic.Airborne; } }
        public IReadOnlyList<Airport> Airports => Set<Airport>();
        public IReadOnlyList<Alert> Alerts => Set<Alert>();
        public IReadOnlyList<Notam> Notams => Set<Notam>();
        public IReadOnlyList<WinterAirportStatus> WinterStatus => Set<WinterAirportStatus>();
        public IReadOnlyList<DeicingJob> DeicingQueue => Set<DeicingJob>();
        public IReadOnlyList<ShiftItem> ShiftItems => Set<ShiftItem>();
        public IReadOnlyList<TurnaroundTask> TurnaroundTasks => Set<TurnaroundTask>();
        public IReadOnlyList<ActiveTurnaround> ActiveTurnarounds => Set<ActiveTurnaround>();
        public IReadOnlyList<Equipment> GroundEquipment => Set<Equipment>();
        public IReadOnlyList<double> OtpLast14Days => Set<DailyOtp>().OrderBy(d => d.Day).Select(d => d.Value).ToList();
        public IReadOnlyList<Aircraft> Fleet => Set<Aircraft>();
        public IReadOnlyList<WorkOrderStep> AogSteps => Set<WorkOrderStep>();
        public IReadOnlyList<SafetyReport> SafetyReports => Set<SafetyReport>();
        public IReadOnlyList<CrewMember> Crew => Set<CrewMember>();
        public IReadOnlyList<CrewDuty> CrewDuties => Set<CrewDuty>();
        public IReadOnlyList<Employee> Employees => Set<Employee>();
        public IReadOnlyList<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
        public IReadOnlyList<Booking> Bookings => Set<Booking>();
        public IReadOnlyList<CostCenter> CostCenters => Set<CostCenter>();
        public IReadOnlyList<MonthlyFinance> MonthlyFinance => Set<MonthlyFinance>();
        public IReadOnlyList<(string Channel, decimal RevenueM)> RevenueByChannel => Set<ChannelRevenue>().Select(c => (c.Channel, c.RevenueM)).ToList();
        public IReadOnlyList<ReportDef> Reports => Set<ReportDef>();
        public IReadOnlyList<Approval> Approvals => Set<Approval>();
        public IReadOnlyList<AppNotification> Notifications => Set<AppNotification>();
        public IReadOnlyList<PassengerTrip> TripsFor(string userId) => Set<PassengerTrip>().Where(t => string.Equals(t.UserId, userId, StringComparison.OrdinalIgnoreCase)).OrderBy(t => t.Departure).ToList();
        public IReadOnlyList<Destination> Destinations => Set<Destination>();
        public IReadOnlyList<MilesActivity> MilesActivityFor(string userId) => Set<MilesActivity>().Where(t => string.Equals(t.UserId, userId, StringComparison.OrdinalIgnoreCase)).OrderByDescending(t => t.Date).ToList();
    }
}
