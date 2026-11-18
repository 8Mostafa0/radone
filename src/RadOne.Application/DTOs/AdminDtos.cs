namespace RadOne.Application.DTOs;

public record AuditLogDto(
    long Id,
    string OccurredAtLocal,
    string? ActorName,
    string EventCode,
    string EntityType,
    long? EntityId,
    long? CompanyId,
    string? BeforeJson,
    string? AfterJson);

public record AuditFilter(
    long? CompanyId = null,
    string? EventCode = null,
    string? ActorSearch = null,
    string? FromDate = null,
    string? ToDate = null,
    int Page = 1,
    int PageSize = 50);

public record AuditListResult(
    IReadOnlyList<AuditLogDto> Items,
    int TotalCount);

// ---- Backup ----

public record BackupFileDto(
    long Id,
    string FileName,
    string FilePath,
    long FileSize,
    string TakenAtLocal,
    string? Note);

public record CreateBackupRequest(long CompanyId, string? Note);

// ---- Import ----

public record ImportRowError(int RowNumber, string Field, string Message);

public record ImportPreviewResult(
    int TotalRows,
    int ValidRows,
    int InvalidRows,
    IReadOnlyList<ImportRowError> Errors,
    IReadOnlyList<ImportVoucherDraft> ValidDrafts);

public record ImportVoucherDraft(
    string Date,
    string? Description,
    string DebitAccountCode,
    string CreditAccountCode,
    decimal Amount,
    string? PartyCode);

public record CommitImportRequest(
    long CompanyId,
    long FiscalYearId,
    long ActorUserId,
    IReadOnlyList<ImportVoucherDraft> Rows);

public record ImportCommitResult(
    int CreatedCount,
    IReadOnlyList<string> VoucherNumbers);
