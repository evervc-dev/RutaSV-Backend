using RutaSV.Domain.Reviews.Model;

namespace RutaSV.Application.Reviews.Repository;

public interface IReviewRepository
{
    Task<Review?> GetByIdWithDetailsAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> ExistsByReservationIdAsync(Guid reservationId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Review>> GetByVisitorIdAsync(Guid visitorId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Review>> GetVisibleByOperatorAsync(
        Guid operatorId,
        Guid? experienceId = null,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<Review> Items, int TotalRecords)> GetVisibleByOperatorPagedAsync(
        Guid operatorId,
        int pageNumber,
        int pageSize,
        Guid? experienceId = null,
        short? rating = null,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<Review> Items, int TotalRecords)> GetVisibleByExperiencePagedAsync(
        Guid experienceId,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task<(decimal AverageRating, int TotalReviews)> GetExperienceRatingSummaryAsync(
        Guid experienceId,
        CancellationToken cancellationToken = default);
    Task AddAsync(Review review, CancellationToken cancellationToken = default);
    Task UpdateAsync(Review review, CancellationToken cancellationToken = default);
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> operation, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
