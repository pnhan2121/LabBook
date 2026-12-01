namespace LabBook.Api.Common;

/// <summary>
/// Lớp cha cho mọi lỗi nghiệp vụ "biết trước". Mỗi lớp con gắn sẵn một mã HTTP,
/// nên service chỉ cần throw đúng loại lỗi, GlobalExceptionHandler lo phần đổi thành response.
/// Thông báo (Title, Detail) viết bằng tiếng Anh vì đây là nội dung API trả cho client.
/// </summary>
public abstract class AppException(int statusCode, string title, string detail) : Exception(detail)
{
    public int StatusCode { get; } = statusCode;
    public string Title { get; } = title;
}

/// <summary>400: dữ liệu hợp lệ về kiểu nhưng vi phạm quy tắc nghiệp vụ (BR-02, BR-03, BR-05).</summary>
public class BadRequestException(string title, string detail)
    : AppException(StatusCodes.Status400BadRequest, title, detail);

/// <summary>
/// 401: không xác định được người gọi: sai email/mật khẩu, hoặc token hợp lệ nhưng user không còn tồn tại.
/// </summary>
public class UnauthorizedException(string title, string detail)
    : AppException(StatusCodes.Status401Unauthorized, title, detail);

/// <summary>403: đã biết là ai nhưng không có quyền (vd. hủy lượt đặt của người khác, BR-07).</summary>
public class ForbiddenException(string title, string detail)
    : AppException(StatusCodes.Status403Forbidden, title, detail);

/// <summary>404: không tìm thấy tài nguyên.</summary>
public class NotFoundException(string title, string detail)
    : AppException(StatusCodes.Status404NotFound, title, detail);

/// <summary>409: xung đột với trạng thái hiện có (trùng tên phòng, trùng lịch BR-01, quá giới hạn BR-04).</summary>
public class ConflictException(string title, string detail)
    : AppException(StatusCodes.Status409Conflict, title, detail);
