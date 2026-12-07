using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace BokaTid.Api.Domain;

/// <summary>Användare. Utökar Identitys användare med namn och status.</summary>
public class AppUser : IdentityUser
{
    [MaxLength(100)] public string FirstName { get; set; } = string.Empty;
    [MaxLength(100)] public string LastName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public string FullName => $"{FirstName} {LastName}".Trim();

    public ICollection<Booking> Bookings { get; set; } = new List<Booking>();
    public ICollection<TimeSlot> TimeSlots { get; set; } = new List<TimeSlot>();
}

/// <summary>En tjänst som kan bokas, t.ex. klippning.</summary>
public class Service
{
    public int Id { get; set; }
    [MaxLength(100)] public string Name { get; set; } = string.Empty;
    [MaxLength(500)] public string? Description { get; set; }
    public int DurationMinutes { get; set; }
    public decimal Price { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>En tid som en anställd har lagt ut. Alla tider lagras i UTC.</summary>
public class TimeSlot
{
    public int Id { get; set; }
    public string EmployeeId { get; set; } = string.Empty;
    public AppUser? Employee { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public bool IsBooked { get; set; }

    /// <summary>Optimistisk låsning – två samtidiga bokningar av samma tid ger konflikt.</summary>
    [Timestamp] public byte[]? RowVersion { get; set; }

    public int DurationMinutes => (int)(EndTime - StartTime).TotalMinutes;
}

public enum BookingStatus
{
    Booked,
    Cancelled,
    Completed
}

/// <summary>En bokning. Kunden (CustomerId) är ägare av bokningen.</summary>
public class Booking
{
    public int Id { get; set; }

    public string CustomerId { get; set; } = string.Empty;
    public AppUser? Customer { get; set; }

    public int TimeSlotId { get; set; }
    public TimeSlot? TimeSlot { get; set; }

    public int ServiceId { get; set; }
    public Service? Service { get; set; }

    public BookingStatus Status { get; set; } = BookingStatus.Booked;
    [MaxLength(500)] public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CancelledAt { get; set; }
    public string? CancelledByUserId { get; set; }
}

/// <summary>Spårbarhet för säkerhetsrelevanta händelser.</summary>
public class AuditLog
{
    public long Id { get; set; }
    public string? UserId { get; set; }
    [MaxLength(50)] public string Action { get; set; } = string.Empty;
    [MaxLength(50)] public string EntityName { get; set; } = string.Empty;
    [MaxLength(50)] public string? EntityId { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public bool Success { get; set; }
    [MaxLength(500)] public string? Details { get; set; }
}
