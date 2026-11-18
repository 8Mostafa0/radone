namespace RadOne.Domain.Primitives;

/// <summary>مبالغ به ریال — بدون اعشار کسری در نسخه ۱.</summary>
public readonly record struct Money : IComparable<Money>
{
    public decimal Value { get; }

    public Money(decimal value)
    {
        if (value != decimal.Truncate(value))
            throw new DomainException("MONEY_INVALID", "مبلغ نمی‌تواند اعشار داشته باشد.");
        Value = value;
    }

    public static Money Zero => new(0);

    public bool IsZero => Value == 0;

    public static Money operator +(Money a, Money b) => new(a.Value + b.Value);
    public static Money operator -(Money a, Money b) => new(a.Value - b.Value);
    public static Money operator *(Money a, decimal m) => new(a.Value * m);
    public static bool operator >(Money a, Money b) => a.Value > b.Value;
    public static bool operator <(Money a, Money b) => a.Value < b.Value;
    public static bool operator >=(Money a, Money b) => a.Value >= b.Value;
    public static bool operator <=(Money a, Money b) => a.Value <= b.Value;

    public int CompareTo(Money other) => Value.CompareTo(other.Value);

    public override string ToString() => Value.ToString("N0");
}
