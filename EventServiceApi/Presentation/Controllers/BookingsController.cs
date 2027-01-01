using EventServiceApi.Application.DTO;
using EventServiceApi.Application.Interfaces;
using EventServiceApi.Domain.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using System.Security.Claims;

namespace EventServiceApi.Presentation.Controllers;

/// <summary>
/// Контроллер бронирования
/// </summary>
[ApiController]
[Route("")]
[Authorize]
public class BookingsController(IBookingService _bookingService) : ControllerBase
{
    private const string SubClaim = "sub";

    /// <summary>
    /// Создает новое бронирование для события.
    /// </summary>
    /// <param name="id">Идентификатор события.</param>
    /// <param name="ct">Токен отмены операции.</param>
    /// <returns>Информация о бронировании или NotFound, если событие не найдено.</returns>
    [HttpPost("events/{id:guid}/book")]
    [ProducesResponseType(typeof(BookingResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateBooking(Guid id, CancellationToken ct)
    {
        var userId = GetUserId();
        var booking = await _bookingService.CreateBookingAsync(id, userId, ct);
        // AcceptedAtAction: 202 + Location: /bookings/{bookingId}
        return AcceptedAtAction(nameof(GetBooking), new { id = booking?.Id }, ConvertToBookingResponse(booking));
    }

    /// <summary>
    /// Получает информацию о бронировании по идентификатору.
    /// </summary>
    /// <param name="id">Идентификатор бронирования.</param>
    /// <param name="ct">Токен отмены операции.</param>
    /// <returns>Информация о бронировании или NotFound, если не найдено.</returns>
    [HttpGet("bookings/{id:guid}")]
    [ProducesResponseType(typeof(BookingResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetBooking(Guid id, CancellationToken ct)
    {
        var booking = await _bookingService.GetBookingByIdAsync(id, ct);

        return booking is null ? NotFound() : Ok(ConvertToBookingResponse(booking));
    }

    /// <summary>
    /// Отменяет бронь. Пользователь — только свою; администратор — любую.
    /// </summary>
    [HttpDelete("bookings/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CancelBooking(Guid id, CancellationToken ct)
    {
        var userId = GetUserId();
        var isAdmin = User.IsInRole(nameof(Domain.Enum.UserRole.Admin));

        await _bookingService.CancelBookingAsync(id, userId, isAdmin, ct);
        return NoContent();
    }

    private Guid GetUserId()
    {
        var sub = User.FindFirstValue(SubClaim)
            ?? throw new UnauthorizedAccessException("Не удалось определить идентификатор пользователя.");
        return Guid.Parse(sub);
    }

    private static BookingResponse? ConvertToBookingResponse(Booking? booking)
    {
        return booking is null ? null : new BookingResponse(booking.Id, booking.EventId, booking.Status.ToString(), booking.CreatedAt);
    }
}