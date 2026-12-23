/* Fırat ERP · örnek veri (uygulamadaki SampleErpDataService ile uyumlu, kısaltılmış).
   Not: PasswordHash/Salt alanlarına gerçek şifre özeti uygulama tarafından yazılmalıdır;
   buradaki değerler yalnızca yer tutucudur ve giriş için kullanılamaz. */
USE FiratERP;
GO
INSERT dbo.Roles (Name, Description) VALUES
 (N'OCC operatörü', N'Günlük operasyon ve canlı takip'),
 (N'Sistem yöneticisi', N'Tüm modüller ve yetki yönetimi'),
 (N'Yolcu', N'Yolcu uygulaması');

INSERT dbo.Users (UserId, FullName, RoleId, PasswordHash, PasswordSalt, RequiresTwoFactor, MilesNumber, MilesTier, MilesBalance) VALUES
 (N'10482', N'Okan K.', 1, 0x00, 0x00, 1, NULL, NULL, 0),
 (N'90001', N'Ayşe D.', 2, 0x00, 0x00, 1, NULL, NULL, 0),
 (N'elif@ornek.com', N'Elif Yılmaz', 3, 0x00, 0x00, 0, N'FM20486631', N'Elite', 48250);

INSERT dbo.Airports (Icao, Iata, Name, City, Category, Lat, Lon, AlternateIata, WinterOps) VALUES
 ('LTFM','IST',N'İstanbul Havalimanı',N'İstanbul',N'Ana üs',41.2753,28.7519,'SAW',0),
 ('LTFJ','SAW',N'Sabiha Gökçen',N'İstanbul',N'Üs',40.8986,29.3092,'IST',0),
 ('LTAC','ESB',N'Esenboğa',N'Ankara',N'Üs',40.1281,32.9951,'IST',1),
 ('LTBJ','ADB',N'Adnan Menderes',N'İzmir',N'İstasyon',38.2924,27.1570,'IST',0),
 ('LTCG','TZX',N'Trabzon',N'Trabzon',N'İstasyon',40.9951,39.7897,'ERZ',1),
 ('LTCI','VAN',N'Van Ferit Melen',N'Van',N'İstasyon',38.4682,43.3323,'ERZ',1),
 ('LTCE','ERZ',N'Erzurum',N'Erzurum',N'İstasyon',39.9565,41.1702,'ESB',1);

INSERT dbo.Aircraft (Registration, Type, Location, Status, FlightHours, FlightCycles, NextCheck, RecurringDefects, DeferredItems, EgtMarginDrop, LandingGearLifeUsedPercent) VALUES
 (N'TC-XYF',N'A321neo','ADB',N'AOG',18420,9810,N'A-Check · 28.12',3,2,6.5,71),
 (N'TC-XYA',N'A320neo','IST',N'Servise hazır',12110,7020,N'A-Check · 19.12 22:00',0,0,1.0,40),
 (N'TC-XYL',N'A321neo','IST',N'Servise hazır',4210,2100,N'A-Check · 15.01',0,0,0.0,12);

INSERT dbo.Flights (FlightNo, FlightDate, FromIata, ToIata, Registration, Std, Etd, Gate, Captain, Pax, Capacity, Status, DelayMinutes, DelayCode, DelayReason, MissedConnections) VALUES
 (N'XY 2231','2026-12-19','IST','ESB',N'TC-XYA','2026-12-19 20:10','2026-12-19 20:55','D4',N'Kpt. M. Arslan',168,180,N'Rötarlı',45,'93',N'Rotasyon',3),
 (N'XY 1291','2026-12-19','IST','TZX',N'TC-XYL','2026-12-19 21:00',NULL,'D9',N'Kpt. S. Demir',172,186,N'İptal · Kar',0,NULL,NULL,0);

INSERT dbo.SafetyReports (ReportNo, ReportDate, Type, AircraftOrFlight, Likelihood, Severity, Owner, Status) VALUES
 (N'SR-2026-412','2026-12-18',N'Pist ihlali (RI)',N'XY 2104',2,5,N'Emniyet md.',N'İnceleniyor'),
 (N'SR-2026-409','2026-12-16',N'Kuş çarpması',N'TC-XYD',3,2,N'Teknik',N'Kapandı');

INSERT dbo.Bookings (Pnr, LeadPassenger, Pax, Itinerary, FirstFlight, Cabin, Channel, Amount, Status, UserId) VALUES
 ('K7Q2LM',N'Elif Yılmaz',2,N'IST → LHR',N'XY 1802 · 07.01 07:05',N'Ekonomi',N'Mobil',14980,N'Onaylı',N'elif@ornek.com');

INSERT dbo.MilesActivity (UserId, At, Title, Miles) VALUES
 (N'elif@ornek.com','2026-06-12',N'XY 2104 İstanbul → Ankara',1240),
 (N'elif@ornek.com','2026-05-03',N'Kabin yükseltme (mil ile)',-8000);
GO
