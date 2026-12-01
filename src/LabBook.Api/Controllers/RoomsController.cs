using LabBook.Api.Dtos;
using LabBook.Api.Entities;
using LabBook.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LabBook.Api.Controllers;

/// <summary>
/// Controller = "lễ tân": nhận HTTP request, gọi service, trả HTTP response.
/// KHÔNG chứa logic nghiệp vụ, KHÔNG gọi thẳng DbContext.
/// [ApiController] tự động trả 400 nếu dữ liệu gửi lên không qua validate.
/// Xem phòng: public. Thêm/sửa/ẩn phòng: chỉ Admin.
/// </summary>
[ApiController]
[Route("api/rooms")]
public class RoomsController(IRoomService roomService) : ControllerBase
{
    // GET /api/rooms
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<RoomResponse>>> GetAll()
    {
        return Ok(await roomService.GetAllAsync());
    }

    // GET /api/rooms/5
    [HttpGet("{id:int}")]
    public async Task<ActionResult<RoomResponse>> GetById(int id)
    {
        var room = await roomService.GetByIdAsync(id);
        return room is null ? NotFound() : Ok(room);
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
        var room = await roomService.UpdateAsync(id, request);
        return room is null ? NotFound() : Ok(room);
    }

    // DELETE /api/rooms/5  (soft delete, Admin)
    [Authorize(Roles = nameof(UserRole.Admin))]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var deleted = await roomService.DeactivateAsync(id);
        return deleted ? NoContent() : NotFound();
    }
}
