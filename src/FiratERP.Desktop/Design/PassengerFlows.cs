using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraLayout;
using FiratERP.Core.Logic;
using FiratERP.Core.Models;
using FiratERP.Core.Services;
using FiratERP.Desktop.Data;

namespace FiratERP.Desktop.Design
{
    /// <summary>Arama sonucu (uçuş seçeneği).</summary>
    public sealed class FlightOffer
    {
        public string FlightNo { get; set; } = "";
        public string From { get; set; } = "";
        public string To { get; set; } = "";
        public DateTime Departure { get; set; }
        public DateTime Arrival { get; set; }
        public string Duration => $"{(int)(Arrival - Departure).TotalHours} sa {(Arrival - Departure).Minutes:00} dk";
        public string Aircraft { get; set; } = "";
        public decimal Economy { get; set; }
        public decimal Business { get; set; }
        public int SeatsLeft { get; set; }
        /// <summary>Satışa kapalıysa nedeni (Uçuşta, Satış kapandı, Dolu…); açıksa null.</summary>
        public string? Closed { get; set; }
    }

    /// <summary>Yolcu tarafı iş kuralları: uçuş arama, satın alma, check-in, iptal. Tüm yazmalar veritabanına gider.</summary>
    public static class BookingService
    {
        public static IEnumerable<string> Codes => Network.Cities.Keys;
        public static string CityOf(string iata) => Network.Cities.TryGetValue(iata, out var c) ? c.Name : ServiceLocator.Data.Airports.FirstOrDefault(a => a.Iata == iata)?.City ?? iata;
        public static string Label(string iata) => $"{CityOf(iata)} ({iata})";
        public static int StableHash(string s) => Network.Hash(s);

        private static readonly Dictionary<string, decimal> Lowest = new();
        /// <summary>Önümüzdeki 14 günün en düşük tek yön ekonomi ücreti.</summary>
        public static decimal LowestFare(string from, string to)
        {
            var k = from + to + DateTime.Today.ToString("yyyyMMdd");
            if (!Lowest.TryGetValue(k, out var v)) Lowest[k] = v = Enumerable.Range(1, 14).SelectMany(d => Search(from, to, DateTime.Today.AddDays(d), 1)).Select(o => o.Economy).DefaultIfEmpty(0).Min();
            return v;
        }

        /// <summary>Satışa açık uçuşlar. Kalkmış, kapanmış, iptal veya dolu seferler dönmez.</summary>
        public static List<FlightOffer> Search(string from, string to, DateTime date, int pax) => SearchAll(from, to, date, pax).Where(o => o.Closed == null).ToList();

        /// <summary>Günün tüm seferleri; satışa kapalı olanlarda nedeni <see cref="FlightOffer.Closed"/> içinde.</summary>
        public static List<FlightOffer> SearchAll(string from, string to, DateTime date, int pax)
        {
            var list = new List<FlightOffer>(); var now = DateTime.Now; if (date.Date < now.Date.AddDays(-1)) return list;
            foreach (var s in Network.Day(from, to, date))
            {
                var baseFare = Math.Round((decimal)(450 + s.Km * 1.9) / 10) * 10; var rnd = new Random(StableHash(s.FlightNo + date.ToString("yyyyMMdd"))); var factor = 0.85m + (decimal)rnd.NextDouble() * 0.6m; int left = Math.Max(0, rnd.Next(4, 46) - Sold(s.FlightNo, s.Dep));
                var o = new FlightOffer { FlightNo = s.FlightNo, From = from, To = to, Departure = s.Dep, Arrival = s.Arr, Aircraft = s.Type, Economy = Math.Round(baseFare * factor / 10) * 10, Business = Math.Round(baseFare * factor * 2.6m / 10) * 10, SeatsLeft = left };
                o.Closed = Check(o, pax, now); list.Add(o);
            }
            return list;
        }
        /// <summary>Bu sefere bu uygulamadan satılmış koltuk sayısı.</summary>
        private static int Sold(string no, DateTime dep) => ServiceLocator.Data is DbErpDataService db ? db.Set<PassengerTrip>().Where(t => t.FlightNo == no && t.Departure == dep && t.Status != "İptal").Sum(t => t.Passengers) : 0;
        /// <summary>Satış kuralını o anki gerçek saatle yeniden denetler. null: satılabilir.</summary>
        public static string? Check(FlightOffer o, int pax, DateTime now) => SalesRules.Closed(o.From, o.To, o.Departure, o.Arrival, o.SeatsLeft, pax, now, ServiceLocator.Data.DailyFlights.Any(f => f.FlightNo == o.FlightNo && f.Std.Date == o.Departure.Date && f.Status.Contains("İptal")));

        public static string NewPnr()
        {
            const string a = "ABCDEFGHJKLMNPRSTUVYZ23456789";
            var r = System.Security.Cryptography.RandomNumberGenerator.GetInt32(int.MaxValue);
            var rnd = new Random(r);
            return new string(Enumerable.Range(0, 6).Select(_ => a[rnd.Next(a.Length)]).ToArray());
        }

        /// <summary>Satın alma: rezervasyon, seyahat ve mil hareketi oluşturur; mil bakiyesini günceller.</summary>
        public static PassengerTrip Purchase(AppUser user, FlightOffer o, string cabin, int pax, string passengerNames, FlightOffer? back = null, decimal extras = 0, string seats = "Seçilmedi", string payment = "Kart", int milesUsed = 0)
        {
            var db = ServiceLocator.Data as DbErpDataService ?? throw new InvalidOperationException("Satın alma için veritabanı bağlantısı gerekli.");
            // Son kontrol: sayfa açık beklerken uçak kalkmış veya satış kapanmış olabilir.
            foreach (var x in new[] { o, back }) if (x != null && Check(x, pax, DateTime.Now) is { } why) throw new InvalidOperationException($"{x.FlightNo} {CityOf(x.From)} → {CityOf(x.To)} seferi için bilet satılamaz: {why.ToLower(new CultureInfo("tr-TR"))}. Başka bir uçuş seçin.");
            var pnr = NewPnr();
            decimal P(FlightOffer x) => (cabin == "Business" ? x.Business : x.Economy) * pax;
            var price = P(o) + (back != null ? P(back) : 0) + extras;
            db.Insert(new Booking
            {
                Pnr = pnr, LeadPassenger = passengerNames.ToUpper(new CultureInfo("tr-TR")), Pax = pax, Itinerary = back != null ? $"{o.From} ⇄ {o.To}" : $"{o.From} → {o.To}",
                FirstFlight = $"{o.FlightNo} · {o.Departure:dd.MM HH:mm}", Cabin = cabin == "Business" ? "C" : "Y", Channel = "Web", Amount = price, Currency = "TRY", Status = payment == "Havale" ? "Opsiyonlu" : "Biletli",
            }, pnr);
            PassengerTrip Leg(FlightOffer x, string seat) => new()
            {
                UserId = user.Id, Pnr = pnr, FlightNo = x.FlightNo, From = x.From, FromCity = CityOf(x.From), To = x.To, ToCity = CityOf(x.To),
                Departure = x.Departure, Arrival = x.Arrival, Cabin = cabin == "Business" ? "Business" : "Ekonomi", Seats = seat, Passengers = pax, Upcoming = true, Status = payment == "Havale" ? "Ödeme bekliyor" : "Onaylı",
            };
            var trip = Leg(o, seats); db.Insert(trip, pnr); if (back != null) db.Insert(Leg(back, "Seçilmedi"), pnr);
            if (milesUsed > 0) db.Insert(new MilesActivity { UserId = user.Id, Date = DateTime.Today, Title = $"{o.FlightNo} ödül bileti", Miles = -milesUsed });
            var miles = milesUsed > 0 ? -milesUsed : payment == "Havale" ? 0 : (int)(price / 10);
            if (miles > 0) db.Insert(new MilesActivity { UserId = user.Id, Date = DateTime.Today, Title = $"{o.FlightNo} {CityOf(o.From)} → {CityOf(o.To)} (kazanılacak)", Miles = miles });
            var stored = db.Set<AppUser>().FirstOrDefault(u => u.Id == user.Id);
            if (stored != null) { stored.MilesBalance += miles; user.MilesBalance = stored.MilesBalance; db.Update(stored, user.Id + " mil bakiyesi"); }
            return trip;
        }

        public static void CheckIn(PassengerTrip t, string seats)
        {
            var db = (DbErpDataService)ServiceLocator.Data;
            t.Seats = seats; t.Status = "Check-in yapıldı";
            db.Update(t, t.Pnr + " check-in");
        }

        public static void Cancel(PassengerTrip t)
        {
            var db = (DbErpDataService)ServiceLocator.Data;
            foreach (var x in db.Set<PassengerTrip>().Where(x => x.Pnr == t.Pnr && x.UserId == t.UserId && x.Upcoming).ToList()) { x.Status = "İptal"; x.Upcoming = false; db.Update(x, x.Pnr + " iptal"); }
            t.Status = "İptal"; t.Upcoming = false;
            var b = db.Set<Booking>().FirstOrDefault(x => x.Pnr == t.Pnr);
            if (b != null) { b.Status = "İade edildi"; db.Update(b, b.Pnr + " iade"); }
        }
    }
}
