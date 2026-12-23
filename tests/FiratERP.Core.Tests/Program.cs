using System;
using System.Linq;
using FiratERP.Core.Logic;
using FiratERP.Core.Models;
using FiratERP.Core.Services;

// Bağımlılıksız mini test koşucusu: `dotnet run --project tests/FiratERP.Core.Tests`
int failed = 0, passed = 0;
void Check(string name, bool ok)
{
    if (ok) { passed++; Console.WriteLine($"  ✓ {name}"); }
    else { failed++; Console.WriteLine($"  ✗ {name}"); }
}

var data = new SampleErpDataService();
Console.WriteLine("Hesap tanıma");
Check("e-posta", AccountDetector.Detect("elif@ornek.com") == AccountKind.Email);
Check("Fırat Miles", AccountDetector.Detect("FM123456") == AccountKind.Miles);
Check("sicil", AccountDetector.Detect("10482") == AccountKind.Staff);
Check("tanınmayan", AccountDetector.Detect("abc") == AccountKind.Unknown);
Check("boş", AccountDetector.Detect("  ") == AccountKind.None);

Console.WriteLine("Giriş");
var auth = new AuthService(data);
var staff = auth.SignIn("10482", "x");
Check("personel girişi başarılı ve 2FA istiyor", staff.Success && staff.NeedsTwoFactor && staff.User!.IsStaff);
var pax = auth.SignIn("FM20486631", "x");
Check("yolcu girişi başarılı, 2FA yok", pax.Success && !pax.NeedsTwoFactor && !pax.User!.IsStaff);
Check("şifresiz giriş reddedilir", !auth.SignIn("10482", "").Success);
Check("2FA kodu 6 hane", auth.VerifyTwoFactor("123456") && !auth.VerifyTwoFactor("12a"));

Console.WriteLine("Doğrulama uygulaması (RFC 6238 test değerleri)");
var rfc = System.Text.Encoding.ASCII.GetBytes("12345678901234567890");
foreach (var (sn, kod) in new[] { (59L, "94287082"), (1111111109L, "07081804"), (1111111111L, "14050471"), (1234567890L, "89005924"), (2000000000L, "69279037"), (20000000000L, "65353130") })
    Check($"TOTP t={sn}", Totp.Code(rfc, sn / 30, 8) == kod);
Check("Base32 gidiş dönüş", Totp.ToBase32(rfc) == "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ" && Totp.FromBase32("GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ").SequenceEqual(rfc));
var gizli = Totp.NewSecret(); var an = new DateTime(2026, 12, 23, 9, 0, 10, DateTimeKind.Utc); var kodu = Totp.Code(Totp.FromBase32(gizli), Totp.StepOf(an));
Check("doğru kod kabul, kullanılmış kod ret", Totp.Verify(gizli, kodu, an, 0) is { } adim && Totp.Verify(gizli, kodu, an, adim) == null);
Check("eski kod ret", Totp.Verify(gizli, kodu, an.AddMinutes(2), 0) == null);

Console.WriteLine("Rötar maliyeti");
var xy2231 = data.DailyFlights.First(f => f.FlightNo == "XY 2231");
var cost = DelayCost.Calculate(xy2231);
Console.WriteLine($"    XY 2231 toplam: ₺{cost.Total:N0}");
Check("45 dk rötarda yolcu hakları maliyeti yok", cost.PassengerRights == 0);
Check("toplam pozitif", cost.Total > 0);

Console.WriteLine("Uçak sağlık skoru");
foreach (var a in data.Fleet) Console.WriteLine($"    {a.Registration}: {a.HealthScore} ({AircraftHealth.Band(a.HealthScore)})");
Check("TC-XYF yüksek risk", AircraftHealth.Band(data.Fleet.First(a => a.Registration == "TC-XYF").HealthScore) == "Yüksek risk");
Check("TC-XYL iyi", AircraftHealth.Band(data.Fleet.First(a => a.Registration == "TC-XYL").HealthScore) == "İyi");

Console.WriteLine("Emniyet riski");
Check("3×4 kabul edilemez", SafetyRisk.Classify(3, 4) == "Kabul edilemez");
Check("3×1 kabul edilebilir", SafetyRisk.Classify(3, 1) == "Kabul edilebilir");

Console.WriteLine("Kriz simülatörü");
var sc = new CrisisScenario { Airport = "TZX", StartLocal = data.OperationClock.Date.AddHours(20), DurationHours = 3 };
var impact = CrisisSimulator.Simulate(sc, data.DailyFlights, data.Crew);
Console.WriteLine($"    etkilenen sefer {impact.AffectedFlights.Count}, yolcu {impact.PassengersAffected}, önerilen plan {impact.Plans.First(p => p.Recommended).Code}");
Check("etkilenen sefer var", impact.AffectedFlights.Count >= 3);
Check("3 plan üretildi, biri önerilen", impact.Plans.Count == 3 && impact.Plans.Count(p => p.Recommended) == 1);
Check("önerilen plan B", impact.Plans.Single(p => p.Recommended).Code == "B");

Console.WriteLine("Asistan");
var pa = new AssistantEngine(AssistantEngine.Mode.Passenger, data);
Check("yolcu: yolculuğu olmayana tarih değişikliği önermez", pa.Reply("uçuşumun tarihini değiştirmek istiyorum").Text.Contains("yaklaşan bir yolculuk görünmüyor"));
Check("yolcu: bagaj", pa.Reply("bagaj hakkım ne").Text.Contains("bagaj"));
var oa = new AssistantEngine(AssistantEngine.Mode.Operations, data);
var r = oa.Reply("Yarın kar nedeniyle riskli seferler hangileri?");
Check("operasyon: kar cevabı kaynak gösterir", r.Sources.Count > 0 && r.Text.Contains("Trabzon"));
Check("operasyon: FTL", oa.Reply("FTL sınırına yakın ekipler").Text.Contains("Yalçın"));

Console.WriteLine("Veri bütünlüğü");
Check("her ekip görevinin ekip üyesi var", data.CrewDuties.All(d => data.Crew.Any(c => c.Id == d.CrewId)));
Check("görev bitişi başlangıçtan sonra", data.CrewDuties.All(d => d.End > d.Start));
Check("canlı uçuşlar uçuş ağının sınırlarında", data.LiveFlights.All(f => f.Lat is > 24 and < 62 && f.Lon is > -2 and < 57));
Check("uçuş profili: fiziksel sınırlar içinde", data.LiveFlights.All(f => f.AltitudeFt is >= 0 and <= 41000 && f.GroundSpeedKt is >= 0 and <= 620 && f.Progress is >= 0 and <= 1));

Console.WriteLine("Satış kuralı");
var now = new DateTime(2026, 12, 22, 12, 0, 0);
string? Satis(string to, int dakika, int koltuk = 20, bool iptal = false) => SalesRules.Closed("IST", to, now.AddMinutes(dakika), now.AddMinutes(dakika + 120), koltuk, 1, now, iptal);
Check("uçuştaki sefere bilet satılmaz", Satis("VAN", -30) == "Uçuşta");
Check("tamamlanan sefere bilet satılmaz", Satis("VAN", -300) == "Uçuş tamamlandı");
Check("yurt içinde kalkışa 60 dakika kala kapanır", Satis("VAN", 60) == "Satış kapandı" && Satis("VAN", 61) == null);
Check("yurt dışında kalkışa 90 dakika kala kapanır", Satis("LHR", 90) == "Satış kapandı" && Satis("LHR", 91) == null);
Check("dolu ve iptal seferler kapalıdır", Satis("VAN", 600, 0) == "Dolu" && Satis("VAN", 600, 20, true) == "İptal edildi");

Console.WriteLine($"\n{passed} başarılı, {failed} başarısız");
return failed == 0 ? 0 : 1;
