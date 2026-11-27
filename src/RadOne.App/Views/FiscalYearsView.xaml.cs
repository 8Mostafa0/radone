using RadOne.App.ViewModels;
using System.Windows;
using System.Windows.Controls;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.App.Services;
using RadOne.Domain.Enums;

namespace RadOne.App.Views;

public partial class FiscalYearsView : UserControl
{
    private readonly IFiscalYearService _years;
    private readonly FiscalYearsViewModel? _vm;
    private readonly SessionContext _session;
    private FiscalYearDto? _selected;

    public FiscalYearsView(IFiscalYearService years, SessionContext session)
    {
        InitializeComponent();
        _years = years;
        _session = session;
        Loaded += async (_, _) => await SafeLoad.RunAsync(() => { }, ReloadAsync, msg => StatusText.Text = msg);
    }

    private async Task ReloadAsync()
    {
        if (_session.Company is null)
        {
            StatusText.Text = "ابتدا یک شرکت انتخاب/ایجاد کنید.";
            YearsGrid.ItemsSource = null;
            return;
        }

        var list = await _years.ListAsync(_session.Company.Id);
        YearsGrid.ItemsSource = list.Select(f => new { f.Id, f.CompanyId, f.Label, StartDate = RadOne.App.Services.PersianFormat.ToDigits(f.StartDate), EndDate = RadOne.App.Services.PersianFormat.ToDigits(f.EndDate), Status = RadOne.App.Services.PersianEnum.T(f.Status), f.AllowsVoucherEntry }).ToList();
        StatusText.Text = $"{list.Count} سال مالی";
        ReopenButton.IsEnabled = _session.IsManager;
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selected = YearsGrid.SelectedItem as FiscalYearDto;
        if (_selected is null)
        {
            SelectedInfo.Text = "یک سال را انتخاب کنید";
            return;
        }

        SelectedInfo.Text =
            $"سال {_selected.Label}\n" +
            $"وضعیت: {_selected.Status}\n" +
            $"بازه: {_selected.StartDate} تا {_selected.EndDate}";

        ActivateBtn.IsEnabled = _selected.Status is FiscalYearStatus.Future or FiscalYearStatus.TemporarilyClosed;
        CloseBtn.IsEnabled = _selected.Status is FiscalYearStatus.Active or FiscalYearStatus.Reopened or FiscalYearStatus.TemporarilyClosed;
    }

    private async void Activate_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        try
        {
            await _years.ActivateAsync(_selected.Id, _session.UserId ?? 1);
            StatusText.Text = "سال فعال شد";
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ErrorTranslator.ToFarsi(ex), "فعال‌سازی سال", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void Close_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        var result = MessageBox.Show(
            $"سال {_selected.Label} بسته می‌شود؟\nپس از بستن امکان ثبت سند نیست. گزارش‌ها در دسترس می‌مانند.",
            "بستن سال مالی",
            MessageBoxButton.OKCancel,
            MessageBoxImage.Warning);

        if (result != MessageBoxResult.OK) return;

        try
        {
            await _years.CloseAsync(_selected.Id, _session.UserId ?? 1, reason: null);
            StatusText.Text = "سال بسته شد";
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ErrorTranslator.ToFarsi(ex), "بستن سال", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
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
            $"{PersianFormat.DateTime(ev.OccurredAt.ToLocalTime().LocalDateTime)}  {ev.FromStatus} → {ev.ToStatus}  ({ev.ActorName})" +
            (string.IsNullOrEmpty(ev.Reason) ? "" : $"\n   دلیل: {ev.Reason}"));
        MessageBox.Show(string.Join("\n\n", lines), $"تاریخچه سال {_selected.Label}");
    }

    private async void EndReopen_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await _years.EndReopenAsync(_session.UserId ?? 1);
            StatusText.Text = "بازگشایی پایان یافت — سال فعال فعلی دوباره فعال شد.";
            UpdateReopenChecklist(sessionActive: false); // گام‌های ۴ و ۵ در EndReopen انجام و سپس مخفی می‌شوند
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ErrorTranslator.ToFarsi(ex), "پایان بازگشایی",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void AutoClosing_Click(object sender, RoutedEventArgs e)
    {
        if (_session.ActiveFiscalYear is null) return;
        try
        {
            var auto = App.Get<Application.Abstractions.IAutoVoucherService>();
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
            var auto = App.Get<Application.Abstractions.IAutoVoucherService>();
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

    /// <summary>R2: چک‌لیست صادقانه — فقط گام‌های واقعاً انجام‌شده تیک می‌خورند.</summary>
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

            // گام ۳ (اصلاحات) باید صریحاً توسط کاربر تأیید شود
            MarkFixesBtn.Visibility = step3 ? Visibility.Collapsed : Visibility.Visible;
            MarkFixesBtn.IsEnabled = step1 && step2;

            // پایان بازگشایی فقط وقتی اصلاحات تأیید شده
            EndReopenBtn.Visibility = Visibility.Visible;
            EndReopenBtn.IsEnabled = step3;
        }
        else
        {
            MarkFixesBtn.Visibility = Visibility.Collapsed;
            EndReopenBtn.Visibility = Visibility.Collapsed;
        }
    }

    /// <summary>گام ۳: کاربر تأیید می‌کند اصلاحات انجام شده.</summary>
    private void MarkFixes_Click(object sender, RoutedEventArgs e)
    {
        UpdateReopenChecklist(sessionActive: true, step1: true, step2: true, step3: true);
        StatusText.Text = "گام ۳ تأیید شد — حالا «پایان بازگشایی» را بزنید.";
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
            MessageBox.Show("اول سال بسته‌ای را انتخاب کنید.", "بازگشایی");
            return;
        }
        if (!_session.IsManager)
        {
            MessageBox.Show("بازگشایی فقط برای مدیر مجاز است.", "بازگشایی");
            return;
        }

        var reason = InputDialog.Ask(
            Window.GetWindow(this),
            "دلیل بازگشایی را وارد کنید (الزامی):",
            "بازگشایی سال مالی");
        if (string.IsNullOrWhiteSpace(reason))
            return;

        try
        {
            var result = await _years.BeginReopenAsync(_selected.Id, _session.UserId ?? 1, reason);
            var steps = string.Join("\n", result.Steps.Select((s, i) => $"{i + 1}. {s}"));
            MessageBox.Show(
                $"{steps}\n\n(پس از پایان اصلاحات، «پایان بازگشایی» را بزنید)",
                "بازگشایی — گام‌ها");
            StatusText.Text = "نشست بازگشایی آغاز شد";
            UpdateReopenChecklist(sessionActive: true, step1: true, step2: true, step3: false);
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ErrorTranslator.ToFarsi(ex), "بازگشایی", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
