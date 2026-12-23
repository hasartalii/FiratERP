using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using FiratERP.Core.Models;

namespace FiratERP.Core.Logic
{
    /// <summary>Tek giriş ekranındaki kimlik alanını yazarken tanır.</summary>
    public static class AccountDetector
    {
        private static readonly Regex Miles = new(@"^fm\s?\d{3,}$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex Staff = new(@"^\d{5}$", RegexOptions.Compiled);

        public static AccountKind Detect(string? input)
        {
            var s = (input ?? "").Trim();
            if (s.Length == 0) return AccountKind.None;
            if (s.Contains('@')) return AccountKind.Email;
            if (Miles.IsMatch(s)) return AccountKind.Miles;
            if (Staff.IsMatch(s)) return AccountKind.Staff;
            return AccountKind.Unknown;
        }

        public static string Hint(AccountKind kind) => kind switch
        {
            AccountKind.Email => "E-posta ile giriş · yolcu hesabı",
            AccountKind.Miles => "Fırat Miles üyesi olarak tanındı",
            AccountKind.Staff => "Personel hesabı · girişten sonra iki adımlı doğrulama istenecek",
            AccountKind.Unknown => "Biçim tanınmadı · e-posta, FM numarası veya 5 haneli sicil girin",
            _ => "E-posta, FM ile başlayan Fırat Miles numarası veya 5 haneli sicil no",
        };
    }

    public sealed class LoginResult
    {
        public bool Success { get; init; }
        public string? Error { get; init; }
        public AppUser? User { get; init; }
        public bool NeedsTwoFactor { get; init; }
    }

    /// <summary>
    /// Örnek kimlik doğrulama. Gerçek sistemde personel için Entra ID / Active Directory,
    /// yolcular için Fırat Miles kimlik servisi kullanılmalıdır. Şifreler burada doğrulanmaz.
    /// </summary>
    public sealed class AuthService
    {
        private readonly Services.IErpDataService _data;
        private readonly Func<string, string, bool>? _verifyPassword;
        private readonly ITwoFactorStore? _store;
        private AppUser? _pendingUser;
        private string? _newSecret;
        private int _failedCodes;
        private int _failedAttempts;

        /// <param name="verifyPassword">Verilirse şifre bu fonksiyonla (veritabanındaki özetle) doğrulanır ve yalnızca kayıtlı kullanıcılar girebilir.
        /// Verilmezse örnek veri modu: şifre kontrol edilmez.</param>
        public AuthService(Services.IErpDataService data, Func<string, string, bool>? verifyPassword = null, ITwoFactorStore? store = null)
        {
            _store = store;
            _data = data;
            _verifyPassword = verifyPassword;
        }

        public bool StrictMode => _verifyPassword != null;

        public LoginResult SignIn(string identifier, string password)
        {
            var kind = AccountDetector.Detect(identifier);
            if (kind is AccountKind.None or AccountKind.Unknown)
                return new LoginResult { Error = AccountDetector.Hint(kind == AccountKind.None ? AccountKind.Unknown : kind) };
            if (string.IsNullOrWhiteSpace(password))
                return new LoginResult { Error = "Şifrenizi girin." };
            if (_failedAttempts >= 5)
                return new LoginResult { Error = "Çok sayıda hatalı deneme yapıldı. Lütfen birkaç dakika sonra tekrar deneyin." };

            var id = identifier.Trim().Replace(" ", "");
            var user = _data.Users.FirstOrDefault(u => string.Equals(u.Id, id, StringComparison.OrdinalIgnoreCase)
                                                    || string.Equals(u.MilesNumber, id, StringComparison.OrdinalIgnoreCase));
            if (_verifyPassword != null)
            {
                if (user == null || !_verifyPassword(user.Id, password))
                {
                    _failedAttempts++;
                    return new LoginResult { Error = "Kimlik bilgisi veya şifre hatalı." };
                }
            }
            else if (user == null)
            {
                // Örnek veri modu: geçerli biçimdeki kimlikler için demo kullanıcı üretilir.
                user = kind == AccountKind.Staff
                    ? new AppUser { Id = id, FullName = $"Personel {id}", Initials = "PR", Role = UserRole.OccOperator, RoleTitle = "OCC · Operasyon", RequiresTwoFactor = true }
                    : new AppUser { Id = id, FullName = "Fırat Miles üyesi", Initials = "FM", Role = UserRole.Passenger, RoleTitle = "Fırat Miles Classic", MilesTier = "Classic" };
            }
            _failedAttempts = 0;
            _pendingUser = user.RequiresTwoFactor ? user : null; _newSecret = null; _failedCodes = 0;
            return new LoginResult { Success = true, User = user, NeedsTwoFactor = user.RequiresTwoFactor };
        }

        // ------------------------------------------------------------------ doğrulama uygulaması (Microsoft Authenticator)
        public const string Issuer = "Firat Hava Yollari";
        public const int MaxCodeAttempts = 5;
        /// <summary>Çok sayıda hatalı kod girildi; şifreyle yeniden giriş gerekir.</summary>
        public bool CodeLocked => _failedCodes >= MaxCodeAttempts;
        /// <summary>Şifresi doğrulanan personelin henüz eşleştirilmiş doğrulama uygulaması yok.</summary>
        public bool NeedsEnrollment => StrictMode && _pendingUser != null && _store != null && !_store.IsEnrolled(_pendingUser.Id);

        /// <summary>Eşleştirme için gizli anahtarı ve QR içeriğini üretir. Kod onaylanana kadar hiçbir yere kaydedilmez.</summary>
        public (string Secret, string Uri) BeginEnrollment()
        {
            if (_pendingUser == null) throw new InvalidOperationException("Önce şifreyle giriş yapın.");
            _newSecret ??= Totp.NewSecret(); return (_newSecret, Totp.Uri(Issuer, _pendingUser.Id, _newSecret));
        }

        /// <summary>Uygulamadaki ilk kodu doğrular, eşleştirmeyi kaydeder ve tek kullanımlık kurtarma kodlarını döner. Kod yanlışsa null.</summary>
        public IReadOnlyList<string>? ConfirmEnrollment(string code)
        {
            if (_pendingUser == null || _newSecret == null || _store == null || CodeLocked) return null;
            if (Totp.Verify(_newSecret, code, DateTime.UtcNow, 0) is not { } step) { _failedCodes++; return null; }
            var codes = Enumerable.Range(0, 8).Select(_ => { var c = Totp.ToBase32(System.Security.Cryptography.RandomNumberGenerator.GetBytes(5)); return c[..4] + "-" + c[4..]; }).ToList();
            _store.Enroll(_pendingUser.Id, _newSecret, step, codes); _newSecret = null; _failedCodes = 0; return codes;
        }

        /// <summary>Doğrulama uygulamasındaki kodu veya tek kullanımlık kurtarma kodunu doğrular.</summary>
        public bool VerifyTwoFactor(string code)
        {
            code = (code ?? "").Trim();
            if (!StrictMode) return Regex.IsMatch(code, @"^\d{6}$"); // örnek veri modu: 6 haneli her kod
            if (_pendingUser == null || _store == null || CodeLocked || !_store.IsEnrolled(_pendingUser.Id)) return false;
            if (_store.SecretOf(_pendingUser.Id) is { } secret && Totp.Verify(secret, code, DateTime.UtcNow, _store.LastStepOf(_pendingUser.Id)) is { } step) { _store.SaveLastStep(_pendingUser.Id, step); _failedCodes = 0; return true; }
            if (code.Length >= 8 && _store.UseRecovery(_pendingUser.Id, code)) { _failedCodes = 0; return true; }
            _failedCodes++; return false;
        }
    }

    /// <summary>Rötarın anlık maliyet tahmini (örnek katsayılar; gerçek tarifelerle değiştirilmeli).</summary>
    public static class DelayCost
    {
        public sealed record Breakdown(decimal MissedConnections, decimal CrewOvertime, decimal GroundHandling, decimal ExtraFuel, decimal PassengerRights)
        {
            public decimal Total => MissedConnections + CrewOvertime + GroundHandling + ExtraFuel + PassengerRights;
        }

        public const decimal RebookCostPerPassenger = 5350m;
        public const decimal CrewCostPerMinute = 175m;
        public const decimal GroundCostPerMinute = 113m;
        public const decimal FuelCostPerMinute = 93m;
        public const decimal CateringPerPassenger = 160m;

        /// <summary>Yolcu hakları: kısa mesafede 2 saati aşan rötarda ikram yükümlülüğü başlar.</summary>
        public static Breakdown Calculate(Flight f)
        {
            var mins = Math.Max(0, f.DelayMinutes);
            var rights = mins >= 120 ? f.Pax * CateringPerPassenger : 0m;
            return new Breakdown(f.MissedConnections * RebookCostPerPassenger, mins * CrewCostPerMinute, mins * GroundCostPerMinute, mins * FuelCostPerMinute, rights);
        }

        public static decimal IfExceedsTwoHours(Flight f) => f.Pax * CateringPerPassenger;
    }

    /// <summary>0–100 uçak sağlık skoru (kestirimci bakım göstergesi).</summary>
    public static class AircraftHealth
    {
        public static int Score(Aircraft a)
        {
            double s = 100;
            s -= a.RecurringDefects * 6;
            s -= a.DeferredItems * 6;
            s -= a.EgtMarginDrop;
            s -= Math.Max(0, a.LandingGearLifeUsedPercent - 60) / 5.0;
            if (a.Status == "AOG") s -= 2;
            return (int)Math.Round(Math.Clamp(s, 0, 100));
        }

        public static string Band(int score) => score >= 85 ? "İyi" : score >= 70 ? "İzlenmeli" : "Yüksek risk";

        public static IEnumerable<(string Factor, int Points)> Factors(Aircraft a)
        {
            if (a.RecurringDefects > 0) yield return ($"Tekrarlayan arıza ({a.RecurringDefects} kez)", -a.RecurringDefects * 6);
            if (a.DeferredItems > 0) yield return ($"Ertelenmiş arıza (MEL, {a.DeferredItems} kalem)", -a.DeferredItems * 6);
            if (a.EgtMarginDrop > 0) yield return ("Motor EGT marjı düşüşü", -(int)a.EgtMarginDrop);
            if (a.LandingGearLifeUsedPercent > 60) yield return ($"İniş takımı ömrü %{a.LandingGearLifeUsedPercent}", -(a.LandingGearLifeUsedPercent - 60) / 5);
        }
    }

    public static class SafetyRisk
    {
        /// <summary>5×5 risk matrisi: olasılık × şiddet.</summary>
        public static string Classify(int likelihood, int severity)
        {
            var s = likelihood * severity;
            return s >= 12 ? "Kabul edilemez" : s >= 6 ? "Tolere edilebilir" : "Kabul edilebilir";
        }
    }

    /// <summary>Uçuş süre limitleri (örnek eşikler).</summary>
    public static class Ftl
    {
        public const int Duty7DaysLimit = 60;
        public const int Flight28DaysLimit = 100;
        public const int FlightYearLimit = 900;
        public static bool NearLimit(CrewMember c) => c.Flight28Days >= 0.9 * Flight28DaysLimit || c.FlightYear >= 0.9 * FlightYearLimit || c.Duty7Days >= 0.9 * Duty7DaysLimit;
    }

    /// <summary>Kriz senaryosu simülatörü: meydan kapanmasının domino etkisi ve kurtarma planları.</summary>
    public static class CrisisSimulator
    {
        public static CrisisImpact Simulate(CrisisScenario sc, IEnumerable<Flight> flights, IEnumerable<CrewMember> crew)
        {
            var impact = new CrisisImpact();
            var from = sc.StartLocal;
            var to = sc.StartLocal.AddHours(sc.DurationHours);
            foreach (var f in flights.Where(f => f.From == sc.Airport || f.To == sc.Airport))
            {
                var t = f.Etd ?? f.Std;
                if (t >= from.AddHours(-1.5) && t <= to) impact.AffectedFlights.Add(f);
            }
            impact.AffectedAircraft.AddRange(impact.AffectedFlights.Select(f => f.Registration).Where(r => !string.IsNullOrEmpty(r)).Distinct());
            impact.PassengersAffected = impact.AffectedFlights.Sum(f => f.Pax);
            impact.MissedConnections = (int)Math.Round(impact.PassengersAffected * 0.115);
            impact.CrewAffected = impact.AffectedAircraft.Count * 2 + (sc.DurationHours >= 3 ? 2 : 0);
            impact.CrewFtlBreaches = sc.ConsiderFtl ? Math.Max(0, sc.DurationHours - 1) : 0;

            var pax = Math.Max(impact.PassengersAffected, 1);
            var a = new RecoveryPlan { Code = "A", Title = $"{AlternateFor(sc.Airport)}'ye yönlendir", Description = "Havadaki uçak yedek meydana iner, yolcular karayoluyla aktarılır",
                                       CostTry = 1_840_000m * sc.DurationHours / 3, AverageDelayMinutes = 220, PassengersAffected = (int)(pax * 0.32), CrewBreaches = 0, SatisfactionScore = 61 };
            var b = new RecoveryPlan { Code = "B", Title = "Seferleri kapanış sonrasına ertele", Description = "Yedek ekip devreye alınır, uçak rotasyonu yeniden dizilir",
                                       CostTry = 960_000m * sc.DurationHours / 3, AverageDelayMinutes = sc.DurationHours * 60 - 5, PassengersAffected = pax, CrewBreaches = 0, SatisfactionScore = 74 };
            var c = new RecoveryPlan { Code = "C", Title = "İptal et, ertesi sabah ek sefer", Description = "Ertesi sabah 2 ek sefer ve otel konaklaması",
                                       CostTry = 1_320_000m * sc.DurationHours / 3, AverageDelayMinutes = 615, PassengersAffected = pax, CrewBreaches = impact.CrewFtlBreaches, SatisfactionScore = 48 };
            impact.Plans.AddRange(new[] { a, b, c });
            Score(impact.Plans);
            return impact;
        }

        private static void Score(List<RecoveryPlan> plans)
        {
            // Maliyet %50, memnuniyet %35, ekip uyumu %15 ağırlıklı basit sıralama.
            var maxCost = plans.Max(p => p.CostTry);
            var best = plans.OrderByDescending(p => (double)(1 - p.CostTry / maxCost) * 50 + p.SatisfactionScore * 0.35 + (p.CrewBreaches == 0 ? 15 : 0)).First();
            best.Recommended = true;
        }

        public static string AlternateFor(string iata) => iata switch { "TZX" => "Erzurum", "VAN" => "Erzurum", "KSY" => "Erzurum", "ESB" => "İstanbul", _ => "Ankara" };
    }
}
