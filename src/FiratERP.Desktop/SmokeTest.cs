using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using FiratERP.Core.Logic;
using FiratERP.Core.Services;
using FiratERP.Desktop.Design;

namespace FiratERP.Desktop
{
    /// <summary>
    /// "FiratERP.exe --smoke" ile çalışır: tasarım ekranlarının her birini ve her durumunu açar,
    /// ekran görüntüsünü smoke\ klasörüne, hataları ve açılış sürelerini smoke.log dosyasına yazar.
    /// </summary>
    internal static class SmokeTest
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);

        public static int Run()
        {
            var log = new StringBuilder();
            int fail = 0;
            var shots = Path.Combine(AppContext.BaseDirectory, "smoke");
            Directory.CreateDirectory(shots);
            foreach (var f in Directory.GetFiles(shots)) try { File.Delete(f); } catch { }

            void Pump(int ms) { var sw = Stopwatch.StartNew(); while (sw.ElapsedMilliseconds < ms) { Application.DoEvents(); System.Threading.Thread.Sleep(15); } }
            void Snap(Form f, string name)
            {
                Pump(500);
                using var bmp = new Bitmap(f.ClientSize.Width, f.ClientSize.Height);
                using (var g = Graphics.FromImage(bmp)) { var h = g.GetHdc(); PrintWindow(f.Handle, h, 3); g.ReleaseHdc(h); }
                bmp.Save(Path.Combine(shots, name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
            }
            var only = Environment.GetCommandLineArgs().FirstOrDefault(x => x.StartsWith("--adim="))?[7..];
            void Step(string name, Action a)
            {
                if (only != null && !only.Split(',').Any(o => o.EndsWith('=') ? name == o[..^1] : name.StartsWith(o))) return;
                var sw = Stopwatch.StartNew();
                try { a(); log.AppendLine($"OK   {name} ({sw.ElapsedMilliseconds} ms)"); }
                catch (Exception ex) { fail++; log.AppendLine($"FAIL {name} :: {ex}"); }
            }

            using var guard = new System.Threading.Timer(_ => { File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "smoke.log"), log + "\nTAKILDI (genel süre sınırı)"); Environment.Exit(4); }, null, 540000, System.Threading.Timeout.Infinite);
            var data = ServiceLocator.Data;
            var auth = new AuthService(data);
            var strict = new AuthService(data, (_, __) => true);
            var staff = auth.SignIn("10482", "x").User!;
            var pax = auth.SignIn("elif@ornek.com", "x").User!;

            Step("Giris", () =>
            {
                var w = new LoginWindow(strict); w.Show(); Snap(w, "Giris_main");
                for (int i = 1; i < 4; i++) { w.Gallery.Show(i); Pump(1200); Snap(w, "Giris_s" + i); }
                log.AppendLine($"     vitrin kare suresi {w.Gallery.LastFrameMs:0.0} ms, boyut {w.Gallery.Width}x{w.Gallery.Height}");
                w.Close();
            });

            Step("Authenticator", () =>
            {
                if (data is not FiratERP.Desktop.Data.DbErpDataService sdb) return; sdb.Unlink("10482"); var a2 = new AuthService(data, (_, __) => true, sdb);
                var w = new LoginWindow(a2); w.Show(); w.TestTfa(n => Snap(w, "Giris_auth_" + n)); w.Close(); sdb.Unlink("10482");
            });
            Step("Kayit", () =>
            {
                var w = new LoginWindow(strict); w.Show(); var user = w.TestJoin(n => Snap(w, "Giris_kayit" + n)); if (user.MilesNumber == null || strict.SignIn(user.Id, "Deneme2026").User?.Id != user.Id) throw new Exception("yeni hesapla giris yapilamadi");
                log.AppendLine($"     {user.Id} {user.MilesNumber} {user.Phone}"); w.Close();
            });

            AdminWindow? admin = null;
            Step("Yonetim", () => { admin = new AdminWindow(staff); admin.Show(); Snap(admin, "Yonetim_Panel"); });
            if (admin != null)
            {
                foreach (var s in AdminWindow.Routes.Values.Distinct())
                    Step("Ekran " + s, () => { admin.Open(s); Snap(admin, "Yonetim_" + s); });
                foreach (var sp in FiratERP.Desktop.Design.SubPages.All)
                    Step("Alt sayfa " + sp.Label, () => { admin.OpenSub(sp.Label); Snap(admin, "Alt_" + sp.Spec.Screen); });
                Step("Canli simulasyon", () => { admin.Open("Canli"); Pump(400); admin.LiveSpeed(60); Pump(4000); Snap(admin, "Canli_60x"); admin.LiveSpeed(-1); admin.LiveAll(); Snap(admin, "Canli_tum"); });
                if (!Environment.GetCommandLineArgs().Contains("--hizli")) Audit(admin, log, ref fail, Pump);
                Step("Kaydirma hizi", () =>
                {
                    admin.Open("Main"); Pump(300);
                    var sc = admin.Controls.OfType<Panel>().First().Controls.OfType<DevExpress.XtraEditors.XtraScrollableControl>().First();
                    var sw = Stopwatch.StartNew(); int n = 0;
                    for (int y = 0; y < 900; y += 60) { sc.AutoScrollPosition = new Point(0, y); sc.Refresh(); foreach (Control ch in sc.Controls) ch.Update(); n++; }
                    log.AppendLine($"     kare basina {sw.ElapsedMilliseconds / (double)n:0.0} ms");
                    log.AppendLine($"     acik pencere {Application.OpenForms.Count}, GDI {GetGuiResources(Process.GetCurrentProcess().Handle, 0)}, USER {GetGuiResources(Process.GetCurrentProcess().Handle, 1)}, bellek {Process.GetCurrentProcess().PrivateMemorySize64 >> 20} MB");
                    GC.Collect(); GC.WaitForPendingFinalizers(); Pump(6000); sw.Restart(); n = 0;
                    for (int y = 0; y < 900; y += 60) { sc.AutoScrollPosition = new Point(0, y); sc.Refresh(); foreach (Control ch in sc.Controls) ch.Update(); n++; }
                    log.AppendLine($"     dinlenince kare basina {sw.ElapsedMilliseconds / (double)n:0.0} ms, GDI {GetGuiResources(Process.GetCurrentProcess().Handle, 0)}");
                    Snap(admin, "Kaydirma"); sc.AutoScrollPosition = Point.Empty;
                });
                admin.Close();
            }
            var pviews = new[] { "main", "search", "trips", "explore", "miles", "status", "help", "settings", "pax", "pay", "seat", "pass", "done" };
            Step("Yolcu komutlari", () =>
            {
                var w = new PassengerWindow(pax); w.Show(); Pump(200); w.TestFlow();
                foreach (var part in new[] { "head", "side" }.Concat(pviews))
                {
                    void Reset() { if (part is not ("head" or "side")) w.Go(part, false); }
                    Reset(); var names = w.AllActions(part).Select(a => a.Name).Where(n => n is not ("Kapat" or "Küçült")).Distinct().ToList();
                    RunAll(w, () => names.Select(nm => ("Yolcu/" + part, new ClickMeta { label = nm, x = 900, y = 900 }, (Action?)(() =>
                    {
                        w.AllActions(part).FirstOrDefault(a => a.Name == nm).Run?.Invoke();
                        foreach (var pn in w.AllActions("pop").Select(a => a.Name).Take(6).ToList()) { if (pn.Contains("Çıkış")) continue; w.AllActions("pop").FirstOrDefault(a => a.Name == pn).Run?.Invoke(); Application.DoEvents(); }
                    }))), log, ref fail, Pump, Reset);
                }
                foreach (var q in new[] { "Cuma günü Van'a bilet ne kadar?", "kaç milim var", "hayatın anlamı ne", "uçuşum ne zaman" }) { var m = w.Chat.AskNow(q); log.AppendLine($"     asistan: {q} => {m.Text.Replace("\n", " ")}"); }
                w.Close();
            });
            Step("Duvar", () => { var w = new WallWindow(); w.WindowState = FormWindowState.Normal; w.Show(); Snap(w, "Duvar"); w.Close(); });
            Step("Bildirim", () => { var w = new NotifyWindow(admin); w.Show(); Snap(w, "Bildirim"); w.Close(); });

            Step("Yolcu", () =>
            {
                Dlg.Test = true; var w = new PassengerWindow(pax); w.Show(); w.Chat.AskNow("Cuma günü Van'a bilet ne kadar?"); w.TestFlow();
                foreach (var v in pviews) { w.Go(v, false); Snap(w, "Yolcu_" + v); }
                w.ScrollTo("explore", 900); Snap(w, "Yolcu_explore2"); w.ScrollTo("explore", 2400); Snap(w, "Yolcu_explore3"); w.TestToday(); Snap(w, "Yolcu_kapali"); w.TestFlow();
                w.Go("main", false); foreach (var (n, l) in new[] { ("sehir", "Nereye"), ("tarih", "Gidiş"), ("yolcu", "Yolcu") }) { w.AllActions("main").First(a => a.Name == l).Run(); Snap(w, "Yolcu_kutu_" + n); }
                w.TestTyping(); Snap(w, "Yolcu_kart"); w.TestPass(); Snap(w, "Yolcu_binis"); w.TestCheckIn(n => Snap(w, "Checkin_" + n)); w.Go("pay", false); Dlg.Test = false; w.Close();
            });
            Step("Sayfa hizi", () =>
            {
                Dlg.Test = true; var w = new PassengerWindow(pax); w.Show(); Pump(300); w.TestFlow(); foreach (var v in new[] { "main", "trips", "pay", "seat" }) { w.Go(v, false); Pump(100); var sw = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 8; i++) { w.RenderPage(); w.Refresh(); } log.AppendLine($"     {v}: {sw.ElapsedMilliseconds / 8} ms"); }
                Dlg.Test = false; w.Close();
            });
            Step("Binis karti", () =>
            {
                if (ServiceLocator.Data.TripsFor(pax.Id).FirstOrDefault(x => x.Upcoming && x.Passengers == 2 && x.Seats.Contains("12A")) is not { } t) { log.AppendLine("     uygun yolculuk yok, atlandi"); return; }
                var bp = new BoardingPass(t, pax, 0); if (bp.BarcodeText.Length != 60) throw new Exception("barkod icerigi 60 karakter degil: " + bp.BarcodeText.Length);
                var pdf = BoardingPass.ToPdf(t, pax); File.Copy(pdf, Path.Combine(shots, "binis.pdf"), true); log.AppendLine($"     {bp.BarcodeText}|\n     {pdf} ({new FileInfo(pdf).Length / 1024} KB)");
            });
            Step("Kutu", () => { using var b = new BoxForm("İptal ve iade", "PNR K7Q2LM · XY 1802 İstanbul → Londra\n\nBu yolculuk iptal edilsin mi?", null, ("Hayır", DialogResult.No), ("Evet", DialogResult.Yes)); b.Show(); Snap(b, "Kutu_onay"); b.Close(); });
            if (data is FiratERP.Desktop.Data.DbErpDataService db)
            {
                log.AppendLine($"     veritabani: {db.Database.Server}/{db.Database.Database}");
                Step("CRUD sefer", () =>
                {
                    var f = new FiratERP.Core.Models.Flight { FlightNo = "XY 9999", From = "IST", To = "ESB", Std = DateTime.Now.AddHours(3), Status = "Planlı", Capacity = 180 };
                    foreach (var old in db.DailyFlights.Where(x => x.FlightNo == "XY 9999").ToList()) db.Delete(old); // yarım kalmış testten kalan
                    db.Insert(f); f.Gate = "D9"; db.Update(f); db.Reload(typeof(FiratERP.Core.Models.Flight));
                    var back = db.DailyFlights.FirstOrDefault(x => x.FlightNo == "XY 9999") ?? throw new Exception("eklenen sefer okunamadı");
                    if (back.Gate != "D9") throw new Exception("güncelleme yazılmadı");
                    db.Delete(back);
                    if (db.DailyFlights.Any(x => x.FlightNo == "XY 9999")) throw new Exception("silinmedi");
                });
                Step("Sifre dogrulama", () =>
                {
                    if (!db.VerifyPassword("10482", FiratERP.Desktop.Data.DbErpDataService.DemoPassword)) throw new Exception("doğru şifre reddedildi");
                    if (db.VerifyPassword("10482", "yanlis")) throw new Exception("yanlış şifre kabul edildi");
                });
                Step("Satis kurali", () =>
                {
                    var now = DateTime.Now; var fly = FiratERP.Core.Logic.Network.Day(now.Date).Concat(FiratERP.Core.Logic.Network.Day(now.Date.AddDays(-1))).FirstOrDefault(x => x.Dep < now && x.Arr > now);
                    var o = BookingService.Search("IST", "VAN", DateTime.Today.AddDays(3), 1)[0]; o.Departure = now.AddMinutes(-20); o.Arrival = now.AddMinutes(90);
                    try { BookingService.Purchase(pax, o, "Ekonomi", 1, "Test Yolcu"); throw new Exception("uçuştaki sefere bilet satıldı"); } catch (InvalidOperationException ex) { log.AppendLine("     " + ex.Message); }
                    if (fly != null) { var all = BookingService.SearchAll(fly.From, fly.To, fly.Dep.Date, 1).First(x => x.FlightNo == fly.FlightNo); if (all.Closed != "Uçuşta") throw new Exception("uçan sefer aramada açık görünüyor: " + fly.FlightNo); if (BookingService.Search(fly.From, fly.To, fly.Dep.Date, 1).Any(x => x.FlightNo == fly.FlightNo)) throw new Exception("uçan sefer satılabilir listede"); log.AppendLine($"     {fly.FlightNo} {fly.From}-{fly.To}: {all.Closed}"); }
                    log.AppendLine($"     canli: {data.LiveFlights.Count} ucus, gunluk {data.Traffic.Board.Count} sefer, destinasyon {data.Destinations.Count}, fotograf {data.Destinations.Count(d => File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "Sehirler", FiratERP.Desktop.Design.PassengerWindow.PhotoName(d) + ".jpg")))}");
                });
                Step("Bilet satin alma", () =>
                {
                    var offers = BookingService.Search("IST", "LHR", DateTime.Today.AddDays(10), 1);
                    if (offers.Count == 0) throw new Exception("uçuş bulunamadı");
                    var trip = BookingService.Purchase(pax, offers[0], "Ekonomi", 1, "Test Yolcu");
                    BookingService.CheckIn(trip, "12A");
                    BookingService.Cancel(trip);
                    var b = db.Bookings.First(x => x.Pnr == trip.Pnr);
                    db.Delete(b); db.Delete(trip);
                });
                Step("Rapor PDF", () => { var p = ReportRunner.Run("Günlük operasyon raporu", data); if (!File.Exists(p)) throw new Exception("pdf yok"); File.Copy(p, Path.Combine(shots, "gunluk.pdf"), true); log.AppendLine("     " + p); });
            }
            else log.AppendLine("     veritabani: YOK (ornek veri)");
            log.AppendLine($"SONUC: {fail} hata");
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "smoke.log"), log.ToString());
            return fail;
        }

        /// <summary>Her ekrandaki her tıklanabilir öğeyi çalıştırır; açılan pencereleri kapatır. Karşılığı olmayan veya hata veren öğe test hatasıdır.</summary>
        private static void Audit(AdminWindow admin, StringBuilder log, ref int fail, Action<int> pump)
        {
            foreach (var s in AdminWindow.Routes.Values.Distinct())
            {
                admin.Open(s); pump(60);
                var regs = admin.Controls.OfType<Panel>().First().Controls.OfType<DesignRegion>().Concat(admin.Controls.OfType<Panel>().First().Controls.OfType<DevExpress.XtraEditors.XtraScrollableControl>().SelectMany(x => x.Controls.OfType<DesignRegion>())).ToList();
                RunAll(admin, () => DesignState.Load(s).Meta.clicks.Select(c => (s, c, admin.Resolve(regs.First(r => r.Area.Contains((int)(c.x + c.w / 2), (int)(c.y + c.h / 2))), c))), log, ref fail, pump, () => { if (admin.CurrentScreen != s) admin.Open(s); });
                if (admin.CurrentScreen != s) admin.Open(s);
                for (int tab = 0; tab < 1; tab++)
                {
                    var names = admin.CardActions().Select(a => a.Item1).ToList();
                    RunAll(admin, () => names.Select((nm, i) => (s + " kart", new ClickMeta { label = nm, x = 900, y = 900 }, (Action?)(() => { var l = admin.CardActions().ToList(); var hit = l.FirstOrDefault(a => a.Item1 == nm); hit.Item2?.Invoke(); }))), log, ref fail, pump, () => { if (admin.CurrentScreen != s) admin.Open(s); });
                }
            }
            var nw = new NotifyWindow(admin);
            RunAll(admin, () => DesignState.Load("Bildirim").Meta.clicks.Select(c => ("Bildirim", c, nw.Resolve(c))), log, ref fail, pump, null);
            nw.Dispose();
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern int GetGuiResources(IntPtr h, int kind);
        private static void RunAll(Form main, Func<System.Collections.Generic.IEnumerable<(string Screen, ClickMeta C, Action? Run)>> source, StringBuilder log, ref int fail, Action<int> pump, Action? reset)
        {
            Dlg.Test = true;
            var skip = new[] { "oturum", "çıkış" };
            using var closer = new System.Windows.Forms.Timer { Interval = 40 };
            closer.Tick += (_, __) =>
            {
                foreach (var f in Application.OpenForms.Cast<Form>().Where(f => f != main && f.Visible && f.GetType().Namespace?.Contains("Alerter") != true).Reverse().ToList())
                    try { if (f.Modal) f.DialogResult = DialogResult.No; else f.Close(); } catch { }
            };
            closer.Start();
            int n = 0, bad = 0; string where = ""; string now = "";
            using var dog = new System.Threading.Timer(_ => { File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "smoke.log"), log + "\nTAKILDI: " + where + " :: " + now); Environment.Exit(3); }, null, 60000, System.Threading.Timeout.Infinite);
            foreach (var (screen, c, run) in source().ToList())
            {
                where = screen; n++;
                var name = c.label.Replace("\n", " ").Trim();
                now = name; dog.Change(20000, System.Threading.Timeout.Infinite);
                if (run == null) { bad++; log.AppendLine($"BAGSIZ {screen} :: {name}"); continue; }
                if (skip.Any(x => name.ToLowerInvariant().Contains(x)) || name.StartsWith("OK ")) continue;
                if (main is AdminWindow && c.x < 241 && c.y > 124 && screen != "Main") continue;   // yan menü her ekranda aynı; bir kez çalıştırmak yeterli
                try { run(); Application.DoEvents(); }
                catch (Exception ex) { bad++; log.AppendLine($"FAIL {screen} :: {name} :: {ex.GetType().Name} {ex.Message} {ex.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains("FiratERP"))?.Trim()}"); }
                reset?.Invoke();
            }
            closer.Stop(); Dlg.Test = false;
            fail += bad;
            log.AppendLine($"     {where}: {n} oge denendi, {bad} sorun");
        }
    }
}
