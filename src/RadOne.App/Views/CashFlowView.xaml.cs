using System.Windows;
using System.Windows.Controls;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.App.Services;

namespace RadOne.App.Views;

public partial class CashFlowView : UserControl
{
    private readonly IReportService _reports;
    private readonly SessionContext _session;

    public CashFlowView(IReportService reports, SessionContext session)
    {
        InitializeComponent();
        _reports = reports;
        _session = session;
        Loaded += async (_, _) => await SafeLoad.RunAsync(() => { }, RunAsync, msg => SummaryLeft.Text = msg);
    }

    private async Task RunAsync()
    {
        if (_session.Company is null || _session.ActiveFiscalYear is null)
        {
            SummaryLeft.Text = "شرکت یا سال فعال نیست.";
            return;
        }

        var filter = new ReportFilter(
            _session.Company.Id,
            _session.ActiveFiscalYear.Id,
            string.IsNullOrWhiteSpace(FromBox.Text) ? null : FromBox.Text.Trim(),
            string.IsNullOrWhiteSpace(ToBox.Text) ? null : ToBox.Text.Trim());

        var r = await _reports.CashFlowAsync(filter);

        InGrid.ItemsSource = r.Inflows;
        OutGrid.ItemsSource = r.Outflows;

        SummaryLeft.Text = $"جریان وجوه — {r.FiscalYearLabel} | {r.FromDate} تا {r.ToDate}";
        SummaryRight.Text =
            $"ورودی: {PersianFormat.Number(r.TotalInflow)} | خروجی: {PersianFormat.Number(r.TotalOutflow)} | خالص: {PersianFormat.Number(r.NetCashFlow)}";
    }

    private async void Run_Click(object sender, RoutedEventArgs e) => await RunAsync();
}
