using RutaSV.Application.Catalog.DTO;
using RutaSV.Application.Catalog.Repository;
using RutaSV.Domain.Catalog.Model;

namespace RutaSV.Application.Catalog.Service;

public interface IDiscoverService
{
    Task<IReadOnlyList<UpcomingExperienceDto>> GetUpcomingAsync(
        DateOnly? from, DateOnly? to, int? maxSpots, int limit, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ComingSoonExperienceDto>> GetComingSoonAsync(int limit, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<FamilyExperienceDto>> GetFamilyFriendlyAsync(int limit, CancellationToken cancellationToken = default);
}

public sealed class DiscoverService(IDiscoverRepository discoverRepository) : IDiscoverService
{
    private const int MaxLimit = 30;
    private const int MaxRangeDays = 90;
    private const short FamilyMaxMinAge = 12;

    // Próximamente son experiencias cuya primera salida es después de esta semana
    // y dentro del próximo mes (su publicidad empieza un mes antes).
    private const int ComingSoonFromDays = 8;
    private const int ComingSoonToDays = 30;

    private static DateTime LocalNow => DateTime.UtcNow.AddHours(-6);

    public async Task<IReadOnlyList<UpcomingExperienceDto>> GetUpcomingAsync(
        DateOnly? from,
        DateOnly? to,
        int? maxSpots,
        int limit,
        CancellationToken cancellationToken = default)
    {
        DateOnly today = DateOnly.FromDateTime(LocalNow);
        DateOnly start = from.HasValue && from.Value > today ? from.Value : today;
        DateOnly end = to ?? start.AddDays(7);
        if (end < start)
        {
            end = start;
        }

        if (end > start.AddDays(MaxRangeDays))
        {
            end = start.AddDays(MaxRangeDays);
        }

        int? spotsLimit = maxSpots.HasValue ? Math.Clamp(maxSpots.Value, 1, 50) : null;

        IReadOnlyList<Availability> nextDepartures = await GetNextDeparturesAsync(start, end, spotsLimit, cancellationToken);

        return nextDepartures
            .Take(ClampLimit(limit))
            .Select(a => new UpcomingExperienceDto(
                ExperienceSummaryMapper.Map(a.Experience!),
                a.Id,
                a.Date,
                a.StartTime,
                a.EndTime,
                a.TotalCapacity - a.ReservedCapacity,
                a.TotalCapacity))
            .ToList();
    }

    public async Task<IReadOnlyList<ComingSoonExperienceDto>> GetComingSoonAsync(
        int limit,
        CancellationToken cancellationToken = default)
    {
        DateOnly today = DateOnly.FromDateTime(LocalNow);

        // Se busca desde hoy para descartar las que ya tienen salidas esta semana.
        IReadOnlyList<Availability> nextDepartures = await GetNextDeparturesAsync(
            today, today.AddDays(ComingSoonToDays), null, cancellationToken);

        return nextDepartures
            .Where(a => a.Date >= today.AddDays(ComingSoonFromDays))
            .Take(ClampLimit(limit))
            .Select(a => new ComingSoonExperienceDto(
                ExperienceSummaryMapper.Map(a.Experience!),
                a.Date,
                a.StartTime,
                a.Date.DayNumber - today.DayNumber))
            .ToList();
    }

    public async Task<IReadOnlyList<FamilyExperienceDto>> GetFamilyFriendlyAsync(
        int limit,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Experience> experiences = await discoverRepository.GetFamilyFriendlyAsync(
            FamilyMaxMinAge, ClampLimit(limit), cancellationToken);

        return experiences
            .Select(e => new FamilyExperienceDto(ExperienceSummaryMapper.Map(e), e.MinAge))
            .ToList();
    }

    // La salida más próxima de cada experiencia que aún no empezó, en orden de fecha.
    private async Task<IReadOnlyList<Availability>> GetNextDeparturesAsync(
        DateOnly from,
        DateOnly to,
        int? maxSpots,
        CancellationToken cancellationToken)
    {
        DateTime now = LocalNow;
        DateOnly today = DateOnly.FromDateTime(now);
        TimeOnly currentTime = TimeOnly.FromDateTime(now);

        IReadOnlyList<Availability> availabilities = await discoverRepository.GetOpenAvailabilitiesAsync(
            from, to, maxSpots, cancellationToken);

        return availabilities
            .Where(a => a.Experience is not null)
            .Where(a => a.Date > today || a.StartTime > currentTime)
            .GroupBy(a => a.ExperienceId)
            .Select(g => g.First())
            .ToList();
    }

    private static int ClampLimit(int limit) => Math.Clamp(limit, 1, MaxLimit);
}
