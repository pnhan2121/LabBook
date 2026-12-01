using System.ComponentModel.DataAnnotations;

namespace LabBook.Api.Common;

/// <summary>
/// Giống [StringLength] nhưng đo độ dài SAU KHI cắt khoảng trắng hai đầu.
/// Vì sao cần: service luôn Trim() trước khi lưu, nên với [StringLength] thường thì "  A  " vẫn qua được
/// MinimumLength = 2 nhưng lưu vào DB chỉ còn "A".
/// Kế thừa StringLengthAttribute để tài liệu OpenAPI vẫn hiện minLength/maxLength như cũ.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public class TrimmedStringLengthAttribute(int maximumLength) : StringLengthAttribute(maximumLength)
{
    public override bool IsValid(object? value) =>
        value is not string s || base.IsValid(s.Trim());
}
