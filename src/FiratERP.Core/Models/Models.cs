using System;
using System.Collections.Generic;

namespace FiratERP.Core.Models
{
    // ------------------------------------------------------------------ Kimlik ve yetki
    public enum AccountKind { None, Email, Miles, Staff, Unknown }

    public enum UserRole { Passenger, OccOperator, ShiftSupervisor, MroPlanner, CrewPlanner, SalesAgent, FinanceSpecialist, SafetySpecialist, HrSpecialist, SystemAdmin }

    public sealed class AppUser
    {
        public string Id { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Initials { get; set; } = "";
        public UserRole Role { get; set; }
        public string RoleTitle { get; set; } = "";
        public bool RequiresTwoFactor { get; set; }
        public string? MilesNumber { get; set; }
        public string? MilesTier { get; set; }
        public int MilesBalance { get; set; }
        public string? Phone { get; set; }
        /// <summary>Aydınlatma metninin onaylandığı an.</summary>
        public DateTime? TermsAcceptedAt { get; set; }
        /// <summary>Kampanya iletisi izni (isteğe bağlı).</summary>
        public bool? MarketingConsent { get; set; }
        public bool IsStaff => Role != UserRole.Passenger;
    }

    public sealed class RoleDef
    {
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public int UserCount { get; set; }
    }

    public sealed class PermissionRow
    {
        public string Role { get; set; } = "";
        public string Module { get; set; } = "";
        public string View { get; set; } = "";
        public string Create { get; set; } = "";
        public string Edit { get; set; } = "";
        public string Approve { get; set; } = "";
        public string Export { get; set; } = "";
    }

    public sealed class AuditEntry
    {
        public DateTime Time { get; set; }
        public string User { get; set; } = "";
        public string Action { get; set; } = "";
        public string Record { get; set; } = "";
        public string Client { get; set; } = "";
        public string Result { get; set; } = "";
    }

    // ------------------------------------------------------------------ Operasyon
    public sealed class Flight
    {
        public string FlightNo { get; set; } = "";
        public string From { get; set; } = "";
        public string To { get; set; } = "";
        public string Route => $"{From} → {To}";
        public string Registration { get; set; } = "";
        public string AircraftType { get; set; } = "";
        public string Aircraft => $"{Registration} · {AircraftType}";
        public DateTime Std { get; set; }
        public DateTime? Etd { get; set; }
        public string Gate { get; set; } = "";
        public string Captain { get; set; } = "";
        public int Pax { get; set; }
        public int Capacity { get; set; }
        public string PaxText => $"{Pax} / {Capacity}";
        public double LoadFactor => Capacity == 0 ? 0 : (double)Pax / Capacity;
        public string Status { get; set; } = "";
        public int DelayMinutes { get; set; }
        public string? DelayCode { get; set; }
        public string? DelayReason { get; set; }
        public int MissedConnections { get; set; }
    }

    public sealed class LiveFlight
    {
        public string FlightNo { get; set; } = "";
        public string From { get; set; } = "";
        public string To { get; set; } = "";
        public string Route => $"{From} → {To}";
        public string Aircraft { get; set; } = "";
        public double Lat { get; set; }
        public double Lon { get; set; }
        public double Heading { get; set; }
        public double Progress { get; set; }
        public string FlightLevel { get; set; } = "";
        public int GroundSpeedKt { get; set; }
        public DateTime Atd { get; set; }
        public DateTime Eta { get; set; }
        public string Phase { get; set; } = "";
        public bool Delayed { get; set; }
        // Simülasyonun hesapladığı anlık değerler (veritabanına yazılmaz)
        public int AltitudeFt { get; internal set; }
        public int VerticalFpm { get; internal set; }
        public int IasKt { get; internal set; }
        public int TasKt { get; internal set; }
        public double Mach { get; internal set; }
        public int OatC { get; internal set; }
        public int WindKt { get; internal set; }
        public int FuelKg { get; internal set; }
        public int CruiseFt { get; internal set; }
        public int Pax { get; internal set; }
        public double DistanceKm { get; internal set; }
        public double RemainingKm { get; internal set; }
        public double RemainingMin { get; internal set; }
        public double AirMin { get; internal set; }
        public string Squawk { get; internal set; } = "";
        public string NextPhase { get; internal set; } = "";
    }

    public sealed class Airport
    {
        public string Icao { get; set; } = "";
        public string Iata { get; set; } = "";
        public string Name { get; set; } = "";
        public string City { get; set; } = "";
        public string TimeZone { get; set; } = "";
        public string Category { get; set; } = "";
        public string Feature { get; set; } = "";
        public double Lat { get; set; }
        public double Lon { get; set; }
        public string? Alternate { get; set; }
        public int MinConnectionMinutes { get; set; } = 45;
        public bool WinterOps { get; set; }
    }

    public sealed class Alert
    {
        public DateTime Time { get; set; }
        public string Severity { get; set; } = "";
        public string Title { get; set; } = "";
        public string Detail { get; set; } = "";
        public string Module { get; set; } = "";
    }

    public sealed class Notam
    {
        public string Id { get; set; } = "";
        public string AirportIcao { get; set; } = "";
        public string Category { get; set; } = "";
        public bool Critical { get; set; }
        public DateTime ValidFromUtc { get; set; }
        public DateTime ValidToUtc { get; set; }
        public string RawText { get; set; } = "";
        public string PlainText { get; set; } = "";
        public string AffectedFlights { get; set; } = "";
        public string Validity => $"{ValidFromUtc:dd.MM HH:mm} – {ValidToUtc:dd.MM HH:mm} UTC";
    }

    public sealed class WinterAirportStatus
    {
        public string Iata { get; set; } = "";
        public string Name { get; set; } = "";
        public string Status { get; set; } = "";
        public int[] Rwycc { get; set; } = new int[3];
        public string RwyccText => string.Join("/", Rwycc);
        public int TemperatureC { get; set; }
        public string Visibility { get; set; } = "";
        public string Note { get; set; } = "";
        public int FluidStockPercent { get; set; }
        public string FluidType { get; set; } = "";
    }

    public sealed class DeicingJob
    {
        public string FlightNo { get; set; } = "";
        public string Aircraft { get; set; } = "";
        public string Airport { get; set; } = "";
        public string Pad { get; set; } = "";
        public string Fluid { get; set; } = "";
        public DateTime Start { get; set; }
        public int? HoldoverRemainingMin { get; set; }
        public string Status { get; set; } = "";
    }

    public sealed class ShiftItem
    {
        public string Section { get; set; } = "";
        public string Severity { get; set; } = "";
        public string Title { get; set; } = "";
        public string Detail { get; set; } = "";
        public string Owner { get; set; } = "";
        public bool Acknowledged { get; set; }
    }

    public sealed class TurnaroundTask
    {
        public int Id { get; set; }
        public int ParentId { get; set; }   // 0 = kök (TreeList RootValue)
        public string Name { get; set; } = "";
        public string Owner { get; set; } = "";
        public DateTime Start { get; set; }
        public DateTime Finish { get; set; }
        public double Progress { get; set; }
        public bool Critical { get; set; }
        public string State { get; set; } = "";
    }

    public sealed class ActiveTurnaround
    {
        public string FlightNo { get; set; } = "";
        public string Aircraft { get; set; } = "";
        public string Gate { get; set; } = "";
        public string Start { get; set; } = "";
        public DateTime TargetOffBlock { get; set; }
        public int ProgressPercent { get; set; }
        public string Status { get; set; } = "";
    }

    public sealed class Equipment
    {
        public string Name { get; set; } = "";
        public int Total { get; set; }
        public int Ready { get; set; }
        public int Faults => Total - Ready;
    }

    // ------------------------------------------------------------------ Teknik
    public sealed class Aircraft
    {
        public string Registration { get; set; } = "";
        public string Type { get; set; } = "";
        public string Msn { get; set; } = "";
        public string Location { get; set; } = "";
        public string Status { get; set; } = "";
        public int FlightHours { get; set; }
        public int FlightCycles { get; set; }
        public string NextCheck { get; set; } = "";
        public int RemainingPercent { get; set; }
        public string Remaining { get; set; } = "";
        public int RecurringDefects { get; set; }
        public int DeferredItems { get; set; }
        public double EgtMarginDrop { get; set; }
        public int LandingGearLifeUsedPercent { get; set; }
        public int HealthScore { get; set; }
    }

    public sealed class WorkOrderStep
    {
        public string Title { get; set; } = "";
        public string Detail { get; set; } = "";
        public bool Done { get; set; }
        public bool Current { get; set; }
    }

    public sealed class SafetyReport
    {
        public string No { get; set; } = "";
        public DateTime Date { get; set; }
        public string Type { get; set; } = "";
        public string AircraftOrFlight { get; set; } = "";
        public int Likelihood { get; set; }   // 1 (çok düşük) – 5 (sık)
        public int Severity { get; set; }     // 1 (ihmal edilebilir) – 5 (felaket)
        public string Risk { get; set; } = "";
        public string Owner { get; set; } = "";
        public string Status { get; set; } = "";
    }

    // ------------------------------------------------------------------ Personel
    public sealed class CrewMember
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Role { get; set; } = "";
        public string Fleet { get; set; } = "";
        public int Duty7Days { get; set; }
        public int Flight28Days { get; set; }
        public int FlightYear { get; set; }
        public bool FtlWarning { get; set; }
    }

    public sealed class CrewDuty
    {
        public int Id { get; set; }
        public int CrewId { get; set; }
        public string Kind { get; set; } = "";   // Flight, Standby, Training, Leave, Off, Layover, Risk, Open
        public string Subject { get; set; } = "";
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
    }

    public sealed class Employee
    {
        public string Sicil { get; set; } = "";
        public string Name { get; set; } = "";
        public string Department { get; set; } = "";
        public string Title { get; set; } = "";
        public string Base { get; set; } = "";
        public string Training { get; set; } = "";
        public string Status { get; set; } = "";
    }

    public sealed class LeaveRequest
    {
        public string Name { get; set; } = "";
        public string Type { get; set; } = "";
        public string Period { get; set; } = "";
        public string? RosterWarning { get; set; }
    }

    // ------------------------------------------------------------------ Ticari / finans
    public sealed class Booking
    {
        public string Pnr { get; set; } = "";
        public string LeadPassenger { get; set; } = "";
        public int Pax { get; set; }
        public string Itinerary { get; set; } = "";
        public string FirstFlight { get; set; } = "";
        public string Cabin { get; set; } = "";
        public string Channel { get; set; } = "";
        public decimal Amount { get; set; }
        public string Currency { get; set; } = "TRY";
        public string AmountText => Currency == "TRY" ? $"₺{Amount:N0}" : $"€{Amount:N0}";
        public string Status { get; set; } = "";
    }

    public sealed class CostCenter
    {
        public string Name { get; set; } = "";
        public decimal ActualM { get; set; }
        public decimal BudgetM { get; set; }
        public decimal VariancePercent => BudgetM == 0 ? 0 : Math.Round((ActualM - BudgetM) / BudgetM * 100m, 1);
    }

    public sealed class MonthlyFinance
    {
        public string Month { get; set; } = "";
        public decimal RevenueM { get; set; }
        public decimal ExpenseM { get; set; }
    }

    public sealed class ReportDef
    {
        public string Title { get; set; } = "";
        public string Category { get; set; } = "";
        public string Description { get; set; } = "";
        public string Formats { get; set; } = "";
        public string Schedule { get; set; } = "";
        public string LastRun { get; set; } = "";
        public bool Favorite { get; set; }
    }

    public sealed class Approval
    {
        public string Title { get; set; } = "";
        public string Module { get; set; } = "";
        public string Meta { get; set; } = "";
        public string Amount { get; set; } = "";
        public bool Urgent { get; set; }
    }

    public sealed class AppNotification
    {
        public DateTime Time { get; set; }
        public string Title { get; set; } = "";
        public string Detail { get; set; } = "";
        public string Kind { get; set; } = "";
        public bool Unread { get; set; }
    }

    public sealed class Kpi
    {
        public string Label { get; set; } = "";
        public string Value { get; set; } = "";
        public string Footnote { get; set; } = "";
        public string Tone { get; set; } = "neutral"; // neutral, good, warn, bad
        public double[]? Trend { get; set; }
    }

    // ------------------------------------------------------------------ Kriz simülatörü
    public sealed class CrisisScenario
    {
        public string EventType { get; set; } = "Meydan kapanması";
        public string Airport { get; set; } = "TZX";
        public DateTime StartLocal { get; set; }
        public int DurationHours { get; set; } = 3;
        public bool ConsiderFtl { get; set; } = true;
        public bool RebookConnections { get; set; } = true;
    }

    public sealed class CrisisImpact
    {
        public List<Flight> AffectedFlights { get; } = new();
        public List<string> AffectedAircraft { get; } = new();
        public int CrewAffected { get; set; }
        public int CrewFtlBreaches { get; set; }
        public int PassengersAffected { get; set; }
        public int MissedConnections { get; set; }
        public List<RecoveryPlan> Plans { get; } = new();
    }

    public sealed class RecoveryPlan
    {
        public string Code { get; set; } = "";
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public decimal CostTry { get; set; }
        public int AverageDelayMinutes { get; set; }
        public int PassengersAffected { get; set; }
        public int CrewBreaches { get; set; }
        public int SatisfactionScore { get; set; }
        public bool Recommended { get; set; }
    }

    // ------------------------------------------------------------------ Yolcu tarafı
    public sealed class PassengerTrip
    {
        public string UserId { get; set; } = "";
        public string Pnr { get; set; } = "";
        public string FlightNo { get; set; } = "";
        public string From { get; set; } = "";
        public string FromCity { get; set; } = "";
        public string To { get; set; } = "";
        public string ToCity { get; set; } = "";
        public DateTime Departure { get; set; }
        public DateTime Arrival { get; set; }
        public string Cabin { get; set; } = "";
        public string Seats { get; set; } = "";
        public int Passengers { get; set; }
        public bool Upcoming { get; set; }
        public string Status { get; set; } = "";
    }

    public sealed class Destination
    {
        public string Name { get; set; } = "";
        public string Subtitle { get; set; } = "";
        public string Tag { get; set; } = "";
        public bool Domestic { get; set; }
        public string ColorTop { get; set; } = "#5FB8BC";
        public string ColorBottom { get; set; } = "#10283F";
        public string PriceText { get; set; } = "₺[FİYAT]";
    }

    public sealed class MilesActivity
    {
        public string UserId { get; set; } = "";
        public string Title { get; set; } = "";
        public DateTime Date { get; set; }
        public int Miles { get; set; }
    }

    public enum ChatSender { Assistant, User }

    public sealed class ChatMessage
    {
        public ChatSender Sender { get; set; }
        public string Text { get; set; } = "";
        public string? Attachment { get; set; } // "flight", "dates"
        public DateTime Time { get; set; } = DateTime.Now;
        public List<string> Sources { get; } = new();
        /// <summary>Balonun altındaki düğmeler: etiket ve uygulama komutu (ör. "search:VAN").</summary>
        public List<(string Label, string Command)> Actions { get; } = new();
    }
}
