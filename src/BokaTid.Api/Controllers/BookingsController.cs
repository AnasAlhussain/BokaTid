using BokaTid.Api.Domain;
using BokaTid.Api.Dtos;
using BokaTid.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BokaTid.Api.Controllers;

/// <summary>
/// Bokningar. [Authorize] svarar på "vilken roll?" – BookingService svarar på "vem äger bokningen?".
/// </summary>
[Route("api/bookings")]
[Authorize]
public class BookingsController(IBookingService bookings) : ApiControllerBase
{
    /// <summary>Kund: sina egna bokningar. Personal: alla bokningar.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<BookingDto>>> Get(
        [FromQuery] DateOnly? date, [FromQuery] string? employeeId, [FromQuery] BookingStatus? status) =>
        ToActionResult(await bookings.GetBookingsAsync(date, employeeId, status));

    /// <summary>En bokning. Ger 404 om den inte finns eller tillhör en annan kund.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<BookingDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BookingDto>> GetById(int id) =>
        ToActionResult(await bookings.GetByIdAsync(id));

    /// <summary>Boka en tid. Endast kunder. Ägaren sätts från token.</summary>
    [HttpPost]
    [Authorize(Roles = Roles.Customer)]
    [ProducesResponseType<BookingDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BookingDto>> Create(CreateBookingRequest request) =>
        ToActionResult(await bookings.CreateAsync(request), nameof(GetById), b => new { id = b.Id });

    /// <summary>Avboka. Kund: bara egna och senast 24 h innan. Personal: alla.</summary>
    [HttpPost("{id:int}/cancel")]
    public async Task<ActionResult<BookingDto>> Cancel(int id) =>
        ToActionResult(await bookings.CancelAsync(id));

    /// <summary>Markera som genomförd. Endast personal.</summary>
    [HttpPost("{id:int}/complete")]
    [Authorize(Roles = Roles.Staff)]
    public async Task<ActionResult<BookingDto>> Complete(int id) =>
        ToActionResult(await bookings.CompleteAsync(id));
}
