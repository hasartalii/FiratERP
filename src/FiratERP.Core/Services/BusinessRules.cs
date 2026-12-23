namespace FiratERP.Core.Logic
{
    /// <summary>
    /// Yolcuya gösterilen ticari kurallar tek yerde. ÖRNEK değerlerdir: şirketin onaylı tarifesiyle değiştirilmelidir.
    /// </summary>
    public static class BusinessRules
    {
        public const int BaggageKg = 23;
        public const int CabinBagKg = 8;
        public const decimal DateChangeFee = 450m;
        public const int GoldMiles = 25_000, GoldFlights = 20;
        public const int EliteMiles = 45_000, EliteFlights = 40;
        public const int AwardTicketFrom = 7_500;
        public const decimal ExtraBagPerKg = 45m, Insurance = 189m, ExtraLegroom = 350m, CancelFee = 600m;
        public const int MilesPerLira = 6, CheckInOpensHours = 24, CheckInClosesMinutes = 60;
    }
}
