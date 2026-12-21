using BokaTid.Api.Domain;
using BokaTid.Api.Dtos;
using BokaTid.Api.Services;

namespace BokaTid.Api.Tests;

/// <summary>
/// Enhetstester för BookingService. Varje test följer mönstret
/// Arrange (förbered) – Act (gör) – Assert (kontrollera).
/// </summary>
public class BookingServiceTests : IDisposable
{
    private readonly UnitTestContext _ctx = new();

    public void Dispose() => _ctx.Dispose();

    [Fact]
    public async Task Kund_ser_bara_sina_egna_bokningar()
    {
        // Arrange
        _ctx.AddBooking(_ctx.Klara, _ctx.AddSlot(_ctx.Erik, TimeSpan.FromDays(2)));
        _ctx.AddBooking(_ctx.Kalle, _ctx.AddSlot(_ctx.Erik, TimeSpan.FromDays(3)));
        _ctx.LoginAs(_ctx.Klara, Roles.Customer);

        // Act
        var result = await _ctx.CreateBookingService().GetBookingsAsync(null, null, null);

        // Assert
        var booking = Assert.Single(result.Value!);
        Assert.Equal(_ctx.Klara.Id, booking.CustomerId);
    }

    [Fact]
    public async Task Personal_ser_alla_bokningar()
    {
        _ctx.AddBooking(_ctx.Klara, _ctx.AddSlot(_ctx.Erik, TimeSpan.FromDays(2)));
        _ctx.AddBooking(_ctx.Kalle, _ctx.AddSlot(_ctx.Erik, TimeSpan.FromDays(3)));
        _ctx.LoginAs(_ctx.Erik, Roles.Employee);

        var result = await _ctx.CreateBookingService().GetBookingsAsync(null, null, null);

        Assert.Equal(2, result.Value!.Count);
    }

    [Fact]
    public async Task Bokningen_ags_av_den_inloggade_kunden()
    {
        var slot = _ctx.AddSlot(_ctx.Erik, TimeSpan.FromDays(2));
        _ctx.LoginAs(_ctx.Klara, Roles.Customer);

        var result = await _ctx.CreateBookingService()
            .CreateAsync(new CreateBookingRequest(slot.Id, _ctx.Klippning.Id, null));

        Assert.Equal(ResultStatus.Created, result.Status);
        Assert.Equal(_ctx.Klara.Id, result.Value!.CustomerId);
    }

    [Fact]
    public async Task Samma_tid_kan_inte_bokas_tva_ganger()
    {
        var slot = _ctx.AddSlot(_ctx.Erik, TimeSpan.FromDays(2));
        _ctx.AddBooking(_ctx.Kalle, slot);
        _ctx.LoginAs(_ctx.Klara, Roles.Customer);

        var result = await _ctx.CreateBookingService()
            .CreateAsync(new CreateBookingRequest(slot.Id, _ctx.Klippning.Id, null));

        Assert.Equal(ResultStatus.Conflict, result.Status);
    }

    [Fact]
    public async Task Kund_kan_avboka_sin_egen_bokning_i_god_tid()
    {
        var booking = _ctx.AddBooking(_ctx.Klara, _ctx.AddSlot(_ctx.Erik, TimeSpan.FromDays(3)));
        _ctx.LoginAs(_ctx.Klara, Roles.Customer);

        var result = await _ctx.CreateBookingService().CancelAsync(booking.Id);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal(BookingStatus.Cancelled, _ctx.Reload(booking).Status);
    }

    [Fact]
    public async Task Kund_kan_inte_avboka_mindre_an_24_timmar_innan()
    {
        var booking = _ctx.AddBooking(_ctx.Klara, _ctx.AddSlot(_ctx.Erik, TimeSpan.FromHours(5)));
        _ctx.LoginAs(_ctx.Klara, Roles.Customer);

        var result = await _ctx.CreateBookingService().CancelAsync(booking.Id);

        Assert.Equal(ResultStatus.BadRequest, result.Status);
        Assert.Equal(BookingStatus.Booked, _ctx.Reload(booking).Status);
    }

    [Fact]
    public async Task Kund_kan_inte_avboka_en_annan_kunds_bokning()
    {
        var kallesBokning = _ctx.AddBooking(_ctx.Kalle, _ctx.AddSlot(_ctx.Erik, TimeSpan.FromDays(3)));
        _ctx.LoginAs(_ctx.Klara, Roles.Customer);

        var result = await _ctx.CreateBookingService().CancelAsync(kallesBokning.Id);

        // 404 och inte 403: man ska inte kunna gissa sig fram till vilka bokningar som finns.
        Assert.Equal(ResultStatus.NotFound, result.Status);
        Assert.Equal(BookingStatus.Booked, _ctx.Reload(kallesBokning).Status);
    }

    [Fact]
    public async Task Personal_kan_avboka_mindre_an_24_timmar_innan()
    {
        var booking = _ctx.AddBooking(_ctx.Klara, _ctx.AddSlot(_ctx.Erik, TimeSpan.FromHours(5)));
        _ctx.LoginAs(_ctx.Erik, Roles.Employee);

        var result = await _ctx.CreateBookingService().CancelAsync(booking.Id);

        Assert.Equal(ResultStatus.Ok, result.Status);
    }
}
