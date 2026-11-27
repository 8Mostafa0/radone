using RadOne.Domain.Enums;

namespace RadOne.Application.DTOs;

public record CompanyDto(
    long Id,
    string Code,
    string Name,
    string? LegalName,
    string? EconomicCode,
    string? Address,
    string? Phone,
    bool IsActive);

public record CreateCompanyRequest(
    string Code,
    string Name,
    string? LegalName = null,
    string? EconomicCode = null,
    string? Address = null,
    string? Phone = null);

public record UpdateCompanyRequest(
    long Id,
    string Name,
    string? LegalName,
    string? EconomicCode,
    string? Address,
    string? Phone);

public record FiscalYearDto(
    long Id,
    long CompanyId,
    string Label,
    string StartDate,
    string EndDate,
    FiscalYearStatus Status,
    bool AllowsVoucherEntry);

public record FiscalYearEventDto(
    string FromStatus,
    string ToStatus,
    string ActorName,
    string? Reason,
    DateTimeOffset OccurredAt);

public record CreateFiscalYearRequest(
    long CompanyId,
    string Label,
    int StartYear, int StartMonth, int StartDay,
    int EndYear, int EndMonth, int EndDay);

public record NumberingRuleDto(
    long Id,
    long CompanyId,
    NumberingMode Mode,
    int Padding,
    string? PrefixFormat,
    bool IsActive,
    bool IsLocked,
    string EffectiveFrom,
    string? ChangeReason);

public record ChangeNumberingRequest(
    NumberingMode Mode,
    int Padding,
    string? PrefixFormat,
    string? Reason,
    bool ActorIsManager);

public record LoginRequest(string Username, string Password);

public record UserSessionDto(
    long UserId,
    string Username,
    string DisplayName,
    bool IsSystemAdmin,
    string? RoleCode = null);

public record FirstRunStatus(
    bool NeedsCompany,
    bool NeedsActiveFiscalYear,
    bool NeedsFirstVoucher,
    bool IsFirstRun)
{
    public static FirstRunStatus Complete => new(false, false, false, false);
}
