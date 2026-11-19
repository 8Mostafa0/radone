using RadOne.Domain.Primitives;

namespace RadOne.Domain.Tests;

/// <summary>تست‌های الگوریتم تبدیل تاریخ شمسی (P0-1 رندر — jalaali).</summary>
public class SolarDateTests
{
    [Theory]
    // تاریخ‌های مرجع تأییدشده (مطابق jalaali و منابع معتبر)
    [InlineData(2024, 3, 20, 1403, 1, 1)]    // 1 فروردین 1403
    [InlineData(2024, 3, 21, 1403, 1, 2)]
    [InlineData(2024, 9, 21, 1403, 6, 31)]   // آخر شهریور 1403
    [InlineData(2024, 9, 22, 1403, 7, 1)]    // اول مهر 1403
    [InlineData(2024, 9, 23, 1403, 7, 2)]
    [InlineData(2025, 3, 20, 1403, 12, 30)]  // 30 اسفند 1403 (کبیسه)
    [InlineData(2025, 3, 21, 1404, 1, 1)]    // 1 فروردین 1404
    [InlineData(2026, 3, 21, 1405, 1, 1)]    // 1 فروردین 1405
    [InlineData(2026, 11, 17, 1405, 8, 26)]  // حدود آبان 1405
    [InlineData(2026, 1, 1, 1404, 10, 11)]   // 1 ژانویه 2026 = 11 دی 1404
    public void FromGregorian_KnownDates(int gy, int gm, int gd, int jy, int jm, int jd)
    {
        var result = SolarDate.FromGregorian(new DateTime(gy, gm, gd));
        Assert.Equal(jy, result.Year);
        Assert.Equal(jm, result.Month);
        Assert.Equal(jd, result.Day);
    }

    [Fact]
    public void Today_DoesNotThrow_AndValid()
    {
        var ex = Record.Exception(() =>
        {
            var t = SolarDate.Today;
            Assert.InRange(t.Year, 1400, 1410);
            Assert.InRange(t.Month, 1, 12);
            var max = t.Month <= 6 ? 31 : t.Month <= 11 ? 30 : 30;
            Assert.InRange(t.Day, 1, max);
        });
        Assert.Null(ex);
    }

    [Fact]
    public void FromGregorian_DateRange_2024_2026_AllValid()
    {
        var d = new DateTime(2024, 1, 1);
        var end = new DateTime(2026, 12, 31);
        while (d <= end)
        {
            var sd = SolarDate.FromGregorian(d);
            Assert.InRange(sd.Year, 1402, 1406);
            Assert.InRange(sd.Month, 1, 12);
            var max = sd.Month <= 6 ? 31 : sd.Month <= 11 ? 30 : 30;
            Assert.True(sd.Day >= 1 && sd.Day <= max,
                $"{d:yyyy-MM-dd} => {sd} (max day {max})");
            d = d.AddDays(1);
        }
    }

    [Fact]
    public void LeapYear_1403_IsLeap()
    {
        Assert.True(SolarDate.IsLeapYear(1403));
        var d = new SolarDate(1403, 12, 30);
        Assert.Equal(30, d.Day);
    }

    [Fact]
    public void ToString_FormatsCorrectly()
    {
        Assert.Equal("1405/08/12", new SolarDate(1405, 8, 12).ToString());
    }
}
