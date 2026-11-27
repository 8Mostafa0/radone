using RadOne.Application.DTOs;

namespace RadOne.App.Services;

/// <summary>وضعیت نشست کاربر/شرکت/سال فعال در حافظه اپ.</summary>
public sealed class SessionContext
{
    public UserSessionDto? User { get; private set; }
    public CompanyDto? Company { get; private set; }
    public FiscalYearDto? ActiveFiscalYear { get; private set; }

    public bool IsAuthenticated => User is not null;
    public bool HasCompany => Company is not null;
    public bool HasActiveYear => ActiveFiscalYear is not null;

    public event EventHandler? Changed;

    public void SetUser(UserSessionDto? user)
    {
        User = user;
        if (user is null)
        {
            Company = null;
            ActiveFiscalYear = null;
        }
        RaiseChanged();
    }

    public void SetCompany(CompanyDto? company)
    {
        Company = company;
        ActiveFiscalYear = null;
        RaiseChanged();
    }

    public void SetActiveFiscalYear(FiscalYearDto? fy)
    {
        ActiveFiscalYear = fy;
        RaiseChanged();
    }

    public long? UserId => User?.UserId;
    public bool IsManager => User?.IsSystemAdmin == true ||
        User?.RoleCode is "SYSTEM_ADMIN" or "COMPANY_MANAGER";

    public bool IsAccountant => IsManager || User?.RoleCode is "ACCOUNTANT";

    public string? RoleCode => User?.RoleCode ?? (User?.IsSystemAdmin == true ? "SYSTEM_ADMIN" : null);

    private void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
