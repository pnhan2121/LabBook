using LabBook.Api.Dtos;

namespace LabBook.Api.Services;

/// <summary>
/// callerId = id người đang gọi API. M2 lấy từ header X-User-Id (chỉ để thử),
/// M3 sẽ lấy từ claim trong JWT; chữ ký các hàm này giữ nguyên.
/// </summary>
public interface IBookingService
{
    Task<BookingResponse> CreateAsync(int callerId, CreateBookingRequest request);
    Task<IReadOnlyList<BookingResponse>> GetMyBookingsAsync(int callerId);
    Task<IReadOnlyList<BookingResponse>> GetAllAsync(int callerId);
    Task<BookingResponse> CancelAsync(int callerId, int bookingId);
}
