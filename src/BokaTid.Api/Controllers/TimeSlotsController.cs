using BokaTid.Api.Domain;
using BokaTid.Api.Dtos;
using BokaTid.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BokaTid.Api.Controllers;

[Route("api/timeslots")]
[Authorize]
public class TimeSlotsController(ITimeSlotService timeSlots) : ApiControllerBase
{
    /// <summary>
    /// Lista tider. Kunder ser bara lediga framtida tider. Personal kan se alla.
    /// </summary>
    /// <param name="date">Datum (yyyy-MM-dd, UTC).</param>
    /// <param name="employeeId">Filtrera på anställd.</param>
    /// <param name="onlyAvailable">Endast lediga tider (alltid sant för kunder).</param>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TimeSlotDto>>> Get(
        [FromQuery] DateOnly? date, [FromQuery] string? employeeId, [FromQuery] bool onlyAvailable = true) =>
        ToActionResult(await timeSlots.GetAsync(date, employeeId, onlyAvailable));

    /// <summary>Skapa en ledig tid. En anställd skapar tider åt sig själv, en admin åt valfri anställd.</summary>
    [HttpPost]
    [Authorize(Roles = Roles.Staff)]
    public async Task<ActionResult<TimeSlotDto>> Create(CreateTimeSlotRequest request) =>
        ToActionResult(await timeSlots.CreateAsync(request));

    /// <summary>Ta bort en obokad tid. En anställd får bara ta bort sina egna tider.</summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = Roles.Staff)]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await timeSlots.DeleteAsync(id);
        return result.IsSuccess ? NoContent() : ToActionResult(result).Result!;
    }
}
