using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using FiratERP.Core.Logic;
using FiratERP.Core.Models;
using FiratERP.Core.Services;
using FiratERP.Desktop.Common;
using FiratERP.Desktop.Data;

namespace FiratERP.Desktop.Design
{
    /// <summary>Yönetim ekranlarındaki canlı kartlar ve göstergeler. Her değer veritabanındaki kayıtlardan hesaplanır.</summary>
    public partial class AdminWindow
    {
        private readonly List<LiveCard> _cards = new();
        private Control? _chat;
        private int _crewId = 1, _tab;
        private string _icao = "LTCG"; private bool _critOnly;
        private static readonly Color Ink = Painter.Ink, Red = Painter.Red, Orange = Painter.Orange, Green = Painter.Green, Teal = Painter.Teal;
        private static string N(double v, string f = "N0") => v.ToString(f, Tr);
        private static string Pct(double a, double b, string f = "0.0") => b == 0 ? "—" : "%" + (100 * a / b).ToString(f, Tr);
        private List<ActionItem> Acts(string kind) => _db == null ? new() : _db.Set<ActionItem>().Where(i => i.Kind == kind).OrderByDescending(i => i.CreatedAt).ToList();
        private static bool Done(ActionItem i) => i.Status is "Tamamlandı" or "Kapandı";
        /// <summary>Satır seçili değilse tablonun ilk kaydı kullanılır; kart hiçbir zaman örnek veri göstermez.</summary>
        private T? Cur<T>(IEnumerable<T> all) where T : class => _grids.Select(g => g.Grid.Selected).OfType<T>().FirstOrDefault() ?? all.FirstOrDefault();
        internal IEnumerable<(string, Action)> CardActions() => _cards.SelectMany(c => c.Actions());
        private void Repaint() { foreach (var c in _cards) c.Rebuild(); }

        private void ClearCards()
        {
            foreach (var c in _cards) { _scroll.Controls.Remove(c); c.Dispose(); }
            _cards.Clear();
            if (_chat != null) { _scroll.Controls.Remove(_chat); _chat.Dispose(); _chat = null; }
        }

        private void BuildCards(DesignState cap)
        {
            ClearCards(); _tab = 0;
            var b = Builders(cap.Meta.screen);
            for (int i = 0; i < cap.Meta.cards.Count && i < b.Length; i++)
            {
                var r = cap.Meta.cards[i]; var area = new RectangleF((float)r.x, (float)r.y, (float)r.w, (float)r.h);
                if (cap.Meta.screen == "Asistan" && i == 0)
                {
                    _chat = new ChatPanel(new AssistantEngine(AssistantEngine.Mode.Operations, D, _user), null, "Operasyon Asistanı", "Uçuş, filo, ekip, NOTAM ve maliyet verilerine erişir", false) { Dock = DockStyle.None, Tag = area };
                    ((ChatPanel)_chat).Command += ChatCommand; _scroll.Controls.Add(_chat); _chat.BringToFront(); continue;
                }
                var c = new LiveCard(area, Zoom, b[i]); _cards.Add(c); _scroll.Controls.Add(c); c.BringToFront();
            }
            foreach (var (g, _) in _grids) g.View.FocusedRowChanged += (_, __) => Repaint();
        }

        private void PlaceCards()
        {
            Rectangle P(RectangleF r) => new(_body.Left + S(r.X), _body.Top + S(r.Y - Header), S(r.Width), S(r.Height));
            foreach (var c in _cards) c.Bounds = P(c.Area);
            if (_chat?.Tag is RectangleF a) _chat.Bounds = P(new RectangleF(a.X, a.Y, a.Width, Math.Min(a.Height, 640)));
        }

        // ================================================================== göstergeler
        private (string L, string V, string S)[] Kpis(string screen)
        {
            var fl = D.DailyFlights; var late = fl.Where(f => f.DelayMinutes > 0).ToList(); var fleet = D.Fleet;
            int cancel = fl.Count(f => f.Status.Contains("İptal")), flying = fl.Count(f => f.Status.Contains("Uçuşta"));
            int ready = fleet.Count(a => a.Status.Contains("hazır"));
            double ontime = fl.Count == 0 ? 0 : 100.0 * fl.Count(f => f.DelayMinutes == 0 && !f.Status.Contains("İptal")) / fl.Count;
            string Diff(double v, double t) => "hedef %" + t.ToString("0") + " · fark " + (v - t).ToString("+0.0;−0.0;0", Tr);
            string load = Pct(fl.Sum(f => f.Pax), fl.Sum(f => f.Capacity)); string sefer = $"{flying} uçuşta · {fl.Count - flying - cancel} yerde";
            var clock = D.OperationClock; var fin = D.MonthlyFinance.LastOrDefault(); var prev = D.MonthlyFinance.Reverse().Skip(1).FirstOrDefault();
            decimal cost = D.CostCenters.Sum(c => c.ActualM);
            switch (screen)
            {
                case "Main": return new[] { ("Bugünkü sefer", N(fl.Count), sefer), ("Zamanında kalkış", "%" + ontime.ToString("0.0", Tr), Diff(ontime, 90)), ("Rötarlı sefer", N(late.Count), late.Count == 0 ? "rötar yok" : $"ortalama {late.Average(f => f.DelayMinutes):0} dk"),
                    ("İptal", N(cancel), "bugün iptal edilen"), ("Rötar maliyeti · bugün", $"₺{late.Sum(f => DelayCost.Calculate(f).Total) / 1000m:0.#} B", $"{late.Count} rötarlı sefer · canlı hesap") };
                case "Panel":
                    var otp = D.OtpLast14Days.LastOrDefault(); int crit = D.Alerts.Count(a => a.Severity == "Kritik");
                    return new[] { ("Bugünkü sefer", N(fl.Count), sefer), ("Zamanında kalkış", "%" + otp.ToString("0.0", Tr), Diff(otp, 90)), ("Doluluk oranı", load, "yolcu / kapasite"), ("Günlük gelir", $"₺{D.RevenueByChannel.Sum(r => r.RevenueM).ToString("0.0", Tr)} M", $"{D.RevenueByChannel.Count} satış kanalı"),
                        ("Filo kullanılabilirliği", Pct(ready, fleet.Count), $"{ready} / {fleet.Count} uçak hazır"), ("Kritik uyarı", N(crit), $"{D.Alerts.Count} uyarı içinde") };
                case "Canli":
                    var lv = D.LiveFlights; var bd = D.Traffic.Board; var tn = D.Traffic.Now; int Ph(params string[] x) => lv.Count(f => x.Contains(f.Phase));
                    return new[] { ("Havada", N(lv.Count), $"{bd.Count} seferlik günlük planda"), ("Tırmanışta", N(Ph("Kalkış", "Tırmanış")), "kalkış sonrası"), ("Düz uçuşta", N(Ph("Düz uçuş")), "seyir irtifasında"), ("Alçalmada", N(Ph("Alçalma", "Yaklaşma", "İniş")), "inişe yaklaşan"),
                        ("1 saat içinde kalkacak", N(bd.Count(f => (f.Etd ?? f.Std) > tn && (f.Etd ?? f.Std) <= tn.AddHours(1) && !f.Status.Contains("İptal"))), "biniş ve hazırlık") };
                case "Filo":
                    var aog = fleet.Where(a => a.Status == "AOG").ToList(); int maint = fleet.Count(a => a.Status.Contains("Check") || a.Status.Contains("Bakım")), steps = D.AogSteps.Count(s => !s.Done);
                    return new[] { ("Kullanılabilirlik", Pct(ready, fleet.Count), $"{ready} / {fleet.Count} uçak servise hazır"), ("Planlı bakımda", N(maint), "bakımdaki uçak"), ("Yerde arızalı (AOG)", N(aog.Count), aog.Count == 0 ? "arızalı uçak yok" : Fit(string.Join(", ", aog.Select(a => a.Registration)), 28)),
                        ("Açık iş emri adımı", N(steps), $"{fleet.Sum(a => a.DeferredItems)} ertelenmiş arıza (MEL)"), ("Ortalama sağlık skoru", fleet.Count == 0 ? "—" : N(fleet.Average(a => a.HealthScore)), $"en düşük {fleet.OrderBy(a => a.HealthScore).FirstOrDefault()?.Registration}") };
                case "Emniyet":
                    var sr = D.SafetyReports; var open = sr.Where(s => s.Status != "Kapandı").ToList(); var den = Acts("Denetim");
                    return new[] { ("Açık bildirim", N(open.Count), $"{sr.Count} bildirim içinde"), ("Bu ay yeni", N(sr.Count(s => s.Date.Year == clock.Year && s.Date.Month == clock.Month)), clock.ToString("MMMM yyyy", Tr)), ("Kabul edilemez risk", N(open.Count(s => s.Risk == "Kabul edilemez")), "acil faaliyet gerekli"),
                        ("Kapanan bildirim", N(sr.Count - open.Count), Pct(sr.Count - open.Count, sr.Count, "0") + " tamamlandı"), ("Açık denetim", N(den.Count(i => !Done(i))), $"{Acts("Düzeltici faaliyet").Count(i => !Done(i))} açık düzeltici faaliyet") };
                case "Ticari":
                    var bk = D.Bookings; var tl = bk.Where(b => b.Currency == "TRY").ToList();
                    return new[] { ("Toplam satış", "₺" + N((double)tl.Sum(b => b.Amount)), $"{tl.Count} TRY rezervasyon"), ("Biletli rezervasyon", N(bk.Count(b => b.Status.Contains("Biletli"))), $"{bk.Sum(b => b.Pax)} yolcu"), ("Doluluk · bugün", load, "yolcu / kapasite"), ("Açık opsiyon", N(bk.Count(b => b.Status == "Opsiyonlu")), "biletlenmeyi bekliyor") };
                case "IK":
                    var em = D.Employees; int ok = em.Count(e => e.Training == "Tamam");
                    return new[] { ("Toplam personel", N(em.Count), $"{em.Count(e => e.Status == "Aktif")} aktif"), ("İzinli / raporlu", N(em.Count(e => e.Status != "Aktif")), "bugün görevde değil"), ("Bekleyen izin", N(D.LeaveRequests.Count), $"{D.LeaveRequests.Count(l => !string.IsNullOrEmpty(l.RosterWarning))} roster uyarısı"),
                        ("Zorunlu eğitim uyumu", Pct(ok, em.Count), $"{em.Count - ok} kişinin eğitimi yaklaşıyor"), ("Birim", N(em.Select(e => e.Department).Distinct().Count()), $"{em.Select(e => e.Base).Distinct().Count()} üs") };
                case "Ekip":
                    var od = D.CrewDuties.Where(d => d.Kind == "Open").OrderBy(d => d.Start).ToList(); var ftl = D.Crew.Where(Ftl.NearLimit).ToList();
                    return new[] { ("Kapsanmayan görev", N(od.Count), od.Count == 0 ? "tüm görevler atandı" : $"en yakını {od[0].Start.ToString("dd MMM", Tr)}"), ("FTL uyarısı", N(ftl.Count), Fit(string.Join(", ", ftl.Select(c => c.Name)), 34)), ("Yenilenecek eğitim", N(D.Employees.Count(e => e.Training != "Tamam")), "personel kaydı"), ("Bekleyen değişim talebi", N(D.LeaveRequests.Count), "onay bekliyor") };
                case "Finans":
                    if (fin == null) return Array.Empty<(string, string, string)>();
                    var fuel = D.CostCenters.FirstOrDefault(c => c.Name == "Yakıt"); var comp = D.CostCenters.FirstOrDefault(c => c.Name.StartsWith("Rötar"));
                    string Ch(decimal a, decimal? b) => b is null or 0 ? "" : "önceki aya göre " + ((a - b.Value) / b.Value * 100).ToString("+0.0;−0.0;0", Tr) + "%"; decimal mar = fin.RevenueM == 0 ? 0 : (fin.RevenueM - fin.ExpenseM) / fin.RevenueM * 100, pm = prev == null || prev.RevenueM == 0 ? 0 : (prev.RevenueM - prev.ExpenseM) / prev.RevenueM * 100;
                    return new[] { ("Gelir · " + fin.Month, $"₺{fin.RevenueM:0} M", Ch(fin.RevenueM, prev?.RevenueM)), ("Gider · " + fin.Month, $"₺{fin.ExpenseM:0} M", Ch(fin.ExpenseM, prev?.ExpenseM)), ("Faaliyet marjı", "%" + mar.ToString("0.0", Tr), "önceki ay %" + pm.ToString("0.0", Tr)),
                        ("Yakıtın gider payı", Pct((double)(fuel?.ActualM ?? 0), (double)cost, "0"), "maliyet merkezleri içinde"), ("Rötar ve tazminat", $"₺{(comp?.ActualM ?? 0).ToString("0.0", Tr)} M", "bütçeye göre " + (comp?.VariancePercent ?? 0).ToString("+0.0;−0.0;0", Tr) + "%") };
                case "Yer":
                    var tr = D.ActiveTurnarounds; int bad = tr.Count(t => t.Status.Contains("Risk") || t.Status.Contains("Rötar")), faults = D.GroundEquipment.Sum(e => e.Faults);
                    return new[] { ("Aktif turnaround", N(tr.Count), $"{tr.Count(t => t.ProgressPercent > 0)} başladı"), ("Planında giden", Pct(tr.Count - bad, tr.Count, "0"), $"{bad} uçak riskli"), ("Ortalama ilerleme", tr.Count == 0 ? "—" : "%" + N(tr.Average(t => t.ProgressPercent)), "tüm uçaklar"),
                        ("Geciken görev", N(D.TurnaroundTasks.Count(t => t.State == "late")), $"{D.TurnaroundTasks.Count} görev içinde"), ("Ekipman arızası", N(faults), Fit(string.Join(", ", D.GroundEquipment.Where(e => e.Faults > 0).Select(e => e.Name.Split('(')[0].Trim())), 30)) };
                case "Yetki":
                    var us = D.Users; var staff = us.Where(u => u.IsStaff).ToList(); var day = D.AuditLog.Where(a => a.Time > DateTime.Now.AddDays(-1)).ToList();
                    return new[] { ("Kullanıcı", N(us.Count), $"{staff.Count} personel · {us.Count - staff.Count} yolcu"), ("İki adımlı doğrulama", Pct(staff.Count(u => u.RequiresTwoFactor), staff.Count, "0"), $"{staff.Count(u => !u.RequiresTwoFactor)} personelde kapalı"), ("Reddedilen erişim (24 sa)", N(day.Count(a => a.Result == "Reddedildi")), $"{day.Count} kayıt içinde"),
                        ("Şifre talebi", N(Acts("Şifre sıfırlama").Count(i => !Done(i))), "yöneticiyi bekliyor") };
                case "Raporlar":
                    var rp = D.Reports;
                    return new[] { ("Hazır rapor", N(rp.Count), $"{rp.Select(r => r.Category).Distinct().Count()} kategori"), ("Zamanlanmış", N(rp.Count(r => r.Schedule is not ("Elle" or "—" or ""))), "programlı rapor"), ("Favori", N(rp.Count(r => r.Favorite)), "yıldızlı rapor"), ("Veri saati", DateTime.Now.ToString("HH:mm"), _db != null ? "SQL Server'dan canlı" : "örnek veri") };
                case "Notam":
                    var nt = D.Notams; var utc = clock.AddHours(-3);
                    return new[] { ("NOTAM", N(nt.Count), $"{nt.Select(n => n.AirportIcao).Distinct().Count()} meydanda"), ("Kritik", N(nt.Count(n => n.Critical)), "öncelikli kayıt"), ("Seferleri etkileyen", N(nt.Count(n => n.AffectedFlights is not ("" or "Etki yok"))), "etkilenen sefer kaydı var"), ("Son 24 saatte başlayan", N(nt.Count(n => n.ValidFromUtc > utc.AddDays(-1) && n.ValidFromUtc <= utc.AddHours(12))), clock.ToString("dd.MM.yyyy", Tr)) };
                case "Kis":
                    var ws = D.WinterStatus; var rk = ws.Where(w => w.Status != "Açık").ToList(); var dq = D.DeicingQueue; var low = ws.OrderBy(w => w.FluidStockPercent).FirstOrDefault();
                    return new[] { ("Riskli meydan", N(rk.Count), string.Join(", ", rk.Select(r => r.Iata))), ("Buzlanma bekleyen uçak", N(dq.Count(d => d.Status != "Tamamlandı")), $"{dq.Count} iş içinde"), ("Sıvı stoku (ortalama)", ws.Count == 0 ? "—" : "%" + N(ws.Average(w => w.FluidStockPercent)), low == null ? "" : $"en düşük {low.Iata} %{low.FluidStockPercent}"),
                        ("Süresi azalan (HOT)", N(dq.Count(d => d.HoldoverRemainingMin is > 0 and < 15)), "15 dk'dan az koruma"), ("Riskli meydana sefer", N(fl.Count(f => rk.Any(r => r.Iata == f.From || r.Iata == f.To))), "günlük planda") };
                case "Kriz":
                    var im = RunCrisis(); var best = im.Plans.First(p => p.Recommended); var worst = im.Plans.Max(p => p.CostTry);
                    return new[] { ("Etkilenen sefer", N(im.AffectedFlights.Count), $"{CrisisAirport()} · {_crisisHours} saat"), ("Uçak rotasyonu", N(im.AffectedAircraft.Count), "etkilenen uçak"), ("Ekip etkisi", im.CrewAffected + " kişi", $"{im.CrewFtlBreaches} ekip süre limitini aşar"), ("Etkilenen yolcu", N(im.PassengersAffected), $"{im.MissedConnections} kaçan aktarma"),
                        ("En iyi plan maliyeti", $"₺{(best.CostTry / 1_000_000m).ToString("0.00", Tr)} M", $"plan {best.Code} · ₺{((worst - best.CostTry) / 1_000_000m).ToString("0.00", Tr)} M avantaj") };
            }
            return Array.Empty<(string, string, string)>();
        }

        private string? HeadText(string s)
        {
            string db = _db != null ? "veriler SQL Server'dan" : "örnek veri"; var date = D.OperationClock.ToString("dddd, d MMMM yyyy", Tr);
            return s switch
            {
                "Main" => $"{date} · {D.DailyFlights.Count} sefer · {db}", "Panel" => $"{date} · {db}", "Canli" => $"{D.LiveFlights.Count} uçak havada · konum, hız ve irtifa tarifeden simüle edilir",
                "Filo" => $"{D.Fleet.Count} uçak · {D.Fleet.Select(a => a.Type).Distinct().Count()} tip · {db}", "Ticari" => $"{D.Bookings.Count} rezervasyon · {D.Bookings.Select(b => b.Channel).Distinct().Count()} kanal · {db}",
                "IK" => $"{D.Employees.Count} personel · {D.Employees.Select(e => e.Base).Distinct().Count()} üs · {db}", "Ekip" => $"{D.Crew.Count} ekip üyesi · {RosterStart:dd MMMM} haftası · {db}", "Finans" => $"{D.MonthlyFinance.LastOrDefault()?.Month} · TRY · {db}",
                "Yer" => $"{D.ActiveTurnarounds.Count} uçak · {D.TurnaroundTasks.Count} görev · {db}", "Yetki" => $"{D.Users.Count} kullanıcı · {D.Roles.Count} rol · şifreler özetlenerek saklanır", "Raporlar" => $"{D.Reports.Count} hazır rapor · {db}",
                "Vardiya" => $"OCC · {D.ShiftItems.Count(i => !i.Acknowledged)} açık madde · {db}", "Notam" => $"{D.Notams.Count} NOTAM kaydı · canlı NOTAM servisi bağlı değil", "Kis" => $"{D.WinterStatus.Count} meydan · {db}",
                "Kriz" => $"{CrisisAirport()} {_crisisHours} saat kapanıyor · gerçek operasyona etki etmez", _ => null,
            };
        }

        // ================================================================== kartlar
        private Action<Painter>[] Builders(string s) => s switch
        {
            "Main" => new Action<Painter>[] { FlightCard },
            "Canli" => new Action<Painter>[] { LiveFlightCard, AlertsCard },
            "Filo" => new Action<Painter>[] { AircraftCard, HealthCard, ChecksCard },
            "Emniyet" => new Action<Painter>[] { MatrixCard, SafetyCard },
            "Ticari" => new Action<Painter>[] { BookingCard },
            "IK" => new Action<Painter>[] { LeaveCard, StaffCard, TrainingCard },
            "Ekip" => new Action<Painter>[] { RosterCard, CrewCard },
            "Finans" => new Action<Painter>[] { p => { p.Title("Gelir ve gider", $"Son {D.MonthlyFinance.Count} ay · milyon ₺ · yeşil gelir, gri gider"); p.TopLink("Aylar", () => OpenSub("Gelir Yönetimi")); p.Columns(D.MonthlyFinance.Select(m => (m.Month, (double)m.RevenueM, (double)m.ExpenseM)).ToList(), 215); }, ApprovalCard, CurrencyCard },
            "Yer" => new Action<Painter>[] { GanttCard, EquipmentCard, GroundTaskCard },
            "Yetki" => new Action<Painter>[] { RolesCard, PermissionCard, UsersCard, DeniedCard, ResetCard },
            "Raporlar" => new Action<Painter>[] { ReportCatCard, ReportListCard, DelayReasonCard, ScheduleCard, p => { p.Title("Kendi raporunuzu tasarlayın"); p.Sub("Tabloyu seçin, sütunları sürükleyip gruplayın, süzün; yazdırın veya Excel'e aktarın."); p.Buttons(("Tasarımcıyı aç", Designer, false)); } },
            "Vardiya" => new Action<Painter>[] { ShiftCard, HandoverNoteCard, ShiftSummaryCard },
            "Notam" => new Action<Painter>[] { NotamAirportCard, NotamListCard, NotamImpactCard, BriefingCard },
            "Kis" => new Action<Painter>[] { WinterCard, FluidCard, AlternateCard },
            "Kriz" => new Action<Painter>[] { ChainCard, PlansCard },
            "Panel" => new Action<Painter>[] { OtpCard, RevenueCard, StationCard, ApprovalCard, EventCard, FleetCard, LoadCard, CostCard, NextCard },
            "Tanimlar" => new Action<Painter>[] { GroupsCard, AirportCard },
            "Asistan" => new Action<Painter>[] { _ => { }, DataCard, p => p.Sub("Asistan yalnızca sistemdeki verilerden cevap verir. Önerdiği adımlar taslak olarak oluşturulur; uygulanması için yetkili onayı gerekir."), FaqCard },
            _ => Array.Empty<Action<Painter>>(),
        };

        private void Empty(Painter p, string s) => p.Sub(s);

        private void FlightCard(Painter p)
        {
            var f = Cur(D.DailyFlights); p.Caption("Sefer detayı"); if (f == null) { Empty(p, "Günlük planda sefer yok."); return; }
            p.TopBadge(f.Status); p.Big(f.FlightNo); p.Sub($"{BookingService.CityOf(f.From)} → {BookingService.CityOf(f.To)} · {f.Route}");
            p.Tabs(new[] { "Genel", "Ekip", "Yük", "Kayıt" }, _tab, i => { _tab = i; Repaint(); });
            if (_tab == 0)
            {
                if (f.DelayMinutes > 0) p.Note($"Gecikme kodu {f.DelayCode ?? "girilmedi"} · {f.DelayMinutes} dk\n{f.DelayReason}");
                p.Field("Uçak", $"{f.Aircraft} · {f.Capacity} koltuk"); p.Field("Kalkış (STD)", f.Std.ToString("dd.MM.yyyy HH:mm")); p.Field("Tahmini (ETD)", f.Etd?.ToString("HH:mm") ?? "—", f.DelayMinutes > 0 ? Orange : null); p.Field("Kapı", f.Gate); p.Field("Kaptan", f.Captain); p.Field("Yolcu", $"{f.PaxText} · {Pct(f.Pax, f.Capacity, "0")}"); p.Field("Kaçan aktarma", f.MissedConnections + " yolcu", f.MissedConnections > 0 ? Red : null);
                var c = DelayCost.Calculate(f); p.Rule(); p.Money("Rötar maliyeti · canlı", "₺" + N((double)c.Total), c.Total > 0 ? Orange : null);
                p.Money("Kaçan aktarmalar", "₺" + N((double)c.MissedConnections)); p.Money("Ekip ek görev", "₺" + N((double)c.CrewOvertime)); p.Money("Yer hizmeti", "₺" + N((double)c.GroundHandling)); p.Money("Ek yakıt", "₺" + N((double)c.ExtraFuel)); p.Money("Yolcu hakları", "₺" + N((double)c.PassengerRights));
                if (f.DelayMinutes is > 0 and < 120) p.Note($"Rötar 2 saati aşarsa ikram yükümlülüğü başlar: tahmini +₺{N((double)DelayCost.IfExceedsTwoHours(f))}");
            }
            else if (_tab == 1)
            {
                p.Field("Kaptan", f.Captain); var last = f.Captain.Split(' ').LastOrDefault() ?? "—"; var m = D.Crew.FirstOrDefault(c => c.Name.EndsWith(last));
                if (m != null) { p.Field("Son 7 gün", $"{m.Duty7Days} / {Ftl.Duty7DaysLimit} sa"); p.Field("Son 28 gün", $"{m.Flight28Days} / {Ftl.Flight28DaysLimit} sa", Ftl.NearLimit(m) ? Red : null); p.Field("Takvim yılı", $"{m.FlightYear} / {Ftl.FlightYearLimit} sa"); } else p.Sub("Bu kaptan için ekip kaydı bulunamadı.");
                p.Section("Uygun ekip"); foreach (var c in D.Crew.Where(c => !Ftl.NearLimit(c)).Take(6)) p.Row(c.Name, $"{c.Role} · {c.Fleet}", $"{c.Flight28Days} sa");
            }
            else if (_tab == 2) { p.Field("Yolcu", f.PaxText); p.Field("Boş koltuk", (f.Capacity - f.Pax).ToString()); p.Field("Tahmini yolcu yükü", N(f.Pax * 84) + " kg"); p.Sub("Yolcu yükü 84 kg/yolcu varsayımıyla hesaplanır. Yakıt ve kargo kaydı tutulmuyor."); p.Bar("Doluluk", f.LoadFactor, Pct(f.Pax, f.Capacity, "0")); }
            else AuditRows(p, f.FlightNo);
            p.Buttons(("Gecikme kodu", () => EditFields<Flight>("Gecikme kodu", ("DelayMinutes", "Rötar (dk)"), ("DelayCode", "Gecikme kodu"), ("DelayReason", "Gecikme nedeni"), ("Etd", "Tahmini kalkış"), ("Status", "Durum")), true), ("Bağlantılar", Connections, false), ("Düzenle", EditSelected, false));
        }

        private void AuditRows(Painter p, string key)
        {
            var l = D.AuditLog.Where(a => a.Record.Contains(key, StringComparison.CurrentCultureIgnoreCase)).Take(10).ToList();
            if (l.Count == 0) p.Sub("Bu kayıt için işlem geçmişi yok."); foreach (var a in l) p.Row(a.Action, $"{a.User} · {a.Record}", a.Time.ToString("dd.MM HH:mm"));
        }

        private void LiveFlightCard(Painter p)
        {
            var f = Cur(D.LiveFlights); p.Caption("Seçili uçuş"); if (f == null) { Empty(p, "Havada uçuş yok."); return; }
            string V(double v) => v.ToString("+#,0;−#,0;0", Tr); p.TopBadge(f.Phase); p.Big($"{f.FlightNo} · {f.From} → {f.To}"); p.Sub($"{f.Aircraft} · {f.Pax} yolcu"); if (D.Traffic.ProfileOf(f.FlightNo) is { } pr) p.Profile(pr, f.AirMin, 74);
            p.Pair(("İrtifa", $"{f.AltitudeFt.ToString("N0", Tr)} ft"), ("Dikey hız", V(f.VerticalFpm) + " ft/dk")); p.Pair(("Yer hızı", $"{f.GroundSpeedKt} kt · {N(f.GroundSpeedKt * 1.852)} km/sa"), ("Gösterge / Mach", $"{f.IasKt} kt · M{f.Mach.ToString("0.00", Tr)}")); p.Pair(("Yön", $"{N(f.Heading)}°"), ("Seyir irtifası", $"FL{f.CruiseFt / 100}")); p.Pair(("Rüzgâr", $"batıdan {f.WindKt} kt"), ("Dış sıcaklık", f.OatC + " °C")); p.Pair(("Kalan yol", $"{N(f.RemainingKm)} / {N(f.DistanceKm)} km"), ("Kalan süre", $"{(int)f.RemainingMin / 60} sa {(int)f.RemainingMin % 60:00} dk")); p.Pair(("Kalan yakıt", $"{f.FuelKg.ToString("N0", Tr)} kg"), ("Transponder", f.Squawk)); p.Pair(("Kalkış", f.Atd.ToString("HH:mm")), ("Tahmini iniş", f.Eta.ToString("HH:mm"))); p.Note("Sıradaki aşama: " + f.NextPhase, false);
            var w = D.WinterStatus.FirstOrDefault(x => x.Iata == f.To); if (w != null) p.Note($"{w.Iata}: {w.Status} · {w.TemperatureC}°C · görüş {w.Visibility}\n{w.Note}", w.Status != "Açık");
            p.Buttons(("ACARS mesajı", () => AddItem("ACARS", "ACARS mesajı", f.FlightNo + " · ", "Mesaj metni", "Kuyrukta"), true), ("Haritada göster", CenterMap, false));
        }
        private void AlertsCard(Painter p) { p.Title("Canlı uyarılar", $"{D.Alerts.Count} kayıt"); p.TopLink("Tümü", Events); foreach (var a in D.Alerts.OrderByDescending(a => a.Time)) p.Row(a.Title, a.Detail, a.Time.ToString("HH:mm")); }
        private void EventCard(Painter p) { p.Title("Son olaylar", "Tüm modüller"); p.TopLink("Tümü", Events); foreach (var a in D.Alerts.OrderByDescending(a => a.Time)) p.Row(a.Title, $"{a.Module} · {a.Detail}", a.Time.ToString("HH:mm")); }

        private void AircraftCard(Painter p)
        {
            var a = Cur(D.Fleet); p.Caption("Uçak detayı"); if (a == null) { Empty(p, "Filo kaydı yok."); return; }
            p.TopBadge(a.Status); p.Big(a.Registration); p.Sub($"{a.Type} · MSN {a.Msn}"); p.Rule();
            p.Field("Konum", a.Location); p.Field("Uçuş saati", N(a.FlightHours) + " FH"); p.Field("Döngü", N(a.FlightCycles) + " FC"); p.Field("Sonraki kontrol", $"{a.NextCheck} · {a.Remaining}"); p.Field("Ertelenen arıza", a.DeferredItems + " kalem", a.DeferredItems > 0 ? Orange : null);
            var nx = D.DailyFlights.Where(f => f.Registration == a.Registration).OrderBy(f => f.Std).ToList(); p.Field("Bugünkü seferler", nx.Count == 0 ? "—" : string.Join(", ", nx.Select(f => f.FlightNo)));
            if (a.Status == "AOG")
            {
                p.Section("Tedarik ve onarım");
                foreach (var s in D.AogSteps) { var st = s; p.Row(st.Title, st.Detail, null, st.Current && !st.Done ? "İşlemde" : null, () => { if (NoDb()) return; st.Done = !st.Done; _db!.Update(st, $"{a.Registration} · {st.Title} {(st.Done ? "tamamlandı" : "yeniden açıldı")}"); }, false, st.Done); }
            }
            p.Buttons(("İş emirleri", () => OpenSub("İş Emirleri"), true), ("Düzenle", EditSelected, false));
        }
        private void HealthCard(Painter p)
        {
            var a = Cur(D.Fleet); if (a == null) return; p.Caption("Uçak sağlık skoru · " + a.Registration); var fs = AircraftHealth.Factors(a).ToList(); int sc = AircraftHealth.Score(a);
            p.Bar(AircraftHealth.Band(sc), sc / 100.0, sc + " / 100", sc >= 85 ? Green : sc >= 70 ? Orange : Red); p.Sub($"Filo ortalaması {N(D.Fleet.Average(AircraftHealth.Score))}");
            if (fs.Count == 0) p.Sub("Skoru düşüren etken yok."); foreach (var (t, n) in fs) p.Money(t, n.ToString("+0;−0;0"), Red);
            if (sc < 70) p.Note($"Öneri: {a.NextCheck} ile birlikte tekrarlayan ve ertelenen arızalar için detaylı kontrol planlayın.", false);
        }
        private void ChecksCard(Painter p) { p.Caption("Kontrolü en yakın uçaklar"); p.TopLink("Tümü", () => OpenSub("Bakım Programı")); foreach (var a in D.Fleet.OrderByDescending(a => a.RemainingPercent).Take(3)) p.Money($"{a.Registration} · {a.NextCheck}", a.Remaining, a.RemainingPercent >= 85 ? Red : null); }

        private void MatrixCard(Painter p)
        {
            var open = D.SafetyReports.Where(s => s.Status != "Kapandı").ToList(); p.Title("Risk matrisi", "Açık bildirimler · olasılık × şiddet · hücreye tıklayınca tablo süzülür"); p.TopLink("Süzmeyi kaldır", () => Filter(null, ""));
            string[] sev = { "İhmal edilebilir", "Küçük", "Ciddi", "Tehlikeli", "Felaket" }, lik = { "Çok düşük", "Olası değil", "Az", "Muhtemel", "Sık" }; float x0 = 105, y0 = p.Y + 22, cw = (p.Inner - 92) / 5, ch = 44;
            for (int i = 0; i < 5; i++) p.Text(sev[i], x0 + i * cw + 8, y0 - 21, cw, 11.5f, Painter.Mute);
            for (int r = 0; r < 5; r++)
            {
                int l = 5 - r; p.Text(lik[l - 1], 17, y0 + r * ch + 11, 84, 12, Painter.Mute);
                for (int c = 1; c <= 5; c++)
                {
                    int sv = c, n = open.Count(s => s.Likelihood == l && s.Severity == sv), v = l * sv; var k = SafetyRisk.Classify(l, sv); var (bg, fg) = k == "Kabul edilemez" ? (Color.FromArgb(253, 236, 238), Red) : k.StartsWith("Tolere") ? (Color.FromArgb(255, 244, 229), Orange) : (Color.FromArgb(230, 244, 234), Green);
                    p.Cell(x0 + (c - 1) * cw + 2, y0 + r * ch + 2, cw - 4, ch - 4, bg, n == 0 ? "" : n.ToString(), fg, $"Olasılık {l} · şiddet {sv}", n == 0 ? null : () => Filter(null, $"[Likelihood] = {l} And [Severity] = {sv}"), n > 0 && k == "Kabul edilemez" ? Red : null, 14);
                }
            }
            p.Y = y0 + 5 * ch + 8;
        }
        private void SafetyCard(Painter p)
        {
            var s = Cur(D.SafetyReports); p.Caption("Bildirim"); if (s == null) { Empty(p, "Emniyet bildirimi yok."); return; }
            p.TopBadge(s.Risk); p.Big(s.No); p.Sub($"{s.Type} · {s.AircraftOrFlight}"); p.Rule(); p.Field("Tarih", s.Date.ToString("dd.MM.yyyy")); p.Field("Durum", s.Status); p.Field("Sorumlu", s.Owner); p.Field("Olasılık", s.Likelihood + " / 5"); p.Field("Şiddet", s.Severity + " / 5");
            p.Section("Düzeltici faaliyetler"); var l = Acts("Düzeltici faaliyet").Where(i => i.Detail.Contains(s.No) || i.Title.Contains(s.No)).ToList(); if (l.Count == 0) p.Sub("Bu bildirime bağlı faaliyet yok.");
            foreach (var i in l) p.Row(i.Title, $"{i.Assignee} · {i.Due:dd.MM.yyyy}", null, null, () => Toggle(i), false, Done(i));
            p.Note("Adil kültür ilkesi: bildirimler ceza vermek için kullanılmaz. Gizli bildirimlerde kimlik kaydedilmez.", false);
            p.Buttons(("Faaliyet ekle", () => AddItem("Düzeltici faaliyet", "Düzeltici faaliyet", "", s.No), true), ("Risk değerlendir", () => ScreenCommand("Emniyet", "", "risk değerlendir", new ClickMeta())!(), false), ("SHGM raporu", () => RunReport("Emniyet raporu (SHGM)"), false));
        }
        private void Toggle(ActionItem i) { if (NoDb()) return; i.Status = Done(i) ? "Açık" : "Tamamlandı"; _db!.Update(i, $"{i.Kind} · {i.Title} · {i.Status}"); }

        private void BookingCard(Painter p)
        {
            var b = Cur(D.Bookings); p.Caption("Rezervasyon"); if (b == null) { Empty(p, "Rezervasyon yok."); return; }
            p.TopBadge(b.Status); p.Big(b.Pnr); p.Sub($"{b.LeadPassenger} · {b.Pax} yolcu"); p.Tabs(new[] { "Özet", "Yolcular", "Ödeme", "Geçmiş" }, _tab, i => { _tab = i; Repaint(); });
            var trip = _db?.Set<PassengerTrip>().FirstOrDefault(t => t.Pnr == b.Pnr);
            if (_tab == 0) { p.Field("Güzergâh", b.Itinerary); p.Field("İlk uçuş", b.FirstFlight); p.Field("Sınıf", b.Cabin == "C" ? "Business (C)" : "Ekonomi (" + b.Cabin + ")"); p.Field("Kanal", b.Channel); if (trip != null) { p.Field("Kalkış", trip.Departure.ToString("dd.MM.yyyy HH:mm")); p.Field("Koltuk", trip.Seats); p.Field("Seyahat", trip.Status); } p.Rule(); p.Money("Toplam", b.AmountText); }
            else if (_tab == 1) { p.Row(b.LeadPassenger, "Ana yolcu"); if (b.Pax > 1) p.Sub($"{b.Pax - 1} yolcu daha var; adları ayrı kayıtta tutulmuyor."); }
            else if (_tab == 2) { p.Money("Tutar", b.AmountText); p.Money("Yolcu başı", (b.Currency == "TRY" ? "₺" : "€") + N((double)b.Amount / Math.Max(1, b.Pax))); p.Field("Para birimi", b.Currency); p.Field("Durum", b.Status); foreach (var e in Acts("EMD").Where(i => i.Title.StartsWith(b.Pnr))) p.Row(e.Title, "Ek hizmet", null, e.Status); }
            else AuditRows(p, b.Pnr);
            var bt = new List<(string, Action, bool)>(); if (b.Status == "Opsiyonlu") bt.Add(("Tahsil et ve bilet kes", () => SetBooking("Biletli", "Tahsilat ve biletleme", "tahsil edilip bilet kesilsin mi?"), true));
            bt.Add(("Koltuk seç", () => AddItem("Koltuk", "Koltuk seçimi", b.Pnr, "Koltuk: ", "Atandı"), false)); bt.Add(("İade", () => SetBooking("İade edildi", "İade", "iade edilsin mi?"), false)); p.Buttons(bt.ToArray());
        }

        private void LeaveCard(Painter p)
        {
            p.Title("Onay bekleyen izinler", $"{D.LeaveRequests.Count} talep"); p.TopLink("Tümü", Leaves); if (D.LeaveRequests.Count == 0) p.Sub("Bekleyen izin talebi yok.");
            foreach (var l in D.LeaveRequests.ToList()) { var x = l; p.Row(l.Name, $"{l.Type}\n{l.Period}", null, null, null, false, null, ("Reddet", () => Leave(x, false), false), ("Onayla", () => Leave(x, true), true)); if (!string.IsNullOrEmpty(l.RosterWarning)) p.Note(l.RosterWarning!); }
        }
        private void StaffCard(Painter p) { var g = D.Employees.GroupBy(e => e.Department).OrderByDescending(x => x.Count()).ToList(); p.Title("Birim dağılımı", $"{D.Employees.Count} personel"); foreach (var x in g) p.Bar(x.Key, (double)x.Count() / D.Employees.Count, $"{x.Count()} · {Pct(x.Count(), D.Employees.Count, "0")}", null, null, () => Filter(null, $"[Department] = '{x.Key.Replace("'", "''")}'")); }
        private void TrainingCard(Painter p) { var l = D.Employees.Where(e => e.Training != "Tamam").ToList(); p.Title("Zorunlu eğitim takvimi", "Yenilenmesi gereken eğitim ve lisanslar"); p.TopLink("Tüm eğitimler", () => OpenSub("Eğitim & Lisanslar")); if (l.Count == 0) p.Sub("Tüm eğitimler güncel."); foreach (var e in l) p.Row(e.Name, $"{e.Title} · {e.Department}", null, e.Training.Contains("doldu") ? "Kritik · süresi doldu" : "Bekliyor · " + e.Training); }

        private void RosterCard(Painter p)
        {
            var a = RosterStart; p.Title($"{D.Crew.Count} ekip üyesi · {a:dd.MM} – {a.AddDays(6):dd.MM.yyyy}", "Göreve tıklayınca düzenlenir, isme tıklayınca profili açılır"); p.TopLink("Ekip ara", () => OpenSub("Ekip Listesi"));
            float x0 = 150, cw = (p.Inner - 133) / 7, y = p.Y + 22; for (int d = 0; d < 7; d++) p.Text(a.AddDays(d).ToString("ddd dd", Tr), x0 + d * cw + 6, y - 20, cw, 12, Painter.Mute, a.AddDays(d).DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday));
            void Row(string name, string sub, int id, Func<CrewDuty, bool> pick, bool warn)
            {
                if (id == _crewId) p.Cell(10, y - 1, p.Inner + 14, 58, Color.FromArgb(238, 247, 247), "", Ink); var cid = id;
                p.Cell(12, y, 134, 54, id == _crewId ? Color.FromArgb(238, 247, 247) : Color.White, $"{name}\n{sub}", warn ? Red : Ink, name, id > 0 ? () => { _crewId = cid; Repaint(); } : null, null, 12, true);
                for (int d = 0; d < 7; d++)
                {
                    var day = a.AddDays(d); var du = D.CrewDuties.FirstOrDefault(q => pick(q) && q.Start.Date <= day && q.End.Date >= day);
                    var (bg, fg) = du?.Kind switch { "Flight" or "Layover" => (Color.FromArgb(224, 241, 241), Color.FromArgb(14, 86, 92)), "Standby" => (Color.FromArgb(255, 246, 208), Color.FromArgb(107, 83, 0)), "Training" => (Color.FromArgb(241, 234, 250), Color.FromArgb(106, 47, 160)), "Leave" => (Color.FromArgb(230, 244, 234), Green), "Risk" or "Open" => (Color.FromArgb(253, 236, 238), Red), _ => (Color.FromArgb(246, 247, 249), Painter.Mute) };
                    var t = du == null || du.Kind == "Off" ? "Boş" : du.Subject.Split('·')[0].Trim() + (du.Kind is "Leave" ? "" : $"\n{du.Start:HH:mm}–{du.End:HH:mm}"); var dd = du;
                    p.Cell(x0 + d * cw + 2, y + 1, cw - 4, 52, bg, t, fg, $"{name} · {day:dd.MM}", () => EditDuty(dd, cid, day), du?.Kind is "Risk" or "Open" ? Red : null, 11);
                }
                y += 58;
            }
            foreach (var c in D.Crew) Row(c.Name, Ftl.NearLimit(c) ? "FTL sınırında · " + c.Duty7Days + " sa" : $"{c.Role} · {c.Duty7Days} sa", c.Id, q => q.CrewId == c.Id && q.Kind != "Open", Ftl.NearLimit(c));
            if (D.CrewDuties.Any(q => q.Kind == "Open" && q.Start >= a && q.Start < a.AddDays(7))) Row("Atanmamış", "ekip bekliyor", 0, q => q.Kind == "Open", true);
            p.Y = y + 4; p.Sub("Yeşil: uçuş · Sarı: yedek · Mor: eğitim · Açık yeşil: izin · Kırmızı: risk veya atanmamış");
        }
        private void EditDuty(CrewDuty? d, int crew, DateTime day)
        {
            if (NoDb()) return; var spec = ScreenData.For("Ekip").First(); bool isNew = d == null;
            d ??= new CrewDuty { CrewId = crew, Kind = "Flight", Start = day.AddHours(8), End = day.AddHours(14) };
            using var f = new EditForm(spec, d, isNew); if (f.ShowDialog(this) != DialogResult.OK) return; if (isNew) _db!.Insert(d); else _db!.Update(d);
        }
        private void CrewCard(Painter p)
        {
            var c = D.Crew.FirstOrDefault(x => x.Id == _crewId) ?? D.Crew.FirstOrDefault(); if (c == null) { p.Title("Ekip profili"); return; }
            p.Title(c.Name, $"{c.Role} · {c.Fleet} · kayıt no {c.Id}"); if (Ftl.NearLimit(c)) p.TopBadge("Kritik FTL"); p.Tabs(new[] { "Limitler", "Görevler", "Geçmiş" }, _tab, i => { _tab = i; Repaint(); });
            if (_tab == 0)
            {
                p.Section("Uçuş süre limitleri"); void L(string t, int v, int m) => p.Bar(t, (double)v / m, $"{v} / {m} sa", v >= .9 * m ? Red : v >= .8 * m ? Orange : Teal);
                L("7 gün görev", c.Duty7Days, Ftl.Duty7DaysLimit); L("28 gün uçuş", c.Flight28Days, Ftl.Flight28DaysLimit); L("Takvim yılı", c.FlightYear, Ftl.FlightYearLimit); if (Ftl.NearLimit(c)) p.Note("Bir limitin %90'ına ulaşıldı. Yeni görev atamadan önce yedek ekip planlayın.");
                var last = c.Name.Split(' ').Last(); var e = D.Employees.FirstOrDefault(x => x.Name.EndsWith(last) && x.Title.Contains(c.Role.Split(' ')[0], StringComparison.CurrentCultureIgnoreCase)); p.Section("Eğitim ve lisans"); if (e != null) { p.Field("Personel", e.Name); p.Field("Sicil", e.Sicil); p.Field("Zorunlu eğitim", e.Training, e.Training == "Tamam" ? Green : Orange); } else p.Sub("Bu ekip üyesiyle eşleşen personel kaydı yok.");
            }
            else if (_tab == 1) { var l = D.CrewDuties.Where(d => d.CrewId == c.Id && d.Kind != "Off").OrderBy(d => d.Start).ToList(); if (l.Count == 0) p.Sub("Planlı görev yok."); foreach (var d in l) p.Row(d.Subject, $"{d.Start:dd.MM HH:mm} – {d.End:dd.MM HH:mm}", null, KindName(d.Kind), () => EditDuty(d, c.Id, d.Start.Date)); }
            else AuditRows(p, c.Name);
            p.Buttons(("Görev ekle", () => EditDuty(null, c.Id, RosterStart), true), ("Eğitimler", () => OpenSub("Eğitim & Lisanslar"), false));
        }

        private void ApprovalCard(Painter p)
        {
            var l = D.Approvals.ToList(); p.Title("Onay bekleyenler", $"{l.Count} talep · {l.Count(a => a.Urgent)} acil"); p.TopLink("Tümü", () => Approvals(null)); if (l.Count == 0) p.Sub("Bekleyen onay yok.");
            foreach (var a in l) { var x = a; p.Row(a.Title, $"{a.Module} · {a.Meta}", a.Amount, a.Urgent ? "Kritik · acil" : null, () => Dlg.Menu(this, new (string, Action)[] { ("Onayla", () => Decide(x, true)), ("Reddet", () => Decide(x, false)) })); }
        }
        private void CurrencyCard(Painter p) { p.Title("Satışların para birimi", "Rezervasyon tutarları"); foreach (var g in D.Bookings.GroupBy(b => b.Currency)) p.Money($"{g.Key} · {g.Count()} rezervasyon", (g.Key == "TRY" ? "₺" : g.Key == "EUR" ? "€" : g.Key + " ") + N((double)g.Sum(b => b.Amount))); }

        private void GanttCard(Painter p)
        {
            var l = D.TurnaroundTasks.OrderBy(t => t.Start).ToList(); var tr = Cur(D.ActiveTurnarounds); p.Title("Turnaround görevleri", tr == null ? null : $"{D.ActiveTurnarounds.FirstOrDefault()?.FlightNo} · göreve tıklayınca ilerleme girilir"); if (l.Count == 0) { p.Sub("Görev kaydı yok."); return; }
            p.TopLink("Tam ekran", () => ShowHost("Turnaround Gantt", new FiratERP.Desktop.Admin.Modules.GroundModule(D))); var a = l.Min(t => t.Start); var b = l.Max(t => t.Finish); double tot = Math.Max(1, (b - a).TotalMinutes); float x0 = 190, w = p.Inner - 175, y = p.Y + 20;
            for (var t = a; t <= b; t = t.AddMinutes(10)) { float x = x0 + (float)((t - a).TotalMinutes / tot * w); p.Text(t.ToString("HH:mm"), x - 14, y - 20, 40, 11.5f, Painter.Mute); p.VLine(x, y, y + l.Count * 40, Painter.Line); }
            foreach (var t in l)
            {
                var k = t; float x = x0 + (float)((t.Start - a).TotalMinutes / tot * w), bw = (float)((t.Finish - t.Start).TotalMinutes / tot * w); var c = t.State == "late" ? Red : t.State == "done" ? Green : Teal;
                p.Text(t.Name, 17, y + 2, 165, 12.5f, t.State == "late" ? Red : Ink, true); p.Text(t.Owner, 17, y + 19, 165, 11.5f, Painter.Mute);
                p.Cell(x, y + 6, bw, 26, Color.FromArgb(28, c), "", c, null, null, c); if (t.Progress > 0) p.Cell(x, y + 6, Math.Max(6, bw * (float)Math.Min(1, t.Progress / 100)), 26, Color.FromArgb(70, c), "", c);
                p.Cell(x, y + 6, Math.Max(bw, 44), 26, Color.Transparent, $"%{t.Progress:0}", Ink, t.Name, () => TaskProgress(k), null, 11.5f); y += 40;
            }
            p.Y = y; foreach (var t in l.Where(t => t.State == "late")) p.Note($"{t.Name} gecikiyor · {t.Owner} · planlanan bitiş {t.Finish:HH:mm}");
        }
        private void TaskProgress(TurnaroundTask t)
        {
            if (NoDb()) return; var s = Dlg.Text(t.Name, "İlerleme yüzdesi (0–100):", t.Progress.ToString("0")); if (!int.TryParse(s, out var v) || v is < 0 or > 100) return;
            t.Progress = v; t.State = v == 100 ? "done" : v == 0 ? "todo" : t.State == "late" ? "late" : "now"; _db!.Update(t, $"{t.Name} %{v}");
        }
        private void EquipmentCard(Painter p) { p.Title("Ekipman durumu", "Hazır / toplam"); p.TopLink("Stok", () => OpenSub("Parça & Stok")); foreach (var e in D.GroundEquipment) p.Row(e.Name, null, $"{e.Ready} / {e.Total}   " + (e.Faults > 0 ? $"{e.Faults} arıza" : "tamam")); }
        private void GroundTaskCard(Painter p) { var l = Acts("Yer hizmeti görevi"); p.Title("Ekip görevleri", $"{l.Count(i => !Done(i))} açık görev"); p.TopLink("Görev ata", () => AddItem("Yer hizmeti görevi", "Görev ata", (Cur(D.ActiveTurnarounds)?.FlightNo ?? "") + " · ", "Görev açıklaması")); if (l.Count == 0) p.Sub("Henüz görev atanmadı. \"Görev ata\" ile ekleyebilirsiniz."); foreach (var i in l) p.Row(i.Title, $"{i.Assignee} · {i.Detail}", null, null, () => Toggle(i), false, Done(i)); }

        private void RolesCard(Painter p) { p.Title("Roller", $"{D.Roles.Count} rol"); foreach (var r in D.Roles) { var n = r.Name; p.Row(n, r.Description, r.UserCount > 0 ? r.UserCount.ToString() : null, null, () => { _role = n; Repaint(); }, n == _role); } }
        private void PermissionCard(Painter p)
        {
            var l = D.PermissionsFor(_role); p.Title("Yetki matrisi · " + _role, "Hücreye tıklayınca ✓ → Kısıtlı → — sırasıyla değişir ve hemen kaydedilir"); p.TopLink("Modül ekle", () => Permissions(_role)); if (l.Count == 0) p.Sub("Bu rol için yetki satırı yok.");
            string[] h = { "Görüntüle", "Oluştur", "Düzenle", "Onayla", "Dışa aktar" }, f = { "View", "Create", "Edit", "Approve", "Export" }; float x0 = 172, cw = (p.Inner - 155) / 5, y = p.Y; for (int i = 0; i < 5; i++) p.Text(h[i], x0 + i * cw + 6, y, cw, 11.5f, Painter.Mute); y += 22;
            foreach (var r in l)
            {
                p.Text(r.Module, 17, y + 5, 152, 12.5f, Ink, true);
                for (int i = 0; i < 5; i++)
                {
                    var pr = typeof(PermissionRow).GetProperty(f[i])!; var v = (string)pr.GetValue(r)!; var (bg, fg) = v == "✓" ? (Color.FromArgb(230, 244, 234), Green) : v == "Kısıtlı" ? (Color.FromArgb(255, 248, 219), Orange) : (Color.FromArgb(246, 247, 249), Painter.Mute); var n = v == "✓" ? "Kısıtlı" : v == "Kısıtlı" ? "—" : "✓";
                    p.Cell(x0 + i * cw + 2, y, cw - 5, 28, bg, v, fg, $"{r.Module} · {h[i]}", () => { if (NoDb()) return; pr.SetValue(r, n); _db!.Update(r, $"{r.Role} · {r.Module} · {pr.Name}: {n}"); }, null, 12);
                }
                y += 33;
            }
            p.Y = y;
        }
        private void UsersCard(Painter p) { p.Title("İki adımlı doğrulama", "Microsoft Authenticator · tıklayınca açılır/kapanır"); p.TopLink("Kullanıcılar", Users); foreach (var u in D.Users.Where(u => u.IsStaff)) p.Row(u.FullName, $"{u.Id} · {u.RoleTitle}" + (u.RequiresTwoFactor ? _db?.IsEnrolled(u.Id) == true ? " · eşleşti" : " · ilk girişte eşleşecek" : ""), null, null, () => { if (NoDb() || u.RequiresTwoFactor && !Dlg.Ask(this, "İki adımlı doğrulama", $"{u.FullName} için iki adımlı doğrulama kapatılsın mı?\nHesap yalnızca şifreyle korunur. Microsoft Authenticator eşleştirmesi de silinir; yeniden açıldığında kullanıcı ilk girişte yeni QR kod okutur.")) return; u.RequiresTwoFactor = !u.RequiresTwoFactor; if (!u.RequiresTwoFactor) _db!.Unlink(u.Id); _db!.Update(u, $"{u.Id} iki adımlı doğrulama {(u.RequiresTwoFactor ? "açıldı" : "kapatıldı")}"); }, false, u.RequiresTwoFactor); }
        private void DeniedCard(Painter p) { var l = D.AuditLog.Where(a => a.Result == "Reddedildi").Take(3).ToList(); p.Title("Reddedilen erişimler"); p.TopLink("Denetim kaydı", () => AuditWindow("")); if (l.Count == 0) p.Sub("Reddedilen erişim yok."); foreach (var a in l) p.Row($"{a.User} · {a.Action}", a.Record, a.Time.ToString("dd.MM HH:mm")); }
        private void ResetCard(Painter p) { var l = Acts("Şifre sıfırlama").Where(i => !Done(i)).ToList(); p.Title("Şifre talepleri"); if (l.Count == 0) p.Sub("Bekleyen talep yok."); foreach (var i in l) p.Row(i.Title, i.CreatedAt.ToString("dd.MM.yyyy HH:mm"), null, null, null, false, null, ("Şifre belirle", () => ResetPassword(i), true)); }
        private void ResetPassword(ActionItem i)
        {
            if (NoDb()) return; var u = D.Users.FirstOrDefault(x => x.Id.Equals(i.Title, StringComparison.OrdinalIgnoreCase)); if (u == null) { Dlg.Info(this, "Şifre", $"\"{i.Title}\" kimlikli kullanıcı yok. Talep kapatılacak."); Toggle(i); return; }
            using var f = new PasswordForm(false); if (f.ShowDialog(this) != DialogResult.OK) return; _db!.SetPassword(u.Id, f.New); Toggle(i); Dlg.Info(this, "Şifre", u.FullName + " için yeni şifre belirlendi.");
        }

        private string? _cat;
        private void ReportCatCard(Painter p)
        {
            p.Title("Kategoriler", $"{D.Reports.Count} rapor"); void C1(string t, string? k, int n) => p.Row(t, null, n.ToString(), null, () => { _cat = k; Repaint(); }, _cat == k);
            C1("Tümü", null, D.Reports.Count); C1("Favoriler", "★", D.Reports.Count(r => r.Favorite)); foreach (var g in D.Reports.GroupBy(r => r.Category)) C1(g.Key, g.Key, g.Count());
        }
        private void ReportListCard(Painter p)
        {
            var l = D.Reports.Where(r => _cat == null || (_cat == "★" ? r.Favorite : r.Category == _cat)).ToList(); p.Title("Hazır raporlar · " + (_cat == "★" ? "Favoriler" : _cat ?? "Tümü"), $"{l.Count} rapor · PDF olarak Belgeler\\Fırat ERP Raporları klasörüne yazılır"); p.TopLink("Yeni rapor", New);
            foreach (var r in l) { var x = r; p.Row((r.Favorite ? "★  " : "") + r.Title, $"{r.Description}\n{r.Category} · {r.Schedule} · son: {r.LastRun}", null, null, null, false, null, (r.Favorite ? "Favoriden çıkar" : "Favori", () => { if (NoDb()) return; x.Favorite = !x.Favorite; _db!.Update(x); }, false), ("Çalıştır", () => { RunReport(x.Title); if (_db != null) { x.LastRun = DateTime.Now.ToString("dd.MM.yyyy HH:mm"); _db.Update(x); } }, true)); p.Rule(); }
        }
        private void DelayReasonCard(Painter p) { var l = D.DailyFlights.Where(f => f.DelayMinutes > 0).ToList(); p.Title("Rötar nedenleri", "Günlük plandaki gecikme kodları"); p.TopLink("Rapor", () => RunReport("Rötar nedeni analizi")); if (l.Count == 0) p.Sub("Rötar kaydı yok."); foreach (var g in l.GroupBy(f => f.DelayCode ?? "—")) p.Bar("Kod " + g.Key, (double)g.Sum(f => f.DelayMinutes) / l.Sum(f => f.DelayMinutes), g.Sum(f => f.DelayMinutes) + " dk", Orange, g.First().DelayReason); }
        private void ScheduleCard(Painter p) { var l = D.Reports.Where(r => r.Schedule is not ("Elle" or "—" or "")).ToList(); p.Title("Zamanlanmış raporlar", $"{l.Count} rapor"); p.TopLink("Yönet", Schedule); foreach (var r in l) p.Row(r.Title, r.Category, r.Schedule); }

        private void ShiftCard(Painter p)
        {
            var l = D.ShiftItems; p.Title("Vardiya özeti", "Devralan her maddeyi işaretler; işaret denetim kaydına yazılır"); p.TopBadge($"{l.Count(i => i.Acknowledged)} / {l.Count} onaylandı");
            foreach (var g in l.GroupBy(i => i.Section)) { p.Section($"{g.Key} · {g.Count()}"); foreach (var i in g) { var x = i; p.Row(i.Title, $"{i.Detail}  ·  {i.Owner}", null, i.Severity, () => { if (NoDb()) return; x.Acknowledged = !x.Acknowledged; _db!.Update(x, $"{x.Title} · {(x.Acknowledged ? "devralındı" : "geri alındı")}"); }, false, i.Acknowledged); } }
            p.Buttons(("Madde ekle", NewShift, true), ("Tümünü devral", AcknowledgeShift, false));
        }
        private void NewShift() { if (NoDb()) return; var spec = ScreenData.For("Vardiya").First(s => s.Entity == typeof(ShiftItem)); var o = spec.Create!(); using var f = new EditForm(spec, o, true); if (f.ShowDialog(this) == DialogResult.OK) _db!.Insert(o); }
        private void HandoverNoteCard(Painter p) { var n = Acts("Devir notu").FirstOrDefault(); p.Title("Devredenin notu", n == null ? null : $"{n.CreatedBy} · {n.CreatedAt:dd.MM HH:mm}"); p.TopLink("Not yaz", () => AddItem("Devir notu", "Devir notu", D.OperationClock.ToString("dd MMMM", Tr) + " vardiyası", "")); p.Sub(n == null ? "Bu vardiya için not yazılmadı." : n.Detail == "" ? n.Title : n.Detail); }
        private void ShiftSummaryCard(Painter p) { var f = D.DailyFlights; var l = f.Where(x => x.DelayMinutes > 0).ToList(); p.Title("Vardiya sayıları", "Günlük plandan hesaplanır"); p.Money("Sefer", N(f.Count)); p.Money("Zamanında", Pct(f.Count(x => x.DelayMinutes == 0 && !x.Status.Contains("İptal")), f.Count)); p.Money("Toplam rötar", l.Sum(x => x.DelayMinutes) + " dk"); p.Money("Rötar maliyeti", "₺" + N((double)l.Sum(x => DelayCost.Calculate(x).Total))); p.Money("İptal", N(f.Count(x => x.Status.Contains("İptal")))); p.Money("Açık emniyet bildirimi", N(D.SafetyReports.Count(s => s.Status != "Kapandı"))); }

        private static string AptName(string icao) => D.Airports.FirstOrDefault(a => a.Icao == icao) is { } a ? $"{a.Iata} · {a.Name}" : icao;
        private void NotamAirportCard(Painter p) { p.Title("Meydanlar", $"{D.Airports.Count} meydan"); foreach (var a in D.Airports.OrderByDescending(a => D.Notams.Count(n => n.AirportIcao == a.Icao))) { int n = D.Notams.Count(x => x.AirportIcao == a.Icao), c = D.Notams.Count(x => x.AirportIcao == a.Icao && x.Critical); var ic = a.Icao; p.Row($"{a.Iata} · {a.Name}", $"{a.Icao} · {n} NOTAM", null, c > 0 ? $"Kritik {c}" : null, () => { _icao = ic; Repaint(); }, ic == _icao); } }
        private void NotamListCard(Painter p)
        {
            var l = D.Notams.Where(n => n.AirportIcao == _icao && (!_critOnly || n.Critical)).OrderByDescending(n => n.Critical).ToList(); p.Title(AptName(_icao) + $" ({_icao})"); p.TopLink("NOTAM ekle", New); p.Tabs(new[] { "Tümü", "Kritik" }, _critOnly ? 1 : 0, i => { _critOnly = i == 1; Repaint(); }); if (l.Count == 0) p.Sub("Bu meydan için kayıt yok.");
            foreach (var n in l) { var x = n; p.Row(n.Id + " · " + n.Category, n.Validity, null, n.Critical ? "Kritik" : null, () => EditNotam(x)); p.Note(n.RawText.Replace("\r\n", "\n"), false); p.Sub("Sade dil: " + n.PlainText, Ink); p.Sub("Etkilenen: " + n.AffectedFlights); p.Rule(); }
            if (D.Airports.FirstOrDefault(a => a.Icao == _icao)?.Iata is { } ia) p.Buttons(("Kriz simülatöründe aç", () => { Open("Kriz"); if (_body.Inputs.TryGetValue("in3", out var e)) { var a = D.Airports.First(q => q.Iata == ia); e.EditValue = $"{a.Iata} · {a.City}"; CrisisChanged(); } }, false));
        }
        private void EditNotam(Notam n) { if (NoDb()) return; using var f = new EditForm(ScreenData.For("Notam").First(), n, false); if (f.ShowDialog(this) == DialogResult.OK) _db!.Update(n); }
        private void NotamImpactCard(Painter p) { p.Title("Seferlerimize etkisi", "NOTAM bulunan meydanlardaki seferler"); var l = D.Notams.Where(n => n.AffectedFlights is not ("" or "Etki yok")).OrderByDescending(n => n.Critical).ToList(); if (l.Count == 0) p.Sub("Etkilenen sefer yok."); foreach (var n in l) { var ic = n.AirportIcao; p.Row(n.AffectedFlights, $"{AptName(n.AirportIcao).Split('·')[0].Trim()} · {n.Category}", null, n.Critical ? "Kritik" : "Bilgi", () => { _icao = ic; Repaint(); }); } }
        private void BriefingCard(Painter p) { p.Title("Brifing paketi"); p.Field("Kapsam", $"{D.Notams.Count} NOTAM · {D.Notams.Select(n => n.AirportIcao).Distinct().Count()} meydan"); p.Field("İçerik", "Tür, geçerlilik, sade dil ve etkilenen seferler"); p.Field("Biçim", "PDF"); p.Buttons(("Paketi oluştur", Briefing, true)); }

        private void WinterCard(Painter p)
        {
            p.Title("Meydan durumu", "Pist durum kodu (RWYCC) 0 kapalı – 6 kuru · karta tıklayınca düzenlenir"); float w = (p.Inner - 20) / 3, y = p.Y; int i = 0;
            foreach (var a in D.WinterStatus)
            {
                float x = 17 + i % 3 * (w + 10), yy = y + i / 3 * 146; var k = a; p.Cell(x, yy, w, 136, Color.White, "", Ink, a.Iata + " · " + a.Name, () => EditWinter(k), a.Status == "Kapanma riski" ? Red : Color.FromArgb(226, 229, 233));
                p.Text($"{a.Iata}  {a.Name}", x + 12, yy + 10, w - 20, 13, Ink, true); p.Badge(a.Status, x + 10, yy + 32); p.Text("RWYCC", x + 12, yy + 62, 60, 11.5f, Painter.Mute);
                for (int j = 0; j < a.Rwycc.Length; j++) { var v = a.Rwycc[j]; p.Cell(x + w - 86 + j * 26, yy + 58, 23, 23, v <= 2 ? Red : v <= 4 ? Orange : Green, v.ToString(), Color.White); }
                p.Text($"{a.TemperatureC}°C · görüş {a.Visibility}", x + 12, yy + 88, w - 20, 12.3f, Ink); p.Text(a.Note, x + 12, yy + 108, w - 20, 12, Painter.Mute); i++;
            }
            p.Y = y + (i + 2) / 3 * 146;
        }
        private void EditWinter(WinterAirportStatus w)
        {
            if (NoDb()) return; var sp = new ScreenSpec { Entity = typeof(WinterAirportStatus), NewLabel = "Meydan durumu", Fields = new() { ["Status"] = "Durum (Açık / Kısıtlı / Kapanma riski)", ["TemperatureC"] = "Sıcaklık (°C)", ["Visibility"] = "Görüş", ["Note"] = "Not", ["FluidStockPercent"] = "Sıvı stoku %", ["FluidType"] = "Sıvı tipi" } };
            using var f = new EditForm(sp, w, false); if (f.ShowDialog(this) == DialogResult.OK) _db!.Update(w, w.Iata + " meydan durumu");
        }
        private void FluidCard(Painter p) { p.Title("Buzlanma sıvısı stoku", "Meydan bazında"); p.TopLink("Stok gir", FluidStock); foreach (var a in D.WinterStatus.OrderBy(a => a.FluidStockPercent)) p.Bar($"{a.Iata} · {a.FluidType}", a.FluidStockPercent / 100.0, "%" + a.FluidStockPercent, a.FluidStockPercent < 35 ? Red : a.FluidStockPercent < 60 ? Orange : Green); }
        private void AlternateCard(Painter p)
        {
            var r = D.WinterStatus.Where(w => w.Status != "Açık").OrderBy(w => w.Rwycc.Length == 0 ? 9 : w.Rwycc.Min()).FirstOrDefault(); p.Title("Yedek meydan önerisi"); if (r == null) { p.Sub("Riskli meydan yok; öneri gerekmiyor."); return; }
            var alt = CrisisSimulator.AlternateFor(r.Iata); var a = D.WinterStatus.FirstOrDefault(w => w.Name.Contains(alt)); p.Field("Riskli meydan", $"{r.Iata} · {r.Status}", Red); p.Field("Öneri", alt + (a != null ? $" · RWYCC {a.RwyccText}" : ""), Green); p.Field("Etkilenen", D.DailyFlights.Count(f => f.To == r.Iata || f.From == r.Iata) + " sefer (günlük plan)");
            p.Buttons(("Planı onayla", () => { if (NoDb() || !Dlg.Ask(this, "Planı onayla", $"{r.Iata} için yedek meydan {alt} onaylansın mı?")) return; Save(new ActionItem { Kind = "Kış planı", Title = $"{r.Iata} → {alt}", Status = "Onaylandı" }); Notify("Plan onaylandı", $"{r.Iata} → {alt}"); }, true), ("Kriz simülatörü", () => Open("Kriz"), false));
        }

        private void CrisisChanged() { Repaint(); if (_cap?.Meta.screen == "Kriz") QueueBody(); }
        private void ChainCard(Painter p)
        {
            var i = RunCrisis(); p.Title("Etki zinciri", $"{CrisisAirport()} {_crisisHours} saat kapalı · günlük plandan hesaplanır"); p.TopLink("Ayrıntı", Crisis); if (i.AffectedFlights.Count == 0) p.Note("Seçilen meydan ve saat aralığında günlük planda sefer yok. Meydanı veya süreyi değiştirin.", false);
            p.Section($"Seferler · {i.AffectedFlights.Count}"); foreach (var f in i.AffectedFlights) p.Row($"{f.FlightNo} · {f.Route}", $"{f.Aircraft} · {f.Pax} yolcu · {(f.Etd ?? f.Std):HH:mm}", null, f.Status); p.Section("Zincir");
            p.Money("Uçak rotasyonu", i.AffectedAircraft.Count == 0 ? "—" : string.Join(", ", i.AffectedAircraft)); p.Money("Etkilenen ekip", i.CrewAffected + " kişi"); p.Money("Süre limiti aşımı", i.CrewFtlBreaches + " ekip", i.CrewFtlBreaches > 0 ? Red : null); p.Money("Kaçan aktarma", i.MissedConnections + " yolcu", i.MissedConnections > 0 ? Red : null);
        }
        private void PlansCard(Painter p)
        {
            var i = RunCrisis(); p.Title("Kurtarma planları", "Maliyet, memnuniyet ve ekip uyumuna göre puanlanır"); float w = (p.Inner - 24) / 3, y = p.Y; int k = 0;
            foreach (var r in i.Plans)
            {
                float x = 17 + k * (w + 12); var c = r.Code; bool sel = _crisisPlan == c; p.Cell(x, y, w, 262, Color.White, "", Ink, null, null, sel ? Teal : Color.FromArgb(226, 229, 233)); p.Text($"Plan {r.Code}", x + 14, y + 12, 80, 13, Teal, true); if (r.Recommended) p.Badge("Onay önerisi", x + w - p.BadgeWidth("Onay önerisi") - 12, y + 12);
                p.Text(r.Title, x + 14, y + 36, w - 28, 14, Ink, true); p.Text(r.Description, x + 14, y + 58, w - 28, 12, Painter.Mute, false, true); float yy = y + 98;
                foreach (var (t, v) in new[] { ("Toplam maliyet", "₺" + N((double)r.CostTry)), ("Ortalama rötar", $"{r.AverageDelayMinutes / 60} sa {r.AverageDelayMinutes % 60} dk"), ("Etkilenen yolcu", N(r.PassengersAffected)), ("Süre limitleri", r.CrewBreaches == 0 ? "Uyumlu" : r.CrewBreaches + " ihlal"), ("Memnuniyet", r.SatisfactionScore + " / 100") }) { p.Text(t, x + 14, yy, 150, 12.5f, Painter.Soft); p.Text(v, x + w - 164, yy, 150, 12.5f, Ink, true, false, true); yy += 23; }
                p.Cell(x + 14, y + 222, 118, 29, sel ? Color.FromArgb(228, 242, 242) : Teal, sel ? "Seçildi" : "Bu planı seç", sel ? Teal : Color.White, $"Plan {c} seç", () => { _crisisPlan = c; Repaint(); }); p.Cell(x + 140, y + 222, 110, 29, Color.White, "Onaya gönder", Ink, $"Plan {c} onaya gönder", () => SendPlan(c), Color.FromArgb(205, 210, 216)); k++;
            }
            p.Y = y + 270;
        }

        private void OtpCard(Painter p) { var l = D.OtpLast14Days; p.Title("Zamanında kalkış performansı", $"Son {l.Count} gün · kesikli çizgi hedef %90"); p.TopLink("Grafik", () => Chart(ChartNames[0])); if (l.Count > 1) p.LineChart(l.Select((v, i) => (D.OperationClock.Date.AddDays(i - l.Count + 1).ToString("dd.MM"), v)).ToList(), Math.Floor(l.Min() / 4) * 4 - (l.Min() % 4 == 0 ? 0 : 0), Math.Ceiling(l.Max() / 4) * 4, 90, 195); }
        private void RevenueCard(Painter p) { var l = D.RevenueByChannel; var t = l.Sum(x => x.RevenueM); p.Title("Gelir · satış kanalına göre", $"Toplam ₺{t.ToString("0.0", Tr)} M"); p.TopLink("Rapor", () => RunReport("Gelir raporu")); foreach (var c in l.OrderByDescending(x => x.RevenueM)) p.Bar(c.Channel, (double)(c.RevenueM / Math.Max(.01m, l.Max(x => x.RevenueM))), $"₺{c.RevenueM.ToString("0.0", Tr)} M"); }
        private void StationCard(Painter p) { p.Title("İstasyon durumu", "Kalkışların zamanında oranı · günlük plan"); p.TopLink("Harita", () => Open("Canli")); foreach (var g in D.DailyFlights.GroupBy(f => f.From).OrderByDescending(g => g.Count())) { double r = (double)g.Count(f => f.DelayMinutes == 0 && !f.Status.Contains("İptal")) / g.Count(); var k = g.Key; p.Bar($"{k} · {BookingService.CityOf(k)}", r, "%" + N(r * 100), r < .8 ? Orange : Green, g.Count() + " kalkış", () => { Open("Main"); Filter(null, $"[From] = '{k}'"); }); } }
        private void FleetCard(Painter p) { p.Title("Filo durumu", $"{D.Fleet.Count} uçak"); p.TopLink("Filo", () => Open("Filo")); foreach (var g in D.Fleet.GroupBy(a => a.Status.Split('·')[0].Trim()).OrderByDescending(g => g.Count())) p.Bar(g.Key, (double)g.Count() / D.Fleet.Count, g.Count().ToString(), g.Key == "AOG" ? Red : g.Key.Contains("hazır") ? Green : Orange); }
        private void LoadCard(Painter p) { p.Title("Doluluk", "Seferlere göre"); foreach (var f in D.DailyFlights.Where(f => f.Pax > 0).OrderByDescending(f => f.LoadFactor).Take(6)) p.Bar(f.FlightNo, f.LoadFactor, "%" + N(f.LoadFactor * 100)); }
        private void CostCard(Painter p) { var l = D.DailyFlights.Where(f => f.DelayMinutes > 0).Select(DelayCost.Calculate).ToList(); p.Title("Rötar maliyeti", $"{l.Count} rötarlı sefer · canlı hesap"); p.TopLink("Ayrıntı", DelayCosts); p.Big("₺" + N((double)l.Sum(c => c.Total))); p.Money("Aktarma", "₺" + N((double)l.Sum(c => c.MissedConnections))); p.Money("Ekip ek görev", "₺" + N((double)l.Sum(c => c.CrewOvertime))); p.Money("Yer hizmeti", "₺" + N((double)l.Sum(c => c.GroundHandling))); p.Money("Ek yakıt", "₺" + N((double)l.Sum(c => c.ExtraFuel))); p.Money("Yolcu hakları", "₺" + N((double)l.Sum(c => c.PassengerRights))); }
        private void NextCard(Painter p) { p.Title("Kalkış bekleyen seferler", "Günlük plan"); p.TopLink("Plan", () => Open("Main")); foreach (var f in D.DailyFlights.Where(f => !f.Status.Contains("Uçuşta") && !f.Status.Contains("İptal")).OrderBy(f => f.Etd ?? f.Std)) p.Row($"{f.FlightNo} · {f.Route}", f.Status, (f.Etd ?? f.Std).ToString("HH:mm")); }

        private void GroupsCard(Painter p)
        {
            p.Title("Tanım grupları"); p.Row("Havalimanları", null, D.Airports.Count.ToString(), null, () => Filter(null, ""), true); p.Row("Uçaklar", null, D.Fleet.Count.ToString(), null, () => Open("Filo")); p.Row("Uçak tipleri", null, D.Fleet.Select(a => a.Type).Distinct().Count().ToString(), null, () => ScreenCommand("Tanimlar", "", "uçak tipleri", new ClickMeta())!());
            foreach (var (t, kind, add) in new[] { ("Kabin sınıfları", "Kabin sınıfı", "Sınıf ekle"), ("Ücret sınıfları", "Ücret sınıfı", "Ücret sınıfı ekle"), ("Gecikme kodları", "Gecikme kodu", "Kod ekle"), ("Onay akışları", "Onay akışı", "Akış ekle"), ("Bildirim kuralları", "Bildirim kuralı", "Kural ekle"), ("Para birimleri", "Para birimi", "Para birimi ekle"), ("Tatiller", "Tatil", "Gün ekle") }) p.Row(t, null, Acts(kind).Count.ToString(), null, () => { SeedDefinitions(kind); Items(kind, add, t, "Sistem tanımları"); });
        }
        private void AirportCard(Painter p)
        {
            var a = Cur(D.Airports); p.Caption("Seçili havalimanı"); if (a == null) { Empty(p, "Havalimanı kaydı yok."); return; }
            p.TopBadge(a.WinterOps ? "Kış operasyonu aktif" : "Standart"); p.Big($"{a.Icao} · {a.Iata}"); p.Sub(a.Name); p.Rule(); p.Field("Şehir", a.City); p.Field("Tür", a.Category); p.Field("Saat dilimi", a.TimeZone); p.Field("Özellik", a.Feature); p.Field("Yedek meydan", a.Alternate ?? "—"); p.Field("Asgari aktarma", a.MinConnectionMinutes + " dk"); p.Field("Konum", $"{a.Lat.ToString("0.000", Tr)}, {a.Lon.ToString("0.000", Tr)}"); p.Field("NOTAM", D.Notams.Count(n => n.AirportIcao == a.Icao) + " kayıt"); p.Field("Günlük sefer", D.DailyFlights.Count(f => f.From == a.Iata || f.To == a.Iata).ToString());
            p.Row("Kış operasyonu", "Tıklayınca açılır/kapanır", null, null, () => { if (NoDb()) return; a.WinterOps = !a.WinterOps; _db!.Update(a, a.Iata + " kış operasyonu " + (a.WinterOps ? "açık" : "kapalı")); }, false, a.WinterOps); p.Buttons(("Düzenle", EditSelected, true), ("NOTAM'lar", () => { _icao = a.Icao; Open("Notam"); }, false), ("Geçmiş", () => AuditWindow(a.Iata), false));
        }

        private void DataCard(Painter p) { p.Title("Asistanın eriştiği veriler", "Veritabanı kayıt sayıları"); foreach (var (t, n) in new[] { ("Günlük sefer", D.DailyFlights.Count), ("Canlı uçuş", D.LiveFlights.Count), ("Uçak", D.Fleet.Count), ("Ekip görevi", D.CrewDuties.Count), ("NOTAM", D.Notams.Count), ("Kış durumu", D.WinterStatus.Count), ("Emniyet bildirimi", D.SafetyReports.Count) }) p.Money(t, N(n)); p.TopLink("Tablolar", DatabaseInfo); }
        private void FaqCard(Painter p) { p.Title("Sık sorulanlar"); foreach (var q in new[] { "Bugünkü rötarların maliyeti ne kadar?", "FTL sınırına yakın ekipler", "Yarın kar nedeniyle riskli seferler hangileri?", "TC-XYF ne zaman servise döner?" }) p.Row(q, null, "›", null, () => Ask(q)); }
        private void Ask(string q) { if (_db != null) Save(new ActionItem { Kind = "Asistan sorusu", Title = q, Status = "Yanıtlandı" }); if (_chat is ChatPanel c) c.Ask(q); else Assistant(q); }
    }
}
