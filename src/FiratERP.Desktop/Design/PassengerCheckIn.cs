using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using FiratERP.Core.Logic;
using FiratERP.Core.Models;
using FiratERP.Core.Services;
using FiratERP.Desktop.Data;

namespace FiratERP.Desktop.Design
{
    /// <summary>Online check-in: yolcu ve belge → koltuk → bagaj → güvenlik beyanı → onay. Belge numarasının yalnız son dört hanesi kaydedilir.</summary>
    public partial class PassengerWindow
    {
        private sealed class CheckInState { public string Key = ""; public int Step; public bool Edit, Err, Forbidden, OwnBags; public string Error = ""; public string[] Names = Array.Empty<string>(), Doc = Array.Empty<string>(), Assist = Array.Empty<string>(), PaidSeats = Array.Empty<string>(); public bool[] Passport = Array.Empty<bool>(); public int[] Bags = Array.Empty<int>(), Extra = Array.Empty<int>(); }
        private CheckInState _ci = new(); private string _ciDone = "";
        private static readonly string[] AssistOptions = { "Yok", "Tekerlekli sandalye", "Görme desteği", "İşitme desteği" };
        private static readonly int[] ExtraKgOptions = { 0, 10, 20 };

        private void CheckIn(PassengerTrip t)
        {
            if (t.Status.Contains("Ödeme")) { Dlg.Info(this, "Check-in", "Bu rezervasyonun ödemesi henüz onaylanmadı. Ödeme onaylanınca check-in yapabilirsiniz."); return; }
            _pnr = t.Pnr + t.FlightNo; BeginCheckIn(t); Go("seat");
        }
        private void BeginCheckIn(PassengerTrip t)
        {
            int n = Math.Max(1, t.Passengers); foreach (var k in _form.Keys.Where(k => k.StartsWith("cdoc") || k.StartsWith("cexp")).ToList()) _form.Remove(k);
            _seats.Clear(); _seats.AddRange(BoardingPass.Seats(t).Take(n)); var names = BoardingPass.Names(t, _user); var rec = Records(t); CheckInRecord? R(int i) => rec.FirstOrDefault(x => x.PassengerNo == i + 1);
            _ci = new CheckInState { Key = t.Pnr + t.FlightNo, Edit = t.Status.Contains("Check"), Names = Enumerable.Range(0, n).Select(i => i < names.Length ? names[i] : $"{i + 1}. YOLCU").ToArray(), Doc = Enumerable.Range(0, n).Select(i => R(i)?.Document ?? "").ToArray(), Assist = Enumerable.Range(0, n).Select(i => R(i)?.Assistance is { Length: > 0 } a ? a : "Yok").ToArray(), Passport = Enumerable.Range(0, n).Select(i => !IsDomestic(t) || R(i)?.Document.StartsWith("Pasaport") == true).ToArray(), Bags = Enumerable.Range(0, n).Select(i => R(i)?.BagCount ?? 1).ToArray(), Extra = Enumerable.Range(0, n).Select(i => R(i)?.ExtraKg ?? 0).ToArray(), PaidSeats = BoardingPass.Seats(t) };
            _ci.Forbidden = _ci.OwnBags = rec.Count == n && rec.All(r => r.SafetyAccepted); _ci.Step = _ci.Edit ? 1 : _ci.Forbidden && _seats.Count == n ? 4 : 0;
        }
        private List<CheckInRecord> Records(PassengerTrip t) => Db?.Set<CheckInRecord>().Where(r => r.Pnr == t.Pnr && r.FlightNo == t.FlightNo).ToList() ?? new();
        private static bool IsDomestic(PassengerTrip t) => Network.Cities.TryGetValue(t.From, out var a) && Network.Cities.TryGetValue(t.To, out var b) && a.Domestic && b.Domestic;
        private static DateTime OpensAt(PassengerTrip t) => t.Departure.AddHours(-BusinessRules.CheckInOpensHours); private static DateTime ClosesAt(PassengerTrip t) => t.Departure.AddMinutes(-BusinessRules.CheckInClosesMinutes);
        private static string Span(TimeSpan s) => s.TotalDays >= 1 ? $"{(int)s.TotalDays} gün {s.Hours} saat" : s.TotalHours >= 1 ? $"{(int)s.TotalHours} saat {s.Minutes} dk" : $"{Math.Max(1, (int)s.TotalMinutes)} dk";

        // ------------------------------------------------------------------ kurallar
        /// <summary>T.C. kimlik numarası denetimi: 11 hane, ilk hane sıfır olamaz, son iki hane denetim hanesidir.</summary>
        internal static bool IdentityOk(string s)
        {
            if (!Regex.IsMatch(s, "^[1-9][0-9]{10}$")) return false; var d = s.Select(c => c - '0').ToArray(); int odd = d[0] + d[2] + d[4] + d[6] + d[8], even = d[1] + d[3] + d[5] + d[7];
            return ((odd * 7 - even) % 10 + 10) % 10 == d[9] && d.Take(10).Sum() % 10 == d[10];
        }
        private static bool IsExit(string seat) => seat.StartsWith("12") || seat.StartsWith("14");
        private bool DocOk(int i, PassengerTrip t)
        {
            var v = V("cdoc" + i).Replace(" ", "").ToUpperInvariant(); if (v == "" && _ci.Doc[i] != "" && _ci.Doc[i].StartsWith("Pasaport") == _ci.Passport[i]) return true; if (!_ci.Passport[i]) return IdentityOk(v);
            return Regex.IsMatch(v, "^[A-Z0-9]{6,9}$") && ExpiryOk(i, t);
        }
        private bool ExpiryOk(int i, PassengerTrip t) => DateTime.TryParseExact(V("cexp" + i), new[] { "dd.MM.yyyy", "d.M.yyyy" }, Tr, DateTimeStyles.None, out var d) && d.Date > t.Arrival.Date;
        private decimal NewSeatFee => _seats.Count(s => IsExit(s) && !_ci.PaidSeats.Contains(s)) * BusinessRules.ExtraLegroom; private decimal BagFee => _ci.Extra.Sum() * BusinessRules.ExtraBagPerKg;
        private string CheckStep(PassengerTrip t, int step)
        {
            int n = _ci.Names.Length; if (step == 0 && !Enumerable.Range(0, n).All(i => DocOk(i, t))) return "Kırmızı alanları düzeltin. " + (_ci.Passport.All(x => x) ? "Pasaport numarası 6–9 karakter olmalı ve pasaport varış gününden sonra da geçerli olmalı." : "T.C. kimlik numarası 11 haneli ve geçerli olmalı.");
            if (step == 1) { if (_seats.Count != n) return $"{n} yolcu için {n} koltuk seçin."; for (int i = 0; i < n; i++) if (_ci.Assist[i] != "Yok" && IsExit(_seats[i])) return $"{_seats[i]} acil çıkış sırasında. Özel yardım isteyen {_ci.Names[i]} bu sıraya oturamaz; başka bir koltuk seçin."; foreach (var s in _seats) if (!_ci.PaidSeats.Contains(s) && Taken(t.FlightNo, t.Departure, s)) return $"{s} az önce doldu. Başka bir koltuk seçin."; }
            if (step == 3 && !(_ci.Forbidden && _ci.OwnBags)) return "Devam etmek için iki beyanı da onaylayın."; return "";
        }
        private void CheckInNext(PassengerTrip t)
        {
            _main.Harvest(_form); var e = CheckStep(t, _ci.Step); _ci.Err = e != ""; _ci.Error = e; if (_ci.Err) { RenderPage(); return; }
            if (_ci.Edit) { FinishCheckIn(t); return; } if (_ci.Step < 4) { _ci.Step++; RenderPage(false); } else FinishCheckIn(t);
        }
        private void CheckInStep(int s) { _main.Harvest(_form); _ci.Step = s; _ci.Err = false; _ci.Error = ""; RenderPage(false); }

        /// <summary>Yan yana boş koltuk bulur; yoksa en yakın boş koltukları verir. Acil çıkış sıraları önerilmez.</summary>
        internal static List<string> SuggestSeats(string flight, DateTime day, bool business, int n)
        {
            var rows = Enumerable.Range(business ? 1 : 5, business ? 4 : 26).Where(r => !IsExit(r.ToString())).ToList(); bool Free(string s) => !Taken(flight, day, s); var sides = business ? new[] { "AC", "DF" } : new[] { "ABC", "DEF" };
            if (n <= sides[0].Length) foreach (var r in rows) foreach (var side in sides) for (int i = 0; i + n <= side.Length; i++) { var g = side.Substring(i, n).Select(c => r + c.ToString()).ToList(); if (g.All(Free)) return g; }
            return rows.SelectMany(r => sides.SelectMany(x => x).Select(c => r + c.ToString())).Where(Free).Take(n).ToList();
        }

        private string DocText(int i)
        {
            var v = V("cdoc" + i).Replace(" ", "").ToUpperInvariant(); return v == "" ? _ci.Doc[i] : (_ci.Passport[i] ? "Pasaport" : "T.C. kimlik") + " •••• " + v[^4..];
        }
        private void FinishCheckIn(PassengerTrip t)
        {
            if (NoDb()) return; for (int s = 0; s < 4; s++) if ((!_ci.Edit || s == 1) && CheckStep(t, s) is { Length: > 0 } e) { _ci.Step = s; _ci.Err = true; _ci.Error = e; RenderPage(false); return; }
            var now = DateTime.Now; bool open = now >= OpensAt(t) && now <= ClosesAt(t); if (now > ClosesAt(t)) { Dlg.Info(this, "Check-in kapandı", "Online check-in süresi doldu. Havalimanındaki bankoya başvurun."); RenderPage(); return; }
            var old = Records(t); for (int i = 0; i < _ci.Names.Length; i++)
            {
                var r = old.FirstOrDefault(x => x.PassengerNo == i + 1); bool isNew = r == null; r ??= new CheckInRecord { Pnr = t.Pnr, FlightNo = t.FlightNo, PassengerNo = i + 1 }; int before = r.ExtraKg; var help = r.Assistance;
                r.Name = _ci.Names[i]; r.Seat = _seats[i]; if (!_ci.Edit) { r.Document = DocText(i); r.BagCount = _ci.Bags[i]; r.ExtraKg = _ci.Extra[i]; r.Assistance = _ci.Assist[i]; r.SafetyAccepted = true; } r.Status = open || _ci.Edit ? "Check-in yapıldı" : "Ön hazırlık"; r.UpdatedAt = now;
                if (isNew) Db!.Insert(r, $"{t.Pnr} · {r.Name}"); else Db!.Update(r, $"{t.Pnr} · {r.Name}");
                if (r.ExtraKg > 0 && r.ExtraKg != before) Request("Ek bagaj", $"{r.ExtraKg} kg · {Money(r.ExtraKg * BusinessRules.ExtraBagPerKg)} · {r.Name}", t); if (r.Assistance != "Yok" && r.Assistance != (help ?? "")) Request("Özel yardım", $"{r.Assistance} · {r.Name}", t);
            }
            if (NewSeatFee > 0) Request("Geniş diz mesafesi", $"{string.Join(", ", _seats.Where(s => IsExit(s) && !_ci.PaidSeats.Contains(s)))} · {Money(NewSeatFee)}", t);
            var seats = string.Join(" · ", _seats); foreach (var k in _form.Keys.Where(k => k.StartsWith("cdoc") || k.StartsWith("cexp")).ToList()) _form.Remove(k);
            if (open || _ci.Edit) { BookingService.CheckIn(t, seats); _ciDone = _ci.Key; _passNo = 0; Go("pass"); }
            else { t.Seats = seats; Db!.Update(t, t.Pnr + " check-in ön hazırlığı"); Dlg.Info(this, "Bilgileriniz kaydedildi", $"Koltuk: {seats}\n\nOnline check-in {OpensAt(t).ToString("d MMMM HH:mm", Tr)} itibarıyla açılır. Açıldığında bu ekrana gelip tek dokunuşla tamamlayabilirsiniz."); Go("trips"); }
        }
        private void Request(string kind, string title, PassengerTrip t) => Db!.Insert(new ActionItem { Kind = "Yolcu · " + kind, Title = title, Detail = $"PNR {t.Pnr} · {t.FlightNo}", Status = "Alındı", CreatedBy = _user.Id, Assignee = "Müşteri hizmetleri" }, $"{_user.FullName} · {kind}");

        // ------------------------------------------------------------------ sayfa
        private void CheckInPage(Pg p)
        {
            var t = Picked(); if (t == null) { _view = "trips"; TripsPage(p); return; } if (_ci.Key != t.Pnr + t.FlightNo) BeginCheckIn(t); float w = p.W - M * 2, y = p.Y; var now = DateTime.Now; bool early = now < OpensAt(t), late = now > ClosesAt(t);
            // uçuş bandı
            p.Img(p.Gradient(w, 124, 20, "#0B1F33", "#17606F", 15), M, y, w, 124); if (p.Photo(PhotoOf(t.To), 178, 124, 20, false) is { } ph) p.Img(ph, M, y, 178, 124); float x = M + 202; p.T($"{t.FlightNo} · PNR {t.Pnr}", x, y + 18, 13, "#9CC5CC", true); p.T($"{t.FromCity} → {t.ToCity}", x, y + 38, 24, Pg.White, true, w - 202 - 300); p.T(t.Departure.ToString("d MMMM yyyy, dddd", Tr) + $" · {t.Cabin}", x, y + 74, 13.5f, "#D5E4EA");
            var (bt, bc) = late ? ("Online check-in kapandı", "#F2B8B5") : early ? ($"Açılmasına {Span(OpensAt(t) - now)}", "#E9D5A6") : ($"Check-in açık · kapanmasına {Span(ClosesAt(t) - now)}", "#9BE3BF"); p.Box(x, y + 98, 7, 7, bc, 3.5f); p.T(bt, x + 14, y + 93, 12.5f, bc, true);
            float fx = M + w - 268; foreach (var (l, v) in new[] { ("Kalkış", t.Departure.ToString("HH:mm")), ("Biniş", t.Departure.AddMinutes(-40).ToString("HH:mm")), ("Yolcu", _ci.Names.Length.ToString()) }) { p.T(l, fx, y + 36, 12, "#9CC5CC"); p.T(v, fx, y + 54, 22, Pg.White, true); fx += 92; } y += 144;
            if (late && !_ci.Edit) { y += p.Note($"Online check-in kalkıştan {BusinessRules.CheckInClosesMinutes} dakika önce kapanır. Biniş kartınızı havalimanındaki bankodan alabilirsiniz.", M, y, w, true) + 16; p.Btn("Seyahatlerime dön", M, y, () => Go("trips"), false, "back", 44); p.Y = y + 60; return; }
            if (_ci.Edit) { p.T("Koltuk değişikliği", M, y, 20, Pg.Navy, true); p.T("Check-in tamamlandı; yeni koltuğunuzu seçip kaydedin.", M, y + 30, 13.5f, Pg.Soft); y += 62; } else { p.Stepper(new[] { "Yolcular", "Koltuk", "Bagaj", "Güvenlik", "Onay" }, _ci.Step, M, y, Math.Min(w, 980)); y += 50; }
            if (_ci.Err) y += p.Note(_ci.Error, M, y, w, true) + 14;
            y = _ci.Step switch { 0 => CiPassengers(p, t, y, w), 1 => CiSeats(p, t, y, w), 2 => CiBags(p, t, y, w), 3 => CiSafety(p, y, w), _ => CiConfirm(p, t, y, w, early) };
            float bx = M; if (_ci.Edit) bx += p.Btn("Vazgeç", bx, y, () => Go("pass"), false, "back", 46) + 10; else bx += p.Btn(_ci.Step == 0 ? "Vazgeç" : "Geri", bx, y, () => { if (_ci.Step == 0) Go("trips"); else CheckInStep(_ci.Step - 1); }, false, "back", 46) + 10;
            var next = _ci.Edit ? "Koltuğu kaydet" : _ci.Step < 4 ? "Devam et" : early ? "Bilgileri kaydet" : "Check-in'i tamamla"; p.Btn(next, bx, y, () => CheckInNext(t), true, _ci.Edit || _ci.Step == 4 ? "check" : null, 46); if (_ci.Step == 0) { float dw = p.Measure("Deneme bilgisi", 14, true) + 36; p.Btn("Deneme bilgisi", M + w - dw, y, () => { for (int i = 0; i < _ci.Names.Length; i++) DemoDoc(i); RenderPage(); }, false, null, 46); } p.Y = y + 56;
        }
        private void DemoDoc(int i) { _main.Harvest(_form); SetField("cdoc" + i, _ci.Passport[i] ? "U1234567" + i % 10 : "10000000146"); if (_ci.Passport[i]) SetField("cexp" + i, DateTime.Today.AddYears(3).ToString("dd.MM.yyyy")); }
        private void Person(Pg p, int i, float x, float y, string sub, float w = 0) { var ini = string.Concat(_ci.Names[i].Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(z => char.IsLetter(z[0])).Take(2).Select(z => z[0])); p.Img(p.Gradient(40, 40, 20, "#1B9097", "#12405C", 45), x, y, 40, 40); p.T(ini, x, y + 10.5f, 14, Pg.White, true, 40, 1); p.T(_ci.Names[i], x + 54, y, 15.5f, Pg.Navy, true, w); p.T(sub, x + 54, y + 22, 12.5f, Pg.Mute, false, w); }

        private float CiPassengers(Pg p, PassengerTrip t, float y, float w)
        {
            bool dom = IsDomestic(t); p.T("Yolcu ve belge bilgileri", M, y, 18, Pg.Navy, true); p.T(dom ? "Havalimanında göstereceğiniz belgeyi girin." : "Yurt dışı uçuşunda pasaport bilgisi zorunludur.", M, y + 27, 13.5f, Pg.Soft); y += 60;
            for (int i = 0; i < _ci.Names.Length; i++)
            {
                int k = i; bool bad = _ci.Err && !DocOk(i, t); p.Card(M, y, w, 206, 18); Person(p, i, M + 22, y + 18, i < _seats.Count ? "Koltuk " + _seats[i] : "Koltuk henüz seçilmedi", w - 420); float cx = M + w - 22 - p.Measure("T.C. kimlik", 13, !_ci.Passport[i]) - p.Measure("Pasaport", 13, _ci.Passport[i]) - 60; if (dom) { cx += p.Chip("T.C. kimlik", cx, y + 22, !_ci.Passport[i], () => { _main.Harvest(_form); _ci.Passport[k] = false; _form["cdoc" + k] = ""; SetField("cdoc" + k, ""); RenderPage(); }, "T.C. kimlik " + (i + 1)) + 8; p.Chip("Pasaport", cx, y + 22, _ci.Passport[i], () => { _main.Harvest(_form); _ci.Passport[k] = true; _form["cdoc" + k] = ""; SetField("cdoc" + k, ""); RenderPage(); }, "Pasaport " + (i + 1)); }
                float iw = Math.Min(340, (w - 56) / 2); var ph = _ci.Doc[i] != "" && _ci.Doc[i].StartsWith("Pasaport") == _ci.Passport[i] ? "Kayıtlı: " + _ci.Doc[i][^9..] : _ci.Passport[i] ? "Örn. U12345678" : "11 haneli numara"; p.Input(_ci.Passport[i] ? "Pasaport numarası" : "T.C. kimlik numarası", "cdoc" + i, M + 22, y + 74, iw, ph, "", false, "card", bad); if (_ci.Passport[i]) p.Input("Geçerlilik tarihi", "cexp" + i, M + 34 + iw, y + 74, Math.Min(240, iw), "GG.AA.YYYY", "", false, "cal", bad && !ExpiryOk(i, t));
                float ax = M + 22 + p.T("Özel yardım", M + 22, y + 158, 13.5f, Pg.Navy, true) + 16; foreach (var a in AssistOptions) { var v = a; ax += p.Chip(a, ax, y + 151, _ci.Assist[i] == a, () => { _main.Harvest(_form); _ci.Assist[k] = v; RenderPage(); }, $"{a} {i + 1}") + 8; } y += 220;
            }
            y += p.Note("Belge numarasının yalnızca son dört hanesi kaydedilir. Denerken gerçek kimlik bilgisi yerine “Deneme bilgisi” düğmesini kullanın.", M, y, w, false, "shield") + 18; return y;
        }

        private float CiSeats(Pg p, PassengerTrip t, float y, float w)
        {
            int n = _ci.Names.Length; bool business = t.Cabin == "Business"; float cw = Math.Min(320, (w - (n - 1) * 12) / Math.Min(n, 3)), x = M; for (int i = 0; i < n; i++) { if (i > 0 && i % 3 == 0) { x = M; y += 78; } p.Card(x, y, cw, 66, 14); Person(p, i, x + 14, y + 13, _ci.Assist[i] == "Yok" ? $"{i + 1}. yolcu" : _ci.Assist[i], cw - 140); var s = i < _seats.Count ? _seats[i] : "—"; p.Box(x + cw - 68, y + 14, 54, 38, i < _seats.Count ? Pg.Teal : "#EEF2F5", 10); p.T(s, x + cw - 68, y + 23, 15, i < _seats.Count ? Pg.White : Pg.Mute, true, 54, 1); x += cw + 12; } y += 82;
            p.Card(M, y, w, 384, 18); p.T("Koltuk haritası", M + 24, y + 18, 16, Pg.Navy, true); p.T(NewSeatFee > 0 ? $"Geniş diz mesafesi ücreti {Money(NewSeatFee)}, bankoda ödenir" : "Boş bir koltuğa dokunun; sıra yolcu sırasına göre atanır", M + 24, y + 42, 13, NewSeatFee > 0 ? Pg.Orange : Pg.Mute, NewSeatFee > 0); float aw = p.Measure(n > 1 ? "Yan yana seç" : "Benim için seç", 14, true) + 62;
            p.Btn(n > 1 ? "Yan yana seç" : "Benim için seç", M + w - 24 - aw, y + 18, () => { var s = SuggestSeats(t.FlightNo, t.Departure, business, n); if (s.Count == n) { _seats.Clear(); _seats.AddRange(s); _ci.Err = false; } RenderPage(); }, false, "spark", 40, aw); SeatMap(p, t.FlightNo, t.Departure, business, n, M + 24, y + 78, w - 48, () => { _ci.Err = false; RenderPage(); }); return y + 402;
        }

        private float CiBags(Pg p, PassengerTrip t, float y, float w)
        {
            p.T("Bagajınız", M, y, 18, Pg.Navy, true); p.T($"Biletinizde kişi başı {BusinessRules.BaggageKg} kg kayıtlı bagaj ve {BusinessRules.CabinBagKg} kg kabin bagajı var.", M, y + 27, 13.5f, Pg.Soft); y += 60;
            var paid = Db?.Set<ActionItem>().Where(a => a.Kind == "Yolcu · Ek bagaj" && a.Detail.Contains(t.Pnr)).ToList() ?? new(); if (paid.Count > 0) y += p.Note("Bu rezervasyonda kayıtlı ek bagaj: " + string.Join(", ", paid.Select(a => a.Title)), M, y, w, false, "bag") + 14;
            for (int i = 0; i < _ci.Names.Length; i++)
            {
                int k = i; p.Card(M, y, w, 152, 18); Person(p, i, M + 22, y + 18, i < _seats.Count ? "Koltuk " + _seats[i] : "");
                float x = M + 22; float ow = Math.Min(260, (w - 60) / 3.6f); foreach (var (b, ic, h, s) in new[] { (0, "user", "Yalnız kabin bagajı", $"{BusinessRules.CabinBagKg} kg'a kadar"), (1, "bag", "Bagaj teslim edeceğim", $"{BusinessRules.BaggageKg} kg dahil") }) { bool on = _ci.Bags[i] == b; int bb = b; p.Box(x, y + 74, ow, 60, on ? "#EAF5F5" : Pg.White, 12, on ? Pg.Teal : "#D5DBE1", false, on ? 2 : 1); p.Ico(ic, x + 14, y + 93, 22, on ? Pg.Teal : Pg.Mute); p.T(h, x + 46, y + 84, 13.5f, Pg.Navy, true, ow - 54); p.T(s, x + 46, y + 105, 12, Pg.Mute, false, ow - 54); p.Hit(x, y + 74, ow, 60, $"{h} {i + 1}", () => { _ci.Bags[k] = bb; if (bb == 0) _ci.Extra[k] = 0; RenderPage(); }); x += ow + 12; }
                if (_ci.Bags[i] > 0) { x += 10; p.T("Ek ağırlık", x, y + 76, 12.5f, Pg.Mute); foreach (var kg in ExtraKgOptions) { int g = kg; x += p.Chip(kg == 0 ? "Yok" : $"+{kg} kg · {Money(kg * BusinessRules.ExtraBagPerKg)}", x, y + 98, _ci.Extra[i] == kg, () => { _ci.Extra[k] = g; RenderPage(); }, $"Ek ağırlık {kg} {i + 1}") + 6; } } y += 166;
            }
            y += p.Note($"Bagaj teslimi {ClosesAt(t):HH:mm}'da kapanır. Ek ağırlık ücreti havalimanında bankoda ödenir.", M, y, w, false, "clock") + 18; return y;
        }

        private float CiSafety(Pg p, float y, float w)
        {
            p.T("Güvenlik beyanı", M, y, 18, Pg.Navy, true); p.T("Bu kurallar yolcuların ve uçağın güvenliği içindir.", M, y + 27, 13.5f, Pg.Soft); y += 60; float cw = (w - 16) / 2;
            void Panel(float x, string title, string sub, string color, string bg, string icon, string[] items) { p.Card(x, y, cw, 268, 18); p.Box(x + 22, y + 20, 40, 40, bg, 12); p.Ico(icon, x + 32, y + 30, 20, color); p.T(title, x + 76, y + 20, 16, Pg.Navy, true, cw - 96); p.T(sub, x + 76, y + 42, 12.5f, Pg.Mute, false, cw - 96); for (int i = 0; i < items.Length; i++) { p.Ico(icon, x + 24, y + 83 + i * 35, 16, color); p.T(items[i], x + 50, y + 81 + i * 35, 13.5f, Pg.Ink, false, cw - 70); } }
            Panel(M, "Uçağa alınmaz", "Ne kabinde ne kayıtlı bagajda", Pg.Red, "#FCEBEA", "close", new[] { "Patlayıcı, havai fişek ve mühimmat", "Yanıcı sıvılar, çakmak gazı, boya ve tiner", "Kamp tüpü gibi basınçlı gaz tüpleri", "Zehirli, aşındırıcı ve radyoaktif maddeler", "Hasarlı veya şişmiş lityum piller" });
            Panel(M + cw + 16, "Yalnızca kabin bagajında", "Kayıtlı bagaja koymayın", Pg.Teal, Pg.TealSoft, "check", new[] { "Taşınabilir şarj cihazı ve yedek piller", "Elektronik sigara (uçakta kullanılmaz)", "Telefon, bilgisayar ve değerli eşya", "Her zaman kullandığınız ilaçlar", "Pasaport, kimlik ve önemli belgeler" }); y += 286;
            p.Card(M, y, w, 112, 18); p.Check(M + 22, y + 24, _ci.Forbidden, "Bagajlarımızda yasaklı veya tehlikeli madde bulunmadığını beyan ederim.", () => { _ci.Forbidden = !_ci.Forbidden; _ci.Err = false; RenderPage(); }, w - 44); p.Check(M + 22, y + 66, _ci.OwnBags, "Bagajları kendimiz hazırladık ve başkasına ait eşya taşımıyoruz.", () => { _ci.OwnBags = !_ci.OwnBags; _ci.Err = false; RenderPage(); }, w - 44); return y + 130;
        }

        private float CiConfirm(Pg p, PassengerTrip t, float y, float w, bool early)
        {
            p.T("Son kontrol", M, y, 18, Pg.Navy, true); p.T("Bilgiler doğruysa check-in'i tamamlayın.", M, y + 27, 13.5f, Pg.Soft); y += 60; int n = _ci.Names.Length; p.Card(M, y, w, 58 + n * 66, 18); float[] c = { 0, .34f, .56f, .68f, .84f }; var hs = new[] { "Yolcu", "Belge", "Koltuk", "Bagaj", "Özel yardım" }; float iw = w - 44; for (int i = 0; i < 5; i++) p.T(hs[i], M + 22 + iw * c[i], y + 20, 12.5f, Pg.Mute, true); y += 48;
            for (int i = 0; i < n; i++) { p.HLine(M + 22, y, iw); Person(p, i, M + 22, y + 13, $"{i + 1}. yolcu", iw * .34f - 66); float ty = y + 24; p.T(DocText(i), M + 22 + iw * c[1], ty, 13.5f, Pg.Ink, false, iw * .21f); p.Box(M + 22 + iw * c[2], y + 17, 48, 32, Pg.TealSoft, 9); p.T(i < _seats.Count ? _seats[i] : "—", M + 22 + iw * c[2], y + 23, 14, "#0E565C", true, 48, 1); p.T(_ci.Bags[i] == 0 ? "Yalnız kabin" : $"{BusinessRules.BaggageKg + _ci.Extra[i]} kg", M + 22 + iw * c[3], ty, 13.5f, Pg.Ink, false, iw * .15f); p.T(_ci.Assist[i], M + 22 + iw * c[4], ty, 13.5f, Pg.Ink, false, iw * .16f); y += 66; } y += 26;
            float lx = M; foreach (var (s, l) in new[] { (0, "Yolcuları düzenle"), (1, "Koltuğu değiştir"), (2, "Bagajı değiştir") }) { int k = s; lx += p.Link(l, lx, y, () => CheckInStep(k)) + 26; } y += 36;
            if (NewSeatFee + BagFee > 0) { p.Card(M, y, w, 34 + (NewSeatFee > 0 ? 28 : 0) + (BagFee > 0 ? 28 : 0) + 34, 18); y += 20; void L(string a, decimal v, bool b = false) { p.T(a, M + 22, y, b ? 15 : 13.5f, b ? Pg.Navy : Pg.Soft, b); p.T(Money(v), M + w - 162, y, b ? 16 : 13.5f, Pg.Navy, true, 140, 2); y += 28; } if (NewSeatFee > 0) L("Geniş diz mesafesi", NewSeatFee); if (BagFee > 0) L($"Ek bagaj · {_ci.Extra.Sum()} kg", BagFee); L("Bankoda ödenecek", NewSeatFee + BagFee, true); y += 24; }
            y += p.Note(early ? $"Online check-in {OpensAt(t).ToString("d MMMM HH:mm", Tr)} itibarıyla açılır. Bilgilerinizi şimdi kaydedin; açıldığında tek dokunuşla tamamlarsınız." : "Tamamladığınızda biniş kartlarınız hemen oluşur. Koltuğunuzu sonradan da değiştirebilirsiniz.", M, y, w) + 18; return y;
        }

        /// <summary>Otomatik test: hatalı belge, acil çıkış kuralı ve tüm adımlarla check-in.</summary>
        internal void TestCheckIn(Action<string> snap)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception(what); } Must(IdentityOk("10000000146") && !IdentityOk("10000000147") && !IdentityOk("12345678901"), "kimlik denetimi"); var t = Trips().First(x => Active(x) && x.Passengers == 2 && x.Seats.Contains("12A") && !x.Status.Contains("Check"));
            var span = t.Arrival - t.Departure; t.Departure = DateTime.Now.AddHours(6); t.Arrival = t.Departure + span; CheckIn(t); snap("yolcu"); SetField("cdoc0", "12345678901"); CheckInNext(t); Must(_ci.Step == 0 && _ci.Err, "geçersiz kimlik kabul edildi"); DemoDoc(0); DemoDoc(1); _ci.Assist[1] = "Tekerlekli sandalye"; CheckInNext(t); Must(_ci.Step == 1, "belge adımı geçilemedi");
            CheckInNext(t); Must(_ci.Step == 1 && _ci.Err, "özel yardım isteyen yolcu acil çıkışa oturdu"); snap("koltuk"); var s = SuggestSeats(t.FlightNo, t.Departure, false, 2); Must(s.Count == 2 && s[0][..^1] == s[1][..^1], "yan yana koltuk bulunamadı"); _seats.Clear(); _seats.AddRange(s); CheckInNext(t); Must(_ci.Step == 2, "koltuk adımı geçilemedi"); _ci.Extra[0] = 10; _ci.Bags[1] = 0; RenderPage(); snap("bagaj"); CheckInNext(t);
            CheckInNext(t); Must(_ci.Step == 3 && _ci.Err, "beyan onaylanmadan geçildi"); _ci.Forbidden = _ci.OwnBags = true; _ci.Err = false; RenderPage(); snap("guvenlik"); CheckInNext(t); Must(_ci.Step == 4, "onay adımı açılmadı"); snap("onay"); CheckInNext(t); Must(t.Status.Contains("Check") && _view == "pass", "check-in tamamlanmadı"); var r = Records(t); Must(r.Count == 2 && r[0].Document.EndsWith("•••• 0146") && !_form.ContainsKey("cdoc0"), "kayıt yanlış"); snap("bitti");
        }
    }
}
