namespace RutaSV.Application.Catalog.DTO;

// Próxima salida con cupos de una experiencia
public sealed record UpcomingExperienceDto(
    ExperienceSummaryDto Experience,
    Guid AvailabilityId,
    DateOnly NextDate,
    TimeOnly StartTime,
    TimeOnly? EndTime,
    int AvailableSpots,
    int TotalCapacity);

// Experiencia que empieza pronto
public sealed record ComingSoonExperienceDto(
    ExperienceSummaryDto Experience,
    DateOnly StartDate,
    TimeOnly StartTime,
    int DaysUntilStart);

// Experiencia apta para familias y grupos.
public sealed record FamilyExperienceDto(
    ExperienceSummaryDto Experience,
    short? MinAge);
