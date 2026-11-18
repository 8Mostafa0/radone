using System.Windows;
using System.Windows.Controls;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.App.Services;
using RadOne.Domain.Enums;

namespace RadOne.App.Views;

public partial class NumberingView : UserControl
{
    private readonly INumberingService _numbering;
    private readonly SessionContext _session;
    private NumberingRuleDto? _current;

    public NumberingView(INumberingService numbering, SessionContext session)
    {
        InitializeComponent();
        _numbering = numbering;
        _session = session;
        Loaded += async (_, _) => await SafeLoad.RunAsync(() => { }, ReloadAsync, msg => { });
        UpdatePreview();
    }

    private async Task ReloadAsync()
    {
        if (_session.Company is null)
        {
            CurrentInfo.Text = "شرکت فعال نیست.";
            return;
        }

        _current = await _numbering.GetActiveAsync(_session.Company.Id);
        if (_current is null)
        {
            CurrentInfo.Text = "الگویی ثبت نشده — با پیش‌فرض ذخیره کنید.";
            SaveBtn.IsEnabled = true;
            return;
        }

        LockBadge.Visibility = _current.IsLocked ? Visibility.Visible : Visibility.Collapsed;
        LockHelp.Visibility = _current.IsLocked ? Visibility.Visible : Visibility.Collapsed;

        ModeYearPrefix.IsChecked = _current.Mode == NumberingMode.YearPrefix;
        ModePerYear.IsChecked = _current.Mode == NumberingMode.PerYearFrom1;
        ModeContinuous.IsChecked = _current.Mode == NumberingMode.Continuous;
        PaddingBox.Text = _current.Padding.ToString();

        CurrentInfo.Text =
            $"الگوی فعلی: {_current.Mode} | طول: {_current.Padding} | از تاریخ {_current.EffectiveFrom}" +
            (_current.IsLocked ? " | قفل: بله" : " | قفل: خیر") +
            (string.IsNullOrEmpty(_current.ChangeReason) ? "" : $"\nآخرین دلیل تغییر: {_current.ChangeReason}");

        SaveBtn.Content = _current.IsLocked ? "تغییر الگو…" : "اعمال الگو";
        UpdatePreview();
    }

    private void Padding_Changed(object sender, TextChangedEventArgs e) => UpdatePreview();

    private void UpdatePreview()
    {
        var mode = ModeYearPrefix.IsChecked == true ? NumberingMode.YearPrefix
            : ModeContinuous.IsChecked == true ? NumberingMode.Continuous
            : NumberingMode.PerYearFrom1;

        var padding = int.TryParse(PaddingBox.Text, out var p) && p is >= 1 and <= 12 ? p : 6;
        var sample = new NumberingRuleSample(mode, padding);
        PreviewText.Text = sample.Format(1, 1405);
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Visibility = Visibility.Collapsed;
        if (_session.Company is null || _session.UserId is null)
            return;

        try
        {
            var mode = ModeYearPrefix.IsChecked == true ? NumberingMode.YearPrefix
                : ModeContinuous.IsChecked == true ? NumberingMode.Continuous
                : NumberingMode.PerYearFrom1;

            var padding = int.Parse(PaddingBox.Text);
            string? reason = null;

            if (_current?.IsLocked == true)
            {
                reason = InputDialog.Ask(
                    Window.GetWindow(this),
                    "الگو قفل شده است. دلیل تغییر را وارد کنید (مدیر):",
                    "تغییر الگوی شماره‌گذاری");
                if (string.IsNullOrWhiteSpace(reason))
                    return;
            }

            var dto = await _numbering.ChangeAsync(
                _session.Company.Id,
                new ChangeNumberingRequest(mode, padding, mode == NumberingMode.YearPrefix ? "{year}-" : null,
                    reason, _session.IsManager),
                _session.UserId.Value);

            StatusApply();
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            ErrorText.Text = ErrorTranslator.ToFarsi(ex);
            ErrorText.Visibility = Visibility.Visible;
        }
    }

    private void StatusApply()
    {
        MessageBox.Show(
            "الگوی جدید اعمال شد.\nشماره‌های قبلی تغییر نمی‌کنند.",
            "شماره‌گذاری", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    /// <summary>نمونه قالب بدون وابستگی به ذخیره‌سازی.</summary>
    private sealed record NumberingRuleSample(NumberingMode Mode, int Padding)
    {
        public string Format(long number, int year)
        {
            var n = number.ToString().PadLeft(Padding, '0');
            return Mode == NumberingMode.YearPrefix ? $"{year}-{n}" : n;
        }
    }
}
