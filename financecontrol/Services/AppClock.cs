namespace FinanceControl.Services
{
    /// <summary>Datas no fuso do Brasil e conversão para o que o Postgres espera (UTC).</summary>
    public static class AppClock
    {
        private static readonly TimeZoneInfo Brazil = FindBrazil();

        private static TimeZoneInfo FindBrazil()
        {
            foreach (var id in new[] { "America/Sao_Paulo", "E. South America Standard Time" })
            {
                try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
                catch (TimeZoneNotFoundException) { }
                catch (InvalidTimeZoneException) { }
            }
            return TimeZoneInfo.CreateCustomTimeZone("BRT", TimeSpan.FromHours(-3), "BRT", "BRT");
        }

        public static DateOnly TodayInBrazil() =>
            DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Brazil));

        public static (int Year, int Month) CurrentMonth()
        {
            var today = TodayInBrazil();
            return (today.Year, today.Month);
        }

        /// <summary>Meio-dia UTC: o dia não muda quando o front mostra em horário de Brasília.</summary>
        public static DateTime ToStoredDate(DateOnly date) =>
            DateTime.SpecifyKind(date.ToDateTime(new TimeOnly(12, 0)), DateTimeKind.Utc);

        public static (DateTime Start, DateTime End) MonthRange(int year, int month)
        {
            var start = new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc);
            return (start, start.AddMonths(1));
        }

        public static (int Year, int Month) AddMonths(int year, int month, int delta)
        {
            var d = new DateTime(year, month, 1).AddMonths(delta);
            return (d.Year, d.Month);
        }

        public static bool IsValidMonth(int year, int month) => year is >= 2000 and <= 2100 && month is >= 1 and <= 12;
    }
}
