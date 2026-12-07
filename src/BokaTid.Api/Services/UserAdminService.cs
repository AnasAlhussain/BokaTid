using BokaTid.Api.Auth;
using BokaTid.Api.Data;
using BokaTid.Api.Domain;
using BokaTid.Api.Dtos;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BokaTid.Api.Services;

public interface IUserAdminService
{
    Task<ServiceResult<IReadOnlyList<UserDto>>> GetUsersInRoleAsync(string role);
    Task<ServiceResult<UserDto>> CreateUserAsync(CreateUserRequest request, string role);
    Task<ServiceResult<UserDto>> ChangeRoleAsync(string userId, string newRole);
    Task<ServiceResult<UserDto>> SetActiveAsync(string userId, bool isActive);
    Task<ServiceResult<PagedResult<AuditLogDto>>> GetAuditLogsAsync(int page, int pageSize);
}

/// <summary>
/// Hantering av konton och roller.
/// Admin: får hantera anställda och kunder.  SuperAdmin: får dessutom hantera admins och ändra roller.
/// </summary>
public class UserAdminService(
    AppDbContext db,
    UserManager<AppUser> userManager,
    ICurrentUser currentUser,
    IAuditService audit,
    ILogger<UserAdminService> logger) : IUserAdminService
{
    private bool IsSuperAdmin => currentUser.Role == Roles.SuperAdmin;

    /// <summary>Vilka roller den inloggade får skapa, lista och (in)aktivera.</summary>
    private bool MayManage(string targetRole) => currentUser.Role switch
    {
        Roles.SuperAdmin => true,
        Roles.Admin => targetRole is Roles.Employee or Roles.Customer,
        _ => false,
    };

    public async Task<ServiceResult<IReadOnlyList<UserDto>>> GetUsersInRoleAsync(string role)
    {
        if (!Roles.All.Contains(role)) return ServiceResult<IReadOnlyList<UserDto>>.BadRequest("Okänd roll.");
        if (!MayManage(role)) return ServiceResult<IReadOnlyList<UserDto>>.Forbidden();

        var users = await userManager.GetUsersInRoleAsync(role);
        var list = users.OrderBy(u => u.LastName).ThenBy(u => u.FirstName)
                        .Select(u => AuthService.ToDto(u, role)).ToList();
        return ServiceResult<IReadOnlyList<UserDto>>.Ok(list);
    }

    public async Task<ServiceResult<UserDto>> CreateUserAsync(CreateUserRequest request, string role)
    {
        if (role is not (Roles.Employee or Roles.Admin))
            return ServiceResult<UserDto>.BadRequest("Endast anställda och administratörer kan skapas här.");

        if (!MayManage(role))
        {
            logger.LogWarning("{UserId} ({Role}) försökte skapa konto med roll {TargetRole}",
                currentUser.Id, currentUser.Role, role);
            return ServiceResult<UserDto>.Forbidden();
        }

        var user = new AppUser
        {
            UserName = request.Email,
            Email = request.Email,
            EmailConfirmed = true,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            PhoneNumber = request.PhoneNumber,
        };

        var result = await userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
            return ServiceResult<UserDto>.BadRequest(string.Join(" ", result.Errors.Select(e => e.Description)));

        await userManager.AddToRoleAsync(user, role);

        logger.LogInformation("{UserId} skapade konto {NewUserId} med roll {Role}", currentUser.Id, user.Id, role);
        await audit.LogAsync(AuditActions.UserCreated, nameof(AppUser), user.Id, success: true, details: $"Roll: {role}");

        return ServiceResult<UserDto>.Created(AuthService.ToDto(user, role));
    }

    public async Task<ServiceResult<UserDto>> ChangeRoleAsync(string userId, string newRole)
    {
        if (!IsSuperAdmin) return ServiceResult<UserDto>.Forbidden();
        if (!Roles.All.Contains(newRole)) return ServiceResult<UserDto>.BadRequest("Okänd roll.");
        if (userId == currentUser.Id) return ServiceResult<UserDto>.BadRequest("Du kan inte ändra din egen roll.");

        var user = await userManager.FindByIdAsync(userId);
        if (user is null) return ServiceResult<UserDto>.NotFound("Användaren hittades inte.");

        var currentRoles = await userManager.GetRolesAsync(user);
        if (currentRoles.Contains(Roles.SuperAdmin) && newRole != Roles.SuperAdmin && await IsLastActiveSuperAdminAsync(user))
            return ServiceResult<UserDto>.BadRequest("Den sista aktiva SuperAdmin kan inte få en annan roll.");

        await userManager.RemoveFromRolesAsync(user, currentRoles);
        await userManager.AddToRoleAsync(user, newRole);

        logger.LogInformation("{UserId} ändrade roll för {TargetUserId}: {OldRoles} -> {NewRole}",
            currentUser.Id, user.Id, string.Join(",", currentRoles), newRole);
        await audit.LogAsync(AuditActions.RoleChanged, nameof(AppUser), user.Id, success: true,
            details: $"{string.Join(",", currentRoles)} -> {newRole}");

        return ServiceResult<UserDto>.Ok(AuthService.ToDto(user, newRole));
    }

    public async Task<ServiceResult<UserDto>> SetActiveAsync(string userId, bool isActive)
    {
        if (userId == currentUser.Id) return ServiceResult<UserDto>.BadRequest("Du kan inte inaktivera ditt eget konto.");

        var user = await userManager.FindByIdAsync(userId);
        if (user is null) return ServiceResult<UserDto>.NotFound("Användaren hittades inte.");

        var role = (await userManager.GetRolesAsync(user)).FirstOrDefault() ?? Roles.Customer;
        if (!MayManage(role)) return ServiceResult<UserDto>.Forbidden();

        if (!isActive && role == Roles.SuperAdmin && await IsLastActiveSuperAdminAsync(user))
            return ServiceResult<UserDto>.BadRequest("Den sista aktiva SuperAdmin kan inte inaktiveras.");

        user.IsActive = isActive;
        await userManager.UpdateAsync(user);

        logger.LogInformation("{UserId} satte IsActive={IsActive} för {TargetUserId}", currentUser.Id, isActive, user.Id);
        await audit.LogAsync(AuditActions.UserActivationChanged, nameof(AppUser), user.Id, success: true,
            details: $"IsActive = {isActive}");

        return ServiceResult<UserDto>.Ok(AuthService.ToDto(user, role));
    }

    public async Task<ServiceResult<PagedResult<AuditLogDto>>> GetAuditLogsAsync(int page, int pageSize)
    {
        if (!IsSuperAdmin) return ServiceResult<PagedResult<AuditLogDto>>.Forbidden();

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var total = await db.AuditLogs.CountAsync();
        var items = await db.AuditLogs.AsNoTracking()
            .OrderByDescending(a => a.Timestamp)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new AuditLogDto(a.Id, a.UserId, a.Action, a.EntityName, a.EntityId, a.Timestamp, a.Success, a.Details))
            .ToListAsync();

        return ServiceResult<PagedResult<AuditLogDto>>.Ok(new PagedResult<AuditLogDto>(items, page, pageSize, total));
    }

    private async Task<bool> IsLastActiveSuperAdminAsync(AppUser user)
    {
        var superAdmins = await userManager.GetUsersInRoleAsync(Roles.SuperAdmin);
        return superAdmins.Count(u => u.IsActive) <= 1 && superAdmins.Any(u => u.Id == user.Id);
    }
}
