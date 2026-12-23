using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using FiratERP.Core.Logic;
using FiratERP.Core.Models;

namespace FiratERP.Desktop.Design
{
    /// <summary>
    /// Ortak giriş ekranı (tasarımın birebir kendisi). Solda form, sağda 7 saniyede bir değişen rota vitrini.
    /// Personel hesabında iki adımlı doğrulama adımı açılır. Esc ile kapanır; boş alandan sürüklenir.
    /// </summary>
    public partial class LoginWindow : DesignWindow
    {
        private const int FormW = 446; // sağdaki vitrin gölgesi forma girmez
        private readonly AuthService _auth;
        private readonly DesignRegion _form;
        private readonly Showcase _show = new();
        internal Showcase Gallery => _show;
        private LoginResult? _pending;

        public AppUser? SignedInUser { get; private set; }

        public LoginWindow(AuthService auth) : base(1440, 900, "Fırat Hava Yolları — Giriş")
        {
            _auth = auth;
            ChromeHeight = 0;
            KeyPreview = true;
            KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) { if (_join.Visible) { JoinBack(); e.Handled = true; return; } if (_tfa.Visible) { if (_tfaMode != "codes") CloseTfa(); e.Handled = true; return; } DialogResult = DialogResult.Cancel; Close(); } };
            _form = AddRegion(new Rectangle(0, 0, FormW, 900));
            Stage.Controls.Add(_show); _show.Explore += () => { Dlg.Info(this, "Uçuşları keşfet", "Uçuş aramak ve bilet almak için yolcu hesabınızla giriş yapın. Hesabınız yoksa \"Fırat Miles'a ücretsiz katılın\" ile hemen açabilirsiniz."); IdentityEditor()?.Focus(); };
            _form.InputEnter += (_, __) => Submit();
            _form.TextFilter = html => html.Replace(">SMS kodu<", ">Authenticator<");
            _form.Show(DesignState.Load("Giris", "main"));
            Stage.BackColor = Color.White; InitJoin(); InitTfa();
            MakeFullScreen(false);
        }

        protected override void LayoutRegions()
        {
            if (_form == null) return;
            // Vitrin sağ kenara yaslanır; kalan beyaz alanda form ortalanır (boş şerit kalmaz).
            int y = CenterY(900), sx = Math.Min(S(500), Stage.ClientSize.Width / 2);
            _show.SetScale(Zoom); _show.Bounds = new Rectangle(sx, 0, Stage.ClientSize.Width - sx, Stage.ClientSize.Height);
            _form.Location = new Point(Math.Max(0, (sx - S(FormW)) / 2), y);
            _show.BringToFront(); if (_join.Visible) RenderJoin(); if (_tfa.Visible) RenderTfa();
            Stage.Invalidate();
        }

        protected override void OnSurfaceMouseDown(DesignRegion region, Point design, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { NativeDrag(); }
        }

        private void NativeDrag()
        {
            ReleaseCaptureNative();
        }

        protected override void OnItemClick(DesignRegion region, ClickMeta click)
        {
            var k = Key(click);
            if (k.StartsWith("Giriş yap") || k.StartsWith("Devam et")) { Submit(); return; }
            if (k.StartsWith("Kurumsal hesap")) { SetIdentity("10482"); if (_auth.StrictMode) { PasswordEditor()?.Focus(); Notify("Kurumsal hesap", "Sicil numaranız dolduruldu; kurumsal şifrenizi girip devam edin."); } else Submit(); return; }
            if (k.Contains("Şifreyi göster") || k.Contains("Şifreyi gizle"))
            {
                var pw = PasswordEditor();
                if (pw is TextEdit te) te.Properties.UseSystemPasswordChar = !te.Properties.UseSystemPasswordChar;
                return;
            }
            var run = Extra(k);
            if (run != null) run(); else Dlg.Info(this, k, "Bu öğe bilgi amaçlıdır.");
        }

        private BaseEdit? IdentityEditor() => _form.Current?.Meta.inputs.Where(i => i.type == "text").Select(i => _form.Inputs.GetValueOrDefault(i.name)).FirstOrDefault(e => e != null);
        private BaseEdit? PasswordEditor() => _form.Current?.Meta.inputs.Where(i => i.type == "password").Select(i => _form.Inputs.GetValueOrDefault(i.name)).FirstOrDefault(e => e != null);
        private void SetIdentity(string v) { var e = IdentityEditor(); if (e != null) e.Text = v; }

        private Action? Extra(string k)
        {
            var db = FiratERP.Core.Services.ServiceLocator.Data as FiratERP.Desktop.Data.DbErpDataService;
            if (k.StartsWith("Dil")) return () => Dlg.Info(this, "Dil", "Uygulama şu anda yalnızca Türkçe.");
            if (k.StartsWith("E-posta")) return () => IdentityEditor()?.Focus();
            if (k == "Şifre") return () => PasswordEditor()?.Focus();
            if (k.StartsWith("SMS")) return () => Dlg.Info(this, "Microsoft Authenticator", "Personel sicil numarası ve şifresini girdikten sonra telefonundaki Microsoft Authenticator uygulamasında görünen 6 haneli kodu yazar. İlk girişte uygulamayı eşleştirmek için ekranda bir QR kod çıkar.");
            if (k.StartsWith("Şifremi unuttum")) return () =>
            {
                var id = Dlg.Text("Şifremi unuttum", "Sicil numaranız veya e-posta adresiniz:", IdentityEditor()?.Text ?? ""); if (id == null || db == null) return;
                db.Insert(new FiratERP.Desktop.Data.ActionItem { Kind = "Şifre sıfırlama", Title = id, Status = "Açık", CreatedBy = id, Assignee = "Sistem yöneticisi" });
                Dlg.Info(this, "Şifremi unuttum", "Talebiniz sistem yöneticisine iletildi. Yönetici yeni şifreyi Kullanıcılar ve Yetkiler ekranından belirler.");
            };
            if (k.StartsWith("Fırat Miles'a")) return () => OpenJoin();
            if (k.StartsWith("KVKK")) return () => Dlg.Info(this, "KVKK", "Bu uygulama ad, iletişim, rezervasyon ve oturum kayıtlarını yalnızca kendi veritabanında saklar.\n\nAydınlatma metninin son hali hukuk birimi tarafından eklenmelidir.");
            if (k.StartsWith("Çerez")) return () => Dlg.Info(this, "Çerezler", "Masaüstü uygulaması çerez kullanmaz.");
            if (k.StartsWith("Yardım")) return () => Dlg.Info(this, "Yardım", "Personel: sicil numarası ve şifre, ardından Microsoft Authenticator kodu.\nYolcu: e-posta ve şifre.\n\nŞifrenizi bilmiyorsanız \"Şifremi unuttum\"u kullanın.");
            return null;
        }

        private void Submit()
        {
            var id = IdentityEditor()?.Text ?? "";
            var pw = PasswordEditor()?.Text ?? "";
            if (!_auth.StrictMode && string.IsNullOrWhiteSpace(pw) && id == "10482") pw = "sso";
            var r = _auth.SignIn(id, pw);
            if (!r.Success) { XtraMessageBox.Show(this, r.Error ?? "Giriş yapılamadı.", "Giriş", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            _pending = r;
            if (r.NeedsTwoFactor) { OpenTfa(); return; }
            Finish(r.User!);
        }

        private void Finish(AppUser user)
        {
            SignedInUser = user;
            if (FiratERP.Core.Services.ServiceLocator.Data is FiratERP.Desktop.Data.DbErpDataService db) db.CurrentUser = user.FullName;
            DialogResult = DialogResult.OK;
            Close();
        }


        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool ReleaseCapture();
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);
        private void ReleaseCaptureNative() { ReleaseCapture(); SendMessage(Handle, 0xA1, 0x2, 0); }
    }
}
