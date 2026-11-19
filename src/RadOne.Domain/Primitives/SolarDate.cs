namespace RadOne.Domain.Primitives;

/// <summary>تاریخ شمسی — تبدیل با الگوریتم jalaali (پورت از jalaali-js).</summary>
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

    public static bool IsLeapYear(int year) => JalCalLeap(year) == 0;

    public static SolarDate Today => FromGregorian(DateTime.Today);

    private static readonly int[] Breaks =
    {
        -61, 9, 38, 199, 426, 686, 756, 818, 1111, 1181, 1210,
        1635, 2060, 2097, 2192, 2262, 2324, 2394, 2456, 3178
    };

    private static int Div(int a, int b) => a / b;
    private static int Mod(int a, int b) => a - a / b * b;

    private static int JalCalLeap(int jy)
    {
        var bl = Breaks.Length;
        var jp = Breaks[0];
        int jm = 0, jump = 0, n = 0;

        if (jy < jp || jy >= Breaks[bl - 1])
            throw new DomainException("DATE_YEAR_INVALID", "سال شمسی خارج از بازه پشتیبانی.");

        for (var i = 1; i < bl; i++)
        {
            jm = Breaks[i];
            jump = jm - jp;
            if (jy < jm) break;
            jp = jm;
        }
        n = jy - jp;

        if (jump - n < 6)
            n = n - jump + Div(jump + 4, 33) * 33;
        var leap = Mod(Mod(n + 1, 33) - 1, 4);
        if (leap == -1) leap = 4;
        return leap;
    }

    private static (int Gy, int March, int Leap) JalCalFull(int jy)
    {
        var bl = Breaks.Length;
        var gy = jy + 621;
        var leapJ = -14;
        var jp = Breaks[0];
        int jm = 0, jump = 0, leapG, march, n = 0;

        if (jy < jp || jy >= Breaks[bl - 1])
            throw new DomainException("DATE_YEAR_INVALID", "سال شمسی خارج از بازه پشتیبانی.");

        for (var i = 1; i < bl; i++)
        {
            jm = Breaks[i];
            jump = jm - jp;
            if (jy < jm) break;
            leapJ += Div(jump, 33) * 8 + Div(Mod(jump, 33), 4);
            jp = jm;
        }
        n = jy - jp;
        leapJ += Div(n, 33) * 8 + Div(Mod(n, 33) + 3, 4);
        if (Mod(jump, 33) == 4 && jump - n == 4)
            leapJ += 1;

        leapG = Div(gy, 4) - Div((Div(gy, 100) + 1) * 3, 4) - 150;
        march = 20 + leapJ - leapG;

        if (jump - n < 6)
            n = n - jump + Div(jump + 4, 33) * 33;
        var leap = Mod(Mod(n + 1, 33) - 1, 4);
        if (leap == -1) leap = 4;

        return (gy, march, leap);
    }

    private static int G2d(int gy, int gm, int gd)
    {
        var d = Div((gy + Div(gm - 8, 6) + 100100) * 1461, 4)
              + Div(153 * Mod(gm + 9, 12) + 2, 5)
              + gd - 34840408;
        d -= Div(Div(gy + 100100 + Div(gm - 8, 6), 100) * 3, 4) - 752;
        return d;
    }

    private static (int Gy, int Gm, int Gd) D2g(int jdn)
    {
        var j = 4 * jdn + 139361631;
        j += Div(Div(4 * jdn + 183187720, 146097) * 3, 4) * 4 - 3908;
        var i = Div(Mod(j, 1461), 4) * 5 + 308;
        var gd = Div(Mod(i, 153), 5) + 1;
        var gm = Mod(Div(i, 153), 12) + 1;
        var gy = Div(j, 1461) - 100100 + Div(8 - gm, 6);
        return (gy, gm, gd);
    }

    private static SolarDate D2j(int jdn)
    {
        var (gy0, _, _) = D2g(jdn);
        var jy = gy0 - 621;
        var (_, march, leap) = JalCalFull(jy);
        var jdn1f = G2d(gy0, 3, march);
        var k = jdn - jdn1f;
        int jm, jd;

        if (k >= 0)
        {
            if (k <= 185)
            {
                jm = 1 + Div(k, 31);
                jd = Mod(k, 31) + 1;
                return new SolarDate(jy, jm, jd);
            }
            k -= 186;
        }
        else
        {
            jy -= 1;
            k += 179;
            // jalaali-js: if (r.leap === 1) k += 1 — r از jalCal سال اولیه
            if (leap == 1)
                k += 1;
        }
        jm = 7 + Div(k, 30);
        jd = Mod(k, 30) + 1;
        return new SolarDate(jy, jm, jd);
    }

    public static SolarDate FromGregorian(DateTime date)
    {
        var jdn = G2d(date.Year, date.Month, date.Day);
        return D2j(jdn);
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

    public int DayOfYear => (Month - 1) * 31 + Day;

    public override string ToString() => $"{Year:0000}/{Month:00}/{Day:00}";
}
