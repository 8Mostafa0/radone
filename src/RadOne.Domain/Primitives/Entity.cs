namespace RadOne.Domain.Primitives;

public abstract class Entity
{
    /// <summary>برای EF Core و تست‌ها قابل تنظیم است.</summary>
    public long Id { get; set; }

    public override bool Equals(object? obj)
    {
        if (obj is not Entity other)
            return false;
        if (ReferenceEquals(this, other))
            return true;
        if (GetType() != other.GetType())
            return false;
        // اشیاء ذخیره‌نشده (Id=0) فقط با مرجع برابرند
        if (Id == 0 || other.Id == 0)
            return false;
        return Id == other.Id;
    }

    public override int GetHashCode() => Id == 0 ? base.GetHashCode() : Id.GetHashCode();
}
