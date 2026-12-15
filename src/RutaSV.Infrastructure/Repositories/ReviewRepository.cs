using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using RutaSV.Application.Reviews.Repository;
using RutaSV.Domain.Reviews.Enum;
using RutaSV.Domain.Reviews.Model;
using RutaSV.Infrastructure.Persistence;

namespace RutaSV.Infrastructure.Repositories;

public sealed class ReviewRepository(ApplicationDbContext dbContext) : IReviewRepository
{
    private IQueryable<Review> BaseDetailQuery()
    {
        return dbContext.Reviews
            .Include(r => r.Experience)
                .ThenInclude(e => e!.Company)
            .Include(r => r.Visitor)
            .Include(r => r.Reservation);
    }

    public Task<Review?> GetByIdWithDetailsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return BaseDetailQuery().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
    }

    public Task<bool> ExistsByReservationIdAsync(Guid reservationId, CancellationToken cancellationToken = default)
    {
        return dbContext.Reviews.AnyAsync(r => r.ReservationId == reservationId, cancellationToken);
    }

    public async Task<IReadOnlyList<Review>> GetByVisitorIdAsync(Guid visitorId, CancellationToken cancellationToken = default)
    {
        return await BaseDetailQuery()
            .AsNoTracking()
            .Where(r => r.VisitorId == visitorId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Review>> GetVisibleByOperatorAsync(
        Guid operatorId,
        Guid? experienceId = null,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Review> query = BuildOperatorVisibleQuery(operatorId, experienceId, null, fromUtc, toUtc);
        return await query
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<(IReadOnlyList<Review> Items, int TotalRecords)> GetVisibleByOperatorPagedAsync(
        Guid operatorId,
        int pageNumber,
        int pageSize,
        Guid? experienceId = null,
        short? rating = null,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Review> query = BuildOperatorVisibleQuery(operatorId, experienceId, rating, fromUtc, toUtc);

        int total = await query.CountAsync(cancellationToken);
        List<Review> items = await query
            .OrderByDescending(r => r.CreatedAt)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    public async Task<(IReadOnlyList<Review> Items, int TotalRecords)> GetVisibleByExperiencePagedAsync(
        Guid experienceId,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Review> query = BaseDetailQuery()
            .AsNoTracking()
            .Where(r => r.ExperienceId == experienceId && r.Status == ReviewStatus.VISIBLE);

        int total = await query.CountAsync(cancellationToken);
        List<Review> items = await query
            .OrderByDescending(r => r.CreatedAt)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    public async Task<(decimal AverageRating, int TotalReviews)> GetExperienceRatingSummaryAsync(
        Guid experienceId,
        CancellationToken cancellationToken = default)
    {
        List<short> ratings = await dbContext.Reviews
            .AsNoTracking()
            .Where(r => r.ExperienceId == experienceId && r.Status == ReviewStatus.VISIBLE)
            .Select(r => r.Rating)
            .ToListAsync(cancellationToken);

        if (ratings.Count == 0)
        {
            return (0m, 0);
        }

        decimal average = (decimal)ratings.Average(r => r);
        return (average, ratings.Count);
    }

    public Task AddAsync(Review review, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        dbContext.Entry(review).State = EntityState.Added;
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Review review, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        dbContext.Entry(review).State = EntityState.Modified;
        return Task.CompletedTask;
    }

    public async Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken = default)
    {
        await using IDbContextTransaction tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        await operation(cancellationToken);
        await tx.CommitAsync(cancellationToken);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        _ = await dbContext.SaveChangesAsync(cancellationToken);
    }

    private IQueryable<Review> BuildOperatorVisibleQuery(
        Guid operatorId,
        Guid? experienceId,
        short? rating,
        DateTime? fromUtc,
        DateTime? toUtc)
    {
        IQueryable<Review> query = BaseDetailQuery()
            .AsNoTracking()
            .Where(r => r.Status == ReviewStatus.VISIBLE
                && r.Experience != null
                && r.Experience.DeletedAt == null
                && r.Experience.Company != null
                && r.Experience.Company.DeletedAt == null
                && r.Experience.Company.OperatorId == operatorId);

        if (experienceId.HasValue)
        {
            query = query.Where(r => r.ExperienceId == experienceId.Value);
        }

        if (rating.HasValue)
        {
            query = query.Where(r => r.Rating == rating.Value);
        }

        if (fromUtc.HasValue)
        {
            query = query.Where(r => r.CreatedAt >= fromUtc.Value);
        }

        if (toUtc.HasValue)
        {
            query = query.Where(r => r.CreatedAt <= toUtc.Value);
        }

        return query;
    }
}
