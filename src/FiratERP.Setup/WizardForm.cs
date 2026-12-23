using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FiratERP.Setup
{
    /// <summary>Beş adımlı kurulum sihirbazı; kaldırma modunda iki adım gösterir.</summary>
    public sealed class WizardForm : Form
    {
        private static readonly Color Navy = Color.FromArgb(11, 31, 51), Teal = Color.FromArgb(21, 124, 131), Soft = Color.FromArgb(87, 96, 106);
        private readonly Installer _in; private readonly bool _remove; private readonly float _s; private readonly Panel _body = new Panel(); private readonly SidePanel _side; private readonly Button _back, _next, _cancel; private int _step; private bool _busy, _done; private CheckBox _run; private TextBox _path; private ProgressBar _bar; private Label _now;
        private string[] Steps => _remove ? new[] { "Kaldırma", "Bitti" } : new[] { "Hoş geldiniz", "Gereksinimler", "Kurulum yeri", "Kuruluyor", "Tamamlandı" };
        private int S(float v) => (int)Math.Round(v * _s);

        public WizardForm(Installer installer, bool remove)
        {
            _in = installer; _remove = remove; using (var g = CreateGraphics()) _s = g.DpiX / 96f; AutoScaleMode = AutoScaleMode.None; Text = Installer.AppName + (remove ? " · Kaldırma" : " · Kurulum"); Icon = Icon.ExtractAssociatedIcon(Installer.Self); ClientSize = new Size(S(780), S(500)); FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen; BackColor = Color.White; Font = new Font("Segoe UI", 10f);
            _side = new SidePanel(this) { Bounds = new Rectangle(0, 0, S(230), S(500)) }; _body.Bounds = new Rectangle(S(230), 0, S(550), S(430)); Controls.Add(_side); Controls.Add(_body);
            var foot = new Panel { Bounds = new Rectangle(S(230), S(430), S(550), S(70)), BackColor = Color.FromArgb(245, 247, 249) }; Controls.Add(foot); _cancel = Btn("Vazgeç", 24, false); _back = Btn("Geri", 292, false); _next = Btn("Devam", 410, true); foot.Controls.AddRange(new Control[] { _cancel, _back, _next }); AcceptButton = _next;
            _cancel.Click += (_, __) => Close(); _back.Click += (_, __) => Go(_step - 1); _next.Click += async (_, __) => await Next(); FormClosing += (_, e) => { if (_busy) e.Cancel = true; }; Go(0);
        }
        private Button Btn(string t, float x, bool primary) { var b = new Button { Text = t, Bounds = new Rectangle(S(x), S(16), S(112), S(38)), FlatStyle = FlatStyle.Flat, BackColor = primary ? Navy : Color.White, ForeColor = primary ? Color.White : Navy, Font = new Font("Segoe UI Semibold", 10f), Cursor = Cursors.Hand }; b.FlatAppearance.BorderColor = primary ? Navy : Color.FromArgb(207, 214, 221); return b; }
        private Label Lbl(string t, float x, float y, float w, float h, float pt = 10f, bool bold = false, Color? c = null) { var l = new Label { Text = h > 30 ? Wrap(t, S(w) - 12, new Font(bold ? "Segoe UI Semibold" : "Segoe UI", pt)) : t, Bounds = new Rectangle(S(x), S(y), S(w), S(h)), Font = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", pt), ForeColor = c ?? Soft, UseMnemonic = false }; _body.Controls.Add(l); return l; }

        /// <summary>Metni sözcük sınırlarından satırlara böler.</summary>
        private static string Wrap(string t, int width, Font f) { var o = new System.Text.StringBuilder(); var line = ""; foreach (var w in t.Split(' ')) { var next = line == "" ? w : line + " " + w; if (line != "" && TextRenderer.MeasureText(next, f).Width > width) { o.AppendLine(line); line = w; } else line = next; } return o.Append(line).ToString(); }

        private void Go(int step)
        {
            _step = step; foreach (var c in _body.Controls.Cast<Control>().ToArray()) c.Dispose(); _body.Controls.Clear(); _side.Current = step; _side.Invalidate(); _back.Visible = !_remove && step > 0 && step < 3; _cancel.Visible = !_done; _next.Enabled = true; _next.BackColor = Navy; _next.Text = "Devam";
            if (_remove) { if (step == 0) RemovePage(); else FinishPage("Program kaldırıldı", "Kurulumun eklediği dosyalar ve kısayollar silindi. Veritabanınıza dokunulmadı; isterseniz SQL Server üzerinden ayrıca silebilirsiniz.", false); return; }
            switch (step) { case 0: Welcome(); break; case 1: Needs(); break; case 2: Place(); break; case 3: Progress(); break; default: FinishPage("Kurulum tamamlandı", "Fırat Hava Yolları ERP kullanıma hazır. İlk açılışta veritabanı ve örnek kayıtlar otomatik oluşturulur; bu işlem kısa sürebilir.", true); break; }
        }
        private async Task Next()
        {
            if (_done) { if (_run != null && _run.Checked) try { Process.Start(new ProcessStartInfo(Path.Combine(_in.Folder, Installer.ExeName)) { WorkingDirectory = _in.Folder, UseShellExecute = true }); } catch (Exception ex) { MessageBox.Show(this, ex.Message, Text); } Close(); return; }
            if (_remove) { Progress(); await Work(p => _in.Uninstall(p)); return; }
            if (_step == 2) { try { _in.Folder = Path.GetFullPath(_path.Text.Trim()); } catch { MessageBox.Show(this, "Geçerli bir klasör yazın.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information); return; } Go(3); await Work(p => _in.Install(p)); return; }
            Go(_step + 1);
        }
        private async Task Work(Action<Action<int, string>> job)
        {
            _busy = true; _next.Enabled = _cancel.Enabled = false; _next.BackColor = Color.FromArgb(166, 177, 187); _back.Visible = false; try { await Task.Run(() => job((n, t) => BeginInvoke(new Action(() => { if (_bar != null && !_bar.IsDisposed) { _bar.Value = Math.Min(100, n); _now.Text = $"%{n} · {t}"; } })))); _busy = false; _done = true; Go(_remove ? 1 : 4); }
            catch (Exception ex) { _busy = false; _cancel.Enabled = true; MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); Go(_remove ? 0 : 2); }
        }

        // ------------------------------------------------------------------ sayfalar
        private void Welcome()
        {
            var pic = new PictureBox { Image = Res("logo.png"), SizeMode = PictureBoxSizeMode.Zoom, Bounds = new Rectangle(S(36), S(34), S(180), S(52)) }; _body.Controls.Add(pic); Lbl("Kuruluma hoş geldiniz", 34, 112, 480, 40, 19f, true, Navy); Lbl("Bu sihirbaz Fırat Hava Yolları ERP uygulamasını bilgisayarınıza kurar. Yönetici izni gerekmez.", 36, 160, 470, 48, 10.5f);
            int y = 224; foreach (var t in new[] { "Yönetim: uçuş, ekip, filo, finans ve raporlar", "Yolcu: bilet, check-in ve biniş kartı", "Canlı uçuş haritası ve akıllı asistan" }) { Lbl("✓", 36, y, 24, 26, 11f, true, Teal); Lbl(t, 62, y, 440, 26, 10.5f, false, Navy); y += 32; } Lbl("Sürüm 1.0.0 · YMH219 Nesne Tabanlı Programlama projesi", 36, 388, 480, 24, 9f);
        }
        private void Needs()
        {
            Head("Gereksinimler", "Bilgisayarınız kurulum için denetlendi."); int y = 122; bool ok = true; foreach (var r in Installer.Check(_in.Folder)) { var c = r.State == State.Ok ? Color.FromArgb(30, 142, 90) : r.State == State.Warn ? Color.FromArgb(199, 119, 0) : Color.FromArgb(179, 38, 30); if (r.State == State.Fail) ok = false; Lbl(r.State == State.Ok ? "✓" : r.State == State.Warn ? "!" : "✕", 36, y, 26, 28, 13f, true, c); Lbl(r.Name, 68, y, 440, 24, 11f, true, Navy); Lbl(r.Detail, 68, y + 24, 450, 38, 9.5f); y += 68; } _next.Enabled = ok;
        }
        private void Place()
        {
            Head("Kurulum yeri", "Programın kurulacağı klasörü seçin."); Lbl("Klasör", 36, 122, 200, 22, 9.5f, true, Navy); _path = new TextBox { Text = _in.Folder, Bounds = new Rectangle(S(38), S(148), S(360), S(28)), BorderStyle = BorderStyle.FixedSingle }; _body.Controls.Add(_path); var b = Btn("Gözat", 408, false); b.Bounds = new Rectangle(S(408), S(146), S(104), S(30)); b.Click += (_, __) => { using (var d = new FolderBrowserDialog { SelectedPath = _path.Text }) if (d.ShowDialog(this) == DialogResult.OK) _path.Text = Path.Combine(d.SelectedPath, "FiratERP"); }; _body.Controls.Add(b);
            CheckBox C(string t, int y, bool v, Action<bool> set) { var c = new CheckBox { Text = t, Checked = v, Bounds = new Rectangle(S(38), S(y), S(460), S(30)), ForeColor = Navy }; c.CheckedChanged += (_, __) => set(c.Checked); _body.Controls.Add(c); return c; } C("Masaüstüne kısayol ekle", 206, _in.DesktopShortcut, v => _in.DesktopShortcut = v); C("Başlat menüsüne ekle", 240, _in.StartMenuShortcut, v => _in.StartMenuShortcut = v);
            Lbl($"Gerekli alan: {Installer.RequiredBytes() / 1048576} MB. Programı sonradan Windows Ayarlar › Uygulamalar bölümünden kaldırabilirsiniz.", 36, 296, 480, 48, 9.5f); _next.Text = "Kur";
        }
        private void Progress()
        {
            foreach (var c in _body.Controls.Cast<Control>().ToArray()) c.Dispose(); _body.Controls.Clear(); Head(_remove ? "Kaldırılıyor" : "Kuruluyor", "Lütfen pencereyi kapatmayın."); _bar = new ProgressBar { Bounds = new Rectangle(S(38), S(160), S(474), S(16)), Style = ProgressBarStyle.Continuous }; _body.Controls.Add(_bar); _now = Lbl("Hazırlanıyor", 36, 188, 476, 26, 9.5f); _now.AutoEllipsis = true;
        }
        private void RemovePage() { Head("Programı kaldır", "Fırat Hava Yolları ERP bu bilgisayardan kaldırılacak."); Lbl("Klasör: " + _in.Folder, 36, 126, 480, 44, 10f, false, Navy); Lbl("Veritabanınız ve Belgeler klasöründeki raporlar silinmez.", 36, 180, 480, 44, 10f); _next.Text = "Kaldır"; }
        private void FinishPage(string t, string s, bool run) { var ok = new PictureBox { Bounds = new Rectangle(S(36), S(40), S(64), S(64)) }; ok.Paint += (_, e) => { var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; using (var b = new SolidBrush(Teal)) g.FillEllipse(b, 0, 0, S(62), S(62)); using (var p = new Pen(Color.White, S(5)) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLines(p, new[] { new Point(S(18), S(32)), new Point(S(28), S(42)), new Point(S(45), S(22)) }); }; _body.Controls.Add(ok); Lbl(t, 34, 126, 480, 40, 19f, true, Navy); Lbl(s, 36, 174, 470, 80, 10.5f); if (run) { _run = new CheckBox { Text = "Programı şimdi başlat", Checked = true, Bounds = new Rectangle(S(38), S(268), S(400), S(30)), ForeColor = Navy }; _body.Controls.Add(_run); } _next.Text = "Bitir"; }
        private void Head(string t, string s) { Lbl(t, 34, 32, 480, 40, 18f, true, Navy); Lbl(s, 36, 74, 480, 26, 10.5f); }
        internal static Image Res(string n) => Image.FromStream(typeof(WizardForm).Assembly.GetManifestResourceStream(n));

        /// <summary>Otomatik deneme: adımların görüntüsünü alır, belirtilen klasöre gerçek kurulum yapar, sonra kaldırır.</summary>
        internal async Task TestRun(string shots, Action<string> log)
        {
            Directory.CreateDirectory(shots); void Snap(int n) { Application.DoEvents(); using (var b = new Bitmap(Width, Height)) { DrawToBitmap(b, new Rectangle(0, 0, Width, Height)); b.Save(Path.Combine(shots, $"kurulum{n}.png")); } } Snap(1); Go(1); Snap(2); var real = _in.Folder; _in.Folder = Installer.DefaultFolder; Go(2); Snap(3); _in.Folder = real; Go(3); var half = false;
            var w = Work(p => _in.Install((n, t) => { p(n, t); if (n >= 55 && !half) { half = true; Invoke(new Action(() => { _bar.Value = n; _now.Text = $"%{n} · {t}"; Snap(4); })); } })); await w; Snap(5); int count = Directory.GetFiles(real, "*", SearchOption.AllDirectories).Length; log($"kuruldu: {count} dosya, exe {File.Exists(Path.Combine(real, Installer.ExeName))}, kaldirma araci {File.Exists(Path.Combine(real, Installer.UninstallExe))}");
        }

        private sealed class SidePanel : Panel
        {
            private readonly WizardForm _f; public int Current; private readonly Image _mark = Res("mark.png"); public SidePanel(WizardForm f) { _f = f; DoubleBuffered = true; }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit; using (var b = new LinearGradientBrush(ClientRectangle, Navy, Color.FromArgb(23, 96, 111), 65f)) g.FillRectangle(b, ClientRectangle); int S(float v) => _f.S(v); g.DrawImage(_mark, S(32), S(40), S(90), S(90) * _mark.Height / _mark.Width);
                using (var on = new Font("Segoe UI Semibold", 10.5f)) using (var off = new Font("Segoe UI", 10.5f)) for (int i = 0; i < _f.Steps.Length; i++) { int y = S(150 + i * 44); bool past = i < Current, now = i == Current; using (var b = new SolidBrush(now ? Color.White : past ? Color.FromArgb(155, 227, 191) : Color.FromArgb(70, 255, 255, 255))) g.FillEllipse(b, S(34), y + S(4), S(12), S(12)); using (var b = new SolidBrush(now ? Color.White : Color.FromArgb(now || past ? 220 : 150, 255, 255, 255))) g.DrawString(_f.Steps[i], now ? on : off, b, S(58), y); }
            }
        }
    }
}
