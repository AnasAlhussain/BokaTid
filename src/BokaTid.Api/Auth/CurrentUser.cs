using System.Security.Claims;

namespace BokaTid.Api.Auth;

/// <summary>
/// Den inloggade användaren, hämtad från den validerade JWT-token.
/// Id och roll tas ALDRIG från request-body eller query-sträng.
/// </summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }
    string? Id { get; }
    string? Role { get; }
}

public class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;
    public string? Id => Principal?.FindFirstValue(AppClaims.UserId);
    public string? Role => Principal?.FindFirstValue(AppClaims.Role);
}

public static class ClaimsPrincipalExtensions
{
    public static string? GetUserId(this ClaimsPrincipal principal) => principal.FindFirstValue(AppClaims.UserId);
}
