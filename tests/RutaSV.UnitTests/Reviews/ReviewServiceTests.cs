using FluentValidation;

using Moq;

using RutaSV.Application.Bookings.Repository;
using RutaSV.Application.Catalog.Repository;
using RutaSV.Application.Reviews.DTO;
using RutaSV.Application.Reviews.Repository;
using RutaSV.Application.Reviews.Service;
using RutaSV.Application.Reviews.Validation;
using RutaSV.Domain.Bookings.Enum;
using RutaSV.Domain.Bookings.Model;
using RutaSV.Domain.Catalog.Model;
using RutaSV.Domain.Identity.Model;
using RutaSV.Domain.Reviews.Enum;
using RutaSV.Domain.Reviews.Exception;
using RutaSV.Domain.Reviews.Model;

namespace RutaSV.UnitTests.Reviews;

public sealed class ReviewServiceTests
{
    private readonly Mock<IReviewRepository> _reviewRepositoryMock = new();
    private readonly Mock<IExperienceRepository> _experienceRepositoryMock = new();
    private readonly Mock<IReservationRepository> _reservationRepositoryMock = new();

    private ReviewService CreateService()
    {
        return new ReviewService(
            _reviewRepositoryMock.Object,
            _experienceRepositoryMock.Object,
            _reservationRepositoryMock.Object,
            new GetOperatorReviewKpisQueryValidator(),
            new GetOperatorReviewsQueryValidator(),
            new CreateReviewRequestValidator(),
            new ReplyReviewRequestValidator());
    }

    [Fact]
    public async Task GetOperatorReviewKpisAsync_WhenNoReviews_ShouldReturnHasDataFalseAndNullAverageRating()
    {
        Guid operatorId = Guid.NewGuid();
        Company company = new() { Id = Guid.NewGuid(), OperatorId = operatorId, TradeName = "Surf SV" };
        Experience exp = new() { Id = Guid.NewGuid(), CompanyId = company.Id, Company = company, Title = "Surf El Tunco" };

        _ = _reviewRepositoryMock
            .Setup(r => r.GetVisibleByOperatorAsync(operatorId, null, null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        _ = _experienceRepositoryMock
            .Setup(r => r.GetByOperatorPagedAsync(operatorId, 1, 200, null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(([exp], 1));

        ReviewService service = CreateService();

        OperatorReviewKpisDto result = await service.GetOperatorReviewKpisAsync(
            operatorId,
            new GetOperatorReviewKpisQuery(Period: "all"));

        Assert.False(result.HasData);
        Assert.Null(result.AverageRating);
        Assert.Null(result.ResponseRatePercentage);
        Assert.Equal(0, result.TotalReviews);
        Assert.Equal(5, result.StarDistribution.Count);
        Assert.All(result.StarDistribution, item =>
        {
            Assert.Equal(0, item.Count);
            Assert.Equal(0m, item.Percentage);
        });
        Assert.Single(result.ByExperience);
        Assert.False(result.ByExperience[0].HasData);
        Assert.Null(result.ByExperience[0].AverageRating);
    }

    [Fact]
    public async Task GetOperatorReviewKpisAsync_WhenReviewsExist_ShouldComputeAverageTotalAndStarDistribution()
    {
        Guid operatorId = Guid.NewGuid();
        Company company = new() { Id = Guid.NewGuid(), OperatorId = operatorId, TradeName = "Aventura SV" };
        Experience exp1 = new() { Id = Guid.NewGuid(), CompanyId = company.Id, Company = company, Title = "Surf El Tunco" };
        Experience exp2 = new() { Id = Guid.NewGuid(), CompanyId = company.Id, Company = company, Title = "Café Apaneca" };

        List<Review> reviews =
        [
            new() { Id = Guid.NewGuid(), ExperienceId = exp1.Id, Rating = 5, Status = ReviewStatus.VISIBLE, OperatorReply = "¡Gracias!" },
            new() { Id = Guid.NewGuid(), ExperienceId = exp1.Id, Rating = 5, Status = ReviewStatus.VISIBLE },
            new() { Id = Guid.NewGuid(), ExperienceId = exp1.Id, Rating = 4, Status = ReviewStatus.VISIBLE, OperatorReply = "Nos alegra" },
            new() { Id = Guid.NewGuid(), ExperienceId = exp2.Id, Rating = 2, Status = ReviewStatus.VISIBLE }
        ];

        _ = _reviewRepositoryMock
            .Setup(r => r.GetVisibleByOperatorAsync(operatorId, null, It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(reviews);

        _ = _experienceRepositoryMock
            .Setup(r => r.GetByOperatorPagedAsync(operatorId, 1, 200, null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(([exp1, exp2], 2));

        ReviewService service = CreateService();

        OperatorReviewKpisDto result = await service.GetOperatorReviewKpisAsync(
            operatorId,
            new GetOperatorReviewKpisQuery(Period: "30d"));

        Assert.True(result.HasData);
        Assert.Equal(4.00m, result.AverageRating);
        Assert.Equal(4, result.TotalReviews);
        Assert.Equal(2, result.RespondedReviews);
        Assert.Equal(50.0m, result.ResponseRatePercentage);
        Assert.Equal("30d", result.Period);

        Assert.Equal(2, result.StarDistribution.Single(s => s.Stars == 5).Count);
        Assert.Equal(50.0m, result.StarDistribution.Single(s => s.Stars == 5).Percentage);
        Assert.Equal(1, result.StarDistribution.Single(s => s.Stars == 4).Count);
        Assert.Equal(25.0m, result.StarDistribution.Single(s => s.Stars == 4).Percentage);
        Assert.Equal(0, result.StarDistribution.Single(s => s.Stars == 3).Count);
        Assert.Equal(1, result.StarDistribution.Single(s => s.Stars == 2).Count);
        Assert.Equal(25.0m, result.StarDistribution.Single(s => s.Stars == 2).Percentage);
        Assert.Equal(0, result.StarDistribution.Single(s => s.Stars == 1).Count);

        Assert.Equal(2, result.ByExperience.Count);
        Assert.Equal(exp1.Id, result.ByExperience[0].ExperienceId);
        Assert.Equal(4.67m, result.ByExperience[0].AverageRating);
        Assert.Equal(3, result.ByExperience[0].TotalReviews);
    }

    [Fact]
    public async Task GetOperatorReviewKpisAsync_WhenExperienceBelongsToAnotherOperator_ShouldThrowReviewAccessDeniedException()
    {
        Guid operatorA = Guid.NewGuid();
        Guid operatorB = Guid.NewGuid();
        Company otherCompany = new() { Id = Guid.NewGuid(), OperatorId = operatorB, TradeName = "Otro Negocio" };
        Experience otherExperience = new()
        {
            Id = Guid.NewGuid(),
            CompanyId = otherCompany.Id,
            Company = otherCompany,
            Title = "Tour Ajeno"
        };

        _ = _experienceRepositoryMock
            .Setup(r => r.GetByIdWithDetailsAsync(otherExperience.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(otherExperience);

        ReviewService service = CreateService();

        _ = await Assert.ThrowsAsync<ReviewAccessDeniedException>(() =>
            service.GetOperatorReviewKpisAsync(operatorA, new GetOperatorReviewKpisQuery(ExperienceId: otherExperience.Id)));
    }

    [Fact]
    public async Task GetOperatorReviewKpisAsync_WhenDateRangeInvalid_ShouldThrowValidationException()
    {
        ReviewService service = CreateService();

        _ = await Assert.ThrowsAsync<ValidationException>(() =>
            service.GetOperatorReviewKpisAsync(
                Guid.NewGuid(),
                new GetOperatorReviewKpisQuery(
                    Period: "custom",
                    From: new DateOnly(2026, 12, 10),
                    To: new DateOnly(2026, 12, 1))));
    }

    [Fact]
    public void ResolvePeriodBounds_CustomDates_ShouldConvertElSalvadorLocalBoundariesToUtc()
    {
        DateTime nowUtc = new(2026, 12, 7, 15, 0, 0, DateTimeKind.Utc);
        (string resolved, DateTime? fromUtc, DateTime? toUtc) = ReviewService.ResolvePeriodBounds(
            "custom",
            new DateOnly(2026, 12, 1),
            new DateOnly(2026, 12, 7),
            nowUtc);

        Assert.Equal("custom", resolved);
        Assert.Equal(new DateTime(2026, 12, 1, 6, 0, 0, DateTimeKind.Utc), fromUtc);
        Assert.Equal(new DateTime(2026, 12, 8, 6, 0, 0, DateTimeKind.Utc).AddTicks(-1), toUtc);
    }

    [Fact]
    public void ReservationCompletionRules_ShouldAutoCompleteOnlyConfirmedElapsedSessions()
    {
        DateTime nowUtc = new(2026, 12, 7, 20, 0, 0, DateTimeKind.Utc); // 14:00 SV

        Reservation pastConfirmed = new()
        {
            Status = ReservationStatus.CONFIRMADA,
            Availability = new Availability
            {
                Date = new DateOnly(2026, 12, 7),
                StartTime = new TimeOnly(9, 0),
                EndTime = new TimeOnly(12, 0)
            }
        };

        Reservation futureConfirmed = new()
        {
            Status = ReservationStatus.CONFIRMADA,
            Availability = new Availability
            {
                Date = new DateOnly(2026, 12, 7),
                StartTime = new TimeOnly(15, 0),
                EndTime = new TimeOnly(17, 0)
            }
        };

        Reservation pastCancelled = new()
        {
            Status = ReservationStatus.CANCELADA,
            Availability = new Availability
            {
                Date = new DateOnly(2026, 11, 20),
                StartTime = new TimeOnly(9, 0),
                EndTime = new TimeOnly(11, 0)
            }
        };

        Reservation pastPending = new()
        {
            Status = ReservationStatus.PENDIENTE,
            Availability = new Availability
            {
                Date = new DateOnly(2026, 11, 20),
                StartTime = new TimeOnly(9, 0),
                EndTime = new TimeOnly(11, 0)
            }
        };

        Assert.True(ReservationCompletionRules.CanAutoComplete(pastConfirmed, nowUtc));
        Assert.False(ReservationCompletionRules.CanAutoComplete(futureConfirmed, nowUtc));
        Assert.False(ReservationCompletionRules.CanAutoComplete(pastCancelled, nowUtc));
        Assert.False(ReservationCompletionRules.CanAutoComplete(pastPending, nowUtc));

        ReservationHistory history = ReservationCompletionRules.ApplyAutoCompletion(pastConfirmed, nowUtc);
        Assert.Equal(ReservationStatus.COMPLETADA, pastConfirmed.Status);
        Assert.Equal(nowUtc, pastConfirmed.CompletedAt);
        Assert.Equal(ReservationStatus.CONFIRMADA, history.PreviousStatus);
        Assert.Equal(ReservationStatus.COMPLETADA, history.NewStatus);
        Assert.Null(history.ChangedBy);
    }
}
