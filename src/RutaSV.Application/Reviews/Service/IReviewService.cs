using RutaSV.Application.Common.DTO;
using RutaSV.Application.Reviews.DTO;

namespace RutaSV.Application.Reviews.Service;

public interface IReviewService
{
    Task<OperatorReviewKpisDto> GetOperatorReviewKpisAsync(
        Guid operatorId,
        GetOperatorReviewKpisQuery query,
        CancellationToken cancellationToken = default);

    Task<PagedResponse<ReviewDto>> GetOperatorReviewsAsync(
        Guid operatorId,
        GetOperatorReviewsQuery query,
        CancellationToken cancellationToken = default);

    Task<PagedResponse<ReviewDto>> GetExperiencePublicReviewsAsync(
        Guid experienceId,
        int pageNumber = 1,
        int pageSize = 10,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ReviewDto>> GetMyReviewsAsync(
        Guid visitorId,
        CancellationToken cancellationToken = default);

    Task<ReviewDto> CreateReviewAsync(
        Guid visitorId,
        Guid reservationId,
        CreateReviewRequest request,
        CancellationToken cancellationToken = default);

    Task<ReviewDto> ReplyToReviewAsync(
        Guid operatorId,
        Guid reviewId,
        ReplyReviewRequest request,
        CancellationToken cancellationToken = default);
}
