using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using RutaSV.Application.Bookings.DTO;
using RutaSV.Application.Catalog.DTO;
using RutaSV.Application.Common.DTO;
using RutaSV.Application.Identity.DTO;
using RutaSV.Application.Reviews.DTO;
using RutaSV.Domain.Bookings.Enum;
using RutaSV.Domain.Bookings.Model;
using RutaSV.Domain.Catalog.Enum;
using RutaSV.Domain.Catalog.Model;
using RutaSV.Domain.Identity.Enum;
using RutaSV.Domain.Identity.Model;
using RutaSV.Domain.Reviews.Enum;
using RutaSV.Domain.Reviews.Model;
using RutaSV.IntegrationTests.Identity;

namespace RutaSV.IntegrationTests.Reviews;

public sealed class ReviewsAndKpisIntegrationTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    [Fact]
    public async Task OperatorReviewKpis_ShouldEnforceBusinessIsolationFiltersAndNoDataState()
    {
        using AuthWebApplicationFactory factory = new();
        HttpClient client = factory.CreateClient();

        // 1. Crear dos operadores independientes con sus propias empresas y experiencias
        (string operatorAToken, Guid operatorAId, Company companyA) = await SeedOperatorAndCompanyAsync(
            factory, client, "operador.a@rutasv.com", "Surf Aventura SV");
        (string operatorBToken, Guid _, Company companyB) = await SeedOperatorAndCompanyAsync(
            factory, client, "operador.b@rutasv.com", "Volcanes Otros SV");

        Experience expA1 = SeedExperience(factory, companyA, "Surf al atardecer en El Tunco", "surf-tunco-a");
        Experience expA2 = SeedExperience(factory, companyA, "Ruta del café en Apaneca", "cafe-apaneca-a");
        Experience expB1 = SeedExperience(factory, companyB, "Volcán Ilamatepec Pro", "volcan-b");

        // 2. Sin reseñas aún -> debe retornar HasData = false y AverageRating = null (no 0)
        SetBearer(client, operatorAToken);
        HttpResponseMessage emptyResp = await client.GetAsync("/api/operator/kpis/reviews");
        Assert.Equal(HttpStatusCode.OK, emptyResp.StatusCode);
        OperatorReviewKpisDto emptyKpis = (await emptyResp.Content.ReadFromJsonAsync<OperatorReviewKpisDto>(JsonOptions))!;
        Assert.False(emptyKpis.HasData);
        Assert.Null(emptyKpis.AverageRating);
        Assert.Null(emptyKpis.ResponseRatePercentage);
        Assert.Equal(0, emptyKpis.TotalReviews);

        // 3. Registrar visitante verificado y crear reseñas en distintas fechas y negocios
        User visitor = SeedVisitor(factory, "viajero.kpis@rutasv.com", "Sofía", "Martínez");
        DateTime nowUtc = DateTime.UtcNow;

        // Reseñas del Operador A:
        // - expA1: 5★ hace 2 días (respondida), 4★ hace 20 días
        // - expA2: 3★ hace 60 días
        // - expA1: 1★ OCULTA (NO debe contarse)
        Review r1 = SeedReview(factory, expA1.Id, visitor.Id, 5, "Excelente", "Muy recomendado", nowUtc.AddDays(-2), ReviewStatus.VISIBLE, "¡Gracias por visitarnos!", operatorAId);
        _ = SeedReview(factory, expA1.Id, visitor.Id, 4, "Muy buena", "Instructor atento", nowUtc.AddDays(-20), ReviewStatus.VISIBLE);
        _ = SeedReview(factory, expA2.Id, visitor.Id, 3, "Buena", "Bonito recorrido", nowUtc.AddDays(-60), ReviewStatus.VISIBLE);
        _ = SeedReview(factory, expA1.Id, visitor.Id, 1, "Oculta", "Moderada", nowUtc.AddDays(-1), ReviewStatus.OCULTA);

        // Reseña del Operador B (NO debe contaminar KPIs del Operador A)
        _ = SeedReview(factory, expB1.Id, visitor.Id, 1, "Otro negocio", "No debe contarse en A", nowUtc.AddDays(-1), ReviewStatus.VISIBLE);

        // 4. KPIs globales del Operador A (periodo = all): 3 reseñas (5, 4, 3 => promedio 4.00)
        HttpResponseMessage allResp = await client.GetAsync("/api/operator/kpis/reviews?period=all");
        Assert.Equal(HttpStatusCode.OK, allResp.StatusCode);
        OperatorReviewKpisDto allKpis = (await allResp.Content.ReadFromJsonAsync<OperatorReviewKpisDto>(JsonOptions))!;
        Assert.True(allKpis.HasData);
        Assert.Equal(3, allKpis.TotalReviews);
        Assert.Equal(4.00m, allKpis.AverageRating);
        Assert.Equal(1, allKpis.RespondedReviews);
        Assert.Equal(33.3m, allKpis.ResponseRatePercentage);
        Assert.Equal(1, allKpis.StarDistribution.Single(s => s.Stars == 5).Count);
        Assert.Equal(1, allKpis.StarDistribution.Single(s => s.Stars == 4).Count);
        Assert.Equal(1, allKpis.StarDistribution.Single(s => s.Stars == 3).Count);
        Assert.Equal(0, allKpis.StarDistribution.Single(s => s.Stars == 2).Count);
        Assert.Equal(0, allKpis.StarDistribution.Single(s => s.Stars == 1).Count);

        // 5. Filtrar por experiencia expA1 (5 y 4 => promedio 4.50, total 2)
        HttpResponseMessage byExpResp = await client.GetAsync($"/api/operator/kpis/reviews?experienceId={expA1.Id}&period=all");
        Assert.Equal(HttpStatusCode.OK, byExpResp.StatusCode);
        OperatorReviewKpisDto byExpKpis = (await byExpResp.Content.ReadFromJsonAsync<OperatorReviewKpisDto>(JsonOptions))!;
        Assert.True(byExpKpis.HasData);
        Assert.Equal(2, byExpKpis.TotalReviews);
        Assert.Equal(4.50m, byExpKpis.AverageRating);
        Assert.Equal(expA1.Id, byExpKpis.ExperienceId);

        // 6. Filtrar por periodo 7d (solo r1 hace 2 días => 5.00, total 1)
        HttpResponseMessage last7Resp = await client.GetAsync("/api/operator/kpis/reviews?period=7d");
        Assert.Equal(HttpStatusCode.OK, last7Resp.StatusCode);
        OperatorReviewKpisDto last7Kpis = (await last7Resp.Content.ReadFromJsonAsync<OperatorReviewKpisDto>(JsonOptions))!;
        Assert.True(last7Kpis.HasData);
        Assert.Equal(1, last7Kpis.TotalReviews);
        Assert.Equal(5.00m, last7Kpis.AverageRating);

        // 7. Filtrar por experiencia expA2 en periodo 7d (sin reseñas en ese rango => HasData = false, AverageRating = null)
        HttpResponseMessage emptyFilterResp = await client.GetAsync($"/api/operator/kpis/reviews?experienceId={expA2.Id}&period=7d");
        Assert.Equal(HttpStatusCode.OK, emptyFilterResp.StatusCode);
        OperatorReviewKpisDto emptyFilterKpis = (await emptyFilterResp.Content.ReadFromJsonAsync<OperatorReviewKpisDto>(JsonOptions))!;
        Assert.False(emptyFilterKpis.HasData);
        Assert.Null(emptyFilterKpis.AverageRating);
        Assert.Equal(0, emptyFilterKpis.TotalReviews);

        // 8. Operador A intenta consultar KPIs filtrando por experiencia del Operador B -> 403 Forbidden
        HttpResponseMessage crossTenantResp = await client.GetAsync($"/api/operator/kpis/reviews?experienceId={expB1.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, crossTenantResp.StatusCode);

        // 9. Operador B solo ve su propia reseña (1★, total 1)
        SetBearer(client, operatorBToken);
        HttpResponseMessage opBResp = await client.GetAsync("/api/operator/kpis/reviews?period=all");
        Assert.Equal(HttpStatusCode.OK, opBResp.StatusCode);
        OperatorReviewKpisDto opBKpis = (await opBResp.Content.ReadFromJsonAsync<OperatorReviewKpisDto>(JsonOptions))!;
        Assert.True(opBKpis.HasData);
        Assert.Equal(1, opBKpis.TotalReviews);
        Assert.Equal(1.00m, opBKpis.AverageRating);

        // 10. Operador A responde reseña vía endpoint y consulta listado paginado
        SetBearer(client, operatorAToken);
        HttpResponseMessage replyResp = await client.PostAsJsonAsync($"/api/reviews/{r1.Id}/reply", new ReplyReviewRequest("¡Muchas gracias Sofía!"));
        Assert.Equal(HttpStatusCode.OK, replyResp.StatusCode);
        ReviewDto replied = (await replyResp.Content.ReadFromJsonAsync<ReviewDto>(JsonOptions))!;
        Assert.Equal("¡Muchas gracias Sofía!", replied.OperatorReply);

        HttpResponseMessage listResp = await client.GetAsync("/api/reviews/operator?period=all");
        Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
        PagedResponse<ReviewDto> listed = (await listResp.Content.ReadFromJsonAsync<PagedResponse<ReviewDto>>(JsonOptions))!;
        Assert.Equal(3, listed.TotalRecords);
    }

    [Fact]
    public async Task CreateReviewOnCompletedReservation_ShouldUpdateKpisAndPreventDuplicates()
    {
        using AuthWebApplicationFactory factory = new();
        HttpClient client = factory.CreateClient();

        (string operatorToken, Guid _, Company company) = await SeedOperatorAndCompanyAsync(
            factory, client, "op.reviewflow@rutasv.com", "Olas SV");

        // Crear experiencia publicada + disponibilidad + reserva completada
        Experience exp = SeedExperience(factory, company, "Clases de Surf El Sunzal", "surf-sunzal");

        SetBearer(client, operatorToken);
        string futureDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        HttpResponseMessage slotResp = await client.PostAsJsonAsync($"/api/experiences/{exp.Id}/availabilities", new CreateAvailabilityRequest(
            Date: futureDate, StartTime: "09:00", EndTime: "11:00", TotalCapacity: 6));
        Assert.Equal(HttpStatusCode.Created, slotResp.StatusCode);
        AvailabilityDto slot = (await slotResp.Content.ReadFromJsonAsync<AvailabilityDto>(JsonOptions))!;

        // Registrar y verificar turista
        HttpResponseMessage regResp = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(
            "turista.rev@rutasv.com", "Turista123!", "Carlos", "Gómez", "7111-2222"));
        Assert.Equal(HttpStatusCode.OK, regResp.StatusCode);
        AuthResponse touristAuth = (await regResp.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;

        string verifyToken = factory.Store.SentVerificationTokensByEmail["turista.rev@rutasv.com"];
        _ = await client.PostAsJsonAsync("/api/auth/verify-email", new VerifyEmailRequest(verifyToken));

        // Visitante no puede consultar KPIs de operador -> 403 Forbidden
        SetBearer(client, touristAuth.Token);
        HttpResponseMessage forbiddenKpis = await client.GetAsync("/api/operator/kpis/reviews");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenKpis.StatusCode);

        // Crear reserva
        HttpResponseMessage bookResp = await client.PostAsJsonAsync("/api/reservations", new CreateReservationRequest(
            exp.Id, slot.Id, 2, "Carlos Gómez", "turista.rev@rutasv.com", "7111-2222"));
        Assert.Equal(HttpStatusCode.Created, bookResp.StatusCode);
        ReservationDto reservation = (await bookResp.Content.ReadFromJsonAsync<ReservationDto>(JsonOptions))!;

        // Intentar reseñar antes de completar -> 400 Bad Request
        HttpResponseMessage prematureResp = await client.PostAsJsonAsync(
            $"/api/reservations/{reservation.Id}/reviews",
            new CreateReviewRequest(5, "Pronto", "Aún no voy"));
        Assert.Equal(HttpStatusCode.BadRequest, prematureResp.StatusCode);

        // Operador confirma y completa la reserva
        SetBearer(client, operatorToken);
        _ = await client.PostAsync($"/api/reservations/{reservation.Id}/confirm", null);
        HttpResponseMessage completeResp = await client.PostAsync($"/api/reservations/{reservation.Id}/complete", null);
        Assert.Equal(HttpStatusCode.OK, completeResp.StatusCode);

        // Turista deja reseña de 5 estrellas
        SetBearer(client, touristAuth.Token);
        HttpResponseMessage createReviewResp = await client.PostAsJsonAsync(
            $"/api/reservations/{reservation.Id}/reviews",
            new CreateReviewRequest(5, "Inolvidable", "Excelente atención y seguridad."));
        Assert.Equal(HttpStatusCode.Created, createReviewResp.StatusCode);

        // Turista consulta sus propias reseñas (/api/reviews/my) y verifica la reseña creada
        List<ReviewDto> myReviews = (await client.GetFromJsonAsync<List<ReviewDto>>("/api/reviews/my", JsonOptions))!;
        Assert.Single(myReviews);
        Assert.Equal(reservation.Id, myReviews[0].ReservationId);
        Assert.Equal((short)5, myReviews[0].Rating);

        // Segunda reseña en misma reserva -> 409 Conflict
        HttpResponseMessage dupResp = await client.PostAsJsonAsync(
            $"/api/reservations/{reservation.Id}/reviews",
            new CreateReviewRequest(4, "Duplicada", "No debe permitirse"));
        Assert.Equal(HttpStatusCode.Conflict, dupResp.StatusCode);

        // Operador consulta KPIs y ve reflejada la reseña
        SetBearer(client, operatorToken);
        OperatorReviewKpisDto kpis = (await client.GetFromJsonAsync<OperatorReviewKpisDto>("/api/operator/kpis/reviews", JsonOptions))!;
        Assert.True(kpis.HasData);
        Assert.Equal(1, kpis.TotalReviews);
        Assert.Equal(5.00m, kpis.AverageRating);
        Assert.Equal(100.0m, kpis.StarDistribution.Single(s => s.Stars == 5).Percentage);
    }

    [Fact]
    public async Task CreateReviewOnElapsedConfirmedReservation_ShouldAutoCompleteAndAllowReview_WhileBlockingCancelled()
    {
        using AuthWebApplicationFactory factory = new();
        HttpClient client = factory.CreateClient();

        (string operatorToken, Guid _, Company company) = await SeedOperatorAndCompanyAsync(
            factory, client, "op.autocomp@rutasv.com", "Volcanes Auto SV");
        Experience exp = SeedExperience(factory, company, "Caminata Santa Ana", "caminata-santa-ana");

        HttpResponseMessage regResp = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(
            "turista.auto@rutasv.com", "Turista123!", "Lucía", "Castro", "7333-4444"));
        Assert.Equal(HttpStatusCode.OK, regResp.StatusCode);
        AuthResponse touristAuth = (await regResp.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
        User visitor = factory.Store.Users.Values.Single(u => u.Email == "turista.auto@rutasv.com");
        visitor.EmailVerified = true;
        visitor.Status = UserStatus.ACTIVO;

        Availability pastSlot = new()
        {
            Id = Guid.NewGuid(),
            ExperienceId = exp.Id,
            Date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-14)),
            StartTime = new TimeOnly(9, 0),
            EndTime = new TimeOnly(12, 0),
            TotalCapacity = 10,
            ReservedCapacity = 2,
            Status = AvailabilityStatus.ABIERTA
        };
        factory.Store.Availabilities[pastSlot.Id] = pastSlot;

        Reservation pastConfirmed = new()
        {
            Id = Guid.NewGuid(),
            ReservationCode = "RSV-2026-PAST01",
            ExperienceId = exp.Id,
            AvailabilityId = pastSlot.Id,
            VisitorId = visitor.Id,
            CreatedBy = visitor.Id,
            Source = ReservationSource.WEB,
            PeopleCount = 2,
            UnitPrice = 40m,
            Total = 80m,
            Status = ReservationStatus.CONFIRMADA,
            PaymentStatus = PaymentStatus.PAGADO_DEMO,
            ContactName = "Lucía Castro",
            CreatedAt = DateTime.UtcNow.AddDays(-21),
            ConfirmedAt = DateTime.UtcNow.AddDays(-21)
        };
        factory.Store.Reservations[pastConfirmed.Id] = pastConfirmed;

        Reservation pastCancelled = new()
        {
            Id = Guid.NewGuid(),
            ReservationCode = "RSV-2026-PAST02",
            ExperienceId = exp.Id,
            AvailabilityId = pastSlot.Id,
            VisitorId = visitor.Id,
            CreatedBy = visitor.Id,
            Source = ReservationSource.WEB,
            PeopleCount = 1,
            UnitPrice = 40m,
            Total = 40m,
            Status = ReservationStatus.CANCELADA,
            PaymentStatus = PaymentStatus.REEMBOLSADO_DEMO,
            ContactName = "Lucía Castro",
            CreatedAt = DateTime.UtcNow.AddDays(-21),
            CancelledAt = DateTime.UtcNow.AddDays(-18)
        };
        factory.Store.Reservations[pastCancelled.Id] = pastCancelled;

        // Turista reseña reserva CONFIRMADA cuya fecha fue hace 2 semanas -> se autocompleta y crea reseña
        SetBearer(client, touristAuth.Token);
        HttpResponseMessage reviewResp = await client.PostAsJsonAsync(
            $"/api/reservations/{pastConfirmed.Id}/reviews",
            new CreateReviewRequest(5, "Espectacular", "La vista del cráter fue increíble."));
        Assert.Equal(HttpStatusCode.Created, reviewResp.StatusCode);

        // Verificar que la reserva pasó a COMPLETADA con historial del sistema
        Assert.Equal(ReservationStatus.COMPLETADA, factory.Store.Reservations[pastConfirmed.Id].Status);
        Assert.NotNull(factory.Store.Reservations[pastConfirmed.Id].CompletedAt);
        Assert.Contains(
            factory.Store.ReservationHistories.Values,
            h => h.ReservationId == pastConfirmed.Id && h.NewStatus == ReservationStatus.COMPLETADA && h.ChangedBy is null);

        // Reserva CANCELADA vencida NO puede reseñarse -> 400 Bad Request
        HttpResponseMessage cancelledReviewResp = await client.PostAsJsonAsync(
            $"/api/reservations/{pastCancelled.Id}/reviews",
            new CreateReviewRequest(1, "Cancelada", "No debería permitirse"));
        Assert.Equal(HttpStatusCode.BadRequest, cancelledReviewResp.StatusCode);

        // Operador ve el KPI actualizado con la nueva reseña
        SetBearer(client, operatorToken);
        OperatorReviewKpisDto kpis = (await client.GetFromJsonAsync<OperatorReviewKpisDto>("/api/operator/kpis/reviews", JsonOptions))!;
        Assert.True(kpis.HasData);
        Assert.Equal(1, kpis.TotalReviews);
        Assert.Equal(5.00m, kpis.AverageRating);
    }

    private static async Task<(string Token, Guid OperatorId, Company Company)> SeedOperatorAndCompanyAsync(
        AuthWebApplicationFactory factory,
        HttpClient client,
        string email,
        string tradeName)
    {
        HttpResponseMessage regResp = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(
            email, "Operador123!", "Ana", "Operadora", "7222-3333"));
        Assert.Equal(HttpStatusCode.OK, regResp.StatusCode);

        User opUser = factory.Store.Users.Values.Single(u => string.Equals(u.Email, email, StringComparison.OrdinalIgnoreCase));
        opUser.Role = UserRole.OPERADOR;
        opUser.Status = UserStatus.ACTIVO;
        opUser.EmailVerified = true;

        Company company = new()
        {
            Id = Guid.NewGuid(),
            OperatorId = opUser.Id,
            TradeName = tradeName,
            MunicipalityId = 16,
            Status = CompanyStatus.APROBADA,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        factory.Store.Companies[company.Id] = company;

        HttpResponseMessage loginResp = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(
            email, "Operador123!"));
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
        AuthResponse authed = (await loginResp.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;

        return (authed.Token, opUser.Id, company);
    }

    private static Experience SeedExperience(AuthWebApplicationFactory factory, Company company, string title, string slug)
    {
        Experience exp = new()
        {
            Id = Guid.NewGuid(),
            CompanyId = company.Id,
            Company = company,
            Title = title,
            Slug = slug,
            ShortDescription = "Descripción corta de prueba",
            Description = "Descripción larga de prueba para la experiencia turística.",
            Price = 40m,
            Currency = "USD",
            MunicipalityId = 16,
            Latitude = 13.4926m,
            Longitude = -89.3831m,
            Status = ExperienceStatus.PUBLICADA,
            PublishedAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        factory.Store.Experiences[exp.Id] = exp;
        return exp;
    }

    private static User SeedVisitor(AuthWebApplicationFactory factory, string email, string firstName, string lastName)
    {
        User user = new()
        {
            Id = Guid.NewGuid(),
            Email = email,
            FirstName = firstName,
            LastName = lastName,
            Role = UserRole.VISITANTE,
            Status = UserStatus.ACTIVO,
            EmailVerified = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        factory.Store.Users[user.Id] = user;
        return user;
    }

    private static Review SeedReview(
        AuthWebApplicationFactory factory,
        Guid experienceId,
        Guid visitorId,
        short rating,
        string title,
        string comment,
        DateTime createdAtUtc,
        ReviewStatus status,
        string? reply = null,
        Guid? repliedBy = null)
    {
        Review review = new()
        {
            Id = Guid.NewGuid(),
            ReservationId = Guid.NewGuid(),
            ExperienceId = experienceId,
            VisitorId = visitorId,
            Rating = rating,
            Title = title,
            Comment = comment,
            Status = status,
            OperatorReply = reply,
            RepliedBy = repliedBy,
            RepliedAt = reply is not null ? createdAtUtc.AddHours(2) : null,
            CreatedAt = createdAtUtc,
            UpdatedAt = createdAtUtc
        };
        factory.Store.Reviews[review.Id] = review;
        return review;
    }

    private static void SetBearer(HttpClient client, string token)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }
}
