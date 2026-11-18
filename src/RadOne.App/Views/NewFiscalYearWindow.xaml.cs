using System.Windows;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.App.Services;

namespace RadOne.App.Views;

public partial class NewFiscalYearWindow : Window
{
    private readonly IFiscalYearService _years;
    private readonly SessionContext _session;

    public NewFiscalYearWindow(IFiscalYearService years, SessionContext session)
    {
        InitializeComponent();
        _years = years;
        _session = session;
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Visibility = Visibility.Collapsed;
        try
        {
            if (_session.Company is null)
                throw new InvalidOperationException("شرکت فعال نیست.");

            var req = new CreateFiscalYearRequest(
                _session.Company.Id,
                LabelBox.Text.Trim(),
                int.Parse(StartYear.Text), int.Parse(StartMonth.Text), int.Parse(StartDay.Text),
                int.Parse(EndYear.Text), int.Parse(EndMonth.Text), int.Parse(EndDay.Text));

            var fy = await _years.CreateAsync(req);
            // فعال‌سازی خودکار اگر سال دیگری فعال نیست
            try
            {
                await _years.ActivateAsync(fy.Id, _session.UserId ?? 1);
            }
            catch
            {
                // سال دیگری فعال است — بعداً دستی
            }

            DialogResult = true;
        }
        catch (Exception ex)
        {
            ErrorText.Text = ErrorTranslator.ToFarsi(ex);
            ErrorText.Visibility = Visibility.Visible;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
