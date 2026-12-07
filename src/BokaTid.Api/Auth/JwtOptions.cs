namespace BokaTid.Api.Auth;

public class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;

    /// <summary>Hemlig signeringsnyckel. Minst 32 tecken. Sätts via User Secrets / miljövariabel – aldrig i Git.</summary>
    public string Key { get; set; } = string.Empty;

    public int ExpiresMinutes { get; set; } = 60;
}

/// <summary>Namn på claims i vår JWT. Vi stänger av Microsofts automatiska omskrivning av claim-namn.</summary>
public static class AppClaims
{
    public const string UserId = "sub";
    public const string Email = "email";
    public const string Role = "role";
    public const string Name = "name";
}
