using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using RutaSV.Application.Bookings.Service;
using RutaSV.Application.Reviews.Service;
using RutaSV.Domain.Bookings.Enum;
using RutaSV.Domain.Bookings.Model;
using RutaSV.Infrastructure.Persistence;

namespace RutaSV.Infrastructure.Bookings;

/// <summary>
/// Proceso en segundo plano (opción híbrida) que marca automáticamente como COMPLETADA
/// las reservas CONFIRMADAS cuya fecha y hora de finalización ya pasaron (hora de El Salvador).
/// Se ejecuta al arrancar la aplicación y periódicamente cada 5 minutos por defecto.
/// </summary>
public sealed class ReservationAutoCompletionWorker(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    IHostEnvironment environment,
    ILogger<ReservationAutoCompletionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        bool enabled = configuration.GetValue(
            "Bookings:AutoCompleteEnabled",
            !environment.IsEnvironment("Testing"));

        if (!enabled)
        {
            return;
        }

        int intervalMinutes = Math.Clamp(
            configuration.GetValue("Bookings:AutoCompleteIntervalMinutes", 5),
            1,
            1440);

        // Primera ejecución inmediata al iniciar la API (actualiza reservas vencidas existentes).
        await RunSweepSafelyAsync(stoppingToken);

        using PeriodicTimer timer = new(TimeSpan.FromMinutes(intervalMinutes));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await RunSweepSafelyAsync(stoppingToken);
        }
    }

    private async Task RunSweepSafelyAsync(CancellationToken cancellationToken)
    {
        try
        {
            int completedCount = await AutoCompleteElapsedReservationsAsync(cancellationToken);
            if (completedCount > 0)
            {
                logger.LogInformation(
                    "ReservationAutoCompletionWorker completó automáticamente {Count} reservas vencidas.",
                    completedCount);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Apagado normal del host.
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Error al ejecutar el barrido automático de completado de reservas.");
        }
    }

    public async Task<int> AutoCompleteElapsedReservationsAsync(CancellationToken cancellationToken = default)
    {
        await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        ApplicationDbContext dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        DateTime nowUtc = DateTime.UtcNow;
        DateOnly todaySv = DateOnly.FromDateTime(nowUtc + BookingBusinessRules.ElSalvadorOffset);

        List<Reservation> candidates = await dbContext.Reservations
            .Include(r => r.Availability)
            .Include(r => r.Experience)
            .Where(r => r.Status == ReservationStatus.CONFIRMADA
                && r.Availability != null
                && r.Availability.Date <= todaySv)
            .ToListAsync(cancellationToken);

        List<Reservation> toComplete = candidates
            .Where(r => ReservationCompletionRules.CanAutoComplete(r, nowUtc))
            .ToList();

        if (toComplete.Count == 0)
        {
            return 0;
        }

        foreach (Reservation reservation in toComplete)
        {
            ReservationHistory history = ReservationCompletionRules.ApplyAutoCompletion(reservation, nowUtc);
            _ = dbContext.ReservationHistories.Add(history);
        }

        _ = await dbContext.SaveChangesAsync(cancellationToken);
        return toComplete.Count;
    }
}
