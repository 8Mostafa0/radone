using RadOne.Domain.Primitives;

namespace RadOne.Infrastructure.Converters;

using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

/// <summary>تبدیل Money ↔ decimal برای PostgreSQL NUMERIC.</summary>
public sealed class MoneyConverter : ValueConverter<Money, decimal>
{
    public MoneyConverter()
        : base(
            v => v.Value,
            v => new Money(v))
    {
    }
}

/// <summary>تبدیل SolarDate ↔ int (YYYYMMDD) برای ایندکس و مرتب‌سازی صحیح شمسی.</summary>
public sealed class SolarDateToIntConverter : ValueConverter<SolarDate, int>
{
    public SolarDateToIntConverter()
        : base(
            d => d.Year * 10000 + d.Month * 100 + d.Day,
            v => new SolarDate(v / 10000, (v / 100) % 100, v % 100))
    {
    }
}
