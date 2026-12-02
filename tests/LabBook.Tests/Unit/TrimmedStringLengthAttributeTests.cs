using LabBook.Api.Common;

namespace LabBook.Tests.Unit;

public class TrimmedStringLengthAttributeTests
{
    private readonly TrimmedStringLengthAttribute _attribute = new(5) { MinimumLength = 2 };

    [Theory]
    [InlineData("ab")]
    [InlineData("abcde")]
    [InlineData("   abcde   ")] // khoảng trắng hai đầu không bị tính
    public void Valid_lengths_after_trimming(string value)
    {
        _attribute.IsValid(value).Should().BeTrue();
    }

    [Theory]
    [InlineData("  a  ")]  // StringLength thường cho qua (5 ký tự), nhưng sau khi trim chỉ còn 1
    [InlineData("abcdef")]
    [InlineData("     ")]
    public void Invalid_lengths_after_trimming(string value)
    {
        _attribute.IsValid(value).Should().BeFalse();
    }

    [Fact]
    public void Null_is_left_to_Required()
    {
        _attribute.IsValid(null).Should().BeTrue();
    }
}
