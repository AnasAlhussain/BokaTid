using BokaTid.Api.Domain;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace BokaTid.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<AppUser>(options)
{
    public DbSet<Service> Services => Set<Service>();
    public DbSet<TimeSlot> TimeSlots => Set<TimeSlot>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Service>(e =>
        {
            e.Property(s => s.Price).HasPrecision(10, 2);
            e.HasIndex(s => s.Name).IsUnique();
        });

        builder.Entity<TimeSlot>(e =>
        {
            e.HasOne(t => t.Employee)
             .WithMany(u => u.TimeSlots)
             .HasForeignKey(t => t.EmployeeId)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(t => new { t.EmployeeId, t.StartTime }).IsUnique();
            e.HasIndex(t => t.StartTime);
        });

        builder.Entity<Booking>(e =>
        {
            e.Property(b => b.Status).HasConversion<string>().HasMaxLength(20);

            e.HasOne(b => b.Customer)
             .WithMany(u => u.Bookings)
             .HasForeignKey(b => b.CustomerId)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(b => b.TimeSlot)
             .WithMany()
             .HasForeignKey(b => b.TimeSlotId)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(b => b.Service)
             .WithMany()
             .HasForeignKey(b => b.ServiceId)
             .OnDelete(DeleteBehavior.Restrict);

            // Skydd mot dubbelbokning i databasen: max en aktiv bokning per tidslucka.
            e.HasIndex(b => b.TimeSlotId)
             .IsUnique()
             .HasFilter("[Status] = 'Booked'");

            e.HasIndex(b => b.CustomerId);
        });

        builder.Entity<AuditLog>(e =>
        {
            e.HasIndex(a => a.Timestamp);
            e.HasIndex(a => a.UserId);
        });
    }
}
