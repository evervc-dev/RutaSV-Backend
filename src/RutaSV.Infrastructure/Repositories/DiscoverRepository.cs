using Microsoft.EntityFrameworkCore;

using RutaSV.Application.Catalog.Repository;
using RutaSV.Domain.Catalog.Enum;
using RutaSV.Domain.Catalog.Model;
using RutaSV.Domain.Identity.Enum;
using RutaSV.Infrastructure.Persistence;

namespace RutaSV.Infrastructure.Repositories;

public sealed class DiscoverRepository(ApplicationDbContext dbContext) : IDiscoverRepository
{
    public async Task<IReadOnlyList<Availability>> GetOpenAvailabilitiesAsync(
        DateOnly from,
        DateOnly to,
        int? maxSpots,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Availability> query = dbContext.Availabilities
            .AsNoTracking()
            .Include(a => a.Experience!).ThenInclude(e => e.Company)
            .Include(a => a.Experience!).ThenInclude(e => e.Municipality!).ThenInclude(m => m.Department)
            .Include(a => a.Experience!).ThenInclude(e => e.Categories).ThenInclude(ec => ec.Category)
            .Include(a => a.Experience!).ThenInclude(e => e.Images.Where(i => i.RemovedAt == null))
            .Where(a =>
                a.Status == AvailabilityStatus.ABIERTA
                && a.Date >= from
                && a.Date <= to
                && a.TotalCapacity - a.ReservedCapacity > 0
                && a.Experience != null
                && a.Experience.DeletedAt == null
                && a.Experience.Status == ExperienceStatus.PUBLICADA
                && a.Experience.Company != null
                && a.Experience.Company.DeletedAt == null
                && a.Experience.Company.Status == CompanyStatus.APROBADA
                && (a.Experience.Company.Operator == null || a.Experience.Company.Operator.Status == UserStatus.ACTIVO));

        if (maxSpots.HasValue)
        {
            int limit = maxSpots.Value;
            query = query.Where(a =>
                a.Experience!.HasLimitedCapacity
                && a.ReservedCapacity > 0
                && a.TotalCapacity - a.ReservedCapacity <= limit);
        }

        return await query
            .OrderBy(a => a.Date)
            .ThenBy(a => a.StartTime)
            .Take(300)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Experience>> GetFamilyFriendlyAsync(
        short maxMinAge,
        int limit,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Experiences
            .AsNoTracking()
            .Include(e => e.Company)
            .Include(e => e.Municipality!).ThenInclude(m => m.Department)
            .Include(e => e.Categories).ThenInclude(ec => ec.Category)
            .Include(e => e.Images.Where(i => i.RemovedAt == null))
            .Where(e =>
                e.DeletedAt == null
                && e.Status == ExperienceStatus.PUBLICADA
                && e.Company != null
                && e.Company.DeletedAt == null
                && e.Company.Status == CompanyStatus.APROBADA
                && (e.Company.Operator == null || e.Company.Operator.Status == UserStatus.ACTIVO)
                && (e.MinAge == null || e.MinAge <= maxMinAge)
                && (e.Difficulty == null || e.Difficulty != DifficultyLevel.DIFICIL)
                && (!e.HasLimitedCapacity || e.MaxPeople == null || e.MaxPeople >= 4))
            .OrderByDescending(e => e.AverageRating)
            .ThenByDescending(e => e.TotalReviews)
            .ThenByDescending(e => e.PublishedAt)
            .Take(limit)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);
    }
}
