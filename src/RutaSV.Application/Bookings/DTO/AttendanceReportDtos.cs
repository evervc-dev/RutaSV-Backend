namespace RutaSV.Application.Bookings.DTO;

// Reserva activa vista desde el reporte de afluencia (fecha de la visita y personas).
public sealed record AttendanceReservationRow(
    DateOnly VisitDate,
    Guid ExperienceId,
    string ExperienceTitle,
    int PeopleCount);

// Reservas y visitantes de un día, semana (inicia lunes) o mes (día 1).
public sealed record AttendanceByDateDto(
    DateOnly Date,
    int Reservations,
    int Visitors);

public sealed record AttendanceByExperienceDto(
    Guid Id,
    string Name,
    int Reservations,
    int Visitors);

// 0 = domingo … 6 = sábado.
public sealed record AttendanceByWeekdayDto(
    int DayOfWeek,
    int Reservations,
    int Visitors);

public sealed record AttendanceReportDto(
    string Granularity,
    string Period,
    DateOnly From,
    DateOnly To,
    int TotalReservations,
    int TotalVisitors,
    IReadOnlyList<AttendanceByDateDto> ByDate,
    IReadOnlyList<AttendanceByDateDto> TopDates,
    IReadOnlyList<AttendanceByExperienceDto> ByExperience,
    IReadOnlyList<AttendanceByWeekdayDto> ByWeekday);
