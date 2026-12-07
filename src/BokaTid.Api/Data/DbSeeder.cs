using BokaTid.Api.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BokaTid.Api.Data;

/// <summary>
/// Skapar roller och påhittad testdata. ALL data här är påhittad –
/// e-postadresserna använder den reserverade domänen example.com.
/// Lösenordet för testkontona läses från konfigurationen (User Secrets), aldrig från koden.
/// </summary>
public class DbSeeder(
    AppDbContext db,
    UserManager<AppUser> userManager,
    RoleManager<IdentityRole> roleManager,
    TimeProvider timeProvider,
    IConfiguration configuration,
    ILogger<DbSeeder> logger)
{
    internal static readonly SeedUser[] TestUsers =
    [
        new("superadmin@example.com", "Sam", "Systemsson", Roles.SuperAdmin, "070-000 00 01"),
        new("admin@example.com", "Alva", "Adminsdotter", Roles.Admin, "070-000 00 02"),
        new("erik.anstalld@example.com", "Erik", "Exempelsson", Roles.Employee, "070-000 00 03"),
        new("elin.anstalld@example.com", "Elin", "Testström", Roles.Employee, "070-000 00 04"),
        new("klara.kund@example.com", "Klara", "Kundberg", Roles.Customer, "070-000 00 05"),
        new("kalle.kund@example.com", "Kalle", "Provsson", Roles.Customer, "070-000 00 06"),
    ];

    internal record SeedUser(string Email, string FirstName, string LastName, string Role, string Phone);

    public async Task SeedAsync()
    {
        await SeedRolesAsync();

        var password = configuration["Seed:DefaultPassword"];
        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning(
                "Seed:DefaultPassword saknas – inga testanvändare skapas. " +
                "Kör: dotnet user-secrets set \"Seed:DefaultPassword\" \"<lösenord>\"");
            return;
        }

        var users = await SeedUsersAsync(password);
        await SeedServicesAsync();
        await SeedTimeSlotsAndBookingsAsync(users);
    }

    private async Task SeedRolesAsync()
    {
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
                logger.LogInformation("Skapade roll {Role}", role);
            }
        }
    }

    private async Task<Dictionary<string, AppUser>> SeedUsersAsync(string password)
    {
        var result = new Dictionary<string, AppUser>();

        foreach (var seed in TestUsers)
        {
            var user = await userManager.FindByEmailAsync(seed.Email);
            if (user is null)
            {
                user = new AppUser
                {
                    UserName = seed.Email,
                    Email = seed.Email,
                    EmailConfirmed = true,
                    FirstName = seed.FirstName,
                    LastName = seed.LastName,
                    PhoneNumber = seed.Phone,
                    CreatedAt = timeProvider.GetUtcNow().UtcDateTime,
                };

                var create = await userManager.CreateAsync(user, password);
                if (!create.Succeeded)
                {
                    var errors = string.Join("; ", create.Errors.Select(e => e.Description));
                    throw new InvalidOperationException($"Kunde inte skapa testanvändare {seed.Email}: {errors}");
                }

                await userManager.AddToRoleAsync(user, seed.Role);
                logger.LogInformation("Skapade testanvändare {Email} med roll {Role}", seed.Email, seed.Role);
            }

            result[seed.Email] = user;
        }

        return result;
    }

    private async Task SeedServicesAsync()
    {
        if (await db.Services.AnyAsync()) return;

        db.Services.AddRange(
            new Service { Name = "Klippning", Description = "Klippning inklusive tvätt och styling.", DurationMinutes = 45, Price = 450m },
            new Service { Name = "Skäggtrimning", Description = "Trimning och formning av skägg.", DurationMinutes = 30, Price = 250m },
            new Service { Name = "Färgning", Description = "Helfärgning, inklusive konsultation.", DurationMinutes = 60, Price = 950m },
            new Service { Name = "Huvudmassage", Description = "Avslappnande huvud- och nackmassage.", DurationMinutes = 30, Price = 300m },
            new Service { Name = "Permanent (pausad)", Description = "Erbjuds inte just nu – används för att testa inaktiva tjänster.", DurationMinutes = 60, Price = 1200m, IsActive = false });

        await db.SaveChangesAsync();
        logger.LogInformation("Skapade testtjänster");
    }

    private async Task SeedTimeSlotsAndBookingsAsync(Dictionary<string, AppUser> users)
    {
        if (await db.TimeSlots.AnyAsync()) return;

        var erik = users["erik.anstalld@example.com"];
        var elin = users["elin.anstalld@example.com"];
        var klara = users["klara.kund@example.com"];
        var kalle = users["kalle.kund@example.com"];

        var today = timeProvider.GetUtcNow().UtcDateTime.Date;

        // Lediga tider: kommande 10 dagar, vardagar, kl. 08–15 UTC (09–16 svensk vintertid), en timme per tid.
        var slots = new List<TimeSlot>();
        for (var day = -4; day <= 10; day++)
        {
            var date = today.AddDays(day);
            if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;

            foreach (var employee in new[] { erik, elin })
            {
                for (var hour = 8; hour < 16; hour++)
                {
                    var start = date.AddHours(hour);
                    slots.Add(new TimeSlot
                    {
                        EmployeeId = employee.Id,
                        StartTime = start,
                        EndTime = start.AddHours(1),
                    });
                }
            }
        }

        db.TimeSlots.AddRange(slots);
        await db.SaveChangesAsync();

        var services = await db.Services.Where(s => s.IsActive).OrderBy(s => s.Id).ToListAsync();
        var now = timeProvider.GetUtcNow().UtcDateTime;

        // Hjälpfunktion: hitta första tiden hos en anställd efter en viss tidpunkt.
        TimeSlot SlotFor(AppUser employee, DateTime after) =>
            slots.Where(s => s.EmployeeId == employee.Id && s.StartTime >= after && !s.IsBooked)
                 .OrderBy(s => s.StartTime)
                 .First();

        TimeSlot PastSlotFor(AppUser employee) =>
            slots.Where(s => s.EmployeeId == employee.Id && s.EndTime < now)
                 .OrderByDescending(s => s.StartTime)
                 .First();

        var bookings = new List<(AppUser Customer, TimeSlot Slot, Service Service, BookingStatus Status, string? Note)>
        {
            // Klara: en bokning om ca 3 dagar (kan avbokas av kunden)
            (klara, SlotFor(erik, now.AddDays(3)), services[0], BookingStatus.Booked, "Vill gärna ha kort frisyr."),
            // Klara: närmaste lediga tid, oftast inom 24 h (kan då INTE avbokas av kunden, bara av personalen)
            (klara, SlotFor(elin, now.AddHours(2)), services[3], BookingStatus.Booked, null),
            // Klara: en tidigare, genomförd bokning
            (klara, PastSlotFor(erik), services[1], BookingStatus.Completed, null),
            // Kalle: en bokning om ca 2 dagar – Klara ska aldrig kunna se eller avboka den
            (kalle, SlotFor(elin, now.AddDays(2)), services[2], BookingStatus.Booked, "Första besöket."),
            // Kalle: en avbokad bokning – tiden är ledig igen
            (kalle, SlotFor(erik, now.AddDays(4)), services[0], BookingStatus.Cancelled, null),
        };

        foreach (var (customer, slot, service, status, note) in bookings)
        {
            var booking = new Booking
            {
                CustomerId = customer.Id,
                TimeSlotId = slot.Id,
                ServiceId = service.Id,
                Status = status,
                Note = note,
                CreatedAt = now.AddDays(-5),
            };

            if (status == BookingStatus.Cancelled)
            {
                booking.CancelledAt = now.AddDays(-1);
                booking.CancelledByUserId = customer.Id;
            }
            else
            {
                slot.IsBooked = true;
            }

            db.Bookings.Add(booking);
        }

        await db.SaveChangesAsync();
        logger.LogInformation("Skapade {SlotCount} tidsluckor och {BookingCount} testbokningar", slots.Count, bookings.Count);
    }
}
