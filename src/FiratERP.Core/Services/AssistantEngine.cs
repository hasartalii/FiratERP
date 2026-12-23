using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using FiratERP.Core.Models;
using FiratERP.Core.Services;

namespace FiratERP.Core.Logic
{
    /// <summary>
    /// Fırat Asistan'ın yanıt motoru. Serbest yazılmış Türkçe soruyu çözer (konu, şehir, tarih, sefer, PNR, tescil, kişi),
    /// cevabı veritabanındaki güncel kayıtlardan kurar ve önceki sorunun konusunu hatırlar ("peki yarın?").
    /// Yolcu modunda yalnız üyenin kendi yolculukları kullanılır.
    /// </summary>
    public sealed class AssistantEngine
    {
        public enum Mode { Passenger, Operations }
        private static readonly CultureInfo Tr = new("tr-TR");
        private readonly Mode _mode; private readonly IErpDataService _d; private readonly AppUser? _user;
        private readonly Dictionary<string, string> _cities;
        private readonly Func<string, string, DateTime, (string No, DateTime Dep, decimal Price)?>? _fare;
        private string _topic = "", _city = "", _flight = "", _entity = ""; private DateTime? _date;
        /// <summary>Son soru sistem verisi veya kurallarla eşleşti mi? (Eşleşmediyse dış yapay zekâ servisi denenebilir.)</summary>
        public bool Matched { get; private set; } = true;

        public AssistantEngine(Mode mode, IErpDataService data, AppUser? user = null, IDictionary<string, string>? cities = null, Func<string, string, DateTime, (string, DateTime, decimal)?>? fare = null)
        {
            _mode = mode; _d = data; _user = user; _fare = fare;
            _cities = cities != null ? new(cities) : data.Airports.GroupBy(a => a.Iata).ToDictionary(g => g.Key, g => g.First().City); foreach (var c in Network.Cities.Values) _cities.TryAdd(c.Iata, c.Name);
        }

        public IReadOnlyList<string> QuickReplies => _mode == Mode.Passenger
            ? new[] { "Uçuşum ne zaman?", "Bagaj hakkım", "Van'a en ucuz bilet", "Kaç milim var?" }
            : new[] { "Bugün kaç sefer rötarlı?", "Kar riski olan meydanlar", "FTL sınırına yakın ekipler", "Onay bekleyenler" };

        public ChatMessage Greeting(AppUser? user) => _mode == Mode.Passenger
            ? Bot($"Merhaba {First(user ?? _user)}, ben Fırat Asistan. Bilet, uçuş, bagaj, check-in, mil veya gideceğiniz şehir hakkında istediğiniz gibi yazabilirsiniz.")
            : Bot("Sefer, uçak, ekip, meydan, rezervasyon, finans ve emniyet kayıtları üzerinden cevap veririm. İstediğiniz gibi yazın; sefer no, PNR, tescil veya isim de sorabilirsiniz.");

        // ================================================================== dil
        public static string Norm(string s)
        {
            var b = new StringBuilder();
            foreach (var c in (s ?? "").Replace('İ', 'i').Replace('I', 'ı').ToLower(Tr))
                b.Append(c switch { 'ı' => 'i', 'ş' => 's', 'ğ' => 'g', 'ü' => 'u', 'ö' => 'o', 'ç' => 'c', 'â' => 'a', '\u0307' => '\0', _ => c });
            return b.ToString().Replace("\0", "");
        }
        private string _n = ""; private string[] _t = Array.Empty<string>(); private string _raw = "";
        /// <summary>Herhangi bir sözcük bu köklerden biriyle başlıyor mu? Boşluk içeren kök cümlede aranır.</summary>
        private bool Has(params string[] stems) => stems.Any(k => k.Contains(' ') ? _n.Contains(k) : _t.Any(t => t.StartsWith(k, StringComparison.Ordinal)));
        private bool Word(params string[] w) => _t.Any(w.Contains);
        private bool HowMany => Has("kac", "sayisi", "toplam", "adet") || _n.Contains("ne kadar");

        private static readonly string[] Suf = { "", "a", "e", "i", "u", "ya", "ye", "yi", "yu", "da", "de", "ta", "te", "dan", "den", "tan", "ten", "daki", "deki", "in", "un", "nin", "nun", "ndan", "nden", "nda", "nde", "na", "ne", "ni", "yla", "yle", "la", "le" };
        private (string? From, string? To) Cities()
        {
            string? from = null, to = null;
            foreach (var t in _t)
                foreach (var (code, name) in _cities.OrderBy(c => c.Key == "SAW"))
                {
                    var n = Norm(name); string? rest = t.StartsWith(n, StringComparison.Ordinal) ? t[n.Length..] : t == Norm(code) ? "" : null;
                    if (code == "NAV" && t.StartsWith("kapadokya")) rest = t[9..]; else if (code == "ADF" && t.StartsWith("nemrut")) rest = t[6..]; else if (code == "TZX" && t.StartsWith("uzungol")) rest = t[7..];
                    if (rest == null || !Suf.Contains(rest)) continue;
                    if (rest.EndsWith("dan") || rest.EndsWith("den") || rest.EndsWith("tan") || rest.EndsWith("ten")) from ??= code; else if (to == null) to = code; else if (from == null && to != code) { from = to; to = code; }
                    break;
                }
            return (from, to);
        }

        private static readonly string[] Months = { "ocak", "subat", "mart", "nisan", "mayis", "haziran", "temmuz", "agustos", "eylul", "ekim", "kasim", "aralik" };
        private static readonly string[] Days = { "pazar", "pazartesi", "sali", "carsamba", "persembe", "cuma", "cumartesi" };
        private DateTime? Date()
        {
            var t = DateTime.Today;
            if (Has("bugun", "bu aksam", "bu gece")) return t; if (Has("yarin")) return t.AddDays(1); if (_n.Contains("obur gun") || _n.Contains("ertesi gun")) return t.AddDays(2);
            var m = Regex.Match(_n, @"\b(\d{1,2})\s+(" + string.Join("|", Months) + ")");
            if (m.Success && Make(int.Parse(m.Groups[1].Value), Array.IndexOf(Months, m.Groups[2].Value) + 1) is { } a) return a;
            m = Regex.Match(_n, @"\b(\d{1,2})[./](\d{1,2})(?:[./](\d{4}))?\b"); if (m.Success && Make(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value)) is { } b) return b;
            for (int i = 6; i >= 0; i--) if (_t.Any(x => x == Days[i] || x.StartsWith(Days[i]) && Days[i].Length > 4 && Suf.Contains(x[Days[i].Length..]))) { int k = ((i - (int)t.DayOfWeek) + 7) % 7; return t.AddDays(k == 0 ? 7 : k); }
            if (_n.Contains("hafta sonu")) return t.AddDays(((6 - (int)t.DayOfWeek) + 7) % 7); if (Has("haftaya")) return t.AddDays(7);
            return null;
            DateTime? Make(int d, int mo) { try { var x = new DateTime(t.Year, mo, d); return x < t ? x.AddYears(1) : x; } catch { return null; } }
        }

        // ================================================================== giriş
        public ChatMessage Reply(string text)
        {
            _raw = (text ?? "").Trim(); _n = Regex.Replace(Norm(_raw).Replace('’', '\''), @"'", ""); _t = Regex.Split(_n, @"[^a-z0-9\-]+").Where(x => x != "").ToArray(); Matched = true;
            if (_t.Length == 0) return Bot("Sorunuzu yazabilirsiniz.");
            var dt = Date(); if (dt != null) _date = dt;
            if (_topic != "" && _t[0] == "peki") { _n += " " + _topic; _t = _t.Concat(_topic.Split(' ')).ToArray(); }
            var r = Small() ?? (_mode == Mode.Passenger ? Passenger(dt) : Ops(dt));
            if (r != null) return r;
            // "peki ya yarın / Ankara" gibi kısa devam soruları önceki konuya bağlanır
            if (_topic != "" && _t.Length <= 5 && (dt != null || Cities() is not (null, null) || Has("peki", "ya")))
            {
                _n += " " + _topic; _t = _t.Concat(_topic.Split(' ')).ToArray();
                r = _mode == Mode.Passenger ? Passenger(dt) : Ops(dt); if (r != null) return r;
            }
            Matched = false; return Unknown();
        }

        /// <summary>Selamlaşma, saat/tarih ve basit hesap.</summary>
        private ChatMessage? Small()
        {
            var calc = Regex.Match(_raw.Replace(',', '.'), @"^\s*(?:hesapla\s*)?(-?\d+(?:\.\d+)?)\s*([+\-*/x×÷])\s*(-?\d+(?:\.\d+)?)\s*(?:=|\?|kaç.*|eder.*)?\s*$", RegexOptions.IgnoreCase);
            if (calc.Success)
            {
                double a = double.Parse(calc.Groups[1].Value, CultureInfo.InvariantCulture), b = double.Parse(calc.Groups[3].Value, CultureInfo.InvariantCulture); var o = calc.Groups[2].Value;
                if ("/÷".Contains(o) && b == 0) return Bot("Sıfıra bölme tanımsız.");
                return Bot($"Sonuç: {(o switch { "+" => a + b, "-" => a - b, "/" or "÷" => a / b, _ => a * b }).ToString("#,0.####", Tr)}");
            }
            if (_n.Contains("saat kac")) return Bot($"Saat {DateTime.Now:HH:mm}.");
            if (_n.Contains("gunlerden ne") || _n.Contains("bugun ayin") || _n.Contains("tarih ne") || _n.Contains("bugunun tarihi")) return Bot($"Bugün {DateTime.Now.ToString("d MMMM yyyy, dddd", Tr)}.");
            if (_t.Length <= 4 && Has("merhaba", "selam", "gunaydin", "iyi aksam", "iyi gun", "hey")) return Bot($"Merhaba{(_user != null ? " " + First(_user) : "")}! Size nasıl yardımcı olabilirim?");
            if (_t.Length <= 4 && (_n.Contains("nasilsin") || _n.Contains("naber"))) return Bot("Teşekkürler, iyiyim. Size nasıl yardımcı olabilirim?");
            if (_t.Length <= 5 && Has("tesekkur", "sagol", "eyvallah", "super", "harika")) return Bot("Rica ederim. Başka bir sorunuz olursa buradayım.");
            if (_n.Contains("kimsin") || _n.Contains("nesin") || _n.Contains("adin ne") || _n.Contains("robot musun") || _n.Contains("yapay zeka")) return Bot("Ben Fırat Asistan; yazılımım, insan değilim. Cevaplarımı uygulamadaki kayıtlardan ve tanımlı kurallardan üretirim.");
            if (_n.Contains("ne yapabil") || _n.Contains("neler yapabil") || _n.Contains("ne sorabil") || _n.Contains("nasil calisiyorsun"))
                return Bot(_mode == Mode.Passenger ? "Bilet arama ve fiyat, yolculuk bilgisi, check-in ve koltuk, tarih değişikliği, iptal, bagaj, mil, ödeme, evrak ve şehir önerileri konusunda yardımcı olurum."
                    : "Sefer ve rötar durumu, uçak sağlığı ve bakım, ekip süreleri, meydan ve NOTAM, buzlanma, rezervasyon ve gelir, emniyet bildirimleri, onaylar, personel ve kullanıcı kayıtları hakkında soru cevaplarım.");
            if (_t.Length <= 3 && Has("gorusuruz", "hoscakal", "bay bay")) return Bot("Görüşmek üzere, iyi günler.");
            return null;
        }

        private ChatMessage Unknown()
        {
            if (_mode == Mode.Passenger)
            {
                var m = Bot($"“{Cut(_raw, 80)}” sorusunun cevabı kayıtlarımda yok, tahmin yürütmek istemem. Sorunuzu müşteri hizmetlerine iletebilirim ya da şu konularda yardımcı olabilirim: bilet, yolculuk, bagaj, check-in, mil, ödeme, şehir önerisi.");
                m.Actions.Add(("Müşteri hizmetlerine ilet", "agent:" + _raw)); m.Actions.Add(("Uçuş ara", "search")); return m;
            }
            return Bot($"“{Cut(_raw, 80)}” ile eşleşen bir kayıt veya konu bulamadım. Sefer no (XY 2118), tescil (TC-XYF), PNR, meydan veya kişi adıyla sorabilir; “rötarlı seferler”, “AOG uçaklar”, “bu ay gelir” gibi yazabilirsiniz.");
        }

        // ================================================================== yolcu
        public static readonly Dictionary<string, string> CityTips = new()
        {
            ["VAN"] = "Akdamar Adası ve Kilisesi, Van Kalesi, Muradiye Şelalesi ve ünlü Van kahvaltısı öne çıkar.", ["NAV"] = "Göreme Açık Hava Müzesi, peri bacaları, Derinkuyu yeraltı şehri ve gün doğumunda balon turu öne çıkar.",
            ["ADF"] = "Nemrut Dağı'ndaki dev heykeller gün doğumu ve batımında gezilir; Cendere Köprüsü ve Arsemia da yakındır.", ["TZX"] = "Uzungöl, Sümela Manastırı ve Boztepe öne çıkar; akçaabat köftesi ve kuymak denenir.",
            ["ADB"] = "Efes, Şirince, Çeşme ve Kordon öne çıkar.", ["AYT"] = "Kaleiçi, Düden Şelalesi, Aspendos ve sahiller öne çıkar.", ["ESB"] = "Anıtkabir, Anadolu Medeniyetleri Müzesi ve Hamamönü öne çıkar.", ["GZT"] = "Zeugma Mozaik Müzesi, bakırcılar çarşısı ve baklavasıyla bilinir.",
            ["DIY"] = "UNESCO listesindeki surlar, Hevsel Bahçeleri ve Ulu Cami öne çıkar.", ["ERZ"] = "Çifte Minareli Medrese ve Palandöken kayak merkezi öne çıkar.", ["IST"] = "Ayasofya, Topkapı Sarayı, Kapalıçarşı ve Boğaz turu öne çıkar.",
            ["LHR"] = "British Museum, Tower of London ve Westminster öne çıkar. Türk vatandaşlarının vize gerekliliğini yola çıkmadan resmi kaynaktan kontrol etmesi gerekir.", ["CDG"] = "Louvre, Eyfel Kulesi ve Montmartre öne çıkar.", ["FRA"] = "Römerberg meydanı, Main kıyısı ve müzeler öne çıkar.",
            ["DXB"] = "Burj Khalifa, Dubai Creek ve çöl safarisi öne çıkar.", ["AMS"] = "Rijksmuseum, kanal turu ve Vondelpark öne çıkar.", ["FCO"] = "Kolezyum, Vatikan Müzeleri ve Trevi Çeşmesi öne çıkar.", ["KSY"] = "Ani Harabeleri, Kars Kalesi, Çıldır Gölü ve gravyer peyniri öne çıkar.", ["SZF"] = "Bandırma Vapuru Müzesi, Amisos Tepesi ve Şahinkaya Kanyonu öne çıkar.", ["BCN"] = "Sagrada Família, Park Güell ve Gotik Mahalle öne çıkar.",
        };

        private ChatMessage? Passenger(DateTime? dt)
        {
            var trips = _user == null ? new List<PassengerTrip>() : _d.TripsFor(_user.Id).ToList();
            var next = trips.Where(t => t.Upcoming && t.Status != "İptal").OrderBy(t => t.Departure).FirstOrDefault();
            var (from, to) = Cities(); if (to != null) _city = to; var cityOnly = to ?? ((Has("orasi", "oraya", "orada") || _t[0] == "peki") && _city != "" ? _city : null);
            // Şehir geçiyorsa ve üyenin o şehre yolculuğu varsa cevap o yolculuk üzerinden verilir.
            var about = to != null ? trips.FirstOrDefault(t => t.Upcoming && t.Status != "İptal" && (t.To == to || t.From == to)) ?? next : next;
            string Trip(PassengerTrip t) => $"{t.FlightNo} · {t.FromCity} → {t.ToCity}, {t.Departure.ToString("d MMMM dddd HH:mm", Tr)}";
            ChatMessage A(string s, params (string, string)[] acts) { var m = Bot(s); m.Actions.AddRange(acts); return m; }
            const string NoTrip = "Hesabınızda yaklaşan bir yolculuk görünmüyor.";

            if (Has("temsilci", "sikayet", "musteri hizmet", "insanla", "yetkili")) { var q = _raw; return A("Bu uygulamada canlı temsilci hattı bağlı değil. Mesajınızı müşteri hizmetlerine talep olarak iletebilirim; durumunu Ayarlar sayfasındaki Taleplerim bölümünden izlersiniz.", ("Talebi oluştur", "agent:" + q)); }

            if (Has("bagaj", "valiz", "bavul", "canta") || Word("kg", "kilo"))
            {
                _topic = "bagaj";
                if (Has("kayip", "kaybol", "gelmedi", "hasar", "kirik")) return A("Geçmiş olsun. Havalimanından ayrılmadan kayıp eşya bankosunda tutanak (PIR) düzenletin. Etiket numaranızla buradan da takip kaydı açabilirsiniz.", ("Bagaj takibi aç", "bagtrack"));
                if (Has("ek", "fazla", "ucret", "satin", "ekle")) return A($"Ek bagaj kg başına ₺{BusinessRules.ExtraBagPerKg:N0} (10 kg ₺{BusinessRules.ExtraBagPerKg * 10:N0}, 20 kg ₺{BusinessRules.ExtraBagPerKg * 20:N0}). Bilet alırken Ekstralar adımında ekleyebilir veya mevcut yolculuğunuz için talep oluşturabilirsiniz.", ("Ek bagaj ekle", "bag"));
                return A($"Ekonomi biletinizde kişi başı {BusinessRules.BaggageKg} kg kayıtlı bagaj ve {BusinessRules.CabinBagKg} kg kabin bagajı hakkınız var." + (next != null ? $" Bu hak {next.FlightNo} seferiniz için de geçerli." : ""), ("Ek bagaj ekle", "bag"));
            }
            if (Has("sivi", "powerbank", "batarya", "yasak", "bicak", "ilac", "parfum")) return A("Genel güvenlik uygulaması: yurt dışı uçuşlarda kabine sıvılar en çok 100 ml'lik kaplarda, toplam 1 litrelik şeffaf poşette alınır. Taşınabilir şarj cihazı kayıtlı bagaja konmaz, kabinde taşınır. Kesici aletler kabine alınmaz. İlaçlarınızın reçetesini yanınızda bulundurun. Kesin liste için havalimanı güvenliğinin duyurusuna bakın.");
            if (Has("pasaport", "vize", "kimlik", "evrak", "belge")) return A("Yurt içi uçuşlarda geçerli kimlik kartı yeterlidir. Yurt dışında geçerli pasaport ve gidilen ülkeye göre vize gerekir. Vize kuralları uyruğa göre değiştiği için ülkenin resmi konsolosluk sayfasından doğrulayın." + (about != null ? $" Sıradaki yolculuğunuz: {Trip(about)}." : ""));
            if (Has("kedi", "kopek", "evcil", "hayvan")) return A("Evcil hayvan taşıma kuralları ve ücretleri sistemde henüz tanımlı değil. Yanlış bilgi vermemek için talebinizi müşteri hizmetlerine iletebilirim.", ("Talebi ilet", "agent:" + _raw));
            if (Has("hamile", "gebe")) return A("Hamilelikte uçuş için genel uygulama, ilerleyen haftalarda doktor raporu istenmesidir. Şirketin kesin hafta sınırı sistemde tanımlı değil; talebinizi iletebilirim. Uçmadan önce doktorunuza danışın.", ("Talebi ilet", "agent:" + _raw));
            if (Has("tekerlekli", "engelli", "yardima ihtiyac", "refakat")) return A("Tekerlekli sandalye ve özel yardım için uçuştan önce talep oluşturabilirsiniz.", ("Özel yardım iste", "assist"));
            if (Has("bebek", "cocuk") && !Has("kac", "bilet")) return A("Çocuk yolcuyu, uçuş ararken Yolcu kutusundan ekleyebilirsiniz. Çocuk menüsünü Ekstralar adımında seçebilirsiniz.", ("Uçuş ara", "search"));
            if (Has("yemek", "menu", "vejetaryen", "vegan", "ikram", "glutensiz")) return A("Özel menüyü (vejetaryen, glutensiz, çocuk) bilet alırken veya mevcut yolculuğunuz için talep ederek seçebilirsiniz.", ("Menü seç", "meal"));
            if (Has("wifi", "wi-fi", "internet", "priz", "eglence")) return A("Uçak içi internet ve eğlence bilgisi sistemde tanımlı değil, bu yüzden kesin bir şey söyleyemem.");
            if (Has("fatura", "makbuz")) return A("Fatura talebinizi müşteri hizmetlerine iletebilirim; vergi bilgilerinizi talep notuna yazın.", ("Fatura iste", "agent:Fatura talebi"));
            if (Has("taksit", "odeme", "kredi", "havale", "kartla")) return A("Ödeme adımında kart (tek çekim veya 3/6/9 taksit), havale/EFT ve Fırat Miles seçenekleri var. Kart ödeme altyapısı henüz bankaya bağlı olmadığı için gerçek tahsilat yapılmaz.", ("Uçuş ara", "search"));
            if (Has("sifre", "parola")) return A("Şifrenizi Ayarlar sayfasından değiştirebilirsiniz.", ("Ayarları aç", "settings"));
            if (_n.Contains("cikis yap") || _n.Contains("oturumu kapat")) return A("Oturumu sol menünün altındaki Çıkış yap düğmesinden kapatabilirsiniz.");
            if (Has("mil", "miles", "statu", "elite", "gold", "puan"))
            {
                _topic = "mil"; var acts = _user == null ? new List<MilesActivity>() : _d.MilesActivityFor(_user.Id).ToList(); int year = acts.Where(a => a.Miles > 0 && a.Date > DateTime.Today.AddYears(-1)).Sum(a => a.Miles);
                return A($"Bakiyeniz {(_user?.MilesBalance ?? 0).ToString("N0", Tr)} mil, statünüz {_user?.MilesTier ?? "Classic"}. Son 12 ayda {year.ToString("N0", Tr)} mil kazandınız. Ödül bileti {BusinessRules.AwardTicketFrom.ToString("N0", Tr)} milden başlar; ₺1 karşılığı {BusinessRules.MilesPerLira} mildir.", ("Fırat Miles", "miles"));
            }
            if (Has("iptal", "iade", "vazgec")) { _topic = "iptal"; return about == null ? A(NoTrip) : A($"{Trip(about)} yolculuğunu iptal edebilirsiniz. İptal kesintisi ₺{BusinessRules.CancelFee:N0}; kalan tutar iade sürecine alınır.", ("Yolculuğu aç", "trips")); }
            if (Has("degis", "ertele", "erken al", "tarihini", "one al")) { _topic = "degistir"; return about == null ? A(NoTrip) : A($"{Trip(about)} için tarih değiştirebilirsiniz. Değişiklik ücreti ₺{BusinessRules.DateChangeFee:N0}; yeni günün ücret farkı varsa eklenir." + (dt != null ? $" {dt.Value.ToString("d MMMM", Tr)} için takvimi açıyorum." : ""), ("Yeni tarih seç", "change" + (dt != null ? ":" + dt.Value.ToString("yyyy-MM-dd") : ""))); }
            if (Has("check", "chek", "cekin", "koltuk", "cam kenari", "biniş", "binis kart"))
            {
                _topic = "check-in"; if (about == null) return A(NoTrip); var open = about.Departure.AddHours(-BusinessRules.CheckInOpensHours);
                return about.Status.Contains("Check") ? A($"{about.FlightNo} için check-in tamamlanmış, koltuk {about.Seats}. Biniş kartınız hazır.", ("Biniş kartı", "boarding")) : A($"{Trip(about)} için online check-in {(open > DateTime.Now ? open.ToString("d MMMM HH:mm", Tr) + " itibarıyla açılır" : "açık")} ve kalkıştan {BusinessRules.CheckInClosesMinutes} dakika önce kapanır. Koltuk: {about.Seats}. Koltuğunuzu şimdi seçebilirsiniz.", ("Koltuk seç", "checkin"));
            }
            var no = Regex.Match(_n, @"\b(?:xy\s*)?(\d{4})\b"); var df = no.Success ? _d.Traffic.Board.FirstOrDefault(f => f.FlightNo.EndsWith(no.Groups[1].Value)) : null;
            if (df != null) { _topic = "durum"; return A(FlightText(df), ("Uçuş durumu", "status:" + df.FlightNo)); }
            if (Has("rotar", "gecik", "tazminat") && Has("hak", "tazminat", "ne olur", "alabilir")) return A("Rötar uzarsa ikram, uzun rötar ve iptalde ücretsiz değişiklik ya da iade hakkı doğabilir. Kesin koşullar yolcu hakları yönetmeliğine ve gecikme süresine bağlıdır; sefer numarasını yazarsanız güncel durumuna bakarım.");
            if (next != null && (_n.Contains("ucusum") || _n.Contains("yolculugum") || _n.Contains("seyahatim") || _n.Contains("biletim") || _n.Contains("rezervasyonum") || _n.Contains("ne zaman ucuyorum") || Has("kalkis", "pnr")) && !Has("al", "ara", "ucuz"))
            {
                _topic = "ucusum"; var l = trips.Where(t => t.Upcoming && t.Status != "İptal").OrderBy(t => t.Departure).ToList(); var left = about!.Departure - DateTime.Now;
                return A($"{(to != null ? "O yolculuğunuz" : "Sıradaki yolculuğunuz")}: {Trip(about)}. Kalkışa {(left.TotalDays >= 1 ? (int)left.TotalDays + " gün " : "")}{left.Hours} saat var. PNR {about.Pnr}, koltuk {about.Seats}, durum {about.Status}." + (l.Count > 1 && to == null ? $" Toplam {l.Count} yaklaşan yolculuğunuz var." : ""), ("Yolculuklarım", "trips"));
            }
            if (Has("ucusum", "yolculug", "seyahat") && next == null) return A(NoTrip, ("Uçuş ara", "search"));
            if (_n.Contains("ne kadar once") || _n.Contains("kac saat once") || Has("terminal", "havaliman")) return A($"Yurt içi uçuşlarda en az 2, yurt dışında en az 3 saat önce havalimanında olmanız önerilir. Check-in ve bagaj teslimi kalkıştan {BusinessRules.CheckInClosesMinutes} dakika önce kapanır." + (about != null ? $" {about.FlightNo} için {about.Departure.AddHours(about.From is "IST" && about.To is "LHR" or "FRA" or "CDG" or "DXB" or "AMS" or "FCO" or "BCN" ? -3 : -2).ToString("d MMMM HH:mm", Tr)} uygun olur." : ""));
            if (Has("hava") && Has("durum", "nasil", "yagmur", "kar") || Has("sicaklik"))
            {
                _topic = "hava durumu"; var w = _d.WinterStatus.FirstOrDefault(x => x.Iata == cityOnly);
                return A(w != null ? $"{w.Name}: {w.TemperatureC}°C, görüş {w.Visibility}, meydan durumu {w.Status}. {w.Note}" : (cityOnly != null ? $"{_cities[cityOnly]} için hava kaydı yok; bu ekranda yalnız kış takibindeki meydanlar var." : "Hangi şehir için bakayım?"));
            }
            if (Has("gez", "gorul", "ne yapilir", "neresi", "ne yenir", "meshur", "oner", "tatil") || _n.Contains("nereye gid"))
            {
                if (cityOnly != null && CityTips.TryGetValue(cityOnly, out var g)) { _topic = "gez"; return Fare(from ?? "IST", cityOnly, dt, $"{_cities[cityOnly]}: {g} "); }
                var l = _cities.Keys.Where(c => c is not ("IST" or "SAW") && CityTips.ContainsKey(c)).Select(c => (c, p: Cheapest("IST", c))).Where(x => x.p != null).OrderBy(x => x.p!.Value.Price).Take(3).ToList();
                var m = Bot("İstanbul çıkışlı önümüzdeki iki haftanın en uygun rotaları:\n" + string.Join("\n", l.Select(x => $"• {_cities[x.c]}: ₺{x.p!.Value.Price.ToString("N0", Tr)} ({x.p.Value.Dep.ToString("d MMMM", Tr)})"))); foreach (var x in l) m.Actions.Add((_cities[x.c], "search:" + x.c)); return m;
            }
            if (Has("bilet", "fiyat", "ucuz", "ucus", "sefer", "ucret", "gitmek", "gidecek", "gidiyor", "ucmak") || _n.Contains("kac para") || _n.Contains("ne kadar") || cityOnly != null && _t.Length <= 4)
            {
                _topic = "bilet"; if (cityOnly == null && from == null) return A("Nereye uçmak istersiniz? Şehir ve gün yazın (ör. “cuma günü Van'a bilet”) ya da arama kutusunu açın.", ("Uçuş ara", "search"));
                return Fare(from ?? "IST", cityOnly ?? "IST", dt ?? (Has("bugun", "yarin") ? _date : null), "");
            }
            return null;
        }

        private (string No, DateTime Dep, decimal Price)? Cheapest(string from, string to) => _fare == null ? null : Enumerable.Range(1, 14).Select(i => _fare(from, to, DateTime.Today.AddDays(i))).Where(x => x != null).OrderBy(x => x!.Value.Price).FirstOrDefault();
        private ChatMessage Fare(string from, string to, DateTime? day, string lead)
        {
            if (from == to) return Bot("Kalkış ve varış aynı şehir görünüyor. Nereden nereye uçmak istediğinizi yazar mısınız?");
            var f = day != null ? _fare?.Invoke(from, to, day.Value) : Cheapest(from, to); var m = Bot("");
            m.Text = lead + (f == null ? $"{_cities[from]} → {_cities[to]} için {(day != null ? day.Value.ToString("d MMMM", Tr) + " günü " : "")}uygun uçuş bulamadım." : $"{_cities[from]} → {_cities[to]} {(day != null ? day.Value.ToString("d MMMM dddd", Tr) + " günü" : "önümüzdeki iki haftada")} en uygun bilet ₺{f.Value.Price.ToString("N0", Tr)}: {f.Value.No}, {f.Value.Dep.ToString("d MMMM HH:mm", Tr)}.");
            m.Actions.Add((f == null ? "Başka gün seç" : "Uçuşları göster", $"search:{to}:{(day ?? f?.Dep ?? DateTime.Today.AddDays(7)):yyyy-MM-dd}:{from}")); return m;
        }

        private string FlightText(Flight f)
        {
            _flight = f.FlightNo; var l = _d.LiveFlights.FirstOrDefault(x => x.FlightNo == f.FlightNo);
            return $"{f.FlightNo} {C(f.From)} → {C(f.To)}: durum {f.Status}. Planlanan kalkış {f.Std:HH:mm}{(f.Etd != null && f.Etd != f.Std ? $", tahmini {f.Etd:HH:mm}" : "")}, kapı {f.Gate}." + (f.DelayMinutes > 0 ? $" Rötar {f.DelayMinutes} dk ({f.DelayReason})." : "") + (l != null ? $" Şu an {l.Phase.ToLower(Tr)} aşamasında: {l.AltitudeFt.ToString("N0", Tr)} ft, {l.GroundSpeedKt} kt. Yolun %{l.Progress * 100:0} kadarı tamam, tahmini iniş {l.Eta:HH:mm}." : "");
        }
        private string C(string iata) => _cities.TryGetValue(iata, out var c) ? c : _d.Airports.FirstOrDefault(a => a.Iata == iata)?.City ?? iata;

        // ================================================================== operasyon
        private ChatMessage? Ops(DateTime? dt)
        {
            ChatMessage S(string t, string src, params (string, string)[] a) { var m = Bot(t); m.Sources.Add(src); m.Actions.AddRange(a); return m; }
            string List<T>(IEnumerable<T> q, Func<T, string> f, int n = 6) { var l = q.ToList(); return l.Count == 0 ? "Kayıt yok." : string.Join("\n", l.Take(n).Select(x => "• " + f(x))) + (l.Count > n ? $"\n… ve {l.Count - n} kayıt daha" : ""); }
            var (from, to) = Cities(); var city = to ?? from; var fl = _d.DailyFlights;
            // ---------------- doğrudan kayıt: sefer, tescil, PNR, kişi
            var no = Regex.Match(_n, @"\b(?:xy\s*)?(\d{4})\b"); var f1 = no.Success ? _d.Traffic.Board.FirstOrDefault(f => f.FlightNo.EndsWith(no.Groups[1].Value)) : Has("bu sefer", "o sefer") ? fl.FirstOrDefault(f => f.FlightNo == _flight) : null;
            if (f1 != null)
            {
                _topic = "sefer"; var x = FlightText(f1);
                if (Has("maliyet")) { var d = DelayCost.Calculate(f1); return S($"{f1.FlightNo} rötar maliyeti ₺{d.Total.ToString("N0", Tr)} ({f1.DelayMinutes} dk, {f1.MissedConnections} kaçan aktarma).", "Rötar maliyeti", ("Uçuş planını aç", "open:Main")); }
                return S(x + $" Uçak {f1.Aircraft}, kaptan {f1.Captain}, yolcu {f1.PaxText}.", "Günlük uçuş planı", ("Uçuş planını aç", "open:Main"));
            }
            var ac = _d.Fleet.FirstOrDefault(a => _n.Contains(Norm(a.Registration)) || _t.Contains(Norm(a.Registration).Replace("tc-", "")));
            if (ac != null)
            {
                _topic = "ucak"; _entity = ac.Registration; var today = fl.Where(f => f.Registration == ac.Registration).Select(f => f.FlightNo).ToList();
                return S($"{ac.Registration} ({ac.Type}): durum {ac.Status}, konum {ac.Location}, sağlık skoru {ac.HealthScore}/100. Sıradaki bakım {ac.NextCheck} ({ac.Remaining}). {ac.FlightHours.ToString("N0", Tr)} saat, {ac.FlightCycles.ToString("N0", Tr)} iniş; {ac.RecurringDefects} tekrarlayan arıza, {ac.DeferredItems} ertelenmiş madde." + (today.Count > 0 ? $" Planda: {string.Join(", ", today)}." : "") + (ac.Status.Contains("AOG") && _d.AogSteps.FirstOrDefault(s => s.Current) is { } st ? $" AOG adımı: {st.Title} — {st.Detail}." : ""), "Filo kaydı", ("Filoyu aç", "open:Filo"));
            }
            var b = _d.Bookings.FirstOrDefault(x => _t.Contains(Norm(x.Pnr))) ?? _d.Bookings.FirstOrDefault(x => Norm(x.LeadPassenger).Split(' ', '/').Where(p => p.Length > 3).Any(_t.Contains));
            if (b != null) { _topic = "rezervasyon"; return S($"PNR {b.Pnr}: {b.LeadPassenger}, {b.Pax} yolcu, {b.Itinerary}, ilk uçuş {b.FirstFlight}, tutar {b.Amount.ToString("N0", Tr)} {b.Currency}, kanal {b.Channel}, durum {b.Status}.", "Rezervasyon kaydı", ("Rezervasyonları aç", "open:Ticari")); }
            var cm = _d.Crew.FirstOrDefault(c => Norm(c.Name).Split(' ', '.').Where(p => p.Length > 3).Any(_t.Contains));
            if (cm != null) return S($"{cm.Name} · {cm.Role}, {cm.Fleet}. Son 7 gün görev {cm.Duty7Days} sa, 28 gün uçuş {cm.Flight28Days}/{Ftl.Flight28DaysLimit} sa, yıllık {cm.FlightYear}/{Ftl.FlightYearLimit} sa.{(Ftl.NearLimit(cm) ? " Süre sınırına yakın." : "")}", "Ekip kaydı", ("Ekibi aç", "open:Ekip"));
            var em = _d.Employees.FirstOrDefault(e => Norm(e.Name).Split(' ', '.').Where(p => p.Length > 3).Any(_t.Contains));
            if (em != null) return S($"{em.Name} · sicil {em.Sicil}, {em.Department}, {em.Title}, üs {em.Base}. Eğitim: {em.Training}. Durum: {em.Status}.", "Personel kaydı", ("İK ekranını aç", "open:IK"));

            // ---------------- konular
            if (Has("maliyet") && Has("rotar", "gecik") || Has("rotar maliyet"))
            {
                _topic = "rotar maliyet"; var l = fl.Where(f => f.DelayMinutes > 0).Select(f => (f, c: DelayCost.Calculate(f).Total)).OrderByDescending(x => x.c).ToList();
                return S($"{l.Count} rötarlı seferin toplam maliyeti ₺{l.Sum(x => x.c).ToString("N0", Tr)}.\n" + List(l, x => $"{x.f.FlightNo} {x.f.Route}: ₺{x.c.ToString("N0", Tr)} ({x.f.DelayMinutes} dk)"), "Rötar maliyeti hesabı", ("Uçuş planını aç", "open:Main"));
            }
            if (Has("rotar", "gecik", "geciken")) { _topic = "rotar"; var l = At(fl).Where(f => f.DelayMinutes > 0).OrderByDescending(f => f.DelayMinutes).ToList(); return S($"Planda {(city != null ? C(city) + " bağlantılı " : "")}{l.Count} rötarlı sefer var.\n" + List(l, f => $"{f.FlightNo} {f.Route}: {f.DelayMinutes} dk, {f.DelayReason}"), "Günlük uçuş planı", ("Uçuş planını aç", "open:Main")); }
            if (Has("iptal") && !Has("rezervasyon", "pnr")) { _topic = "iptal"; var l = At(fl).Where(f => f.Status.Contains("İptal")).ToList(); return S($"{l.Count} iptal sefer var.\n" + List(l, f => $"{f.FlightNo} {f.Route} · {f.Status}"), "Günlük uçuş planı"); }
            if (Has("dakiklik", "otp", "zamaninda")) { var o = _d.OtpLast14Days; return S($"Son günün zamanında kalkış oranı %{o.LastOrDefault().ToString("0.0", Tr)}, 14 günlük ortalama %{o.DefaultIfEmpty(0).Average().ToString("0.0", Tr)}.", "OTP kayıtları", ("Paneli aç", "open:Panel")); }
            if (Has("havada", "ucusta", "canli")) { _topic = "havada"; var l = _d.LiveFlights.Where(f => city == null || f.From == city || f.To == city).ToList(); return S($"Şu an {l.Count} uçuş izleniyor.\n" + List(l, f => $"{f.FlightNo} {f.Route}: {f.FlightLevel}, %{f.Progress * 100:0}, varış {f.Eta:HH:mm}"), "Canlı uçuş kaydı", ("Haritayı aç", "open:Canli")); }
            if (Has("notam")) { _topic = "notam"; var ic = _d.Airports.FirstOrDefault(a => a.Iata == city)?.Icao; var l = _d.Notams.Where(n => ic == null || n.AirportIcao == ic).OrderByDescending(n => n.Critical).ToList(); return S($"{(city != null ? C(city) + " için " : "")}{l.Count} NOTAM kaydı var, {l.Count(n => n.Critical)} tanesi kritik.\n" + List(l, n => $"{n.Id} {n.AirportIcao}{(n.Critical ? " (kritik)" : "")}: {n.PlainText}", 4), "NOTAM kayıtları", ("NOTAM ekranını aç", "open:Notam")); }
            if (Has("buzlan", "sivi", "de-icing", "deicing")) { _topic = "buzlanma"; return S($"Buz giderme sırasında {_d.DeicingQueue.Count} iş var.\n" + List(_d.DeicingQueue, j => $"{j.FlightNo} {j.Airport}: {j.Status}{(j.HoldoverRemainingMin != null ? $", koruma {j.HoldoverRemainingMin} dk" : "")}") + "\nSıvı stoku: " + string.Join(", ", _d.WinterStatus.OrderBy(w => w.FluidStockPercent).Take(4).Select(w => $"{w.Iata} %{w.FluidStockPercent}")), "Kış operasyon kayıtları", ("Kış merkezini aç", "open:Kis")); }
            if (Has("kar", "meydan", "pist", "hava", "sis", "riskli", "sicaklik") && !Has("kart", "karar", "karsil"))
            {
                _topic = "meydan"; if (city != null && _d.WinterStatus.FirstOrDefault(x => x.Iata == city) is { } w) return S($"{w.Name}: durum {w.Status}, {w.TemperatureC}°C, görüş {w.Visibility}, pist durum kodu {string.Join("/", w.Rwycc)}, sıvı stoku %{w.FluidStockPercent}. {w.Note} Bu meydanı kullanan {fl.Count(f => f.From == city || f.To == city)} sefer planda.", "Kış operasyon kayıtları", ("Kış merkezini aç", "open:Kis"), ("Krizde incele", "open:Kriz"));
                var r = _d.WinterStatus.Where(x => x.Status != "Açık" || x.Rwycc.DefaultIfEmpty(6).Min() <= 3).ToList(); var hit = fl.Where(f => r.Any(x => x.Iata == f.From || x.Iata == f.To)).ToList();
                return S($"{r.Count} meydan risk altında:\n" + List(r, x => $"{x.Name}: {x.Status}, {x.TemperatureC}°C. {x.Note}") + $"\nBu meydanları kullanan {hit.Count} sefer var{(hit.Count > 0 ? ": " + string.Join(", ", hit.Take(6).Select(f => f.FlightNo)) : "")}.", "Kış operasyon kayıtları", ("Kış merkezini aç", "open:Kis"));
            }
            if (Has("aog", "arizali") || Has("ucak", "filo", "bakim", "teknik", "saglik"))
            {
                _topic = "ucak"; var all = _d.Fleet; if (Has("aog", "arizali")) { var a = all.Where(x => x.Status.Contains("AOG")).ToList(); return S($"{a.Count} uçak AOG durumda.\n" + List(a, x => $"{x.Registration} {x.Type}, {x.Location}") + (_d.AogSteps.FirstOrDefault(s => s.Current) is { } st ? $"\nGüncel adım: {st.Title} — {st.Detail}" : ""), "Filo kaydı", ("Filoyu aç", "open:Filo")); }
                if (Has("saglik", "kotu", "dusuk", "riskli")) return S("Sağlık skoru en düşük uçaklar:\n" + List(all.OrderBy(x => x.HealthScore).Take(5), x => $"{x.Registration}: {x.HealthScore}/100, {x.DeferredItems} ertelenmiş madde"), "Filo kaydı", ("Filoyu aç", "open:Filo"));
                if (Has("bakim")) return S("Bakımı en yakın uçaklar:\n" + List(all.OrderBy(x => x.RemainingPercent).Take(5), x => $"{x.Registration}: {x.NextCheck}, {x.Remaining}"), "Filo kaydı", ("Filoyu aç", "open:Filo"));
                return S($"Filoda {all.Count} uçak kayıtlı: " + string.Join(", ", all.GroupBy(x => x.Status).Select(g => $"{g.Count()} {g.Key}")) + ".\nTiplere göre: " + string.Join(", ", all.GroupBy(x => x.Type).Select(g => $"{g.Count()} {g.Key}")) + ".", "Filo kaydı", ("Filoyu aç", "open:Filo"));
            }
            if (Has("ftl", "yorgun", "limit", "sinir") || Has("ekip", "kaptan", "pilot", "kabin memur", "murettebat")) { _topic = "ekip"; var near = _d.Crew.Where(Ftl.NearLimit).ToList(); if (Has("ftl", "yorgun", "limit", "sinir")) return S($"{near.Count} ekip üyesi süre sınırına yakın.\n" + List(near, c => $"{c.Name} ({c.Role}): 28 gün {c.Flight28Days}/{Ftl.Flight28DaysLimit}, yıl {c.FlightYear}/{Ftl.FlightYearLimit} sa"), "Ekip kayıtları", ("Ekibi aç", "open:Ekip")); return S($"{_d.Crew.Count} ekip üyesi kayıtlı: " + string.Join(", ", _d.Crew.GroupBy(c => c.Role).Select(g => $"{g.Count()} {g.Key}")) + $". {near.Count} kişi süre sınırına yakın, {_d.CrewDuties.Count(d => d.Kind == "Open")} açık görev var.", "Ekip kayıtları", ("Ekibi aç", "open:Ekip")); }
            if (Has("onay")) { _topic = "onay"; return S($"{_d.Approvals.Count} onay bekliyor, {_d.Approvals.Count(a => a.Urgent)} tanesi acil.\n" + List(_d.Approvals, a => $"{a.Title} ({a.Module}) {a.Amount}"), "Onay kayıtları", ("Onayları aç", "approvals")); }
            if ((Has("emniyet", "olay", "bildirim") || Word("kaza", "kazalar", "kazasi")) && !Has("bildirim merkez")) { _topic = "emniyet"; var open = _d.SafetyReports.Where(s => !s.Status.Contains("Kapa")).OrderByDescending(s => s.Likelihood * s.Severity).ToList(); return S($"{_d.SafetyReports.Count} emniyet bildirimi var, {open.Count} tanesi açık.\n" + List(open, s => $"{s.No} {s.Type}: risk {s.Risk}, {s.Status}"), "Emniyet kayıtları", ("Emniyeti aç", "open:Emniyet")); }
            if (Has("gelir", "gider", "ciro", "kar zarar", "finans", "butce", "masraf"))
            {
                _topic = "finans"; var mf = _d.MonthlyFinance; if (Has("butce", "masraf")) return S("Bütçe karşılaştırması (milyon ₺):\n" + List(_d.CostCenters, c => $"{c.Name}: {c.ActualM.ToString("0.0", Tr)} / {c.BudgetM.ToString("0.0", Tr)}{(c.ActualM > c.BudgetM ? " (aşım)" : "")}"), "Finans kayıtları", ("Finansı aç", "open:Finans"));
                if (Has("kanal")) return S("Kanallara göre gelir (milyon ₺):\n" + List(_d.RevenueByChannel, c => $"{c.Channel}: {c.RevenueM.ToString("0.0", Tr)}"), "Finans kayıtları"); var last = mf.LastOrDefault(); if (last == null) return Bot("Finans kaydı yok.");
                return S($"Son dönem ({last.Month}): gelir {last.RevenueM.ToString("0.0", Tr)} M₺, gider {last.ExpenseM.ToString("0.0", Tr)} M₺, fark {(last.RevenueM - last.ExpenseM).ToString("0.0", Tr)} M₺. {mf.Count} aylık toplam gelir {mf.Sum(m => m.RevenueM).ToString("0.0", Tr)} M₺.", "Finans kayıtları", ("Finansı aç", "open:Finans"));
            }
            if (Has("rezervasyon", "pnr", "bilet", "satis", "opsiyon")) { _topic = "rezervasyon"; var l = _d.Bookings.Where(x => city == null || x.Itinerary.Contains(city)).ToList(); return S($"{l.Count} rezervasyon, {l.Sum(x => x.Pax)} yolcu: " + string.Join(", ", l.GroupBy(x => x.Status).Select(g => $"{g.Count()} {g.Key}")) + $". TRY toplamı ₺{l.Where(x => x.Currency == "TRY").Sum(x => x.Amount).ToString("N0", Tr)}.", "Rezervasyon kayıtları", ("Rezervasyonları aç", "open:Ticari")); }
            if (Has("izin")) return S($"{_d.LeaveRequests.Count} izin talebi var.\n" + List(_d.LeaveRequests, l => $"{l.Name}: {l.Type}, {l.Period}{(l.RosterWarning != null ? " — " + l.RosterWarning : "")}"), "İK kayıtları", ("İK ekranını aç", "open:IK"));
            if (Has("personel", "calisan", "egitim")) return S($"{_d.Employees.Count} personel kaydı var: " + string.Join(", ", _d.Employees.GroupBy(e => e.Department).Select(g => $"{g.Count()} {g.Key}")) + ".", "Personel kayıtları", ("İK ekranını aç", "open:IK"));
            if (Has("yer hizmet", "turnaround", "ekipman", "kopru", "hazirlik")) return S($"{_d.ActiveTurnarounds.Count} uçak hazırlanıyor.\n" + List(_d.ActiveTurnarounds, t => $"{t.FlightNo} kapı {t.Gate}: %{t.ProgressPercent}, {t.Status}") + "\nEkipman: " + string.Join(", ", _d.GroundEquipment.Take(5).Select(e => $"{e.Name} {e.Ready}/{e.Total}")), "Yer hizmetleri", ("Yer hizmetlerini aç", "open:Yer"));
            if (Has("vardiya", "devir")) return S($"Vardiyada {_d.ShiftItems.Count(s => !s.Acknowledged)} devralınmamış madde var.\n" + List(_d.ShiftItems.Where(s => !s.Acknowledged), s => $"{s.Title} ({s.Severity})"), "Vardiya kayıtları", ("Vardiyayı aç", "open:Vardiya"));
            if (Has("uyari", "alarm", "onemli", "kritik", "ozet", "durum nedir", "genel durum")) { _topic = "ozet"; return S($"Özet: {fl.Count} sefer, {fl.Count(f => f.DelayMinutes > 0)} rötar, {fl.Count(f => f.Status.Contains("İptal"))} iptal, {_d.LiveFlights.Count} uçuş havada, {_d.Fleet.Count(a => a.Status.Contains("AOG"))} AOG uçak, {_d.Approvals.Count} onay.\n" + List(_d.Alerts, a => $"{a.Title}: {a.Detail}", 4), "Panel kayıtları", ("Paneli aç", "open:Panel")); }
            if (Has("kullanici", "rol", "yetki")) return S($"{_d.Users.Count} kullanıcı hesabı ve {_d.Roles.Count} rol tanımlı: " + string.Join(", ", _d.Roles.Select(r => r.Name)) + ".", "Yetki kayıtları", ("Yetkileri aç", "open:Yetki"));
            if (Has("rapor")) return S($"{_d.Reports.Count} rapor tanımlı.\n" + List(_d.Reports, r => $"{r.Title} ({r.Schedule})", 5), "Rapor tanımları", ("Raporları aç", "open:Raporlar"));
            if (Has("doluluk", "yolcu sayi", "yolcu")) { var l = At(fl).Where(f => f.Capacity > 0).ToList(); return S($"{l.Count} seferde {l.Sum(f => f.Pax).ToString("N0", Tr)} yolcu var, ortalama doluluk %{(l.Count == 0 ? 0 : 100.0 * l.Sum(f => f.Pax) / l.Sum(f => f.Capacity)).ToString("0", Tr)}. En dolu: " + string.Join(", ", l.OrderByDescending(f => (double)f.Pax / f.Capacity).Take(3).Select(f => $"{f.FlightNo} ({f.PaxText})")) + ".", "Günlük uçuş planı"); }
            if (Has("sefer", "ucus", "plan", "kalkis", "varis") || city != null && _t.Length <= 4)
            {
                _topic = "sefer"; var l = At(fl).OrderBy(f => f.Std).ToList(); return S($"Planda {(from != null && to != null ? $"{C(from)} → {C(to)} " : city != null ? C(city) + " bağlantılı " : "")}{l.Count} sefer var.\n" + List(l, f => $"{f.FlightNo} {f.Route} {(f.Etd ?? f.Std):HH:mm}, {f.Status}", 8), "Günlük uçuş planı", ("Uçuş planını aç", "open:Main"));
            }
            return Search();

            IEnumerable<Flight> At(IEnumerable<Flight> q) => q.Where(f => from != null && to != null ? f.From == from && f.To == to : city == null || f.From == city || f.To == city);
        }

        /// <summary>Konu bulunamadıysa tüm kayıtların metninde geçen sözcükleri arar.</summary>
        private ChatMessage? Search()
        {
            var words = _t.Where(w => w.Length >= 4 && !new[] { "nedir", "nasil", "hangi", "bana", "goster", "soyle", "midir", "neden", "kimdir", "hakkinda", "bilgi", "olan", "icin", "acaba", "misin", "musun" }.Contains(w)).ToArray(); if (words.Length == 0) return null;
            var sets = new (string Name, IEnumerable<object> Rows)[] { ("Sefer", _d.DailyFlights), ("Uyarı", _d.Alerts), ("NOTAM", _d.Notams), ("Vardiya", _d.ShiftItems), ("Personel", _d.Employees), ("Emniyet", _d.SafetyReports), ("Onay", _d.Approvals), ("Bildirim", _d.Notifications), ("Rapor", _d.Reports), ("Ekipman", _d.GroundEquipment), ("Meydan", _d.Airports), ("Rezervasyon", _d.Bookings) };
            var hits = sets.SelectMany(s => s.Rows.Select(r => { var txt = string.Join(" · ", r.GetType().GetProperties().Where(p => p.PropertyType == typeof(string)).Select(p => p.GetValue(r) as string).Where(v => !string.IsNullOrWhiteSpace(v)).Distinct().Take(6)); var n = Norm(txt); return (s.Name, Text: txt, Score: words.Count(w => n.Contains(w.Length > 6 ? w[..6] : w))); })).Where(h => h.Score > 0).OrderByDescending(h => h.Score).ToList();
            if (hits.Count == 0 || hits[0].Score < Math.Max(1, words.Length / 2)) return null; var best = hits.Where(h => h.Score == hits[0].Score).ToList();
            var m = Bot($"Kayıtlarda {best.Count} eşleşme buldum:\n" + string.Join("\n", best.Take(5).Select(h => $"• {h.Name}: {Cut(h.Text, 150)}"))); m.Sources.Add("Tüm kayıtlarda metin araması"); return m;
        }

        /// <summary>Dış yapay zekâ servisi kullanılırsa soruyla birlikte gönderilecek kısa özet (yolcu modunda yalnız üyenin yolculukları).</summary>
        public string Context() => _mode == Mode.Passenger
            ? $"Yolcu statüsü {_user?.MilesTier}, mil {_user?.MilesBalance}. Yolculuklar: " + string.Join("; ", (_user == null ? Enumerable.Empty<PassengerTrip>() : _d.TripsFor(_user.Id)).Select(t => $"{t.FlightNo} {t.FromCity}-{t.ToCity} {t.Departure:dd.MM.yyyy HH:mm} {t.Status}")) + $". Bagaj {BusinessRules.BaggageKg} kg, kabin {BusinessRules.CabinBagKg} kg, değişiklik ₺{BusinessRules.DateChangeFee}."
            : $"Seferler: {string.Join("; ", _d.DailyFlights.Select(f => $"{f.FlightNo} {f.Route} {f.Status} rötar {f.DelayMinutes}"))}. Filo: {string.Join("; ", _d.Fleet.Select(a => $"{a.Registration} {a.Status}"))}. Meydanlar: {string.Join("; ", _d.WinterStatus.Select(w => $"{w.Iata} {w.Status}"))}.";

        private static string Cut(string s, int n) => s.Length <= n ? s : s[..(n - 1)].TrimEnd() + "…";
        private static ChatMessage Bot(string text) => new() { Sender = ChatSender.Assistant, Text = text };
        private static string First(AppUser? u) => u?.FullName.Split(' ').FirstOrDefault() ?? "";
    }
}
