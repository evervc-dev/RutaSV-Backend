using Microsoft.EntityFrameworkCore;

using RutaSV.Application.Bookings.DTO;
using RutaSV.Application.Bookings.Repository;
using RutaSV.Domain.Bookings.Enum;
using RutaSV.Domain.Bookings.Model;
using RutaSV.Infrastructure.Persistence;

namespace RutaSV.Infrastructure.Repositories;

public sealed class OperatorReportRepository(ApplicationDbContext dbContext) : IOperatorReportRepository
{
    public async Task<IReadOnlyList<AttendanceReservationRow>> GetActiveReservationsAsync(
        Guid? operatorId,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Reservation> query = dbContext.Reservations
            .AsNoTracking()
            .Where(r =>
                r.Status != ReservationStatus.CANCELADA
                && r.Status != ReservationStatus.RECHAZADA
                && r.Availability != null
                && r.Availability.Date >= from
                && r.Availability.Date <= to
                && r.Experience != null
                && r.Experience.Company != null);

        if (operatorId.HasValue)
        {
            Guid id = operatorId.Value;
            query = query.Where(r => r.Experience!.Company!.OperatorId == id);
        }

        return await query
            .Select(r => new AttendanceReservationRow(
                r.Availability!.Date,
                r.ExperienceId,
                r.Experience!.Title,
                r.PeopleCount))
            .ToListAsync(cancellationToken);
    }
}
