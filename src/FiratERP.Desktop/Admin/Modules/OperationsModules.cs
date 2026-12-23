using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DevExpress.Data;
using DevExpress.XtraEditors;
using DevExpress.XtraGantt;
using DevExpress.XtraGrid.Views.Grid;
using FiratERP.Core.Logic;
using FiratERP.Core.Models;
using FiratERP.Core.Services;
using FiratERP.Desktop.Common;

namespace FiratERP.Desktop.Admin.Modules
{
    // ================================================================== ANA PANEL
    public class DashboardModule : ModuleBase
    {
        public DashboardModule(IErpDataService d) : base(d, "Ana Panel", "İyi akşamlar, Okan", "Cumartesi, 19 Aralık 2026 · operasyon gününün %80'i tamamlandı",
            Ui.Button("Paneli düzenle"), Ui.Button("Rapor oluştur", true)) { }

        protected override void Build()
        {
            var delayed = Data.DailyFlights.Where(f => f.DelayMinutes > 0).ToList();
            Body.Add(Ui.KpiRow(
                Ui.Kpi("Bugünkü sefer", "186", "148 tamamlandı · 38 kalan", trend: new double[] { 20, 41, 62, 80, 98, 117, 133, 148 }),
                Ui.Kpi("Zamanında kalkış", "%88,7", "hedef %90", "warn", Data.OtpLast14Days.Skip(6).ToArray(), "−1,3"),
                Ui.Kpi("Doluluk oranı", "%86,1", "son 7 gün ort. %84,3", delta: "+1,8"),
                Ui.Kpi("Günlük gelir", "₺18,4 M", "bütçenin %104'ü", "good", delta: "+%6,2"),
                Ui.Kpi("Filo kullanılabilirliği", $"%{100.0 * Data.Fleet.Count(a => a.Status == "Servise hazır" || a.Status.StartsWith("MEL")) / Data.Fleet.Count:0.0}", "AOG: TC-XYF"),
                Ui.Kpi("Kritik uyarı", Data.Alerts.Count(a => a.Severity == "Kritik").ToString(), "operasyon ve teknik", "bad")), 116);

            var otp = Charts.Line("Zamanında kalkış", Data.OtpLast14Days.Select((v, i) => ($"{6 + i:00}.12", v)), 84, 96, 90, "Hedef %90");
            var rev = Charts.HorizontalBars("Gelir", Data.RevenueByChannel.Select(r => (r.Channel, (double)r.RevenueM)), "₺{V:0.0} M");
            Body.Add(new HStack().Weight(Ui.Card("Zamanında kalkış performansı", "Son 14 gün · 15 dk toleransla", otp), 2)
                                 .Weight(Ui.Card("Gelir · satış kanalına göre", "Bugün · toplam ₺18,4 M", rev), 1), 320);

            var hubs = Ui.List(new[] { ("IST", 87.2, "Açık"), ("SAW", 91.4, "Açık"), ("ESB", 89.0, "Sisli"), ("ADB", 92.1, "Rüzgâr"), ("TZX", 75.0, "Kar") }
                .Select(h => (h.Item2 >= 90 ? Theme.Good.Fg : Theme.Hex("#C25E00"), $"{h.Item1} · OTP %{h.Item2:0.0}", "Bugün · istasyon", (string?)h.Item3)));
            var approvals = Ui.List(Data.Approvals.Select(a => (a.Urgent ? Theme.Bad.Fg : Theme.Teal, a.Title, $"{a.Module} · {a.Meta} · {a.Amount}", (string?)(a.Urgent ? "Acil" : "Bekliyor"))));
            var events = Ui.List(Data.Alerts.Select(a => (a.Severity == "Kritik" ? Theme.Bad.Fg : a.Severity == "Yüksek" ? Theme.Hex("#C25E00") : Theme.Teal, a.Title, $"{a.Time:HH:mm} · {a.Detail}", (string?)null)));
            Body.Add(new Columns(Ui.Card("İstasyon durumu", "Zamanında kalkış oranı", hubs), Ui.Card("Onay bekleyenler", "Size atanmış talepler", approvals), Ui.Card("Son olaylar", "Tüm modüller", events)), 310);

            var delayCost = delayed.Sum(f => DelayCost.Calculate(f).Total);
            var fleetText = Ui.Fields(("Servise hazır", Data.Fleet.Count(a => a.Status == "Servise hazır").ToString()), ("Bakımda", Data.Fleet.Count(a => a.Status.Contains("Check")).ToString()), ("AOG", Data.Fleet.Count(a => a.Status == "AOG").ToString()), ("En düşük sağlık skoru", Data.Fleet.OrderBy(a => a.HealthScore).First() is var w ? $"{w.Registration} · {w.HealthScore}" : ""));
            var costText = Ui.Fields(("Günlük plandaki rötarlar", $"₺{delayCost:N0}"), ("Gün geneli (14 sefer)", "₺412.000"), ("En maliyetli", "XY 2231 · 45 dk"), ("2 saati aşan rötar", "yok"));
            var tomorrow = Ui.Fields(("Planlı sefer", "192 · 61 dış hat"), ("Atanmamış ekip", "3 sefer"), ("Planlı bakım", "TC-XYA A-Check · 22:00"), ("Hava durumu", "TZX kar devam · ERZ açık"));
            Body.Add(new Columns(Ui.Card("Filo durumu", "42 uçak · anlık", fleetText), Ui.Card("Rötar maliyeti", "Canlı hesaplama", costText), Ui.Card("Yarının planı", "Pazar, 20 Aralık 2026", tomorrow)), 220);
        }
    }

    // ================================================================== OPERASYON ASİSTANI
    public class AssistantModule : ModuleBase
    {
        public AssistantModule(IErpDataService d) : base(d, "Operasyon Asistanı", "Operasyon asistanı", "Sistem verilerinizle doğal dilde cevap verir · öneriler onayınız olmadan uygulanmaz",
            Ui.Button("Sohbet geçmişi"), Ui.Button("Yeni sohbet", true)) { }

        protected override void Build()
        {
            var chat = new ChatPanel(new AssistantEngine(AssistantEngine.Mode.Operations, Data), null, "Operasyon Asistanı", "Uçuş, filo, ekip, NOTAM ve maliyet verilerine erişir", false);
            var access = Ui.Fields(("Uçuş planı", "Açık"), ("NOTAM", "Açık"), ("Filo ve bakım", "Açık"), ("Ekip ve FTL", "Açık"), ("Yolcu verisi", "Kapalı"), ("Finans", "Kapalı"));
            var note = Ui.Label("Asistan yalnızca sistemdeki verilerden cevap verir ve kaynağını gösterir. Önerdiği adımlar taslak olarak oluşturulur, uygulanması için yetkili onayı gerekir. Tüm sorgular denetim kaydına yazılır.", 9.25f, FontStyle.Regular, Theme.Muted, true);
            var side = new VStack { Padding = new Padding(0) };
            side.Add(Ui.Card("Erişilebilen veriler", "Rol yetkilerinize göre", access), 260).Add(Ui.Card("Güvenlik", null, note), 150);
            Body.AddFill(new HStack().Weight(Ui.Card(null, null, chat)).Fixed(side, 340), 560);
        }
    }

    // ================================================================== GÜNLÜK UÇUŞ PLANI
    public class FlightPlanModule : ModuleBase
    {
        private Panel _detail = new() { Dock = DockStyle.Fill, BackColor = Color.White };

        public FlightPlanModule(IErpDataService d) : base(d, "Uçuş Operasyonları › Günlük Uçuş Planı", "Günlük Uçuş Planı", "19 Aralık 2026 · 186 sefer · son güncelleme 19:52 (otomatik, 60 sn)",
            Ui.Button("Görünümü kaydet"), Ui.Button("Yeni sefer", true)) { }

        protected override void Build()
        {
            var cost = Data.DailyFlights.Where(f => f.DelayMinutes > 0).Sum(f => DelayCost.Calculate(f).Total);
            Body.Add(Ui.KpiRow(
                Ui.Kpi("Bugünkü sefer", "186", "148 tamamlandı · 38 kalan"),
                Ui.Kpi("Zamanında kalkış", "%88,7", "hedef %90", "warn", delta: "−1,3"),
                Ui.Kpi("Rötarlı sefer", "14", "ortalama 32 dk", "warn"),
                Ui.Kpi("İptal", Data.DailyFlights.Count(f => f.Status.StartsWith("İptal")).ToString(), "1 kar (TZX)", "bad"),
                Ui.Kpi("Rötar maliyeti · bugün", "₺412 B", $"plandaki rötarlar ₺{cost:N0}", "warn")), 116);

            var grid = Grids.Create(Data.DailyFlights, out var gv,
                new Col("FlightNo", "Sefer", 80), new Col("Route", "Rota", 90), new Col("Aircraft", "Uçak", 150), new Col("Std", "STD", 60, "HH:mm"),
                new Col("Etd", "ETD", 60, "HH:mm"), new Col("Gate", "Kapı", 50), new Col("Captain", "Kaptan", 130), new Col("PaxText", "Yolcu", 80, Right: true), new Col("Status", "Durum", 130));
            Grids.StatusColumn(gv, "Status");
            Grids.Footer(gv, "FlightNo", SummaryItemType.Count, "{0} kayıt");
            gv.FocusedRowChanged += (s, e) => { if (gv.GetRow(e.FocusedRowHandle) is Flight f) ShowDetail(f); };
            ShowDetail(Data.DailyFlights.First(f => f.DelayMinutes > 0));
            Body.AddFill(new HStack().Weight(Ui.Card(null, null, grid)).Fixed(Ui.Card("Sefer detayı", null, _detail), 380), 480);
        }

        private void ShowDetail(Flight f)
        {
            _detail.Controls.Clear();
            var c = DelayCost.Calculate(f);
            var stack = new VStack { BackColor = Color.White, Padding = new Padding(0), Gap = 10, Dock = DockStyle.Fill };
            stack.Add(Ui.Label($"{f.FlightNo}  ·  {f.From} → {f.To}", 14f, FontStyle.Bold), 30);
            stack.Add(Ui.Chip(f.Status), 24);
            stack.Add(Ui.Fields(("Uçak", f.Aircraft), ("Kaptan", f.Captain), ("Kapı", f.Gate), ("STD / ETD", $"{f.Std:HH:mm} / {f.Etd:HH:mm}"), ("Yolcu", f.PaxText),
                                ("Gecikme", f.DelayMinutes > 0 ? $"{f.DelayCode} · {f.DelayReason} ({f.DelayMinutes} dk)" : "—")), 190);
            if (f.DelayMinutes > 0)
            {
                stack.Add(Ui.Section("Rötar maliyeti · canlı"), 18);
                stack.Add(Ui.Fields(("Kaçan aktarmalar", $"₺{c.MissedConnections:N0}"), ("Ekip ek görev", $"₺{c.CrewOvertime:N0}"), ("Yer hizmeti", $"₺{c.GroundHandling:N0}"),
                                    ("Ek yakıt", $"₺{c.ExtraFuel:N0}"), ("Yolcu hakları", $"₺{c.PassengerRights:N0}"), ("Toplam", $"₺{c.Total:N0}")), 176);
                stack.Add(Ui.Label($"Rötar 2 saati aşarsa ikram yükümlülüğü başlar: tahmini +₺{DelayCost.IfExceedsTwoHours(f):N0}", 9f, FontStyle.Bold, Theme.Warn.Fg, true), 40);
            }
            _detail.Controls.Add(stack);
        }
    }

    // ================================================================== CANLI UÇUŞ TAKİBİ
    public class LiveTrackingModule : ModuleBase
    {
        public LiveTrackingModule(IErpDataService d) : base(d, "Operasyon › Canlı Uçuş Takibi", "Canlı Uçuş Takibi", "23 uçak havada · konumlar 15 sn'de bir güncellenir · ADS-B + ACARS",
            Ui.Button("Uyarı kuralları"), Ui.Button("Tam ekran", true)) { }

        protected override void Build()
        {
            var live = Data.LiveFlights;
            Body.Add(Ui.KpiRow(
                Ui.Kpi("Havada", "23", $"{live.Count}'i harita alanında", trend: new double[] { 14, 17, 19, 22, 24, 21, 22, 23 }),
                Ui.Kpi("Kalkışa hazır", "12", "sonraki 30 dk"),
                Ui.Kpi("Son 1 saatte iniş", "18", "16'sı zamanında", "good"),
                Ui.Kpi("Ortalama rötar", "12 dk", "havadaki uçuşlarda", "warn", delta: "+3"),
                Ui.Kpi("Hava durumu uyarısı", "2", "TZX kar, ADB rüzgâr", "bad")), 116);

            var map = Maps.LiveFlights(live, Data.Airports, "XY 2118");
            var grid = Grids.Create(live, out var gv, new Col("FlightNo", "Sefer", 80), new Col("Route", "Rota", 90), new Col("Aircraft", "Uçak", 160), new Col("Atd", "ATD", 60, "HH:mm"),
                new Col("Eta", "ETA", 60, "HH:mm"), new Col("FlightLevel", "İrtifa", 70), new Col("GroundSpeedKt", "Hız (kt)", 70, Right: true), new Col("Progress", "İlerleme", 80, "P0"), new Col("Phase", "Faz", 90));
            Grids.StatusColumn(gv, "Phase");
            gv.OptionsView.ShowGroupPanel = false;
            var alerts = Ui.List(Data.Alerts.Select(a => (a.Severity == "Kritik" ? Theme.Bad.Fg : Theme.Hex("#C25E00"), a.Title, a.Detail, (string?)a.Time.ToString("HH:mm"))));
            var left = new VStack { Padding = new Padding(0) };
            left.Add(Ui.Card("Harita", "Türkiye · FIR İstanbul / Ankara", map), 460).AddFill(Ui.Card(null, null, grid), 260);
            Body.AddFill(new HStack().Weight(left).Fixed(Ui.Card("Canlı uyarılar", $"{Data.Alerts.Count} aktif", alerts), 340), 740);
        }
    }

    // ================================================================== KRİZ SİMÜLATÖRÜ
    public class CrisisModule : ModuleBase
    {
        private ComboBoxEdit _airport = new();
        private RadioGroup _duration = new();
        private CheckEdit _ftl = new() { Text = "Ekip süre limitlerini hesaba kat", Checked = true };
        private Panel _result = new() { Dock = DockStyle.Fill, BackColor = Theme.Canvas };

        public CrisisModule(IErpDataService d) : base(d, "Operasyon › Kriz Simülatörü", "Kriz senaryosu simülatörü", "Bir meydanın kapanmasının domino etkisini hesaplar · gerçek operasyona etki etmez",
            Ui.Button("Senaryoyu kaydet"), Ui.Button("Önerilen planı onaya gönder", true)) { }

        protected override void Build()
        {
            _airport.Properties.Items.Clear(); _duration.Properties.Items.Clear();
            _airport.Properties.Items.AddRange(new[] { "TZX · Trabzon", "VAN · Van", "ERZ · Erzurum", "ESB · Ankara" });
            _airport.SelectedIndex = 0;
            _duration.Properties.Items.AddRange(new[] { new DevExpress.XtraEditors.Controls.RadioGroupItem(1, "1 sa"), new DevExpress.XtraEditors.Controls.RadioGroupItem(3, "3 sa"), new DevExpress.XtraEditors.Controls.RadioGroupItem(6, "6 sa") });
            _duration.EditValue = 3; _duration.Properties.Columns = 3;
            var run = Ui.Button("Etkiyi hesapla", true, (_, __) => Run());
            var form = new VStack { BackColor = Color.White, Padding = new Padding(0), Gap = 8 };
            form.Add(Ui.Label("Olay türü: Meydan kapanması", 9.5f, FontStyle.Bold), 22).Add(Ui.Label("Meydan", 9f, FontStyle.Regular, Theme.Muted), 18).Add(_airport, 30)
                .Add(Ui.Label("Süre (başlangıç 20:00)", 9f, FontStyle.Regular, Theme.Muted), 18).Add(_duration, 34).Add(_ftl, 26).Add(run, 36);
            Body.AddFill(new HStack().Fixed(Ui.Card("Senaryo", "Canlı veriye dokunmaz", form), 300).Weight(_result), 640);
            Run();
        }

        private void Run()
        {
            var iata = (_airport.Text ?? "TZX").Substring(0, 3);
            var sc = new CrisisScenario { Airport = iata, StartLocal = Data.OperationClock.Date.AddHours(20), DurationHours = Convert.ToInt32(_duration.EditValue ?? 3), ConsiderFtl = _ftl.Checked };
            var impact = CrisisSimulator.Simulate(sc, Data.DailyFlights, Data.Crew);
            _result.Controls.Clear();
            var stack = new VStack { Dock = DockStyle.Fill, Padding = new Padding(0) };
            stack.Add(Ui.KpiRow(
                Ui.Kpi("Etkilenen sefer", impact.AffectedFlights.Count.ToString(), string.Join(", ", impact.AffectedFlights.Take(3).Select(f => f.FlightNo)), "warn"),
                Ui.Kpi("Uçak rotasyonu", impact.AffectedAircraft.Count.ToString(), string.Join(", ", impact.AffectedAircraft)),
                Ui.Kpi("Ekip etkisi", $"{impact.CrewAffected} kişi", $"{impact.CrewFtlBreaches} süre limiti aşımı", impact.CrewFtlBreaches > 0 ? "bad" : "neutral"),
                Ui.Kpi("Etkilenen yolcu", impact.PassengersAffected.ToString("N0"), $"{impact.MissedConnections} kaçan aktarma")), 116);
            var chain = Ui.List(impact.AffectedFlights.Select(f => (Theme.Hex("#C25E00"), $"{f.FlightNo} · {f.Route}", $"{f.Aircraft} · {f.Pax} yolcu · STD {f.Std:HH:mm}", (string?)f.Status)));
            stack.Add(Ui.Card("Etki zinciri", $"{iata} {sc.StartLocal:HH:mm}–{sc.StartLocal.AddHours(sc.DurationHours):HH:mm} kapalı · etkilenen seferler", chain), 230);
            var plans = new Columns(impact.Plans.Select(PlanCard).ToArray());
            stack.AddFill(plans, 240);
            _result.Controls.Add(stack);
        }

        private Control PlanCard(RecoveryPlan p)
        {
            var card = Ui.Card($"Plan {p.Code} · {p.Title}", p.Description, Ui.Fields(
                ("Toplam maliyet", $"₺{p.CostTry:N0}"), ("Ortalama rötar", $"{p.AverageDelayMinutes / 60} sa {p.AverageDelayMinutes % 60} dk"),
                ("Etkilenen yolcu", p.PassengersAffected.ToString("N0")), ("Ekip süre limitleri", p.CrewBreaches == 0 ? "Uyumlu" : $"{p.CrewBreaches} ihlal"),
                ("Yolcu memnuniyeti", $"{p.SatisfactionScore} / 100")), p.Recommended ? Ui.Chip("Önerilen", Theme.Good) : null);
            if (p.Recommended) { card.BorderColor = Theme.Teal; card.BorderWidth = 2f; }
            return card;
        }
    }

    // ================================================================== KIŞ OPERASYON MERKEZİ
    public class WinterOpsModule : ModuleBase
    {
        public WinterOpsModule(IErpDataService d) : base(d, "Operasyon › Kış Operasyon Merkezi", "Kış operasyon merkezi", "Doğu ve Karadeniz meydanları · SNOWTAM otomatik alınıyor · son güncelleme 19:40",
            Ui.Button("Kar tahmini (24 sa)"), Ui.Button("SNOWTAM al", true)) { }

        protected override void Build()
        {
            var ws = Data.WinterStatus;
            Body.Add(Ui.KpiRow(
                Ui.Kpi("Riskli meydan", ws.Count(w => w.Rwycc.Min() <= 4).ToString(), string.Join(", ", ws.Where(w => w.Rwycc.Min() <= 4).Select(w => w.Iata)), "bad"),
                Ui.Kpi("Buzlanma bekleyen uçak", Data.DeicingQueue.Count(j => j.Status != "Tamamlandı").ToString(), "ortalama bekleme 14 dk", "warn"),
                Ui.Kpi("Sıvı stoku (ortalama)", $"%{ws.Average(w => w.FluidStockPercent):0}", "KSY kritik seviyede"),
                Ui.Kpi("Yedek meydana yönlendirme", "1", "XY 1291 → ERZ önerisi"),
                Ui.Kpi("Kar riskli sefer (24 sa)", "14", "sabah ilk dalgada 6", "warn")), 116);

            var cards = new Columns(ws.Select(w => (Control)Ui.Card($"{w.Iata} · {w.Name}", $"RWYCC {w.RwyccText} · {w.TemperatureC}°C · görüş {w.Visibility}",
                Ui.Label($"{w.Note}\nSıvı stoku: %{w.FluidStockPercent} · {w.FluidType}", 9f, FontStyle.Regular, Theme.Muted, true))).ToArray()) { Gap = 10 };
            Body.Add(cards, 190);

            var grid = Grids.Create(Data.DeicingQueue, out var gv, new Col("FlightNo", "Sefer", 80), new Col("Aircraft", "Uçak", 150), new Col("Airport", "Meydan", 70), new Col("Pad", "Pad", 70),
                new Col("Fluid", "Sıvı", 80), new Col("Start", "Başlangıç", 80, "HH:mm"), new Col("HoldoverRemainingMin", "Kalan HOT (dk)", 100, Right: true), new Col("Status", "Durum", 130));
            Grids.StatusColumn(gv, "Status");
            var alt = Ui.Fields(("Sefer", "XY 1291 IST → TZX"), ("Öneri", "Erzurum (ERZ) · RWYCC 5/5/5"), ("Yakıt", "Yeterli (+38 dk)"), ("Yer hizmeti", "Hazır · 4 otobüs ayarlanabilir"));
            var altCard = Ui.Card("Yedek meydan önerisi", "Onay bekliyor", alt, Ui.Button("Planı onayla", true, (_, __) => Toast("Yedek meydan planı onaya gönderildi.")));
            Body.AddFill(new HStack().Weight(Ui.Card("Buzlanma önleme sırası", "Kalan koruma süresi (HOT) canlı", grid)).Fixed(altCard, 360), 300);
        }
    }

    // ================================================================== NOTAM
    public class NotamModule : ModuleBase
    {
        private MemoEdit _raw = new() { Dock = DockStyle.Fill };
        private LabelControl _plain = Ui.Label("", 10f, FontStyle.Regular, Theme.Text, true);

        public NotamModule(IErpDataService d) : base(d, "Operasyon › NOTAM ve Meydan Bilgisi", "NOTAM ve meydan bilgisi", "Uçtuğumuz meydanlar · her 5 dakikada otomatik güncellenir · son güncelleme 19:50",
            Ui.Button("Abonelikler"), Ui.Button("Brifing paketi oluştur", true)) { }

        protected override void Build()
        {
            var notams = Data.Notams;
            Body.Add(Ui.KpiRow(Ui.Kpi("Aktif NOTAM", notams.Count.ToString(), "örnek veri"), Ui.Kpi("Kritik", notams.Count(n => n.Critical).ToString(), "pist, ILS", "bad"),
                Ui.Kpi("Seferleri etkileyen", notams.Count(n => n.AffectedFlights.StartsWith("XY")).ToString(), "önümüzdeki 24 saat", "warn"), Ui.Kpi("Son 24 saatte yeni", "11", "3'ü kritik")), 116);
            var grid = Grids.Create(notams, out var gv, new Col("Id", "NOTAM", 90), new Col("AirportIcao", "Meydan", 70), new Col("Category", "Kategori", 120), new Col("Validity", "Geçerlilik", 210),
                new Col("PlainText", "Sade dil", 320), new Col("AffectedFlights", "Etkilenen", 160));
            gv.RowCellStyle += (s, e) => { if (e.Column.FieldName == "Category" && gv.GetRow(e.RowHandle) is Notam n && n.Critical) { e.Appearance.BackColor = Theme.Bad.Bg; e.Appearance.ForeColor = Theme.Bad.Fg; } };
            gv.FocusedRowChanged += (s, e) => { if (gv.GetRow(e.FocusedRowHandle) is Notam n) Show(n); };
            _raw.Properties.ReadOnly = true; _raw.Properties.Appearance.Font = new Font("Consolas", 10f);
            var detail = new VStack { BackColor = Color.White, Padding = new Padding(0) };
            detail.Add(Ui.Section("Orijinal metin (ICAO)"), 18).Add(_raw, 120).Add(Ui.Section("Sade dil"), 18).Add(_plain, 70);
            Show(notams[0]);
            Body.AddFill(new HStack().Weight(Ui.Card(null, null, grid)).Fixed(Ui.Card("Seçili NOTAM", null, detail), 420), 420);
        }

        private void Show(Notam n) { _raw.Text = n.RawText; _plain.Text = $"{n.PlainText}\nEtkilenen: {n.AffectedFlights}"; }
    }

    // ================================================================== VARDİYA DEVRİ
    public class ShiftHandoverModule : ModuleBase
    {
        public ShiftHandoverModule(IErpDataService d) : base(d, "Operasyon › Vardiya Devri", "Vardiya devir teslim", "OCC · Akşam vardiyası (16:00–00:00) → Gece vardiyası (00:00–08:00) · özet son 8 saatten otomatik derlendi",
            Ui.Button("Özeti yazdır"), Ui.Button("Okudum, devraldım", true)) { }

        protected override void Build()
        {
            var items = Data.ShiftItems.ToList();
            var grid = Grids.Create(items, out var gv, new Col("Section", "Bölüm", 160), new Col("Severity", "Önem", 80), new Col("Title", "Madde", 280), new Col("Detail", "Ayrıntı", 340), new Col("Owner", "Sorumlu", 120), new Col("Acknowledged", "Devralan onayı", 110));
            gv.OptionsBehavior.Editable = true; gv.OptionsBehavior.ReadOnly = false;
            foreach (DevExpress.XtraGrid.Columns.GridColumn c in gv.Columns) c.OptionsColumn.AllowEdit = c.FieldName == "Acknowledged";
            gv.OptionsBehavior.AutoExpandAllGroups = true; gv.Columns["Section"].GroupIndex = 0;
            Grids.StatusColumn(gv, "Severity");
            var note = Ui.Label("TZX için B planı onaylanırsa SAW'daki yedek ekibi 21:30'a kadar çağırmak gerekiyor. Kaptan Arslan ile konuştum, hazır. TC-XYF parçasının kargo takibi bende, sabah 08:00'de MRO ile teyit edin.", 10f, FontStyle.Regular, Theme.Text, true);
            var stats = Ui.Fields(("Gerçekleşen sefer", "96"), ("Zamanında kalkış", "%86,4"), ("Toplam rötar", "612 dk"), ("Rötar maliyeti", "₺284 B"), ("İptal", "2"), ("Açılan olay kaydı", "5"));
            var side = new VStack { Padding = new Padding(0) };
            side.Add(Ui.Card("Devredenin notu", "Okan K. · 19:48", note), 190).Add(Ui.Card("Vardiya özeti", "16:00–00:00", stats), 260);
            Body.Add(new Columns(Ui.Kpi("Devreden", "Okan K.", "Akşam vardiyası · hazırladı", "good"), Ui.Kpi("Devralan", "Selin A.", "Gece vardiyası · okuma bekleniyor", "warn"), Ui.Kpi("Açık madde", items.Count.ToString(), "onay kutularını işaretleyin")), 116);
            Body.AddFill(new HStack().Weight(Ui.Card("Otomatik vardiya özeti", "Devralan her maddeyi onaylar", grid)).Fixed(side, 360), 480);
        }
    }

    // ================================================================== YER HİZMETLERİ
    public class GroundModule : ModuleBase
    {
        public GroundModule(IErpDataService d) : base(d, "Operasyon › Yer Hizmetleri", "Yer hizmetleri", "Turnaround takibi · IST, SAW, ESB · görevler anlık güncelleniyor",
            Ui.Button("Apron haritası"), Ui.Button("Görev ata", true)) { }

        protected override void Build()
        {
            Body.Add(Ui.KpiRow(Ui.Kpi("Aktif turnaround", "12", "IST 7 · SAW 3 · ESB 2"), Ui.Kpi("Zamanında tamamlanma", "%91,4", "hedef %92", "good"),
                Ui.Kpi("Ortalama turnaround", "38 dk", "A320 hedefi 35 dk", "warn", delta: "+3 dk"), Ui.Kpi("İlk bagaj teslimi", "14 dk", "son bagaj 23 dk"),
                Ui.Kpi("Ekipman arızası", Data.GroundEquipment.Sum(e => e.Faults).ToString(), "GPU, bagaj bandı B-3", "bad")), 116);

            var gantt = new GanttControl { Dock = DockStyle.Fill };
            gantt.TreeListMappings.KeyFieldName = "Id";
            gantt.TreeListMappings.ParentFieldName = "ParentId";
            gantt.ChartMappings.StartDateFieldName = "Start";
            gantt.ChartMappings.FinishDateFieldName = "Finish";
            gantt.ChartMappings.TextFieldName = "Name";
            gantt.ChartMappings.ProgressFieldName = "Progress";
            gantt.DataSource = Data.TurnaroundTasks.ToList();
            gantt.OptionsBehavior.Editable = false;

            var eq = Ui.List(Data.GroundEquipment.Select(e => (e.Faults > 0 ? Theme.Bad.Fg : Theme.Good.Fg, e.Name, $"{e.Ready} / {e.Total} hazır", (string?)(e.Faults > 0 ? $"{e.Faults} arıza" : "Tamam"))));
            Body.Add(new HStack().Weight(Ui.Card("Turnaround · XY 1914 IST→FRA", "TC-XYL · Kapı D7 · hedef kalkış 20:05 · kritik yol: bagaj yükleme (tahmini +5 dk)", gantt))
                                 .Fixed(Ui.Card("Ekipman durumu", "IST apron", eq), 340), 380);

            var grid = Grids.Create(Data.ActiveTurnarounds, out var gv, new Col("FlightNo", "Sefer", 80), new Col("Aircraft", "Uçak", 160), new Col("Gate", "Kapı", 60), new Col("Start", "Başlangıç", 80),
                new Col("TargetOffBlock", "Hedef kalkış", 90, "HH:mm"), new Col("ProgressPercent", "İlerleme %", 90, Right: true), new Col("Status", "Durum", 130));
            Grids.StatusColumn(gv, "Status");
            Body.AddFill(Ui.Card("Aktif turnaround'lar", "IST · 12 uçak", grid), 260);
        }
    }
}
