using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using RutaSV.Application.Common.DTO;
using RutaSV.Application.Reviews.DTO;
using RutaSV.Application.Reviews.Service;
using RutaSV.Domain.Identity.Exception;

namespace RutaSV.Api.Controllers.Reviews;

[ApiController]
[Route("api")]
public sealed class ReviewsController(IReviewService reviewService) : ControllerBase
{
    /// <summary>
    /// Obtiene los KPIs de calificaciones y reseñas del propio negocio del operador,
    /// con filtros opcionales por experiencia y por periodo.
    /// </summary>
    [HttpGet("operator/kpis/reviews")]
    [Authorize(Roles = "OPERADOR,ADMIN")]
    [ProducesResponseType(typeof(OperatorReviewKpisDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOperatorReviewKpis(
        [FromQuery] Guid? experienceId = null,
        [FromQuery] string? period = "all",
        [FromQuery] DateOnly? from = null,
        [FromQuery] DateOnly? to = null,
        CancellationToken cancellationToken = default)
    {
        Guid operatorId = GetAuthenticatedUserId();
        GetOperatorReviewKpisQuery query = new(experienceId, period, from, to);

        OperatorReviewKpisDto kpis = await reviewService.GetOperatorReviewKpisAsync(
            operatorId,
            query,
            cancellationToken);

        return Ok(kpis);
    }

    /// <summary>
    /// Lista las reseñas visibles del propio negocio del operador, con paginación y filtros.
    /// </summary>
    [HttpGet("reviews/operator")]
    [Authorize(Roles = "OPERADOR,ADMIN")]
    [ProducesResponseType(typeof(PagedResponse<ReviewDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOperatorReviews(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] Guid? experienceId = null,
        [FromQuery] short? rating = null,
        [FromQuery] string? period = "all",
        [FromQuery] DateOnly? from = null,
        [FromQuery] DateOnly? to = null,
        CancellationToken cancellationToken = default)
    {
        Guid operatorId = GetAuthenticatedUserId();
        GetOperatorReviewsQuery query = new(pageNumber, pageSize, experienceId, rating, period, from, to);

        PagedResponse<ReviewDto> response = await reviewService.GetOperatorReviewsAsync(
            operatorId,
            query,
            cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Lista las reseñas públicas visibles de una experiencia.
    /// </summary>
    [HttpGet("experiences/{experienceId:guid}/reviews")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PagedResponse<ReviewDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetExperiencePublicReviews(
        [FromRoute] Guid experienceId,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        PagedResponse<ReviewDto> response = await reviewService.GetExperiencePublicReviewsAsync(
            experienceId,
            pageNumber,
            pageSize,
            cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Lista las reseñas creadas por el visitante autenticado.
    /// </summary>
    [HttpGet("reviews/my")]
    [Authorize]
    [ProducesResponseType(typeof(IReadOnlyList<ReviewDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyReviews(CancellationToken cancellationToken = default)
    {
        Guid visitorId = GetAuthenticatedUserId();
        IReadOnlyList<ReviewDto> reviews = await reviewService.GetMyReviewsAsync(visitorId, cancellationToken);
        return Ok(reviews);
    }

    /// <summary>
    /// Permite a un visitante calificar y reseñar una reserva completada.
    /// </summary>
    [HttpPost("reservations/{reservationId:guid}/reviews")]
    [Authorize(Roles = "VISITANTE")]
    [ProducesResponseType(typeof(ReviewDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateReview(
        [FromRoute] Guid reservationId,
        [FromBody] CreateReviewRequest request,
        CancellationToken cancellationToken = default)
    {
        Guid visitorId = GetAuthenticatedUserId();
        ReviewDto created = await reviewService.CreateReviewAsync(
            visitorId,
            reservationId,
            request,
            cancellationToken);

        return StatusCode(StatusCodes.Status201Created, created);
    }

    /// <summary>
    /// Permite al operador responder públicamente a una reseña de su propio negocio.
    /// </summary>
    [HttpPost("reviews/{id:guid}/reply")]
    [Authorize(Roles = "OPERADOR,ADMIN")]
    [ProducesResponseType(typeof(ReviewDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ReplyToReview(
        [FromRoute] Guid id,
        [FromBody] ReplyReviewRequest request,
        CancellationToken cancellationToken = default)
    {
        Guid operatorId = GetAuthenticatedUserId();
        ReviewDto updated = await reviewService.ReplyToReviewAsync(
            operatorId,
            id,
            request,
            cancellationToken);

        return Ok(updated);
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
