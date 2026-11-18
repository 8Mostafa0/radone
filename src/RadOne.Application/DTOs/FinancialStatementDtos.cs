namespace RadOne.Application.DTOs;

// ---- صورت سود و زیان ----

public record ProfitLossLine(
    string AccountCode,
    string AccountName,
    decimal Amount); // مثبت = درآمد، منفی = هزینه (برای نمایش جدا می‌شود)

public record ProfitLossReport(
    string CompanyName,
    string FiscalYearLabel,
    string FromDate,
    string ToDate,
    IReadOnlyList<ProfitLossLine> Revenues,
    IReadOnlyList<ProfitLossLine> Expenses,
    decimal TotalRevenue,
    decimal TotalExpense,
    decimal NetIncome); // درآمد − هزینه

// ---- ترازنامه ----

public record BalanceSheetLine(
    string AccountCode,
    string AccountName,
    decimal Amount); // همیشه مثبت؛ طرف مشخص می‌شود

public record BalanceSheetReport(
    string CompanyName,
    string FiscalYearLabel,
    string AsOfDate,
    IReadOnlyList<BalanceSheetLine> Assets,
    IReadOnlyList<BalanceSheetLine> Liabilities,
    IReadOnlyList<BalanceSheetLine> Equity,
    decimal TotalAssets,
    decimal TotalLiabilities,
    decimal TotalEquity,
    bool IsBalanced); // دارایی = بدهی + حقوق صاحبان

public record FinancialReportFilter(
    long CompanyId,
    long FiscalYearId,
    string? FromDate = null,
    string? ToDate = null);
