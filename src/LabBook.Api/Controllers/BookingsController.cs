using LabBook.Api.Common;
using LabBook.Api.Dtos;
using LabBook.Api.Entities;
using LabBook.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LabBook.Api.Controllers;

/// <summary>
/// [Authorize] ở cấp class: mọi endpoint đặt phòng đều cần đăng nhập (thiếu/sai token -> 401).
/// Endpoint chỉ dành cho Admin gắn thêm Roles = Admin (Student gọi -> 403).
/// Id người gọi lấy từ claim "sub" của JWT thay cho header X-User-Id của M2.
/// </summary>
[ApiController]
[Authorize]
[Route("api/bookings")]
public class BookingsController(IBookingService bookingService) : ControllerBase
{
    private const string AdminRole = nameof(UserRole.Admin);

    // POST /api/bookings
    [HttpPost]
    public async Task<ActionResult<BookingResponse>> Create(CreateBookingRequest request)
    {
        var booking = await bookingService.CreateAsync(User.GetUserId(), request);

        // Chưa có endpoint GET /api/bookings/{id} nên trả 201 kèm Location trỏ về danh sách của tôi
        return Created("/api/bookings/my", booking);
    }

    // GET /api/bookings/my
    [HttpGet("my")]
    public async Task<ActionResult<IReadOnlyList<BookingResponse>>> GetMine()
    {
        return Ok(await bookingService.GetMyBookingsAsync(User.GetUserId()));
    }

    // GET /api/bookings?status=Pending&roomId=1&date=2026-12-03&page=1&pageSize=20 (Admin)
    [Authorize(Roles = AdminRole)]
    [HttpGet]
    public async Task<ActionResult<PagedResponse<BookingResponse>>> GetAll([FromQuery] BookingQuery query)
    {
        return Ok(await bookingService.GetAllAsync(query));
    }

    // PATCH /api/bookings/5/cancel (chủ lượt đặt hoặc Admin, service kiểm tra)
    [HttpPatch("{id:int}/cancel")]
    public async Task<ActionResult<BookingResponse>> Cancel(int id)
    {
        return Ok(await bookingService.CancelAsync(User.GetUserId(), id));
    }

    // PATCH /api/bookings/5/approve (Admin)
    [Authorize(Roles = AdminRole)]
    [HttpPatch("{id:int}/approve")]
    public async Task<ActionResult<BookingResponse>> Approve(int id)
    {
        return Ok(await bookingService.ApproveAsync(id));
    }

    // PATCH /api/bookings/5/reject (Admin)
    [Authorize(Roles = AdminRole)]
    [HttpPatch("{id:int}/reject")]
    public async Task<ActionResult<BookingResponse>> Reject(int id)
    {
        return Ok(await bookingService.RejectAsync(id));
    }
}
