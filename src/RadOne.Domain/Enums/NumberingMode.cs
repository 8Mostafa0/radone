namespace RadOne.Domain.Enums;

public enum NumberingMode
{
    /// <summary>شروع از ۱ در هر سال مالی</summary>
    PerYearFrom1 = 0,

    /// <summary>شماره پیوسته بین سال‌ها</summary>
    Continuous = 1,

    /// <summary>قالب ۱۴۰۳-۰۰۰۰۰۱</summary>
    YearPrefix = 2
}
