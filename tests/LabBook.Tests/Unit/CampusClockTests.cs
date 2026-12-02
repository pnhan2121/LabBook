using LabBook.Api.Common;
using Microsoft.Extensions.Time.Testing;

namespace LabBook.Tests.Unit;

/// <summary>Unit test thuần: không cần database, chạy trong vài mili giây.</summary>
public class CampusClockTests
{
    [Fact]
    public void Now_is_vietnam_time_regardless_of_server_time_zone()
    {
        var clock = new CampusClock(new FakeTimeProvider(new DateTimeOffset(2026, 12, 7, 18, 30, 0, TimeSpan.Zero)));

        // 18:30 UTC = 01:30 sáng hôm sau ở Việt Nam (UTC+7)
        clock.Now.Should().Be(new DateTime(2026, 12, 8, 1, 30, 0));
        clock.Now.Kind.Should().Be(DateTimeKind.Unspecified);
        clock.UtcNow.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public void Time_without_offset_is_treated_as_vietnam_time()
    {
        var input = new DateTime(2026, 12, 8, 9, 0, 0, DateTimeKind.Unspecified);

        CampusClock.ToCampusTime(input).Should().Be(input);
    }

    [Fact]
    public void Utc_time_is_converted_to_vietnam_time()
    {
        var result = CampusClock.ToCampusTime(new DateTime(2026, 12, 8, 2, 0, 0, DateTimeKind.Utc));

        result.Should().Be(new DateTime(2026, 12, 8, 9, 0, 0));
        result.Kind.Should().Be(DateTimeKind.Unspecified); // để Npgsql ghi được vào cột timestamp without time zone
    }

    [Fact]
    public void Same_instant_with_different_offsets_gives_the_same_campus_time()
    {
        // ASP.NET Core đọc "2026-12-08T09:00:00+07:00" thành DateTime Kind=Local (giờ máy chủ)
        var fromOffset = DateTimeOffset.Parse("2026-12-08T09:00:00+07:00").LocalDateTime;
        var fromUtc = DateTime.Parse("2026-12-08T02:00:00Z").ToUniversalTime();

        CampusClock.ToCampusTime(fromOffset).Should().Be(CampusClock.ToCampusTime(fromUtc));
    }
}
