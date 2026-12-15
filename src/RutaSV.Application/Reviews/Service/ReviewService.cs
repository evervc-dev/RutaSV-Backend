using FluentValidation;

using RutaSV.Application.Bookings.Repository;
using RutaSV.Application.Bookings.Service;
using RutaSV.Application.Catalog.Repository;
using RutaSV.Application.Common.DTO;
using RutaSV.Application.Reviews.DTO;
using RutaSV.Application.Reviews.Repository;
using RutaSV.Domain.Bookings.Enum;
using RutaSV.Domain.Bookings.Model;
using RutaSV.Domain.Catalog.Exception;
using RutaSV.Domain.Catalog.Model;
using RutaSV.Domain.Reviews.Enum;
using RutaSV.Domain.Reviews.Exception;
using RutaSV.Domain.Reviews.Model;

namespace RutaSV.Application.Reviews.Service;

public sealed class ReviewService(
    IReviewRepository reviewRepository,
    IExperienceRepository experienceRepository,
    IReservationRepository reservationRepository,
    IValidator<GetOperatorReviewKpisQuery> kpisQueryValidator,
    IValidator<GetOperatorReviewsQuery> operatorReviewsQueryValidator,
    IValidator<CreateReviewRequest> createValidator,
    IValidator<ReplyReviewRequest> replyValidator) : IReviewService
{
    public async Task<OperatorReviewKpisDto> GetOperatorReviewKpisAsync(
        Guid operatorId,
        GetOperatorReviewKpisQuery query,
        CancellationToken cancellationToken = default)
    {
        await kpisQueryValidator.ValidateAndThrowAsync(query, cancellationToken);

        Experience? targetExperience = null;
        if (query.ExperienceId.HasValue)
        {
            targetExperience = await experienceRepository.GetByIdWithDetailsAsync(
                query.ExperienceId.Value,
                cancellationToken)
                ?? throw new ExperienceNotFoundException(query.ExperienceId.Value);

            if (targetExperience.Company is null || targetExperience.Company.OperatorId != operatorId)
            {
                throw new ReviewAccessDeniedException(
                    "Solo puedes consultar KPIs de reseñas de experiencias pertenecientes a tu propio negocio.");
            }
        }

        (string resolvedPeriod, DateTime? fromUtc, DateTime? toUtc) = ResolvePeriodBounds(
            query.Period,
            query.From,
            query.To,
            DateTime.UtcNow);

        // Regla de negocio: solo cuentan las reseñas visibles del propio negocio del operador.
        IReadOnlyList<Review> reviews = await reviewRepository.GetVisibleByOperatorAsync(
            operatorId,
            query.ExperienceId,
            fromUtc,
            toUtc,
            cancellationToken);

        IReadOnlyList<Experience> operatorExperiences = targetExperience is not null
            ? [targetExperience]
            : (await experienceRepository.GetByOperatorPagedAsync(
                operatorId,
                pageNumber: 1,
                pageSize: 200,
                cancellationToken: cancellationToken)).Items;

        return BuildKpisDto(
            reviews,
            operatorExperiences,
            resolvedPeriod,
            fromUtc,
            toUtc,
            targetExperience);
    }

    public async Task<PagedResponse<ReviewDto>> GetOperatorReviewsAsync(
        Guid operatorId,
        GetOperatorReviewsQuery query,
        CancellationToken cancellationToken = default)
    {
        await operatorReviewsQueryValidator.ValidateAndThrowAsync(query, cancellationToken);

        if (query.ExperienceId.HasValue)
        {
            Experience experience = await experienceRepository.GetByIdWithDetailsAsync(
                query.ExperienceId.Value,
                cancellationToken)
                ?? throw new ExperienceNotFoundException(query.ExperienceId.Value);

            if (experience.Company is null || experience.Company.OperatorId != operatorId)
            {
                throw new ReviewAccessDeniedException(
                    "Solo puedes consultar las reseñas de experiencias pertenecientes a tu propio negocio.");
            }
        }

        (_, DateTime? fromUtc, DateTime? toUtc) = ResolvePeriodBounds(
            query.Period,
            query.From,
            query.To,
            DateTime.UtcNow);

        (IReadOnlyList<Review> items, int totalRecords) = await reviewRepository.GetVisibleByOperatorPagedAsync(
            operatorId,
            query.PageNumber,
            query.PageSize,
            query.ExperienceId,
            query.Rating,
            fromUtc,
            toUtc,
            cancellationToken);

        int totalPages = totalRecords == 0
            ? 0
            : (int)Math.Ceiling((double)totalRecords / query.PageSize);

        return new PagedResponse<ReviewDto>(
            items.Select(MapToDto).ToList(),
            totalRecords,
            totalPages,
            query.PageNumber,
            query.PageSize);
    }

    public async Task<PagedResponse<ReviewDto>> GetExperiencePublicReviewsAsync(
        Guid experienceId,
        int pageNumber = 1,
        int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        int normalizedPage = Math.Max(1, pageNumber);
        int normalizedPageSize = Math.Clamp(pageSize, 1, 50);

        Experience? experience = await experienceRepository.GetByIdWithDetailsAsync(experienceId, cancellationToken);
        if (experience is null)
        {
            throw new ExperienceNotFoundException(experienceId);
        }

        (IReadOnlyList<Review> items, int totalRecords) = await reviewRepository.GetVisibleByExperiencePagedAsync(
            experienceId,
            normalizedPage,
            normalizedPageSize,
            cancellationToken);

        int totalPages = totalRecords == 0
            ? 0
            : (int)Math.Ceiling((double)totalRecords / normalizedPageSize);

        return new PagedResponse<ReviewDto>(
            items.Select(MapToDto).ToList(),
            totalRecords,
            totalPages,
            normalizedPage,
            normalizedPageSize);
    }

    public async Task<IReadOnlyList<ReviewDto>> GetMyReviewsAsync(
        Guid visitorId,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Review> reviews = await reviewRepository.GetByVisitorIdAsync(visitorId, cancellationToken);
        return reviews.Select(MapToDto).ToList();
    }

    public async Task<ReviewDto> CreateReviewAsync(
        Guid visitorId,
        Guid reservationId,
        CreateReviewRequest request,
        CancellationToken cancellationToken = default)
    {
        await createValidator.ValidateAndThrowAsync(request, cancellationToken);

        Reservation reservation = await reservationRepository.GetByIdWithDetailsAsync(reservationId, cancellationToken)
            ?? throw new Domain.Bookings.Exception.ReservationNotFoundException(reservationId);

        if (!reservation.VisitorId.HasValue || reservation.VisitorId.Value != visitorId)
        {
            throw new ReviewAccessDeniedException("Solo el visitante titular de la reserva puede dejar una reseña.");
        }

        DateTime nowUtc = DateTime.UtcNow;
        bool shouldAutoComplete = ReservationCompletionRules.CanAutoComplete(reservation, nowUtc);

        if (reservation.Status != ReservationStatus.COMPLETADA && !shouldAutoComplete)
        {
            throw new ReviewNotAllowedException(
                "Solo se pueden reseñar reservas completadas o confirmadas cuya fecha y hora ya hayan finalizado.");
        }

        bool alreadyExists = await reviewRepository.ExistsByReservationIdAsync(reservationId, cancellationToken);
        if (alreadyExists)
        {
            throw new ReviewAlreadyExistsException();
        }

        Review review = new()
        {
            Id = Guid.NewGuid(),
            ReservationId = reservation.Id,
            ExperienceId = reservation.ExperienceId,
            VisitorId = visitorId,
            Rating = request.Rating,
            Title = string.IsNullOrWhiteSpace(request.Title) ? null : request.Title.Trim(),
            Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim(),
            Status = ReviewStatus.VISIBLE,
            CreatedAt = nowUtc,
            UpdatedAt = nowUtc
        };

        await reviewRepository.ExecuteInTransactionAsync(async ct =>
        {
            if (shouldAutoComplete)
            {
                ReservationHistory autoHistory = ReservationCompletionRules.ApplyAutoCompletion(reservation, nowUtc);
                await reservationRepository.UpdateAsync(reservation, ct);
                await reservationRepository.AddHistoryAsync(autoHistory, ct);
                await reservationRepository.SaveChangesAsync(ct);
            }

            await reviewRepository.AddAsync(review, ct);
            await reviewRepository.SaveChangesAsync(ct);

            (decimal averageRating, int totalReviews) = await reviewRepository.GetExperienceRatingSummaryAsync(
                reservation.ExperienceId,
                ct);

            Experience? experience = await experienceRepository.GetByIdWithDetailsAsync(reservation.ExperienceId, ct);
            if (experience is not null)
            {
                experience.AverageRating = decimal.Round(averageRating, 1, MidpointRounding.AwayFromZero);
                experience.TotalReviews = totalReviews;
                experience.UpdatedAt = DateTime.UtcNow;
                await experienceRepository.UpdateAsync(experience, ct);
                await experienceRepository.SaveChangesAsync(ct);
            }
        }, cancellationToken);

        Review created = await reviewRepository.GetByIdWithDetailsAsync(review.Id, cancellationToken) ?? review;
        return MapToDto(created);
    }

    public async Task<ReviewDto> ReplyToReviewAsync(
        Guid operatorId,
        Guid reviewId,
        ReplyReviewRequest request,
        CancellationToken cancellationToken = default)
    {
        await replyValidator.ValidateAndThrowAsync(request, cancellationToken);

        Review review = await reviewRepository.GetByIdWithDetailsAsync(reviewId, cancellationToken)
            ?? throw new ReviewNotFoundException();

        if (review.Experience?.Company is null || review.Experience.Company.OperatorId != operatorId)
        {
            throw new ReviewAccessDeniedException(
                "Solo puedes responder reseñas correspondientes a experiencias de tu propio negocio.");
        }

        DateTime nowUtc = DateTime.UtcNow;
        review.OperatorReply = request.Reply.Trim();
        review.RepliedAt = nowUtc;
        review.RepliedBy = operatorId;
        review.UpdatedAt = nowUtc;

        await reviewRepository.UpdateAsync(review, cancellationToken);
        await reviewRepository.SaveChangesAsync(cancellationToken);

        return MapToDto(review);
    }

    public static (string ResolvedPeriod, DateTime? FromUtc, DateTime? ToUtc) ResolvePeriodBounds(
        string? period,
        DateOnly? from,
        DateOnly? to,
        DateTime nowUtc)
    {
        if (from.HasValue || to.HasValue)
        {
            DateTime? fromUtc = from.HasValue
                ? DateTime.SpecifyKind(
                    from.Value.ToDateTime(TimeOnly.MinValue) - BookingBusinessRules.ElSalvadorOffset,
                    DateTimeKind.Utc)
                : null;

            DateTime? toUtc = to.HasValue
                ? DateTime.SpecifyKind(
                    to.Value.AddDays(1).ToDateTime(TimeOnly.MinValue) - BookingBusinessRules.ElSalvadorOffset,
                    DateTimeKind.Utc).AddTicks(-1)
                : null;

            return ("custom", fromUtc, toUtc);
        }

        string normalized = string.IsNullOrWhiteSpace(period)
            ? "all"
            : period.Trim().ToLowerInvariant();

        return normalized switch
        {
            "7d" => ("7d", nowUtc.AddDays(-7), nowUtc),
            "30d" => ("30d", nowUtc.AddDays(-30), nowUtc),
            "90d" => ("90d", nowUtc.AddDays(-90), nowUtc),
            "1y" => ("1y", nowUtc.AddYears(-1), nowUtc),
            _ => ("all", null, null)
        };
    }

    public static OperatorReviewKpisDto BuildKpisDto(
        IReadOnlyList<Review> reviews,
        IReadOnlyList<Experience> operatorExperiences,
        string resolvedPeriod,
        DateTime? fromUtc,
        DateTime? toUtc,
        Experience? targetExperience)
    {
        int totalReviews = reviews.Count;
        bool hasData = totalReviews > 0;

        decimal? averageRating = hasData
            ? decimal.Round((decimal)reviews.Average(r => r.Rating), 2, MidpointRounding.AwayFromZero)
            : null;

        int respondedReviews = reviews.Count(r => !string.IsNullOrWhiteSpace(r.OperatorReply));
        decimal? responseRate = hasData
            ? decimal.Round((decimal)respondedReviews * 100m / totalReviews, 1, MidpointRounding.AwayFromZero)
            : null;

        List<StarDistributionItemDto> distribution = [];
        for (int star = 5; star >= 1; star--)
        {
            int count = reviews.Count(r => r.Rating == star);
            decimal pct = hasData
                ? decimal.Round((decimal)count * 100m / totalReviews, 1, MidpointRounding.AwayFromZero)
                : 0m;
            distribution.Add(new StarDistributionItemDto(star, count, pct));
        }

        Dictionary<Guid, List<Review>> reviewsByExperience = reviews
            .GroupBy(r => r.ExperienceId)
            .ToDictionary(g => g.Key, g => g.ToList());

        List<ExperienceReviewKpiItemDto> byExperience = operatorExperiences
            .Select(exp =>
            {
                bool found = reviewsByExperience.TryGetValue(exp.Id, out List<Review>? expReviews);
                int expTotal = found && expReviews is not null ? expReviews.Count : 0;
                bool expHasData = expTotal > 0;
                decimal? expAvg = expHasData
                    ? decimal.Round((decimal)expReviews!.Average(r => r.Rating), 2, MidpointRounding.AwayFromZero)
                    : null;

                return new ExperienceReviewKpiItemDto(
                    exp.Id,
                    exp.Title,
                    expTotal,
                    expAvg,
                    expHasData);
            })
            .OrderByDescending(x => x.TotalReviews)
            .ThenByDescending(x => x.AverageRating ?? -1m)
            .ThenBy(x => x.ExperienceTitle, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new OperatorReviewKpisDto(
            HasData: hasData,
            AverageRating: averageRating,
            TotalReviews: totalReviews,
            RespondedReviews: respondedReviews,
            ResponseRatePercentage: responseRate,
            Period: resolvedPeriod,
            FromUtc: fromUtc,
            ToUtc: toUtc,
            ExperienceId: targetExperience?.Id,
            ExperienceTitle: targetExperience?.Title,
            StarDistribution: distribution,
            ByExperience: byExperience);
    }

    private static ReviewDto MapToDto(Review review)
    {
        string visitorName = review.Visitor is not null
            ? $"{review.Visitor.FirstName} {review.Visitor.LastName}".Trim()
            : "Visitante";

        return new ReviewDto(
            Id: review.Id,
            ReservationId: review.ReservationId,
            ExperienceId: review.ExperienceId,
            ExperienceTitle: review.Experience?.Title ?? "Experiencia",
            VisitorId: review.VisitorId,
            VisitorName: string.IsNullOrWhiteSpace(visitorName) ? "Visitante" : visitorName,
            Rating: review.Rating,
            Title: review.Title,
            Comment: review.Comment,
            Status: review.Status.ToString(),
            OperatorReply: review.OperatorReply,
            RepliedAt: review.RepliedAt,
            CreatedAt: review.CreatedAt,
            UpdatedAt: review.UpdatedAt);
    }
}
