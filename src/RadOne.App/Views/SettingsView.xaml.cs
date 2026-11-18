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
        {
            mw.FontSize = size;
            StatusText.Text = $"اندازه فونت به {PersianFormat.Number((long)size)} تغییر کرد.";
        }
    }

    private void Digits_Changed(object sender, RoutedEventArgs e)
    {
        PersianFormat.UsePersianDigits = DigitsFa.IsChecked == true;
        StatusText.Text = PersianFormat.UsePersianDigits
            ? "ارقام فارسی فعال شد."
            : "ارقام لاتین فعال شد.";
    }
}
