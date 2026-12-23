using System;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace FiratERP.Setup
{
    internal static class Program
    {
        /// <summary>
        /// Parametresiz: paketi varsa kurulum, yoksa bulunduğu klasörü kaldırma sihirbazı.
        /// /paketle &lt;uygulama klasörü&gt; &lt;çıktı.exe&gt;: kurulum dosyasını üretir. /dene &lt;klasör&gt; &lt;görüntü klasörü&gt;: otomatik deneme.
        /// </summary>
        [STAThread]
        private static int Main(string[] a)
        {
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            if (a.Length == 3 && a[0] == "/paketle") { Installer.Pack(a[1], a[2]); return 0; }
            if (a.Length == 3 && a[0] == "/dene") return Try(a[1], a[2]);
            if (a.Length == 2 && a[0] == "/denekaldir") { new Installer { Folder = a[1], Isolated = true }.Uninstall((_, __) => { }); return File.Exists(Path.Combine(a[1], Installer.ExeName)) ? 1 : 0; }
            // Kaldırma aracı kendi klasörünü silebilmek için geçici klasörden çalışır.
            if (!Installer.HasPayload)
            {
                if (a.Length == 2 && a[0] == "/kaldir") { Application.Run(new WizardForm(new Installer { Folder = a[1] }, true)); return 0; }
                var here = Path.GetDirectoryName(Installer.Self); if (!File.Exists(Path.Combine(here, Installer.Marker))) { MessageBox.Show("Kurulum paketi bulunamadı.", Installer.AppName); return 1; }
                var tmp = Path.Combine(Path.GetTempPath(), "FiratERP-Kaldir.exe"); File.Copy(Installer.Self, tmp, true); System.Diagnostics.Process.Start(tmp, "/kaldir \"" + here + "\""); return 0;
            }
            Application.Run(new WizardForm(new Installer(), false)); return 0;
        }
        private static int Try(string folder, string shots)
        {
            var log = new StringBuilder(); int code = 1; var ins = new Installer { Folder = folder, Isolated = true }; var f = new WizardForm(ins, false);
            f.Shown += async (_, __) => { try { await f.TestRun(shots, s => log.AppendLine(s)); code = 0; } catch (Exception ex) { log.AppendLine("HATA " + ex); } File.WriteAllText(Path.Combine(shots, "kurulum.log"), log.ToString(), Encoding.UTF8); f.Dispose(); Application.ExitThread(); }; Application.Run(f); return code;
        }
    }
}
