using System.Windows;
using System.Windows.Controls;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.App.Services;
using RadOne.App.ViewModels;
using RadOne.Domain.Enums;

namespace RadOne.App.Views;

/// <summary>View سال‌های مالی — سیم‌کشی به FiscalYearsViewModel (U23).</summary>
public partial class FiscalYearsView : UserControl
{
    private readonly IFiscalYearService _years;
    private readonly FiscalYearsViewModel _vm;
    private readonly SessionContext _session;
    private FiscalYearDto? _selected;

    public FiscalYearsView(IFiscalYearService years, SessionContext session, FiscalYearsViewModel vm)
    {
        InitializeComponent();
        _years = years;
        _session = session;
        _vm = vm;
        DataContext = vm;
        Loaded += async (_, _) => await SafeLoad.RunAsync(() => { }, ReloadAsync, msg => StatusText.Text = msg);
    }

    private async Task ReloadAsync()
    {
        await _vm.ReloadAsync();
        StatusText.Text = _vm.StatusText;
        ReopenButton.IsEnabled = _session.IsManager;

        // نمایش فارسی از Items واقعی VM
        YearsGrid.ItemsSource = _vm.Items.Select(f => new
        {
            f.Id,
            f.CompanyId,
            f.Label,
            StartDate = PersianFormat.ToDigits(f.StartDate),
            EndDate = PersianFormat.ToDigits(f.EndDate),
            Status = PersianEnum.T(f.Status),
            f.AllowsVoucherEntry
        }).ToList();
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // از آبجکت پروجکشن، DTO اصلی را از VM پیدا کن
        if (YearsGrid.SelectedItem is not { } row)
        {
            SelectedInfo.Text = "یک سال را انتخاب کنید";
            return;
        }

        var idProp = row.GetType().GetProperty("Id");
        var id = idProp?.GetValue(row) as long? ?? 0;
        _selected = _vm.Items.FirstOrDefault(f => f.Id == id);
        if (_selected is null)
        {
            SelectedInfo.Text = "یک سال را انتخاب کنید";
            return;
        }

        // U29: وضعیت و تاریخ فارسی
        SelectedInfo.Text =
            $"سال {_selected.Label}\n" +
            $"وضعیت: {PersianEnum.T(_selected.Status)}\n" +
            $"بازه: {PersianFormat.ToDigits(_selected.StartDate)} تا {PersianFormat.ToDigits(_selected.EndDate)}";

        ActivateBtn.IsEnabled = _selected.Status is FiscalYearStatus.Future or FiscalYearStatus.TemporarilyClosed;
        CloseBtn.IsEnabled = _selected.Status is FiscalYearStatus.Active or FiscalYearStatus.Reopened or FiscalYearStatus.TemporarilyClosed;
    }

    private async void Activate_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        await _vm.ActivateCommand.ExecuteAsync(null);
        StatusText.Text = _vm.StatusText;
        await ReloadAsync();
    }

    private async void Close_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        _vm.Selected = _selected;
        await _vm.CloseCommand.ExecuteAsync(null);
        StatusText.Text = _vm.StatusText;
        await ReloadAsync();
    }

    private async void History_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        var events = await _years.HistoryAsync(_selected.Id);
        if (events.Count == 0)
        {
            MessageBox.Show("تاریخچه‌ای ثبت نشده است.", "تاریخچه");
            return;
        }

        var lines = events.Select(ev =>
            $"{PersianFormat.DateTime(ev.OccurredAt.ToLocalTime().LocalDateTime)}  {PersianEnum.T(ev.FromStatus)} → {PersianEnum.T(ev.ToStatus)}  ({ev.ActorName})" +
            (string.IsNullOrEmpty(ev.Reason) ? "" : $"\n   دلیل: {ev.Reason}"));
        MessageBox.Show(string.Join("\n\n", lines), $"تاریخچه سال {_selected.Label}");
    }

    private void NewYear_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new NewFiscalYearWindow(_years, _session)
        {
            Owner = Window.GetWindow(this)
        };
        dlg.ShowDialog();
        _ = ReloadAsync();
    }

    private async void Reopen_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null)
        {
            StatusText.Text = "اول سال بسته‌ای را انتخاب کنید.";
            return;
        }
        _vm.Selected = _selected;
        await _vm.BeginReopenCommand.ExecuteAsync(null);
        StatusText.Text = _vm.StatusText;
        await ReloadAsync();
        // U1: بدون MessageBox لیست گام‌ها — فقط نوار وضعیت + چک‌لیست زنده
        if (_vm.StatusText.Contains("نشست بازگشایی", StringComparison.Ordinal))
            UpdateReopenChecklist(sessionActive: true, step1: true, step2: true, step3: false);
    }

    private async void EndReopen_Click(object sender, RoutedEventArgs e)
    {
        await _vm.EndReopenCommand.ExecuteAsync(null);
        var success = _vm.StatusText.Contains("پایان", StringComparison.Ordinal);
        if (success)
        {
            // U1: تیک گام‌های ۴ و ۵ پیش از مخفی‌سازی تا کاربر آن‌ها را ببیند
            UpdateReopenChecklist(sessionActive: true, step1: true, step2: true, step3: true, step4: true, step5: true);
            StatusText.Text = "گام ۴–۵ انجام شد — بازگشایی پایان یافت.";
            await Task.Delay(700);
            UpdateReopenChecklist(sessionActive: false);
        }
        else
        {
            StatusText.Text = _vm.StatusText;
            UpdateReopenChecklist(sessionActive: false);
        }
        await ReloadAsync();
        if (success)
            StatusText.Text = "گام ۴–۵ انجام شد — بازگشایی پایان یافت.";
    }

    private async void MarkFixes_Click(object sender, RoutedEventArgs e)
    {
        UpdateReopenChecklist(sessionActive: true, step1: true, step2: true, step3: true);
        StatusText.Text = "گام ۳ تأیید شد — حالا «پایان بازگشایی» را بزنید (گام ۴–۵).";
        await Task.CompletedTask;
    }

    private void UpdateReopenChecklist(
        bool sessionActive,
        bool step1 = false,
        bool step2 = false,
        bool step3 = false,
        bool step4 = false,
        bool step5 = false)
    {
        if (ReopenChecklist is null) return;
        ReopenChecklist.Visibility = sessionActive ? Visibility.Visible : Visibility.Collapsed;
        if (sessionActive)
        {
            Step1.IsChecked = step1;
            Step2.IsChecked = step2;
            Step3.IsChecked = step3;
            Step4.IsChecked = step4;
            Step5.IsChecked = step5;
            MarkFixesBtn.Visibility = step3 ? Visibility.Collapsed : Visibility.Visible;
            MarkFixesBtn.IsEnabled = step1 && step2;
            EndReopenBtn.Visibility = Visibility.Visible;
            EndReopenBtn.IsEnabled = step3;
        }
        else
        {
            MarkFixesBtn.Visibility = Visibility.Collapsed;
            EndReopenBtn.Visibility = Visibility.Collapsed;
        }
    }

    private async void AutoClosing_Click(object sender, RoutedEventArgs e)
    {
        if (_session.ActiveFiscalYear is null) return;
        try
        {
            var auto = App.Get<IAutoVoucherService>();
            var preview = await auto.BuildClosingPreviewAsync(_session.ActiveFiscalYear.Id);
            if (preview.Lines.Count == 0)
            {
                MessageBox.Show("حساب درآمد/هزینه‌ای با مانده وجود ندارد.", "اختتامیه");
                return;
            }
            var result = MessageBox.Show(
                $"پیش‌نمایش اختتامیه سال {preview.FiscalYearLabel}: {preview.Lines.Count} ردیف\n" +
                $"جمع: {PersianFormat.Number(preview.TotalDebit)}\n\nسند موقت ساخته شود؟",
                "اختتامیه خودکار",
                MessageBoxButton.OKCancel, MessageBoxImage.Question);
            if (result != MessageBoxResult.OK) return;

            var dto = await auto.CommitClosingAsync(_session.ActiveFiscalYear.Id, _session.UserId ?? 1);
            StatusText.Text = $"سند اختتامیه {PersianFormat.ToDigits(dto.VoucherNoText)} ساخته شد.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ErrorTranslator.ToFarsi(ex), "اختتامیه", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void AutoOpening_Click(object sender, RoutedEventArgs e)
    {
        if (_session.ActiveFiscalYear is null) return;
        try
        {
            var auto = App.Get<IAutoVoucherService>();
            var preview = await auto.BuildOpeningPreviewAsync(_session.ActiveFiscalYear.Id);
            if (preview.Lines.Count == 0)
            {
                MessageBox.Show("مانده‌ای برای افتتاحیه وجود ندارد.", "افتتاحیه");
                return;
            }
            var result = MessageBox.Show(
                $"پیش‌نمایش افتتاحیه سال {preview.FiscalYearLabel}: {preview.Lines.Count} ردیف\n\nسند موقت ساخته شود؟",
                "افتتاحیه خودکار",
                MessageBoxButton.OKCancel, MessageBoxImage.Question);
            if (result != MessageBoxResult.OK) return;

            var dto = await auto.CommitOpeningAsync(_session.ActiveFiscalYear.Id, _session.UserId ?? 1);
            StatusText.Text = $"سند افتتاحیه {PersianFormat.ToDigits(dto.VoucherNoText)} ساخته شد.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ErrorTranslator.ToFarsi(ex), "افتتاحیه", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
