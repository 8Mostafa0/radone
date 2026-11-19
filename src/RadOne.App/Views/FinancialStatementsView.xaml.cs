using System.Data;
using System.Windows;
using System.Windows.Controls;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.App.Services;

namespace RadOne.App.Views;

public partial class FinancialStatementsView : UserControl
{
    private readonly IFinancialStatementService _service;
    private readonly SessionContext _session;
    private int _mode; // 0=PL 1=BS
    private DataTable _table = new();

    public FinancialStatementsView(IFinancialStatementService service, SessionContext session)
    {
        InitializeComponent();
        _service = service;
        _session = session;
        Loaded += async (_, _) => await SafeLoad.RunAsync(() => { }, RunAsync, msg => { });
    }

    private void TabPL_Click(object sender, RoutedEventArgs e) => Switch(0);
    private void TabBS_Click(object sender, RoutedEventArgs e) => Switch(1);

    private void Switch(int mode)
    {
        _mode = mode;
        TabPL.Style = mode == 0 ? (Style)FindResource("Button.Primary") : (Style)FindResource("Button.Ghost");
        TabBS.Style = mode == 1 ? (Style)FindResource("Button.Primary") : (Style)FindResource("Button.Ghost");
        _ = RunAsync();
    }

    private FinancialReportFilter BuildFilter()
    {
        if (_session.Company is null || _session.ActiveFiscalYear is null)
            throw new InvalidOperationException("شرکت یا سال فعال نیست.");
        return new FinancialReportFilter(
            _session.Company.Id,
            _session.ActiveFiscalYear.Id,
            string.IsNullOrWhiteSpace(FromBox.Text) ? null : FromBox.Text.Trim(),
            string.IsNullOrWhiteSpace(ToBox.Text) ? null : ToBox.Text.Trim());
    }

    private async void Run_Click(object sender, RoutedEventArgs e) => await RunAsync();

    private async Task RunAsync()
    {
        try
        {
            var filter = BuildFilter();
            if (_mode == 0)
                await LoadProfitLossAsync(filter);
            else
                await LoadBalanceSheetAsync(filter);
        }
        catch (Exception ex)
        {
            SummaryLeft.Text = ErrorTranslator.ToFarsi(ex);
        }
    }

    private async Task LoadProfitLossAsync(FinancialReportFilter filter)
    {
        var r = await _service.ProfitLossAsync(filter);
        _table = new DataTable();
        _table.Columns.Add("کد", typeof(string));
        _table.Columns.Add("عنوان", typeof(string));
        _table.Columns.Add("مبلغ", typeof(decimal));

        _table.Rows.Add("", "درآمدها", (decimal)0);
        foreach (var x in r.Revenues)
            _table.Rows.Add(x.AccountCode, x.AccountName, x.Amount);
        _table.Rows.Add("", "جمع درآمدها", r.TotalRevenue);

        _table.Rows.Add("", "", (decimal)0);
        _table.Rows.Add("", "هزینه‌ها", (decimal)0);
        foreach (var x in r.Expenses)
            _table.Rows.Add(x.AccountCode, x.AccountName, x.Amount);
        _table.Rows.Add("", "جمع هزینه‌ها", r.TotalExpense);

        _table.Rows.Add("", "", (decimal)0);
        var netLabel = r.NetIncome >= 0 ? "سود خالص" : "زیان خالص";
        _table.Rows.Add("", netLabel, Math.Abs(r.NetIncome));

        Grid.ItemsSource = _table.DefaultView;
        SummaryLeft.Text = $"صورت سود و زیان — {r.FiscalYearLabel} | {r.FromDate} تا {r.ToDate}";
        SummaryRight.Text = r.NetIncome >= 0
            ? $"سود: {PersianFormat.Number(r.NetIncome)} ریال"
            : $"زیان: {PersianFormat.Number(Math.Abs(r.NetIncome))} ریال";
    }

    private async Task LoadBalanceSheetAsync(FinancialReportFilter filter)
    {
        var r = await _service.BalanceSheetAsync(filter);
        _table = new DataTable();
        _table.Columns.Add("کد", typeof(string));
        _table.Columns.Add("عنوان", typeof(string));
        _table.Columns.Add("مبلغ", typeof(decimal));

        _table.Rows.Add("", "دارایی‌ها", (decimal)0);
        foreach (var x in r.Assets)
            _table.Rows.Add(x.AccountCode, x.AccountName, x.Amount);
        _table.Rows.Add("", "جمع دارایی‌ها", r.TotalAssets);

        _table.Rows.Add("", "", (decimal)0);
        _table.Rows.Add("", "بدهی‌ها", (decimal)0);
        foreach (var x in r.Liabilities)
            _table.Rows.Add(x.AccountCode, x.AccountName, x.Amount);
        _table.Rows.Add("", "جمع بدهی‌ها", r.TotalLiabilities);

        _table.Rows.Add("", "", (decimal)0);
        _table.Rows.Add("", "حقوق صاحبان سرمایه", (decimal)0);
        foreach (var x in r.Equity)
            _table.Rows.Add(x.AccountCode, x.AccountName, x.Amount);
        _table.Rows.Add("", "جمع حقوق صاحبان", r.TotalEquity);
        _table.Rows.Add("", "جمع بدهی و حقوق صاحبان", r.TotalLiabilities + r.TotalEquity);

        Grid.ItemsSource = _table.DefaultView;
        SummaryLeft.Text = $"ترازنامه — {r.FiscalYearLabel} تا {r.AsOfDate}";
        SummaryRight.Text = r.IsBalanced
            ? "✓ ترازنامه متوازن است"
            : $"✗ اختلاف: {PersianFormat.Number(Math.Abs(r.TotalAssets - r.TotalLiabilities - r.TotalEquity))} ریال";
        SummaryRight.Foreground = r.IsBalanced
            ? (System.Windows.Media.Brush)FindResource("Brush.Success")
            : (System.Windows.Media.Brush)FindResource("Brush.Danger");
    }
}
