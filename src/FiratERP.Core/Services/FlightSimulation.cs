using System;
using System.Collections.Generic;
using System.Linq;
using FiratERP.Core.Models;
using FiratERP.Core.Services;

namespace FiratERP.Core.Logic
{
    /// <summary>Uçuş ağı: şehirler, hatlar ve günlük tarife. Satış ekranı ve canlı uçuş simülasyonu aynı tarifeyi kullanır.</summary>
    public static class Network
    {
        public sealed record City(string Iata, string Name, double Lat, double Lon, bool Domestic);
        public static readonly IReadOnlyDictionary<string, City> Cities = new[]
        {
            new City("IST", "İstanbul", 41.27, 28.75, true), new("SAW", "İstanbul", 40.90, 29.31, true), new("ESB", "Ankara", 40.13, 32.99, true), new("ADB", "İzmir", 38.29, 27.16, true),
            new("AYT", "Antalya", 36.90, 30.80, true), new("TZX", "Trabzon", 40.99, 39.79, true), new("VAN", "Van", 38.47, 43.33, true), new("ERZ", "Erzurum", 39.96, 41.17, true),
            new("NAV", "Nevşehir", 38.77, 34.53, true), new("ADF", "Adıyaman", 37.73, 38.47, true), new("DIY", "Diyarbakır", 37.89, 40.20, true), new("GZT", "Gaziantep", 36.95, 37.48, true),
            new("KSY", "Kars", 40.56, 43.12, true), new("SZF", "Samsun", 41.25, 36.57, true),
            new("LHR", "Londra", 51.47, -0.45, false), new("FRA", "Frankfurt", 50.04, 8.56, false), new("CDG", "Paris", 49.01, 2.55, false), new("DXB", "Dubai", 25.25, 55.36, false),
            new("AMS", "Amsterdam", 52.31, 4.76, false), new("FCO", "Roma", 41.80, 12.25, false), new("BCN", "Barselona", 41.30, 2.08, false),
        }.ToDictionary(c => c.Iata);

        private static readonly List<(string A, string B)> Routes = Cities.Keys.Where(c => c is not ("IST" or "SAW")).Select(c => ("IST", c)).Concat(new[] { ("SAW", "AYT"), ("SAW", "ADB"), ("SAW", "ESB"), ("ESB", "ADB"), ("ESB", "AYT"), ("ESB", "VAN"), ("ESB", "DIY") }).ToList();
        public static bool IsRoute(string from, string to) => Routes.Contains((from, to)) || Routes.Contains((to, from));
        public static IEnumerable<string> From(string iata) => Cities.Keys.Where(c => IsRoute(iata, c));

        /// <summary>Her çalıştırmada aynı kalan özet.</summary>
        public static int Hash(string s) { unchecked { uint h = 2166136261; foreach (var c in s) h = (h ^ c) * 16777619; h ^= h >> 15; h *= 2246822519; h ^= h >> 13; return (int)(h & 0x7FFFFFFF); } }

        public static double Km(double la1, double lo1, double la2, double lo2)
        {
            double R = 6371, r = Math.PI / 180, a = Math.Pow(Math.Sin((la2 - la1) * r / 2), 2) + Math.Cos(la1 * r) * Math.Cos(la2 * r) * Math.Pow(Math.Sin((lo2 - lo1) * r / 2), 2); return 2 * R * Math.Asin(Math.Sqrt(a));
        }
        public static double Km(string a, string b) => Km(Cities[a].Lat, Cities[a].Lon, Cities[b].Lat, Cities[b].Lon);
        /// <summary>Kapıdan kapıya süre (taksi dahil), dakika.</summary>
        public static int BlockMinutes(double km) => (int)(km / 780 * 60) + 30;

        public sealed class Scheduled { public string FlightNo = "", From = "", To = "", Type = "", Registration = ""; public DateTime Dep, Arr; public int Capacity, Slot; public double Km; }

        /// <summary>Bir hattın bir gündeki seferleri (saatler Türkiye saati). Sefer no ve saat, güne ve o anki saate göre değişmez.</summary>
        public static List<Scheduled> Day(string from, string to, DateTime date)
        {
            var l = new List<Scheduled>(); int i = Routes.IndexOf((from, to)), back = 0; if (i < 0) { i = Routes.IndexOf((to, from)); back = 1; } if (i < 0) return l;
            var km = Km(from, to); int n = km > 1500 ? 3 : 4, block = BlockMinutes(km); double gap = 24.0 / n * .9, first = 5.6 + Hash(from + to) % 230 / 60.0;
            for (int k = 0; k < n; k++)
            {
                int m = (int)((first + k * gap) * 60 + Hash(from + to + k) % 40) / 5 * 5 % 1440; var dep = date.Date.AddMinutes(m);
                l.Add(new Scheduled { FlightNo = "XY " + (4000 + i * 10 + k * 2 + back), From = from, To = to, Dep = dep, Arr = dep.AddMinutes(block), Km = km, Slot = k, Type = km > 2800 ? "A330-300" : km > 1500 ? "A321neo" : Hash(from + to + k) % 3 == 0 ? "B737-8" : "A320neo", Capacity = km > 2800 ? 289 : km > 1500 ? 220 : 180 });
            }
            return l.OrderBy(x => x.Dep).ToList();
        }
        public static IEnumerable<Scheduled> Day(DateTime date) => Routes.SelectMany(r => Day(r.A, r.B, date).Concat(Day(r.B, r.A, date)));
    }

    /// <summary>
    /// Satış kuralı: kalkmış, kapanmış, iptal edilmiş veya dolu sefere bilet satılamaz.
    /// Aramada, seçimde ve satın alma anında yeniden denetlenir (sayfa açık beklerken uçak kalkmış olabilir).
    /// </summary>
    public static class SalesRules
    {
        public const int CloseDomesticMinutes = 60, CloseInternationalMinutes = 90;
        /// <summary>null: satışa açık; değilse kapalı olma nedeni.</summary>
        public static string? Closed(string from, string to, DateTime dep, DateTime arr, int seatsLeft, int pax, DateTime now, bool cancelled = false)
        {
            if (cancelled) return "İptal edildi"; if (arr <= now) return "Uçuş tamamlandı"; if (dep <= now) return "Uçuşta";
            bool dom = !Network.Cities.TryGetValue(from, out var a) || !Network.Cities.TryGetValue(to, out var b) || a.Domestic && b.Domestic;
            if (dep <= now.AddMinutes(dom ? CloseDomesticMinutes : CloseInternationalMinutes)) return "Satış kapandı"; if (seatsLeft < pax) return seatsLeft <= 0 ? "Dolu" : $"Son {seatsLeft} koltuk"; return null;
        }
    }

    /// <summary>
    /// Bir uçuşun fiziksel benzetimi: büyük daire rotası, tırmanış–düz uçuş–alçalma profili, hız, rüzgâr ve yakıt.
    /// Hız profili zamana göre toplanır, böylece uçak tam varış saatinde piste gelir. Değerler benzetimdir, gerçek uçuş verisi değildir.
    /// </summary>
    public sealed class FlightProfile
    {
        private const int N = 160; private readonly double[] _dist = new double[N + 1]; private readonly double _scale, _course;
        public double Km { get; } public double AirMinutes { get; } public double ClimbMin { get; private set; } public double DescentMin { get; private set; } public double CruiseFt { get; private set; }
        private readonly double _la1, _lo1, _la2, _lo2, _burn; private readonly double _fuel0;

        public FlightProfile(double la1, double lo1, double la2, double lo2, double airMinutes, string type, string seed)
        {
            (_la1, _lo1, _la2, _lo2) = (la1, lo1, la2, lo2); Km = Network.Km(la1, lo1, la2, lo2); AirMinutes = airMinutes; _course = Bearing(la1, lo1, la2, lo2); bool east = _course < 180;
            double fl = Km < 350 ? 23000 : Km < 600 ? 29000 : Km < 1000 ? 33000 : 35000; fl += Network.Hash(seed) % 2 * 2000; if (!east) fl += 1000; if (type.StartsWith("A330")) fl = Math.Min(fl, 38000);
            while (true) { CruiseFt = fl; ClimbMin = ClimbTime(fl); DescentMin = DescentTime(fl); if (ClimbMin + DescentMin <= airMinutes * .88 || fl < 9000) break; fl -= 2000; }
            double sum = 0; for (int i = 0; i < N; i++) { sum += RawSpeed((i + .5) / N * airMinutes); _dist[i + 1] = sum; } _scale = Km / (sum * airMinutes / N / 60 * 1.852); for (int i = 1; i <= N; i++) _dist[i] /= sum;
            _burn = type.StartsWith("A330") ? 5700 : type.Contains("737") ? 2350 : type.Contains("321") ? 2500 : 2250; _fuel0 = _burn * (airMinutes / 60 * 1.12 + .95);
        }
        private static double ClimbTime(double ft) => Math.Min(ft, 10000) / 2500 + Math.Clamp(ft - 10000, 0, 14000) / 2000 + Math.Max(0, ft - 24000) / 1400;
        private static double DescentTime(double ft) => Math.Min(ft, 10000) / 1100 + Math.Max(0, ft - 10000) / 2100;
        private static double ClimbAlt(double m) { if (m <= 4) return m * 2500; m -= 4; if (m <= 7) return 10000 + m * 2000; return 24000 + (m - 7) * 1400; }
        private static double DescentAlt(double left) { double low = 10000.0 / 1100; return left <= low ? left * 1100 : 10000 + (left - low) * 2100; }

        public double Altitude(double min) { min = Math.Clamp(min, 0, AirMinutes); return Math.Max(0, Math.Min(CruiseFt, Math.Min(ClimbAlt(min), DescentAlt(AirMinutes - min)))); }
        private static double Sigma(double ft) => Math.Pow(Math.Max(.2, 1 - 6.8756e-6 * Math.Min(ft, 36089)), 4.2559) * (ft > 36089 ? Math.Exp(-(ft - 36089) / 20806.0) : 1);
        public double Oat(double ft) => Math.Max(-56.5, 15 - 1.98 * ft / 1000);
        /// <summary>Gösterge hızı (kt): yaklaşmada düşük, 10.000 ft altında en çok 250.</summary>
        public double Ias(double min) { double a = Altitude(min); if (min < ClimbMin) return a < 1500 ? 155 + a / 1500 * 40 : a < 10000 ? Math.Min(250, 195 + (a - 1500) / 40) : Math.Min(290, 250 + (a - 10000) / 60); if (min > AirMinutes - DescentMin) return a < 1500 ? 138 + a / 1500 * 12 : a < 5000 ? 150 + (a - 1500) / 3500 * 60 : a < 10000 ? 210 + (a - 5000) / 125 : 285; return 280; }
        public double Tas(double min) { double a = Altitude(min), sound = 38.967 * Math.Sqrt(Oat(a) + 273.15); return Math.Min(Ias(min) / Math.Sqrt(Sigma(a)), .785 * sound); }
        public double Mach(double min) => Tas(min) / (38.967 * Math.Sqrt(Oat(Altitude(min)) + 273.15));
        /// <summary>Batılı üst seviye rüzgârı (kt).</summary>
        public double Wind(double min) => 8 + 47 * Math.Pow(Altitude(min) / 38000, 1.3);
        private double RawSpeed(double min) => Math.Max(110, Tas(min) + Wind(min) * Math.Cos((_course - 85) * Math.PI / 180));
        public double GroundSpeed(double min) => RawSpeed(min) * _scale;
        public double VerticalSpeed(double min) { double d = .05; double v = (Altitude(min + d) - Altitude(min - d)) / (Math.Min(AirMinutes, min + d) - Math.Max(0, min - d)); return Math.Round(v / 50) * 50; }
        public double Fraction(double min) { double x = Math.Clamp(min / AirMinutes, 0, 1) * N; int i = Math.Min(N - 1, (int)x); return _dist[i] + (_dist[i + 1] - _dist[i]) * (x - i); }
        public double Fuel(double min) => _fuel0 - _burn * (min / 60 + Math.Min(min, ClimbMin) / 60 * .9 - Math.Max(0, min - (AirMinutes - DescentMin)) / 60 * .55);
        public double FuelStart => _fuel0;
        public string Phase(double min) { double a = Altitude(min); if (min < ClimbMin - .01) return min < 1.2 ? "Kalkış" : "Tırmanış"; if (min > AirMinutes - DescentMin + .01) return a < 1800 ? "İniş" : a < 6000 ? "Yaklaşma" : "Alçalma"; return "Düz uçuş"; }

        public (double Lat, double Lon) Point(double f)
        {
            double r = Math.PI / 180, a1 = _la1 * r, o1 = _lo1 * r, a2 = _la2 * r, o2 = _lo2 * r, d = Km / 6371; if (d < 1e-6) return (_la1, _lo1); double A = Math.Sin((1 - f) * d) / Math.Sin(d), B = Math.Sin(f * d) / Math.Sin(d);
            double x = A * Math.Cos(a1) * Math.Cos(o1) + B * Math.Cos(a2) * Math.Cos(o2), y = A * Math.Cos(a1) * Math.Sin(o1) + B * Math.Cos(a2) * Math.Sin(o2), z = A * Math.Sin(a1) + B * Math.Sin(a2); return (Math.Atan2(z, Math.Sqrt(x * x + y * y)) / r, Math.Atan2(y, x) / r);
        }
        public double Heading(double f) { var a = Point(Math.Min(f, .999)); var b = Point(Math.Min(f, .999) + .001); return Bearing(a.Lat, a.Lon, b.Lat, b.Lon); }
        public static double Bearing(double la1, double lo1, double la2, double lo2) { double r = Math.PI / 180, dl = (lo2 - lo1) * r; return (Math.Atan2(Math.Sin(dl) * Math.Cos(la2 * r), Math.Cos(la1 * r) * Math.Sin(la2 * r) - Math.Sin(la1 * r) * Math.Cos(la2 * r) * Math.Cos(dl)) / r + 360) % 360; }
    }

    /// <summary>
    /// Canlı trafik: günlük plan ve tarifeden o anda havada olması gereken uçuşları hesaplar.
    /// Saat gerçek saattir; ekranda hızlandırılabilir (<see cref="Speed"/>), satış kuralları her zaman gerçek saati kullanır.
    /// </summary>
    public sealed class LiveTraffic
    {
        public const int TaxiOut = 10, TaxiIn = 6;
        private readonly IErpDataService _d; private readonly Dictionary<string, FlightProfile> _prof = new(); private readonly Dictionary<string, LiveFlight> _live = new();
        private DateTime _baseReal = DateTime.Now, _baseSim = DateTime.Now, _last, _day; private double _speed = 1; private List<Flight> _board = new();
        public List<LiveFlight> Airborne { get; } = new();
        public LiveTraffic(IErpDataService d) { _d = d; }

        public DateTime Now => _speed == 1 && _baseReal == _baseSim ? DateTime.Now : _baseSim + TimeSpan.FromTicks((long)((DateTime.Now - _baseReal).Ticks * _speed));
        public double Speed { get => _speed; set { _baseSim = Now; _baseReal = DateTime.Now; _speed = value; } }
        public bool Paused => _speed == 0; public bool RealTime => _speed == 1 && Math.Abs((Now - DateTime.Now).TotalSeconds) < 2;
        public void ToNow() { _speed = 1; _baseReal = _baseSim = DateTime.Now; Update(true); }

        /// <summary>Günün tüm seferleri: kayıtlı günlük plan ve tarife.</summary>
        public IReadOnlyList<Flight> Board { get { Update(false); return _board; } }

        /// <summary>Kullanıcının plandaki sefer listesi değişince panoyu yeniden kurar.</summary>
        public void Invalidate() => _day = default;

        private void BuildBoard(DateTime day)
        {
            _day = day; _prof.Clear(); var own = _d.DailyFlights.ToList(); var last = own.Count == 0 ? day : own.Max(f => f.Std.Date);
            if (last < day) foreach (var f in own) { var sh = day - last; f.Std += sh; if (f.Etd != null) f.Etd += sh; }   // örnek günlük plan bugüne taşınır (yalnız bellekte)
            var nos = own.Select(f => f.FlightNo).ToHashSet(); var ready = _d.Fleet.Where(a => !a.Status.Contains("AOG") && !a.Status.Contains("Check") && !a.Status.Contains("Bakım")).ToList(); var free = ready.ToDictionary(a => a.Registration, _ => DateTime.MinValue); var at = ready.ToDictionary(a => a.Registration, _ => "IST");
            var l = new List<Flight>();
            foreach (var date in new[] { day.AddDays(-1), day })   // dün kalkıp gece yarısından sonra havada olanlar
                foreach (var s in Network.Day(date).OrderBy(s => s.Dep))
                {
                    if (nos.Contains(s.FlightNo)) continue; string fam = s.Type[..3]; Aircraft? ac = null; int best = int.MinValue; foreach (var a in ready) { if (free[a.Registration] > s.Dep) continue; int sc = (a.Type.StartsWith(fam) ? 4 : (s.Type.StartsWith("A330") != a.Type.StartsWith("A330")) ? -6 : 0) + (at[a.Registration] == s.From ? 3 : 0); if (sc > best) { best = sc; ac = a; } }
                    if (ac != null) { free[ac.Registration] = s.Arr.AddMinutes(40); at[ac.Registration] = s.To; } if (s.Arr < day) continue; int h = Network.Hash(s.FlightNo + date.ToString("yyyyMMdd")); var type = ac?.Type ?? s.Type; int cap = type.StartsWith("A330") ? 289 : type.Contains("321") ? 220 : type.Contains("737") ? 189 : 180;
                    l.Add(new Flight { FlightNo = s.FlightNo, From = s.From, To = s.To, Std = s.Dep, Etd = s.Dep, Registration = ac?.Registration ?? "—", AircraftType = type, Gate = s.From is "IST" ? "ABCDF"[h % 5] + (h % 18 + 1).ToString("00") : (h % 12 + 1).ToString(), Captain = Captains[h % Captains.Length], Capacity = cap, Pax = (int)(cap * (.62 + h % 360 / 1000.0)), Status = "Planlı" });
                }
            _board = own.Concat(l).OrderBy(f => f.Etd ?? f.Std).ToList();
        }
        private static readonly string[] Captains = { "Kpt. M. Aydın", "Kpt. S. Kaya", "Kpt. A. Demir", "Kpt. B. Arslan", "Kpt. E. Yıldız", "Kpt. Z. Koç", "Kpt. H. Çelik", "Kpt. C. Er", "Kpt. N. Tan", "Kpt. O. Şen", "Kpt. D. Acar", "Kpt. F. Polat" };

        private static (double Lat, double Lon)? Where(IErpDataService d, string iata) => Network.Cities.TryGetValue(iata, out var c) ? (c.Lat, c.Lon) : d.Airports.FirstOrDefault(a => a.Iata == iata) is { } a ? (a.Lat, a.Lon) : null;
        private DateTime Block(Flight f) => (f.Etd ?? f.Std).AddMinutes(Where(_d, f.From) is { } a && Where(_d, f.To) is { } b ? Network.BlockMinutes(Network.Km(a.Lat, a.Lon, b.Lat, b.Lon)) : 90);
        public DateTime Arrival(Flight f) => Block(f);
        public FlightProfile? ProfileOf(string no) => _prof.GetValueOrDefault(no);

        /// <summary>Seferleri simülasyon saatine göre ilerletir. En çok saniyede bir (force ile hemen) hesaplanır.</summary>
        public void Update(bool force)
        {
            var real = DateTime.Now; if (!force && (real - _last).TotalMilliseconds < 900) return; _last = real; var now = Now; if (_day != now.Date) BuildBoard(now.Date); var seen = new HashSet<string>();
            foreach (var f in _board)
            {
                if (f.Status.Contains("İptal")) continue; var dep = f.Etd ?? f.Std; var arr = Block(f); double m = (now - dep).TotalMinutes, total = (arr - dep).TotalMinutes; double air = m - TaxiOut, airTotal = total - TaxiOut - TaxiIn;
                f.Status = m < -40 ? (f.DelayMinutes > 0 ? "Rötarlı" : f.Status is "Zamanında" ? f.Status : "Planlı") : m < -10 ? "Biniş" : m < 0 ? "Kapı kapandı" : air < 0 ? "Taksi" : air <= airTotal ? "Uçuşta" : m <= total ? "Taksi" : "İndi";
                if (air < 0 || air > airTotal || Where(_d, f.From) is not { } a || Where(_d, f.To) is not { } b) continue;
                if (!_prof.TryGetValue(f.FlightNo, out var p)) _prof[f.FlightNo] = p = new FlightProfile(a.Lat, a.Lon, b.Lat, b.Lon, airTotal, f.AircraftType, f.FlightNo); if (!_live.TryGetValue(f.FlightNo, out var l)) _live[f.FlightNo] = l = new LiveFlight { FlightNo = f.FlightNo }; seen.Add(f.FlightNo);
                double fr = p.Fraction(air), alt = p.Altitude(air); var pos = p.Point(fr); l.From = f.From; l.To = f.To; l.Aircraft = f.Aircraft; l.Lat = pos.Lat; l.Lon = pos.Lon; l.Heading = p.Heading(fr); l.Progress = fr; l.FlightLevel = "FL" + Math.Round(alt / 100).ToString("000"); l.GroundSpeedKt = (int)Math.Round(p.GroundSpeed(air)); l.Atd = dep.AddMinutes(TaxiOut); l.Eta = arr.AddMinutes(-TaxiIn); l.Phase = p.Phase(air); l.Delayed = f.DelayMinutes > 0;
                l.AltitudeFt = (int)(Math.Round(alt / 25) * 25); l.VerticalFpm = (int)p.VerticalSpeed(air); l.IasKt = (int)Math.Round(p.Ias(air)); l.TasKt = (int)Math.Round(p.Tas(air)); l.Mach = p.Mach(air); l.OatC = (int)Math.Round(p.Oat(alt)); l.WindKt = (int)Math.Round(p.Wind(air)); l.FuelKg = (int)(Math.Round(p.Fuel(air) / 10) * 10); l.DistanceKm = p.Km; l.RemainingKm = p.Km * (1 - fr); l.RemainingMin = airTotal - air; l.AirMin = air; l.Pax = f.Pax; l.Squawk = string.Concat(Enumerable.Range(0, 4).Select(i => (char)('0' + (Network.Hash(f.FlightNo + "sq") >> i * 3 & 7))));
                l.CruiseFt = (int)p.CruiseFt; l.NextPhase = air < p.ClimbMin ? $"Düz uçuş {(int)Math.Ceiling(p.ClimbMin - air)} dk sonra" : air < airTotal - p.DescentMin ? $"Alçalma {(int)Math.Ceiling(airTotal - p.DescentMin - air)} dk sonra" : $"İniş {(int)Math.Ceiling(airTotal - air)} dk sonra";
            }
            foreach (var k in _live.Keys.Where(k => !seen.Contains(k)).ToList()) { Airborne.Remove(_live[k]); _live.Remove(k); } foreach (var k in seen) if (!Airborne.Contains(_live[k])) Airborne.Add(_live[k]);
        }
    }
}
