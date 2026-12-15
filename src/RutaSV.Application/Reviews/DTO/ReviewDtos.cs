namespace RutaSV.Application.Reviews.DTO;

public sealed record StarDistributionItemDto(
    int Stars,
    int Count,
    decimal Percentage);

public sealed record ExperienceReviewKpiItemDto(
    Guid ExperienceId,
    string ExperienceTitle,
    int TotalReviews,
    decimal? AverageRating,
    bool HasData);

public sealed record OperatorReviewKpisDto(
    bool HasData,
    decimal? AverageRating,
    int TotalReviews,
    int RespondedReviews,
    decimal? ResponseRatePercentage,
    string Period,
    DateTime? FromUtc,
    DateTime? ToUtc,
    Guid? ExperienceId,
    string? ExperienceTitle,
    IReadOnlyList<StarDistributionItemDto> StarDistribution,
    IReadOnlyList<ExperienceReviewKpiItemDto> ByExperience);

public sealed record GetOperatorReviewKpisQuery(
    Guid? ExperienceId = null,
    string? Period = "all",
    DateOnly? From = null,
    DateOnly? To = null);

public sealed record GetOperatorReviewsQuery(
    int PageNumber = 1,
    int PageSize = 20,
    Guid? ExperienceId = null,
    short? Rating = null,
    string? Period = "all",
    DateOnly? From = null,
    DateOnly? To = null);

public sealed record ReviewDto(
    Guid Id,
    Guid ReservationId,
    Guid ExperienceId,
    string ExperienceTitle,
    Guid VisitorId,
    string VisitorName,
    short Rating,
    string? Title,
    string? Comment,
    string Status,
    string? OperatorReply,
    DateTime? RepliedAt,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record CreateReviewRequest(
    short Rating,
    string? Title = null,
    string? Comment = null);

public sealed record ReplyReviewRequest(
    string Reply);
