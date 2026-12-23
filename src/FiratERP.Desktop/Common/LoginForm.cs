using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using FiratERP.Core.Logic;
using FiratERP.Core.Models;

namespace FiratERP.Desktop.Common
{
    /// <summary>
    /// Yolcu ve personel için ortak giriş. Kimlik alanı yazarken tanınır; personel hesabında
    /// iki adımlı doğrulama adımı açılır. Başarılı girişte <see cref="SignedInUser"/> dolar.
    /// </summary>
    public class LoginForm : XtraForm
    {
        private readonly AuthService _auth;
        private readonly TextEdit _id;
        private readonly ButtonEdit _pw;
        private readonly LabelControl _hint, _caps;
        private readonly Panel _formStep, _otpStep;
        private readonly TextEdit[] _otp = new TextEdit[6];
        private readonly SimpleButton _submit;
        private readonly Timer _wait = new() { Interval = 800 };
        private LoginResult? _pending;

        public AppUser? SignedInUser { get; private set; }

        public LoginForm(AuthService auth)
        {
            _auth = auth;
            Text = "Fırat Hava Yolları — Giriş";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1240, 780);
            MinimumSize = new Size(1000, 680);
            FormBorderStyle = FormBorderStyle.Sizable;
            BackColor = Color.White;
            var icon = Theme.Asset("firat-mark.png");
            if (icon is Bitmap bmp) Icon = Icon.FromHandle(bmp.GetHicon());

            // ------------------------------------------------ sağ: rota vitrini
            var showcase = new RouteShowcase { Dock = DockStyle.Fill };

            // ------------------------------------------------ sol: form
            var left = new Panel { Dock = DockStyle.Left, Width = 560, BackColor = Color.White, Padding = new Padding(56, 36, 56, 28) };
            var logo = new PictureEdit { Image = Theme.Asset("firat-logo.png"), Size = new Size(170, 50), Location = new Point(56, 36), BorderStyle = BorderStyles.NoBorder, BackColor = Color.White };
            logo.Properties.SizeMode = PictureSizeMode.Zoom; logo.Properties.ShowMenu = false; logo.Properties.ReadOnly = true;
            left.Controls.Add(logo);

            _formStep = new Panel { Location = new Point(56, 150), Size = new Size(420, 520), BackColor = Color.White, Anchor = AnchorStyles.Left | AnchorStyles.Top };
            var badge = Ui.Chip("Tek hesap, tek giriş", Theme.Good); badge.Location = new Point(0, 0);
            var h1 = Ui.Label("Tekrar hoş geldiniz", 22f, FontStyle.Bold, Theme.Navy); h1.Location = new Point(0, 32);
            var p = Ui.Label("Yolcular, Fırat Miles üyeleri ve personel aynı ekrandan giriş yapar. Hesap türünüz yazarken otomatik tanınır.", 10f, FontStyle.Regular, Theme.Muted, wrap: true);
            p.Location = new Point(0, 84); p.Width = 410;

            var remembered = new SimpleButton { Text = "Okan K. olarak devam et   ·   Sicil 10482", Location = new Point(0, 132), Size = new Size(410, 46) };
            remembered.Appearance.Font = Theme.F(10f, FontStyle.Bold); remembered.Appearance.ForeColor = Theme.Navy;
            remembered.Click += (_, __) => { _id!.Text = "10482"; remembered.Visible = false; _pw!.Focus(); };

            var idLabel = Ui.Label("E-posta, Fırat Miles veya sicil numarası", 9.25f, FontStyle.Bold, Theme.Hex("#3A424B")); idLabel.Location = new Point(0, 194);
            _id = new TextEdit { Location = new Point(0, 216), Size = new Size(410, 40) };
            _id.Properties.AutoHeight = false; _id.Properties.Appearance.Font = Theme.F(11f);
            _id.Properties.NullValuePrompt = "ornek@eposta.com, FM123456 veya 10482";
            _hint = Ui.Label(AccountDetector.Hint(AccountKind.None), 9f, FontStyle.Regular, Theme.Subtle); _hint.Location = new Point(0, 262);
            _id.EditValueChanged += (_, __) => UpdateHint(false);

            var pwLabel = Ui.Label("Şifre", 9.25f, FontStyle.Bold, Theme.Hex("#3A424B")); pwLabel.Location = new Point(0, 292);
            var forgot = new HyperlinkLabelControl { Text = "<href>Şifremi unuttum</href>", Location = new Point(300, 292) };
            _pw = new ButtonEdit { Location = new Point(0, 314), Size = new Size(410, 40) };
            _pw.Properties.AutoHeight = false; _pw.Properties.Appearance.Font = Theme.F(11f);
            _pw.Properties.UseSystemPasswordChar = true;
            _pw.Properties.Buttons[0].Kind = ButtonPredefines.Glyph;
            _pw.Properties.Buttons[0].Caption = "Göster";
            _pw.ButtonClick += (_, __) => { _pw.Properties.UseSystemPasswordChar = !_pw.Properties.UseSystemPasswordChar; _pw.Properties.Buttons[0].Caption = _pw.Properties.UseSystemPasswordChar ? "Göster" : "Gizle"; };
            _pw.KeyUp += (_, __) => _caps!.Visible = IsKeyLocked(Keys.CapsLock);
            _pw.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) Submit(); };
            _caps = Ui.Label("Caps Lock açık", 9f, FontStyle.Bold, Theme.Warn.Fg); _caps.Location = new Point(0, 360); _caps.Visible = false;

            var keep = new CheckEdit { Text = "Bu cihazda oturumumu açık tut", Location = new Point(0, 384), Width = 300, Checked = true };
            _submit = new SimpleButton { Text = "Giriş yap  →", Location = new Point(0, 420), Size = new Size(410, 48) };
            _submit.Appearance.BackColor = Theme.Navy; _submit.Appearance.ForeColor = Color.White; _submit.Appearance.Font = Theme.F(11f, FontStyle.Bold);
            _submit.Click += (_, __) => Submit();

            var sms = new SimpleButton { Text = "Authenticator", Location = new Point(0, 482), Size = new Size(200, 38) };
            var sso = new SimpleButton { Text = "Kurumsal hesap", Location = new Point(210, 482), Size = new Size(200, 38) };
            sso.Click += (_, __) => { _id.Text = "10482"; _pw.Text = "sso"; Submit(); };

            _formStep.Controls.AddRange(new Control[] { badge, h1, p, remembered, idLabel, _id, _hint, pwLabel, forgot, _pw, _caps, keep, _submit, sms, sso });

            // ------------------------------------------------ iki adımlı doğrulama
            _otpStep = new Panel { Location = new Point(56, 150), Size = new Size(420, 480), BackColor = Color.White, Visible = false };
            var back = new SimpleButton { Text = "← Geri", Location = new Point(0, 0), Size = new Size(80, 30) };
            back.Click += (_, __) => ShowStep(false);
            var oh = Ui.Label("İki adımlı doğrulama", 20f, FontStyle.Bold, Theme.Navy); oh.Location = new Point(0, 52);
            var op = Ui.Label("Doğrulama uygulamanızdaki ya da •••• 47 ile biten telefonunuza gönderilen 6 haneli kodu girin.", 10f, FontStyle.Regular, Theme.Muted, wrap: true);
            op.Location = new Point(0, 96); op.Width = 410;
            _otpStep.Controls.AddRange(new Control[] { back, oh, op });
            for (int i = 0; i < 6; i++)
            {
                var t = new TextEdit { Location = new Point(i * 66, 160), Size = new Size(56, 62) };
                t.Properties.AutoHeight = false; t.Properties.MaxLength = 1;
                t.Properties.Appearance.Font = Theme.F(20f, FontStyle.Bold);
                t.Properties.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
                t.Properties.Mask.EditMask = "\\d"; t.Properties.Mask.MaskType = DevExpress.XtraEditors.Mask.MaskType.RegEx;
                int idx = i;
                t.EditValueChanged += (_, __) => { if (!string.IsNullOrEmpty(t.Text) && idx < 5) _otp[idx + 1].Focus(); };
                t.KeyDown += (s, e) => { if (e.KeyCode == Keys.Back && string.IsNullOrEmpty(t.Text) && idx > 0) _otp[idx - 1].Focus(); };
                _otp[i] = t; _otpStep.Controls.Add(t);
            }
            var trust = new CheckEdit { Text = "Bu cihaza 30 gün boyunca güven", Location = new Point(0, 240), Width = 300 };
            var verify = new SimpleButton { Text = "Doğrula ve devam et  →", Location = new Point(0, 282), Size = new Size(410, 48) };
            verify.Appearance.BackColor = Theme.Navy; verify.Appearance.ForeColor = Color.White; verify.Appearance.Font = Theme.F(11f, FontStyle.Bold);
            verify.Click += (_, __) => Verify();
            var resend = Ui.Label("Kod gelmedi mi? Yeniden gönder (0:42)", 9.25f, FontStyle.Regular, Theme.Muted); resend.Location = new Point(0, 346);
            _otpStep.Controls.AddRange(new Control[] { trust, verify, resend });

            var foot = Ui.Label("© 2026 Fırat Hava Yolları   ·   KVKK   ·   Çerezler   ·   Yardım", 8.5f, FontStyle.Regular, Theme.Subtle);
            foot.Dock = DockStyle.Bottom;
            left.Controls.AddRange(new Control[] { _formStep, _otpStep, foot });

            Controls.Add(showcase);
            Controls.Add(left);

            _wait.Tick += (_, __) => { _wait.Stop(); CompleteSignIn(); };
            AcceptButton = null;
        }

        private void UpdateHint(bool tried)
        {
            var kind = AccountDetector.Detect(_id.Text);
            if (tried && kind == AccountKind.None) { _hint.Text = "Devam etmek için kimlik bilginizi girin"; _hint.Appearance.ForeColor = Theme.Bad.Fg; return; }
            _hint.Text = AccountDetector.Hint(kind);
            _hint.Appearance.ForeColor = kind switch { AccountKind.Unknown => Theme.Warn.Fg, AccountKind.None => Theme.Subtle, AccountKind.Staff => Theme.Navy, _ => Theme.Hex("#0E565C") };
            _submit.Text = kind == AccountKind.Staff ? "Devam et  →" : "Giriş yap  →";
        }

        private void Submit()
        {
            var result = _auth.SignIn(_id.Text, _pw.Text);
            if (!result.Success)
            {
                UpdateHint(true);
                if (result.Error != null && AccountDetector.Detect(_id.Text) is AccountKind.Email or AccountKind.Miles or AccountKind.Staff)
                    XtraMessageBox.Show(this, result.Error, "Giriş", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            _pending = result;
            _submit.Enabled = false; _submit.Text = "Kontrol ediliyor…";
            _wait.Start();
        }

        private void CompleteSignIn()
        {
            _submit.Enabled = true; UpdateHint(false);
            if (_pending == null) return;
            if (_pending.NeedsTwoFactor) { ShowStep(true); _otp[0].Focus(); return; }
            Finish(_pending.User!);
        }

        private void Verify()
        {
            var code = string.Concat(Array.ConvertAll(_otp, t => t.Text));
            if (!_auth.VerifyTwoFactor(code)) { XtraMessageBox.Show(this, _auth.NeedsEnrollment ? "Bu hesap henüz Microsoft Authenticator ile eşleştirilmedi. Kurulum için uygulamayı normal giriş ekranıyla açın." : "Microsoft Authenticator uygulamasındaki 6 haneli kodu girin.", "Doğrulama"); return; }
            Finish(_pending!.User!);
        }

        private void Finish(AppUser user) { SignedInUser = user; DialogResult = DialogResult.OK; Close(); }

        private void ShowStep(bool otp) { _formStep.Visible = !otp; _otpStep.Visible = otp; }

        /// <summary>Sağdaki rota vitrini: 7 sn'de bir değişen rotalar, yumuşak geçiş, yakınlaşma ve ilerleme çubukları.</summary>
        private sealed class RouteShowcase : Control
        {
            private readonly (string Name, string Route, string Tag, string Desc, string Time, Color Top, Color Bottom)[] _slides =
            {
                ("Van Gölü", "İSTANBUL  ✈  VAN", "★ Haftanın rotası", "Akdamar Adası, gölün eşsiz mavisi ve meşhur Van kahvaltısıyla doğunun incisi.", "Direkt uçuş · yaklaşık 2 sa 10 dk", Theme.Hex("#5FB8BC"), Theme.Hex("#10283F")),
                ("Kapadokya", "İSTANBUL  ✈  NEVŞEHİR", "En çok tercih edilen", "Peri bacaları, yeraltı şehirleri ve gün doğumunda gökyüzünü dolduran balonlar.", "Direkt uçuş · yaklaşık 1 sa 20 dk", Theme.Hex("#F2C68F"), Theme.Hex("#5A3A38")),
                ("Nemrut Dağı", "İSTANBUL  ✈  ADIYAMAN", "Fırat'ın kıyısından", "Dev heykellerin arasında, Fırat vadisine bakan unutulmaz bir gün batımı.", "Direkt uçuş · yaklaşık 1 sa 50 dk", Theme.Hex("#F4C891"), Theme.Hex("#3B2A33")),
                ("Uzungöl", "İSTANBUL  ✈  TRABZON", "Karadeniz'in yeşili", "Yemyeşil yamaçlarla çevrili göl, ahşap yayla evleri ve sisli sabahlar.", "Direkt uçuş · yaklaşık 1 sa 45 dk", Theme.Hex("#8FD6A8"), Theme.Hex("#10283F")),
            };
            private readonly Timer _tick = new() { Interval = 33 };
            private int _index, _prev = -1;
            private double _elapsed, _fade = 1;
            private const double SlideMs = 7000;
            private readonly Image? _mark = Theme.Asset("firat-mark-white.png");

            public RouteShowcase()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                _tick.Tick += (_, __) =>
                {
                    _elapsed += _tick.Interval; _fade = Math.Min(1, _fade + 0.04);
                    if (_elapsed >= SlideMs) Go((_index + 1) % _slides.Length);
                    Invalidate();
                };
                _tick.Start();
            }

            private void Go(int i) { _prev = _index; _index = i; _elapsed = 0; _fade = 0; }

            protected override void OnMouseClick(MouseEventArgs e)
            {
                base.OnMouseClick(e);
                var w = (Width - 60 - 3 * 14) / 4;
                if (e.Y > Height - 60) { int i = (e.X - 30) / (w + 14); if (i >= 0 && i < 4) Go(i); }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Color.White);
                var frame = new RectangleF(14, 14, Width - 28, Height - 28);
                using var clip = Theme.RoundRect(frame, 26);
                g.SetClip(clip);
                if (_prev >= 0 && _fade < 1) DrawSlide(g, frame, _slides[_prev], 1, 0);
                DrawSlide(g, frame, _slides[_index], _fade, _elapsed / SlideMs);
                g.ResetClip();

                // üst bar
                if (_mark != null) g.DrawImage(_mark, frame.X + 26, frame.Y + 24, 40, 25);
                using var small = Theme.F(9f, FontStyle.Bold);
                TextRenderer.DrawText(g, "KEŞFET", small, new Point((int)frame.X + 74, (int)frame.Y + 28), Color.White);
                TextRenderer.DrawText(g, $"0{_index + 1} / 04", small, new Point((int)frame.Right - 80, (int)frame.Y + 28), Color.White);

                // ilerleme sekmeleri
                int tabW = (int)((frame.Width - 60 - 3 * 14) / 4);
                for (int i = 0; i < 4; i++)
                {
                    float x = frame.X + 30 + i * (tabW + 14), y = frame.Bottom - 48;
                    using var track = new SolidBrush(Color.FromArgb(80, 255, 255, 255)); g.FillRectangle(track, x, y, tabW, 3);
                    if (i == _index) using (var fill = new SolidBrush(Color.White)) g.FillRectangle(fill, x, y, (float)(tabW * Math.Min(1, _elapsed / SlideMs)), 3);
                    using var tf = Theme.F(9.5f, FontStyle.Bold);
                    TextRenderer.DrawText(g, $"0{i + 1}  {_slides[i].Name}", tf, new Point((int)x, (int)y + 10), Color.FromArgb(i == _index ? 255 : 160, 255, 255, 255));
                }
            }

            private void DrawSlide(Graphics g, RectangleF f, (string Name, string Route, string Tag, string Desc, string Time, Color Top, Color Bottom) s, double alpha, double progress)
            {
                int a = (int)(255 * alpha);
                // yavaş yakınlaşma (Ken Burns) etkisi
                float zoom = 1f + (float)(0.08 * progress);
                var zr = new RectangleF(f.X - f.Width * (zoom - 1) / 2, f.Y - f.Height * (zoom - 1) / 2, f.Width * zoom, f.Height * zoom);
                using (var bg = new LinearGradientBrush(zr, Color.FromArgb(a, s.Top), Color.FromArgb(a, s.Bottom), 70f)) g.FillRectangle(bg, zr);
                // ufuk ve sırtlar
                using (var ridge = new SolidBrush(Color.FromArgb((int)(a * 0.35), 16, 40, 63)))
                    g.FillPolygon(ridge, new[] { new PointF(zr.X, zr.Bottom * 0.72f), new PointF(zr.X + zr.Width * .2f, zr.Bottom * .64f), new PointF(zr.X + zr.Width * .45f, zr.Bottom * .70f), new PointF(zr.X + zr.Width * .7f, zr.Bottom * .6f), new PointF(zr.Right, zr.Bottom * .68f), new PointF(zr.Right, zr.Bottom), new PointF(zr.X, zr.Bottom) });
                using (var shade = new LinearGradientBrush(f, Color.FromArgb(0, 8, 22, 38), Color.FromArgb((int)(a * 0.85), 8, 22, 38), 90f)) g.FillRectangle(shade, f);

                int x = (int)f.X + 36, y = (int)(f.Bottom - 330);
                using var tagF = Theme.F(9.5f, FontStyle.Bold); using var routeF = Theme.F(10f, FontStyle.Bold);
                using var nameF = Theme.F(42f, FontStyle.Bold); using var descF = Theme.F(11.5f); using var timeF = Theme.F(10f);
                var tagW = TextRenderer.MeasureText(s.Tag, tagF).Width + 28;
                using (var tp = Theme.RoundRect(new RectangleF(x, y, tagW, 30), 15)) using (var tb = new SolidBrush(Color.FromArgb((int)(a * 0.2), 255, 255, 255))) g.FillPath(tb, tp);
                TextRenderer.DrawText(g, s.Tag, tagF, new Rectangle(x, y, tagW, 30), Color.FromArgb(a, Color.White), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(g, s.Route, routeF, new Point(x, y + 44), Color.FromArgb((int)(a * .85), Color.White));
                TextRenderer.DrawText(g, s.Name, nameF, new Point(x - 6, y + 66), Color.FromArgb(a, Color.White));
                TextRenderer.DrawText(g, s.Desc, descF, new Rectangle(x, y + 140, (int)f.Width - 120, 48), Color.FromArgb((int)(a * .88), Color.White), TextFormatFlags.WordBreak);
                using (var bp = Theme.RoundRect(new RectangleF(x, y + 200, 172, 44), 22)) using (var bb = new SolidBrush(Color.FromArgb(a, Color.White))) g.FillPath(bb, bp);
                TextRenderer.DrawText(g, "Uçuşları keşfet  →", Theme.F(10.5f, FontStyle.Bold), new Rectangle(x, y + 200, 172, 44), Color.FromArgb(a, Theme.Navy), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(g, s.Time, timeF, new Point(x + 190, y + 212), Color.FromArgb((int)(a * .85), Color.White));
            }

            protected override void Dispose(bool disposing) { if (disposing) _tick.Dispose(); base.Dispose(disposing); }
        }
    }
}
