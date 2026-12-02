using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LabBook.Api.Common;

/// <summary>
/// Bắt exception ở MỘT chỗ duy nhất cho toàn bộ app, đổi thành response chuẩn ProblemDetails.
/// Nhờ vậy Service chỉ việc "throw", Controller không cần try/catch ở từng endpoint.
///
/// Ghi response qua IProblemDetailsService (thay vì tự WriteAsJsonAsync) để lỗi nghiệp vụ có cùng
/// định dạng với lỗi validation và lỗi 401/403/404 do framework sinh ra: đều có "type" và "traceId".
/// traceId giúp tìm đúng dòng log của request bị lỗi khi người dùng báo lại.
/// </summary>
public class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = exception switch
        {
            // Mọi lỗi nghiệp vụ đều kế thừa AppException nên chỉ cần một nhánh,
            // thêm loại lỗi mới không phải sửa file này.
            AppException app => new ProblemDetails
            {
                Status = app.StatusCode,
                Title = app.Title,
                Detail = app.Message
            },

            // Service đã kiểm tra trùng (tên phòng, email) trước khi ghi, nhưng hai request đồng thời
            // vẫn có thể cùng lọt qua bước kiểm tra. Khi đó index unique trong DB chặn lại; đây là xung đột
            // dữ liệu bình thường nên trả 409 thay vì để thành lỗi 500.
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } =>
                new ProblemDetails
                {
                    Status = StatusCodes.Status409Conflict,
                    Title = "Duplicate value",
                    Detail = "A record with the same unique value already exists."
                },

            // Lưới an toàn: BookingService đã tự đổi lỗi exclusion constraint (trùng lịch) thành 409 kèm thông báo
            // cụ thể. Nhánh này chỉ bắt trường hợp code mới nào đó ghi Booking mà quên xử lý, để không thành 500.
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.ExclusionViolation } } =>
                new ProblemDetails
                {
                    Status = StatusCodes.Status409Conflict,
                    Title = "Booking conflict",
                    Detail = "The room is already booked for an overlapping time."
                },

            _ => null
        };

        if (problem is null)
        {
            // Lỗi không lường trước: ghi log đầy đủ, nhưng KHÔNG trả chi tiết lỗi cho client
            logger.LogError(exception, "Unhandled exception");
            return false; // để middleware mặc định trả 500 dạng ProblemDetails
        }

        if (exception is DbUpdateException)
        {
            logger.LogWarning(exception, "Database constraint violation converted to 409");
        }

        httpContext.Response.StatusCode = problem.Status!.Value;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception
        });
    }
}
