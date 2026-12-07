using BokaTid.Api.Domain;
using BokaTid.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace BokaTid.Api.Auth;

/// <summary>
/// Loggar nekad åtkomst (401/403) innan standardhanteringen skickar svaret.
/// Gör att vi kan se i loggen när någon försöker nå något de inte får.
/// </summary>
public class LoggingAuthorizationResultHandler(ILogger<LoggingAuthorizationResultHandler> logger)
    : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Forbidden)
        {
            var userId = context.User.GetUserId();
            var role = context.User.FindFirst(AppClaims.Role)?.Value;

            logger.LogWarning("Åtkomst nekad (403): användare {UserId} med roll {Role} försökte {Method} {Path}",
                userId, role, context.Request.Method, context.Request.Path);

            var audit = context.RequestServices.GetRequiredService<IAuditService>();
            await audit.LogAsync(AuditActions.AccessDenied, "Endpoint", null, success: false,
                details: $"{context.Request.Method} {context.Request.Path}", userId: userId);
        }
        else if (authorizeResult.Challenged)
        {
            logger.LogInformation("Ej autentiserad (401): {Method} {Path}", context.Request.Method, context.Request.Path);
        }

        await _default.HandleAsync(next, context, policy, authorizeResult);
    }
}
