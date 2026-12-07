using BokaTid.Api.Auth;
using BokaTid.Api.Domain;
using BokaTid.Api.Dtos;
using Microsoft.AspNetCore.Identity;

namespace BokaTid.Api.Services;

public interface IAuthService
{
    Task<ServiceResult<UserDto>> RegisterAsync(RegisterRequest request);
    Task<ServiceResult<LoginResponse>> LoginAsync(LoginRequest request);
    Task<ServiceResult<UserDto>> GetCurrentUserAsync();
}

public class AuthService(
    UserManager<AppUser> userManager,
    SignInManager<AppUser> signInManager,
    ITokenService tokenService,
    ICurrentUser currentUser,
    IAuditService audit,
    TimeProvider timeProvider,
    ILogger<AuthService> logger) : IAuthService
{
    // Samma meddelande oavsett orsak, så att man inte kan ta reda på vilka konton som finns.
    private const string InvalidLogin = "Fel e-post eller lösenord.";

    public async Task<ServiceResult<UserDto>> RegisterAsync(RegisterRequest request)
    {
        var user = new AppUser
        {
            UserName = request.Email,
            Email = request.Email,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            PhoneNumber = request.PhoneNumber,
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime,
        };

        var result = await userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            // Avslöja inte att e-postadressen redan används.
            var errors = result.Errors
                .Where(e => e.Code is not (nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName)))
                .Select(e => e.Description)
                .ToList();

            var message = errors.Count > 0 ? string.Join(" ", errors) : "Kontot kunde inte skapas. Kontrollera uppgifterna.";
            return ServiceResult<UserDto>.BadRequest(message);
        }

        // Nya konton blir ALLTID kunder. Rollen kan inte väljas av användaren själv.
        await userManager.AddToRoleAsync(user, Roles.Customer);

        logger.LogInformation("Nytt kundkonto {UserId} registrerat", user.Id);
        await audit.LogAsync(AuditActions.Register, nameof(AppUser), user.Id, success: true, userId: user.Id);

        return ServiceResult<UserDto>.Created(ToDto(user, Roles.Customer));
    }

    public async Task<ServiceResult<LoginResponse>> LoginAsync(LoginRequest request)
    {
        var user = await userManager.FindByEmailAsync(request.Email);

        if (user is null || !user.IsActive)
        {
            logger.LogWarning("Misslyckad inloggning: okänt eller inaktivt konto");
            await audit.LogAsync(AuditActions.LoginFailed, nameof(AppUser), user?.Id, success: false,
                details: user is null ? "Okänt konto" : "Inaktivt konto", userId: user?.Id);
            return ServiceResult<LoginResponse>.Unauthorized(InvalidLogin);
        }

        // lockoutOnFailure: true – kontot låses efter för många felaktiga försök (se Identity-inställningar).
        var check = await signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (!check.Succeeded)
        {
            logger.LogWarning("Misslyckad inloggning för {UserId}. Låst: {IsLockedOut}", user.Id, check.IsLockedOut);
            await audit.LogAsync(AuditActions.LoginFailed, nameof(AppUser), user.Id, success: false,
                details: check.IsLockedOut ? "Kontot är låst" : "Fel lösenord", userId: user.Id);
            return ServiceResult<LoginResponse>.Unauthorized(InvalidLogin);
        }

        var role = await GetRoleAsync(user);
        var (token, expiresAt) = tokenService.CreateToken(user, role);

        logger.LogInformation("Användare {UserId} loggade in med roll {Role}", user.Id, role);
        await audit.LogAsync(AuditActions.Login, nameof(AppUser), user.Id, success: true, userId: user.Id);

        return ServiceResult<LoginResponse>.Ok(new LoginResponse(token, expiresAt, ToDto(user, role)));
    }

    public async Task<ServiceResult<UserDto>> GetCurrentUserAsync()
    {
        if (currentUser.Id is null) return ServiceResult<UserDto>.NotFound();

        var user = await userManager.FindByIdAsync(currentUser.Id);
        if (user is null) return ServiceResult<UserDto>.NotFound();

        return ServiceResult<UserDto>.Ok(ToDto(user, await GetRoleAsync(user)));
    }

    private async Task<string> GetRoleAsync(AppUser user) =>
        (await userManager.GetRolesAsync(user)).FirstOrDefault() ?? Roles.Customer;

    internal static UserDto ToDto(AppUser user, string role) =>
        new(user.Id, user.Email ?? string.Empty, user.FirstName, user.LastName, user.PhoneNumber, role, user.IsActive);
}
