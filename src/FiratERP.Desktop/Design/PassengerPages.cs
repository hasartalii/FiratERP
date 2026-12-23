using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using FiratERP.Core.Logic;
using FiratERP.Core.Models;
using FiratERP.Core.Services;
using FiratERP.Desktop.Data;

namespace FiratERP.Desktop.Design
{
    /// <summary>Yolcu uygulamasının sayfaları: ana sayfa, uçuş seçimi, seyahatler, check-in, keşif, mil, uçuş durumu, yardım, hesap.</summary>
    public partial class PassengerWindow
    {
        private sealed class Query { public string From = "IST", To = "LHR", Cabin = "Ekonomi"; public DateTime Date = DateTime.Today.AddDays(7); public DateTime? Return; public int Adults = 1, Children; public int Pax => Adults + Children; }
        private Query _q = new();
        private FlightOffer? _out, _ret; private bool _pickReturn; private string _sort = "Fiyat", _pnr = "", _flightNo = "", _filter = "Tümü"; private readonly List<string> _seats = new(); private int _faq = -1;

        private List<PassengerTrip> Trips() => ServiceLocator.Data.TripsFor(_user.Id).ToList();
        private static bool Active(PassengerTrip t) => t.Upcoming && t.Status != "İptal";
        private List<PassengerTrip> Upcoming() => Trips().Where(Active).OrderBy(t => t.Departure).ToList();
        private List<MilesActivity> Miles() => ServiceLocator.Data.MilesActivityFor(_user.Id).ToList();
        private bool NoDb() { if (Db != null) return false; Dlg.Info(this, "Bağlantı yok", "Veritabanına bağlanılamadığı için işlem kaydedilemedi."); return true; }
        private static string Money(decimal v) => "₺" + v.ToString("N0", Tr);
        internal static string PhotoOf(string iata) => iata switch { "VAN" => "van", "NAV" => "kapadokya", "ADF" => "nemrut", "TZX" => "uzungol", "SAW" => "ist", _ => iata.ToLowerInvariant() };
        private const float M = 28;

        private void Draw(Pg p)
        {
            switch (_view)
            {
                case "trips": TripsPage(p); break; case "explore": ExplorePage(p); break; case "miles": MilesPage(p); break; case "status": StatusPage(p); break; case "help": HelpPage(p); break; case "settings": SettingsPage(p); break;
                case "search": SearchPage(p); break; case "pax": PaxPage(p); break; case "pay": PayPage(p); break; case "done": DonePage(p); break; case "seat": CheckInPage(p); break; case "pass": PassPage(p); break; default: HomePage(p); break;
            }
        }
        private void Heading(Pg p, string title, string sub) { p.T(title, M, p.Y, 25, Pg.Navy, true); p.T(sub, M, p.Y + 36, 14, Pg.Soft, false, p.W - M * 2 - 220); p.Y += 74; }

        // ================================================================== arama kutusu
        private void NewSearch(string? to) { if (to != null) { _q.To = to; if (!Network.IsRoute(_q.From, to)) _q.From = to == "IST" ? "ESB" : "IST"; } _pickReturn = false; _out = _ret = null; }
        private float SearchBox(Pg p, float y, bool full)
        {
            float w = p.W - M * 2, h = full ? 148 : 100, top = y; p.Card(M, y, w, h, 18);
            if (full) { float cx = M + 20; cx += p.Chip("Gidiş-dönüş", cx, y + 16, _q.Return != null, () => { _q.Return ??= _q.Date.AddDays(7); RenderPage(); }) + 8; p.Chip("Tek yön", cx, y + 16, _q.Return == null, () => { _q.Return = null; RenderPage(); }); y += 48; }
            float bw = 104, inner = w - 40 - bw - 12, gap = 8, u = (inner - gap * 4) / 5.0f, x = M + 20, fy = y + 18;
            void F(string ic, string label, string val, string sub, float fw, Action a) { p.Box(x, fy, fw, 64, Pg.White, 12, "#D5DBE1"); p.Ico(ic, x + 12, fy + 9, 14, Pg.Teal); p.T(label, x + 31, fy + 7, 11.5f, Pg.Mute); p.T(val, x + 12, fy + 23, 15.5f, Pg.Navy, true, fw - 20); p.T(sub, x + 12, fy + 43, 11.5f, Pg.Mute, false, fw - 20); p.Hit(x, fy, fw, 64, label, a); x += fw + gap; }
            float x1 = x; F("plane", "Nereden", BookingService.CityOf(_q.From), _q.From, u * 1.12f, () => CityPop(x1, fy + 70, true)); float x2 = x; F("pin", "Nereye", BookingService.CityOf(_q.To), _q.To, u * 1.12f, () => CityPop(x2, fy + 70, false));
            float x3 = x; F("cal", "Gidiş", _q.Date.ToString("d MMM", Tr), _q.Date.ToString("dddd", Tr), u * .9f, () => DatePop(x3, fy + 70, false)); float x4 = x; F("cal", "Dönüş", _q.Return?.ToString("d MMM", Tr) ?? "Ekle", _q.Return?.ToString("dddd", Tr) ?? "Tek yön", u * .9f, () => DatePop(x4, fy + 70, true));
            float x5 = x; F("users", "Yolcu", $"{_q.Pax} yolcu", _q.Cabin, u * .96f, () => PaxPop(x5, fy + 70));
            p.Btn("Ara", M + w - 20 - bw, fy, () => { _pickReturn = false; _out = _ret = null; Go("search"); }, true, "search", 64, bw);
            float sx = x2 - 4 - 15; p.Box(sx, fy + 17, 30, 30, Pg.White, 15, "#D5DBE1"); p.Ico("swap", sx + 7, fy + 24, 16, Pg.Navy); p.Hit(sx, fy + 17, 30, 30, "Yön değiştir", () => { (_q.From, _q.To) = (_q.To, _q.From); _out = _ret = null; RenderPage(); });
            return top + h;
        }
        private void QueryChanged() { ClosePop(); if (!Network.IsRoute(_q.From, _q.To)) _q.To = _q.From == "IST" ? "VAN" : "IST"; _out = _ret = null; _pickReturn = false; RenderPage(); }
        private void CityPop(float x, float y, bool from) => ShowPop(_main, x, y, 556, (p, q) =>
        {
            var n = AssistantEngine.Norm(q.Trim()); var l = BookingService.Codes.Where(c => (from ? true : Network.IsRoute(_q.From, c)) && (n == "" || AssistantEngine.Norm(BookingService.CityOf(c)).Contains(n) || c.ToLowerInvariant().StartsWith(n))).ToList(); if (l.Count == 0) { p.T("Eşleşen şehir yok.", 18, p.Y, 13.5f, Pg.Soft); p.Y += 26; return; }
            for (int i = 0; i < l.Count; i++) { var c = l[i]; float cx = 10 + i % 3 * 180, cy = p.Y + i / 3 * 42; bool on = c == (from ? _q.From : _q.To); if (on) p.Box(cx, cy, 176, 38, Pg.TealSoft, 8); p.Box(cx + 6, cy + 7, 40, 24, on ? Pg.Teal : "#EEF2F5", 6); p.T(c, cx + 6, cy + 10, 12, on ? Pg.White : Pg.Navy, true, 40, 1); p.T(c == "SAW" ? "İstanbul S. Gökçen" : BookingService.CityOf(c), cx + 54, cy + 9, 14, Pg.Ink, on, 120); p.Hit(cx, cy, 176, 38, "Şehir · " + BookingService.Label(c), () => { if (from) { _q.From = c; if (!Network.IsRoute(c, _q.To)) _q.To = c == "IST" ? "VAN" : "IST"; } else _q.To = c; QueryChanged(); }); }
            p.Y += (l.Count + 2) / 3 * 42;
        }, true);

        private DateTime _month;
        private void DatePop(float x, float y, bool ret) { _month = new DateTime((ret ? _q.Return ?? _q.Date : _q.Date).Year, (ret ? _q.Return ?? _q.Date : _q.Date).Month, 1); Calendar(_main, x, y, ret ? _q.To : _q.From, ret ? _q.From : _q.To, ret ? _q.Return : _q.Date, ret ? _q.Date : DateTime.Today, ret ? "Dönüş tarihi" : "Gidiş tarihi", d => { if (ret) _q.Return = d; else { _q.Date = d; if (_q.Return < d) _q.Return = d.AddDays(7); } QueryChanged(); }, ret ? ("Tek yön olsun", () => { _q.Return = null; QueryChanged(); }) : null); }

        /// <summary>İki aylık takvim; günlerin altında en düşük ücret görünür.</summary>
        private void Calendar(Control src, float x, float y, string from, string to, DateTime? sel, DateTime min, string title, Action<DateTime> pick, (string, Action)? extra = null) => ShowPop(src, x - 120, y, 660, (p, _) =>
        {
            p.T(title, 20, p.Y, 16, Pg.Navy, true); p.T($"{BookingService.CityOf(from)} → {BookingService.CityOf(to)} · en düşük ücretler", 20, p.Y + 22, 12.5f, Pg.Mute); if (extra is { } e) p.Link(e.Item1, 640, p.Y + 4, e.Item2, true);
            p.Y += 52; float top = p.Y; int rows = 0;
            for (int k = 0; k < 2; k++)
            {
                var m = _month.AddMonths(k); float ox = 20 + k * 318; p.T(m.ToString("MMMM yyyy", Tr), ox, top + 4, 14.5f, Pg.Navy, true, 302, 1);
                var fares = Enumerable.Range(1, DateTime.DaysInMonth(m.Year, m.Month)).Select(d => new DateTime(m.Year, m.Month, d)).Where(d => d >= min && d <= DateTime.Today.AddDays(330)).ToDictionary(d => d, d => BookingService.Search(from, to, d, 1).Select(o => o.Economy).DefaultIfEmpty(0).Min()); var low = fares.Values.Where(v => v > 0).DefaultIfEmpty(0).OrderBy(v => v).Take(Math.Max(1, fares.Count / 5)).LastOrDefault();
                string[] dn = { "Pt", "Sa", "Ça", "Pe", "Cu", "Ct", "Pz" }; for (int i = 0; i < 7; i++) p.T(dn[i], ox + i * 43, top + 34, 12, Pg.Mute, true, 42, 1);
                int off = ((int)m.DayOfWeek + 6) % 7; rows = Math.Max(rows, (off + DateTime.DaysInMonth(m.Year, m.Month) + 6) / 7);
                for (int d = 1; d <= DateTime.DaysInMonth(m.Year, m.Month); d++)
                {
                    var day = new DateTime(m.Year, m.Month, d); int c = (off + d - 1) % 7, r = (off + d - 1) / 7; float cx = ox + c * 43, cy = top + 56 + r * 45; bool on = day == sel, ok = fares.TryGetValue(day, out var f) && f > 0; if (on) p.Box(cx, cy, 41, 42, Pg.Teal, 9);
                    p.T(d.ToString(), cx, cy + (ok ? 4 : 11), 14, on ? Pg.White : ok ? Pg.Ink : "#B4BDC5", on, 41, 1); if (ok) { p.T(f.ToString("N0", Tr), cx, cy + 23, 10.5f, on ? "#D9F0F0" : f <= low ? Pg.Green : Pg.Mute, f <= low, 41, 1); p.Hit(cx, cy, 41, 42, "Tarih · " + day.ToString("d MMMM", Tr), () => pick(day)); }
                }
            }
            if (_month > new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1)) { p.Ico("back", 24, top + 4, 20, Pg.Navy); p.Hit(18, top - 2, 32, 32, "Önceki ay", () => { _month = _month.AddMonths(-1); _pop?.Fill(); }); } p.Ico("fwd", 612, top + 4, 20, Pg.Navy); p.Hit(606, top - 2, 32, 32, "Sonraki ay", () => { _month = _month.AddMonths(1); _pop?.Fill(); });
            p.Y = top + 58 + rows * 45;
        });
        private void PaxPop(float x, float y) => ShowPop(_main, x - 60, y, 320, (p, _) =>
        {
            void Row(string t, string s, int v, int lo, Action<int> set) { p.T(t, 20, p.Y, 15, Pg.Navy, true); p.T(s, 20, p.Y + 20, 12.5f, Pg.Mute); foreach (var (d, bx, ic) in new[] { (-1, 192f, "min"), (1, 266f, "plus") }) { bool ok = d < 0 ? v > lo : _q.Pax < 9; p.Box(bx, p.Y + 2, 34, 34, Pg.White, 17, ok ? Pg.Teal : "#DDE3E8"); p.Ico(ic, bx + 9, p.Y + 11, 16, ok ? Pg.Teal : "#B4BDC5"); if (ok) p.Hit(bx, p.Y + 2, 34, 34, t + (d < 0 ? " azalt" : " artır"), () => { set(v + d); _pop?.Fill(); }); } p.T(v.ToString(), 226, p.Y + 9, 16, Pg.Navy, true, 40, 1); p.Y += 56; }
            Row("Yetişkin", "12 yaş ve üzeri", _q.Adults, 1, v => _q.Adults = v); Row("Çocuk", "2–11 yaş", _q.Children, 0, v => _q.Children = v); p.HLine(20, p.Y - 4, 280); p.Y += 10; float cx = 20; foreach (var c in new[] { "Ekonomi", "Business" }) { var cc = c; cx += p.Chip(c, cx, p.Y, _q.Cabin == c, () => { _q.Cabin = cc; _pop?.Fill(); }) + 8; } p.Y += 46; p.Btn("Tamam", 20, p.Y, QueryChanged, true, null, 40, 280); p.Y += 42;
        });

        // ================================================================== ana sayfa
        private void HomePage(Pg p)
        {
            float w = p.W - M * 2; var t = Upcoming().FirstOrDefault(); var first = _user.FullName.Split(' ')[0]; int hr = DateTime.Now.Hour; float hh = 232, y = p.Y;
            p.Img(p.Gradient(w, hh, 22, "#0A1A2A", "#16507A", 18, true), M, y, w, hh); p.Img(DesignState.Load("Yolcu").Images.Get("r29"), M + w - 218, y - 4 + 8, 171, 230);
            p.T((hr < 12 ? "Günaydın, " : hr < 18 ? "İyi günler, " : "İyi akşamlar, ") + first + ".", M + 34, y + 30, 32, Pg.White, true); p.T(t != null ? t.ToCity + " sizi bekliyor." : "Nereye gidiyoruz?", M + 34, y + 72, 32, "#8FD6D9", true, w - 300);
            var left = t == null ? TimeSpan.Zero : t.Departure - DateTime.Now; p.Wrap(t == null ? "Yurt içi ve yurt dışı uçuşları arayın; yolculuklarınız burada görünsün." : t.Status.Contains("Check") ? "Check-in tamamlandı. Biniş kartınız hazır." : $"Kalkışa {(int)left.TotalDays} gün {left.Hours} saat var. Check-in {t.Departure.AddHours(-24).ToString("d MMMM HH:mm", Tr)} itibarıyla açılır.", M + 34, y + 122, Math.Min(520, w - 300), 14.5f, "#C9D6E0");
            float bx = M + 34; if (t != null) bx += p.Btn(t.Status.Contains("Check") ? "Biniş kartı" : "Yolculuğu yönet", bx, y + 170, () => { _pnr = t.Pnr; Go(t.Status.Contains("Check") ? "pass" : "trips"); }, true, "ticket") + 10; p.Box(bx, y + 170, 108, 42, "#24415A", 16, "#4A6880"); p.T("Keşfet", bx, y + 180.5f, 14, Pg.White, true, 108, 1); p.Hit(bx, y + 170, 108, 42, "Rotaları keşfet", () => Go("explore"));
            p.Y = SearchBox(p, y + hh + 16, true) + 16; y = p.Y; float rw = 316, lw = w - rw - 16; bool wide = lw > 460; if (!wide) { lw = w; }
            float ch = 262; p.Card(M, y, lw, ch, 18); if (t != null) TripSummary(p, t, M + 22, y + 18, lw - 44); else { p.T("Yaklaşan yolculuğunuz yok", M + 22, y + 24, 19, Pg.Navy, true); p.Wrap("Bir uçuş seçin ya da elinizdeki PNR ile rezervasyonunuzu hesabınıza ekleyin.", M + 22, y + 56, lw - 44, 14); var z = p.Btn("Uçuş ara", M + 22, y + 108, () => Go("search"), true, "search"); p.Btn("PNR ekle", M + 32 + z, y + 108, AddPnr, false, "plus"); }
            float rx = wide ? M + lw + 16 : M, ry = wide ? y : y + ch + 16; if (!wide) rw = w; MilesCard(p, rx, ry, rw, 150); float q = (rw - 16) / 3;
            var quick = new (string, string, Action)[] { ("check", "Check-in", () => { if (t != null) CheckIn(t); else Go("trips"); }), ("bag", "Ek bagaj", () => Run("bag")), ("food", "Menü seç", () => Run("meal")) }; for (int i = 0; i < 3; i++) { var (ic, l, a) = quick[i]; float qx = rx + i * (q + 8); p.Card(qx, ry + 162, q, 100, 14); p.Img(p.Gradient(40, 40, 12, "#E4F2F2", "#D5EBEB"), qx + q / 2 - 20, ry + 178, 40, 40); p.Ico(ic, qx + q / 2 - 10, ry + 188, 20, Pg.Teal); p.T(l, qx, ry + 228, 13.5f, Pg.Navy, true, q, 1); p.Hit(qx, ry + 162, q, 100, l, a); }
            p.Y = ry + 262 + 26; p.T("Fırat'ın rotaları", M, p.Y, 20, Pg.Navy, true); p.Link("Tümünü gör ›", M + w, p.Y + 5, () => Go("explore"), true); p.Y += 40; float dw = (w - 48) / 4; var d4 = ServiceLocator.Data.Destinations.OrderBy(d => Array.IndexOf(new[] { "VAN", "NAV", "ADF", "TZX" }, Code(d)) is var ix && ix < 0 ? 99 : ix).Take(4).ToList(); for (int i = 0; i < d4.Count; i++) DestCard(p, d4[i], M + i * (dw + 16), p.Y, dw, 190); p.Y += 194;
        }
        internal static string PhotoName(Destination d) => PhotoOf(Code(d));
        private static string? _credits;
        private static string Credits => _credits ??= System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "Sehirler", "LISANS.txt") is var f && System.IO.File.Exists(f) ? string.Join(" · ", System.IO.File.ReadAllLines(f).Where(x => x.Contains('|')).Select(x => x.Split('|')).Select(a => $"{a[1].Trim()}: {a[3].Trim()} ({a[4].Trim()})")) + " · Wikimedia Commons" : "Wikimedia Commons";
        private static string Code(Destination d) => d.Subtitle.Length >= 3 ? d.Subtitle[^3..] : "";
        private void DestCard(Pg p, Destination d, float x, float y, float w, float h)
        {
            var c = Code(d); var im = PhotoOf(c) is { Length: > 0 } f ? p.Photo(f, w, h, 18) : null; if (im != null) p.Img(im, x, y, w, h); else { p.Img(p.Gradient(w, h, 18, d.ColorTop, d.ColorBottom, 70), x, y, w, h); p.T(c, x + 18, y + 14, 40, "#FFFFFF", true); }
            p.T(d.Tag, x + 18, y + h - 82, 12, "#E9D5A6", true, w - 36); p.T(d.Name, x + 18, y + h - 64, 18, Pg.White, true, w - 36); var fare = BookingService.LowestFare(c == "IST" ? "ESB" : "IST", c); p.T(fare > 0 ? $"{Money(fare)}'den başlayan" : "Uçuşları gör", x + 18, y + h - 36, 13, "#DCE6EE", false, w - 36); p.Hit(x, y, w, h, d.Name, () => { NewSearch(c); Go("search"); });
        }
        private void MilesCard(Pg p, float x, float y, float w, float h)
        {
            p.Img(p.Gradient(w, h, 18, "#0B1B2C", "#1B4B6A", 25, true), x, y, w, h); p.T("FIRAT MILES", x + 20, y + 17, 12.5f, "#E9D5A6", true); var tier = (_user.MilesTier ?? "Classic").ToUpper(Tr); float tw = p.Measure(tier, 11.5f, true) + 22; p.Img(p.Gradient(tw, 24, 12, "#E9D5A6", "#C9A35A"), x + w - 18 - tw, y + 15, tw, 24); p.T(tier, x + w - 18 - tw, y + 19, 11.5f, "#3B2A0A", true, tw, 1);
            var a = p.T(_user.MilesBalance.ToString("N0", Tr), x + 20, y + h - 90, 32, Pg.White, true); p.T("mil", x + 28 + a, y + h - 70, 14, "#A9BCCB"); p.T(_user.FullName, x + 20, y + h - 36, 13, Pg.White, true); p.T(_user.MilesNumber ?? "", x + w - 160, y + h - 36, 13, "#A9BCCB", false, 140, 2); p.Hit(x, y, w, h, "Fırat Miles kartı", () => Go("miles"));
        }
        private void TripSummary(Pg p, PassengerTrip t, float x, float y, float w)
        {
            p.T("Yaklaşan uçuş", x, y, 13, Pg.Mute); p.Badge(t.Status, x + w, y - 2, true); RouteLine(p, t.From, t.To, t.FromCity, t.ToCity, t.Departure, t.Arrival, t.FlightNo, x, y + 28, w); float fy = y + 128; p.HLine(x, fy - 10, w); float c = w / 4; var f = new[] { ("PNR", t.Pnr), ("Koltuk", t.Seats), ("Yolcu", t.Passengers.ToString()), ("Kabin", t.Cabin) }; for (int i = 0; i < 4; i++) { p.T(f[i].Item1, x + i * c, fy, 12, Pg.Mute); p.T(f[i].Item2, x + i * c, fy + 18, 14.5f, Pg.Navy, true, c - 8); }
            float bx = x, by = fy + 56; bx += p.Btn(t.Status.Contains("Check") ? "Biniş kartı" : "Check-in yap", bx, by, () => { if (t.Status.Contains("Check")) { _pnr = t.Pnr; Go("pass"); } else CheckIn(t); }, true, "check") + 8; var bb = bx; bx += p.Btn("Tarihi değiştir", bx, by, () => ChangePop(t, bb, by - 60), false, "cal") + 8; if (bx + 110 < x + w) p.Btn("Ayrıntılar", bx, by, () => { _pnr = t.Pnr; Go("trips"); }, false);
        }
        private static void RouteLine(Pg p, string from, string to, string fc, string tc, DateTime dep, DateTime arr, string mid, float x, float y, float w)
        {
            p.T(from, x, y, 30, Pg.Navy, true); p.T(to, x + w - 120, y, 30, Pg.Navy, true, 120, 2); p.T($"{fc} · {dep:HH:mm}", x, y + 42, 13.5f, Pg.Soft, true); p.T($"{tc} · {arr:HH:mm}", x + w - 200, y + 42, 13.5f, Pg.Soft, true, 200, 2);
            float lx = x + 92, lw = w - 184; p.Box(lx, y + 21, lw, 2, "#CBD8E0", 1); p.Box(lx - 3, y + 18, 8, 8, Pg.Teal, 4); p.Box(lx + lw - 5, y + 18, 8, 8, Pg.Teal, 4); p.Box(lx + lw / 2 - 17, y + 5, 34, 34, Pg.White, 17); p.Ico("plane", lx + lw / 2 - 12, y + 10, 24, Pg.Teal); p.T(dep.ToString("d MMMM yyyy, dddd", Tr), lx, y + 42, 12.5f, Pg.Mute, false, lw, 1); p.T(mid + " · direkt", lx, y + 60, 12.5f, Pg.Mute, false, lw, 1);
        }

        // ================================================================== uçuş seçimi
        private void Steps(Pg p, int i) { p.Stepper(new[] { "Uçuş", "Yolcular", "Ödeme", "Onay" }, i, M, p.Y, Math.Min(p.W - M * 2, 820)); p.Y += 48; }
        private void SearchPage(Pg p)
        {
            Steps(p, 0); p.Y = SearchBox(p, p.Y, false) + 18; float w = p.W - M * 2; bool ret = _pickReturn; var from = ret ? _q.To : _q.From; var to = ret ? _q.From : _q.To; var day = ret ? _q.Return!.Value : _q.Date;
            p.T($"{(ret ? "Dönüş" : "Gidiş")}: {BookingService.CityOf(from)} → {BookingService.CityOf(to)}", M, p.Y, 20, Pg.Navy, true); if (ret && _out != null) p.Link("Gidişi değiştir", M + w, p.Y + 5, () => { _pickReturn = false; _out = null; RenderPage(); }, true); p.Y += 38;
            float dw = (w - 48) / 7; for (int i = 0; i < 7; i++)
            {
                var d = day.AddDays(i - 3); float x = M + i * (dw + 8); bool on = i == 3, ok = d >= (ret ? _q.Date : DateTime.Today); var f = ok ? BookingService.Search(from, to, d, 1).Select(o => o.Economy).DefaultIfEmpty(0).Min() : 0; p.Box(x, p.Y, dw, 60, on ? Pg.Navy : Pg.White, 12, on ? Pg.Navy : Pg.Line);
                p.T(d.ToString("d MMM ddd", Tr), x, p.Y + 10, 12.5f, on ? "#C9D6E0" : ok ? Pg.Soft : "#B4BDC5", false, dw, 1); p.T(f > 0 ? Money(f) : "—", x, p.Y + 30, 15, on ? Pg.White : ok ? Pg.Navy : "#B4BDC5", true, dw, 1); if (ok && !on) p.Hit(x, p.Y, dw, 60, "Gün · " + d.ToString("d MMMM", Tr), () => { if (ret) _q.Return = d; else { _q.Date = d; if (_q.Return < d) _q.Return = d.AddDays(7); } RenderPage(); });
            }
            p.Y += 78; var all = BookingService.SearchAll(from, to, day, _q.Pax); var shut = all.Where(o => o.Closed != null).OrderBy(o => o.Departure).ToList(); var l = all.Where(o => o.Closed == null).ToList(); l = (_sort == "Saat" ? l.OrderBy(o => o.Departure) : l.OrderBy(o => o.Economy)).ToList(); p.T(l.Count > 0 ? $"{l.Count} direkt uçuş · {_q.Pax} yolcu" : "", M, p.Y + 6, 13.5f, Pg.Soft); float cx = M + w - 12 - p.Measure("Fiyata göre", 13, _sort == "Fiyat") - p.Measure("Saate göre", 13, _sort == "Saat") - 46; foreach (var s in new[] { "Fiyat", "Saat" }) { var ss = s; cx += p.Chip(s == "Fiyat" ? "Fiyata göre" : "Saate göre", cx, p.Y, _sort == s, () => { _sort = ss; RenderPage(); }, "Sırala · " + s) + 6; } p.Y += 46;
            if (l.Count == 0) { p.Card(M, p.Y, w, 120); p.T(from == to ? "Kalkış ve varış aynı olamaz" : "Bu gün için uygun uçuş yok", M, p.Y + 34, 18, Pg.Navy, true, w, 1); p.T(shut.Count > 0 ? "Günün kalan seferleri satışa kapandı. Yukarıdan başka bir gün seçin." : "Yukarıdan başka bir gün veya şehir seçin.", M, p.Y + 64, 14, Pg.Soft, false, w, 1); p.Y += 134; Shut(p, shut, w); return; }
            var min = l.Min(o => o.Economy); foreach (var o in l) { OfferCard(p, o, M, p.Y, w, o.Economy == min); p.Y += 114; }
            Shut(p, shut, w); p.Y += p.Note($"Fiyatlar kişi başıdır ve örnek tarifeden hesaplanır. Ekonomi: {BusinessRules.BaggageKg} kg bagaj, {BusinessRules.CabinBagKg} kg kabin. Tüm saatler Türkiye saatidir. Satış, yurt içinde kalkıştan {SalesRules.CloseDomesticMinutes}, yurt dışında {SalesRules.CloseInternationalMinutes} dakika önce kapanır.", M, p.Y, w);
        }
        /// <summary>Satışa kapalı seferler: uçuşta, satışı kapanmış, iptal veya dolu. Seçilemez.</summary>
        private void Shut(Pg p, List<FlightOffer> l, float w)
        {
            if (l.Count == 0) return; p.T("Satışa kapalı seferler", M, p.Y + 4, 14.5f, Pg.Mute, true); p.Y += 32;
            foreach (var o in l)
            {
                p.Box(M, p.Y, w, 58, "#EFF2F5", 14, "#E0E5EA"); p.Ico(o.Closed == "Uçuşta" ? "plane" : "lock", M + 20, p.Y + 19, 20, "#8A97A3"); p.T($"{o.Departure:HH:mm} – {o.Arrival:HH:mm}", M + 56, p.Y + 11, 16, "#6B7986", true); p.T($"{o.FlightNo} · {BookingService.CityOf(o.From)} → {BookingService.CityOf(o.To)}", M + 56, p.Y + 33, 12.5f, Pg.Mute);
                bool fly = o.Closed == "Uçuşta"; p.Badge(o.Closed!, M + w - (fly ? 190 : 20), p.Y + 17, true); if (fly) { var no = o.FlightNo; p.Link("Uçuşu izle ›", M + w - 20, p.Y + 19, () => { _flightNo = no; _form["status"] = ""; Go("status"); }, true, 13.5f, "Uçuşu izle · " + no); } p.Y += 66;
            }
            p.Y += 4;
        }
        private void OfferCard(Pg p, FlightOffer o, float x, float y, float w, bool best)
        {
            p.Card(x, y, w, 102, 16); float cw = Math.Min(136, w * .17f), rx = x + w - cw * 2 - 26, tx = x + 22, tw = rx - tx - 24; if (best) { p.Box(x + 22, y + 10, 82, 20, "#E7F5EC", 10); p.T("En uygun", x + 22, y + 12.5f, 11.5f, Pg.Green, true, 82, 1); }
            float ty = y + (best ? 34 : 26); p.T(o.Departure.ToString("HH:mm"), tx, ty, 24, Pg.Navy, true); p.T(o.From, tx, ty + 32, 13, Pg.Mute, true); p.T(o.Arrival.ToString("HH:mm"), tx + tw - 80, ty, 24, Pg.Navy, true, 80, 2); p.T(o.To, tx + tw - 80, ty + 32, 13, Pg.Mute, true, 80, 2); float lx = tx + 80, lw = tw - 170; p.Box(lx, ty + 17, lw, 2, "#CBD8E0"); p.Ico("plane", lx + lw / 2 - 9, ty + 9, 18, Pg.Teal); p.T($"{o.Duration} · direkt", lx, ty - 5, 12, Pg.Mute, false, lw, 1); p.T($"{o.FlightNo} · {o.Aircraft}", lx, ty + 32, 12, Pg.Mute, false, lw, 1);
            int i = 0; foreach (var (cab, price) in new[] { ("Ekonomi", o.Economy), ("Business", o.Business) }) { float bx = rx + i++ * (cw + 8); bool on = _q.Cabin == cab; p.Box(bx, y + 13, cw, 76, on ? "#F0F8F8" : Pg.White, 12, on ? Pg.Teal : "#D5DBE1"); p.T(cab, bx, y + 21, 12.5f, Pg.Soft, false, cw, 1); p.T(Money(price), bx, y + 38, 18.5f, Pg.Navy, true, cw, 1); p.T(cab == "Ekonomi" && o.SeatsLeft < 10 ? $"Son {o.SeatsLeft} koltuk" : "Seç", bx, y + 65, 12, o.SeatsLeft < 10 && cab == "Ekonomi" ? Pg.Orange : Pg.Teal, true, cw, 1); var c = cab; p.Hit(bx, y + 13, cw, 76, $"{o.FlightNo} {cab}", () => Choose(o, c)); }
        }
        private void Choose(FlightOffer o, string cabin)
        {
            if (BookingService.Check(o, _q.Pax, DateTime.Now) is { } why) { Dlg.Info(this, "Satışa kapalı", $"{o.FlightNo} seferi için bilet satılamıyor: {why.ToLower(Tr)}."); RenderPage(); return; }
            _q.Cabin = cabin; if (_pickReturn) { if (_out != null && o.Departure < _out.Arrival) { Dlg.Info(this, "Dönüş uçuşu", "Dönüş, gidiş uçuşunun varışından sonra olmalı."); return; } _ret = o; } else { _out = o; _ret = null; if (_q.Return != null) { _pickReturn = true; RenderPage(false); return; } }
            StartBooking(); Go("pax");
        }

        // ================================================================== seyahatler
        private void TripsPage(Pg p)
        {
            var all = Trips(); Heading(p, "Seyahatlerim", $"{all.Count(Active)} yaklaşan · {all.Count(t => !Active(t))} geçmiş yolculuk"); p.Btn("PNR ekle", p.W - M - 124, 34, AddPnr, false, "plus", 42, 124); float w = p.W - M * 2, lw = Math.Min(310, w * .36f), x = M + lw + 16, rw = w - lw - 16, top = p.Y; var cur = all.FirstOrDefault(t => _pnr != "" && t.Pnr + t.FlightNo == _pnr) ?? all.FirstOrDefault(t => t.Pnr == _pnr) ?? Upcoming().FirstOrDefault() ?? all.FirstOrDefault(); float y = top;
            foreach (var (n, q) in new[] { ("Yaklaşan", all.Where(Active).OrderBy(t => t.Departure)), ("Geçmiş ve iptal", all.Where(t => !Active(t)).OrderByDescending(t => t.Departure)) })
            {
                var l = q.Take(12).ToList(); if (l.Count == 0) continue; p.T(n, M + 2, y, 13.5f, Pg.Mute, true); y += 26;
                foreach (var t in l) { bool on = t == cur; p.Box(M, y, lw, 78, on ? "#EAF5F5" : Pg.White, 14, on ? Pg.Teal : Pg.Line); p.T($"{t.FromCity} → {t.ToCity}", M + 16, y + 11, 15, Pg.Navy, true, lw - 32); p.T($"{t.FlightNo} · {t.Departure.ToString("d MMM yyyy HH:mm", Tr)}", M + 16, y + 33, 12.5f, Pg.Mute); p.Badge(t.Status, M + lw - 14, y + 48, true); p.T(t.Pnr, M + 16, y + 53, 12.5f, Pg.Soft, true); p.Hit(M, y, lw, 78, $"Yolculuk · {t.FlightNo} {t.Pnr}", () => { _pnr = t.Pnr + t.FlightNo; RenderPage(); }); y += 86; } y += 8;
            }
            if (cur == null) { p.Card(M, top, w, 160); p.T("Henüz yolculuğunuz yok", M, top + 40, 19, Pg.Navy, true, w, 1); p.Btn("Uçuş ara", M + w / 2 - 70, top + 84, () => Go("search"), true, "search", 42, 140); p.Y = top + 180; return; }
            var c = cur; bool act = Active(c); float h = act ? 430 : 270; var req = Db?.Set<ActionItem>().Where(i => i.CreatedBy == _user.Id && i.Detail.Contains(c.Pnr)).OrderByDescending(i => i.CreatedAt).Take(6).ToList() ?? new(); h += req.Count * 46 + (req.Count > 0 ? 40 : 0); p.Card(x, top, rw, h, 18); float ix = x + 24, iw = rw - 48, iy = top + 20;
            p.T($"PNR {c.Pnr}", ix, iy, 15, Pg.Navy, true); p.Badge(c.Status, ix + iw, iy - 2, true); RouteLine(p, c.From, c.To, c.FromCity, c.ToCity, c.Departure, c.Arrival, c.FlightNo, ix, iy + 36, iw); iy += 138; p.HLine(ix, iy - 8, iw); var b = Db?.Set<Booking>().FirstOrDefault(z => z.Pnr == c.Pnr); var fs = new[] { ("Koltuk", c.Seats), ("Yolcu", c.Passengers.ToString()), ("Kabin", c.Cabin), ("Ödenen", b?.AmountText ?? "—") }; for (int i = 0; i < 4; i++) { p.T(fs[i].Item1, ix + i * iw / 4, iy + 4, 12, Pg.Mute); p.T(fs[i].Item2, ix + i * iw / 4, iy + 22, 14.5f, Pg.Navy, true, iw / 4 - 8); } iy += 62;
            if (act)
            {
                float gw = (iw - 24) / 3; var acts = new (string, string, string, Action<float, float>)[] { ("seat", c.Status.Contains("Check") ? "Koltuğu değiştir" : "Check-in yap", c.Status.Contains("Check") ? "Koltuk haritasından seçin" : "Belge, koltuk, bagaj ve beyan", (_, _) => CheckIn(c)), ("ticket", "Biniş kartı", c.Status.Contains("Check") ? "Görüntüle ve yazdır" : "Check-in sonrası açılır", (_, _) => { _pnr = c.Pnr + c.FlightNo; if (c.Status.Contains("Check")) Go("pass"); else Dlg.Info(this, "Biniş kartı", "Biniş kartı check-in tamamlanınca açılır."); }), ("cal", "Tarihi değiştir", $"Ücret {Money(BusinessRules.DateChangeFee)} + fark", (a, d) => ChangePop(c, a, d)), ("bag", "Ek bagaj", $"kg başına {Money(BusinessRules.ExtraBagPerKg)}", (_, _) => Run("bag")), ("food", "Özel menü", "Tercihinizi iletin", (_, _) => Run("meal")), ("bell", "Hatırlatıcı", "Takvim dosyası oluştur", (_, _) => Remind(c)) };
                for (int i = 0; i < 6; i++) { var (ic, t1, s1, a) = acts[i]; float ax = ix + i % 3 * (gw + 12), ay = iy + i / 3 * 76; p.Box(ax, ay, gw, 66, Pg.White, 12, "#D5DBE1"); p.Ico(ic, ax + 14, ay + 22, 22, Pg.Teal); p.T(t1, ax + 46, ay + 13, 13.5f, Pg.Navy, true, gw - 52); p.T(s1, ax + 46, ay + 34, 12, Pg.Mute, false, gw - 52); p.Hit(ax, ay, gw, 66, t1, () => a(ax, ay + 70)); } iy += 160; p.Link("Yolculuğu iptal et ve iade iste", ix, iy, () => CancelTrip(c)); iy += 36;
            }
            else { p.Btn("Aynı rotayı yeniden ara", ix, iy, () => { NewSearch(c.To); _q.From = c.From; Go("search"); }, false, "search"); iy += 54; }
            if (req.Count > 0) { p.T("Ek hizmet talepleri", ix, iy, 14, Pg.Navy, true); iy += 30; foreach (var r in req) { p.HLine(ix, iy - 4, iw); p.T(r.Kind.Replace("Yolcu · ", "") + " · " + r.Title, ix, iy + 6, 13.5f, Pg.Ink, false, iw - 130); p.Badge(r.Status, ix + iw, iy + 3, true); iy += 46; } }
            p.Y = Math.Max(y, top + h) + 10;
        }
        private PassengerTrip? Picked() => Trips().FirstOrDefault(t => t.Pnr + t.FlightNo == _pnr) ?? Trips().FirstOrDefault(t => t.Pnr == _pnr) ?? Upcoming().FirstOrDefault();
        private void CancelTrip(PassengerTrip t) { if (NoDb() || !Dlg.Ask(this, "İptal ve iade", $"PNR {t.Pnr} · {t.FlightNo} {t.FromCity} → {t.ToCity}\n\nBu PNR'daki tüm uçuşlar iptal edilir. İptal kesintisi {Money(BusinessRules.CancelFee)}. Devam edilsin mi?")) return; BookingService.Cancel(t); Dlg.Info(this, "İptal edildi", "Yolculuk iptal edildi, iade kaydı oluşturuldu. Gerçek para iadesi ödeme altyapısı bağlandığında yapılır."); }
        private void ChangePop(PassengerTrip t, float x, float y, DateTime? go = null)
        {
            if (go != null) { Change(t, go.Value); return; } _month = new DateTime(t.Departure.Year, t.Departure.Month, 1); Calendar(_main, x, y, t.From, t.To, t.Departure.Date, DateTime.Today.AddDays(1), "Yeni uçuş tarihi", d => { ClosePop(); Change(t, d); });
        }
        private void Change(PassengerTrip t, DateTime d)
        {
            if (NoDb() || d.Date == t.Departure.Date) return; var o = BookingService.Search(t.From, t.To, d, t.Passengers).OrderBy(z => Math.Abs((z.Departure.TimeOfDay - t.Departure.TimeOfDay).TotalMinutes)).FirstOrDefault(); if (o == null) { Dlg.Info(this, "Tarih değişikliği", "Bu gün için uygun uçuş yok."); return; }
            if (!Dlg.Ask(this, "Tarih değişikliği", $"{t.FromCity} → {t.ToCity}\nEski: {t.FlightNo} · {t.Departure.ToString("d MMMM HH:mm", Tr)}\nYeni: {o.FlightNo} · {o.Departure.ToString("d MMMM HH:mm", Tr)}\n\nDeğişiklik ücreti {Money(BusinessRules.DateChangeFee * t.Passengers)}. Koltuk seçiminiz sıfırlanır. Onaylıyor musunuz?")) return;
            t.FlightNo = o.FlightNo; t.Departure = o.Departure; t.Arrival = o.Arrival; t.Seats = "Seçilmedi"; t.Status = "Onaylı"; Db!.Update(t, t.Pnr + " tarih değişikliği"); Db.Insert(new ActionItem { Kind = "Yolcu · Tarih değişikliği", Title = $"{o.Departure.ToString("d MMMM HH:mm", Tr)} · {Money(BusinessRules.DateChangeFee * t.Passengers)}", Detail = $"PNR {t.Pnr} · {o.FlightNo}", Status = "Alındı", CreatedBy = _user.Id, Assignee = "Müşteri hizmetleri" }); _pnr = t.Pnr + t.FlightNo; Go("trips");
        }

        // ================================================================== koltuk haritası
        private static bool Taken(string flight, DateTime day, string seat) => BookingService.StableHash(flight + day.ToString("yyyyMMdd") + seat) % 100 < 46 || ServiceLocator.Data is DbErpDataService db && db.Set<PassengerTrip>().Any(t => t.FlightNo == flight && t.Departure.Date == day.Date && t.Status != "İptal" && t.Seats.Split(' ').Contains(seat));
        /// <summary>Uçak yönü sola bakan yatay koltuk haritası.</summary>
        private float SeatMap(Pg p, string flight, DateTime day, bool business, int count, float x, float y, float w, Action changed)
        {
            int r0 = business ? 1 : 5, r1 = business ? 4 : 30, n = r1 - r0 + 1; float s = Math.Min(business ? 46 : 30, (w - 130) / n - 4), cell = s + 4, h = cell * 6 + 30, mw = n * cell + 110, ox = x + (w - mw) / 2; p.Box(ox, y, mw, h + 24, "#F7FAFB", 70, "#D5DBE1"); float sx = ox + 74; var cols = "ABCDEF";
            for (int c = 0; c < 6; c++) { float cy = y + 12 + c * cell + (c > 2 ? 24 : 0); p.T(cols[c].ToString(), sx - 24, cy + s / 2 - 9, 12.5f, Pg.Mute, true, 18, 1); if (business && c is 1 or 4) continue; for (int r = r0; r <= r1; r++) { var id = r + cols[c].ToString(); bool sel = _seats.Contains(id), full = !sel && Taken(flight, day, id), xl = r is 12 or 14; float cx = sx + (r - r0) * cell; p.Box(cx, cy, s, s, sel ? Pg.Teal : full ? "#D9DFE4" : xl ? "#FFF4DC" : Pg.White, s / 4.5f, sel ? Pg.Teal : full ? "#D9DFE4" : xl ? "#E2B95B" : "#9FC9CB"); if (sel) p.T((_seats.IndexOf(id) + 1).ToString(), cx, cy + s / 2 - 9, 12.5f, Pg.White, true, s, 1); if (!full) p.Hit(cx, cy, s, s, "Koltuk " + id, () => { if (!_seats.Remove(id)) { if (_seats.Count >= count) _seats.RemoveAt(0); _seats.Add(id); } changed(); }); } }
            for (int r = r0; r <= r1; r++) if (n < 10 || r % 2 == 0) p.T(r.ToString(), sx + (r - r0) * cell, y + 12 + 3 * cell + 3, 11.5f, Pg.Mute, false, s, 1); float ly = y + h + 38, lx = x; foreach (var (f, b, t) in new[] { (Pg.White, "#9FC9CB", "Boş"), (Pg.Teal, Pg.Teal, "Seçiminiz"), ("#FFF4DC", "#E2B95B", "Geniş diz mesafesi"), ("#D9DFE4", "#D9DFE4", "Dolu") }) { p.Box(lx, ly + 1, 16, 16, f, 4, b); lx += p.T(t, lx + 23, ly, 12.5f, Pg.Soft) + 46; } return h + 66;
        }
        /// <summary>Otomatik test: iki kişilik bir yolculuğun check-in işlemini yapıp biniş kartını açar.</summary>
        internal void TestPass() { var t = Trips().First(x => x.Upcoming && x.Passengers == 2 && x.Seats.Contains("12A")); BookingService.CheckIn(t, t.Seats); _pnr = t.Pnr; Go("pass"); }
        private int _passNo; private string _passKey = ""; private Bitmap? _passImg;
        private void PassPage(Pg p)
        {
            var t = Picked(); if (t == null) { Go("trips"); return; } Heading(p, "Biniş kartı", $"{t.FlightNo} · PNR {t.Pnr}"); if (!t.Status.Contains("Check")) { p.Y += p.Note("Biniş kartı check-in tamamlanınca oluşur.", M, p.Y, p.W - M * 2, true) + 14; p.Btn("Check-in yap", M, p.Y, () => CheckIn(t), true, "check"); p.Y += 50; return; }
            if (_ciDone == t.Pnr + t.FlightNo) p.Y += p.Note($"Check-in tamamlandı. {t.Departure.AddMinutes(-40):HH:mm}'da başlayacak biniş için kapıda hazır olun. İyi uçuşlar!", M, p.Y, Math.Min(p.W - M * 2, 1120), false, "check") + 14;
            float w = Math.Min(p.W - M * 2, 1120), h = w * BoardingPass.CardH / BoardingPass.CardW, x = M; int n = Math.Max(1, t.Passengers); _passNo = Math.Clamp(_passNo, 0, n - 1);
            if (n > 1) { for (int i = 0; i < n; i++) { int k = i; x += p.Chip($"{i + 1}. yolcu", x, p.Y, _passNo == i, () => { _passNo = k; RenderPage(); }) + 8; } p.Y += 48; }
            var key = $"{t.Pnr}{t.FlightNo}{t.Seats}{_passNo}{S(w)}"; if (_passKey != key) { _passImg = new BoardingPass(t, _user, _passNo).ToBitmap(S(w)); _passKey = key; } p.Img(_passImg, M, p.Y, w, h); p.Y += h + 18;
            float bx = M + p.Btn("PDF olarak aç", M, p.Y, () => Dlg.Launch(BoardingPass.ToPdf(t, _user)), true, "print") + 10; p.Btn("Koltuğu değiştir", bx, p.Y, () => CheckIn(t), false, "seat"); p.Y += 50;
        }

        // ================================================================== keşfet, mil, durum
        private void ExplorePage(Pg p)
        {
            Heading(p, "Keşfet", "Önümüzdeki iki haftanın en düşük ücretleriyle rotalarımız"); float w = p.W - M * 2, x = M; foreach (var f in new[] { "Tümü", "Yurt içi", "Yurt dışı" }) { var ff = f; x += p.Chip(f, x, p.Y, _filter == f, () => { _filter = ff; RenderPage(); }) + 8; } p.Y += 50; var l = ServiceLocator.Data.Destinations.Where(d => _filter == "Tümü" || d.Domestic == (_filter == "Yurt içi")).OrderByDescending(d => d.Domestic).ThenBy(d => Array.IndexOf(new[] { "VAN", "NAV", "ADF", "TZX" }, Code(d)) is var ix && ix < 0 ? 99 : ix).ToList(); int n = w > 900 ? 3 : 2; float cw = (w - 16 * (n - 1)) / n; for (int i = 0; i < l.Count; i++) DestCard(p, l[i], M + i % n * (cw + 16), p.Y + i / n * 246, cw, 230); p.Y += (l.Count + n - 1) / n * 246; p.Y += p.Wrap("Fotoğraflar: " + Credits, M, p.Y + 4, w, 11.5f, Pg.Mute); p.Y += 20;
        }
        private void MilesPage(Pg p)
        {
            Heading(p, "Fırat Miles", $"{_user.MilesTier ?? "Classic"} üye · üyelik no {_user.MilesNumber ?? "—"}"); float w = p.W - M * 2, lw = Math.Min(380, w * .4f), x = M + lw + 16, rw = w - lw - 16, y = p.Y; MilesCard(p, M, y, lw, 200); var ms = Miles(); int yr = ms.Where(m => m.Miles > 0 && m.Date > DateTime.Today.AddYears(-1)).Sum(m => m.Miles), goal = yr < BusinessRules.GoldMiles ? BusinessRules.GoldMiles : BusinessRules.EliteMiles;
            p.Card(M, y + 216, lw, 108, 16); p.T("Son 12 ayda kazanılan · statü eşiği", M + 20, y + 232, 13.5f, Pg.Soft); p.T($"{yr.ToString("N0", Tr)} / {goal.ToString("N0", Tr)} mil", M + 20, y + 253, 18, Pg.Navy, true); p.Box(M + 20, y + 290, lw - 40, 10, "#E8EDF1", 5); p.Box(M + 20, y + 290, Math.Max(10, (lw - 40) * Math.Min(1f, yr / (float)goal)), 10, Pg.Teal, 5);
            p.T("Statü ayrıcalıkları", x, y - 2, 16, Pg.Navy, true); var tiers = new[] { ("Classic", "Üyelikle başlar", new[] { "Her uçuşta mil", "Online check-in" }), ("Gold", $"Yılda {BusinessRules.GoldMiles.ToString("N0", Tr)} mil", new[] { "Öncelikli check-in", "Ek bagaj hakkı" }), ("Elite", $"Yılda {BusinessRules.EliteMiles.ToString("N0", Tr)} mil", new[] { "Lounge erişimi", "Yükseltme önceliği" }) }; float tw = (rw - 24) / 3; for (int i = 0; i < 3; i++) { var (n, s, a) = tiers[i]; bool on = string.Equals(_user.MilesTier ?? "Classic", n, StringComparison.OrdinalIgnoreCase); float tx = x + i * (tw + 12), ty = y + 30; if (on) p.Img(p.Gradient(tw, 146, 16, Pg.Navy, "#1B4B6A", 40), tx, ty, tw, 146); else p.Card(tx, ty, tw, 146, 16); p.T(n, tx + 16, ty + 14, 16, on ? Pg.White : Pg.Navy, true); if (on) p.T("Statünüz", tx + tw - 90, ty + 17, 12, "#E9D5A6", true, 76, 2); p.T(s, tx + 16, ty + 38, 12.5f, on ? "#C9D6E0" : Pg.Mute, false, tw - 24); for (int k = 0; k < a.Length; k++) { p.Ico("check", tx + 14, ty + 74 + k * 28, 16, on ? "#8FD6D9" : Pg.Teal); p.T(a[k], tx + 36, ty + 73 + k * 28, 13, on ? Pg.White : Pg.Ink, false, tw - 46); } }
            float hy = y + 196; p.T("Mil harcayın", x, hy, 16, Pg.Navy, true); hy += 30; var sp = new (string, string, string, Action)[] { ("plane", "Ödül bileti", $"{BusinessRules.AwardTicketFrom.ToString("N0", Tr)} milden", () => { NewSearch(null); Go("search"); }), ("star", "Kabin yükseltme", "Teklif verin", () => Request("Yükseltme teklifi", "Business sınıfı için teklifiniz (₺):", "2500")), ("plus", "Mil satın al", "Talep oluşturun", () => Request("Mil satın alma", "Kaç mil almak istiyorsunuz?", "5000")) }; for (int i = 0; i < 3; i++) { var (ic, n, s, a) = sp[i]; float tx = x + i * (tw + 12); p.Card(tx, hy, tw, 98, 16); p.Ico(ic, tx + 16, hy + 16, 24, Pg.Teal); p.T(n, tx + 16, hy + 48, 14.5f, Pg.Navy, true, tw - 24); p.T(s, tx + 16, hy + 69, 12.5f, Pg.Mute, false, tw - 24); p.Hit(tx, hy, tw, 98, n, a); }
            p.Y = y + 344; p.T("Mil hareketleri", M, p.Y, 16, Pg.Navy, true); p.Y += 32; if (ms.Count == 0) { p.T("Henüz mil hareketiniz yok.", M, p.Y, 14, Pg.Soft); p.Y += 30; return; } var l = ms.OrderByDescending(m => m.Date).Take(15).ToList(); p.Card(M, p.Y, w, l.Count * 52 + 8, 16); float ly = p.Y + 4; foreach (var m in l) { if (m != l[0]) p.HLine(M + 20, ly, w - 40); p.T(m.Title, M + 20, ly + 8, 14, Pg.Ink, true, w - 220); p.T(m.Date.ToString("d MMMM yyyy", Tr), M + 20, ly + 28, 12.5f, Pg.Mute); p.T(m.Miles.ToString("+#,0;−#,0", Tr), M + w - 160, ly + 16, 15, m.Miles > 0 ? Pg.Green : Pg.Red, true, 140, 2); ly += 52; } p.Y = ly + 10;
        }
        private void StatusPage(Pg p)
        {
            Heading(p, "Uçuş durumu", "Günlük uçuş planından; sefer no veya şehir yazıp Enter'a basın"); float w = p.W - M * 2; p.Input("Sefer no veya şehir", "status", M, p.Y, Math.Min(420, w), "XY 2118, Ankara…", "", false, "search"); p.Btn("Bul", M + Math.Min(420, w) + 10, p.Y, () => { _main.Harvest(_form); _flightNo = ""; RenderPage(); }, true, null, 56, 90); p.Y += 74; var q = AssistantEngine.Norm(_form.GetValueOrDefault("status", "").Trim()); var fl = ServiceLocator.Data.Traffic.Board; var nowT = DateTime.Now; var l = fl.Where(f => q == "" || f.FlightNo.Replace(" ", "").ToLowerInvariant().Contains(q.Replace(" ", "")) || AssistantEngine.Norm(BookingService.CityOf(f.From)).Contains(q) || AssistantEngine.Norm(BookingService.CityOf(f.To)).Contains(q)).Where(f => q != "" || f.Status != "İndi").OrderBy(f => f.Status == "İndi" ? 1 : 0).ThenBy(f => Math.Abs(((f.Etd ?? f.Std) - nowT).TotalMinutes)).Take(16).OrderBy(f => f.Etd ?? f.Std).ToList(); var f0 = fl.FirstOrDefault(f => f.FlightNo == _flightNo) ?? l.FirstOrDefault();
            var bad = ServiceLocator.Data.WinterStatus.Where(z => z.Status != "Açık").ToList(); if (bad.Count > 0) p.Y += p.Note("Hava uyarısı: " + string.Join(" · ", bad.Select(z => $"{z.Name}: {z.Status}")), M, p.Y, w, true) + 14; if (f0 == null) { p.T("Eşleşen sefer bulunamadı.", M, p.Y, 15, Pg.Soft); p.Y += 40; return; }
            p.Card(M, p.Y, w, 196, 18); var dep = f0.Etd ?? f0.Std; var lv = ServiceLocator.Data.LiveFlights.FirstOrDefault(z => z.FlightNo == f0.FlightNo); p.T(f0.FlightNo, M + 24, p.Y + 18, 17, Pg.Navy, true); p.Badge(f0.Status, M + w - 24, p.Y + 17, true); float x = M + 24, iw = w - 48, y = p.Y + 54; p.T(f0.From, x, y, 28, Pg.Navy, true); p.T(f0.To, x + iw - 110, y, 28, Pg.Navy, true, 110, 2); p.T(BookingService.CityOf(f0.From), x, y + 38, 13, Pg.Soft); p.T(BookingService.CityOf(f0.To), x + iw - 200, y + 38, 13, Pg.Soft, false, 200, 2); float bx = x + 96, bw = iw - 200, pr = lv != null ? (float)lv.Progress : f0.Status.Contains("İndi") ? 1 : 0; p.Box(bx, y + 18, bw, 6, "#E1E8ED", 3); if (pr > 0) p.Box(bx, y + 18, bw * pr, 6, Pg.Teal, 3); p.Box(bx + bw * pr - 15, y + 6, 30, 30, Pg.White, 15, Pg.Teal); p.Ico("plane", bx + bw * pr - 9, y + 12, 18, Pg.Teal);
            var fs = new[] { ("Planlanan", f0.Std.ToString("HH:mm")), ("Tahmini kalkış", dep.ToString("HH:mm")), ("Kapı", f0.Gate), (lv != null ? "Tahmini varış" : "Rötar", lv != null ? lv.Eta.ToString("HH:mm") : f0.DelayMinutes > 0 ? f0.DelayMinutes + " dk" : "Yok"), (lv != null ? lv.Phase : "Uçak", lv != null ? $"{lv.AltitudeFt.ToString("N0", Tr)} ft · {(int)(lv.GroundSpeedKt * 1.852)} km/sa" : f0.AircraftType) }; for (int i = 0; i < 5; i++) { p.T(fs[i].Item1, x + i * iw / 5, y + 82, 12, Pg.Mute); p.T(fs[i].Item2, x + i * iw / 5, y + 99, 15.5f, Pg.Navy, true, iw / 5 - 6); } p.Y += 214;
            p.Card(M, p.Y, w, l.Count * 54 + 8, 16); float ly = p.Y + 4; foreach (var f in l) { var ff = f; if (f == f0) p.Box(M + 6, ly + 2, w - 12, 50, "#EAF5F5", 10); else if (f != l[0]) p.HLine(M + 20, ly, w - 40); p.T(f.FlightNo, M + 20, ly + 16, 14.5f, Pg.Navy, true); p.T($"{BookingService.CityOf(f.From)} → {BookingService.CityOf(f.To)}", M + 110, ly + 16, 14, Pg.Ink, false, w * .4f); p.T((f.Etd ?? f.Std).ToString("HH:mm"), M + w * .58f, ly + 16, 14.5f, Pg.Navy, true); p.T("Kapı " + f.Gate, M + w * .68f, ly + 16, 13.5f, Pg.Mute); p.Badge(f.Status, M + w - 20, ly + 14, true); p.Hit(M + 6, ly + 2, w - 12, 50, "Sefer · " + f.FlightNo, () => { _flightNo = ff.FlightNo; RenderPage(); }); ly += 54; } p.Y = ly + 10;
            p.Btn("Bu uçuşu takip et", M, p.Y, () => SaveRequest("Uçuş takibi", f0.FlightNo), false, "bell"); p.Y += 50;
        }

        // ================================================================== yardım, hesap
        private static readonly (string Q, string A)[] Faq =
        {
            ("Nasıl bilet alırım?", "Ana sayfadaki arama kutusunda şehir, tarih ve yolcu sayısını seçip Ara'ya basın. Uçuşu ve kabini seçtikten sonra yolcu bilgileri, ekstralar ve ödeme adımları gelir."), ("Bagaj hakkım ne kadar?", $"Ekonomi biletinde kişi başı {BusinessRules.BaggageKg} kg kayıtlı bagaj ve {BusinessRules.CabinBagKg} kg kabin bagajı vardır. Ek bagajı bilet alırken veya Seyahatlerim sayfasından ekleyebilirsiniz."), ("Check-in ne zaman açılır?", "Kalkıştan 24 saat önce açılır, 60 dakika önce kapanır. Koltuğunuzu check-in açılmadan da seçebilirsiniz."),
            ("Uçuşumu nasıl değiştiririm?", $"Seyahatlerim › yolculuğu seçin › Tarihi değiştir. Takvimde yeni günü seçin. Değişiklik ücreti kişi başı {BusinessRules.DateChangeFee:N0} liradır."), ("İptal ve iade nasıl olur?", $"Seyahatlerim › Yolculuğu iptal et ve iade iste. İptal kesintisi {BusinessRules.CancelFee:N0} liradır."), ("Ödeme güvenli mi?", "Kart bilgileri kaydedilmez. Kart altyapısı henüz bankaya bağlanmadığı için bu sürümde gerçek tahsilat yapılmaz."),
        };
        private void HelpPage(Pg p)
        {
            Heading(p, "Yardım merkezi", "Sık sorulan sorular ve destek"); float w = p.W - M * 2; for (int i = 0; i < Faq.Length; i++) { int k = i; bool on = _faq == i; float h = on ? 64 + new Pg(w, Zoom).Wrap(Faq[i].A, 0, 0, w - 90, 14) : 56; p.Card(M, p.Y, w, h, 14); p.T(Faq[i].Q, M + 22, p.Y + 17, 15.5f, Pg.Navy, true, w - 90); p.Ico(on ? "min" : "down", M + w - 42, p.Y + 18, 20, Pg.Teal); if (on) p.Wrap(Faq[i].A, M + 22, p.Y + 48, w - 90, 14); p.Hit(M, p.Y, w, h, Faq[i].Q, () => { _faq = on ? -1 : k; RenderPage(); }); p.Y += h + 10; }
            p.Y += 10; p.Img(p.Gradient(w, 104, 18, Pg.Navy, "#17616B", 10), M, p.Y, w, 104); p.T("Aradığınızı bulamadınız mı?", M + 26, p.Y + 24, 18, Pg.White, true); p.T("Fırat Asistan'a yazın ya da müşteri hizmetlerine talep bırakın.", M + 26, p.Y + 52, 14, "#C9D6E0"); p.Btn("Talep bırak", M + w - 170, p.Y + 31, () => Request("Müşteri hizmetleri", "Size nasıl yardımcı olabiliriz?", ""), false, null, 42, 144); p.Y += 118;
        }
        private void SettingsPage(Pg p)
        {
            Heading(p, "Hesap ve ayarlar", _user.Id); float w = p.W - M * 2; p.Card(M, p.Y, w, 96, 18); p.Img(p.Gradient(56, 56, 28, "#E9D5A6", "#C9A35A", 45), M + 22, p.Y + 20, 56, 56); p.T(_user.Initials, M + 22, p.Y + 36, 18, "#3B2A0A", true, 56, 1); p.T(_user.FullName, M + 96, p.Y + 23, 18, Pg.Navy, true); p.T($"{_user.MilesTier ?? "Classic"} üye · {_user.MilesNumber}", M + 96, p.Y + 49, 13.5f, Pg.Mute); float bx = M + w - 22 - 132; p.Btn("Çıkış yap", bx, p.Y + 27, SignOut, false, "logout", 42, 132); p.Btn("Şifremi değiştir", bx - 178, p.Y + 27, ChangePassword, false, "key", 42, 168); p.Y += 118;
            p.T("Taleplerim", M, p.Y, 18, Pg.Navy, true); p.Y += 36; var l = Db?.Set<ActionItem>().Where(i => i.CreatedBy == _user.Id).OrderByDescending(i => i.CreatedAt).Take(20).ToList() ?? new(); if (l.Count == 0) { p.T("Henüz talebiniz yok.", M, p.Y, 14, Pg.Soft); p.Y += 30; return; } p.Card(M, p.Y, w, l.Count * 58 + 8, 16); float y = p.Y + 4;
            foreach (var r in l) { var rr = r; if (r != l[0]) p.HLine(M + 20, y, w - 40); p.T(r.Kind.Replace("Yolcu · ", ""), M + 20, y + 10, 14.5f, Pg.Navy, true, w * .3f); p.T(r.CreatedAt.ToString("d MMM yyyy HH:mm", Tr), M + 20, y + 32, 12, Pg.Mute); p.T(r.Title, M + w * .33f, y + 10, 14, Pg.Ink, false, w * .34f); p.T(r.Detail, M + w * .33f, y + 32, 12, Pg.Mute, false, w * .34f); p.Badge(r.Status, M + w - 130, y + 17, true); p.Link("Geri çek", M + w - 24, y + 19, () => { if (Dlg.Ask(this, "Talebi geri çek", $"\"{rr.Title}\" talebi geri çekilsin mi?")) Db!.Delete(rr); }, true, 13, "Geri çek · " + r.Title); y += 58; } p.Y = y + 10;
        }

        // ================================================================== kayıt işlemleri
        private void Request(string kind, string prompt, string def) { if (NoDb()) return; var t = Upcoming().FirstOrDefault(); var v = Dlg.Text(kind, (t != null && kind is "Ek bagaj" or "Özel menü" or "Yükseltme teklifi" or "Özel yardım" ? $"{t?.FlightNo} · {t?.FromCity} → {t?.ToCity}\n" : "") + prompt, def); if (v != null) SaveRequest(kind, v); }
        private void SaveRequest(string kind, string v)
        {
            if (NoDb()) return; var t = Picked(); Db!.Insert(new ActionItem { Kind = "Yolcu · " + kind, Title = v, Detail = t == null || !Active(t) ? "" : $"PNR {t.Pnr} · {t.FlightNo}", Status = "Alındı", CreatedBy = _user.Id, Assignee = "Müşteri hizmetleri" }, $"{_user.FullName} · {kind}"); Dlg.Info(this, kind, "Talebiniz kaydedildi. Durumunu Hesap ve ayarlar sayfasındaki Taleplerim bölümünden izleyebilirsiniz.");
        }
        private void Remind(PassengerTrip t)
        {
            var path = Dlg.SaveAs(this, "Takvim dosyası (*.ics)|*.ics", $"{t.FlightNo} check-in.ics"); if (path == null) return; string U(DateTime d) => d.ToUniversalTime().ToString("yyyyMMdd'T'HHmmss'Z'");
            System.IO.File.WriteAllText(path, $"BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//Firat Hava Yollari//TR\r\nBEGIN:VEVENT\r\nUID:{t.Pnr}@firat\r\nDTSTAMP:{U(DateTime.Now)}\r\nDTSTART:{U(t.Departure.AddHours(-24))}\r\nDTEND:{U(t.Departure.AddHours(-23.5))}\r\nSUMMARY:{t.FlightNo} check-in açıldı\r\nDESCRIPTION:PNR {t.Pnr}\r\nEND:VEVENT\r\nEND:VCALENDAR\r\n"); Dlg.Launch(path);
        }
        private void AddPnr()
        {
            if (NoDb()) return; var pnr = Dlg.Text("Rezervasyon ekle", "PNR (6 karakter):"); if (pnr == null) return; var sur = Dlg.Text("Rezervasyon ekle", "Yolcu soyadı:"); if (sur == null) return;
            var b = Db!.Set<Booking>().FirstOrDefault(x => x.Pnr.Equals(pnr, StringComparison.OrdinalIgnoreCase) && AssistantEngine.Norm(x.LeadPassenger).Contains(AssistantEngine.Norm(sur))); if (b == null) { Dlg.Info(this, "Rezervasyon ekle", "PNR ve soyadıyla eşleşen rezervasyon bulunamadı."); return; } if (Trips().Any(t => t.Pnr == b.Pnr)) { Dlg.Info(this, "Rezervasyon ekle", "Bu rezervasyon zaten seyahatlerinizde."); return; }
            var ap = System.Text.RegularExpressions.Regex.Matches(b.Itinerary, "[A-Z]{3}").Select(m => m.Value).ToArray(); var parts = b.FirstFlight.Split('·'); var dep = DateTime.Today.AddDays(1); if (parts.Length > 1 && DateTime.TryParseExact(parts[1].Trim(), "dd.MM HH:mm", Tr, System.Globalization.DateTimeStyles.None, out var d0)) { dep = d0; if (dep < DateTime.Today) dep = dep.AddYears(1); } string A(int i) => ap.Length > i ? ap[i] : "";
            Db.Insert(new PassengerTrip { UserId = _user.Id, Pnr = b.Pnr, FlightNo = parts[0].Trim(), From = A(0), FromCity = BookingService.CityOf(A(0)), To = A(1), ToCity = BookingService.CityOf(A(1)), Departure = dep, Arrival = dep.AddHours(2), Cabin = b.Cabin == "C" ? "Business" : "Ekonomi", Seats = "Seçilmedi", Passengers = b.Pax, Upcoming = true, Status = "Onaylı" }, b.Pnr); _pnr = b.Pnr; Go("trips");
        }
        private void ChangePassword() { if (NoDb()) return; using var f = new PasswordForm(); if (f.ShowDialog(this) != DialogResult.OK) return; if (!Db!.VerifyPassword(_user.Id, f.Current)) { Dlg.Info(this, "Şifre", "Mevcut şifre hatalı."); return; } Db.SetPassword(_user.Id, f.New); Dlg.Info(this, "Şifre", "Şifreniz değiştirildi."); }
    }
}
