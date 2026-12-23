/* =====================================================================
   Fırat Hava Yolları ERP · MSSQL şeması (SQL Server 2019+)
   Uygulama şu an bellek içi örnek veriyle çalışır (SampleErpDataService).
   Bu şema, SqlErpDataService'e geçişte kullanılacak tabloları tanımlar.
   ===================================================================== */
IF DB_ID(N'FiratERP') IS NULL CREATE DATABASE FiratERP COLLATE Turkish_100_CI_AS;
GO
USE FiratERP;
GO

/* ---------- Kimlik ve yetki ---------- */
CREATE TABLE dbo.Roles (
    RoleId        INT IDENTITY PRIMARY KEY,
    Name          NVARCHAR(80)  NOT NULL UNIQUE,
    Description   NVARCHAR(400) NULL
);
CREATE TABLE dbo.Users (
    UserId            NVARCHAR(40)  PRIMARY KEY,           -- sicil no, e-posta veya Miles no
    FullName          NVARCHAR(120) NOT NULL,
    RoleId            INT NOT NULL REFERENCES dbo.Roles(RoleId),
    PasswordHash      VARBINARY(64) NOT NULL,              -- PBKDF2/Argon2 özeti; düz şifre ASLA saklanmaz
    PasswordSalt      VARBINARY(32) NOT NULL,
    RequiresTwoFactor BIT NOT NULL DEFAULT 0,
    MilesNumber       NVARCHAR(20)  NULL,
    MilesTier         NVARCHAR(20)  NULL,
    MilesBalance      INT NOT NULL DEFAULT 0,
    IsActive          BIT NOT NULL DEFAULT 1,
    CreatedAt         DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
);
CREATE TABLE dbo.Permissions (
    RoleId   INT NOT NULL REFERENCES dbo.Roles(RoleId),
    Module   NVARCHAR(80) NOT NULL,
    CanView  NVARCHAR(10) NOT NULL, CanCreate NVARCHAR(10) NOT NULL, CanEdit NVARCHAR(10) NOT NULL,
    CanApprove NVARCHAR(10) NOT NULL, CanExport NVARCHAR(10) NOT NULL,
    PRIMARY KEY (RoleId, Module)
);
CREATE TABLE dbo.AuditLog (
    AuditId   BIGINT IDENTITY PRIMARY KEY,
    At        DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UserId    NVARCHAR(40) NOT NULL,
    Action    NVARCHAR(200) NOT NULL,
    Record    NVARCHAR(200) NULL,
    Client    NVARCHAR(100) NULL,
    Result    NVARCHAR(40)  NOT NULL
);

/* ---------- Ana veriler ---------- */
CREATE TABLE dbo.Airports (
    Icao  CHAR(4) PRIMARY KEY, Iata CHAR(3) NOT NULL UNIQUE, Name NVARCHAR(120) NOT NULL, City NVARCHAR(60) NOT NULL,
    Category NVARCHAR(40) NULL, Feature NVARCHAR(200) NULL, Lat FLOAT NOT NULL, Lon FLOAT NOT NULL,
    AlternateIata CHAR(3) NULL, MinConnectionMinutes INT NOT NULL DEFAULT 45, WinterOps BIT NOT NULL DEFAULT 0
);
CREATE TABLE dbo.Aircraft (
    Registration NVARCHAR(10) PRIMARY KEY, Type NVARCHAR(20) NOT NULL, Msn NVARCHAR(20) NULL, Location CHAR(3) NULL,
    Status NVARCHAR(40) NOT NULL, FlightHours INT NOT NULL, FlightCycles INT NOT NULL, NextCheck NVARCHAR(60) NULL,
    RemainingPercent INT NULL, RecurringDefects INT NOT NULL DEFAULT 0, DeferredItems INT NOT NULL DEFAULT 0,
    EgtMarginDrop DECIMAL(5,1) NOT NULL DEFAULT 0, LandingGearLifeUsedPercent INT NOT NULL DEFAULT 0
);

/* ---------- Operasyon ---------- */
CREATE TABLE dbo.Flights (
    FlightId    BIGINT IDENTITY PRIMARY KEY,
    FlightNo    NVARCHAR(10) NOT NULL,
    FlightDate  DATE NOT NULL,
    FromIata    CHAR(3) NOT NULL, ToIata CHAR(3) NOT NULL,
    Registration NVARCHAR(10) NULL REFERENCES dbo.Aircraft(Registration),
    Std DATETIME2 NOT NULL, Etd DATETIME2 NULL, Gate NVARCHAR(6) NULL, Captain NVARCHAR(80) NULL,
    Pax INT NOT NULL DEFAULT 0, Capacity INT NOT NULL,
    Status NVARCHAR(40) NOT NULL, DelayMinutes INT NOT NULL DEFAULT 0, DelayCode NVARCHAR(4) NULL, DelayReason NVARCHAR(120) NULL,
    MissedConnections INT NOT NULL DEFAULT 0,
    CONSTRAINT UQ_Flight UNIQUE (FlightNo, FlightDate)
);
CREATE INDEX IX_Flights_Date ON dbo.Flights(FlightDate, Std);
CREATE TABLE dbo.Notams (
    NotamId NVARCHAR(20) PRIMARY KEY, AirportIcao CHAR(4) NOT NULL REFERENCES dbo.Airports(Icao),
    Category NVARCHAR(40) NOT NULL, Critical BIT NOT NULL, ValidFromUtc DATETIME2 NOT NULL, ValidToUtc DATETIME2 NOT NULL,
    RawText NVARCHAR(MAX) NOT NULL, PlainText NVARCHAR(1000) NOT NULL, AffectedFlights NVARCHAR(200) NULL
);
CREATE TABLE dbo.Alerts (AlertId INT IDENTITY PRIMARY KEY, At DATETIME2 NOT NULL, Severity NVARCHAR(20) NOT NULL, Title NVARCHAR(200) NOT NULL, Detail NVARCHAR(400) NULL, Module NVARCHAR(40) NULL);
CREATE TABLE dbo.ShiftItems (ShiftItemId INT IDENTITY PRIMARY KEY, ShiftDate DATE NOT NULL, Section NVARCHAR(60) NOT NULL, Severity NVARCHAR(20) NOT NULL, Title NVARCHAR(200) NOT NULL, Detail NVARCHAR(600) NULL, Owner NVARCHAR(80) NULL, Acknowledged BIT NOT NULL DEFAULT 0);
CREATE TABLE dbo.SafetyReports (ReportNo NVARCHAR(20) PRIMARY KEY, ReportDate DATE NOT NULL, Type NVARCHAR(60) NOT NULL, AircraftOrFlight NVARCHAR(40) NULL, Likelihood TINYINT NOT NULL CHECK (Likelihood BETWEEN 1 AND 5), Severity TINYINT NOT NULL CHECK (Severity BETWEEN 1 AND 5), Owner NVARCHAR(80) NULL, Status NVARCHAR(30) NOT NULL);

/* ---------- Personel ---------- */
CREATE TABLE dbo.Crew (CrewId INT PRIMARY KEY, Name NVARCHAR(80) NOT NULL, Role NVARCHAR(20) NOT NULL, Fleet NVARCHAR(20) NULL);
CREATE TABLE dbo.CrewDuties (DutyId INT IDENTITY PRIMARY KEY, CrewId INT NOT NULL REFERENCES dbo.Crew(CrewId), Kind NVARCHAR(20) NOT NULL, Subject NVARCHAR(120) NOT NULL, StartAt DATETIME2 NOT NULL, EndAt DATETIME2 NOT NULL, FlightHours DECIMAL(5,2) NOT NULL DEFAULT 0);
CREATE TABLE dbo.Employees (Sicil NVARCHAR(10) PRIMARY KEY, Name NVARCHAR(80) NOT NULL, Department NVARCHAR(60) NOT NULL, Title NVARCHAR(80) NOT NULL, Base CHAR(3) NULL, Training NVARCHAR(120) NULL, Status NVARCHAR(30) NOT NULL);

/* ---------- Ticari ve finans ---------- */
CREATE TABLE dbo.Bookings (Pnr CHAR(6) PRIMARY KEY, LeadPassenger NVARCHAR(80) NOT NULL, Pax INT NOT NULL, Itinerary NVARCHAR(80) NOT NULL, FirstFlight NVARCHAR(60) NOT NULL, Cabin NVARCHAR(20) NOT NULL, Channel NVARCHAR(30) NOT NULL, Amount DECIMAL(12,2) NOT NULL, Currency CHAR(3) NOT NULL DEFAULT 'TRY', Status NVARCHAR(30) NOT NULL, UserId NVARCHAR(40) NULL REFERENCES dbo.Users(UserId));
CREATE TABLE dbo.CostCenters (CostCenterId INT IDENTITY PRIMARY KEY, Name NVARCHAR(80) NOT NULL, Period CHAR(7) NOT NULL, ActualM DECIMAL(10,2) NOT NULL, BudgetM DECIMAL(10,2) NOT NULL);
CREATE TABLE dbo.MilesActivity (ActivityId BIGINT IDENTITY PRIMARY KEY, UserId NVARCHAR(40) NOT NULL REFERENCES dbo.Users(UserId), At DATE NOT NULL, Title NVARCHAR(160) NOT NULL, Miles INT NOT NULL);
GO

/* ---------- Görünümler ---------- */
CREATE VIEW dbo.vw_SafetyRisk AS
SELECT *, Likelihood * Severity AS Score,
       CASE WHEN Likelihood * Severity >= 12 THEN N'Kabul edilemez' WHEN Likelihood * Severity >= 6 THEN N'Tolere edilebilir' ELSE N'Kabul edilebilir' END AS Risk
FROM dbo.SafetyReports;
GO
CREATE VIEW dbo.vw_CrewFtl AS
SELECT c.CrewId, c.Name, c.Role,
       SUM(CASE WHEN d.StartAt >= DATEADD(DAY,-7,SYSDATETIME())  THEN DATEDIFF(MINUTE,d.StartAt,d.EndAt)/60.0 ELSE 0 END) AS Duty7Days,
       SUM(CASE WHEN d.StartAt >= DATEADD(DAY,-28,SYSDATETIME()) THEN d.FlightHours ELSE 0 END) AS Flight28Days,
       SUM(CASE WHEN d.StartAt >= DATEADD(YEAR,-1,SYSDATETIME()) THEN d.FlightHours ELSE 0 END) AS FlightYear
FROM dbo.Crew c LEFT JOIN dbo.CrewDuties d ON d.CrewId = c.CrewId
GROUP BY c.CrewId, c.Name, c.Role;
GO
