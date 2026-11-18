using RadOne.Domain.Primitives;

namespace RadOne.Domain.Entities;

public class Company : Entity
{
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? LegalName { get; private set; }
    public string? EconomicCode { get; private set; }
    public string? Address { get; private set; }
    public string? Phone { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; private set; } = DateTimeOffset.UtcNow;

    private Company() { }

    public static Company Create(string code, string name, string? legalName = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException(Errors.ErrorCodes.CompanyCodeRequired, "کد شرکت الزامی است.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException(Errors.ErrorCodes.CompanyNameRequired, "نام شرکت الزامی است.");

        return new Company
        {
            Code = code.Trim(),
            Name = name.Trim(),
            LegalName = legalName?.Trim()
        };
    }

    public void Update(string name, string? legalName, string? economicCode, string? address, string? phone)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException(Errors.ErrorCodes.CompanyNameRequired, "نام شرکت الزامی است.");

        Name = name.Trim();
        LegalName = legalName?.Trim();
        EconomicCode = economicCode?.Trim();
        Address = address?.Trim();
        Phone = phone?.Trim();
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void Deactivate()
    {
        IsActive = false;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}
