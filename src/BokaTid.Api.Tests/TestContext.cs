using BokaTid.Api.Auth;
using BokaTid.Api.Data;
using BokaTid.Api.Domain;
using BokaTid.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace BokaTid.Api.Tests;

/// <summary>Inloggad användare som testet själv bestämmer.</summary>
public sealed class FakeCurrentUser : ICurrentUser
{
    public string? Id { get; set; }
    public string? Role { get; set; }
    public bool IsAuthenticated => Id is not null;
}

/// <summary>Audit-loggen behövs inte i enhetstesterna – den här gör ingenting.</summary>
public sealed class FakeAuditService : IAuditService
{
    public Task LogAsync(string action, string entityName, string? entityId, bool success,
        string? details = null, string? userId = null) => Task.CompletedTask;
}

/// <summary>
/// Gemensam uppsättning för testerna: egen databas i minnet per test,
/// fast tid (onsdag 9 januari 2030 kl. 10:00 UTC) och påhittade användare.
/// </summary>
public sealed class UnitTestContext : IDisposable
{
    public static readonly DateTimeOffset Now = new(2030, 1, 9, 10, 0, 0, TimeSpan.Zero);

    public AppDbContext Db { get; }
    public FakeTimeProvider Time { get; } = new(Now);
    public FakeCurrentUser CurrentUser { get; } = new();

    public AppUser Klara { get; } = NewUser("klara", "Klara", "Kundberg");
    public AppUser Kalle { get; } = NewUser("kalle", "Kalle", "Provsson");
    public AppUser Erik { get; } = NewUser("erik", "Erik", "Exempelsson");

    public Service Klippning { get; } = new() { Name = "Klippning", DurationMinutes = 45, Price = 450m };

    public UnitTestContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"bokatid-unit-{Guid.NewGuid()}")
            .Options;

        Db = new AppDbContext(options);
        Db.Users.AddRange(Klara, Kalle, Erik);
        Db.Services.Add(Klippning);
        Db.SaveChanges();
    }

    private static AppUser NewUser(string id, string firstName, string lastName) => new()
    {
        Id = id,
        UserName = $"{id}@example.com",
        Email = $"{id}@example.com",
        FirstName = firstName,
        LastName = lastName,
    };

    /// <summary>Bestämmer vem som är inloggad i testet.</summary>
    public void LoginAs(AppUser user, string role)
    {
        CurrentUser.Id = user.Id;
        CurrentUser.Role = role;
    }

    public BookingService CreateBookingService() => new(
        Db,
        CurrentUser,
        new FakeAuditService(),
        Time,
        Options.Create(new BookingOptions { CustomerCancellationLimitHours = 24 }),
        NullLogger<BookingService>.Instance);

    /// <summary>Skapar en ledig tid hos en anställd, räknat från testets fasta "nu".</summary>
    public TimeSlot AddSlot(AppUser employee, TimeSpan fromNow)
    {
        var start = Now.UtcDateTime.Add(fromNow);
        var slot = new TimeSlot { EmployeeId = employee.Id, StartTime = start, EndTime = start.AddHours(1) };
        Db.TimeSlots.Add(slot);
        Db.SaveChanges();
        return slot;
    }

    /// <summary>Skapar en aktiv bokning för en kund på en tid.</summary>
    public Booking AddBooking(AppUser customer, TimeSlot slot)
    {
        var booking = new Booking
        {
            CustomerId = customer.Id,
            TimeSlotId = slot.Id,
            ServiceId = Klippning.Id,
            Status = BookingStatus.Booked,
        };
        slot.IsBooked = true;
        Db.Bookings.Add(booking);
        Db.SaveChanges();
        return booking;
    }

    /// <summary>Läser bokningen direkt från databasen.</summary>
    public Booking Reload(Booking booking) =>
        Db.Bookings.AsNoTracking().Single(b => b.Id == booking.Id);

    public void Dispose() => Db.Dispose();
}
