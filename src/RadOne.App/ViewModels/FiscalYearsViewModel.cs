using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.App.Services;

namespace RadOne.App.ViewModels;

/// <summary>ViewModel فهرست سال‌های مالی — مهاجرت فاز ۲ (الگوی VouchersViewModel).</summary>
public partial class FiscalYearsViewModel : ObservableObject
{
    private readonly IFiscalYearService _years;
    private readonly SessionContext _session;

    public ObservableCollection<FiscalYearDto> Items { get; } = new();

    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private FiscalYearDto? _selected;
    [ObservableProperty] private bool _canManage;

    /// <summary>U40: پرچم صریح — موفقیت آخرین BeginReopen (بدون وابستگی به متن StatusText).</summary>
    [ObservableProperty] private bool _lastBeginReopenSucceeded;

    /// <summary>U40: پرچم صریح — موفقیت آخرین EndReopen.</summary>
    [ObservableProperty] private bool _lastEndReopenSucceeded;

    public FiscalYearsViewModel(IFiscalYearService years, SessionContext session)
    {
        _years = years;
        _session = session;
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
            var list = await _years.ListAsync(_session.Company.Id);
            Items.Clear();
            foreach (var f in list)
                Items.Add(f);
            CanManage = _session.IsManager;
            StatusText = Items.Count == 0
                ? "هنوز سال مالی ثبت نشده — با «+ سال جدید» شروع کنید."
                : $"{Services.PersianFormat.Number(Items.Count)} سال مالی";
        }
        catch (Exception ex)
        {
            StatusText = ErrorTranslator.ToFarsi(ex);
        }
    }

    [RelayCommand]
    private async Task CloseAsync()
    {
        if (Selected is null) return;
        var result = System.Windows.MessageBox.Show(
            $"سال {Selected.Label} بسته می‌شود؟\nپس از بستن امکان ثبت سند نیست. گزارش‌ها در دسترس می‌مانند.",
            "بستن سال مالی",
            System.Windows.MessageBoxButton.OKCancel,
            System.Windows.MessageBoxImage.Warning);
        if (result != System.Windows.MessageBoxResult.OK) return;

        try
        {
            await _years.CloseAsync(Selected.Id, _session.UserId ?? 1, null);
            StatusText = "سال بسته شد.";
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            StatusText = ErrorTranslator.ToFarsi(ex);
        }
    }

    [RelayCommand]
    private async Task ActivateAsync()
    {
        if (Selected is null) return;
        try
        {
            await _years.ActivateAsync(Selected.Id, _session.UserId ?? 1);
            StatusText = "سال فعال شد.";
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            StatusText = ErrorTranslator.ToFarsi(ex);
        }
    }

    [RelayCommand]
    private async Task BeginReopenAsync()
    {
        LastBeginReopenSucceeded = false;
        if (Selected is null) return;
        if (!_session.IsManager)
        {
            StatusText = "بازگشایی فقط برای مدیر مجاز است.";
            return;
        }

        var reason = Views.InputDialog.Ask(
            System.Windows.Window.GetWindow(System.Windows.Application.Current.MainWindow!),
            "دلیل بازگشایی را وارد کنید (الزامی):",
            "بازگشایی سال مالی");
        if (string.IsNullOrWhiteSpace(reason)) return;

        try
        {
            var r = await _years.BeginReopenAsync(Selected.Id, _session.UserId ?? 1, reason);
            LastBeginReopenSucceeded = true;
            StatusText = $"نشست بازگشایی آغاز شد — {r.Steps.Count} گام";
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            StatusText = ErrorTranslator.ToFarsi(ex);
        }
    }

    [RelayCommand]
    private async Task EndReopenAsync()
    {
        LastEndReopenSucceeded = false;
        try
        {
            await _years.EndReopenAsync(_session.UserId ?? 1);
            LastEndReopenSucceeded = true;
            StatusText = "بازگشایی پایان یافت.";
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            StatusText = ErrorTranslator.ToFarsi(ex);
        }
    }

    [RelayCommand]
    private void ShowHistory()
    {
        if (Selected is null) return;
        if (System.Windows.Application.Current?.MainWindow is MainWindow mw)
            mw.NavigateTo("fiscal-years"); // تاریخچه در همین صفحه با دیالوگ — M3
    }
}
