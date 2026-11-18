using RadOne.Domain.Enums;
using RadOne.Domain.Errors;
using RadOne.Domain.Primitives;

namespace RadOne.Domain.Entities;

public class Party : Entity
{
    public long CompanyId { get; private set; }
    public string? Code { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public PartyType PartyType { get; private set; } = PartyType.Other;
    public string? EconomicCode { get; private set; }
    public string? Phone { get; private set; }
    public string? Address { get; private set; }
    public long? DefaultAccountId { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTimeOffset? DeletedAt { get; private set; }

    private Party() { }

    public static Party Create(
        long companyId,
        string name,
        PartyType type = PartyType.Other,
        string? code = null,
        string? economicCode = null,
        string? phone = null,
        string? address = null,
        long? defaultAccountId = null)
    {
        if (companyId <= 0)
            throw new DomainException(ErrorCodes.CompanyNameRequired, "شرکت نامعتبر است.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException(ErrorCodes.PartyNameRequired, "نام طرف حساب الزامی است.");

        return new Party
        {
            CompanyId = companyId,
            Name = name.Trim(),
            PartyType = type,
            Code = code?.Trim(),
            EconomicCode = economicCode?.Trim(),
            Phone = phone?.Trim(),
            Address = address?.Trim(),
            DefaultAccountId = defaultAccountId
        };
    }

    public void Update(string name, PartyType type, string? economicCode, string? phone, string? address, long? defaultAccountId)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException(ErrorCodes.PartyNameRequired, "نام طرف حساب الزامی است.");
        Name = name.Trim();
        PartyType = type;
        EconomicCode = economicCode?.Trim();
        Phone = phone?.Trim();
        Address = address?.Trim();
        DefaultAccountId = defaultAccountId;
    }

    public void SoftDelete()
    {
        DeletedAt = DateTimeOffset.UtcNow;
        IsActive = false;
    }
}
