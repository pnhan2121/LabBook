using System.ComponentModel.DataAnnotations;
using LabBook.Api.Dtos;
using LabBook.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace LabBook.Api.Controllers;

/// <summary>
/// M2: người gọi tự khai báo mình là ai qua header X-User-Id.
/// Cách này KHÔNG an toàn (ai cũng giả làm admin được), chỉ để thử nghiệp vụ trước khi có đăng nhập.
/// M3 sẽ bỏ header này và lấy user id từ claim trong JWT.
/// </summary>
[ApiController]
[Route("api/bookings")]
public class BookingsController(IBookingService bookingService) : ControllerBase
{
    private const string UserIdHeader = "X-User-Id";

    // POST /api/bookings
    [HttpPost]
    public async Task<ActionResult<BookingResponse>> Create(
        [FromHeader(Name = UserIdHeader), Required] int? userId, CreateBookingRequest request)
    {
        var booking = await bookingService.CreateAsync(userId!.Value, request);

        // Chưa có endpoint GET /api/bookings/{id} nên trả 201 kèm Location trỏ về danh sách của tôi
        return Created("/api/bookings/my", booking);
    }

    // GET /api/bookings/my
    [HttpGet("my")]
    public async Task<ActionResult<IReadOnlyList<BookingResponse>>> GetMine(
        [FromHeader(Name = UserIdHeader), Required] int? userId)
    {
        return Ok(await bookingService.GetMyBookingsAsync(userId!.Value));
    }

    // GET /api/bookings (Admin)
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<BookingResponse>>> GetAll(
        [FromHeader(Name = UserIdHeader), Required] int? userId)
    {
        return Ok(await bookingService.GetAllAsync(userId!.Value));
    }

    // PATCH /api/bookings/5/cancel
    [HttpPatch("{id:int}/cancel")]
    public async Task<ActionResult<BookingResponse>> Cancel(
        int id, [FromHeader(Name = UserIdHeader), Required] int? userId)
    {
        return Ok(await bookingService.CancelAsync(userId!.Value, id));
    }
}
