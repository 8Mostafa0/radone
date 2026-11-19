namespace RadOne.App.Services;

/// <summary>نگاشت سریع enum → فارسی (برای code-behind).</summary>
public static class PersianEnum
{
    public static string T(object? value) => value switch
    {
        Domain.Enums.AccountType.Asset => "دارایی",
        Domain.Enums.AccountType.Liability => "بدهی",
        Domain.Enums.AccountType.Equity => "حقوق صاحبان",
        Domain.Enums.AccountType.Revenue => "درآمد",
        Domain.Enums.AccountType.Expense => "هزینه",
        Domain.Enums.AccountType.Contra => "کسری",
        Domain.Enums.AccountNature.Debit => "بدهکار",
        Domain.Enums.AccountNature.Credit => "بستانکار",
        Domain.Enums.PartyType.Customer => "مشتری",
        Domain.Enums.PartyType.Supplier => "تأمین‌کننده",
        Domain.Enums.PartyType.Bank => "بانک",
        Domain.Enums.PartyType.Employee => "کارمند",
        Domain.Enums.PartyType.Tax => "مالیات",
        Domain.Enums.PartyType.Other => "سایر",
        Domain.Enums.VoucherKind.Normal => "عادی",
        Domain.Enums.VoucherKind.Opening => "افتتاحیه",
        Domain.Enums.VoucherKind.Closing => "اختتامیه",
        Domain.Enums.VoucherKind.Correction => "اصلاحی",
        Domain.Enums.VoucherState.Draft => "موقت",
        Domain.Enums.VoucherState.Posted => "قطعی",
        Domain.Enums.VoucherState.Reconciled => "منطبق",
        Domain.Enums.FiscalYearStatus.Future => "آینده",
        Domain.Enums.FiscalYearStatus.Active => "فعال",
        Domain.Enums.FiscalYearStatus.TemporarilyClosed => "موقتاً بسته",
        Domain.Enums.FiscalYearStatus.Closed => "بسته",
        Domain.Enums.FiscalYearStatus.Reopened => "بازشده",
        Domain.Enums.NumberingMode.PerYearFrom1 => "از ۱ هر سال",
        Domain.Enums.NumberingMode.Continuous => "پیوسته",
        Domain.Enums.NumberingMode.YearPrefix => "قالب سال",
        _ => value?.ToString() ?? ""
    };
}
