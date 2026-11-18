using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.App.Services;
using RadOne.Domain.Enums;

namespace RadOne.App.Views;

public partial class VouchersView : UserControl
{
    private readonly IVoucherService _vouchers;
    private readonly IAutoVoucherService _auto;
    private readonly SessionContext _session;

    public VouchersView(IVoucherService vouchers, IAutoVoucherService auto, SessionContext session)
    {
        InitializeComponent();
        _vouchers = vouchers;
        _auto = auto;
        _session = session;

        StateCombo.ItemsSource = new object?[] { null }
            .Concat(Enum.GetValues<VoucherState>().Cast<object?>())
            .ToList();
        StateCombo.SelectedIndex = 0;

        Loaded += async (_, _) => await SafeLoad.RunAsync(() => { }, ReloadAsync, msg => StatusText.Text = msg);
    }

    private async Task ReloadAsync()
    {
        if (_session.Company is null)
        {
            StatusText.Text = "شرکت فعال نیست.";
            return;
        }

        var filter = new VoucherFilter(
            _session.Company.Id,
            _session.ActiveFiscalYear?.Id,
            string.IsNullOrWhiteSpace(FromBox.Text) ? null : FromBox.Text.Trim(),
            string.IsNullOrWhiteSpace(ToBox.Text) ? null : ToBox.Text.Trim(),
            StateCombo.SelectedItem as VoucherState?,
            null,
            string.IsNullOrWhiteSpace(SearchBox.Text) ? null : SearchBox.Text.Trim());

        var result = await _vouchers.SearchAsync(filter);
        VouchersGrid.ItemsSource = result.Items;
        StatusText.Text = $"{result.TotalCount} سند";
    }

    private void NewVoucher_Click(object sender, RoutedEventArgs e) => OpenEdit();

    private void OpenEdit(VoucherDto? dto = null)
    {
        if (Window.GetWindow(this) is MainWindow main)
            main.NavigateTo("new-voucher");
    }

    public void ApplyExternalFilter(string text)
    {
        SearchBox.Text = text;
        _ = ReloadAsync();
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (VouchersGrid.SelectedItem is RadOne.Application.DTOs.VoucherDto dto)
            DeleteDraftBtn.IsEnabled = dto.State == RadOne.Domain.Enums.VoucherState.Draft;
        else
            DeleteDraftBtn.IsEnabled = false;
    }

    private async void DeleteDraft_Click(object sender, RoutedEventArgs e)
    {
        if (VouchersGrid.SelectedItem is not RadOne.Application.DTOs.VoucherDto dto)
            return;

        var result = MessageBox.Show(
            $"سند {dto.VoucherNoText} حذف شود؟\nشرح: {dto.Description ?? "—"}\n\nاین عملیات قابل بازگشت نیست.",
            "تایید حذف سند موقت",
            MessageBoxButton.OKCancel, MessageBoxImage.Warning);
        if (result != MessageBoxResult.OK) return;

        try
        {
            await _vouchers.DeleteAsync(dto.Id);
            StatusText.Text = $"سند {PersianFormat.ToDigits(dto.VoucherNoText)} حذف شد.";
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            StatusText.Text = ErrorTranslator.ToFarsi(ex);
        }
    }



    private async void Search_Click(object sender, RoutedEventArgs e) => await ReloadAsync();

    private async void Search_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            await ReloadAsync();
    }

    private void Grid_DoubleClick(object sender, MouseButtonEventArgs e) => ShowDetail();

    private void Detail_Click(object sender, RoutedEventArgs e) => ShowDetail();

    private void ShowDetail()
    {
        if (VouchersGrid.SelectedItem is not VoucherDto dto)
        {
            MessageBox.Show("یک سند را انتخاب کنید.", "جزئیات");
            return;
        }

        if (Window.GetWindow(this) is MainWindow mw)
            mw.NavigateToVoucherDetail(dto.Id);
    }

    private async void AutoClosing_Click(object sender, RoutedEventArgs e)
    {
        if (_session.ActiveFiscalYear is null)
        {
            MessageBox.Show("سال فعال نیست.", "اختتامیه");
            return;
        }

        try
        {
            var preview = await _auto.BuildClosingPreviewAsync(_session.ActiveFiscalYear.Id);
            if (preview.Lines.Count == 0)
            {
                MessageBox.Show("حساب درآمد/هزینه‌ای با مانده وجود ندارد.", "اختتامیه");
                return;
            }

            var body = string.Join("\n", preview.Lines.Take(20).Select(l =>
                $"  {l.AccountCode} {l.AccountName}: {l.Debit:N0} / {l.Credit:N0}"));
            var msg =
                $"پیش‌نمایش اختتامیه سال {preview.FiscalYearLabel}:\n\n{body}\n\n" +
                $"جمع: {preview.TotalDebit:N0} / {preview.TotalCredit:N0}\n\n" +
                "سند به‌صورت موقت ساخته می‌شود. ادامه می‌دهید؟";

            if (MessageBox.Show(msg, "اختتامیه خودکار", MessageBoxButton.OKCancel, MessageBoxImage.Question)
                != MessageBoxResult.OK)
                return;

            var dto = await _auto.CommitClosingAsync(
                _session.ActiveFiscalYear.Id, _session.UserId ?? 1);
            StatusText.Text = $"سند اختتامیه {dto.VoucherNoText} ساخته شد (موقت).";
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ErrorTranslator.ToFarsi(ex), "اختتامیه", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void AutoOpening_Click(object sender, RoutedEventArgs e)
    {
        if (_session.ActiveFiscalYear is null)
        {
            MessageBox.Show("سال فعال نیست.", "افتتاحیه");
            return;
        }

        try
        {
            var preview = await _auto.BuildOpeningPreviewAsync(_session.ActiveFiscalYear.Id);
            if (preview.Lines.Count == 0)
            {
                MessageBox.Show("مانده‌ای برای افتتاحیه وجود ندارد.", "افتتاحیه");
                return;
            }

            var body = string.Join("\n", preview.Lines.Take(20).Select(l =>
                $"  {l.AccountCode} {l.AccountName}: {l.OpeningBalance:N0}"));
            var msg =
                $"پیش‌نمایش افتتاحیه سال {preview.FiscalYearLabel}:\n\n{body}\n\n" +
                "سند به‌صورت موقت ساخته می‌شود. ادامه می‌دهید؟";

            if (MessageBox.Show(msg, "افتتاحیه خودکار", MessageBoxButton.OKCancel, MessageBoxImage.Question)
                != MessageBoxResult.OK)
                return;

            var dto = await _auto.CommitOpeningAsync(
                _session.ActiveFiscalYear.Id, _session.UserId ?? 1);
            StatusText.Text = $"سند افتتاحیه {dto.VoucherNoText} ساخته شد (موقت).";
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ErrorTranslator.ToFarsi(ex), "افتتاحیه", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
