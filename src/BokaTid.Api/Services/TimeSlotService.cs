using BokaTid.Api.Auth;
using BokaTid.Api.Data;
using BokaTid.Api.Domain;
using BokaTid.Api.Dtos;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BokaTid.Api.Services;

public interface ITimeSlotService
{
    Task<ServiceResult<IReadOnlyList<TimeSlotDto>>> GetAsync(DateOnly? date, string? employeeId, bool onlyAvailable);
    Task<ServiceResult<TimeSlotDto>> CreateAsync(CreateTimeSlotRequest request);
    Task<ServiceResult<bool>> DeleteAsync(int id);
}

public class TimeSlotService(
    AppDbContext db,
    ICurrentUser currentUser,
    UserManager<AppUser> userManager,
    TimeProvider timeProvider,
    ILogger<TimeSlotService> logger) : ITimeSlotService
{
    private DateTime Now => timeProvider.GetUtcNow().UtcDateTime;

    public async Task<ServiceResult<IReadOnlyList<TimeSlotDto>>> GetAsync(DateOnly? date, string? employeeId, bool onlyAvailable)
    {
        var query = db.TimeSlots.Include(t => t.Employee).AsNoTracking();

        // Kunder ser bara lediga, framtida tider. Personal kan se alla (även bokade och passerade).
        if (!Roles.IsStaff(currentUser.Role))
        {
            onlyAvailable = true;
            var now = Now;
            query = query.Where(t => t.StartTime > now);
        }

        if (onlyAvailable)
            query = query.Where(t => !t.IsBooked);

        if (date is { } d)
        {
            var from = d.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            var to = from.AddDays(1);
            query = query.Where(t => t.StartTime >= from && t.StartTime < to);
        }

        if (!string.IsNullOrWhiteSpace(employeeId))
            query = query.Where(t => t.EmployeeId == employeeId);

        var slots = await query.OrderBy(t => t.StartTime).ThenBy(t => t.EmployeeId).Take(500).ToListAsync();
        return ServiceResult<IReadOnlyList<TimeSlotDto>>.Ok(slots.Select(TimeSlotDto.From).ToList());
    }

    public async Task<ServiceResult<TimeSlotDto>> CreateAsync(CreateTimeSlotRequest request)
    {
        string employeeId;

        if (currentUser.Role == Roles.Employee)
        {
            // En anställd får bara skapa tider åt sig själv.
            if (!string.IsNullOrEmpty(request.EmployeeId) && request.EmployeeId != currentUser.Id)
            {
                logger.LogWarning("Anställd {UserId} försökte skapa tid åt annan anställd {EmployeeId}",
                    currentUser.Id, request.EmployeeId);
                return ServiceResult<TimeSlotDto>.Forbidden("Du kan bara skapa tider åt dig själv.");
            }
            employeeId = currentUser.Id!;
        }
        else if (Roles.IsAdministrator(currentUser.Role))
        {
            if (string.IsNullOrWhiteSpace(request.EmployeeId))
                return ServiceResult<TimeSlotDto>.BadRequest("Ange vilken anställd tiden gäller (employeeId).");

            var employee = await userManager.FindByIdAsync(request.EmployeeId);
            if (employee is null || !employee.IsActive || !await userManager.IsInRoleAsync(employee, Roles.Employee))
                return ServiceResult<TimeSlotDto>.BadRequest("Den anställda finns inte.");

            employeeId = employee.Id;
        }
        else
        {
            return ServiceResult<TimeSlotDto>.Forbidden();
        }

        var start = DateTime.SpecifyKind(request.StartTime.Kind == DateTimeKind.Local
            ? request.StartTime.ToUniversalTime()
            : request.StartTime, DateTimeKind.Utc);
        var end = start.AddMinutes(request.DurationMinutes);

        if (start <= Now)
            return ServiceResult<TimeSlotDto>.BadRequest("Tiden måste ligga i framtiden.");

        var overlaps = await db.TimeSlots.AnyAsync(t =>
            t.EmployeeId == employeeId && t.StartTime < end && t.EndTime > start);
        if (overlaps)
            return ServiceResult<TimeSlotDto>.Conflict("Tiden överlappar en befintlig tid för den anställda.");

        var slot = new TimeSlot { EmployeeId = employeeId, StartTime = start, EndTime = end };
        db.TimeSlots.Add(slot);
        await db.SaveChangesAsync();

        logger.LogInformation("Tidslucka {TimeSlotId} skapad för {EmployeeId} av {UserId}", slot.Id, employeeId, currentUser.Id);

        var created = await db.TimeSlots.Include(t => t.Employee).AsNoTracking().FirstAsync(t => t.Id == slot.Id);
        return ServiceResult<TimeSlotDto>.Created(TimeSlotDto.From(created));
    }

    public async Task<ServiceResult<bool>> DeleteAsync(int id)
    {
        var slot = await db.TimeSlots.FirstOrDefaultAsync(t => t.Id == id);
        if (slot is null) return ServiceResult<bool>.NotFound("Tiden hittades inte.");

        if (currentUser.Role == Roles.Employee && slot.EmployeeId != currentUser.Id)
        {
            logger.LogWarning("Anställd {UserId} försökte ta bort annan anställds tid {TimeSlotId}", currentUser.Id, id);
            return ServiceResult<bool>.Forbidden("Du kan bara ta bort dina egna tider.");
        }

        if (!Roles.IsStaff(currentUser.Role))
            return ServiceResult<bool>.Forbidden();

        if (slot.IsBooked)
            return ServiceResult<bool>.Conflict("Tiden är bokad. Avboka bokningen först.");

        if (await db.Bookings.AnyAsync(b => b.TimeSlotId == id))
            return ServiceResult<bool>.Conflict("Tiden har bokningshistorik och kan inte tas bort.");

        db.TimeSlots.Remove(slot);
        await db.SaveChangesAsync();

        logger.LogInformation("Tidslucka {TimeSlotId} borttagen av {UserId}", id, currentUser.Id);
        return ServiceResult<bool>.Ok(true);
    }
}
