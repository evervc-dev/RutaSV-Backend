using FluentValidation;

using RutaSV.Application.Reviews.DTO;

namespace RutaSV.Application.Reviews.Validation;

public static class ReviewPeriodValues
{
    public static readonly HashSet<string> Allowed = new(StringComparer.OrdinalIgnoreCase)
    {
        "all",
        "7d",
        "30d",
        "90d",
        "1y",
        "custom"
    };
}

public sealed class GetOperatorReviewKpisQueryValidator : AbstractValidator<GetOperatorReviewKpisQuery>
{
    public GetOperatorReviewKpisQueryValidator()
    {
        _ = RuleFor(x => x.Period)
            .Must(p => string.IsNullOrWhiteSpace(p) || ReviewPeriodValues.Allowed.Contains(p.Trim()))
            .WithMessage("El periodo especificado no es válido. Valores permitidos: all, 7d, 30d, 90d, 1y, custom.");

        _ = RuleFor(x => x)
            .Must(x => !x.From.HasValue || !x.To.HasValue || x.From.Value <= x.To.Value)
            .WithMessage("La fecha inicial del periodo no puede ser posterior a la fecha final.");
    }
}

public sealed class GetOperatorReviewsQueryValidator : AbstractValidator<GetOperatorReviewsQuery>
{
    public GetOperatorReviewsQueryValidator()
    {
        _ = RuleFor(x => x.PageNumber)
            .GreaterThanOrEqualTo(1)
            .WithMessage("El número de página debe ser mayor o igual a 1.");

        _ = RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 100)
            .WithMessage("El tamaño de página debe estar entre 1 y 100.");

        _ = RuleFor(x => x.Rating)
            .Must(r => !r.HasValue || (r.Value >= 1 && r.Value <= 5))
            .WithMessage("El filtro de calificación debe estar entre 1 y 5 estrellas.");

        _ = RuleFor(x => x.Period)
            .Must(p => string.IsNullOrWhiteSpace(p) || ReviewPeriodValues.Allowed.Contains(p.Trim()))
            .WithMessage("El periodo especificado no es válido. Valores permitidos: all, 7d, 30d, 90d, 1y, custom.");

        _ = RuleFor(x => x)
            .Must(x => !x.From.HasValue || !x.To.HasValue || x.From.Value <= x.To.Value)
            .WithMessage("La fecha inicial del periodo no puede ser posterior a la fecha final.");
    }
}

public sealed class CreateReviewRequestValidator : AbstractValidator<CreateReviewRequest>
{
    public CreateReviewRequestValidator()
    {
        _ = RuleFor(x => x.Rating)
            .InclusiveBetween((short)1, (short)5)
            .WithMessage("La calificación debe estar entre 1 y 5 estrellas.");

        _ = RuleFor(x => x.Title)
            .MaximumLength(120)
            .WithMessage("El título de la reseña no puede superar los 120 caracteres.");

        _ = RuleFor(x => x.Comment)
            .MaximumLength(2000)
            .WithMessage("El comentario no puede superar los 2000 caracteres.");
    }
}

public sealed class ReplyReviewRequestValidator : AbstractValidator<ReplyReviewRequest>
{
    public ReplyReviewRequestValidator()
    {
        _ = RuleFor(x => x.Reply)
            .NotEmpty()
            .WithMessage("La respuesta del operador es obligatoria.")
            .MaximumLength(2000)
            .WithMessage("La respuesta no puede superar los 2000 caracteres.");
    }
}
