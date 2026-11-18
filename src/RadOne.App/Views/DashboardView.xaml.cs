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

            KpiDebit.Text = d.TotalDebit.ToString("N0");
            KpiCredit.Text = d.TotalCredit.ToString("N0");
            KpiMonth.Text = d.VoucherCountThisMonth.ToString("N0");
            KpiDraft.Text = d.DraftCount.ToString("N0");
            KpiRevenue.Text = d.RevenueThisYear.ToString("N0");
            KpiExpense.Text = d.ExpenseThisYear.ToString("N0");
            KpiNet.Text = d.NetIncome.ToString("N0");
            KpiNet.Foreground = d.NetIncome >= 0
                ? (System.Windows.Media.Brush)FindResource("Brush.Success")
                : (System.Windows.Media.Brush)FindResource("Brush.Danger");

            YearBadge.Text = $"سال {d.FiscalYearLabel} — {d.FiscalYearStatus}";

            StatAccounts.Text = $"سرفصل‌های فعال: {d.AccountCount}";
            StatParties.Text = $"طرف حساب‌ها: {d.PartyCount}";

            RecentGrid.ItemsSource = d.RecentVouchers;

            // نمودار نسبی
            var max = Math.Max(d.RevenueThisYear, Math.Max(d.ExpenseThisYear, 1));
            BarRevenue.Height = Math.Max(8, 60 * (double)(d.RevenueThisYear / max));
            BarExpense.Height = Math.Max(8, 60 * (double)(d.ExpenseThisYear / max));
            BarRevenueLabel.Text = $"درآمد {d.RevenueThisYear:N0}";
            BarExpenseLabel.Text = $"هزینه {d.ExpenseThisYear:N0}";
        }
        catch (Exception ex)
        {
            YearBadge.Text = ErrorTranslator.ToFarsi(ex);
        }
    }

    private void NewVoucher_Click(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is MainWindow main)
            main.NavigateTo("new-voucher");
    }
}
