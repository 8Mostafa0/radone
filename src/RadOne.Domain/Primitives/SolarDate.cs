namespace RadOne.Domain.Primitives;

/// <summary>تاریخ مالی شمسی (بدون تبدیل میلادی در Domain).</summary>
public readonly record struct SolarDate : IComparable<SolarDate>
{
    public int Year { get; }
    public int Month { get; }
    public int Day { get; }

    public SolarDate(int year, int month, int day)
    {
        if (year < 1200 || year > 1600)
            throw new DomainException("DATE_YEAR_INVALID", "سال شمسی نامعتبر است.");
        if (month is < 1 or > 12)
            throw new DomainException("DATE_MONTH_INVALID", "ماه شمسی نامعتبر است.");
        var maxDay = month <= 6 ? 31 : month <= 11 ? 30 : IsLeapYear(year) ? 30 : 29;
        if (day < 1 || day > maxDay)
            throw new DomainException("DATE_DAY_INVALID", "روز شمسی نامعتبر است.");

        Year = year;
        Month = month;
        Day = day;
    }

    public static bool IsLeapYear(int year) => year % 4 == 3;

    /// <summary>تاریخ امروز بر اساس تقویم میلادی سیستم → تبدیل ساده Jalali.</summary>
    public static SolarDate Today => FromGregorian(DateTime.Today);

    /// <summary>تبدیل میلادی به شمسی (الگوریتم فتاح‌زاده/کلی).</summary>
    public static SolarDate FromGregorian(DateTime date)
    {
        var gy = date.Year;
        var gm = date.Month;
        var gd = date.Day;

        var g_d_m = new[] { 0, 31, 59, 90, 120, 151, 181, 212, 243, 273, 304, 334 };
        var gy2 = gm > 2 ? gy + 1 : gy;
        var days = 355666 + (365 * gy) + ((gy2 + 3) / 4) - ((gy2 + 99) / 100)
                   + ((gy2 + 399) / 400) + gd + g_d_m[gm - 1];
        var jy = -1595 + (33 * (days / 105304));
        days %= 105304;
        var jump = jy < 0 ? 33 : 33;
        // ساده‌سازی با کتابخانه‌ای رایج:
        return FromGregorianSimple(date);
    }

    private static SolarDate FromGregorianSimple(DateTime date)
    {
        // تبدیل استاندارد (Jalali algorithm)
        var g_d_m = new[] { 0, 31, 59, 90, 120, 151, 181, 212, 243, 273, 304, 334 };
        var gy = date.Year; var gm = date.Month; var gd = date.Day;
        var gy2 = gm > 2 ? gy + 1 : gy;
        var days = 355666 + (365 * gy) + ((gy2 + 3) / 4) - ((gy2 + 99) / 100)
                   + ((gy2 + 399) / 400) + gd + g_d_m[gm - 1];
        var jy = -1595 + (33 * (days / 105304));
        days = days % 105304;
        var jump = jy < 0 ? 33 : 33;
        jy += (days / 1029) * (jump);
        days %= 1029;
        if (days > 186)
        {
            jy += 1;
            days -= 186;
        }
        else
        {
            days += 1;
        }
        var jm = (days - 1) / 31;
        var jd = ((days - 1) % 31) + 1;
        return new SolarDate(jy, jm + 1, jd);
    }

    public int CompareTo(SolarDate other)
    {
        if (Year != other.Year) return Year.CompareTo(other.Year);
        if (Month != other.Month) return Month.CompareTo(other.Month);
        return Day.CompareTo(other.Day);
    }

    public static bool operator <=(SolarDate a, SolarDate b) => a.CompareTo(b) <= 0;
    public static bool operator >=(SolarDate a, SolarDate b) => a.CompareTo(b) >= 0;
    public static bool operator <(SolarDate a, SolarDate b) => a.CompareTo(b) < 0;
    public static bool operator >(SolarDate a, SolarDate b) => a.CompareTo(b) > 0;

    public int DayOfYear =>
        (Month - 1) * 31 + Day;

    public override string ToString() =>
        $"{Year:0000}/{Month:00}/{Day:00}";
}
