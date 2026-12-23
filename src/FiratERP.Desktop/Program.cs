using System;
using System.Linq;
using System.Windows.Forms;
using FiratERP.Core.Logic;
using FiratERP.Core.Services;
using FiratERP.Desktop.Admin;
using FiratERP.Desktop.Common;
using FiratERP.Desktop.Design;
using FiratERP.Desktop.Passenger;

namespace FiratERP.Desktop
{
    internal static class Program
    {
        /// <summary>Veritabanına bağlanır, tabloları oluşturur ve ilk çalıştırmada örnek veriyi yükler. Günlük: dbkur.log</summary>
        private static FiratERP.Desktop.Data.DbErpDataService? ConnectDatabase(bool writeScript)
        {
            var log = new System.Text.StringBuilder();
            log.AppendLine($"Fırat ERP veritabanı kurulumu · {DateTime.Now:dd.MM.yyyy HH:mm:ss}");
            FiratERP.Desktop.Data.DbErpDataService? svc = null;
            try
            {
                var db = FiratERP.Desktop.Data.Db.Connect(out var connLog);
                log.Append(connLog);
                if (db != null)
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    svc = new FiratERP.Desktop.Data.DbErpDataService(db, t => log.AppendLine("  tablo: " + t));
                    ServiceLocator.Use(svc);
                    svc.FillPlaceholders(c => BookingService.LowestFare("IST", c));
                    log.AppendLine($"Hazır ({sw.ElapsedMilliseconds} ms). Kullanıcı sayısı: {svc.Users.Count}, sefer: {svc.DailyFlights.Count}, rezervasyon: {svc.Bookings.Count}");
                    if (writeScript)
                    {
                        var sql = new System.Text.StringBuilder("-- Fırat ERP · uygulamanın oluşturduğu şema (otomatik üretildi)\r\nUSE FiratERP;\r\nGO\r\n");
                        foreach (var t in FiratERP.Desktop.Data.DbErpDataService.EntityTypes) sql.AppendLine(db.CreateScript(t));
                        System.IO.File.WriteAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "olusturulan_sema.sql"), sql.ToString());
                    }
                }
            }
            catch (Exception ex) { log.AppendLine("HATA: " + ex); svc = null; }
            try { System.IO.File.WriteAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "dbkur.log"), log.ToString()); } catch { }
            return svc;
        }

        /// <summary>WinForms bir pencere döngüsü kapanınca bu olayı bırakır; her pencereden önce yeniden bağlanır.</summary>
        private static void Watch() { Application.ThreadException -= OnThreadError; Application.ThreadException += OnThreadError; }
        private static void OnThreadError(object sender, System.Threading.ThreadExceptionEventArgs e) => ShowError(e.Exception);

        private static void ShowError(Exception ex)
        {
            try
            {
                System.IO.File.AppendAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "hata.log"), $"{DateTime.Now:dd.MM.yyyy HH:mm:ss} {ex}\r\n\r\n");
                DevExpress.XtraEditors.XtraMessageBox.Show("Beklenmeyen bir hata oluştu; işlem tamamlanamadı.\n\n" + ex.Message + "\n\nAyrıntılar hata.log dosyasına yazıldı.", "Fırat ERP", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch { }
        }

        /// <summary>
        /// Giriş noktası. Tasarımdan birebir dönüştürülmüş ekranlar (Screens klasörü, DevExpress HTML-CSS) kullanılır:
        /// ortak giriş → personel için yönetim penceresi, yolcu için yolcu penceresi. Çıkışta giriş ekranına dönülür.
        /// "--klasik" parametresi ilk sürümün DevExpress bileşen tabanlı ekranlarını açar.
        /// </summary>
        [STAThread]
        private static int Main(string[] args)
        {
            ApplicationConfiguration.Initialize();
            var tr = new System.Globalization.CultureInfo("tr-TR");
            System.Globalization.CultureInfo.DefaultThreadCurrentCulture = tr;
            System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = tr;
            System.Threading.Thread.CurrentThread.CurrentCulture = tr;
            System.Threading.Thread.CurrentThread.CurrentUICulture = tr;
            Theme.Apply();
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Watch();
            AppDomain.CurrentDomain.UnhandledException += (_, e) => { if (e.ExceptionObject is Exception ex) ShowError(ex); };

            // Veri kaynağı: SQL Server (firaterp.json, .\SQLEXPRESS, LocalDB sırasıyla denenir).
            // Bağlanılamazsa örnek veriyle (bellek içi) açılır ve kullanıcı bilgilendirilir.
            // Otomatik test kullanıcının verisine dokunmaz: ayrı bir FiratERP_Test veritabanında çalışır.
            if (args.Contains("--smoke")) Environment.SetEnvironmentVariable("FIRATERP_DB", args.FirstOrDefault(a => a.StartsWith("--db="))?[5..] ?? "FiratERP_Test");
            var db = ConnectDatabase(args.Contains("--dbkur"));
            if (args.Contains("--dbkur")) return db != null ? 0 : 1;
            if (args.Length > 0 && args[0] == "--smoke") return SmokeTest.Run();

            var data = ServiceLocator.Data;
            var auth = db != null ? new AuthService(data, db.VerifyPassword, db) : new AuthService(data);

            bool classic = args.Length > 0 && args[0] == "--klasik" || !DesignState.Exists("Giris");
            while (true)
            {
                Watch(); FiratERP.Core.Models.AppUser? user;
                if (classic)
                {
                    using var login = new LoginForm(auth);
                    if (login.ShowDialog() != DialogResult.OK || login.SignedInUser == null) return 0;
                    user = login.SignedInUser;
                }
                else
                {
                    using var login = new LoginWindow(auth);
                    if (login.ShowDialog() != DialogResult.OK || login.SignedInUser == null) return 0;
                    user = login.SignedInUser;
                }
                Form shell = classic ? (user.IsStaff ? new MainForm(user) : new PassengerForm(user))
                                     : (user.IsStaff ? new AdminWindow(user) : new PassengerWindow(user));
                var signOut = false;
                shell.Tag = (Action)(() => { signOut = true; shell.Close(); });
                Watch(); Application.Run(shell);
                if (!signOut) return 0;
            }
        }
    }
}
