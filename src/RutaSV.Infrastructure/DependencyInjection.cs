using System.Text;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

using Npgsql;

using RutaSV.Application.Bookings.Repository;
using RutaSV.Application.Catalog.Repository;
using RutaSV.Application.Common.Storage;
using RutaSV.Application.Identity.Repository;
using RutaSV.Application.Identity.Security;
using RutaSV.Application.Identity.Service;
using RutaSV.Application.Reviews.Repository;
using RutaSV.Infrastructure.Bookings;
using RutaSV.Infrastructure.Email;
using RutaSV.Infrastructure.Persistence;
using RutaSV.Infrastructure.Repositories;
using RutaSV.Infrastructure.Security;
using RutaSV.Infrastructure.Storage;

namespace RutaSV.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Agrega los servicios de infraestructura al contenedor de servicios.
    /// </summary>
    /// <param name="services">El contenedor de servicios.</param>
    /// <param name="configuration">La configuración de la aplicación.</param>
    /// <returns>El contenedor de servicios actualizado.</returns>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Permite usar variables DB_* en producción y conserva la cadena de conexión estándar.
        string? connectionString = configuration.GetConnectionString("DefaultConnection");
        string? dbHost = configuration["DB_HOST"];

        if (!string.IsNullOrWhiteSpace(dbHost))
        {
            string dbName = configuration["DB_NAME"]
                ?? throw new InvalidOperationException("DB_NAME es requerida cuando DB_HOST está configurada.");
            string dbUser = configuration["DB_USER"]
                ?? throw new InvalidOperationException("DB_USER es requerida cuando DB_HOST está configurada.");
            string dbPassword = configuration["DB_PASSWORD"]
                ?? throw new InvalidOperationException("DB_PASSWORD es requerida cuando DB_HOST está configurada.");

            connectionString = new NpgsqlConnectionStringBuilder
            {
                Host = dbHost,
                Port = int.TryParse(configuration["DB_PORT"], out int dbPort) ? dbPort : 5432,
                Database = dbName,
                Username = dbUser,
                Password = dbPassword
            }.ConnectionString;
        }

        // Configura el contexto de la base de datos utilizando Npgsql (PostgreSQL) y la cadena de conexión proporcionada.
        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseNpgsql(connectionString));

        // Agrega los repositorios al contenedor de servicios con un tiempo de vida "scoped" (una instancia por solicitud).
        // Scoped  permite que cada solicitud HTTP tenga su propia instancia de los repositorios, lo que es útil para mantener el estado de la base de datos durante la solicitud.
        // Y que cuando se guarde en uno de los repositorios, se pueda reflejar en los demás repositorios que estén usando la misma instancia del contexto de base de datos.
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IUserTokenRepository, UserTokenRepository>();
        services.AddScoped<ICompanyRepository, CompanyRepository>();
        services.AddScoped<IOperatorRequestRepository, OperatorRequestRepository>();
        services.AddScoped<ICatalogLookupRepository, CatalogLookupRepository>();
        services.AddScoped<IExperienceRepository, ExperienceRepository>();
        services.AddScoped<IAvailabilityRepository, AvailabilityRepository>();
        services.AddScoped<IFavoriteRepository, FavoriteRepository>();
        services.AddScoped<IReservationRepository, ReservationRepository>();
        services.AddScoped<IReviewRepository, ReviewRepository>();
        services.AddScoped<IDiscoverRepository, DiscoverRepository>();
        services.AddScoped<IOperatorReportRepository, OperatorReportRepository>();

        // Agrega los servicios de seguridad y autenticación al contenedor de servicios.
        services.AddScoped<IJwtProvider, JwtProvider>();
        services.AddScoped<IGoogleAuthService, GoogleAuthService>();
        services.AddSingleton<IBackgroundEmailQueue, BackgroundEmailQueue>();
        services.AddHostedService<BackgroundEmailWorker>();
        services.AddHostedService<ReservationAutoCompletionWorker>();
        services.AddScoped<SmtpEmailService>();
        services.AddScoped<IEmailService>(sp => sp.GetRequiredService<SmtpEmailService>());
        services.AddScoped<IFileStorageService, MinioStorageService>();

        string? jwtSecret = configuration["Jwt:SecretKey"]; // Obtiene la clave secreta para la firma de tokens JWT desde la configuración.

        // Si la clave secreta no está vacía, configura la autenticación JWT utilizando la clave secreta y los parámetros de validación del token.
        if (!string.IsNullOrWhiteSpace(jwtSecret))
        {
            string issuer = configuration["Jwt:Issuer"] ?? "RutaSV.Api"; // Valor predeterminado del emisor del token JWT si no se proporciona en la configuración.
            string audience = configuration["Jwt:Audience"] ?? "RutaSV.Client"; // Valor predeterminado de el destinatario del token JWT si no se proporciona en la configuración.

            services
                .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    // Configura los parámetros de validación del token JWT, incluyendo la validación del emisor, destinatario, tiempo de vida y clave de firma.
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidateAudience = true,
                        ValidateLifetime = true,
                        ValidateIssuerSigningKey = true,
                        ValidIssuer = issuer,
                        ValidAudience = audience,
                        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
                    };
                });
        }

        return services; // Devuelve el contenedor de servicios para permitir la encadenación de llamadas.
    }
}
