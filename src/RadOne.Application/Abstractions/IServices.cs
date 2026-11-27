using RadOne.Application.DTOs;
using RadOne.Domain.Enums;

namespace RadOne.Application.Abstractions;

public interface ICompanyService
{
    Task<IReadOnlyList<CompanyDto>> ListAsync(CancellationToken ct = default);
    Task<CompanyDto?> GetAsync(long id, CancellationToken ct = default);
    Task<CompanyDto> CreateAsync(CreateCompanyRequest request, CancellationToken ct = default);
    Task<CompanyDto> UpdateAsync(UpdateCompanyRequest request, CancellationToken ct = default);
    Task DeactivateAsync(long id, CancellationToken ct = default);
}

public interface IFiscalYearService
{
    Task<IReadOnlyList<FiscalYearDto>> ListAsync(long companyId, CancellationToken ct = default);
    Task<FiscalYearDto?> GetActiveAsync(long companyId, CancellationToken ct = default);
    Task<FiscalYearDto> CreateAsync(CreateFiscalYearRequest request, CancellationToken ct = default);
    Task ActivateAsync(long fiscalYearId, long actorUserId, CancellationToken ct = default);
    Task CloseAsync(long fiscalYearId, long actorUserId, string? reason, CancellationToken ct = default);
    Task<IReadOnlyList<FiscalYearEventDto>> HistoryAsync(long fiscalYearId, CancellationToken ct = default);

    /// <summary>گام ۱+۲ بازگشایی — سال فعال موقتاً بسته، سال هدف باز می‌شود.</summary>
    Task<ReopenResultDto> BeginReopenAsync(long fiscalYearId, long actorUserId, string reason, CancellationToken ct = default);

    /// <summary>گام ۴+۵ — پایان اصلاحات.</summary>
    Task EndReopenAsync(long actorUserId, CancellationToken ct = default);
}

public record ReopenResultDto(
    long TempClosedFiscalYearId,
    long ReopenedFiscalYearId,
    IReadOnlyList<string> Steps);

public interface INumberingService
{
    Task<NumberingRuleDto?> GetActiveAsync(long companyId, CancellationToken ct = default);
    Task<NumberingRuleDto> ChangeAsync(long companyId, ChangeNumberingRequest request, long actorUserId, CancellationToken ct = default);
    Task<bool> IsLockedAsync(long companyId, CancellationToken ct = default);
}

public interface IAuthService
{
    Task<UserSessionDto> LoginAsync(LoginRequest request, CancellationToken ct = default);
}

public interface IFirstRunService
{
    Task<FirstRunStatus> GetStatusAsync(long? companyId, CancellationToken ct = default);
    Task MarkWizardCompletedAsync(long companyId, CancellationToken ct = default);
}

public interface IAccountService
{
    Task<IReadOnlyList<AccountDto>> TreeAsync(long companyId, CancellationToken ct = default);
    Task<AccountDto> CreateAsync(CreateAccountRequest request, CancellationToken ct = default);
    Task<AccountDto> UpdateAsync(UpdateAccountRequest request, CancellationToken ct = default);
    Task DeactivateAsync(long id, CancellationToken ct = default);
}

public interface IPartyService
{
    Task<IReadOnlyList<PartyDto>> ListAsync(long companyId, string? search = null, CancellationToken ct = default);
    Task<PartyDto> CreateAsync(CreatePartyRequest request, CancellationToken ct = default);
    Task<PartyDto> UpdateAsync(UpdatePartyRequest request, CancellationToken ct = default);
    Task SoftDeleteAsync(long id, CancellationToken ct = default);
}

public interface IVoucherService
{
    Task<VoucherDto> CreateAsync(CreateVoucherRequest request, CancellationToken ct = default);
    Task<VoucherDto?> GetAsync(long id, CancellationToken ct = default);
    Task<VoucherListResult> SearchAsync(VoucherFilter filter, CancellationToken ct = default);
    Task<VoucherDto> PostAsync(long id, long actorUserId, CancellationToken ct = default);
    Task<VoucherDto> UnpostAsync(long id, long actorUserId, CancellationToken ct = default);
    Task DeleteAsync(long id, CancellationToken ct = default);
    Task<IReadOnlyList<VoucherLinkDto>> LinksAsync(long voucherId, CancellationToken ct = default);
}

public interface IReconcileService
{
    Task<VoucherLinkDto> LinkAsync(long sourceId, long targetId, long actorUserId,
        VoucherLinkType type = VoucherLinkType.Match, string? note = null, CancellationToken ct = default);
    Task UnlinkAsync(long linkId, long actorUserId, CancellationToken ct = default);
}

public interface IAutoVoucherService
{
    Task<ClosingPreviewDto> BuildClosingPreviewAsync(long fiscalYearId, CancellationToken ct = default);
    Task<VoucherDto> CommitClosingAsync(long fiscalYearId, long actorUserId, CancellationToken ct = default);
    Task<OpeningPreviewDto> BuildOpeningPreviewAsync(long fiscalYearId, CancellationToken ct = default);
    Task<VoucherDto> CommitOpeningAsync(long fiscalYearId, long actorUserId, CancellationToken ct = default);
}

public interface IReportService
{
    Task<TrialBalanceReport> TrialBalanceAsync(ReportFilter filter, CancellationToken ct = default);
    Task<JournalReport> GeneralLedgerAsync(ReportFilter filter, CancellationToken ct = default);
    Task<AccountBalanceReport> AccountBalancesAsync(ReportFilter filter, CancellationToken ct = default);
    Task<CashFlowReport> CashFlowAsync(ReportFilter filter, CancellationToken ct = default);
}

public interface IAuditQueryService
{
    Task<AuditListResult> SearchAsync(AuditFilter filter, CancellationToken ct = default);
}

public interface IBackupService
{
    Task<BackupFileDto> BackupNowAsync(CreateBackupRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<BackupFileDto>> ListAsync(CancellationToken ct = default);
    Task RestoreAsync(long backupId, string confirmText, CancellationToken ct = default);
}

public interface IImportService
{
    Task<ImportPreviewResult> PreviewAsync(long companyId, string csvContent, CancellationToken ct = default);
    Task<ImportCommitResult> CommitAsync(CommitImportRequest request, CancellationToken ct = default);
}

public interface IPermissionService
{
    Task<bool> CanAsync(long userId, long companyId, string permissionCode, CancellationToken ct = default);
    Task<IReadOnlyList<string>> PermissionsForAsync(long userId, long? companyId, CancellationToken ct = default);
}

public interface IFinancialStatementService
{
    Task<ProfitLossReport> ProfitLossAsync(FinancialReportFilter filter, CancellationToken ct = default);
    Task<BalanceSheetReport> BalanceSheetAsync(FinancialReportFilter filter, CancellationToken ct = default);
}

public interface IDashboardService
{
    Task<DashboardDto> GetAsync(long companyId, long? fiscalYearId, CancellationToken ct = default);
}

public record DashboardDto(
    decimal TotalDebit,
    decimal TotalCredit,
    int VoucherCountThisMonth,
    int DraftCount,
    int AccountCount,
    int PartyCount,
    decimal RevenueThisYear,
    decimal ExpenseThisYear,
    decimal NetIncome,
    IReadOnlyList<RecentVoucherDto> RecentVouchers,
    string FiscalYearLabel,
    string FiscalYearStatus);

public record RecentVoucherDto(
    long Id,
    string VoucherNoText,
    string VoucherDate,
    string Kind,
    string State,
    decimal TotalDebit,
    string? Description);

public interface IApprovalService
{
    Task<IReadOnlyList<ApprovalLevelDto>> GetLevelsAsync(long companyId, CancellationToken ct = default);
    Task<ApprovalLevelDto> AddLevelAsync(CreateApprovalLevelRequest request, CancellationToken ct = default);
    Task RemoveLevelAsync(long levelId, CancellationToken ct = default);

    /// <summary>شروع گردش تأیید برای سند (قطعی یا در حال تأیید).</summary>
    Task<ApprovalFlowDto> StartFlowAsync(long voucherId, long actorUserId, CancellationToken ct = default);

    Task<ApprovalFlowDto?> GetFlowAsync(long voucherId, CancellationToken ct = default);
    Task<ApprovalFlowDto> ApproveAsync(ApprovalActionRequest request, CancellationToken ct = default);
    Task<ApprovalFlowDto> RejectAsync(ApprovalActionRequest request, string reason, CancellationToken ct = default);
}

public interface IInventoryService
{
    Task<IReadOnlyList<ProductDto>> ListProductsAsync(long companyId, CancellationToken ct = default);
    Task<ProductDto> CreateProductAsync(CreateProductRequest request, CancellationToken ct = default);
    Task<ProductDto> UpdateProductAsync(UpdateProductRequest request, CancellationToken ct = default);
    Task DeactivateProductAsync(long id, CancellationToken ct = default);

    Task<StockMoveDto> AddMoveAsync(CreateStockMoveRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<StockMoveDto>> ListMovesAsync(long companyId, long? productId = null, CancellationToken ct = default);
    Task<StockDashboardDto> DashboardAsync(long companyId, CancellationToken ct = default);
}
