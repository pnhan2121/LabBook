using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace LabBook.Api.Common;

/// <summary>
/// Khai báo kiểu xác thực Bearer trong tài liệu OpenAPI để Swagger UI hiện nút "Authorize":
/// dán token lấy từ /api/auth/login vào đó là gọi được các API cần đăng nhập.
/// </summary>
internal sealed class BearerSecuritySchemeTransformer : IOpenApiDocumentTransformer
{
    private const string SchemeName = "Bearer";

    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken)
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[SchemeName] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Paste the accessToken returned by POST /api/auth/login."
        };

        // Gắn cho toàn bộ tài liệu cho đơn giản; API public vẫn gọi được khi không có token
        document.Security ??= [];
        document.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference(SchemeName, document)] = []
        });

        return Task.CompletedTask;
    }
}
