using RadOne.Domain.Enums;

namespace RadOne.Application.DTOs;

public record VoucherLineDto(
    long Id,
    int LineNo,
    long AccountId,
    string AccountCode,
    string AccountName,
    long? PartyId,
    string? PartyName,
    decimal Debit,
    decimal Credit,
    string? Description);

public record VoucherDto(
    long Id,
    long CompanyId,
    long FiscalYearId,
    long VoucherNo,
    string VoucherNoText,
    string VoucherDate,
    VoucherKind Kind,
    VoucherState State,
    string? Description,
    decimal TotalDebit,
    decimal TotalCredit,
    long? ReferenceVoucherId,
    string Origin,
    string CreatedByName,
    string? PostedByName,
    DateTimeOffset? PostedAt,
    DateTimeOffset CreatedAt,
    IReadOnlyList<VoucherLineDto> Lines);

public record VoucherLineInput(
    long AccountId,
    decimal Debit,
    decimal Credit,
    long? PartyId = null,
    string? Description = null);

public record CreateVoucherRequest(
    long CompanyId,
    long FiscalYearId,
    string VoucherDate,          // شمسی YYYY/MM/DD
    VoucherKind Kind,
    string? Description,
    long CreatedBy,
    IReadOnlyList<VoucherLineInput> Lines,
    long? ReferenceVoucherId = null,
    string Origin = "Manual");

public record VoucherFilter(
    long CompanyId,
    long? FiscalYearId = null,
    string? FromDate = null,
    string? ToDate = null,
    VoucherState? State = null,
    VoucherKind? Kind = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 50);

public record VoucherListResult(
    IReadOnlyList<VoucherDto> Items,
    int TotalCount);

public record VoucherLinkDto(
    long Id,
    long SourceVoucherId,
    long TargetVoucherId,
    string TargetVoucherNo,
    VoucherLinkType LinkType,
    string? Note,
    DateTimeOffset CreatedAt);

public record ClosingPreviewDto(
    long FiscalYearId,
    string FiscalYearLabel,
    IReadOnlyList<PreviewLineDto> Lines,
    decimal TotalDebit,
    decimal TotalCredit);

public record OpeningPreviewDto(
    long FiscalYearId,
    string FiscalYearLabel,
    long? ReferenceClosingVoucherId,
    IReadOnlyList<PreviewLineDto> Lines);

public record PreviewLineDto(
    long AccountId,
    string AccountCode,
    string AccountName,
    decimal Debit,
    decimal Credit,
    decimal? OpeningBalance);
