using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using DevExpress.XtraPrinting.BarCode;
using FiratERP.Core.Logic;

namespace FiratERP.Desktop.Design
{
    /// <summary>Personel için iki adımlı doğrulama: Microsoft Authenticator eşleştirme, kod girişi ve kurtarma kodları.</summary>
    public partial class LoginWindow
    {
        private readonly PgView _tfa = new() { Visible = false }; private readonly Dictionary<string, string> _tv = new();
        private string _tfaMode = "code", _tfaError = ""; private Bitmap? _qr; private string _qrText = ""; private IReadOnlyList<string> _codes = Array.Empty<string>(); private bool _codesSaved, _busyCode; private CountdownView? _ring;

        private void InitTfa() { Stage.Controls.Add(_tfa); _tfa.InputEnter += (_, _) => BeginInvoke(new Action(SubmitCode)); }
        private void OpenTfa() { _tfaMode = _auth.NeedsEnrollment ? "setup" : "code"; _tfaError = ""; _codesSaved = false; _tv.Clear(); _form.Visible = false; _tfa.Visible = true; RenderTfa(); _tfa.Field("code").E?.Focus(); }
        private void CloseTfa() { _tfa.Visible = false; _tv.Clear(); _ring?.Dispose(); _ring = null; _form.Visible = true; if (PasswordEditor() is { } pw) { pw.Text = ""; pw.Focus(); } }
        private void Mode(string m) { _tfaMode = m; _tfaError = ""; _tv.Clear(); RenderTfa(); _tfa.Field("code").E?.Focus(); }

        private void SubmitCode()
        {
            if (!_tfa.Visible || _busyCode || _tfaMode == "codes") return; _busyCode = true;
            try
            {
                var code = (_tfa.Field("code").E?.Text ?? "").Trim(); bool six = code.Count(char.IsDigit) == 6; if (_tfaMode != "recovery" && !six) { _tfaError = "Uygulamadaki 6 haneyi eksiksiz yazın."; Again(); return; }
                if (_tfaMode == "setup") { var c = _auth.ConfirmEnrollment(code); if (c != null) { _codes = c; Mode("codes"); return; } }
                else if (_auth.VerifyTwoFactor(code)) { _tfa.Visible = false; _ring?.Dispose(); _ring = null; Finish(_pending!.User!); return; }
                if (_auth.CodeLocked) { CloseTfa(); Dlg.Info(this, "Doğrulama durduruldu", $"{AuthService.MaxCodeAttempts} kez hatalı kod girildi. Şifrenizle yeniden giriş yapın."); return; }
                _tfaError = _tfaMode == "recovery" ? "Kurtarma kodu geçersiz veya daha önce kullanılmış." : "Kod doğru değil veya süresi doldu. Uygulamadaki yeni kodu yazın."; Again();
            }
            finally { _busyCode = false; }
        }
        private void Again() { _tv.Clear(); if (_tfa.Field("code").E is { } e) e.Text = ""; RenderTfa(); _tfa.Field("code").E?.Focus(); }

        // ------------------------------------------------------------------ görünüm
        private void RenderTfa()
        {
            _tfa.Harvest(_tv); if (_ring != null) { _tfa.Controls.Remove(_ring); _ring.Dispose(); _ring = null; } float H = Math.Max(860, Stage.ClientSize.Height / Zoom), o = Math.Max(0, (Stage.ClientSize.Height / Zoom - 900) / 2); var p = new Pg(_show.Left / Zoom, Zoom, _tv);
            if (Pg.FromFile(Path.Combine("Assets", "firat-logo.png")) is { } logo) p.Img(logo, JX, o + 29, 154, 44); if (_tfaMode != "codes") { const string bk = "Girişe dön"; p.Ico("back", JX + JW - p.Measure(bk, 13.5f, true) - 24, o + 42, 17, Pg.Teal); p.Link(bk, JX + JW, o + 41, CloseTfa, true); }
            float y = o + 118, ring = 0; if (_tfaMode == "setup") TfaSetup(p, y); else if (_tfaMode == "codes") TfaCodes(p, y); else ring = TfaCode(p, y + 40);
            p.T("© 2026 Fırat Hava Yolları", JX, o + 836, 12.5f, Pg.Mute); _tfa.Bounds = new Rectangle(0, 0, _show.Left, Stage.ClientSize.Height); _tfa.Render(p, H, Pg.White); _tfa.Location = Point.Empty; _show.BringToFront();
            if (ring > 0) { _ring = new CountdownView { Bounds = new Rectangle(S(JX), S(ring), S(JW), S(34)) }; _tfa.Controls.Add(_ring); _ring.BringToFront(); }
            if (_tfa.Field("code").E is TextEdit e) { e.Properties.MaxLength = _tfaMode == "recovery" ? 9 : 7; if (_tfaMode != "recovery") e.EditValueChanged += (_, _) => { if (e.Text.Count(char.IsDigit) == 6 && !_busyCode) BeginInvoke(new Action(() => { if (!e.IsDisposed && e.Text.Count(char.IsDigit) == 6) SubmitCode(); })); }; }
        }
        private float CodeBox(Pg p, string label, string hint, float y)
        {
            bool bad = _tfaError != ""; p.Box(JX, y, JW, 66, Pg.White, 12, bad ? Pg.Red : "#D5DBE1"); p.Ico("key", JX + 16, y + 22, 22, bad ? Pg.Red : Pg.Teal); p.T(label, JX + 52, y + 9, 11.5f, bad ? Pg.Red : Pg.Mute); p.In("code", JX + 52, y + 27, JW - 70, 30, hint, "", 21); y += 72; if (bad) y += p.Wrap(_tfaError, JX + 2, y, JW, 12.5f, Pg.Red) + 6; return y;
        }
        private void Head(Pg p, string badge, string title, string sub, ref float y) { float bw = p.Measure(badge, 12.5f, true) + 48; p.Box(JX, y, bw, 28, Pg.TealSoft, 14); p.Ico("shield", JX + 12, y + 6, 16, Pg.Teal); p.T(badge, JX + 34, y + 5.5f, 12.5f, "#0E565C", true); y += 42; p.T(title, JX, y, 28, Pg.Navy, true); y += 44; y += p.Wrap(sub, JX, y, JW, 14.5f, Pg.Soft) + 18; }

        private void TfaSetup(Pg p, float y)
        {
            var (secret, uri) = _auth.BeginEnrollment(); if (_qrText != uri) { _qr?.Dispose(); _qr = Qr(uri); _qrText = uri; }
            Head(p, "Microsoft Authenticator", "Telefonunuzu bağlayın", "Kurulum bir kez yapılır. Sonraki girişlerde yalnızca uygulamadaki kodu yazarsınız.", ref y);
            void Step(int n, string t, string s) { p.Box(JX, y, 26, 26, Pg.Navy, 13); p.T(n.ToString(), JX, y + 4, 13, Pg.White, true, 26, 1); p.T(t, JX + 38, y - 1, 14.5f, Pg.Navy, true); y += 19 + p.Wrap(s, JX + 38, y + 19, JW - 38, 13, Pg.Soft) + 12; }
            Step(1, "Uygulamayı kurun", "App Store veya Google Play'den Microsoft Authenticator'ı indirin."); Step(2, "Hesap ekleyin", "Sağ üstteki + düğmesine, sonra “Diğer hesap” seçeneğine dokunun ve kodu okutun.");
            p.Box(JX, y, 176, 176, Pg.White, 14, "#D5DBE1"); p.Img(_qr, JX + 12, y + 12, 152, 152); float kx = JX + 194; p.T("Kodu okutamıyor musunuz?", kx, y + 4, 13, Pg.Navy, true, JW - 194); p.Wrap("Uygulamaya bu anahtarı elle yazın:", kx, y + 26, JW - 194, 12.5f, Pg.Soft);
            var g = Enumerable.Range(0, 8).Select(i => secret.Substring(i * 4, 4)).ToArray(); for (int i = 0; i < 4; i++) p.T(g[i * 2] + " " + g[i * 2 + 1], kx, y + 72 + i * 19, 13.5f, Pg.Ink, true); p.Link("Anahtarı kopyala", kx, y + 154, () => { try { Clipboard.SetText(secret); Notify("Kopyalandı", "Kurulum anahtarı panoya alındı."); } catch { } }, false, 13); y += 192;
            Step(3, "Kodu doğrulayın", "Uygulamada görünen 6 haneli kodu yazın."); y = CodeBox(p, "Doğrulama kodu", "000000", y); p.Btn("Doğrula ve etkinleştir", JX, y + 4, SubmitCode, true, "check", 48, JW);
        }
        private float TfaCode(Pg p, float y)
        {
            bool rec = _tfaMode == "recovery"; Head(p, "İki adımlı doğrulama", rec ? "Kurtarma kodunu girin" : "Kodunuzu girin", rec ? "Kurulumda verilen kodlardan birini yazın. Her kod yalnızca bir kez kullanılır." : $"Telefonunuzda Microsoft Authenticator'ı açın ve “{AuthService.Issuer}” hesabının altındaki 6 haneli kodu yazın.", ref y);
            var u = _pending?.User; if (u != null) { p.Box(JX, y, JW, 58, "#F5F8FA", 12); p.Img(p.Gradient(36, 36, 18, "#1B9097", "#12405C", 45), JX + 12, y + 11, 36, 36); p.T(u.Initials, JX + 12, y + 19.5f, 13, Pg.White, true, 36, 1); p.T(u.FullName, JX + 60, y + 10, 14.5f, Pg.Navy, true, JW - 76); p.T($"Sicil {u.Id} · {u.RoleTitle}", JX + 60, y + 31, 12.5f, Pg.Mute, false, JW - 76); y += 74; }
            y = CodeBox(p, rec ? "Kurtarma kodu" : "Doğrulama kodu", rec ? "XXXX-XXXX" : "000000", y); float ring = 0; if (!rec) { ring = y; y += 44; } else y += 6; p.Btn("Doğrula", JX, y, SubmitCode, true, null, 50, JW); y += 68;
            p.Link(rec ? "Uygulamadaki kodu kullan" : "Telefonum yanımda değil", JX, y, () => Mode(rec ? "code" : "recovery"), false, 14); y += 40; if (!_auth.StrictMode) p.Note("Örnek veri modu: 6 haneli her kod kabul edilir.", JX, y, JW, true); else p.Note("Kodunuzu kimseyle paylaşmayın. Fırat Hava Yolları sizden telefonla veya e-postayla kod istemez.", JX, y, JW, false, "shield"); return ring;
        }
        private void TfaCodes(Pg p, float y)
        {
            Head(p, "Authenticator etkin", "Kurtarma kodlarınız", "Telefonunuza ulaşamazsanız bu kodlarla giriş yaparsınız. Her biri bir kez geçerlidir ve bir daha gösterilmez.", ref y); p.Box(JX, y, JW, 196, "#F5F8FA", 14, "#D5DBE1");
            for (int i = 0; i < _codes.Count; i++) { float cx = JX + 22 + i % 2 * 176, cy = y + 20 + i / 2 * 42; p.T($"{i + 1}.", cx, cy + 3, 12.5f, Pg.Mute); p.T(_codes[i], cx + 24, cy, 17, Pg.Navy, true); } y += 212;
            string All() => "Fırat Hava Yolları ERP kurtarma kodları\r\nKullanıcı: " + _pending?.User?.Id + "\r\nOluşturma: " + DateTime.Now.ToString("dd.MM.yyyy HH:mm") + "\r\n\r\n" + string.Join("\r\n", _codes);
            float half = (JW - 12) / 2; p.Btn("Kopyala", JX, y, () => { try { Clipboard.SetText(All()); Notify("Kopyalandı", "Kurtarma kodları panoya alındı."); } catch { } }, false, "list", 42, half); p.Btn("Dosyaya kaydet", JX + half + 12, y, () => { var f = Dlg.SaveAs(this, "Metin dosyası (*.txt)|*.txt", "Firat ERP kurtarma kodlari.txt"); if (f != null) File.WriteAllText(f, All()); }, false, "print", 42, half); y += 64;
            p.Check(JX, y, _codesSaved, "Kodları güvenli bir yere kaydettim.", () => { _codesSaved = !_codesSaved; RenderTfa(); }, JW); y += 44; p.Btn("Yönetime geç", JX, y, () => { _tfa.Visible = false; Finish(_pending!.User!); }, true, null, 50, JW, _codesSaved);
        }

        private static Bitmap Qr(string text)
        {
            using var c = new BarCodeControl { Symbology = new QRCodeGenerator { CompactionMode = QRCodeCompactionMode.Byte, ErrorCorrectionLevel = QRCodeErrorCorrectionLevel.M, Version = QRCodeVersion.AutoVersion }, ShowText = false, AutoModule = true, Text = text, BackColor = Color.White, ForeColor = Color.Black, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Padding = new Padding(0), Size = new Size(456, 456) };
            c.CreateControl(); var b = new Bitmap(c.Width, c.Height); c.DrawToBitmap(b, new Rectangle(Point.Empty, c.Size)); return b;
        }

        /// <summary>Otomatik test: eşleştirme, kurtarma kodu, hatalı kod ve kodla giriş.</summary>
        internal void TestTfa(Action<string> snap)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception(what); } var r = _auth.SignIn("10482", "x"); _pending = r; OpenTfa(); Must(_tfaMode == "setup", "eşleştirme ekranı açılmadı"); snap("kurulum"); var secret = _auth.BeginEnrollment().Secret; string Now() => Totp.Code(Totp.FromBase32(secret), Totp.StepOf(DateTime.UtcNow));
            Must(_auth.ConfirmEnrollment(Now() == "000000" ? "111111" : "000000") == null, "yanlış kodla eşleşti"); var used = Now(); _tfa.Field("code").E!.Text = used; Application.DoEvents(); SubmitCode(); Must(_tfaMode == "codes" && _codes.Count == 8, "eşleştirme tamamlanmadı"); snap("kurtarma"); var rec = _codes[0]; CloseTfa();
            _pending = _auth.SignIn("10482", "x"); OpenTfa(); Must(_tfaMode == "code", "ikinci girişte yeniden kurulum istendi"); snap("kod"); Must(!_auth.VerifyTwoFactor(used), "kullanılmış kod yeniden kabul edildi"); Must(_auth.VerifyTwoFactor(rec) && !_auth.VerifyTwoFactor(rec), "kurtarma kodu tek kullanımlık değil"); Must(_auth.VerifyTwoFactor(Totp.Code(Totp.FromBase32(secret), Totp.StepOf(DateTime.UtcNow) + 1)), "geçerli kod reddedildi");
            _tfaError = "Kod doğru değil veya süresi doldu. Uygulamadaki yeni kodu yazın."; RenderTfa(); snap("hata"); CloseTfa();
        }

        /// <summary>Kodun yenilenmesine kalan süre.</summary>
        private sealed class CountdownView : Control
        {
            private readonly System.Windows.Forms.Timer _t = new() { Interval = 500 };
            public CountdownView() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); _t.Tick += (_, _) => Invalidate(); _t.Start(); }
            protected override void Dispose(bool d) { if (d) _t.Dispose(); base.Dispose(d); }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit; g.Clear(Color.White); float k = Width / JW; g.ScaleTransform(k, k); int left = Totp.SecondsLeft(DateTime.UtcNow); var c = Pg.Hex(left <= 5 ? Pg.Red : Pg.Teal);
                using var bg = new Pen(Pg.Hex("#E1E7EB"), 3); using var fg = new Pen(c, 3) { StartCap = LineCap.Round, EndCap = LineCap.Round }; g.DrawEllipse(bg, 4, 6, 20, 20); g.DrawArc(fg, 4, 6, 20, 20, -90, 360f * left / Totp.StepSeconds); using var f = new Font("Segoe UI", 13, GraphicsUnit.Pixel); using var b = new SolidBrush(Pg.Hex(Pg.Soft)); g.DrawString($"Kod {left} saniye sonra yenilenir", f, b, 34, 7);
            }
        }
    }
}
