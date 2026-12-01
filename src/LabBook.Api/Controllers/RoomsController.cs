using LabBook.Api.Dtos;
using LabBook.Api.Entities;
using LabBook.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LabBook.Api.Controllers;

/// <summary>
/// Controller = "lễ tân": nhận HTTP request, gọi service, trả HTTP response.
/// KHÔNG chứa logic nghiệp vụ, KHÔNG gọi thẳng DbContext.
/// [ApiController] tự động trả 400 nếu dữ liệu gửi lên (kể cả query string) không qua validate.
/// Xem phòng: public. Thêm/sửa/ẩn phòng: chỉ Admin.
/// </summary>
[ApiController]
[Route("api/rooms")]
public class RoomsController(IRoomService roomService) : ControllerBase
{
    // GET /api/rooms?type=Lab&minCapacity=30&building=Alpha&page=1&pageSize=20
    [HttpGet]
    public async Task<ActionResult<PagedResponse<RoomResponse>>> GetAll([FromQuery] RoomQuery query)
    {
        return Ok(await roomService.GetAllAsync(query));
    }

    // GET /api/rooms/5
    [HttpGet("{id:int}")]
    public async Task<ActionResult<RoomResponse>> GetById(int id)
    {
        return Ok(await roomService.GetByIdAsync(id));
    }

    // GET /api/rooms/5/schedule?date=2026-12-03  (bỏ trống date = hôm nay)
    [HttpGet("{id:int}/schedule")]
    public async Task<ActionResult<RoomScheduleResponse>> GetSchedule(int id, [FromQuery] DateOnly? date)
    {
        return Ok(await roomService.GetScheduleAsync(id, date));
    }

    // POST /api/rooms (Admin)
    [Authorize(Roles = nameof(UserRole.Admin))]
    [HttpPost]
    public async Task<ActionResult<RoomResponse>> Create(CreateRoomRequest request)
    {
        var room = await roomService.CreateAsync(request);

        // 201 Created + header Location: /api/rooms/{id} (chỉ cho client biết tài nguyên mới nằm ở đâu)
        return CreatedAtAction(nameof(GetById), new { id = room.Id }, room);
    }

    // PUT /api/rooms/5 (Admin)
    [Authorize(Roles = nameof(UserRole.Admin))]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<RoomResponse>> Update(int id, UpdateRoomRequest request)
    {
        return Ok(await roomService.UpdateAsync(id, request));
    }

    // DELETE /api/rooms/5  (soft delete, Admin)
    [Authorize(Roles = nameof(UserRole.Admin))]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await roomService.DeactivateAsync(id);
        return NoContent();
    }
}
