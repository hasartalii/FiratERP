# Fırat Hava Yolları ERP

C# · .NET 8 · DevExpress WinForms · MSSQL

Tek bir masaüstü uygulamasıdır. Herkes aynı giriş ekranını kullanır. Personel hesapları **yönetim ERP'sine**, yolcu hesapları **yolcu uygulamasına** yönlenir. Veriler Microsoft SQL Server'da tutulur (`DbErpDataService`); tablolar ilk açılışta kendiliğinden oluşur. Sunucu bulunamazsa program örnek veriyle (`SampleErpDataService`) açılır.

## Klasör yapısı

```
FiratERP.sln
Directory.Build.props        DevExpress sürümü (DevExpressVersion)
NuGet.config.template        DevExpress NuGet besleme şablonu
src/
  FiratERP.Core/             Saf C#: modeller, IErpDataService, örnek veri, iş kuralları
  FiratERP.Desktop/          WinForms + DevExpress arayüzü (FiratERP.exe)
    Common/                  Tema, yerleşim, kart/KPI, grid/grafik/harita yardımcıları, sohbet paneli, giriş ekranı
    Admin/                   MainForm (Ribbon + menü + sekmeler), duvar ekranı, bildirim merkezi
    Admin/Modules/           18 yönetim modülü
    Passenger/               Yolcu uygulaması (FluentDesignForm) ve animasyonlu kontroller
    Assets/                  Logo dosyaları
  FiratERP.Setup/            Kurulum ve kaldırma sihirbazı (.NET Framework 4.8)
tests/FiratERP.Core.Tests/   İş kuralı testleri (konsol, 40 test)
database/                    01_schema.sql, 02_seed.sql (MSSQL)
```

## Gereksinimler

- Windows 10/11, **Visual Studio 2022** ve ".NET masaüstü geliştirme" iş yükü
- .NET 8 veya üstü SDK
- **DevExpress WinForms 25.1.5**

## Kurulum ve çalıştırma

1. **DevExpress paket kaynağı.** `NuGet.config.template` dosyasını `NuGet.config` adıyla kopyalayın. `{YOUR_FEED_KEY}` yerine https://nuget.devexpress.com adresindeki kişisel anahtarınızı yazın. DevExpress'i yükleyiciyle kurduysanız yerel "DevExpress" paket kaynağı zaten tanımlıdır; bu adımı atlayabilirsiniz.
2. **Sürüm.** `Directory.Build.props` içindeki `DevExpressVersion` değerini kurulu sürümünüzle eşleştirin (ör. `24.2.*`).
3. `FiratERP.sln` dosyasını açın. Çözüm Gezgini'nde **FiratERP.Desktop**'a sağ tıklayıp "Başlangıç Projesi Olarak Ayarla" deyin, ardından F5'e basın.

Visual Studio'suz kısayollar (depo kökünde):
- `derle.cmd`: derler, ardından tüm ekranları otomatik açıp kapatan testi çalıştırır. Sonuç `_cikti\build.log` ve `src\FiratERP.Desktop\bin\Debug\net8.0-windows\smoke.log` dosyalarına yazılır; ekran görüntüleri `smoke\` klasörüne kaydedilir.
- `calistir.cmd`: derlenmiş uygulamayı açar.

Komut satırından:

```bash
dotnet restore
dotnet run --project src/FiratERP.Desktop
dotnet run --project tests/FiratERP.Core.Tests   # iş kuralı testleri
```

## Demo girişleri

| Hesap | Kimlik alanı | Şifre |
|---|---|---|
| Personel (OCC) | `10482` | `Firat2026!` |
| Sistem yöneticisi | `90001` | `Firat2026!` |
| Yolcu (Elite) | `elif@ornek.com` | `Firat2026!` |

Personel ilk girişte Microsoft Authenticator ile eşleşir: ekrandaki QR kod "Diğer hesap" seçeneğiyle okutulur. Sonraki girişlerde yalnız 6 haneli kod istenir. Demo şifreleri gerçek kullanımda değiştirilmelidir.

## Ekranlar

**Yönetim ERP'si:**
- Ana panel
- Operasyon asistanı
- Günlük uçuş planı (canlı rötar maliyetiyle)
- Canlı uçuş takibi (OpenStreetMap haritası)
- Kriz simülatörü (A/B/C kurtarma planları)
- Kış operasyon merkezi
- NOTAM
- Vardiya devri
- Yer hizmetleri (Gantt)
- Filo ve bakım (uçak sağlık skoru, AOG adımları)
- Emniyet (5×5 risk matrisi)
- Ekip roster (Scheduler zaman çizelgesi, FTL)
- İnsan kaynakları
- Rezervasyonlar
- Finans
- Raporlar
- Kullanıcılar ve yetkiler (denetim kaydı)
- Tanımlar
- Duvar ekranı (karanlık, tam ekran; Esc ile kapanır)
- Bildirim merkezi

Her tabloda gruplama ve filtre satırı vardır. Şerit menüden Excel'e aktarma ve baskı önizleme yapılabilir.

**Yolcu uygulaması:**
- Ana sayfa (uçak penceresi sahnesi, hızlı işlemler, biniş kartı, haftanın rotaları)
- Seyahatlerim
- Keşfet
- Fırat Miles (animasyonlu üyelik kartı, mil hareketleri)
- Uçuş durumu (sorgu ve harita)
- Sağda sürekli açık **Fırat Asistan** sohbet botu

## Arayüz

- **Bileşenler:** DevExpress WinForms 25.1.5 (şablon denetimi, `GridControl`, `MapControl`, `ChartControl`, `SchedulerControl`, `GanttControl`, `DataLayoutControl`, `TextEdit`, `ComboBoxEdit`, `DateEdit`).
- **Ekran tasarımları:** `Assets/ekranlar.pak` paketindedir; `Design/Capture.cs` okur. Yerel tasarım kaynağı değişirse `python tools/paketle.py` ile paket yeniden üretilir.
- **Tam ekran ve ölçek:** Pencere ekranı kaplar, Windows ölçeğine (ör. %125) uyum sağlar.
- **İlk sürüm:** Yalnız klasik bileşenlerden oluşan ilk ekranlar `FiratERP.exe --klasik` ile açılır.

## Canlı uçuş simülasyonu ve satış kuralı

- `Core/Services/FlightSimulation.cs`: `Network` (şehirler, hatlar, günlük tarife), `FlightProfile` (tırmanış, düz uçuş, alçalma, hız, rüzgâr, yakıt), `LiveTraffic` (o saatte havada olan uçuşlar), `SalesRules` (satış kuralı).
- Satılan uçuşlar ile haritada uçan uçuşlar aynı tarifeden gelir. Kalkmış, iptal, dolu veya kalkışına 60 dk (yurt dışı 90 dk) kalmış sefere bilet satılmaz; kural arama, seçim ve satın alma anında denetlenir.
- Konum ve performans değerleri benzetimdir, gerçek uçuş verisi değildir.

## Veritabanı

- Bağlantı sırası: `firaterp.json` içindeki `ConnectionString`, `.\SQLEXPRESS`, `(localdb)\MSSQLLocalDB`, yerel varsayılan sunucu.
- Her model sınıfı bir tabloya karşılık gelir. Tablo yoksa oluşturulur, eksik sütun eklenir (`Data/Db.cs`).
- Şifreler PBKDF2-SHA256 özetiyle, Authenticator anahtarı Windows DPAPI ile şifrelenmiş olarak saklanır.
- `database/` klasöründeki betikler ilk tasarım şemasıdır; program kendi tablolarını kendisi kurar.

## Kurulum dosyası

`src/FiratERP.Setup` sihirbazı derlenir, uygulama `dotnet publish -c Release -r win-x64 --self-contained true` ile yayımlanır ve `FiratERP-Kurulum.exe /paketle <uygulama klasörü> <çıktı.exe>` komutuyla tek dosyada birleştirilir.

## Bilinen notlar

- Arayüz kodu tasarımcı (.Designer.cs) dosyası kullanmaz; ekranlar kod içinde kurulur.
- Harita altlığı çevrimdışıdır: Natural Earth ülke sınırları (kamu malı, `Assets\world-europe.json`). İnternet ya da harita servisi anahtarı gerekmez.

## Yolcu uygulaması ve giriş vitrini (22.12.2026)
- `Design/Pg.cs`: ekran genişliğine göre akan sayfa kurucu. Sayfalar `PassengerPages.cs`, bilet alma ve ödeme `PassengerBooking.cs` içinde.
- `Design/ModalBox.cs`: ayrı pencere yerine sayfa üstünde açılan kutular (yönetim tarafı dahil).
- `Design/Showcase.cs`: derinlik haritalı şehir fotoğrafları. Yeni fotoğraf için `Assets/Sehirler/<ad>.jpg` ve `<ad>_d.png` eklenir. Lisans ve fotoğrafçı adları `LISANS.txt` içindedir ve ekranda gösterilmelidir (CC BY-SA 4.0).
- `Core/Services/AssistantEngine.cs`: asistanın yanıt motoru; cevaplar veritabanından kurulur. İsteğe bağlı dış yapay zekâ: `FIRATERP_AI_KEY` ortam değişkeni (`Common/ExternalAssistant.cs`).
- Kart bilgisi hiçbir yere yazılmaz; gerçek tahsilat için sanal POS bağlantısı `PassengerWindow.Pay` içine eklenmelidir.

## Proje raporu

[240541064_Ali_Talip_HASAR_Proje_Raporu.docx](Rapor/240541064_Ali_Talip_HASAR_Proje_Raporu.docx)
