using System.Windows;
using System.Windows.Controls;
using RadOne.Application.Abstractions;
using RadOne.App.Services;

namespace RadOne.App.Views;

public partial class DashboardView : UserControl
{
    private readonly IDashboardService _dashboard;
    private readonly SessionContext _session;

    public DashboardView(IDashboardService dashboard, SessionContext session)
    {
        InitializeComponent();
        _dashboard = dashboard;
        _session = session;
        Loaded += async (_, _) => await SafeLoad.RunAsync(() => { }, LoadAsync, msg => { });
    }

    private async Task LoadAsync()
    {
        if (_session.Company is null)
        {
            YearBadge.Text = "شرکت فعال نیست";
            return;
        }

        try
        {
            var d = await _dashboard.GetAsync(_session.Company.Id, _session.ActiveFiscalYear?.Id);

            KpiDebit.Text = PersianFormat.Number(d.TotalDebit);
            KpiCredit.Text = PersianFormat.Number(d.TotalCredit);
            KpiMonth.Text = PersianFormat.Number(d.VoucherCountThisMonth);
            KpiDraft.Text = PersianFormat.Number(d.DraftCount);
            KpiRevenue.Text = PersianFormat.Number(d.RevenueThisYear);
            KpiExpense.Text = PersianFormat.Number(d.ExpenseThisYear);
            KpiNet.Text = PersianFormat.Number(d.NetIncome);
            KpiNet.Foreground = d.NetIncome >= 0
                ? (System.Windows.Media.Brush)FindResource("Brush.Success")
                : (System.Windows.Media.Brush)FindResource("Brush.Danger");

            YearBadge.Text = $"سال {d.FiscalYearLabel} — {d.FiscalYearStatus}";

            StatAccounts.Text = $"سرفصل‌های فعال: {d.AccountCount}";
            StatParties.Text = $"طرف حساب‌ها: {d.PartyCount}";

            RecentGrid.ItemsSource = d.RecentVouchers;

            // U17: نمودار — فقط وقتی داده هست نوار نشان بده
            var hasData = d.RevenueThisYear > 0 || d.ExpenseThisYear > 0;
            var max = Math.Max(d.RevenueThisYear, Math.Max(d.ExpenseThisYear, 1));
            if (hasData)
            {
                BarRevenue.Height = Math.Max(8, 60 * (double)(d.RevenueThisYear / max));
                BarExpense.Height = Math.Max(8, 60 * (double)(d.ExpenseThisYear / max));
            }
            else
            {
                BarRevenue.Height = 0;
                BarExpense.Height = 0;
            }
            BarRevenueLabel.Text = hasData
                ? $"درآمد {PersianFormat.Number(d.RevenueThisYear)}"
                : "درآمد: داده‌ای ثبت نشده";
            BarExpenseLabel.Text = hasData
                ? $"هزینه {PersianFormat.Number(d.ExpenseThisYear)}"
                : "هزینه: داده‌ای ثبت نشده";
        }
        catch (Exception ex)
        {
            YearBadge.Text = ErrorTranslator.ToFarsi(ex);
        }
    }

    private void RecentGrid_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (RecentGrid.SelectedItem is RadOne.Application.Abstractions.RecentVoucherDto dto)
        {
            if (Window.GetWindow(this) is MainWindow mw)
                mw.NavigateToVoucherDetail(dto.Id);
        }
    }

    private void DraftsCard_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (Window.GetWindow(this) is MainWindow mw)
            mw.NavigateTo("vouchers");
    }



    private void NewVoucher_Click(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is MainWindow main)
            main.NavigateTo("new-voucher");
    }
}
