using FluentAssertions;

using Moq;

using RutaSV.Application.Bookings.DTO;
using RutaSV.Application.Bookings.Repository;
using RutaSV.Application.Bookings.Service;

namespace RutaSV.UnitTests.Bookings;

public sealed class OperatorReportServiceTests
{
    private readonly Mock<IOperatorReportRepository> _repositoryMock = new();
    private readonly OperatorReportService _sut;
    private static readonly Guid Coffee = Guid.NewGuid();
    private static readonly Guid Surf = Guid.NewGuid();

    public OperatorReportServiceTests()
    {
        _sut = new OperatorReportService(_repositoryMock.Object);
    }

    private void GivenReservations(params AttendanceReservationRow[] rows)
    {
        _repositoryMock
            .Setup(r => r.GetActiveReservationsAsync(It.IsAny<Guid?>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(rows);
    }

    [Fact]
    public async Task GetAttendanceAsync_ShouldGroupByDayAndRankBusiestDatesByVisitors()
    {
        DateOnly saturday = new(2026, 12, 12);
        DateOnly sunday = new(2026, 12, 13);
        GivenReservations(
            new(saturday, Coffee, "Café", 2),
            new(saturday, Surf, "Surf", 4),
            new(sunday, Coffee, "Café", 1));

        AttendanceReportDto report = await _sut.GetAttendanceAsync(Guid.NewGuid(), false, "day", "30d");

        report.TotalReservations.Should().Be(3);
        report.TotalVisitors.Should().Be(7);
        report.ByDate.Should().Equal(new AttendanceByDateDto(saturday, 2, 6), new AttendanceByDateDto(sunday, 1, 1));
        report.TopDates[0].Date.Should().Be(saturday);
        report.ByExperience[0].Name.Should().Be("Surf");
        report.ByWeekday[6].Visitors.Should().Be(6);
        report.ByWeekday[0].Visitors.Should().Be(1);
    }

    [Fact]
    public async Task GetAttendanceAsync_ByWeek_ShouldStartEachWeekOnMonday()
    {
        GivenReservations(
            new(new DateOnly(2026, 12, 8), Coffee, "Café", 2),
            new(new DateOnly(2026, 12, 13), Coffee, "Café", 3),
            new(new DateOnly(2026, 12, 14), Coffee, "Café", 1));

        AttendanceReportDto report = await _sut.GetAttendanceAsync(Guid.NewGuid(), false, "week", "90d");

        report.ByDate.Should().Equal(
            new AttendanceByDateDto(new DateOnly(2026, 12, 7), 2, 5),
            new AttendanceByDateDto(new DateOnly(2026, 12, 14), 1, 1));
    }

    [Fact]
    public async Task GetAttendanceAsync_ShouldFilterByOperatorUnlessAdmin()
    {
        GivenReservations();
        Guid operatorId = Guid.NewGuid();

        await _sut.GetAttendanceAsync(operatorId, false, null, "bad-value");
        await _sut.GetAttendanceAsync(operatorId, true, null, null);

        _repositoryMock.Verify(r => r.GetActiveReservationsAsync(operatorId, It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()), Times.Once);
        _repositoryMock.Verify(r => r.GetActiveReservationsAsync(null, It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
