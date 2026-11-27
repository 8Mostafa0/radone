namespace RadOne.Application.DTOs;

public record TrialBalanceRow(
    string AccountCode,
    string AccountName,
    string AccountType,
    string Nature,
    decimal TotalDebit,
    decimal TotalCredit,
    decimal BalanceDebit,   // مانده بدهکار (اگر >0)
    decimal BalanceCredit); // مانده بستانکار (اگر <0)

public record TrialBalanceReport(
    string CompanyName,
    string FiscalYearLabel,
    string FromDate,
    string ToDate,
    IReadOnlyList<TrialBalanceRow> Rows,
    decimal TotalDebit,
    decimal TotalCredit);

public record JournalRow(
    string Date,
    string VoucherNo,
    string Kind,
    string State,
    string LineDescription,
    string AccountCode,
    string AccountName,
    string? PartyName,
    decimal Debit,
    decimal Credit,
    string? VoucherDescription);

public record JournalReport(
    string CompanyName,
    string FiscalYearLabel,
    string FromDate,
    string ToDate,
    IReadOnlyList<JournalRow> Rows,
    decimal TotalDebit,
    decimal TotalCredit);

public record BalanceRow(
    string AccountCode,
    string AccountName,
    string AccountType,
    decimal OpeningDebit,
    decimal OpeningCredit,
    decimal PeriodDebit,
    decimal PeriodCredit,
    decimal ClosingDebit,
    decimal ClosingCredit);

public record AccountBalanceReport(
    string CompanyName,
    string FiscalYearLabel,
    string ToDate,
    IReadOnlyList<BalanceRow> Rows);

public record ReportFilter(
    long CompanyId,
    long FiscalYearId,
    string? FromDate = null,
    string? ToDate = null);

// ---- صورت جریان وجوه ----

public record CashFlowLine(
    string AccountCode,
    string AccountName,
    decimal Inflow,   // ورودی (بدهکار در حساب دارایی/نقدی)
    decimal Outflow); // خروجی (بستانکار)

public record CashFlowReport(
    string CompanyName,
    string FiscalYearLabel,
    string FromDate,
    string ToDate,
    IReadOnlyList<CashFlowLine> Inflows,
    IReadOnlyList<CashFlowLine> Outflows,
    decimal TotalInflow,
    decimal TotalOutflow,
    decimal NetCashFlow);