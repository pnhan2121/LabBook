using LabBook.Api.Dtos;

namespace LabBook.Api.Services;

/// <summary>
/// callerId = id người đang gọi API, controller lấy từ claim "sub" trong JWT.
/// Việc "endpoint nào cần vai trò gì" do [Authorize] ở controller lo;
/// service chỉ kiểm tra quyền phụ thuộc dữ liệu (vd. có phải chủ lượt đặt không).
/// </summary>
public interface IBookingService
{
    Task<BookingResponse> CreateAsync(int callerId, CreateBookingRequest request);
    Task<IReadOnlyList<BookingResponse>> GetMyBookingsAsync(int callerId);
    Task<PagedResponse<BookingResponse>> GetAllAsync(BookingQuery query);
    Task<BookingResponse> CancelAsync(int callerId, int bookingId);
    Task<BookingResponse> ApproveAsync(int bookingId);
    Task<BookingResponse> RejectAsync(int bookingId);
}
