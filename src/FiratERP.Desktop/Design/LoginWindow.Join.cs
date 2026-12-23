using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using FiratERP.Core.Models;
using FiratERP.Core.Services;
using FiratERP.Desktop.Data;

namespace FiratERP.Desktop.Design
{
    /// <summary>Hesap oluşturma: giriş ekranının içinde üç adım (bilgiler, şifre, üyelik kartı).</summary>
    public partial class LoginWindow
    {
        private readonly PgView _join = new() { Visible = false };
        private readonly Dictionary<string, string> _j = new();
        private int _jStep; private bool _jErr, _jTerms, _jMail, _jShow; private string _jTaken = ""; private AppUser? _jUser; private StrengthView? _strength;
        private const float JX = 83, JW = 370;
        private static DbErpDataService? JoinDb => ServiceLocator.Data as DbErpDataService;

        private void InitJoin() { Stage.Controls.Add(_join); _join.InputEnter += (_, _) => BeginInvoke(new Action(JoinNext)); }
        private void OpenJoin()
        {
            if (JoinDb == null) { Dlg.Info(this, "Üyelik", "Veritabanına bağlanılamadı."); return; }
            _j.Clear(); _jStep = 0; _jErr = _jTerms = _jMail = _jShow = false; _jTaken = ""; _jUser = null; _form.Visible = false; _join.Visible = true; RenderJoin(); _join.Field("first").E?.Focus();
        }
        private void CloseJoin() { _join.Harvest(_j); var mail = _jUser?.Id; ClearSecrets(); _join.Visible = false; _form.Visible = true; if (mail != null) SetIdentity(mail); IdentityEditor()?.Focus(); }
        private void JoinBack() { if (_jStep == 1) { _join.Harvest(_j); _jStep = 0; _jErr = false; RenderJoin(false); } else CloseJoin(); }
        private void ClearSecrets() { _j.Remove("pw"); _j.Remove("pw2"); }
        private string J(string k) => (_j.GetValueOrDefault(k) ?? "").Trim();

        // ------------------------------------------------------------------ kurallar
        private static bool PersonOk(string s) => s.Length >= 2 && s.All(c => char.IsLetter(c) || c is ' ' or '-' or '\'');
        private static bool MailOk(string s) => Regex.IsMatch(s, @"^[^@\s]+@[^@\s]+\.[^@\s.]{2,}$");
        /// <summary>Cep numarasını 5xxxxxxxxx biçimine indirger; geçersizse null.</summary>
        private static string? Mobile(string s) { var d = new string(s.Where(char.IsDigit).ToArray()); if (d.StartsWith("90") && d.Length == 12) d = d[2..]; else if (d.StartsWith("0") && d.Length == 11) d = d[1..]; return d.Length == 10 && d[0] == '5' ? d : null; }
        internal static (string Text, bool Ok)[] PasswordRules(string p) => new[] { ("En az 8 karakter", p.Length >= 8), ("Büyük ve küçük harf", p.Any(char.IsUpper) && p.Any(char.IsLower)), ("En az bir rakam", p.Any(char.IsDigit)) };
        private static string Proper(string s) => string.Join(" ", s.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => char.ToUpper(w[0], Pg.Tr) + w[1..].ToLower(Pg.Tr)));

        private void JoinNext()
        {
            if (!_join.Visible) return; _join.Harvest(_j);
            if (_jStep == 0)
            {
                var mail = J("mail").ToLowerInvariant(); if (JoinDb!.Users.Any(u => u.Id.Equals(mail, StringComparison.OrdinalIgnoreCase))) _jTaken = mail;
                _jErr = !(PersonOk(J("first")) && PersonOk(J("last")) && MailOk(mail) && mail != _jTaken && (J("phone") == "" || Mobile(J("phone")) != null)); if (!_jErr) _jStep = 1; RenderJoin(false); if (!_jErr) _join.Field("pw").E?.Focus();
            }
            else if (_jStep == 1)
            {
                var pw = _j.GetValueOrDefault("pw") ?? ""; _jErr = !(PasswordRules(pw).All(r => r.Ok) && pw == (_j.GetValueOrDefault("pw2") ?? "") && _jTerms); if (_jErr) { RenderJoin(false); return; }
                try { _jUser = CreateMember(pw); } catch (Exception ex) { Dlg.Info(this, "Hesap oluşturulamadı", ex.Message); return; }
                _jStep = 2; RenderJoin(false);
            }
            else EnterApp();
        }

        private AppUser CreateMember(string password)
        {
            var db = JoinDb!; string no; do no = "FM" + System.Security.Cryptography.RandomNumberGenerator.GetInt32(100000, 1000000); while (db.Users.Any(u => u.MilesNumber == no)); string first = Proper(J("first")), last = Proper(J("last")), id = J("mail").ToLowerInvariant();
            var user = new AppUser { Id = id, FullName = first + " " + last, Initials = $"{first[0]}{last[0]}".ToUpper(Pg.Tr), Role = UserRole.Passenger, RoleTitle = "Fırat Miles Classic", MilesNumber = no, MilesTier = "Classic", Phone = Mobile(J("phone")) is { } m ? "+90" + m : null, TermsAcceptedAt = DateTime.Now, MarketingConsent = _jMail };
            db.Insert(user); db.SetPassword(id, password); return user;
        }
        private void EnterApp() { if (_jUser == null) return; var r = _auth.SignIn(_jUser.Id, _j.GetValueOrDefault("pw") ?? ""); ClearSecrets(); if (r.Success) Finish(r.User!); else CloseJoin(); }

        // ------------------------------------------------------------------ görünüm
        private void RenderJoin(bool harvest = true)
        {
            if (harvest) _join.Harvest(_j); if (_strength != null) { _join.Controls.Remove(_strength); _strength.Dispose(); _strength = null; }
            float H = Math.Max(860, Stage.ClientSize.Height / Zoom), o = Math.Max(0, (Stage.ClientSize.Height / Zoom - 900) / 2); var p = new Pg(_show.Left / Zoom, Zoom, _j);
            if (Pg.FromFile(System.IO.Path.Combine("Assets", "firat-logo.png")) is { } logo) p.Img(logo, JX, o + 29, 154, 44); if (_jStep < 2) { var bk = _jStep == 0 ? "Girişe dön" : "Önceki adım"; p.Ico("back", JX + JW - p.Measure(bk, 13.5f, true) - 24, o + 42, 17, Pg.Teal); p.Link(bk, JX + JW, o + 41, JoinBack, true); }
            // adım göstergesi
            float sw = (JW - 20) / 3; var names = new[] { "Bilgileriniz", "Şifreniz", "Üyeliğiniz" }; for (int i = 0; i < 3; i++) { float sx = JX + i * (sw + 10); p.Box(sx, o + 118, sw, 4, i <= _jStep ? Pg.Teal : "#E1E7EB", 2); p.T($"{i + 1}. {names[i]}", sx, o + 130, 12.5f, i == _jStep ? Pg.Navy : Pg.Mute, i == _jStep); }
            float y = o + 178; if (_jStep == 0) JoinInfo(p, y); else if (_jStep == 1) JoinPassword(p, y); else JoinDone(p, y);
            p.T("© 2026 Fırat Hava Yolları", JX, o + 836, 12.5f, Pg.Mute); _join.Bounds = new Rectangle(0, 0, _show.Left, Stage.ClientSize.Height); _join.Render(p, H, Pg.White); _join.Location = Point.Empty; _show.BringToFront();
            if (_jStep == 0) { Limit("first", 40); Limit("last", 40); Limit("mail", 120); Limit("phone", 20); if (_join.Field("phone").E is { } ph) ph.Leave += (_, _) => { if (Mobile(ph.Text) is { } m) ph.Text = $"0{m[..3]} {m[3..6]} {m[6..8]} {m[8..]}"; }; }
            if (_jStep == 1)
            {
                _strength = new StrengthView { Bounds = new Rectangle(S(JX), S(_strengthY), S(JW), S(98)) }; _join.Controls.Add(_strength); _strength.BringToFront(); foreach (var k in new[] { "pw", "pw2" }) { Limit(k, 64); if (_join.Field(k).E is TextEdit te) te.Properties.UseSystemPasswordChar = !_jShow; }
                void Show() { if (_strength is { IsDisposed: false } v) { v.Value = _join.Field("pw").E?.Text ?? ""; v.Invalidate(); } } if (_join.Field("pw").E is { } e) e.EditValueChanged += (_, _) => Show(); Show();
            }
        }
        private float _strengthY;
        private void Limit(string k, int n) { if (_join.Field(k).E is TextEdit t) t.Properties.MaxLength = n; }
        private void Title(Pg p, string title, string sub, float y) { p.T(title, JX, y, 29, Pg.Navy, true); p.Wrap(sub, JX, y + 46, JW, 14.5f, Pg.Soft); }
        private float Err(Pg p, bool bad, string text, float y) { if (!bad) return 0; p.T(text, JX + 2, y, 12.5f, Pg.Red, false, JW); return 20; }

        private void JoinInfo(Pg p, float y)
        {
            Title(p, "Hesabınızı oluşturun", "Fırat Miles üyeliği ücretsizdir. Uçtukça mil kazanın, tüm yolculuklarınızı tek yerden yönetin.", y); y += 112; float half = (JW - 12) / 2; bool f = _jErr && !PersonOk(J("first")), l = _jErr && !PersonOk(J("last"));
            p.Input("Ad", "first", JX, y, half, "Adınız", "", false, null, f); p.Input("Soyad", "last", JX + half + 12, y, half, "Soyadınız", "", false, null, l); y += 62 + Err(p, f || l, "Adınızı ve soyadınızı kimliğinizdeki gibi yazın.", y + 60) + 6;
            var mail = J("mail").ToLowerInvariant(); bool taken = _jErr && mail != "" && mail == _jTaken, bad = _jErr && !MailOk(mail) || taken; p.Input("E-posta", "mail", JX, y, JW, "ornek@eposta.com", "", false, "mail", bad); y += 62 + Err(p, bad, taken ? "Bu e-posta zaten kayıtlı. Giriş yapabilirsiniz." : "Geçerli bir e-posta adresi yazın.", y + 60) + 6;
            bool ph = _jErr && J("phone") != "" && Mobile(J("phone")) == null; p.Input("Cep telefonu (isteğe bağlı)", "phone", JX, y, JW, "05xx xxx xx xx", "", false, "phone", ph); y += 62 + Err(p, ph, "Numarayı 05xx xxx xx xx biçiminde yazın.", y + 60) + 14;
            p.Btn("Devam et", JX, y, JoinNext, true, null, 50, JW); y += 66; float tw = p.T("Zaten üye misiniz?", JX, y, 14, Pg.Soft); p.Link("Giriş yapın", JX + tw + 8, y, CloseJoin, false, 14); y += 44;
            p.HLine(JX, y, JW); y += 20; foreach (var (ic, t) in new[] { ("star", "Her uçuşta mil kazanın, biletlerinizde kullanın"), ("ticket", "Check-in ve biniş kartı tek ekranda"), ("seat", "Koltuk ve ek bagaj seçimi birkaç tıkla") }) { p.Ico(ic, JX, y, 18, Pg.Teal); p.T(t, JX + 30, y, 13.5f, Pg.Soft); y += 29; }
        }

        private void JoinPassword(Pg p, float y)
        {
            Title(p, "Şifrenizi belirleyin", $"{J("mail").ToLowerInvariant()} adresiyle giriş yaparken bu şifreyi kullanacaksınız.", y); y += 112; string a = _j.GetValueOrDefault("pw") ?? "", b = _j.GetValueOrDefault("pw2") ?? ""; bool weak = _jErr && !PasswordRules(a).All(r => r.Ok), diff = _jErr && !weak && a != b;
            p.Input("Şifre", "pw", JX, y, JW, "Şifreniz", "", true, "lock", weak); y += 66; _strengthY = y; y += 106;
            p.Input("Şifre tekrar", "pw2", JX, y, JW, "Aynı şifreyi yeniden yazın", "", true, "lock", diff); y += 62 + Err(p, diff, "İki şifre aynı değil.", y + 60) + 2; p.Link(_jShow ? "Şifreyi gizle" : "Şifreyi göster", JX, y, () => { _jShow = !_jShow; RenderJoin(); }); y += 40;
            p.Check(JX, y, _jTerms, "Aydınlatma metnini okudum, üyelik koşullarını kabul ediyorum.", () => { _jTerms = !_jTerms; RenderJoin(); }, JW - 58); p.Link("Metni oku", JX + JW, y + 1, () => Extra("KVKK")?.Invoke(), true, 13); y += 46; y += Err(p, _jErr && !_jTerms, "Devam etmek için metni onaylayın.", y - 2);
            p.Check(JX, y, _jMail, "Kampanya ve mil fırsatlarını e-posta ile almak istiyorum (isteğe bağlı).", () => { _jMail = !_jMail; RenderJoin(); }, JW - 10); y += 56;
            p.Btn("Hesabı oluştur", JX, y, JoinNext, true, null, 50, JW); y += 66; p.Ico("shield", JX, y, 17, Pg.Green); p.T("Şifreniz açık haliyle değil, özeti alınarak saklanır.", JX + 26, y, 12.5f, Pg.Mute);
        }

        private void JoinDone(Pg p, float y)
        {
            var u = _jUser!; Title(p, "Hoş geldiniz, " + u.FullName.Split(' ')[0], "Hesabınız hazır. Fırat Miles üyelik kartınız aşağıda.", y); y += 96; const float h = 220; p.Img(p.Gradient(JW, h, 20, "#0B1F33", "#17717A", 25, true), JX, y, JW, h);
            if (Pg.FromFile(System.IO.Path.Combine("Assets", "firat-logo-white.png")) is { } logo) p.Img(logo, JX + 24, y + 24, 126, 36); p.T("CLASSIC", JX + JW - 124, y + 32, 14, "#E9D5A6", true, 100, 2); p.T("ÜYELİK NUMARASI", JX + 24, y + 96, 11, "#A9C3D1"); p.T(string.Join(" ", u.MilesNumber![..2], u.MilesNumber[2..5], u.MilesNumber[5..]), JX + 24, y + 112, 25, Pg.White, true);
            p.T(u.FullName.ToUpper(Pg.Tr), JX + 24, y + 176, 14, Pg.White, true, 220); p.T("0 mil", JX + JW - 124, y + 176, 14, "#E9D5A6", true, 100, 2); y += h + 26;
            foreach (var t in new[] { "Giriş için e-postanızı veya üyelik numaranızı kullanabilirsiniz.", "İlk uçuşunuzla birlikte mil biriktirmeye başlarsınız." }) { p.Ico("check", JX, y + 1, 18, Pg.Teal); y += p.Wrap(t, JX + 30, y, JW - 30, 14, Pg.Ink) + 10; }
            y += 14; p.Btn("Uygulamaya gir", JX, y, EnterApp, true, null, 50, JW); y += 66; p.Link("Giriş ekranına dön", JX, y, CloseJoin, false, 14);
        }

        /// <summary>Otomatik test: hatalı ve doğru bilgilerle kayıt akışını yürütür.</summary>
        internal AppUser TestJoin(Action<int> snap)
        {
            void Set(string k, string v) => _join.Field(k).E!.Text = v; OpenJoin(); snap(0); Set("first", "a"); Set("last", ""); Set("mail", "elif@ornek.com"); Set("phone", "123"); JoinNext(); if (_jStep != 0 || _jTaken == "") throw new Exception("kayıtlı e-posta kabul edildi"); snap(1);
            Set("first", "zeynep ışıl"); Set("last", "yıldız"); Set("mail", $"deneme{DateTime.Now:HHmmssfff}@ornek.com"); Set("phone", "0532 123 45 67"); JoinNext(); if (_jStep != 1) throw new Exception("birinci adım geçilemedi"); Set("pw", "deneme"); Set("pw2", "x"); JoinNext(); if (_jStep != 1) throw new Exception("zayıf şifre kabul edildi"); snap(2);
            Set("pw", "Deneme2026"); Set("pw2", "Deneme2026"); _jTerms = true; RenderJoin(); snap(3); JoinNext(); if (_jUser is not { } u) throw new Exception("hesap oluşmadı"); if (u.FullName != "Zeynep Işıl Yıldız") throw new Exception("ad biçimi: " + u.FullName); snap(4); return u;
        }

        /// <summary>Yazıldıkça değişen şifre gücü göstergesi ve kural listesi.</summary>
        private sealed class StrengthView : Control
        {
            public string Value = "";
            public StrengthView() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit; g.Clear(Color.White); float k = Width / JW; g.ScaleTransform(k, k); var rules = PasswordRules(Value);
                int ok = rules.Count(r => r.Ok), n = Value == "" ? 0 : ok < 3 ? Math.Max(1, ok) : Value.Length >= 12 || Value.Any(c => !char.IsLetterOrDigit(c)) ? 4 : 3; var c = Pg.Hex(n <= 1 ? Pg.Red : n == 2 ? "#C77700" : "#1E8E5A"); string word = new[] { "Şifre gücü", "Zayıf", "Orta", "İyi", "Güçlü" }[n];
                using var f = new Font("Segoe UI", 12.5f, GraphicsUnit.Pixel); using var fb = new Font("Segoe UI Semibold", 12.5f, GraphicsUnit.Pixel); const float bw = 69; for (int i = 0; i < 4; i++) { using var p = Pg.Round(i * (bw + 5), 7, bw, 5, 2.5f); using var b = new SolidBrush(i < n ? c : Pg.Hex("#E1E7EB")); g.FillPath(b, p); }
                using (var b = new SolidBrush(n == 0 ? Pg.Hex(Pg.Mute) : c)) using (var sf = new StringFormat { Alignment = StringAlignment.Far }) g.DrawString(word, n == 0 ? f : fb, b, new RectangleF(JW - 80, 0, 80, 20), sf);
                for (int i = 0; i < 3; i++) { float y = 26 + i * 23; using var b = new SolidBrush(Pg.Hex(rules[i].Ok ? "#1E8E5A" : "#C3CCD4")); g.FillEllipse(b, 1, y + 1, 15, 15); using (var pen = new Pen(Color.White, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLines(pen, new[] { new PointF(5, y + 8.8f), new PointF(7.6f, y + 11.4f), new PointF(12.2f, y + 6.2f) }); using var tb = new SolidBrush(Pg.Hex(rules[i].Ok ? Pg.Ink : Pg.Mute)); g.DrawString(rules[i].Text, f, tb, 22, y - 1); }
            }
        }
    }
}
