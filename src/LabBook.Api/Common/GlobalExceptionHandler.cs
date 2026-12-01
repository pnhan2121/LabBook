using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace LabBook.Api.Common;

/// <summary>
/// Bắt exception ở MỘT chỗ duy nhất cho toàn bộ app, đổi thành response chuẩn ProblemDetails.
/// Nhờ vậy Service chỉ việc "throw", Controller không cần try/catch ở từng endpoint.
/// </summary>
public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is ConflictException conflict)
        {
            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = conflict.Title,
                Detail = conflict.Message
            };

            httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
            await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
            return true; // đã xử lý xong
        }

        // Lỗi không lường trước: ghi log đầy đủ, nhưng KHÔNG trả chi tiết lỗi cho client
        logger.LogError(exception, "Unhandled exception");
        return false; // để middleware mặc định trả 500 dạng ProblemDetails
    }
}
