using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Microsoft.Win32;

namespace FiratERP.Setup
{
    /// <summary>
    /// Kurulum işlemleri: paketi açma, kısayollar, "Uygulamalar" kaydı ve kaldırma.
    /// Uygulama dosyaları bu .exe'nin sonuna eklenmiş bir ZIP paketidir: [program][zip][8 bayt uzunluk][8 bayt imza].
    /// Paketi olmayan aynı program kaldırma aracı olarak çalışır.
    /// </summary>
    public sealed class Installer
    {
        public const string AppName = "Fırat Hava Yolları ERP", ShortcutName = "Firat Hava Yollari ERP", ExeName = "FiratERP.exe", UninstallExe = "Kaldir.exe", Marker = "kurulum.txt";
        private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\FiratERP";
        private static readonly byte[] Magic = Encoding.ASCII.GetBytes("FIRATPK1");
        public static string Self => System.Reflection.Assembly.GetExecutingAssembly().Location;
        public static string DefaultFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "FiratERP");

        public string Folder { get; set; } = DefaultFolder;
        public bool DesktopShortcut { get; set; } = true;
        public bool StartMenuShortcut { get; set; } = true;
        /// <summary>Test kurulumunda kısayol ve kayıt defteri girdisi oluşturulmaz.</summary>
        public bool Isolated { get; set; }

        // ------------------------------------------------------------------ paket
        public static long PayloadLength()
        {
            using (var f = File.OpenRead(Self)) { if (f.Length < 16) return 0; f.Seek(-16, SeekOrigin.End); var t = new byte[16]; f.Read(t, 0, 16); return t.Skip(8).SequenceEqual(Magic) ? BitConverter.ToInt64(t, 0) : 0; }
        }
        public static bool HasPayload => PayloadLength() > 0;

        /// <summary>Uygulama klasörünü sıkıştırıp bu programın bir kopyasının sonuna ekler.</summary>
        public static void Pack(string appFolder, string output)
        {
            var zip = Path.GetTempFileName(); File.Delete(zip); ZipFile.CreateFromDirectory(appFolder, zip, CompressionLevel.Optimal, false, Encoding.UTF8);
            using (var o = File.Create(output)) { using (var s = File.OpenRead(Self)) s.CopyTo(o); using (var z = File.OpenRead(zip)) { z.CopyTo(o); o.Write(BitConverter.GetBytes(z.Length), 0, 8); } o.Write(Magic, 0, 8); } File.Delete(zip);
        }

        private static T WithArchive<T>(Func<ZipArchive, T> use)
        {
            long n = PayloadLength(); if (n <= 0) throw new InvalidOperationException("Kurulum paketi bulunamadı. Dosya eksik indirilmiş olabilir.");
            using (var f = new FileStream(Self, FileMode.Open, FileAccess.Read, FileShare.Read)) using (var part = new SubStream(f, f.Length - 16 - n, n)) using (var z = new ZipArchive(part, ZipArchiveMode.Read, false, Encoding.UTF8)) return use(z);
        }
        public static long RequiredBytes() { try { return WithArchive(z => z.Entries.Sum(e => e.Length)); } catch { return 0; } }

        // ------------------------------------------------------------------ kurma
        public static bool IsRunning(string folder)
        {
            foreach (var p in Process.GetProcessesByName("FiratERP")) try { if (string.Equals(Path.GetDirectoryName(p.MainModule.FileName), folder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return true; } catch { }
            return false;
        }
        public void Install(Action<int, string> progress)
        {
            var root = Path.GetFullPath(Folder); Directory.CreateDirectory(root);
            if (Directory.EnumerateFileSystemEntries(root).Any() && !File.Exists(Path.Combine(root, Marker))) throw new InvalidOperationException("Seçilen klasör boş değil ve bu programa ait görünmüyor. Boş veya yeni bir klasör seçin.");
            if (IsRunning(root)) throw new InvalidOperationException("Program şu anda açık. Kapatıp yeniden deneyin.");
            var files = new List<string>(); WithArchive(z =>
            {
                long total = Math.Max(1, z.Entries.Sum(e => e.Length)), done = 0;
                foreach (var e in z.Entries)
                {
                    var target = Path.GetFullPath(Path.Combine(root, e.FullName)); if (!target.StartsWith(root.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Paket bozuk."); if (e.FullName.EndsWith("/") || e.FullName.EndsWith("\\")) { Directory.CreateDirectory(target); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(target)); e.ExtractToFile(target, true); files.Add(target.Substring(root.TrimEnd('\\').Length + 1)); done += e.Length; progress((int)(done * 94 / total), e.Name);
                }
                return 0;
            });
            progress(95, "Kaldırma aracı"); WriteStub(Path.Combine(root, UninstallExe)); files.Add(UninstallExe); File.WriteAllLines(Path.Combine(root, Marker), new[] { "Fırat Hava Yolları ERP kurulum listesi. Kaldırma aracı bu listeyi kullanır." }.Concat(files), Encoding.UTF8);
            if (!Isolated) { progress(97, "Kısayollar"); if (DesktopShortcut) Shortcut(DesktopLink, root); if (StartMenuShortcut) Shortcut(StartLink, root); progress(99, "Windows kaydı"); Register(root, files.Sum(f => new FileInfo(Path.Combine(root, f)).Length)); }
            progress(100, "Tamamlandı");
        }
        /// <summary>Paketsiz program: kaldırma aracı.</summary>
        private static void WriteStub(string path) { long n = PayloadLength(); using (var f = File.OpenRead(Self)) using (var o = File.Create(path)) { long left = f.Length - (n > 0 ? n + 16 : 0); var b = new byte[81920]; int r; while (left > 0 && (r = f.Read(b, 0, (int)Math.Min(b.Length, left))) > 0) { o.Write(b, 0, r); left -= r; } } }

        private static string DesktopLink => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), ShortcutName + ".lnk");
        private static string StartLink => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), ShortcutName + ".lnk");
        private static void Shortcut(string link, string root)
        {
            dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); dynamic k = sh.CreateShortcut(link); k.TargetPath = Path.Combine(root, ExeName); k.WorkingDirectory = root; k.IconLocation = Path.Combine(root, "Assets", "firat.ico") + ",0"; k.Description = ShortcutName; k.Save();
        }
        private static void Register(string root, long bytes)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
            {
                k.SetValue("DisplayName", AppName); k.SetValue("DisplayVersion", "1.0.0"); k.SetValue("Publisher", "Ali Talip Hasar"); k.SetValue("InstallLocation", root); k.SetValue("DisplayIcon", Path.Combine(root, "Assets", "firat.ico"));
                k.SetValue("UninstallString", "\"" + Path.Combine(root, UninstallExe) + "\""); k.SetValue("EstimatedSize", (int)(bytes / 1024), RegistryValueKind.DWord); k.SetValue("NoModify", 1, RegistryValueKind.DWord); k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }

        // ------------------------------------------------------------------ kaldırma
        /// <summary>Yalnızca kurulumun yazdığı dosyaları siler; veritabanına ve kullanıcının eklediği dosyalara dokunmaz.</summary>
        public void Uninstall(Action<int, string> progress)
        {
            var root = Path.GetFullPath(Folder).TrimEnd('\\'); var list = Path.Combine(root, Marker); if (!File.Exists(list)) throw new InvalidOperationException("Bu klasörde kurulum kaydı bulunamadı."); if (IsRunning(root)) throw new InvalidOperationException("Program şu anda açık. Kapatıp yeniden deneyin.");
            var files = File.ReadAllLines(list, Encoding.UTF8).Skip(1).Where(x => x.Length > 0).Concat(new[] { "dbkur.log", "hata.log", Marker }).ToList(); int i = 0; foreach (var f in files) { var p = Path.GetFullPath(Path.Combine(root, f)); if (p.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase) && !string.Equals(p, Self, StringComparison.OrdinalIgnoreCase) && File.Exists(p)) File.Delete(p); progress(++i * 95 / files.Count, f); }
            foreach (var d in Directory.GetDirectories(root, "*", SearchOption.AllDirectories).OrderByDescending(x => x.Length)) if (!Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); if (!Directory.EnumerateFileSystemEntries(root).Any()) Directory.Delete(root);
            if (!Isolated) { foreach (var l in new[] { DesktopLink, StartLink }) if (File.Exists(l)) File.Delete(l); Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } progress(100, "Tamamlandı");
        }

        // ------------------------------------------------------------------ gereksinimler
        public static IEnumerable<Requirement> Check(string folder)
        {
            yield return new Requirement("Windows 10 veya 11 (64 bit)", Environment.Is64BitOperatingSystem && Environment.OSVersion.Version.Major >= 10 ? State.Ok : State.Fail, Environment.Is64BitOperatingSystem ? "Uygun" : "64 bit Windows gerekli");
            yield return new Requirement(".NET 8 çalışma ortamı", State.Ok, "Kurulum paketinin içinde");
            var sql = SqlInstances(); yield return new Requirement("Microsoft SQL Server", sql.Count > 0 ? State.Ok : State.Warn, sql.Count > 0 ? "Bulundu: " + string.Join(", ", sql) : "Bulunamadı. Program örnek veriyle açılır, kayıtlar saklanmaz.");
            long need = RequiredBytes(), free = 0; try { free = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))).AvailableFreeSpace; } catch { } yield return new Requirement("Boş disk alanı", free > need ? State.Ok : State.Fail, $"Gerekli {need / 1048576} MB, boş {free / 1073741824} GB");
        }
        private static List<string> SqlInstances()
        {
            var l = new List<string>(); foreach (var v in new[] { RegistryView.Registry64, RegistryView.Registry32 }) try { using (var b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, v)) using (var k = b.OpenSubKey(@"SOFTWARE\Microsoft\Microsoft SQL Server\Instance Names\SQL")) if (k != null) l.AddRange(k.GetValueNames()); } catch { }
            return l.Distinct().ToList();
        }
    }
    public enum State { Ok, Warn, Fail }
    public sealed class Requirement { public string Name { get; } public State State { get; } public string Detail { get; } public Requirement(string n, State s, string d) { Name = n; State = s; Detail = d; } }

    /// <summary>Bir akışın belirli bölümünü salt okunur akış olarak gösterir.</summary>
    internal sealed class SubStream : Stream
    {
        private readonly Stream _s; private readonly long _o, _n; private long _p; public SubStream(Stream s, long o, long n) { _s = s; _o = o; _n = n; }
        public override bool CanRead => true; public override bool CanSeek => true; public override bool CanWrite => false; public override long Length => _n; public override long Position { get => _p; set => _p = value; }
        public override int Read(byte[] b, int o, int c) { c = (int)Math.Min(c, _n - _p); if (c <= 0) return 0; _s.Position = _o + _p; int r = _s.Read(b, o, c); _p += r; return r; }
        public override long Seek(long o, SeekOrigin w) => _p = w == SeekOrigin.Begin ? o : w == SeekOrigin.Current ? _p + o : _n + o; public override void Flush() { } public override void SetLength(long v) => throw new NotSupportedException(); public override void Write(byte[] b, int o, int c) => throw new NotSupportedException();
    }
}
