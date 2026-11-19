using System.Data;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.App.Services;

namespace RadOne.App.Views;

public partial class ReportsView : UserControl
{
    private readonly IReportService _reports;
    private readonly SessionContext _session;
    private int _mode; // 0=trial 1=journal 2=balance
    private DataTable _table = new();

    public ReportsView(IReportService reports, SessionContext session)
    {
        InitializeComponent();
        _reports = reports;
        _session = session;
        Loaded += async (_, _) => await SafeLoad.RunAsync(() => { }, RunAsync, msg => StatusText.Text = msg);
    }

    private void TabTrial_Click(object sender, RoutedEventArgs e) => Switch(0);
    private void TabJournal_Click(object sender, RoutedEventArgs e) => Switch(1);
    private void TabBalance_Click(object sender, RoutedEventArgs e) => Switch(2);

    private void Switch(int mode)
    {
        _mode = mode;
        TabTrial.Style = mode == 0 ? (Style)FindResource("Button.Primary") : (Style)FindResource("Button.Ghost");
        TabJournal.Style = mode == 1 ? (Style)FindResource("Button.Primary") : (Style)FindResource("Button.Ghost");
        TabBalance.Style = mode == 2 ? (Style)FindResource("Button.Primary") : (Style)FindResource("Button.Ghost");
        _ = RunAsync();
    }

    private ReportFilter BuildFilter()
    {
        if (_session.Company is null || _session.ActiveFiscalYear is null)
            throw new InvalidOperationException("شرکت یا سال فعال نیست.");

        return new ReportFilter(
            _session.Company.Id,
            _session.ActiveFiscalYear.Id,
            string.IsNullOrWhiteSpace(FromBox.Text) ? null : FromBox.Text.Trim(),
            string.IsNullOrWhiteSpace(ToBox.Text) ? null : ToBox.Text.Trim());
    }

    private async void Run_Click(object sender, RoutedEventArgs e) => await RunAsync();

    private async Task RunAsync()
    {
        StatusText.Text = "";
        try
        {
            var filter = BuildFilter();
            switch (_mode)
            {
                case 0: await LoadTrialAsync(filter); break;
                case 1: await LoadJournalAsync(filter); break;
                case 2: await LoadBalanceAsync(filter); break;
            }
        }
        catch (Exception ex)
        {
            StatusText.Text = ErrorTranslator.ToFarsi(ex);
        }
    }

    private async Task LoadTrialAsync(ReportFilter filter)
    {
        var r = await _reports.TrialBalanceAsync(filter);
        _table = new DataTable();
        _table.Columns.Add("کد", typeof(string));
        _table.Columns.Add("نام حساب", typeof(string));
        _table.Columns.Add("نوع", typeof(string));
        _table.Columns.Add("ماهیت", typeof(string));
        _table.Columns.Add("بدهکار", typeof(decimal));
        _table.Columns.Add("بستانکار", typeof(decimal));
        _table.Columns.Add("مانده بدهکار", typeof(decimal));
        _table.Columns.Add("مانده بستانکار", typeof(decimal));

        foreach (var row in r.Rows)
            _table.Rows.Add(row.AccountCode, row.AccountName, row.AccountType, row.Nature,
                row.TotalDebit, row.TotalCredit, row.BalanceDebit, row.BalanceCredit);

        // ردیف جمع
        _table.Rows.Add("—", "جمع کل", "", "",
            r.TotalDebit, r.TotalCredit,
            r.Rows.Sum(x => x.BalanceDebit), r.Rows.Sum(x => x.BalanceCredit));

        ReportGrid.ItemsSource = _table.DefaultView;
        SummaryLeft.Text = $"تراز آزمایشی — {r.FiscalYearLabel} | {r.FromDate} تا {r.ToDate}";
        SummaryRight.Text = $"جمع بدهکار: {PersianFormat.Number(r.TotalDebit)}  |  جمع بستانکار: {PersianFormat.Number(r.TotalCredit)}";
        StatusText.Text = $"{r.Rows.Count} حساب";
    }

    private async Task LoadJournalAsync(ReportFilter filter)
    {
        var r = await _reports.GeneralLedgerAsync(filter);
        _table = new DataTable();
        _table.Columns.Add("تاریخ", typeof(string));
        _table.Columns.Add("شماره", typeof(string));
        _table.Columns.Add("نوع", typeof(string));
        _table.Columns.Add("حساب", typeof(string));
        _table.Columns.Add("طرف", typeof(string));
        _table.Columns.Add("شرح", typeof(string));
        _table.Columns.Add("بدهکار", typeof(decimal));
        _table.Columns.Add("بستانکار", typeof(decimal));

        foreach (var row in r.Rows)
            _table.Rows.Add(row.Date, row.VoucherNo, row.Kind,
                $"{row.AccountCode} {row.AccountName}",
                row.PartyName ?? "",
                row.LineDescription,
                row.Debit, row.Credit);

        _table.Rows.Add("", "—", "", "", "", "جمع کل",
            r.TotalDebit, r.TotalCredit);

        ReportGrid.ItemsSource = _table.DefaultView;
        SummaryLeft.Text = $"دفتر روزنامه — {r.FiscalYearLabel} | {r.FromDate} تا {r.ToDate}";
        SummaryRight.Text = $"جمع بدهکار: {PersianFormat.Number(r.TotalDebit)}  |  جمع بستانکار: {PersianFormat.Number(r.TotalCredit)}";
        StatusText.Text = $"{r.Rows.Count} ردیف";
    }

    private async Task LoadBalanceAsync(ReportFilter filter)
    {
        var r = await _reports.AccountBalancesAsync(filter);
        _table = new DataTable();
        _table.Columns.Add("کد", typeof(string));
        _table.Columns.Add("نام حساب", typeof(string));
        _table.Columns.Add("نوع", typeof(string));
        _table.Columns.Add("ابتدای بدهکار", typeof(decimal));
        _table.Columns.Add("ابتدای بستانکار", typeof(decimal));
        _table.Columns.Add("حرکت بدهکار", typeof(decimal));
        _table.Columns.Add("حرکت بستانکار", typeof(decimal));
        _table.Columns.Add("پایان بدهکار", typeof(decimal));
        _table.Columns.Add("پایان بستانکار", typeof(decimal));

        foreach (var row in r.Rows)
            _table.Rows.Add(row.AccountCode, row.AccountName, row.AccountType,
                row.OpeningDebit, row.OpeningCredit,
                row.PeriodDebit, row.PeriodCredit,
                row.ClosingDebit, row.ClosingCredit);

        ReportGrid.ItemsSource = _table.DefaultView;
        SummaryLeft.Text = $"مانده حساب‌ها — {r.FiscalYearLabel} تا {r.ToDate}";
        SummaryRight.Text = $"{r.Rows.Count} حساب با مانده/حرکت";
        StatusText.Text = $"{r.Rows.Count} حساب";
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        if (_table.Rows.Count == 0)
        {
            StatusText.Text = "ابتدا گزارش را اجرا کنید.";
            return;
        }

        var dlg = new SaveFileDialog
        {
            Filter = "CSV (UTF-8)|*.csv",
            FileName = $"radone-report-{DateTime.Now:yyyyMMdd-HHmmss}.csv"
        };
        if (dlg.ShowDialog() != true)
            return;

        try
        {
            var sb = new System.Text.StringBuilder();
            var cols = _table.Columns.Cast<DataColumn>().Select(c => c.ColumnName);
            sb.AppendLine(string.Join(",", cols.Select(Escape)));

            foreach (DataRow row in _table.Rows)
            {
                var vals = row.ItemArray.Select(v => Escape(v?.ToString() ?? ""));
                sb.AppendLine(string.Join(",", vals));
            }

            File.WriteAllText(dlg.FileName, sb.ToString(), System.Text.Encoding.UTF8);
            StatusText.Text = $"ذخیره شد: {Path.GetFileName(dlg.FileName)}";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"خطا در خروجی: {ErrorTranslator.ToFarsi(ex)}";
        }
    }

    private static string Escape(string s)
    {
        if (s.Contains(',') || s.Contains('"') || s.Contains('\n'))
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        return s;
    }

    private async void ExportPdf_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var filter = BuildFilter();
            var bytes = _mode switch
            {
                0 => Infrastructure.Services.PdfExporter.TrialBalance(
                    await _reports.TrialBalanceAsync(filter)),
                1 => Infrastructure.Services.PdfExporter.Journal(await _reports.GeneralLedgerAsync(filter)),
                2 => Infrastructure.Services.PdfExporter.AccountBalances(await _reports.AccountBalancesAsync(filter)),
                _ => null
            };

            if (bytes is null)
            {
                StatusText.Text = "خطا در تولید PDF.";
                return;
            }

            var dlg = new SaveFileDialog
            {
                Filter = "PDF|*.pdf",
                FileName = $"radone-trial-{DateTime.Now:yyyyMMdd-HHmmss}.pdf"
            };
            if (dlg.ShowDialog() != true) return;

            System.IO.File.WriteAllBytes(dlg.FileName, bytes);
            StatusText.Text = $"PDF ذخیره شد: {System.IO.Path.GetFileName(dlg.FileName)}";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"خطا در PDF: {ErrorTranslator.ToFarsi(ex)}";
        }
    }
}
