using BokaTid.Api.Auth;
using BokaTid.Api.Data;
using BokaTid.Api.Domain;
using BokaTid.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace BokaTid.Api.Services;

public interface IServiceCatalogService
{
    Task<IReadOnlyList<ServiceDto>> GetAllAsync(bool includeInactive);
    Task<ServiceResult<ServiceDto>> GetByIdAsync(int id);
    Task<ServiceResult<ServiceDto>> CreateAsync(UpsertServiceRequest request);
    Task<ServiceResult<ServiceDto>> UpdateAsync(int id, UpsertServiceRequest request);
    Task<ServiceResult<ServiceDto>> DeactivateAsync(int id);
}

/// <summary>Tjänster som salongen erbjuder (klippning m.m.).</summary>
public class ServiceCatalogService(AppDbContext db, ICurrentUser currentUser, ILogger<ServiceCatalogService> logger)
    : IServiceCatalogService
{
    public async Task<IReadOnlyList<ServiceDto>> GetAllAsync(bool includeInactive)
    {
        // Bara administratörer får se inaktiva tjänster.
        if (!Roles.IsAdministrator(currentUser.Role)) includeInactive = false;

        var query = db.Services.AsNoTracking();
        if (!includeInactive) query = query.Where(s => s.IsActive);

        var services = await query.OrderBy(s => s.Name).ToListAsync();
        return services.Select(ServiceDto.From).ToList();
    }

    public async Task<ServiceResult<ServiceDto>> GetByIdAsync(int id)
    {
        var service = await db.Services.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id);
        if (service is null || (!service.IsActive && !Roles.IsAdministrator(currentUser.Role)))
            return ServiceResult<ServiceDto>.NotFound("Tjänsten hittades inte.");

        return ServiceResult<ServiceDto>.Ok(ServiceDto.From(service));
    }

    public async Task<ServiceResult<ServiceDto>> CreateAsync(UpsertServiceRequest request)
    {
        if (await db.Services.AnyAsync(s => s.Name == request.Name))
            return ServiceResult<ServiceDto>.Conflict("Det finns redan en tjänst med det namnet.");

        var service = new Service
        {
            Name = request.Name.Trim(),
            Description = request.Description,
            DurationMinutes = request.DurationMinutes,
            Price = request.Price,
            IsActive = request.IsActive,
        };

        db.Services.Add(service);
        await db.SaveChangesAsync();

        logger.LogInformation("Tjänst {ServiceId} ({Name}) skapad av {UserId}", service.Id, service.Name, currentUser.Id);
        return ServiceResult<ServiceDto>.Created(ServiceDto.From(service));
    }

    public async Task<ServiceResult<ServiceDto>> UpdateAsync(int id, UpsertServiceRequest request)
    {
        var service = await db.Services.FirstOrDefaultAsync(s => s.Id == id);
        if (service is null) return ServiceResult<ServiceDto>.NotFound("Tjänsten hittades inte.");

        if (await db.Services.AnyAsync(s => s.Name == request.Name && s.Id != id))
            return ServiceResult<ServiceDto>.Conflict("Det finns redan en tjänst med det namnet.");

        service.Name = request.Name.Trim();
        service.Description = request.Description;
        service.DurationMinutes = request.DurationMinutes;
        service.Price = request.Price;
        service.IsActive = request.IsActive;
        await db.SaveChangesAsync();

        logger.LogInformation("Tjänst {ServiceId} uppdaterad av {UserId}", id, currentUser.Id);
        return ServiceResult<ServiceDto>.Ok(ServiceDto.From(service));
    }

    /// <summary>Tjänster tas inte bort (bokningar pekar på dem) – de inaktiveras.</summary>
    public async Task<ServiceResult<ServiceDto>> DeactivateAsync(int id)
    {
        var service = await db.Services.FirstOrDefaultAsync(s => s.Id == id);
        if (service is null) return ServiceResult<ServiceDto>.NotFound("Tjänsten hittades inte.");

        service.IsActive = false;
        await db.SaveChangesAsync();

        logger.LogInformation("Tjänst {ServiceId} inaktiverad av {UserId}", id, currentUser.Id);
        return ServiceResult<ServiceDto>.Ok(ServiceDto.From(service));
    }
}
