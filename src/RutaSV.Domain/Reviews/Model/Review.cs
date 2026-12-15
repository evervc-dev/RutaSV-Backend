using RutaSV.Domain.Bookings.Model;
using RutaSV.Domain.Catalog.Model;
using RutaSV.Domain.Identity.Model;
using RutaSV.Domain.Reviews.Enum;

namespace RutaSV.Domain.Reviews.Model;

public class Review
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ReservationId { get; set; }
    public Guid ExperienceId { get; set; }
    public Guid VisitorId { get; set; }
    public short Rating { get; set; }
    public string? Title { get; set; }
    public string? Comment { get; set; }
    public ReviewStatus Status { get; set; } = ReviewStatus.VISIBLE;
    public string? OperatorReply { get; set; }
    public DateTime? RepliedAt { get; set; }
    public Guid? RepliedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public Reservation? Reservation { get; set; }
    public Experience? Experience { get; set; }
    public User? Visitor { get; set; }
    public User? RepliedByUser { get; set; }
}
