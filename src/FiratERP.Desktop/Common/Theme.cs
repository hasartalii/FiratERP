using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;

namespace FiratERP.Desktop.Common
{
    /// <summary>Fırat Hava Yolları marka renkleri, yazı tipleri ve DevExpress tema ayarı.</summary>
    public static class Theme
    {
        public static readonly Color Navy = Hex("#10283F");
        public static readonly Color NavyDark = Hex("#0B1F33");
        public static readonly Color Teal = Hex("#157C83");
        public static readonly Color TealBright = Hex("#2BA9AF");
        public static readonly Color TealSoft = Hex("#E4F2F2");
        public static readonly Color Gold = Hex("#C9A35A");
        public static readonly Color GoldSoft = Hex("#E9D5A6");
        public static readonly Color Text = Hex("#14202B");
        public static readonly Color Muted = Hex("#57606A");
        public static readonly Color Subtle = Hex("#6E7781");
        public static readonly Color Border = Hex("#E4E7EB");
        public static readonly Color Canvas = Hex("#F5F6F8");
        public static readonly Color Surface = Color.White;

        public static readonly (Color Bg, Color Fg) Good = (Hex("#E7F5EC"), Hex("#116329"));
        public static readonly (Color Bg, Color Fg) Warn = (Hex("#FFF4E5"), Hex("#8A4B00"));
        public static readonly (Color Bg, Color Fg) Bad = (Hex("#FDECEE"), Hex("#B3261E"));
        public static readonly (Color Bg, Color Fg) Info = (Hex("#E8EEF5"), Hex("#1F3A5A"));
        public static readonly (Color Bg, Color Fg) Neutral = (Hex("#EFF1F3"), Hex("#424A53"));
        public static readonly (Color Bg, Color Fg) Purple = (Hex("#F3EDFA"), Hex("#6A2FA0"));
        public static readonly (Color Bg, Color Fg) Amber = (Hex("#FFF8DB"), Hex("#6B5300"));

        public const string FontFamily = "Segoe UI";
        public static Font F(float size, FontStyle style = FontStyle.Regular) => new Font(FontFamily, size, style);

        public static Color Hex(string hex) => ColorTranslator.FromHtml(hex);

        /// <summary>Uygulama açılışında bir kez çağrılır.</summary>
        public static void Apply()
        {
            // Tasarım ekranları piksel piksel çizildiği için DevExpress'in DPI ölçeklemesi kapalı (Windows %125 ölçekte de 1:1).
            DevExpress.XtraEditors.WindowsFormsSettings.AllowDpiScale = false;
            WindowsFormsSettings.EnableFormSkins();
            WindowsFormsSettings.DefaultFont = F(9.75f);
            WindowsFormsSettings.ScrollUIMode = ScrollUIMode.Fluent;
            // Windows 11 görünümü. Kurumsal renkler kod içinde uygulanır.
            UserLookAndFeel.Default.SetSkinStyle(SkinStyle.WXI);
        }

        private static readonly Dictionary<string, (Color, Color)> Exact = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Açık"] = Good, ["Aktif"] = Good, ["Biletli"] = Good, ["Biniş"] = Good, ["Servise hazır"] = Good, ["Tamam"] = Good, ["Tamamlandı"] = Good,
            ["Başarılı"] = Good, ["Kabul edilebilir"] = Good, ["Kapandı"] = Good, ["Zamanında"] = Neutral, ["Planlı"] = Neutral, ["Bekliyor"] = Neutral,
            ["Uçuşta"] = Info, ["İşlemde"] = Info, ["İnceleniyor"] = Info, ["Check-in yapıldı"] = Info, ["Yıllık izin"] = Info,
            ["Seyir"] = Info, ["Tırmanış"] = Good, ["Alçalma"] = Purple, ["Raporlu"] = Amber, ["Kısıtlı"] = Amber,
        };

        /// <summary>Durum metnine göre rozet renkleri.</summary>
        public static (Color Bg, Color Fg) StatusColors(string? text)
        {
            var t = text ?? "";
            if (Exact.TryGetValue(t, out var c)) return c;
            string l = t.ToLowerInvariant();
            if (Any(l, "iptal", "aog", "kritik", "reddedildi", "kabul edilemez", "gecikti", "doldu", "kapanma", "süre azalıyor", "risk +")) return Bad;
            if (Any(l, "rötar", "risk", "yüksek", "opsiyon", "onay", "c-check", "mel", "uyarı", "gün", "faaliyet", "tolere")) return Warn;
            if (Any(l, "hazır", "geçerli", "biletli", "tamam")) return Good;
            return Neutral;
        }

        private static bool Any(string s, params string[] keys) { foreach (var k in keys) if (s.Contains(k)) return true; return false; }

        public static string AssetPath(string file) => Path.Combine(AppContext.BaseDirectory, "Assets", file);

        public static Image? Asset(string file)
        {
            var p = AssetPath(file);
            return File.Exists(p) ? Image.FromFile(p) : null;
        }

        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.5f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }
}
