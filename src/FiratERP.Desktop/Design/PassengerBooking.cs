using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using FiratERP.Core.Logic;
using FiratERP.Core.Models;
using FiratERP.Core.Services;
using FiratERP.Desktop.Data;

namespace FiratERP.Desktop.Design
{
    /// <summary>Bilet alma adımları: yolcu bilgileri ve ekstralar → ödeme → onay. Kart bilgisi yalnız ekranda tutulur, hiçbir yere kaydedilmez.</summary>
    public partial class PassengerWindow
    {
        private int _bagKg, _installments = 1; private bool _insurance, _mapOpen, _terms, _showErrors, _busy; private string _pay = "Kart"; private PassengerTrip? _bought; private decimal _paid; private int _milesUsed; private CardView? _cardView;
        private static readonly string[] CardFields = { "card", "holder", "exp", "cvv" };

        private void StartBooking() { _bagKg = 0; _insurance = _mapOpen = _terms = _showErrors = _busy = false; _installments = 1; _pay = "Kart"; _seats.Clear(); foreach (var k in _form.Keys.Where(k => k.StartsWith("name") || CardFields.Contains(k)).ToList()) _form.Remove(k); _form["name0"] = _user.FullName; if (!_form.ContainsKey("mail")) _form["mail"] = _user.Id.Contains('@') ? _user.Id : ""; }
        private string V(string k) => _form.GetValueOrDefault(k, "").Trim();
        private decimal Fare(FlightOffer? o) => o == null ? 0 : (_q.Cabin == "Business" ? o.Business : o.Economy) * _q.Pax;
        private decimal BagCost => _bagKg * BusinessRules.ExtraBagPerKg; private decimal InsCost => _insurance ? BusinessRules.Insurance * _q.Pax : 0; private decimal SeatCost => _seats.Count(s => s.StartsWith("12") || s.StartsWith("14")) * BusinessRules.ExtraLegroom;
        private decimal Total => Fare(_out) + Fare(_ret) + BagCost + InsCost + SeatCost;

        private float Summary(Pg p, float x, float y, float w, string? btn, Action? run, bool ok = true)
        {
            float top = y; int legs = _ret != null ? 2 : 1; int lines = 1 + (_ret != null ? 1 : 0) + (BagCost > 0 ? 1 : 0) + (InsCost > 0 ? 1 : 0) + (SeatCost > 0 ? 1 : 0); float h = 64 + legs * 84 + lines * 26 + 70 + (btn != null ? 62 : 0); p.Card(x, y, w, h, 18); p.T("Yolculuk özeti", x + 20, y + 18, 16, Pg.Navy, true); y += 52;
            foreach (var o in new[] { _out, _ret }) if (o != null) { p.Box(x + 14, y, w - 28, 74, "#F5F8FA", 12); p.T($"{BookingService.CityOf(o.From)} → {BookingService.CityOf(o.To)}", x + 28, y + 10, 14.5f, Pg.Navy, true, w - 56); p.T(o.Departure.ToString("d MMMM dddd", Tr), x + 28, y + 31, 12.5f, Pg.Soft); p.T($"{o.Departure:HH:mm}–{o.Arrival:HH:mm} · {o.FlightNo} · {_q.Cabin}", x + 28, y + 49, 12.5f, Pg.Mute, false, w - 56); y += 84; }
            y += 6; void L(string k, decimal v) { p.T(k, x + 20, y, 13.5f, Pg.Soft, false, w - 130); p.T(Money(v), x + w - 130, y, 13.5f, Pg.Ink, true, 110, 2); y += 26; }
            L($"{(_ret != null ? "Gidiş" : "Bilet")} · {_q.Pax} yolcu", Fare(_out)); if (_ret != null) L($"Dönüş · {_q.Pax} yolcu", Fare(_ret)); if (BagCost > 0) L($"Ek bagaj · {_bagKg} kg", BagCost); if (InsCost > 0) L("Seyahat sigortası", InsCost); if (SeatCost > 0) L("Geniş diz mesafesi", SeatCost); p.HLine(x + 20, y + 2, w - 40); p.T("Toplam", x + 20, y + 18, 15, Pg.Navy, true); p.T(Money(Total), x + w - 190, y + 11, 23, Pg.Navy, true, 170, 2); y += 58; if (btn != null) { p.Btn(btn, x + 20, y, run!, ok, null, 48, w - 40); } return top + h;
        }

        // ================================================================== yolcu bilgileri ve ekstralar
        private void PaxPage(Pg p)
        {
            if (_out == null) { _view = "search"; SearchPage(p); return; } Steps(p, 1); float w = p.W - M * 2, sw = Math.Min(330, w * .36f), lw = w - sw - 16, y = p.Y, x = M; bool two = lw > 520; int rows = two ? (_q.Pax + 1) / 2 : _q.Pax;
            p.Card(x, y, lw, 62 + rows * 68 + 4, 18); p.T("Yolcu bilgileri", x + 22, y + 18, 17, Pg.Navy, true); p.T("Kimlikteki gibi yazın", x + lw - 180, y + 21, 12.5f, Pg.Mute, false, 158, 2); float iw = two ? (lw - 56) / 2 : lw - 44; for (int i = 0; i < _q.Pax; i++) p.Input($"{i + 1}. {(i < _q.Adults ? "yetişkin" : "çocuk")} · ad soyad", "name" + i, x + 22 + (two ? i % 2 * (iw + 12) : 0), y + 56 + (two ? i / 2 : i) * 68, iw, "Ad Soyad", "", false, "user", _showErrors && !NameOk(V("name" + i))); y += 62 + rows * 68 + 18;
            p.Card(x, y, lw, 134, 18); p.T("İletişim", x + 22, y + 18, 17, Pg.Navy, true); float cw = (lw - 56) / 2; p.Input("E-posta", "mail", x + 22, y + 56, cw, "ornek@eposta.com", "", false, null, _showErrors && !MailOk); p.Input("Cep telefonu", "phone", x + 34 + cw, y + 56, cw, "05xx xxx xx xx", "", false, null, _showErrors && !PhoneOk); y += 150;
            float mapH = 0; if (_mapOpen) mapH = 262; p.Card(x, y, lw, 226 + mapH, 18); p.T("Ekstralar", x + 22, y + 18, 17, Pg.Navy, true); float ey = y + 54; p.Ico("bag", x + 22, ey + 6, 20, Pg.Teal); p.T("Ek bagaj", x + 54, ey, 14.5f, Pg.Navy, true); p.T($"Toplam, kg başına {Money(BusinessRules.ExtraBagPerKg)}", x + 54, ey + 20, 12.5f, Pg.Mute); float cx = x + lw - 22 - 260; foreach (var kg in new[] { 0, 10, 20, 30 }) { int k = kg; cx += p.Chip(kg == 0 ? "Yok" : kg + " kg", cx, ey + 2, _bagKg == kg, () => { _bagKg = k; RenderPage(); }, "Bagaj " + kg) + 6; } ey += 52; p.HLine(x + 22, ey - 6, lw - 44);
            p.Ico("shield", x + 22, ey + 6, 20, Pg.Teal); p.T("Seyahat sigortası", x + 54, ey, 14.5f, Pg.Navy, true); p.T($"Kişi başı {Money(BusinessRules.Insurance)} · örnek ürün", x + 54, ey + 20, 12.5f, Pg.Mute); cx = x + lw - 22 - 128; cx += p.Chip("Hayır", cx, ey + 2, !_insurance, () => { _insurance = false; RenderPage(); }, "Sigorta yok") + 6; p.Chip("Ekle", cx, ey + 2, _insurance, () => { _insurance = true; RenderPage(); }, "Sigorta ekle"); ey += 52; p.HLine(x + 22, ey - 6, lw - 44);
            p.Ico("seat", x + 22, ey + 6, 20, Pg.Teal); p.T("Koltuk seçimi", x + 54, ey, 14.5f, Pg.Navy, true); p.T(_seats.Count > 0 ? "Seçilen: " + string.Join(", ", _seats) : "İsterseniz check-in sırasında da seçebilirsiniz", x + 54, ey + 20, 12.5f, _seats.Count > 0 ? Pg.Teal : Pg.Mute, false, lw - 250); p.Btn(_mapOpen ? "Haritayı kapat" : "Koltuk seç", x + lw - 22 - 146, ey, () => { _mapOpen = !_mapOpen; RenderPage(); }, false, null, 36, 146); if (_mapOpen) SeatMap(p, _out.FlightNo, _out.Departure, _q.Cabin == "Business", _q.Pax, x + 22, ey + 50, lw - 44, () => RenderPage()); y += 226 + mapH + 14;
            if (_showErrors && !PaxOk) y += p.Note("Kırmızı alanları tamamlayın: ad ve soyad, geçerli e-posta ve 10–11 haneli telefon.", x, y, lw, true) + 12; p.Btn("Uçuş seçimine dön", x, y, () => { _pickReturn = false; Go("search"); }, false, "back"); var bottom = Summary(p, x + lw + 16, p.Y, sw, "Ödemeye geç", () => { _main.Harvest(_form); if (!PaxOk) { _showErrors = true; RenderPage(); return; } _showErrors = false; Go("pay"); }); p.Y = Math.Max(y + 50, bottom + 10);
        }
        private static bool NameOk(string s) => s.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length >= 2 && s.Length >= 5 && !s.Any(char.IsDigit);
        private bool MailOk => Regex.IsMatch(V("mail"), @"^[^@\s]+@[^@\s]+\.[^@\s]+$"); private bool PhoneOk => V("phone").Count(char.IsDigit) is 10 or 11; private bool PaxOk => Enumerable.Range(0, _q.Pax).All(i => NameOk(V("name" + i))) && MailOk && PhoneOk;

        // ================================================================== ödeme
        private void PayPage(Pg p)
        {
            if (_out == null) { _view = "search"; SearchPage(p); return; } Steps(p, 2); float w = p.W - M * 2, sw = Math.Min(330, w * .36f), lw = w - sw - 16, y = p.Y, x = M; int need = (int)Math.Ceiling(Total * BusinessRules.MilesPerLira); float h = _pay == "Kart" ? 530 : 250; p.Card(x, y, lw, h, 18); p.T("Ödeme yöntemi", x + 22, y + 18, 17, Pg.Navy, true); p.Ico("lock", x + lw - 190, y + 20, 16, Pg.Green); p.T("Kart bilgisi kaydedilmez", x + lw - 170, y + 20, 12.5f, Pg.Green, true);
            float tw = (lw - 44 - 20) / 3; int i = 0; foreach (var (k, ic, s) in new[] { ("Kart", "card", "Kredi / banka kartı"), ("Havale", "bank", "Havale / EFT"), ("Mil", "star", "Fırat Miles") }) { var kk = k; float tx = x + 22 + i++ * (tw + 10); bool on = _pay == k; p.Box(tx, y + 54, tw, 56, on ? "#EAF5F5" : Pg.White, 12, on ? Pg.Teal : "#D5DBE1", false, on ? 1.6f : 1); p.Ico(ic, tx + 14, y + 71, 22, on ? Pg.Teal : Pg.Soft); p.T(s, tx + 46, y + 72, 14, on ? "#0E565C" : Pg.Ink, on, tw - 52); p.Hit(tx, y + 54, tw, 56, s, () => { _pay = kk; _showErrors = false; RenderPage(); }); } float iy = y + 130;
            if (_pay == "Kart")
            {
                float vw = Math.Min(300, lw * .42f), fw = lw - 44 - vw - 24, fx = x + 22; _cardRect = new RectangleF(x + lw - 22 - vw, iy, vw, vw * .62f); p.Input("Kart numarası", "card", fx, iy, fw, "0000 0000 0000 0000", "", false, "card", _showErrors && !Luhn); p.Input("Kart üzerindeki ad", "holder", fx, iy + 66, fw, "AD SOYAD", "", false, "user", _showErrors && !NameOk(V("holder"))); float hf = (fw - 12) / 2; p.Input("Son kullanma", "exp", fx, iy + 132, hf, "AA/YY", "", false, null, _showErrors && !ExpOk); p.Input("CVV", "cvv", fx + hf + 12, iy + 132, hf, "000", "", true, null, _showErrors && !CvvOk);
                p.T("Taksit", fx, iy + 206, 13.5f, Pg.Navy, true); float cx = fx + 56; foreach (var n in new[] { 1, 3, 6, 9 }) { int k = n; cx += p.Chip(n == 1 ? "Tek çekim" : $"{n} × {Money(Math.Ceiling(Total / n))}", cx, iy + 200, _installments == n, () => { _installments = k; RenderPage(); }, "Taksit " + n) + 8; } p.Note("Kart altyapısı bankaya bağlı olmadığı için gerçek tahsilat yapılmaz. Lütfen gerçek kart yerine deneme kartını kullanın.", fx, iy + 246, lw - 44 - 172, true); p.Btn("Deneme kartı", x + lw - 22 - 158, iy + 252, () => { SetField("card", "4242 4242 4242 4242"); SetField("holder", _user.FullName.ToUpper(Tr)); SetField("exp", "12/" + (DateTime.Today.Year % 100 + 2)); SetField("cvv", "123"); }, false, null, 40, 158);
                p.T("Kabul edilen kartlar", fx, iy + 318, 13.5f, Pg.Navy, true); if (Pg.FromFile(System.IO.Path.Combine("Assets", "Kartlar", "kartlar.png")) is { } cards) p.Img(cards, fx, iy + 344, 48f * cards.Width / cards.Height, 48);
            }
            else if (_pay == "Havale") { p.T("Rezervasyonunuz 24 saat tutulur", x + 22, iy, 15.5f, Pg.Navy, true); p.Wrap("Onayladığınızda PNR oluşur ve durumu “Ödeme bekliyor” olur. Ödeme açıklamasına PNR yazılır; tutar hesaba geçince satış ekibi bileti onaylar. Şirketin banka hesap bilgisi sisteme henüz tanımlanmadı.", x + 22, iy + 28, lw - 44, 14); }
            else { bool en = _user.MilesBalance >= need; p.T($"Gerekli: {need.ToString("N0", Tr)} mil", x + 22, iy, 18, Pg.Navy, true); p.T($"Bakiyeniz: {_user.MilesBalance.ToString("N0", Tr)} mil", x + 22, iy + 28, 14, en ? Pg.Green : Pg.Red, true); p.Box(x + 22, iy + 60, lw - 44, 10, "#E8EDF1", 5); p.Box(x + 22, iy + 60, Math.Max(10, (lw - 44) * Math.Min(1f, _user.MilesBalance / (float)Math.Max(1, need))), 10, en ? Pg.Teal : Pg.Orange, 5); p.T(en ? $"Ödemeden sonra {(_user.MilesBalance - need).ToString("N0", Tr)} mil kalır." : $"{(need - _user.MilesBalance).ToString("N0", Tr)} mil eksik. Başka bir ödeme yöntemi seçin.", x + 22, iy + 82, 13.5f, Pg.Soft); }
            y += h + 14; p.Check(x + 4, y, _terms, "Bilet kurallarını, ön bilgilendirmeyi ve kişisel verilerin işlenmesine ilişkin metni okudum, onaylıyorum.", () => { _terms = !_terms; RenderPage(); }, lw - 20); y += 42; if (_showErrors) { var msg = PayError(need); if (msg != null) y += p.Note(msg, x, y, lw, true) + 12; } p.Btn("Yolcu bilgilerine dön", x, y, () => Go("pax"), false, "back"); var bottom = Summary(p, x + lw + 16, p.Y, sw, _busy ? "İşleniyor…" : _pay == "Havale" ? "Rezervasyonu oluştur" : _pay == "Mil" ? "Mille öde" : $"{Money(Total)} öde", () => Pay(need), !_busy); p.Y = Math.Max(y + 50, bottom + 10);
        }
        private RectangleF _cardRect; private string Digits(string k) => new(V(k).Where(char.IsDigit).ToArray());
        private bool Luhn { get { var d = Digits("card"); if (d.Length is < 13 or > 19) return false; int s = 0; for (int i = 0; i < d.Length; i++) { int v = d[d.Length - 1 - i] - '0'; if (i % 2 == 1) { v *= 2; if (v > 9) v -= 9; } s += v; } return s % 10 == 0; } }
        private bool ExpOk { get { var m = Regex.Match(V("exp"), @"^(\d{2})/(\d{2})$"); if (!m.Success) return false; int mo = int.Parse(m.Groups[1].Value), y = 2000 + int.Parse(m.Groups[2].Value); return mo is >= 1 and <= 12 && new DateTime(y, mo, 1).AddMonths(1) > DateTime.Today; } }
        private bool CvvOk => Digits("cvv").Length == (Brand(V("card")) == "American Express" ? 4 : 3);
        /// <summary>Kart ağı, numaranın ilk hanelerinden.</summary>
        internal static string Brand(string no) { var d = new string(no.Where(char.IsDigit).ToArray()); return d.StartsWith("4") ? "Visa" : Regex.IsMatch(d, "^(5[1-5]|2[2-7])") ? "Mastercard" : Regex.IsMatch(d, "^3[47]") ? "American Express" : d.StartsWith("9792") ? "TROY" : ""; }
        /// <summary>Kart numarasını okunur gruplara ayırır (American Express 4-6-5, diğerleri dörderli).</summary>
        internal static string CardText(string d) { bool amex = Brand(d) == "American Express"; int max = amex ? 15 : 16; if (d.Length > max) d = d[..max]; var b = new System.Text.StringBuilder(); for (int i = 0; i < d.Length; i++) { if (amex ? i is 4 or 10 : i > 0 && i % 4 == 0) b.Append(' '); b.Append(d[i]); } return b.ToString(); }
        private string? PayError(int need) => _pay == "Kart" && !(Luhn && ExpOk && CvvOk && NameOk(V("holder"))) ? "Kart bilgilerini kontrol edin: kırmızı alanlar eksik veya hatalı." : _pay == "Mil" && _user.MilesBalance < need ? "Mil bakiyeniz yeterli değil." : !_terms ? "Devam etmek için bilet kurallarını onaylayın." : null;
        private void Pay(int need)
        {
            _main.Harvest(_form); if (_busy || NoDb()) return; if (PayError(need) != null) { _showErrors = true; RenderPage(); return; } _busy = true; _showErrors = false; RenderPage();
            void Finish()
            {
                if (IsDisposed || !_busy || _out == null) return; _busy = false; try { var names = string.Join(", ", Enumerable.Range(0, _q.Pax).Select(i => V("name" + i))); _paid = Total; _milesUsed = _pay == "Mil" ? need : 0; _bought = BookingService.Purchase(_user, _out, _q.Cabin, _q.Pax, names, _ret, BagCost + InsCost + SeatCost, _seats.Count > 0 ? string.Join(" · ", _seats) : "Seçilmedi", _pay, _milesUsed); if (_bagKg > 0) Extra("Ek bagaj", _bagKg + " kg"); if (_insurance) Extra("Seyahat sigortası", _q.Pax + " kişi"); }
                catch (Exception ex) { Dlg.Info(this, "İşlem tamamlanamadı", ex.Message); RenderPage(); return; } foreach (var k in CardFields) { if (_main.Field(k).E is { } ce) ce.Text = ""; _form.Remove(k); } _back.Clear(); _fwd.Clear(); _view = "done"; Go("done", false);
            }
            if (Dlg.Test) { Finish(); return; } var t = new System.Windows.Forms.Timer { Interval = 1100 }; t.Tick += (_, _) => { t.Dispose(); Finish(); }; t.Start();
        }
        private void Extra(string kind, string v) => Db!.Insert(new ActionItem { Kind = "Yolcu · " + kind, Title = v, Detail = $"PNR {_bought!.Pnr} · {_bought.FlightNo}", Status = "Alındı", CreatedBy = _user.Id, Assignee = "Müşteri hizmetleri" });

        // ================================================================== onay
        private void DonePage(Pg p)
        {
            var t = _bought; if (t == null) { _view = "main"; HomePage(p); return; } Steps(p, 3); float w = Math.Min(p.W - M * 2, 920), y = p.Y; bool wait = t.Status == "Ödeme bekliyor"; p.Card(M, y, w, 400, 22); p.Img(p.Gradient(60, 60, 30, wait ? "#E2B95B" : "#1B9097", wait ? "#A85500" : "#116329", 40), M + 28, y + 26, 60, 60); p.Ico(wait ? "clock" : "check", M + 43, y + 41, 30, Pg.White); p.T(wait ? "Rezervasyonunuz oluşturuldu" : "Biletiniz hazır", M + 108, y + 28, 25, Pg.Navy, true); p.T(wait ? "Havale tamamlanınca biletiniz onaylanır." : "İyi yolculuklar dileriz.", M + 108, y + 62, 14, Pg.Soft); p.T("PNR", M + w - 190, y + 28, 12.5f, Pg.Mute, false, 162, 2); p.T(t.Pnr, M + w - 190, y + 44, 26, Pg.Teal, true, 162, 2);
            p.HLine(M + 28, y + 108, w - 56); RouteLine(p, t.From, t.To, t.FromCity, t.ToCity, t.Departure, t.Arrival, t.FlightNo, M + 28, y + 124, w - 56); if (_ret != null) p.T($"Dönüş: {_ret.FlightNo} · {_ret.Departure.ToString("d MMMM dddd HH:mm", Tr)}", M + 28, y + 216, 13.5f, Pg.Soft, true); p.HLine(M + 28, y + 246, w - 56); var f = new[] { ("Yolcu", t.Passengers.ToString()), ("Kabin", t.Cabin), ("Koltuk", t.Seats), (_milesUsed > 0 ? "Kullanılan mil" : "Tutar", _milesUsed > 0 ? _milesUsed.ToString("N0", Tr) : Money(_paid)) }; for (int i = 0; i < 4; i++) { p.T(f[i].Item1, M + 28 + i * (w - 56) / 4, y + 262, 12.5f, Pg.Mute); p.T(f[i].Item2, M + 28 + i * (w - 56) / 4, y + 281, 16, Pg.Navy, true, (w - 56) / 4 - 8); }
            float bx = M + 28; bx += p.Btn("Yolculuğu yönet", bx, y + 334, () => { _pnr = t.Pnr; Go("trips"); }, true, "ticket") + 10; bx += p.Btn("Takvime ekle", bx, y + 334, () => Remind(t), false, "cal") + 10; p.Btn("Ana sayfa", bx, y + 334, () => Go("main"), false, "home"); p.Y = y + 416; p.Y += p.Note("Bu sürümde e-posta ve SMS gönderimi bağlı değildir; bilet bilgileriniz Seyahatlerim sayfasında saklanır.", M, p.Y, w);
        }

        internal void ScrollTo(string view, int y) { Go(view, false); _scroll.AutoScrollPosition = new Point(0, y); }
        /// <summary>Bugün uçuşta olan bir hattı açar (satışa kapalı sefer görünümü).</summary>
        internal void TestToday() { var now = DateTime.Now; var f = Network.Day(now.Date).FirstOrDefault(x => x.Dep < now && x.Arr > now); _q = new Query { From = f?.From ?? "IST", To = f?.To ?? "VAN", Date = now.Date }; _pickReturn = false; _out = _ret = null; Go("search", false); _scroll.AutoScrollPosition = new Point(0, 260); }
        /// <summary>Otomatik test: gidiş-dönüş bileti baştan sona alır, sonra ödeme adımını dolu bırakır.</summary>
        internal void TestFlow()
        {
            Dlg.Test = true; _q = new Query { From = "IST", To = "VAN", Date = DateTime.Today.AddDays(9), Return = DateTime.Today.AddDays(13), Adults = 2 }; void Pick() { _pickReturn = false; _out = BookingService.Search("IST", "VAN", _q.Date, 2)[1]; _ret = BookingService.Search("VAN", "IST", _q.Return!.Value, 2)[^1]; StartBooking(); _form["name1"] = "Can Yılmaz"; _form["phone"] = "05321234567"; _bagKg = 10; _insurance = true; _seats.AddRange(new[] { "12A", "12B" }); }
            Pick(); if (!PaxOk) throw new Exception("yolcu bilgisi doğrulanmadı"); Go("pay"); Pay(0); if (_bought != null && _view == "done") throw new Exception("eksik kartla ödeme geçti"); foreach (var (k, v) in new[] { ("card", "4242 4242 4242 4242"), ("holder", "ELIF YILMAZ"), ("exp", "12/29"), ("cvv", "123") }) SetField(k, v); _terms = true; Pay(0);
            if (Db != null && (_view != "done" || _bought == null)) throw new Exception("satın alma tamamlanmadı: " + PayError(0)); if (_form.ContainsKey("card")) throw new Exception("kart bilgisi bellekte kaldı"); Pick(); _mapOpen = true; _terms = true;
        }

        // ================================================================== kart önizlemesi ve alan biçimleri
        private void AfterRender()
        {
            if (_view != "pay") { foreach (var k in CardFields) _form.Remove(k); return; } if (_pay != "Kart") return;
            _cardView = new CardView { Bounds = new Rectangle(S(_cardRect.X), S(_cardRect.Y), S(_cardRect.Width), S(_cardRect.Height)) }; _main.Controls.Add(_cardView); _cardView.BringToFront(); _extra.Add(_cardView); void Show() { if (_cardView is { IsDisposed: false }) { _cardView.No = T("card"); _cardView.Holder = T("holder"); _cardView.Exp = T("exp"); _cardView.Invalidate(); } } string T(string k) => _main.Field(k).E?.Text ?? "";
            // Biçimleme tuş işlemi bittikten sonra yapılır: DevExpress kutusu tuşu işlerken metni değiştirmek imleç hesabını bozup hata verir.
            void Fmt(string k, Func<string, string> f)
            {
                if (_main.Field(k).E is not TextEdit e) return; bool lk = false, wait = false;
                void Run()
                {
                    wait = false; if (e.IsDisposed) return; var t = e.Text ?? ""; int caret = Math.Clamp(e.SelectionStart, 0, t.Length), before = t.Take(caret).Count(char.IsDigit); var s = f(new string(t.Where(char.IsDigit).ToArray()));
                    if (s != t) { lk = true; try { e.Text = s; int pos = 0; for (int n = 0; pos < s.Length && n < before; pos++) if (char.IsDigit(s[pos])) n++; e.SelectionStart = caret >= t.Length ? s.Length : pos; e.SelectionLength = 0; } finally { lk = false; } } Show();
                }
                e.EditValueChanged += (_, _) => { if (lk || wait) return; if (!e.IsHandleCreated) { Run(); return; } wait = true; e.BeginInvoke(new Action(Run)); };
            }
            Fmt("card", CardText); Fmt("exp", d => (d.Length > 4 ? d[..4] : d) is var x && x.Length > 2 ? x[..2] + "/" + x[2..] : x); Fmt("cvv", d => d.Length > 4 ? d[..4] : d); if (_main.Field("holder").E is { } h) h.EditValueChanged += (_, _) => Show(); Show();
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        /// <summary>Otomatik test: kart alanlarına kullanıcı gibi tuş tuş yazar.</summary>
        internal void TestTyping()
        {
            Go("pay"); Exception? err = null; System.Threading.ThreadExceptionEventHandler h = (_, a) => err = a.Exception; Application.ThreadException += h;
            try
            {
                void Type(string k, string keys, string want, int caret = -1)
                {
                    var e = (TextEdit)_main.Field(k).E!; e.Focus(); var box = (Control?)e.Controls.OfType<TextBoxBase>().FirstOrDefault() ?? e; if (caret < 0) e.SelectionStart = e.Text.Length; else e.SelectionStart = caret; e.SelectionLength = 0; foreach (var c in keys) { PostMessage(box.Handle, char.IsDigit(c) || c == '\b' ? 0x100 : 0x102, (IntPtr)c, (IntPtr)1); Application.DoEvents(); }
                    if (err != null) throw new Exception(k + " yazılırken hata", err); if (e.Text != want) throw new Exception($"{k}: '{e.Text}' beklenen '{want}'");
                }
                Type("card", "378282246310005", "3782 822463 10005"); if (Brand(_cardView!.No) != "American Express") throw new Exception("kart türü tanınmadı"); Type("card", new string('\b', 17), ""); Type("card", "4152854219", "4152 8542 19"); Type("card", "77", "4177 5285 4219", 2); Type("card", new string('\b', 14), "");
                Type("card", "55555555555544449", "5555 5555 5555 4444"); Type("holder", "ELIF YILMAZ", "ELIF YILMAZ"); Type("exp", "1229", "12/29"); Type("exp", "\b\b", "12"); Type("exp", "29", "12/29"); Type("cvv", "123", "123"); if (Brand(_cardView!.No) != "Mastercard") throw new Exception("kart türü güncellenmedi");
            }
            finally { Application.ThreadException -= h; }
        }

        /// <summary>Yazıldıkça güncellenen kart görseli.</summary>
        private sealed class CardView : Control
        {
            public string No = "", Holder = "", Exp = "";
            public CardView() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; g.Clear(Color.White); float k = Width / 300f; g.ScaleTransform(k, k); float h = Height / k - 1; using var p = Pg.Round(0, 0, 299, h, 16); using (var b = new LinearGradientBrush(new RectangleF(-1, -1, 302, h + 3), Pg.Hex("#0B1F33"), Pg.Hex("#1B7C84"), 28f)) g.FillPath(b, p);
                g.SetClip(p); using (var c = new SolidBrush(Color.FromArgb(20, 255, 255, 255))) { g.FillEllipse(c, 170, -70, 210, 210); g.FillEllipse(c, 210, 60, 190, 190); } g.ResetClip(); using (var chip = Pg.Round(20, 46, 38, 28, 6)) using (var b = new LinearGradientBrush(new RectangleF(20, 46, 38, 28), Pg.Hex("#F0DDB0"), Pg.Hex("#C9A35A"), 45f)) g.FillPath(b, chip); using var line = new Pen(Color.FromArgb(120, 90, 60, 10), 1); g.DrawLine(line, 20, 60, 58, 60); g.DrawLine(line, 39, 46, 39, 74);
                using var small = new Font("Segoe UI", 10, GraphicsUnit.Pixel); using var mid = new Font("Segoe UI Semibold", 13, GraphicsUnit.Pixel); using var num = new Font("Consolas", 19, FontStyle.Bold, GraphicsUnit.Pixel); using var dim = new SolidBrush(Color.FromArgb(180, 220, 232, 240)); g.DrawString("Ödeme kartı", mid, Brushes.White, 18, 16); var brand = Brand(No); var bs = g.MeasureString(brand, mid); g.DrawString(brand, mid, Brushes.White, 282 - bs.Width, 16);
                g.DrawString(No == "" ? "•••• •••• •••• ••••" : No, num, Brushes.White, 17, 90); g.DrawString("KART SAHİBİ", small, dim, 18, h - 52); g.DrawString("SON KUL.", small, dim, 228, h - 52); g.DrawString(Holder == "" ? "AD SOYAD" : Holder.ToUpper(Pg.Tr), mid, Brushes.White, new RectangleF(17, h - 37, 205, 20), new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap }); g.DrawString(Exp == "" ? "AA/YY" : Exp, mid, Brushes.White, 227, h - 37);
            }
        }
    }
}
