using BokaTid.Api.Domain;
using BokaTid.Api.Dtos;
using BokaTid.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BokaTid.Api.Controllers;

/// Bokningar. [Authorize] svarar på "vilken roll?" – BookingService svarar på "vem äger bokningen?".

[Route("api/bookings")]
[Authorize]
public class BookingsController(IBookingService bookings) : ApiControllerBase
{
    /// Kund: sina egna bokningar. Personal: alla bokningar.
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<BookingDto>>> Get(
        [FromQuery] DateOnly? date, [FromQuery] string? employeeId, [FromQuery] BookingStatus? status) =>
        ToActionResult(await bookings.GetBookingsAsync(date, employeeId, status));

    /// En bokning. Ger 404 om den inte finns eller tillhör en annan kund.
    [HttpGet("{id:int}")]
    [ProducesResponseType<BookingDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BookingDto>> GetById(int id) =>
        ToActionResult(await bookings.GetByIdAsync(id));

    /// Boka en tid. Endast kunder. Ägaren sätts från token.
    [HttpPost]
    [Authorize(Roles = Roles.Customer)]
    [ProducesResponseType<BookingDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BookingDto>> Create(CreateBookingRequest request) =>
        ToActionResult(await bookings.CreateAsync(request), nameof(GetById), b => new { id = b.Id });

    /// Avboka. Kund: bara egna och senast 24 h innan. Personal: alla.
    [HttpPost("{id:int}/cancel")]
    public async Task<ActionResult<BookingDto>> Cancel(int id) =>
        ToActionResult(await bookings.CancelAsync(id));

    /// Markera som genomförd. Endast personal
    [HttpPost("{id:int}/complete")]
    [Authorize(Roles = Roles.Staff)]
    public async Task<ActionResult<BookingDto>> Complete(int id) =>
        ToActionResult(await bookings.CompleteAsync(id));
}
