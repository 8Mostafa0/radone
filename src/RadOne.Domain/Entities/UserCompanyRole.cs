using RadOne.Domain.Errors;
using RadOne.Domain.Primitives;

namespace RadOne.Domain.Entities;

/// <summary>نقش کاربر در یک شرکت (NULL company = سراسری).</summary>
public class UserCompanyRole : Entity
{
    public long UserId { get; private set; }
    public long? CompanyId { get; private set; }
    public string RoleCode { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;

    private UserCompanyRole() { }

    public static UserCompanyRole Create(long userId, long? companyId, string roleCode)
    {
        if (userId <= 0)
            throw new DomainException(ErrorCodes.NotAuthorized, "کاربر نامعتبر است.");
        if (string.IsNullOrWhiteSpace(roleCode))
            throw new DomainException(ErrorCodes.NotAuthorized, "نقش الزامی است.");

        return new UserCompanyRole
        {
            UserId = userId,
            CompanyId = companyId,
            RoleCode = roleCode.Trim().ToUpperInvariant()
        };
    }

    public bool IsManager =>
        RoleCode is "SYSTEM_ADMIN" or "COMPANY_MANAGER";

    public bool IsAccountant =>
        RoleCode is "SYSTEM_ADMIN" or "COMPANY_MANAGER" or "ACCOUNTANT";

    public bool CanEditVoucher =>
        RoleCode is "SYSTEM_ADMIN" or "COMPANY_MANAGER" or "ACCOUNTANT" or "ENTRY_USER";
}
