using RutaSV.Application.Bookings.DTO;
using RutaSV.Application.Bookings.Repository;

namespace RutaSV.Application.Bookings.Service;

public interface IOperatorReportService
{
    Task<AttendanceReportDto> GetAttendanceAsync(
        Guid userId,
        bool isAdmin,
        string? granularity,
        string? period,
        CancellationToken cancellationToken = default);
}

// Afluencia del operador: reservas y visitantes por fecha de visita, por experiencia
// y por día de la semana, con las fechas más concurridas.
public sealed class OperatorReportService(IOperatorReportRepository reportRepository) : IOperatorReportService
{
    private const int TopDatesCount = 5;

    private static readonly Dictionary<string, int> PeriodDays = new()
    {
        ["7d"] = 7,
        ["30d"] = 30,
        ["90d"] = 90,
        ["1y"] = 365,
    };

    public async Task<AttendanceReportDto> GetAttendanceAsync(
        Guid userId,
        bool isAdmin,
        string? granularity,
        string? period,
        CancellationToken cancellationToken = default)
    {
        string unit = granularity?.Trim().ToLowerInvariant() switch
        {
            "week" => "week",
            "month" => "month",
            _ => "day",
        };
        string range = period is not null && PeriodDays.ContainsKey(period) ? period : "30d";
        int days = PeriodDays[range];

        // El período cubre los últimos N días y las visitas ya reservadas de los próximos N días.
        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-6));
        DateOnly from = today.AddDays(-days);
        DateOnly to = today.AddDays(days);

        IReadOnlyList<AttendanceReservationRow> rows = await reportRepository.GetActiveReservationsAsync(
            isAdmin ? null : userId, from, to, cancellationToken);

        List<AttendanceByDateDto> byDate = rows
            .GroupBy(r => PeriodStart(r.VisitDate, unit))
            .Select(g => new AttendanceByDateDto(g.Key, g.Count(), g.Sum(r => r.PeopleCount)))
            .OrderBy(d => d.Date)
            .ToList();

        List<AttendanceByDateDto> topDates = rows
            .GroupBy(r => r.VisitDate)
            .Select(g => new AttendanceByDateDto(g.Key, g.Count(), g.Sum(r => r.PeopleCount)))
            .OrderByDescending(d => d.Visitors)
            .ThenByDescending(d => d.Reservations)
            .ThenBy(d => d.Date)
            .Take(TopDatesCount)
            .ToList();

        List<AttendanceByExperienceDto> byExperience = rows
            .GroupBy(r => new { r.ExperienceId, r.ExperienceTitle })
            .Select(g => new AttendanceByExperienceDto(
                g.Key.ExperienceId, g.Key.ExperienceTitle, g.Count(), g.Sum(r => r.PeopleCount)))
            .OrderByDescending(e => e.Visitors)
            .ThenBy(e => e.Name)
            .ToList();

        List<AttendanceByWeekdayDto> byWeekday = Enumerable.Range(0, 7)
            .Select(day =>
            {
                List<AttendanceReservationRow> matches = rows.Where(r => (int)r.VisitDate.DayOfWeek == day).ToList();
                return new AttendanceByWeekdayDto(day, matches.Count, matches.Sum(r => r.PeopleCount));
            })
            .ToList();

        return new AttendanceReportDto(
            unit,
            range,
            from,
            to,
            rows.Count,
            rows.Sum(r => r.PeopleCount),
            byDate,
            topDates,
            byExperience,
            byWeekday);
    }

    private static DateOnly PeriodStart(DateOnly date, string unit) => unit switch
    {
        "week" => date.AddDays(-(((int)date.DayOfWeek + 6) % 7)),
        "month" => new DateOnly(date.Year, date.Month, 1),
        _ => date,
    };
}
