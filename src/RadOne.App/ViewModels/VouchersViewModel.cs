using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.App.Services;
using RadOne.Domain.Enums;

namespace RadOne.App.ViewModels;

/// <summary>
/// ViewModel فهرست اسناد — مهاجرت E1 (الگوی VoucherEditViewModel).
/// View فقط binding + هندلرهای نازک دارد.
/// </summary>
public partial class VouchersViewModel : ObservableObject
{
    private readonly IVoucherService _vouchers;
    private readonly IAutoVoucherService _auto;
    private readonly SessionContext _session;

    public ObservableCollection<VoucherDto> Items { get; } = new();

    [ObservableProperty] private string _searchText = "";
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private string _fromDate = "";
    [ObservableProperty] private string _toDate = "";
    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private VoucherDto? _selected;
    [ObservableProperty] private bool _canDeleteDraft;

    public VouchersViewModel(
        IVoucherService vouchers,
        IAutoVoucherService auto,
        SessionContext session)
    {
        _vouchers = vouchers;
        _auto = auto;
        _session = session;
    }

    partial void OnSelectedChanged(VoucherDto? value)
    {
        CanDeleteDraft = value?.State == VoucherState.Draft;
    }

    [RelayCommand]
    public async Task ReloadAsync()
    {
        if (_session.Company is null)
        {
            StatusText = "شرکت فعال نیست.";
            return;
        }

        try
        {
            var filter = new VoucherFilter(
                _session.Company.Id,
                _session.ActiveFiscalYear?.Id,
                string.IsNullOrWhiteSpace(FromDate) ? null : FromDate.Trim(),
                string.IsNullOrWhiteSpace(ToDate) ? null : ToDate.Trim(),
                null, null,
                string.IsNullOrWhiteSpace(SearchText) ? null : SearchText.Trim());

            var result = await _vouchers.SearchAsync(filter);
            Items.Clear();
            foreach (var v in result.Items)
                Items.Add(v);
            TotalCount = result.TotalCount;
            StatusText = result.TotalCount == 0
                ? "هنوز سندی ثبت نشده — با «+ سند جدید» شروع کنید."
                : $"{PersianFormat.Number(result.TotalCount)} سند";
        }
        catch (Exception ex)
        {
            StatusText = ErrorTranslator.ToFarsi(ex);
        }
    }

    public void ApplyExternalFilter(string text)
    {
        SearchText = text;
        _ = ReloadAsync();
    }

    [RelayCommand]
    private async Task DeleteDraftAsync()
    {
        if (Selected is not { } dto || dto.State != VoucherState.Draft)
            return;

        var result = System.Windows.MessageBox.Show(
            $"سند {PersianFormat.ToDigits(dto.VoucherNoText)} حذف شود؟\nشرح: {dto.Description ?? "—"}\n\nاین عملیات قابل بازگشت نیست.",
            "تایید حذف سند موقت",
            System.Windows.MessageBoxButton.OKCancel,
            System.Windows.MessageBoxImage.Warning);
        if (result != System.Windows.MessageBoxResult.OK)
            return;

        try
        {
            await _vouchers.DeleteAsync(dto.Id);
            StatusText = $"سند {PersianFormat.ToDigits(dto.VoucherNoText)} حذف شد.";
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            StatusText = ErrorTranslator.ToFarsi(ex);
        }
    }

    [RelayCommand]
    private async Task AutoClosingAsync()
    {
        if (_session.ActiveFiscalYear is null) return;
        try
        {
            var preview = await _auto.BuildClosingPreviewAsync(_session.ActiveFiscalYear.Id);
            if (preview.Lines.Count == 0)
            {
                StatusText = "حساب درآمد/هزینه‌ای با مانده وجود ندارد.";
                return;
            }

            var result = System.Windows.MessageBox.Show(
                $"پیش‌نمایش اختتامیه سال {preview.FiscalYearLabel}: {preview.Lines.Count} ردیف\n" +
                $"جمع: {PersianFormat.Number(preview.TotalDebit)}\n\nسند موقت ساخته شود؟",
                "اختتامیه خودکار",
                System.Windows.MessageBoxButton.OKCancel,
                System.Windows.MessageBoxImage.Question);
            if (result != System.Windows.MessageBoxResult.OK) return;

            var dto = await _auto.CommitClosingAsync(_session.ActiveFiscalYear.Id, _session.UserId ?? 1);
            StatusText = $"سند اختتامیه {PersianFormat.ToDigits(dto.VoucherNoText)} ساخته شد.";
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            StatusText = ErrorTranslator.ToFarsi(ex);
        }
    }

    [RelayCommand]
    private async Task AutoOpeningAsync()
    {
        if (_session.ActiveFiscalYear is null) return;
        try
        {
            var preview = await _auto.BuildOpeningPreviewAsync(_session.ActiveFiscalYear.Id);
            if (preview.Lines.Count == 0)
            {
                StatusText = "مانده‌ای برای افتتاحیه وجود ندارد.";
                return;
            }

            var result = System.Windows.MessageBox.Show(
                $"پیش‌نمایش افتتاحیه سال {preview.FiscalYearLabel}: {preview.Lines.Count} ردیف\n\nسند موقت ساخته شود؟",
                "افتتاحیه خودکار",
                System.Windows.MessageBoxButton.OKCancel,
                System.Windows.MessageBoxImage.Question);
            if (result != System.Windows.MessageBoxResult.OK) return;

            var dto = await _auto.CommitOpeningAsync(_session.ActiveFiscalYear.Id, _session.UserId ?? 1);
            StatusText = $"سند افتتاحیه {PersianFormat.ToDigits(dto.VoucherNoText)} ساخته شد.";
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            StatusText = ErrorTranslator.ToFarsi(ex);
        }
    }

    [RelayCommand]
    private void OpenDetail()
    {
        if (Selected is null)
        {
            StatusText = "یک سند را انتخاب کنید.";
            return;
        }
        if (System.Windows.Application.Current?.MainWindow is MainWindow mw)
            mw.NavigateToVoucherDetail(Selected.Id);
    }

    [RelayCommand]
    private void OpenEdit()
    {
        if (System.Windows.Application.Current?.MainWindow is MainWindow mw)
            mw.NavigateTo("new-voucher");
    }
}
