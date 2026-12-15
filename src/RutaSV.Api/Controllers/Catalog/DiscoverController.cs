using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using RutaSV.Application.Catalog.DTO;
using RutaSV.Application.Catalog.Service;

namespace RutaSV.Api.Controllers.Catalog;

// Filas de descubrimiento del inicio.
[ApiController]
[Route("api")]
public sealed class DiscoverController(IDiscoverService discoverService) : ControllerBase
{
    // Próximas salidas con cupos (por defecto, los próximos 7 días).
    [HttpGet("discover/upcoming")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<UpcomingExperienceDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUpcoming(
        [FromQuery] DateOnly? from = null,
        [FromQuery] DateOnly? to = null,
        [FromQuery] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        return Ok(await discoverService.GetUpcomingAsync(from, to, null, limit, cancellationToken));
    }

    // Salidas próximas a las que les quedan pocos cupos.
    [HttpGet("discover/last-spots")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<UpcomingExperienceDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetLastSpots(
        [FromQuery] int days = 14,
        [FromQuery] int maxSpots = 5,
        [FromQuery] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-6));
        int range = Math.Clamp(days, 1, 90);
        return Ok(await discoverService.GetUpcomingAsync(today, today.AddDays(range), maxSpots, limit, cancellationToken));
    }

    // Experiencias cuya primera salida es dentro de 8 a 30 días.
    [HttpGet("discover/coming-soon")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<ComingSoonExperienceDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetComingSoon(
        [FromQuery] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        return Ok(await discoverService.GetComingSoonAsync(limit, cancellationToken));
    }

    // Experiencias aptas para familias y grupos.
    [HttpGet("discover/families")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<FamilyExperienceDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetFamilies(
        [FromQuery] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        return Ok(await discoverService.GetFamilyFriendlyAsync(limit, cancellationToken));
    }
}
