using RutaSV.Domain.Common;

namespace RutaSV.Domain.Reviews.Exception;

public sealed class ReviewNotFoundException(string message = "La reseña solicitada no fue encontrada.")
    : DomainException(message);

public sealed class ReviewAccessDeniedException(string message = "No tienes permisos para consultar o gestionar estas reseñas.")
    : DomainException(message);

public sealed class ReviewAlreadyExistsException(string message = "Ya existe una reseña registrada para esta reserva.")
    : DomainException(message);

public sealed class ReviewNotAllowedException(string message)
    : DomainException(message);
