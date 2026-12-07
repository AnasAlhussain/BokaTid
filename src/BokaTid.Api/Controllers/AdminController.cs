using BokaTid.Api.Domain;
using BokaTid.Api.Dtos;
using BokaTid.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BokaTid.Api.Controllers;

/// <summary>Administration. Hela controllern kräver Admin eller SuperAdmin; vissa endpoints kräver SuperAdmin.</summary>
[Route("api/admin")]
[Authorize(Roles = Roles.Administrators)]
public class AdminController(IUserAdminService users) : ApiControllerBase
{
    [HttpGet("employees")]
    public async Task<ActionResult<IReadOnlyList<UserDto>>> GetEmployees() =>
        ToActionResult(await users.GetUsersInRoleAsync(Roles.Employee));

    [HttpPost("employees")]
    public async Task<ActionResult<UserDto>> CreateEmployee(CreateUserRequest request) =>
        ToActionResult(await users.CreateUserAsync(request, Roles.Employee));

    [HttpGet("customers")]
    public async Task<ActionResult<IReadOnlyList<UserDto>>> GetCustomers() =>
        ToActionResult(await users.GetUsersInRoleAsync(Roles.Customer));

    [HttpGet("admins")]
    [Authorize(Roles = Roles.SuperAdmin)]
    public async Task<ActionResult<IReadOnlyList<UserDto>>> GetAdmins() =>
        ToActionResult(await users.GetUsersInRoleAsync(Roles.Admin));

    [HttpPost("admins")]
    [Authorize(Roles = Roles.SuperAdmin)]
    public async Task<ActionResult<UserDto>> CreateAdmin(CreateUserRequest request) =>
        ToActionResult(await users.CreateUserAsync(request, Roles.Admin));

    [HttpPut("users/{id}/role")]
    [Authorize(Roles = Roles.SuperAdmin)]
    public async Task<ActionResult<UserDto>> ChangeRole(string id, ChangeRoleRequest request) =>
        ToActionResult(await users.ChangeRoleAsync(id, request.Role));

    /// <summary>Aktivera/inaktivera konto. Admin: anställda och kunder. SuperAdmin: alla.</summary>
    [HttpPut("users/{id}/active")]
    public async Task<ActionResult<UserDto>> SetActive(string id, SetActiveRequest request) =>
        ToActionResult(await users.SetActiveAsync(id, request.IsActive));

    [HttpGet("audit-logs")]
    [Authorize(Roles = Roles.SuperAdmin)]
    public async Task<ActionResult<PagedResult<AuditLogDto>>> GetAuditLogs([FromQuery] int page = 1, [FromQuery] int pageSize = 50) =>
        ToActionResult(await users.GetAuditLogsAsync(page, pageSize));
}
