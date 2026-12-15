using RutaSV.Application.Bookings.Service;
using RutaSV.Domain.Bookings.Enum;
using RutaSV.Domain.Bookings.Model;

namespace RutaSV.Application.Reviews.Service;

public static class ReservationCompletionRules
{
    public const string AutoCompletionNote =
        "Completada automáticamente al finalizar la fecha y hora programada de la experiencia.";

    /// <summary>
    /// Determina la fecha y hora local (hora de El Salvador, UTC-6) en la que finaliza la sesión reservada.
    /// </summary>
    public static DateTime? GetSessionEndElSalvador(Reservation reservation)
    {
        if (reservation.Availability is null)
        {
            return null;
        }

        DateOnly date = reservation.Availability.Date;
        TimeOnly startTime = reservation.Availability.StartTime;
        TimeOnly? endTime = reservation.Availability.EndTime;

        if (endTime.HasValue && endTime.Value > startTime)
        {
            return date.ToDateTime(endTime.Value);
        }

        DateTime startSv = date.ToDateTime(startTime);
        int durationMinutes = reservation.Experience?.DurationMinutes is > 0
            ? reservation.Experience.DurationMinutes.Value
            : 120;

        return startSv.AddMinutes(durationMinutes);
    }

    /// <summary>
    /// Indica si la sesión asociada a la reserva ya finalizó según la hora de El Salvador.
    /// </summary>
    public static bool HasSessionEnded(Reservation reservation, DateTime? nowUtc = null)
    {
        DateTime? sessionEndSv = GetSessionEndElSalvador(reservation);
        if (!sessionEndSv.HasValue)
        {
            return false;
        }

        DateTime nowSv = (nowUtc ?? DateTime.UtcNow) + BookingBusinessRules.ElSalvadorOffset;
        return nowSv >= sessionEndSv.Value;
    }

    /// <summary>
    /// Una reserva puede completarse automáticamente solo si está CONFIRMADA (nunca cancelada ni pendiente)
    /// y la fecha/hora programada de finalización ya pasó.
    /// </summary>
    public static bool CanAutoComplete(Reservation reservation, DateTime? nowUtc = null)
    {
        return reservation.Status == ReservationStatus.CONFIRMADA
            && HasSessionEnded(reservation, nowUtc);
    }

    /// <summary>
    /// Transiciona la reserva de CONFIRMADA a COMPLETADA y genera su registro de auditoría en el historial.
    /// </summary>
    public static ReservationHistory ApplyAutoCompletion(Reservation reservation, DateTime nowUtc)
    {
        ReservationStatus previousStatus = reservation.Status;
        reservation.Status = ReservationStatus.COMPLETADA;
        reservation.CompletedAt = nowUtc;
        reservation.UpdatedAt = nowUtc;

        ReservationHistory history = new()
        {
            Id = Guid.NewGuid(),
            ReservationId = reservation.Id,
            PreviousStatus = previousStatus,
            NewStatus = ReservationStatus.COMPLETADA,
            ChangedBy = null,
            Notes = AutoCompletionNote,
            CreatedAt = nowUtc
        };

        reservation.History.Add(history);
        return history;
    }
}
