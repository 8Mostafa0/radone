using System.Globalization;
using System.Windows.Data;
using RadOne.Domain.Enums;

namespace RadOne.App.Services;

/// <summary>تبدیل enum به برچسب فارسی برای نمایش در UI (P1-3).</summary>
public sealed class PersianEnumConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is null) return "";
        return value switch
        {
            AccountType.Asset => "دارایی",
            AccountType.Liability => "بدهی",
            AccountType.Equity => "حقوق صاحبان",
            AccountType.Revenue => "درآمد",
            AccountType.Expense => "هزینه",
            AccountType.Contra => "کسری",
            AccountNature.Debit => "بدهکار",
            AccountNature.Credit => "بستانکار",
            PartyType.Customer => "مشتری",
            PartyType.Supplier => "تأمین‌کننده",
            PartyType.Bank => "بانک",
            PartyType.Employee => "کارمند",
            PartyType.Tax => "مالیات",
            PartyType.Other => "سایر",
            VoucherKind.Normal => "عادی",
            VoucherKind.Opening => "افتتاحیه",
            VoucherKind.Closing => "اختتامیه",
            VoucherKind.Correction => "اصلاحی",
            VoucherState.Draft => "موقت",
            VoucherState.Posted => "قطعی",
            VoucherState.Reconciled => "منطبق",
            FiscalYearStatus.Future => "آینده",
            FiscalYearStatus.Active => "فعال",
            FiscalYearStatus.TemporarilyClosed => "موقتاً بسته",
            FiscalYearStatus.Closed => "بسته",
            FiscalYearStatus.Reopened => "بازشده",
            NumberingMode.PerYearFrom1 => "از ۱ هر سال",
            NumberingMode.Continuous => "پیوسته",
            NumberingMode.YearPrefix => "قالب سال",
            _ => value.ToString()
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
