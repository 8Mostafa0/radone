using System.Globalization;
using RadOne.Domain.Primitives;

namespace RadOne.App.Services;

/// <summary>
/// منبع واحد فارسی‌سازی اعداد و تاریخ برای کل UI. (ممیزی P1 — H5/H6)
/// تغییر قالب در آینده = تغییر همین فایل.
/// </summary>
public static class PersianFormat
{
    /// <summary>ارقام فارسی ۰۱۲۳۴۵۶۷۸۹</summary>
    private static readonly char[] Digits = ['۰', '۱', '۲', '۳', '۴', '۵', '۶', '۷', '۸', '۹'];

    /// <summary>آیا ارقام فارسی فعال‌اند (قابل تغییر در Settings).</summary>
    public static bool UsePersianDigits { get; set; } = true;

    /// <summary>تبدیل لاتین → فارسی (اگر فعال باشد).</summary>
    public static string ToDigits(string input)
    {
        if (!UsePersianDigits || string.IsNullOrEmpty(input))
            return input;

        var chars = input.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (chars[i] >= '0' && chars[i] <= '9')
                chars[i] = Digits[chars[i] - '0'];
        }
        return new string(chars);
    }

    /// <summary>عدد صحیح با جداکننده هزارگان و ارقام فارسی.</summary>
    public static string Number(long value) =>
        ToDigits(value.ToString("N0", CultureInfo.InvariantCulture));

    /// <summary>عدد اعشاری.</summary>
    public static string Number(decimal value) =>
        ToDigits(value.ToString("N0", CultureInfo.InvariantCulture));

    /// <summary>عدد بدون جداکننده.</summary>
    public static string Plain(long value) =>
        ToDigits(value.ToString(CultureInfo.InvariantCulture));

    /// <summary>تاریخ شمسی از SolarDate.</summary>
    public static string Date(SolarDate date) =>
        ToDigits(date.ToString()); // 1405/08/12

    /// <summary>تاریخ شمسی از DateTime میلادی (برای لاگ/بکاپ).</summary>
    public static string Date(DateTime dateTime)
    {
        var solar = SolarDate.FromGregorian(dateTime);
        return ToDigits(solar.ToString());
    }

    /// <summary>تاریخ + ساعت شمسی (برای لاگ ممیزی).</summary>
    public static string DateTime(DateTime dateTime)
    {
        var solar = SolarDate.FromGregorian(dateTime);
        return ToDigits($"{solar} {dateTime:HH:mm:ss}");
    }

    /// <summary>اعمال CultureInfo پیش‌فرض برای کل اپ (اعداد لاتین داخلی، نمایش فارسی).</summary>
    public static void ApplyCulture()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.NumberDecimalDigits = 0;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
    }
}
