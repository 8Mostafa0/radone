using RadOne.Domain.Enums;
using RadOne.Domain.Errors;
using RadOne.Domain.Primitives;

namespace RadOne.Domain.Entities;

public class Account : Entity
{
    public long CompanyId { get; private set; }
    public long? ParentId { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? NameEn { get; private set; }
    public AccountType AccountType { get; private set; }
    public AccountNature Nature { get; private set; }
    public bool IsLeaf { get; private set; } = true;
    public bool IsActive { get; private set; } = true;
    public int SortOrder { get; private set; }

    private Account() { }

    public static Account Create(
        long companyId,
        string code,
        string name,
        AccountType type,
        AccountNature nature,
        long? parentId = null,
        int sortOrder = 0)
    {
        if (companyId <= 0)
            throw new DomainException(ErrorCodes.CompanyNameRequired, "شرکت نامعتبر است.");
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException(ErrorCodes.AccountCodeRequired, "کد سرفصل الزامی است.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException(ErrorCodes.AccountNameRequired, "نام سرفصل الزامی است.");

        return new Account
        {
            CompanyId = companyId,
            ParentId = parentId,
            Code = code.Trim(),
            Name = name.Trim(),
            AccountType = type,
            Nature = nature,
            IsLeaf = parentId is null ? true : true,
            SortOrder = sortOrder
        };
    }

    public void AddChild()
    {
        IsLeaf = false;
    }

    public void UpdateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException(ErrorCodes.AccountNameRequired, "نام سرفصل الزامی است.");
        Name = name.Trim();
    }

    public void UpdateNameEn(string? nameEn) => NameEn = nameEn?.Trim();

    public void Deactivate(bool hasVouchers)
    {
        if (hasVouchers)
            throw new DomainException(ErrorCodes.AccountHasVouchers,
                "این حساب دارای سند است؛ غیرفعال کنید، حذف نکنید.");
        IsActive = false;
    }

    /// <summary>حساب‌های درآمد/هزینه برای اختتامیه.</summary>
    public bool IsProfitAndLoss =>
        AccountType is AccountType.Revenue or AccountType.Expense;

    /// <summary>حساب‌های دائمی برای افتتاحیه.</summary>
    public bool IsPermanent =>
        AccountType is AccountType.Asset or AccountType.Liability or AccountType.Equity;
}
