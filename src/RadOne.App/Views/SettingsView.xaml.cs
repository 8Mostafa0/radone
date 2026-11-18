using System.Windows;
using System.Windows.Controls;
using RadOne.App.Services;

namespace RadOne.App.Views;

public partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
        // وضعیت فعلی
        DigitsFa.IsChecked = PersianFormat.UsePersianDigits;
        DigitsEn.IsChecked = !PersianFormat.UsePersianDigits;
    }

    private void Font_Changed(object sender, RoutedEventArgs e)
    {
        var size = FontSmall.IsChecked == true ? 12.0
            : FontLarge.IsChecked == true ? 16.0
            : 14.0;

        if (System.Windows.Application.Current?.MainWindow is MainWindow mw)
            mw.FontSize = size;

        var prefs = UiPreferences.Load();
        prefs.FontSize = size;
        prefs.UsePersianDigits = PersianFormat.UsePersianDigits;
        prefs.Save();
        StatusText.Text = $"اندازه فونت به {PersianFormat.Number((long)size)} تغییر و ذخیره شد.";
    }

    private void Digits_Changed(object sender, RoutedEventArgs e)
    {
        PersianFormat.UsePersianDigits = DigitsFa.IsChecked == true;
        var prefs = UiPreferences.Load();
        prefs.UsePersianDigits = PersianFormat.UsePersianDigits;
        prefs.FontSize = System.Windows.Application.Current?.MainWindow?.FontSize ?? 14;
        prefs.Save();
        StatusText.Text = PersianFormat.UsePersianDigits
            ? "ارقام فارسی فعال و ذخیره شد."
            : "ارقام لاتین فعال و ذخیره شد.";
    }
}
