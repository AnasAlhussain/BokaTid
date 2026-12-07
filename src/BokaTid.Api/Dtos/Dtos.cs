using System.ComponentModel.DataAnnotations;
using BokaTid.Api.Domain;

namespace BokaTid.Api.Dtos;

// ---------- Auth ----------

public record RegisterRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MinLength(8), MaxLength(100)] string Password,
    [Required, MaxLength(100)] string FirstName,
    [Required, MaxLength(100)] string LastName,
    [Phone, MaxLength(30)] string? PhoneNumber);

public record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password);

public record UserDto(string Id, string Email, string FirstName, string LastName, string? PhoneNumber, string Role, bool IsActive);

public record LoginResponse(string Token, DateTime ExpiresAt, UserDto User);

// ---------- Tjänster ----------

public record ServiceDto(int Id, string Name, string? Description, int DurationMinutes, decimal Price, bool IsActive)
{
    public static ServiceDto From(Service s) => new(s.Id, s.Name, s.Description, s.DurationMinutes, s.Price, s.IsActive);
}

public record UpsertServiceRequest(
    [Required, MaxLength(100)] string Name,
    [MaxLength(500)] string? Description,
    [Range(5, 480)] int DurationMinutes,
    [Range(0.0, 100000.0)] decimal Price,
    bool IsActive = true);

// ---------- Tidsluckor ----------

public record TimeSlotDto(int Id, string EmployeeId, string EmployeeName, DateTime StartTime, DateTime EndTime, bool IsBooked)
{
    public static TimeSlotDto From(TimeSlot t) =>
        new(t.Id, t.EmployeeId, t.Employee?.FullName ?? string.Empty, t.StartTime, t.EndTime, t.IsBooked);
}

public record CreateTimeSlotRequest(
    [Required] DateTime StartTime,
    [Range(15, 480)] int DurationMinutes,
    // Endast admin får ange en annan anställd. En anställd skapar alltid tider åt sig själv.
    string? EmployeeId);

// ---------- Bokningar ----------

public record CreateBookingRequest(
    [Range(1, int.MaxValue)] int TimeSlotId,
    [Range(1, int.MaxValue)] int ServiceId,
    [MaxLength(500)] string? Note);

public record BookingDto(
    int Id,
    string Status,
    DateTime StartTime,
    DateTime EndTime,
    int ServiceId,
    string ServiceName,
    decimal Price,
    string EmployeeId,
    string EmployeeName,
    string CustomerId,
    string CustomerName,
    string? CustomerEmail,
    string? CustomerPhone,
    string? Note,
    DateTime CreatedAt,
    DateTime? CancelledAt)
{
    /// <summary>Kräver att TimeSlot (med Employee), Service och Customer är laddade.</summary>
    public static BookingDto From(Booking b) => new(
        b.Id,
        b.Status.ToString(),
        b.TimeSlot!.StartTime,
        b.TimeSlot.EndTime,
        b.ServiceId,
        b.Service!.Name,
        b.Service.Price,
        b.TimeSlot.EmployeeId,
        b.TimeSlot.Employee?.FullName ?? string.Empty,
        b.CustomerId,
        b.Customer?.FullName ?? string.Empty,
        b.Customer?.Email,
        b.Customer?.PhoneNumber,
        b.Note,
        b.CreatedAt,
        b.CancelledAt);
}

// ---------- Administration ----------

public record CreateUserRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MinLength(8), MaxLength(100)] string Password,
    [Required, MaxLength(100)] string FirstName,
    [Required, MaxLength(100)] string LastName,
    [Phone, MaxLength(30)] string? PhoneNumber);

public record ChangeRoleRequest([Required] string Role);

public record SetActiveRequest(bool IsActive);

public record AuditLogDto(long Id, string? UserId, string Action, string EntityName, string? EntityId,
    DateTime Timestamp, bool Success, string? Details);

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);