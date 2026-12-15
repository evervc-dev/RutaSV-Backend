using FluentAssertions;

using Moq;

using RutaSV.Application.Catalog.DTO;
using RutaSV.Application.Catalog.Repository;
using RutaSV.Application.Catalog.Service;
using RutaSV.Domain.Catalog.Enum;
using RutaSV.Domain.Catalog.Model;
using RutaSV.Domain.Identity.Model;

namespace RutaSV.UnitTests.Catalog;

public sealed class DiscoverServiceTests
{
    private readonly Mock<IDiscoverRepository> _discoverRepositoryMock = new();
    private readonly DiscoverService _sut;
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-6));

    public DiscoverServiceTests()
    {
        _sut = new DiscoverService(_discoverRepositoryMock.Object);
    }

    private static Experience NewExperience() => new()
    {
        Id = Guid.NewGuid(),
        Title = "Ruta del café",
        Slug = "ruta-del-cafe",
        Status = ExperienceStatus.PUBLICADA,
        Company = new Company { Id = Guid.NewGuid(), OperatorId = Guid.NewGuid(), TradeName = "Café SV" }
    };

    [Fact]
    public async Task GetUpcomingAsync_ShouldReturnOneCardPerExperienceWithItsNextDeparture()
    {
        Experience coffee = NewExperience();
        Experience surf = NewExperience();
        List<Availability> availabilities =
        [
            new() { ExperienceId = coffee.Id, Experience = coffee, Date = Today.AddDays(1), StartTime = new TimeOnly(8, 0), TotalCapacity = 10, ReservedCapacity = 7 },
            new() { ExperienceId = surf.Id, Experience = surf, Date = Today.AddDays(2), StartTime = new TimeOnly(6, 0), TotalCapacity = 6, ReservedCapacity = 0 },
            new() { ExperienceId = coffee.Id, Experience = coffee, Date = Today.AddDays(3), StartTime = new TimeOnly(8, 0), TotalCapacity = 10, ReservedCapacity = 0 },
        ];
        _discoverRepositoryMock
            .Setup(r => r.GetOpenAvailabilitiesAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(availabilities);

        IReadOnlyList<UpcomingExperienceDto> result = await _sut.GetUpcomingAsync(null, null, null, 10);

        result.Should().HaveCount(2);
        result[0].Experience.Id.Should().Be(coffee.Id);
        result[0].NextDate.Should().Be(Today.AddDays(1));
        result[0].AvailableSpots.Should().Be(3);
        result[1].Experience.Id.Should().Be(surf.Id);
    }

    [Fact]
    public async Task GetComingSoonAsync_ShouldOnlyIncludeExperiencesWhoseFirstDepartureIsNextMonth()
    {
        Experience weekly = NewExperience();
        Experience christmas = NewExperience();
        List<Availability> availabilities =
        [
            new() { ExperienceId = weekly.Id, Experience = weekly, Date = Today.AddDays(2), StartTime = new TimeOnly(8, 0), TotalCapacity = 10 },
            new() { ExperienceId = christmas.Id, Experience = christmas, Date = Today.AddDays(14), StartTime = new TimeOnly(18, 0), TotalCapacity = 20 },
            new() { ExperienceId = weekly.Id, Experience = weekly, Date = Today.AddDays(15), StartTime = new TimeOnly(8, 0), TotalCapacity = 10 },
        ];
        _discoverRepositoryMock
            .Setup(r => r.GetOpenAvailabilitiesAsync(Today, Today.AddDays(30), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(availabilities);

        IReadOnlyList<ComingSoonExperienceDto> result = await _sut.GetComingSoonAsync(10);

        result.Should().ContainSingle();
        result[0].Experience.Id.Should().Be(christmas.Id);
        result[0].StartDate.Should().Be(Today.AddDays(14));
        result[0].DaysUntilStart.Should().Be(14);
    }
}
