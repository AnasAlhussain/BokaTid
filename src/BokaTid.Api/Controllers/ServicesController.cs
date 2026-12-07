using BokaTid.Api.Domain;
using BokaTid.Api.Dtos;
using BokaTid.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BokaTid.Api.Controllers;

[Route("api/services")]
public class ServicesController(IServiceCatalogService catalog) : ApiControllerBase
{
    /// <summary>Lista tjänster. Alla (även ej inloggade) ser aktiva tjänster.</summary>
    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<ServiceDto>>> GetAll([FromQuery] bool includeInactive = false) =>
        Ok(await catalog.GetAllAsync(includeInactive));

    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<ActionResult<ServiceDto>> GetById(int id) =>
        ToActionResult(await catalog.GetByIdAsync(id));

    [HttpPost]
    [Authorize(Roles = Roles.Administrators)]
    public async Task<ActionResult<ServiceDto>> Create(UpsertServiceRequest request) =>
        ToActionResult(await catalog.CreateAsync(request), nameof(GetById), s => new { id = s.Id });

    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.Administrators)]
    public async Task<ActionResult<ServiceDto>> Update(int id, UpsertServiceRequest request) =>
        ToActionResult(await catalog.UpdateAsync(id, request));

    /// <summary>Inaktiverar tjänsten (den tas inte bort eftersom bokningar pekar på den).</summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = Roles.Administrators)]
    public async Task<ActionResult<ServiceDto>> Deactivate(int id) =>
        ToActionResult(await catalog.DeactivateAsync(id));
}
