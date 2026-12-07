using BokaTid.Api.Auth;
using BokaTid.Api.Data;
using BokaTid.Api.Domain;

namespace BokaTid.Api.Services;

public interface IAuditService
{
    Task LogAsync(string action, string entityName, string? entityId, bool success,
        string? details = null, string? userId = null);
}

/// <summary>
/// Sparar säkerhetsrelevanta händelser i AuditLogs. Inga lösenord, tokens eller personuppgifter
/// skrivs hit – bara användar-id, vad som hände och på vilken resurs.
/// </summary>
public class AuditService(AppDbContext db, ICurrentUser currentUser, TimeProvider timeProvider,
    ILogger<AuditService> logger) : IAuditService
{
    public async Task LogAsync(string action, string entityName, string? entityId, bool success,
        string? details = null, string? userId = null)
    {
        try
        {
            db.AuditLogs.Add(new AuditLog
            {
                UserId = userId ?? currentUser.Id,
                Action = action,
                EntityName = entityName,
                EntityId = entityId,
                Success = success,
                Details = details is { Length: > 500 } ? details[..500] : details,
                Timestamp = timeProvider.GetUtcNow().UtcDateTime,
            });
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            // Audit får aldrig stoppa själva anropet, men felet ska synas i loggen.
            logger.LogError(ex, "Kunde inte skriva audit-händelse {Action}", action);
        }
    }
}
