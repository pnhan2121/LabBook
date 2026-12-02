using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;

namespace LabBook.Tests.Integration;

public static class HttpAssertions
{
    /// <summary>
    /// Kiểm tra response lỗi đúng mã HTTP và đúng định dạng ProblemDetails mà SPEC yêu cầu
    /// (application/problem+json, có status, title, traceId). Trả về ProblemDetails để test kiểm tra tiếp.
    /// </summary>
    public static async Task<ProblemDetails> ShouldBeProblemAsync(this HttpResponseMessage response, HttpStatusCode status)
    {
        response.StatusCode.Should().Be(status);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");

        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problem.Should().NotBeNull();
        problem!.Status.Should().Be((int)status);
        problem.Title.Should().NotBeNullOrEmpty();
        problem.Extensions.Should().ContainKey("traceId");
        return problem;
    }
}
