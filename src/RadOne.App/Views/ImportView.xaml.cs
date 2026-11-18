using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.App.Services;

namespace RadOne.App.Views;

public partial class ImportView : UserControl
{
    private readonly IImportService _import;
    private readonly SessionContext _session;
    private string? _csvContent;
    private ImportPreviewResult? _preview;

    public ImportView(IImportService import, SessionContext session)
    {
        InitializeComponent();
        _import = import;
        _session = session;
    }

    private void PickFile_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Filter = "CSV (UTF-8)|*.csv;*.txt|همه فایل‌ها|*.*"
        };
        if (dlg.ShowDialog() != true)
            return;

        try
        {
            _csvContent = System.IO.File.ReadAllText(dlg.FileName, System.Text.Encoding.UTF8);
            FileNameText.Text = System.IO.Path.GetFileName(dlg.FileName);
            _preview = null;
            CommitBtn.IsEnabled = false;
            ErrorsGrid.ItemsSource = null;
            TotalText.Text = "کل ردیف‌ها: 0";
            ValidText.Text = "معتبر: 0";
            InvalidText.Text = "نامعتبر: 0";
            StatusText.Text = "فایل بارگذاری شد. «پیش‌نمایش خطا» را بزنید.";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"خطا در خواندن فایل: {ErrorTranslator.ToFarsi(ex)}";
        }
    }

    private async void Preview_Click(object sender, RoutedEventArgs e)
    {
        if (_csvContent is null || _session.Company is null)
        {
            StatusText.Text = "ابتدا فایل CSV را انتخاب کنید.";
            return;
        }

        try
        {
            _preview = await _import.PreviewAsync(_session.Company.Id, _csvContent);
            ErrorsGrid.ItemsSource = _preview.Errors;
            TotalText.Text = $"کل ردیف‌ها: {_preview.TotalRows}";
            ValidText.Text = $"معتبر: {_preview.ValidRows}";
            InvalidText.Text = $"نامعتبر: {_preview.InvalidRows}";
            CommitBtn.IsEnabled = _preview.ValidRows > 0 &&
                                  _session.ActiveFiscalYear is not null;
            StatusText.Text = _preview.InvalidRows > 0
                ? $"{_preview.InvalidRows} ردیف خطا دارد — فقط موارد معتبر ثبت می‌شوند."
                : "همه ردیف‌ها معتبرند.";
        }
        catch (Exception ex)
        {
            StatusText.Text = ErrorTranslator.ToFarsi(ex);
        }
    }

    private async void Commit_Click(object sender, RoutedEventArgs e)
    {
        if (_preview is null || _session.Company is null ||
            _session.ActiveFiscalYear is null || _session.UserId is null)
            return;

        if (MessageBox.Show(
                $" {_preview.ValidRows} سند ثبت شود؟\n" +
                (_preview.InvalidRows > 0
                    ? $"{_preview.InvalidRows} ردیف نامعتبر رد می‌شود.\n"
                    : "") +
                "همه اسناد قطعی می‌شوند.",
                "تایید ایمپورت",
                MessageBoxButton.OKCancel,
                MessageBoxImage.Question) != MessageBoxResult.OK)
            return;

        try
        {
            var result = await _import.CommitAsync(new CommitImportRequest(
                _session.Company.Id,
                _session.ActiveFiscalYear.Id,
                _session.UserId.Value,
                _preview.ValidDrafts));

            StatusText.Text =
                $"✓ {result.CreatedCount} سند ثبت شد. " +
                $"شماره‌ها: {string.Join("، ", result.VoucherNumbers.Take(5))}" +
                (result.VoucherNumbers.Count > 5 ? "…" : "");
            CommitBtn.IsEnabled = false;
        }
        catch (Exception ex)
        {
            StatusText.Text = $"✗ {ErrorTranslator.ToFarsi(ex)}";
        }
    }
}
