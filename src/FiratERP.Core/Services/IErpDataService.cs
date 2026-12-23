using System;
using System.Collections.Generic;
using FiratERP.Core.Logic;
using FiratERP.Core.Models;

namespace FiratERP.Core.Services
{
    /// <summary>
    /// Uygulamanın tüm veri ihtiyacı bu arayüzden geçer.
    /// Şu an <see cref="SampleErpDataService"/> (bellek içi örnek veri) kullanılıyor.
    /// MSSQL'e geçişte aynı arayüzü uygulayan bir SqlErpDataService yazılıp
    /// <see cref="ServiceLocator"/> içinde değiştirilmesi yeterlidir.
    /// </summary>
    public interface IErpDataService
    {
        DateTime OperationClock { get; }

        // Kimlik
        IReadOnlyList<AppUser> Users { get; }
        IReadOnlyList<RoleDef> Roles { get; }
        IReadOnlyList<PermissionRow> PermissionsFor(string role);
        IReadOnlyList<AuditEntry> AuditLog { get; }

        // Operasyon
        IReadOnlyList<Flight> DailyFlights { get; }
        IReadOnlyList<LiveFlight> LiveFlights { get; }
        /// <summary>Tarifeye göre canlı trafik simülasyonu.</summary>
        LiveTraffic Traffic { get; }
        IReadOnlyList<Airport> Airports { get; }
        IReadOnlyList<Alert> Alerts { get; }
        IReadOnlyList<Notam> Notams { get; }
        IReadOnlyList<WinterAirportStatus> WinterStatus { get; }
        IReadOnlyList<DeicingJob> DeicingQueue { get; }
        IReadOnlyList<ShiftItem> ShiftItems { get; }
        IReadOnlyList<TurnaroundTask> TurnaroundTasks { get; }
        IReadOnlyList<ActiveTurnaround> ActiveTurnarounds { get; }
        IReadOnlyList<Equipment> GroundEquipment { get; }
        IReadOnlyList<double> OtpLast14Days { get; }

        // Teknik
        IReadOnlyList<Aircraft> Fleet { get; }
        IReadOnlyList<WorkOrderStep> AogSteps { get; }
        IReadOnlyList<SafetyReport> SafetyReports { get; }

        // Personel
        IReadOnlyList<CrewMember> Crew { get; }
        IReadOnlyList<CrewDuty> CrewDuties { get; }
        IReadOnlyList<Employee> Employees { get; }
        IReadOnlyList<LeaveRequest> LeaveRequests { get; }

        // Ticari ve finans
        IReadOnlyList<Booking> Bookings { get; }
        IReadOnlyList<CostCenter> CostCenters { get; }
        IReadOnlyList<MonthlyFinance> MonthlyFinance { get; }
        IReadOnlyList<(string Channel, decimal RevenueM)> RevenueByChannel { get; }
        IReadOnlyList<ReportDef> Reports { get; }
        IReadOnlyList<Approval> Approvals { get; }
        IReadOnlyList<AppNotification> Notifications { get; }

        // Yolcu
        IReadOnlyList<PassengerTrip> TripsFor(string userId);
        IReadOnlyList<Destination> Destinations { get; }
        IReadOnlyList<MilesActivity> MilesActivityFor(string userId);
    }

    /// <summary>Basit servis bulucu. Uygulama açılışında bir kez yapılandırılır.</summary>
    public static class ServiceLocator
    {
        private static IErpDataService? _data;
        public static IErpDataService Data => _data ??= new SampleErpDataService();
        public static void Use(IErpDataService service) => _data = service;
    }
}
