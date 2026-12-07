using BokaTid.Api.Data;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BokaTid.Api.Infrastructure;

/// <summary>
/// Fångar alla ohanterade fel, loggar dem och returnerar ett ProblemDetails-svar
/// UTAN stacktrace eller interna detaljer till klienten.
/// </summary>
public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, IProblemDetailsService problemDetails)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        logger.LogError(exception, "Ohanterat fel vid {Method} {Path} (TraceId {TraceId})",
            httpContext.Request.Method, httpContext.Request.Path, httpContext.TraceIdentifier);

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;

        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "Ett oväntat fel inträffade.",
                Detail = "Försök igen senare. Ange TraceId om du kontaktar supporten.",
                Extensions = { ["traceId"] = httpContext.TraceIdentifier },
            },
        });
    }
}

/// <summary>Grundläggande säkerhetsheaders på alla svar.</summary>
public class SecurityHeadersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        return next(context);
    }
}

public static class DatabaseInitializer
{
    /// <summary>
    /// Skapar/uppdaterar databasen och lägger in påhittad testdata.
    /// Körs när Database:InitializeOnStartup är true (standard i Development).
    /// </summary>
    public static async Task InitializeDatabaseAsync(this WebApplication app)
    {
        var initialize = app.Configuration.GetValue("Database:InitializeOnStartup", app.Environment.IsDevelopment());
        if (!initialize) return;

        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<AppDbContext>>();

        if (db.Database.IsRelational() && db.Database.GetMigrations().Any())
        {
            logger.LogInformation("Kör databasmigrationer");
            await db.Database.MigrateAsync();
        }
        else
        {
            // Ingen migration skapad ännu (eller testdatabas) – skapa schemat direkt från modellen.
            logger.LogWarning("Inga migrationer hittades – använder EnsureCreated. Skapa en migration med 'dotnet ef migrations add InitialCreate'.");
            await db.Database.EnsureCreatedAsync();
        }

        if (app.Configuration.GetValue("Seed:Enabled", false))
        {
            var seeder = scope.ServiceProvider.GetRequiredService<DbSeeder>();
            await seeder.SeedAsync();
        }
    }



}
