using FluentValidation;

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

using RutaSV.Domain.Bookings.Exception;
using RutaSV.Domain.Catalog.Exception;
using RutaSV.Domain.Common;
using RutaSV.Domain.Identity.Exception;
using RutaSV.Domain.Reviews.Exception;

namespace RutaSV.Api.Middleware;

public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    /// <summary>
    /// Intenta manejar la excepción capturada y devuelve un resultado adecuado al cliente.
    /// </summary>
    /// <param name="httpContext">Contexto de la solicitud HTTP</param>
    /// <param name="exception">La excepción capturada</param>
    /// <param name="cancellationToken">Token de cancelación</param>
    /// <returns>True si la excepción fue manejada, false en caso contrario</returns>
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // Registrar la excepción para fines de diagnóstico
        logger.LogError(exception, "Excepción capturada por GlobalExceptionHandler: {Message}", exception.Message);

        // Determinar el código de estado HTTP y el mensaje de error según el tipo de excepción
        (int statusCode, string title, string detail) = exception switch
        {
            ValidationException => (
                StatusCodes.Status400BadRequest,
                "Error de validación",
                "Uno o más campos contienen errores de validación."),
            InvalidCredentialsException => (
                StatusCodes.Status401Unauthorized,
                "Credenciales inválidas",
                exception.Message),
            ExperienceAccessDeniedException => (
                StatusCodes.Status403Forbidden,
                "Acceso denegado a la experiencia",
                exception.Message),
            CompanyAccessDeniedException => (
                StatusCodes.Status403Forbidden,
                "Acceso denegado a la empresa",
                exception.Message),
            ReservationAccessDeniedException => (
                StatusCodes.Status403Forbidden,
                "Acceso denegado a la reserva",
                exception.Message),
            ReviewAccessDeniedException => (
                StatusCodes.Status403Forbidden,
                "Acceso denegado a las reseñas",
                exception.Message),
            EmailNotVerifiedForBookingException => (
                StatusCodes.Status403Forbidden,
                "Correo electrónico no verificado",
                exception.Message),
            UserAlreadyExistsException => (
                StatusCodes.Status409Conflict,
                "El usuario ya existe",
                exception.Message),
            PendingOperatorRequestAlreadyExistsException => (
                StatusCodes.Status409Conflict,
                "Solicitud de operador pendiente existente",
                exception.Message),
            OperatorRequestAlreadyReviewedException => (
                StatusCodes.Status409Conflict,
                "Solicitud de operador ya procesada",
                exception.Message),
            ExperienceSlugAlreadyExistsException => (
                StatusCodes.Status409Conflict,
                "Slug de experiencia duplicado",
                exception.Message),
            ExperienceInvalidStateTransitionException => (
                StatusCodes.Status409Conflict,
                "Transición de estado de experiencia inválida",
                exception.Message),
            AvailabilityConflictException => (
                StatusCodes.Status409Conflict,
                "Conflicto de disponibilidad",
                exception.Message),
            InsufficientCapacityException => (
                StatusCodes.Status409Conflict,
                "Cupos insuficientes o sesión no disponible",
                exception.Message),
            ReservationInvalidStateTransitionException => (
                StatusCodes.Status409Conflict,
                "Operación no permitida en el estado actual de la reserva",
                exception.Message),
            ReviewAlreadyExistsException => (
                StatusCodes.Status409Conflict,
                "Reseña duplicada",
                exception.Message),
            OperatorRequestNotFoundException => (
                StatusCodes.Status404NotFound,
                "Solicitud de operador no encontrada",
                exception.Message),
            CompanyNotFoundException => (
                StatusCodes.Status404NotFound,
                "Empresa no encontrada",
                exception.Message),
            ExperienceNotFoundException => (
                StatusCodes.Status404NotFound,
                "Experiencia no encontrada",
                exception.Message),
            AvailabilityNotFoundException => (
                StatusCodes.Status404NotFound,
                "Disponibilidad no encontrada",
                exception.Message),
            ExperienceScheduleNotFoundException => (
                StatusCodes.Status404NotFound,
                "Horario no encontrado",
                exception.Message),
            ReservationNotFoundException => (
                StatusCodes.Status404NotFound,
                "Reserva no encontrada",
                exception.Message),
            RefundNotFoundException => (
                StatusCodes.Status404NotFound,
                "Reembolso no encontrado",
                exception.Message),
            IncidentNotFoundException => (
                StatusCodes.Status404NotFound,
                "Incidencia no encontrada",
                exception.Message),
            ReviewNotFoundException => (
                StatusCodes.Status404NotFound,
                "Reseña no encontrada",
                exception.Message),
            ReviewNotAllowedException => (
                StatusCodes.Status400BadRequest,
                "Reseña no permitida",
                exception.Message),
            ExperienceIncompleteForPublicationException => (
                StatusCodes.Status422UnprocessableEntity,
                "Experiencia incompleta para publicación",
                exception.Message),
            InvalidTokenException => (
                StatusCodes.Status400BadRequest,
                "Token inválido",
                exception.Message),
            DomainException => (
                StatusCodes.Status400BadRequest,
                "Violación de regla de dominio",
                exception.Message),
            _ => (
                StatusCodes.Status500InternalServerError,
                "Error interno del servidor",
                "Ocurrió un error inesperado al procesar la solicitud.")
        };

        // Crear un objeto ProblemDetails para proporcionar información estructurada sobre el error
        ProblemDetails problemDetails = new()
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path
        };

        // Si la excepción es de tipo ValidationException (errores generados en la validación de datos), agregar los errores de validación al objeto ProblemDetails
        if (exception is ValidationException validationException)
        {
            Dictionary<string, string[]> errors = validationException.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(e => e.ErrorMessage).ToArray());

            problemDetails.Extensions["errors"] = errors;
        }
        else if (exception is ExperienceIncompleteForPublicationException incompleteException)
        {
            problemDetails.Extensions["missingFields"] = incompleteException.MissingFields;
        }
        else if (exception is EmailNotVerifiedForBookingException)
        {
            problemDetails.Extensions["code"] = "EMAIL_NO_VERIFICADO";
        }

        // Establecer el código de estado de la respuesta y escribir los detalles del error en formato JSON
        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);

        return true;
    }
}
