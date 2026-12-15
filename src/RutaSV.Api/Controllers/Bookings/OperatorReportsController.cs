using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using RutaSV.Application.Bookings.DTO;
using RutaSV.Application.Bookings.Service;
using RutaSV.Domain.Identity.Exception;

namespace RutaSV.Api.Controllers.Bookings;

[ApiController]
[Route("api/operators/reports")]
[Authorize(Roles = "OPERADOR,ADMIN")]
public sealed class OperatorReportsController(IOperatorReportService reportService) : ControllerBase
{
    // Afluencia y fechas más concurridas. granularity: day | week | month; period: 7d | 30d | 90d | 1y.
    [HttpGet("attendance")]
    [ProducesResponseType(typeof(AttendanceReportDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAttendance(
        [FromQuery] string? granularity = "day",
        [FromQuery] string? period = "30d",
        CancellationToken cancellationToken = default)
    {
        AttendanceReportDto report = await reportService.GetAttendanceAsync(
            GetAuthenticatedUserId(), User.IsInRole("ADMIN"), granularity, period, cancellationToken);
        return Ok(report);
    }

    private Guid GetAuthenticatedUserId()
    {
        string? rawUserId = User.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? User.FindFirstValue(ClaimTypes.NameIdentifier);

        return Guid.TryParse(rawUserId, out Guid userId)
            ? userId
            : throw new InvalidCredentialsException("No se pudo identificar al usuario autenticado desde el token.");
    }
}
