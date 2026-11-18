using System.Windows;
using System.Windows.Controls;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.App.Services;

namespace RadOne.App.Views;

public partial class CompaniesView : UserControl
{
    private readonly ICompanyService _companies;
    private readonly SessionContext _session;
    private CompanyDto? _selected;

    public CompaniesView(ICompanyService companies, SessionContext session)
    {
        InitializeComponent();
        _companies = companies;
        _session = session;
        Loaded += async (_, _) => await SafeLoad.RunAsync(() => { }, ReloadAsync, msg => StatusText.Text = msg);
    }

    private async Task ReloadAsync()
    {
        var list = await _companies.ListAsync();
        CompaniesGrid.ItemsSource = list;
        StatusText.Text = $"{list.Count} شرکت";
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selected = CompaniesGrid.SelectedItem as CompanyDto;
        if (_selected is null) return;

        FormTitle.Text = "ویرایش شرکت";
        CodeBox.Text = _selected.Code;
        CodeBox.IsEnabled = false;
        NameBox.Text = _selected.Name;
        LegalBox.Text = _selected.LegalName;
        EconomicBox.Text = _selected.EconomicCode;
        PhoneBox.Text = _selected.Phone;
        FormError.Visibility = Visibility.Collapsed;
    }

    private void NewCompany_Click(object sender, RoutedEventArgs e) => Clear_Click(sender, e);

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        _selected = null;
        FormTitle.Text = "شرکت جدید";
        CodeBox.IsEnabled = true;
        CodeBox.Text = NameBox.Text = LegalBox.Text = EconomicBox.Text = PhoneBox.Text = "";
        FormError.Visibility = Visibility.Collapsed;
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        FormError.Visibility = Visibility.Collapsed;
        try
        {
            if (_selected is null)
            {
                var created = await _companies.CreateAsync(new CreateCompanyRequest(
                    CodeBox.Text, NameBox.Text, LegalBox.Text, EconomicBox.Text, null, PhoneBox.Text));
                StatusText.Text = $"«{created.Name}» ایجاد شد";
            }
            else
            {
                await _companies.UpdateAsync(new UpdateCompanyRequest(
                    _selected.Id, NameBox.Text, LegalBox.Text, EconomicBox.Text, null, PhoneBox.Text));
                StatusText.Text = "ذخیره شد";
            }

            Clear_Click(sender, e);
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            FormError.Text = ErrorTranslator.ToFarsi(ex);
            FormError.Visibility = Visibility.Visible;
        }
    }
}
