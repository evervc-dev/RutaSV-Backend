using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using RutaSV.Domain.Reviews.Enum;
using RutaSV.Domain.Reviews.Model;

namespace RutaSV.Infrastructure.Persistence.Configurations;

public sealed class ReviewConfiguration : IEntityTypeConfiguration<Review>
{
    public void Configure(EntityTypeBuilder<Review> builder)
    {
        _ = builder.ToTable("review", t =>
        {
            _ = t.HasCheckConstraint("ck_review_rating", "rating >= 1 AND rating <= 5");
        });

        _ = builder.HasKey(x => x.Id);

        _ = builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .ValueGeneratedNever();

        _ = builder.Property(x => x.ReservationId)
            .HasColumnName("reservation_id")
            .HasColumnType("uuid")
            .IsRequired();

        _ = builder.HasIndex(x => x.ReservationId)
            .IsUnique()
            .HasDatabaseName("uq_review_reservation_id");

        _ = builder.Property(x => x.ExperienceId)
            .HasColumnName("experience_id")
            .HasColumnType("uuid")
            .IsRequired();

        _ = builder.Property(x => x.VisitorId)
            .HasColumnName("visitor_id")
            .HasColumnType("uuid")
            .IsRequired();

        _ = builder.Property(x => x.Rating)
            .HasColumnName("rating")
            .HasColumnType("smallint")
            .IsRequired();

        _ = builder.Property(x => x.Title)
            .HasColumnName("title")
            .HasMaxLength(120);

        _ = builder.Property(x => x.Comment)
            .HasColumnName("comment")
            .HasColumnType("text");

        _ = builder.Property(x => x.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(15)
            .HasDefaultValue(ReviewStatus.VISIBLE)
            .HasSentinel((ReviewStatus)(-1))
            .IsRequired();

        _ = builder.Property(x => x.OperatorReply)
            .HasColumnName("operator_reply")
            .HasColumnType("text");

        _ = builder.Property(x => x.RepliedAt)
            .HasColumnName("replied_at")
            .HasColumnType("timestamptz");

        _ = builder.Property(x => x.RepliedBy)
            .HasColumnName("replied_by")
            .HasColumnType("uuid");

        _ = builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamptz")
            .HasDefaultValueSql("now()")
            .IsRequired();

        _ = builder.Property(x => x.UpdatedAt)
            .HasColumnName("updated_at")
            .HasColumnType("timestamptz")
            .HasDefaultValueSql("now()")
            .IsRequired();

        _ = builder.HasIndex(x => new { x.ExperienceId, x.Status, x.CreatedAt })
            .HasDatabaseName("ix_review_experience_status_created_at");

        _ = builder.HasIndex(x => x.VisitorId)
            .HasDatabaseName("ix_review_visitor_id");

        _ = builder.HasOne(x => x.Reservation)
            .WithMany()
            .HasForeignKey(x => x.ReservationId)
            .OnDelete(DeleteBehavior.Restrict);

        _ = builder.HasOne(x => x.Experience)
            .WithMany()
            .HasForeignKey(x => x.ExperienceId)
            .OnDelete(DeleteBehavior.Restrict);

        _ = builder.HasOne(x => x.Visitor)
            .WithMany()
            .HasForeignKey(x => x.VisitorId)
            .OnDelete(DeleteBehavior.Restrict);

        _ = builder.HasOne(x => x.RepliedByUser)
            .WithMany()
            .HasForeignKey(x => x.RepliedBy)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
