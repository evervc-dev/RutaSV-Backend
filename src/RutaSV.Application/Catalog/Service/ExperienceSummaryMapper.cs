using RutaSV.Application.Catalog.DTO;
using RutaSV.Domain.Catalog.Model;

namespace RutaSV.Application.Catalog.Service;

// Mismo resumen que devuelve el catálogo público, para las filas de Descubrir.
internal static class ExperienceSummaryMapper
{
    public static ExperienceSummaryDto Map(Experience experience)
    {
        List<CategoryDto> categories = experience.Categories
            .Where(ec => ec.Category is not null)
            .OrderByDescending(ec => ec.IsPrimary)
            .ThenBy(ec => ec.Category!.SortOrder)
            .Select(ec => new CategoryDto(
                ec.Category!.Id,
                ec.Category.Name,
                ec.Category.Slug,
                ec.Category.Description,
                ec.Category.Icon,
                ec.Category.SortOrder,
                ec.IsPrimary))
            .ToList();

        CategoryDto? primaryCategory = categories.FirstOrDefault(c => c.IsPrimary)
            ?? categories.FirstOrDefault();

        ExperienceImage? coverImage = experience.Images
            .Where(i => i.RemovedAt == null)
            .OrderByDescending(i => i.IsCover)
            .ThenBy(i => i.SortOrder)
            .FirstOrDefault();

        return new ExperienceSummaryDto(
            experience.Id,
            experience.CompanyId,
            experience.Company?.TradeName ?? string.Empty,
            experience.Title,
            experience.Slug,
            experience.ShortDescription,
            experience.Price,
            experience.Currency,
            experience.DurationMinutes,
            experience.Difficulty?.ToString(),
            experience.HasLimitedCapacity,
            experience.MinPeople,
            experience.MaxPeople,
            experience.MunicipalityId,
            experience.Municipality?.Name ?? string.Empty,
            experience.Municipality?.DepartmentId ?? 0,
            experience.Municipality?.Department?.Name ?? string.Empty,
            experience.Latitude,
            experience.Longitude,
            coverImage?.Url,
            primaryCategory,
            categories,
            experience.AverageRating,
            experience.TotalReviews,
            experience.Status.ToString(),
            experience.PublishedAt,
            experience.CreatedAt);
    }
}
