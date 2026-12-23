using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DevExpress.Data;
using DevExpress.XtraEditors;
using DevExpress.XtraScheduler;
using FiratERP.Core.Logic;
using FiratERP.Core.Models;
using FiratERP.Core.Services;
using FiratERP.Desktop.Common;

namespace FiratERP.Desktop.Admin.Modules
{
    // ================================================================== FİLO VE BAKIM
    public class FleetModule : ModuleBase
    {
        private readonly Panel _health = new() { Dock = DockStyle.Fill, BackColor = Color.White };

        public FleetModule(IErpDataService d) : base(d, "Teknik › Filo ve Bakım", "Filo ve bakım", "42 uçak · CAMO ve MRO verileri · uçak sağlık skoru günlük hesaplanır",
            Ui.Button("Bakım planı"), Ui.Button("İş emri aç", true)) { }

        protected override void Build()
        {
            var fleet = Data.Fleet;
            Body.Add(Ui.KpiRow(
                Ui.Kpi("Servise hazır", fleet.Count(a => a.Status == "Servise hazır").ToString(), "örnek veride 8 uçak", "good"),
                Ui.Kpi("Planlı bakımda", fleet.Count(a => a.Status.Contains("Check")).ToString(), "A ve C check"),
                Ui.Kpi("AOG", fleet.Count(a => a.Status == "AOG").ToString(), "TC-XYF · ADB", "bad"),
                Ui.Kpi("Ertelenmiş arıza (MEL)", fleet.Sum(a => a.DeferredItems).ToString(), "tüm filo"),
                Ui.Kpi("Ortalama sağlık skoru", fleet.Average(a => a.HealthScore).ToString("0"), "100 üzerinden", trend: new double[] { 86, 87, 85, 88, 87, 86, 87 })), 116);

            var grid = Grids.Create(fleet, out var gv, new Col("Registration", "Tescil", 80), new Col("Type", "Tip", 90), new Col("Location", "Konum", 70), new Col("Status", "Durum", 120),
                new Col("FlightHours", "FH", 70, "N0", true), new Col("FlightCycles", "FC", 70, "N0", true), new Col("NextCheck", "Sonraki bakım", 120), new Col("Remaining", "Kalan", 110), new Col("HealthScore", "Sağlık", 70, Right: true));
            Grids.StatusColumn(gv, "Status");
            gv.RowCellStyle += (s, e) =>
            {
                if (e.Column.FieldName != "HealthScore" || gv.GetRow(e.RowHandle) is not Aircraft a) return;
                var c = a.HealthScore >= 85 ? Theme.Good : a.HealthScore >= 70 ? Theme.Warn : Theme.Bad;
                e.Appearance.BackColor = c.Bg; e.Appearance.ForeColor = c.Fg; e.Appearance.Font = Theme.F(9.25f, FontStyle.Bold);
            };
            gv.FocusedRowChanged += (s, e) => { if (gv.GetRow(e.FocusedRowHandle) is Aircraft a) ShowHealth(a); };
            ShowHealth(fleet.OrderBy(a => a.HealthScore).First());
            Body.Add(new HStack().Weight(Ui.Card("Filo", "Satıra tıklayın: sağ panelde sağlık skoru ayrıntısı", grid)).Fixed(Ui.Card("Uçak sağlık skoru", "Arıza, MEL, motor ve iniş takımı verisinden", _health), 360), 400);

            // AOG iş emri adımları (StepProgressBar)
            var steps = new DevExpress.XtraEditors.StepProgressBar { Dock = DockStyle.Fill };
            int current = -1, i = 0;
            foreach (var st in Data.AogSteps)
            {
                var item = new DevExpress.XtraEditors.StepProgressBarItem(st.Title);
                item.ContentBlock2.Caption = st.Detail;
                steps.Items.Add(item);
                if (st.Done || st.Current) current = i;
                i++;
            }
            steps.SelectedItemIndex = current;
            Body.Add(Ui.Card("AOG iş emri · TC-XYF (A321neo, ADB)", "Sol ana iniş takımı hidrolik kaçağı · parça İstanbul'dan yolda · tahmini servise dönüş 03:30", steps), 170);
        }

        private void ShowHealth(Aircraft a)
        {
            _health.Controls.Clear();
            var band = AircraftHealth.Band(a.HealthScore);
            var tone = a.HealthScore >= 85 ? Theme.Good : a.HealthScore >= 70 ? Theme.Warn : Theme.Bad;
            var s = new VStack { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(0), Gap = 8 };
            s.Add(Ui.Label($"{a.Registration} · {a.Type}", 13f, FontStyle.Bold), 26);
            s.Add(Ui.Label($"{a.HealthScore} / 100", 30f, FontStyle.Bold, tone.Fg), 52);
            s.Add(Ui.Chip(band, tone), 24);
            s.Add(new ProgressLine { Value = a.HealthScore / 100.0, BarColor = tone.Fg }, 10);
            s.Add(Ui.Section("Puanı düşüren etkenler"), 18);
            var factors = AircraftHealth.Factors(a).ToList();
            s.Add(factors.Count == 0 ? Ui.Label("Olumsuz etken yok.", 9.5f, FontStyle.Regular, Theme.Muted) : Ui.Fields(factors.Select(f => (f.Factor, $"−{f.Points}")).ToArray()), Math.Max(30, factors.Count * 30));
            s.Add(Ui.Fields(("Tekrarlayan arıza (30 gün)", a.RecurringDefects.ToString()), ("Ertelenmiş arıza", a.DeferredItems.ToString()), ("EGT marjı düşüşü", $"{a.EgtMarginDrop:0.0} °C"), ("İniş takımı ömrü", $"%{a.LandingGearLifeUsedPercent}")), 130);
            _health.Controls.Add(s);
        }
    }

    // ================================================================== EMNİYET VE KALİTE
    public class SafetyModule : ModuleBase
    {
        public SafetyModule(IErpDataService d) : base(d, "Teknik › Emniyet ve Kalite", "Emniyet ve kalite (SMS)", "Emniyet raporları, risk matrisi ve düzeltici faaliyetler · ICAO Annex 19",
            Ui.Button("Denetim planı"), Ui.Button("Emniyet raporu yaz", true)) { }

        protected override void Build()
        {
            var r = Data.SafetyReports;
            Body.Add(Ui.KpiRow(
                Ui.Kpi("Açık rapor", r.Count(x => x.Status != "Kapandı").ToString(), "son 30 gün"),
                Ui.Kpi("Kabul edilemez risk", r.Count(x => x.Risk == "Kabul edilemez").ToString(), "hemen önlem gerekli", "bad"),
                Ui.Kpi("Tolere edilebilir", r.Count(x => x.Risk == "Tolere edilebilir").ToString(), "izleme ve azaltma", "warn"),
                Ui.Kpi("Raporlama kültürü", "142", "bu yıl gönüllü rapor", "good", delta: "+%18")), 116);

            // 5×5 risk matrisi
            var matrix = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 6, RowCount = 6, BackColor = Color.White };
            for (int c = 0; c < 6; c++) matrix.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, c == 0 ? 22 : 15.6f));
            for (int row = 0; row < 6; row++) matrix.RowStyles.Add(new RowStyle(SizeType.Percent, row == 5 ? 12 : 17.6f));
            string[] sev = { "İhmal", "Küçük", "Ciddi", "Tehlikeli", "Felaket" };
            string[] lik = { "Sık (5)", "Olası (4)", "Ara sıra (3)", "Düşük (2)", "Çok düşük (1)" };
            for (int row = 0; row < 5; row++)
            {
                int likelihood = 5 - row;
                matrix.Controls.Add(Cell(lik[row], Color.White, Theme.Muted), 0, row);
                for (int col = 1; col <= 5; col++)
                {
                    int severity = col, score = likelihood * severity;
                    var tone = score >= 12 ? Theme.Bad : score >= 6 ? Theme.Warn : Theme.Good;
                    int count = r.Count(x => x.Likelihood == likelihood && x.Severity == severity);
                    matrix.Controls.Add(Cell(count > 0 ? $"{score}\n● {count}" : score.ToString(), tone.Bg, tone.Fg), col, row);
                }
            }
            matrix.Controls.Add(Cell("", Color.White, Theme.Muted), 0, 5);
            for (int col = 1; col <= 5; col++) matrix.Controls.Add(Cell(sev[col - 1], Color.White, Theme.Muted), col, 5);

            var grid = Grids.Create(r, out var gv, new Col("No", "No", 90), new Col("Date", "Tarih", 80, "dd.MM.yyyy"), new Col("Type", "Tür", 150), new Col("AircraftOrFlight", "Uçak / sefer", 120),
                new Col("Risk", "Risk", 120), new Col("Owner", "Sorumlu", 120), new Col("Status", "Durum", 110));
            Grids.StatusColumn(gv, "Risk", "Status");
            Body.AddFill(new HStack().Fixed(Ui.Card("Risk matrisi", "Olasılık × şiddet · sayılar rapor adedi", matrix), 460).Weight(Ui.Card("Emniyet raporları", null, grid)), 420);
        }

        private static Control Cell(string text, Color back, Color fore)
        {
            var l = new LabelControl { Text = text, Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None, Margin = new Padding(2) };
            l.Appearance.BackColor = back; l.Appearance.ForeColor = fore; l.Appearance.Font = Theme.F(9f, FontStyle.Bold);
            l.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
            l.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
            l.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
            return l;
        }
    }

    // ================================================================== EKİP ROSTER
    public class CrewRosterModule : ModuleBase
    {
        public CrewRosterModule(IErpDataService d) : base(d, "Personel › Ekip Roster", "Ekip roster", "21–27 Aralık 2026 haftası · uçuş süre limitleri (FTL) otomatik kontrol edilir",
            Ui.Button("Otomatik doldur"), Ui.Button("Roster'ı yayınla", true)) { }

        protected override void Build()
        {
            var crew = Data.Crew;
            Body.Add(Ui.KpiRow(
                Ui.Kpi("Planlanan ekip", crew.Count.ToString(), "örnek veri"),
                Ui.Kpi("Limite yakın", crew.Count(Ftl.NearLimit).ToString(), "FTL %90 üzeri", "warn"),
                Ui.Kpi("Atanmamış görev", Data.CrewDuties.Count(x => x.Kind == "Open").ToString(), "bu hafta", "bad"),
                Ui.Kpi("Yedek (standby)", Data.CrewDuties.Count(x => x.Kind == "Standby").ToString(), "IST ve SAW")), 116);

            var storage = new SchedulerDataStorage();
            storage.Resources.Mappings.Id = "Id";
            storage.Resources.Mappings.Caption = "Name";
            storage.Resources.DataSource = crew.Select(c => new { c.Id, Name = $"{c.Name} · {c.Role}" }).ToList();
            storage.Appointments.Mappings.AppointmentId = "Id";
            storage.Appointments.Mappings.Start = "Start";
            storage.Appointments.Mappings.End = "End";
            storage.Appointments.Mappings.Subject = "Subject";
            storage.Appointments.Mappings.ResourceId = "CrewId";
            storage.Appointments.Mappings.Label = "Label";
            var labels = new[] { ("Flight", "Uçuş", Theme.Hex("#CFE6E7")), ("Standby", "Yedek", Theme.Hex("#E8EEF5")), ("Training", "Eğitim", Theme.Hex("#F3EDFA")), ("Leave", "İzin", Theme.Hex("#EFF1F3")),
                                 ("Layover", "Konaklama", Theme.Hex("#FFF8DB")), ("Risk", "FTL riski", Theme.Hex("#FDECEE")), ("Open", "Atanmamış", Theme.Hex("#FFF4E5")) };
            storage.Appointments.Labels.Clear();
            for (int i = 0; i < labels.Length; i++) storage.Appointments.Labels.Add(i, labels[i].Item2, labels[i].Item2, labels[i].Item3);
            storage.Appointments.DataSource = Data.CrewDuties.Select(x => new { x.Id, x.CrewId, x.Start, x.End, x.Subject, Label = Array.FindIndex(labels, l => l.Item1 == x.Kind) }).ToList();

            var scheduler = new SchedulerControl { Dock = DockStyle.Fill, DataStorage = storage };
            scheduler.ActiveViewType = SchedulerViewType.Timeline;
            scheduler.GroupType = SchedulerGroupType.Resource;
            scheduler.Start = new DateTime(2026, 12, 21);
            scheduler.TimelineView.Scales.Clear();
            scheduler.TimelineView.Scales.Add(new TimeScaleDay());
            scheduler.OptionsView.ResourceHeaders.RotateCaption = false;
            scheduler.OptionsView.ResourceHeaders.Height = 170;
            scheduler.TimelineView.AppointmentDisplayOptions.AppointmentAutoHeight = true;
            scheduler.OptionsCustomization.AllowAppointmentEdit = UsedAppointmentType.None;
            scheduler.OptionsCustomization.AllowAppointmentCreate = UsedAppointmentType.None;

            var ftl = Grids.Create(crew, out var gv, new Col("Name", "Ad", 130), new Col("Role", "Görev", 80), new Col("Duty7Days", "7 gün görev", 80, Right: true), new Col("Flight28Days", "28 gün uçuş", 80, Right: true), new Col("FlightYear", "Yıllık", 70, Right: true));
            gv.OptionsView.ShowGroupPanel = false; gv.OptionsView.ShowAutoFilterRow = false;
            gv.RowCellStyle += (s, e) =>
            {
                if (gv.GetRow(e.RowHandle) is not CrewMember c) return;
                bool near = e.Column.FieldName switch { "Duty7Days" => c.Duty7Days >= 54, "Flight28Days" => c.Flight28Days >= 90, "FlightYear" => c.FlightYear >= 810, _ => false };
                if (near) { e.Appearance.BackColor = Theme.Bad.Bg; e.Appearance.ForeColor = Theme.Bad.Fg; }
            };
            Body.AddFill(new HStack().Weight(Ui.Card("Haftalık görünüm", "Zaman çizelgesi · ekip üyesine göre gruplu", scheduler)).Fixed(Ui.Card("FTL durumu", $"Limitler: 7 gün {Ftl.Duty7DaysLimit} sa · 28 gün {Ftl.Flight28DaysLimit} sa · yıl {Ftl.FlightYearLimit} sa", ftl), 440), 480);
        }
    }

    // ================================================================== İNSAN KAYNAKLARI
    public class HrModule : ModuleBase
    {
        public HrModule(IErpDataService d) : base(d, "Personel › İnsan Kaynakları", "İnsan kaynakları", "3.412 çalışan · eğitim, lisans ve izin takibi",
            Ui.Button("Bordro dönemi"), Ui.Button("Personel ekle", true)) { }

        protected override void Build()
        {
            Body.Add(Ui.KpiRow(Ui.Kpi("Toplam çalışan", "3.412", "kokpit 486 · kabin 1.284"), Ui.Kpi("Açık pozisyon", "38", "12'si kabin ekibi"),
                Ui.Kpi("Süresi dolacak eğitim", "64", "30 gün içinde", "warn"), Ui.Kpi("İzin talebi", Data.LeaveRequests.Count.ToString(), "onay bekliyor"), Ui.Kpi("Devir oranı", "%4,1", "yıllık", "good", delta: "−0,6")), 116);
            var grid = Grids.Create(Data.Employees, out var gv, new Col("Sicil", "Sicil", 70), new Col("Name", "Ad soyad", 150), new Col("Department", "Birim", 130), new Col("Title", "Unvan", 150),
                new Col("Base", "Üs", 60), new Col("Training", "Eğitim / lisans", 180), new Col("Status", "Durum", 110));
            Grids.StatusColumn(gv, "Status");
            var leaves = Ui.List(Data.LeaveRequests.Select(l => (l.RosterWarning != null ? Theme.Hex("#C25E00") : Theme.Teal, $"{l.Name} · {l.Type}", l.Period + (l.RosterWarning != null ? $" · {l.RosterWarning}" : ""), (string?)"Bekliyor")));
            var dist = Charts.HorizontalBars("Çalışan", new (string, double)[] { ("Kabin", 1284), ("Yer hizmetleri", 712), ("Kokpit", 486), ("Teknik", 438), ("Ticari", 286), ("Genel müdürlük", 206) }, "{V:N0}");
            var side = new VStack { Padding = new Padding(0) };
            side.Add(Ui.Card("İzin talepleri", "Roster etkisi kontrol edildi", leaves), 230).AddFill(Ui.Card("Birimlere göre dağılım", null, dist), 220);
            Body.AddFill(new HStack().Weight(Ui.Card("Personel listesi", null, grid)).Fixed(side, 400), 480);
        }
    }

    // ================================================================== REZERVASYONLAR
    public class BookingsModule : ModuleBase
    {
        public BookingsModule(IErpDataService d) : base(d, "Ticari › Rezervasyonlar", "Rezervasyonlar", "PNR yönetimi · tüm satış kanalları · bugün",
            Ui.Button("Fiyat kuralları"), Ui.Button("Yeni rezervasyon", true)) { }

        protected override void Build()
        {
            var b = Data.Bookings;
            Body.Add(Ui.KpiRow(Ui.Kpi("Bugünkü satış", "4.862 PNR", "7.940 yolcu", trend: new double[] { 3.9, 4.1, 4.4, 4.0, 4.6, 4.7, 4.86 }), Ui.Kpi("Gelir", "₺18,4 M", "bütçenin %104'ü", "good", delta: "+%6,2"),
                Ui.Kpi("Ortalama bilet", "₺2.318", "dış hat ₺6.940"), Ui.Kpi("Web + mobil payı", "%61", "doğrudan satış", "good"), Ui.Kpi("İade / değişiklik", "312", "TZX iptali kaynaklı 118", "warn")), 116);
            var grid = Grids.Create(b, out var gv, new Col("Pnr", "PNR", 80), new Col("LeadPassenger", "Yolcu", 150), new Col("Pax", "Kişi", 50, Right: true), new Col("Itinerary", "Güzergâh", 140),
                new Col("FirstFlight", "İlk uçuş", 140), new Col("Cabin", "Kabin", 80), new Col("Channel", "Kanal", 100), new Col("AmountText", "Tutar", 100, Right: true), new Col("Status", "Durum", 110));
            Grids.StatusColumn(gv, "Status");
            Grids.Footer(gv, "Pnr", SummaryItemType.Count, "{0} PNR");
            var channels = Charts.HorizontalBars("Gelir", Data.RevenueByChannel.Select(r => (r.Channel, (double)r.RevenueM)), "₺{V:0.0} M");
            Body.AddFill(new HStack().Weight(Ui.Card("Rezervasyon listesi", null, grid)).Fixed(Ui.Card("Satış kanalları", "Bugün · milyon ₺", channels), 380), 460);
        }
    }

    // ================================================================== FİNANS
    public class FinanceModule : ModuleBase
    {
        public FinanceModule(IErpDataService d) : base(d, "Finans › Finans ve Muhasebe", "Finans ve muhasebe", "Aralık 2026 · gelir-gider, bütçe sapması, maliyet merkezleri",
            Ui.Button("Dönem kapanışı"), Ui.Button("Fatura gir", true)) { }

        protected override void Build()
        {
            var m = Data.MonthlyFinance;
            var last = m.Last();
            Body.Add(Ui.KpiRow(Ui.Kpi("Aylık gelir", $"₺{last.RevenueM:0} M", last.Month, "good", m.Select(x => (double)x.RevenueM).ToArray()),
                Ui.Kpi("Aylık gider", $"₺{last.ExpenseM:0} M", "yakıt payı %34", trend: m.Select(x => (double)x.ExpenseM).ToArray()),
                Ui.Kpi("Faaliyet kârı", $"₺{last.RevenueM - last.ExpenseM:0} M", $"marj %{(last.RevenueM - last.ExpenseM) / last.RevenueM * 100:0.0}", "good"),
                Ui.Kpi("Nakit", "₺1,92 Mr", "47 günlük gider"), Ui.Kpi("Onay bekleyen ödeme", "₺4,8 M", "11 fatura", "warn")), 116);
            var chart = Charts.GroupedBars(m.Select(x => (x.Month, (double)x.RevenueM, (double)x.ExpenseM)), "Gelir", "Gider", Theme.Teal, Theme.Navy);
            var cc = Grids.Create(Data.CostCenters, out var gv, new Col("Name", "Maliyet merkezi", 170), new Col("ActualM", "Gerçekleşen (M₺)", 110, "N1", true), new Col("BudgetM", "Bütçe (M₺)", 100, "N1", true), new Col("VariancePercent", "Sapma %", 80, "+0.0;-0.0;0", true));
            gv.OptionsView.ShowGroupPanel = false;
            gv.RowCellStyle += (s, e) =>
            {
                if (e.Column.FieldName != "VariancePercent" || gv.GetRow(e.RowHandle) is not CostCenter c) return;
                var t = c.VariancePercent > 3 ? Theme.Bad : c.VariancePercent > 0 ? Theme.Warn : Theme.Good;
                e.Appearance.ForeColor = t.Fg; e.Appearance.Font = Theme.F(9.25f, FontStyle.Bold);
            };
            Body.Add(new HStack().Weight(Ui.Card("Gelir ve gider", "Son 6 ay · milyon ₺", chart), 3).Weight(Ui.Card("Maliyet merkezleri", "Aralık · bütçeye göre", cc), 2), 360);
            var approvals = Ui.List(Data.Approvals.Select(a => (a.Urgent ? Theme.Bad.Fg : Theme.Teal, a.Title, $"{a.Module} · {a.Meta}", (string?)a.Amount)));
            Body.Add(Ui.Card("Onay bekleyenler", "Finans onay akışı", approvals), 240);
        }
    }

    // ================================================================== RAPORLAR
    public class ReportsModule : ModuleBase
    {
        public ReportsModule(IErpDataService d) : base(d, "Yönetim › Raporlar ve Analiz", "Raporlar ve analiz", "Hazır raporlar, zamanlanmış gönderimler ve özel analizler",
            Ui.Button("Zamanlanmış gönderimler"), Ui.Button("Yeni rapor", true)) { }

        protected override void Build()
        {
            var reports = Data.Reports;
            Body.Add(Ui.KpiRow(Ui.Kpi("Hazır rapor", reports.Count.ToString(), "örnek katalog"), Ui.Kpi("Zamanlanmış", reports.Count(r => r.Schedule != "—" && r.Schedule != "").ToString(), "e-posta ile gönderiliyor"),
                Ui.Kpi("Favori", reports.Count(r => r.Favorite).ToString(), "sizin listeniz", "good"), Ui.Kpi("Bu ay çalıştırılan", "1.284", "en çok: Günlük operasyon")), 116);
            var grid = Grids.Create(reports, out var gv, new Col("Title", "Rapor", 220), new Col("Category", "Kategori", 120), new Col("Description", "Açıklama", 320), new Col("Formats", "Biçim", 110), new Col("Schedule", "Zamanlama", 140), new Col("LastRun", "Son çalışma", 110));
            gv.OptionsBehavior.AutoExpandAllGroups = true; gv.Columns["Category"].GroupIndex = 0;
            var run = Ui.Button("Seçili raporu çalıştır", true, (_, __) =>
            {
                if (gv.GetFocusedRow() is ReportDef r) Toast($"\"{r.Title}\" örnek veriyle hazırlandı. Gerçek sürümde XtraReports ile PDF/Excel üretilir.");
            });
            Body.AddFill(Ui.Card("Rapor kataloğu", "Kategoriye göre gruplu", grid, run), 480);
        }
    }

    // ================================================================== KULLANICILAR VE YETKİLER
    public class UsersModule : ModuleBase
    {
        private readonly Panel _perm = new() { Dock = DockStyle.Fill, BackColor = Color.White };

        public UsersModule(IErpDataService d) : base(d, "Yönetim › Kullanıcılar ve Yetkiler", "Kullanıcılar ve yetkiler", "Rol tabanlı erişim · iki adımlı doğrulama · denetim kaydı",
            Ui.Button("Denetim kaydını dışa aktar"), Ui.Button("Kullanıcı ekle", true)) { }

        protected override void Build()
        {
            Body.Add(Ui.KpiRow(Ui.Kpi("Aktif kullanıcı", "1.946", "son 30 gün"), Ui.Kpi("2FA kullanımı", "%97,4", "personel hesapları", "good"),
                Ui.Kpi("Rol sayısı", Data.Roles.Count.ToString(), "özelleştirilebilir"), Ui.Kpi("Başarısız giriş (24 sa)", "23", "3 hesap kilitlendi", "warn")), 116);
            var roles = Grids.Create(Data.Roles, out var rv, new Col("Name", "Rol", 170), new Col("Description", "Açıklama", 260), new Col("UserCount", "Kullanıcı", 70, Right: true));
            rv.OptionsView.ShowGroupPanel = false;
            rv.FocusedRowChanged += (s, e) => { if (rv.GetRow(e.FocusedRowHandle) is RoleDef r) ShowPermissions(r.Name); };
            if (Data.Roles.Count > 0) ShowPermissions(Data.Roles[0].Name);
            Body.Add(new HStack().Weight(Ui.Card("Roller", "Bir rol seçin", roles)).Weight(Ui.Card("Yetki matrisi", "Görüntüle · oluştur · düzenle · onayla · dışa aktar", _perm)), 330);
            var audit = Grids.Create(Data.AuditLog, out var av, new Col("Time", "Zaman", 120, "dd.MM HH:mm:ss"), new Col("User", "Kullanıcı", 120), new Col("Action", "İşlem", 200), new Col("Record", "Kayıt", 200), new Col("Client", "İstemci", 140), new Col("Result", "Sonuç", 100));
            Grids.StatusColumn(av, "Result");
            Body.AddFill(Ui.Card("Denetim kaydı", "Tüm kritik işlemler değiştirilemez şekilde saklanır", audit), 260);
        }

        private void ShowPermissions(string role)
        {
            _perm.Controls.Clear();
            var g = Grids.Create(Data.PermissionsFor(role), out var gv, new Col("Module", "Modül", 160), new Col("View", "Görüntüle", 80), new Col("Create", "Oluştur", 80), new Col("Edit", "Düzenle", 80), new Col("Approve", "Onayla", 80), new Col("Export", "Dışa aktar", 80));
            gv.OptionsView.ShowGroupPanel = false; gv.OptionsView.ShowAutoFilterRow = false;
            gv.RowCellStyle += (s, e) =>
            {
                if (e.Column.FieldName == "Module") return;
                var v = e.CellValue as string ?? "";
                var t = v == "✓" ? Theme.Good : v == "Kısıtlı" ? Theme.Warn : Theme.Neutral;
                e.Appearance.ForeColor = t.Fg; e.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
            };
            _perm.Controls.Add(g);
        }
    }

    // ================================================================== TANIMLAR
    public class DefinitionsModule : ModuleBase
    {
        public DefinitionsModule(IErpDataService d) : base(d, "Yönetim › Sistem ve Tanımlar", "Sistem ve tanımlar", "Ana veriler: meydanlar, uçak tipleri, gecikme kodları, sistem ayarları",
            Ui.Button("İçe aktar"), Ui.Button("Yeni tanım", true)) { }

        protected override void Build()
        {
            var tabs = new DevExpress.XtraTab.XtraTabControl { Dock = DockStyle.Fill };
            var airports = new DevExpress.XtraTab.XtraTabPage { Text = "Meydanlar" };
            airports.Controls.Add(Grids.Create(Data.Airports, new Col("Icao", "ICAO", 60), new Col("Iata", "IATA", 50), new Col("Name", "Ad", 220), new Col("City", "Şehir", 110), new Col("Category", "Kategori", 100),
                new Col("Feature", "Özellik", 200), new Col("Alternate", "Yedek meydan", 100), new Col("MinConnectionMinutes", "MCT (dk)", 70, Right: true), new Col("WinterOps", "Kış op.", 60)));
            var delay = new DevExpress.XtraTab.XtraTabPage { Text = "Gecikme kodları (IATA)" };
            delay.Controls.Add(Grids.Create(new[]
            {
                new { Kod = "11", Grup = "Yolcu ve bagaj", Açıklama = "Geç check-in / kabul" },
                new { Kod = "41", Grup = "Teknik", Açıklama = "Uçak arızası" },
                new { Kod = "63", Grup = "Ekip", Açıklama = "Kokpit ekibinin geç gelmesi" },
                new { Kod = "71", Grup = "Hava durumu", Açıklama = "Kalkış meydanı hava durumu" },
                new { Kod = "75", Grup = "Hava durumu", Açıklama = "Buzlanma önleme" },
                new { Kod = "81", Grup = "Hava trafik", Açıklama = "ATFM · rota kısıtı" },
                new { Kod = "93", Grup = "Rotasyon", Açıklama = "Önceki seferden gelen rötar" },
            }, new Col("Kod", "Kod", 60), new Col("Grup", "Grup", 160), new Col("Açıklama", "Açıklama", 340)));
            var settings = new DevExpress.XtraTab.XtraTabPage { Text = "Sistem ayarları" };
            settings.Controls.Add(new Panel { Dock = DockStyle.Fill, Padding = new Padding(16), BackColor = Color.White, Controls = { Ui.Fields(
                ("Veri kaynağı", "Örnek veri (bellek içi) · MSSQL için README'ye bakın"), ("Saat dilimi", "Europe/Istanbul (TRT, UTC+3)"), ("Para birimi", "TRY"), ("Rötar toleransı", "15 dakika"),
                ("Oturum zaman aşımı", "30 dakika"), ("Personel için 2FA", "Zorunlu"), ("Şifre politikası", "En az 12 karakter, 90 gün"), ("Yedekleme", "Her gece 02:00 · 30 gün saklama")) } });
            tabs.TabPages.AddRange(new[] { airports, delay, settings });
            Body.AddFill(Ui.Card(null, null, tabs), 520);
        }
    }
}
