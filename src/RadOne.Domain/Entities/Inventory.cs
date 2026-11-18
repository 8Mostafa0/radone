using RadOne.Domain.Primitives;

namespace RadOne.Domain.Entities;

/// <summary>کالا / انبار (فاز ۲).</summary>
public class Product : Entity
{
    public long CompanyId { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? Unit { get; private set; }          // «عدد»، «کیلوگرم»
    public decimal MinStock { get; private set; }      // حداقل موجودی برای هشدار
    public bool IsActive { get; private set; } = true;
    public long? IncomeAccountId { get; private set; }  // حساب درآمد فروش (اختیاری)
    public long? ExpenseAccountId { get; private set; } // حساب بهای تمام‌شده (اختیاری)
    public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;

    private Product() { }

    public static Product Create(
        long companyId, string code, string name,
        string? unit = null, decimal minStock = 0,
        long? incomeAccountId = null, long? expenseAccountId = null)
    {
        if (companyId <= 0)
            throw new DomainException(Errors.ErrorCodes.CompanyNameRequired, "شرکت نامعتبر است.");
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException(Errors.ErrorCodes.AccountCodeRequired, "کد کالا الزامی است.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException(Errors.ErrorCodes.AccountNameRequired, "نام کالا الزامی است.");
        if (minStock < 0)
            throw new DomainException(Errors.ErrorCodes.VoucherLineNegative,
                "حداقل موجودی نمی‌تواند منفی باشد.");

        return new Product
        {
            CompanyId = companyId,
            Code = code.Trim(),
            Name = name.Trim(),
            Unit = unit?.Trim(),
            MinStock = minStock,
            IncomeAccountId = incomeAccountId,
            ExpenseAccountId = expenseAccountId
        };
    }

    public void Update(string name, string? unit, decimal minStock,
        long? incomeAccountId, long? expenseAccountId)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException(Errors.ErrorCodes.AccountNameRequired, "نام کالا الزامی است.");
        Name = name.Trim();
        Unit = unit?.Trim();
        MinStock = minStock;
        IncomeAccountId = incomeAccountId;
        ExpenseAccountId = expenseAccountId;
    }

    public void Deactivate() => IsActive = false;
}

/// <summary>حرکت موجودی (رسید/حواله).</summary>
public enum StockMoveType
{
    In = 0,    // رسید (خرید / تولید)
    Out = 1,   // حواله (فروش / مصرف)
    Adjust = 2 // اصلاحی
}

public class StockMove : Entity
{
    public long CompanyId { get; private set; }
    public long ProductId { get; private set; }
    public StockMoveType MoveType { get; private set; }
    public decimal Quantity { get; private set; }   // همیشه مثبت
    public decimal UnitPrice { get; private set; }  // ریال
    public SolarDate MoveDate { get; private set; }
    public long? VoucherId { get; private set; }    // ارتباط با سند (اختیاری)
    public string? Description { get; private set; }
    public long CreatedBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;

    private StockMove() { }

    public static StockMove Create(
        long companyId, long productId, StockMoveType type,
        decimal quantity, decimal unitPrice, SolarDate date,
        long createdBy, long? voucherId = null, string? description = null)
    {
        if (quantity <= 0)
            throw new DomainException(Errors.ErrorCodes.VoucherLineNegative,
                "تعداد باید بزرگ‌تر از صفر باشد.");
        if (unitPrice < 0)
            throw new DomainException(Errors.ErrorCodes.VoucherLineNegative,
                "قیمت واحد نمی‌تواند منفی باشد.");

        return new StockMove
        {
            CompanyId = companyId,
            ProductId = productId,
            MoveType = type,
            Quantity = quantity,
            UnitPrice = unitPrice,
            MoveDate = date,
            CreatedBy = createdBy,
            VoucherId = voucherId,
            Description = description?.Trim()
        };
    }
}

/// <summary>محاسبه موجودی فعلی کالا.</summary>
public static class StockCalculator
{
    /// <summary>موجودی = ورودی − خروجی (Adjust می‌تواند منفی/مثبت باشد به عنوان اصلاح).</summary>
    public static decimal Balance(IEnumerable<StockMove> moves, long productId)
    {
        decimal bal = 0;
        foreach (var m in moves.Where(x => x.ProductId == productId))
        {
            bal += m.MoveType switch
            {
                StockMoveType.In => m.Quantity,
                StockMoveType.Out => -m.Quantity,
                StockMoveType.Adjust => m.Quantity, // Adjust مثبت = افزایش، منفی از طریق Quantity منفی مجاز نیست
                _ => 0
            };
        }
        return bal;
    }

    public static bool IsBelowMinimum(decimal balance, decimal minStock) =>
        balance < minStock;
}
