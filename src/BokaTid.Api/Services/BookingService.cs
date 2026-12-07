using BokaTid.Api.Auth;
using BokaTid.Api.Data;
using BokaTid.Api.Domain;
using BokaTid.Api.Dtos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BokaTid.Api.Services;

public class BookingOptions
{
    public const string SectionName = "Booking";

    /// <summary>Hur många timmar innan starttid en kund senast får avboka.</summary>
    public int CustomerCancellationLimitHours { get; set; } = 24;
}

public interface IBookingService
{
    Task<ServiceResult<IReadOnlyList<BookingDto>>> GetBookingsAsync(DateOnly? date, string? employeeId, BookingStatus? status);
    Task<ServiceResult<BookingDto>> GetByIdAsync(int id);
    Task<ServiceResult<BookingDto>> CreateAsync(CreateBookingRequest request);
    Task<ServiceResult<BookingDto>> CancelAsync(int id);
    Task<ServiceResult<BookingDto>> CompleteAsync(int id);
}

/// <summary>
/// Affärsregler för bokningar. Här besvaras de två säkerhetsfrågorna:
/// 1) Vilken roll har användaren?  2) Vem äger bokningen?
/// </summary>
public class BookingService(
    AppDbContext db,
    ICurrentUser currentUser,
    IAuditService audit,
    TimeProvider timeProvider,
    IOptions<BookingOptions> options,
    ILogger<BookingService> logger) : IBookingService
{
    private readonly BookingOptions _options = options.Value;

    private DateTime Now => timeProvider.GetUtcNow().UtcDateTime;
    private bool IsCustomer => currentUser.Role == Roles.Customer;

    private IQueryable<Booking> BookingsWithDetails() =>
        db.Bookings
          .Include(b => b.TimeSlot).ThenInclude(t => t!.Employee)
          .Include(b => b.Service)
          .Include(b => b.Customer);

    public async Task<ServiceResult<IReadOnlyList<BookingDto>>> GetBookingsAsync(
        DateOnly? date, string? employeeId, BookingStatus? status)
    {
        if (currentUser.Id is null) return ServiceResult<IReadOnlyList<BookingDto>>.Forbidden();

        var query = BookingsWithDetails().AsNoTracking();

        // Ägarkontroll: en kund ser bara sina egna bokningar – oavsett vilka filter som skickas in.
        if (IsCustomer)
        {
            query = query.Where(b => b.CustomerId == currentUser.Id);
        }
        else if (!Roles.IsStaff(currentUser.Role))
        {
            return ServiceResult<IReadOnlyList<BookingDto>>.Forbidden();
        }

        if (date is { } d)
        {
            var from = d.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            var to = from.AddDays(1);
            query = query.Where(b => b.TimeSlot!.StartTime >= from && b.TimeSlot.StartTime < to);
        }

        if (!string.IsNullOrWhiteSpace(employeeId))
            query = query.Where(b => b.TimeSlot!.EmployeeId == employeeId);

        if (status is { } s)
            query = query.Where(b => b.Status == s);

        var bookings = await query.OrderBy(b => b.TimeSlot!.StartTime).ToListAsync();
        return ServiceResult<IReadOnlyList<BookingDto>>.Ok(bookings.Select(BookingDto.From).ToList());
    }

    public async Task<ServiceResult<BookingDto>> GetByIdAsync(int id)
    {
        var booking = await BookingsWithDetails().AsNoTracking().FirstOrDefaultAsync(b => b.Id == id);

        if (booking is null || !await CanAccessAsync(booking, "Read"))
            return ServiceResult<BookingDto>.NotFound("Bokningen hittades inte.");

        return ServiceResult<BookingDto>.Ok(BookingDto.From(booking));
    }

    public async Task<ServiceResult<BookingDto>> CreateAsync(CreateBookingRequest request)
    {
        // Endast kunder bokar. Kontrolleras även med [Authorize] i controllern (försvar i flera lager).
        if (!IsCustomer || currentUser.Id is null)
            return ServiceResult<BookingDto>.Forbidden("Endast kunder kan boka tider.");

        var service = await db.Services.FirstOrDefaultAsync(s => s.Id == request.ServiceId);
        if (service is null || !service.IsActive)
            return ServiceResult<BookingDto>.BadRequest("Tjänsten finns inte eller går inte att boka.");

        var slot = await db.TimeSlots.FirstOrDefaultAsync(t => t.Id == request.TimeSlotId);
        if (slot is null)
            return ServiceResult<BookingDto>.BadRequest("Tiden finns inte.");

        if (slot.StartTime <= Now)
            return ServiceResult<BookingDto>.BadRequest("Tiden har redan passerat.");

        if (slot.IsBooked)
            return ServiceResult<BookingDto>.Conflict("Tiden är redan bokad.");

        if (service.DurationMinutes > slot.DurationMinutes)
            return ServiceResult<BookingDto>.BadRequest("Tjänsten tar längre tid än den valda tiden.");

        var booking = new Booking
        {
            CustomerId = currentUser.Id, // Ägaren tas från token – aldrig från request-body.
            TimeSlotId = slot.Id,
            ServiceId = service.Id,
            Note = request.Note,
            Status = BookingStatus.Booked,
            CreatedAt = Now,
        };

        slot.IsBooked = true;
        db.Bookings.Add(booking);

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) // inkluderar DbUpdateConcurrencyException
        {
            db.ChangeTracker.Clear(); // släpp den misslyckade bokningen så att senare SaveChanges inte försöker igen
            logger.LogWarning(ex, "Dubbelbokning förhindrad för tidslucka {TimeSlotId}", slot.Id);
            return ServiceResult<BookingDto>.Conflict("Tiden blev precis bokad av någon annan.");
        }

        logger.LogInformation("Bokning {BookingId} skapad av {UserId} för tidslucka {TimeSlotId}",
            booking.Id, currentUser.Id, slot.Id);
        await audit.LogAsync(AuditActions.BookingCreated, nameof(Booking), booking.Id.ToString(), success: true);

        var created = await BookingsWithDetails().AsNoTracking().FirstAsync(b => b.Id == booking.Id);
        return ServiceResult<BookingDto>.Created(BookingDto.From(created));
    }

    public async Task<ServiceResult<BookingDto>> CancelAsync(int id)
    {
        var booking = await BookingsWithDetails().FirstOrDefaultAsync(b => b.Id == id);

        if (booking is null || !await CanAccessAsync(booking, "Cancel"))
            return ServiceResult<BookingDto>.NotFound("Bokningen hittades inte.");

        if (booking.Status != BookingStatus.Booked)
            return ServiceResult<BookingDto>.Conflict("Bokningen är redan avbokad eller genomförd.");

        if (IsCustomer)
        {
            var limit = TimeSpan.FromHours(_options.CustomerCancellationLimitHours);
            if (booking.TimeSlot!.StartTime - Now < limit)
                return ServiceResult<BookingDto>.BadRequest(
                    $"Du kan bara avboka senast {_options.CustomerCancellationLimitHours} timmar innan. Kontakta salongen.");
        }

        booking.Status = BookingStatus.Cancelled;
        booking.CancelledAt = Now;
        booking.CancelledByUserId = currentUser.Id;
        booking.TimeSlot!.IsBooked = false;

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return ServiceResult<BookingDto>.Conflict("Bokningen ändrades samtidigt av någon annan. Försök igen.");
        }

        logger.LogInformation("Bokning {BookingId} avbokad av {UserId} ({Role})", id, currentUser.Id, currentUser.Role);
        await audit.LogAsync(AuditActions.BookingCancelled, nameof(Booking), id.ToString(), success: true);

        return ServiceResult<BookingDto>.Ok(BookingDto.From(booking));
    }

    public async Task<ServiceResult<BookingDto>> CompleteAsync(int id)
    {
        if (!Roles.IsStaff(currentUser.Role))
            return ServiceResult<BookingDto>.Forbidden();

        var booking = await BookingsWithDetails().FirstOrDefaultAsync(b => b.Id == id);
        if (booking is null)
            return ServiceResult<BookingDto>.NotFound("Bokningen hittades inte.");

        if (booking.Status != BookingStatus.Booked)
            return ServiceResult<BookingDto>.Conflict("Endast aktiva bokningar kan markeras som genomförda.");

        if (booking.TimeSlot!.StartTime > Now)
            return ServiceResult<BookingDto>.BadRequest("En bokning kan inte markeras som genomförd innan den har börjat.");

        booking.Status = BookingStatus.Completed;
        await db.SaveChangesAsync();

        logger.LogInformation("Bokning {BookingId} markerad som genomförd av {UserId}", id, currentUser.Id);
        await audit.LogAsync(AuditActions.BookingCompleted, nameof(Booking), id.ToString(), success: true);

        return ServiceResult<BookingDto>.Ok(BookingDto.From(booking));
    }

    /// <summary>
    /// Personal får nå alla bokningar. En kund får bara nå bokningar den äger.
    /// Vid nekad åtkomst svarar vi 404 (inte 403) så att man inte kan gissa sig fram till vilka id:n som finns.
    /// </summary>
    private async Task<bool> CanAccessAsync(Booking booking, string operation)
    {
        if (Roles.IsStaff(currentUser.Role)) return true;

        if (IsCustomer && booking.CustomerId == currentUser.Id) return true;

        logger.LogWarning(
            "Ägarkontroll nekade {Operation}: användare {UserId} försökte nå bokning {BookingId} som tillhör en annan kund",
            operation, currentUser.Id, booking.Id);
        await audit.LogAsync(AuditActions.AccessDenied, nameof(Booking), booking.Id.ToString(), success: false,
            details: $"Operation: {operation}");
        return false;
    }
}
