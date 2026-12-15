using RutaSV.Application.Bookings.DTO;

namespace RutaSV.Application.Bookings.Repository;

public interface IOperatorReportRepository
{
    // Reservas activas (no canceladas ni rechazadas) cuya visita cae entre dos fechas.
    // operatorId null = todas las empresas (administrador).
    Task<IReadOnlyList<AttendanceReservationRow>> GetActiveReservationsAsync(
        Guid? operatorId,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken = default);
}
