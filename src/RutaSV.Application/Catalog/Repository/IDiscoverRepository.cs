using RutaSV.Domain.Catalog.Model;

namespace RutaSV.Application.Catalog.Repository;

public interface IDiscoverRepository
{
    // Salidas ABIERTAS con cupos entre dos fechas, ordenadas por fecha y hora,
    // solo de experiencias públicas. maxSpots limita a las que tienen pocos cupos.
    Task<IReadOnlyList<Availability>> GetOpenAvailabilitiesAsync(
        DateOnly from,
        DateOnly to,
        int? maxSpots,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Experience>> GetFamilyFriendlyAsync(
        short maxMinAge,
        int limit,
        CancellationToken cancellationToken = default);
}
