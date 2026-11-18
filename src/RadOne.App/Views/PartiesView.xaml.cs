using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.App.Services;
using RadOne.Domain.Enums;

namespace RadOne.App.Views;

public partial class PartiesView : UserControl
{
    private readonly IPartyService _parties;
    private readonly SessionContext _session;
    private PartyDto? _selected;

    public PartiesView(IPartyService parties, SessionContext session)
    {
        InitializeComponent();
        _parties = parties;
        _session = session;
        TypeCombo.ItemsSource = Enum.GetValues<PartyType>();
        TypeCombo.SelectedItem = PartyType.Customer;
        Loaded += async (_, _) => await SafeLoad.RunAsync(() => { }, ReloadAsync, msg => StatusText.Text = msg);
    }

    private async Task ReloadAsync()
    {
        if (_session.Company is null)
        {
            StatusText.Text = "شرکت فعال نیست.";
            return;
        }

        var search = string.IsNullOrWhiteSpace(SearchBox.Text) ? null : SearchBox.Text.Trim();
        var list = await _parties.ListAsync(_session.Company.Id, search);
        PartiesGrid.ItemsSource = list;
        StatusText.Text = $"{list.Count} طرف حساب";
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selected = PartiesGrid.SelectedItem as PartyDto;
        if (_selected is null) return;

        FormTitle.Text = "ویرایش طرف حساب";
        NameBox.Text = _selected.Name;
        CodeBox.Text = _selected.Code;
        CodeBox.IsEnabled = false;
        TypeCombo.SelectedItem = _selected.PartyType;
        EconomicBox.Text = _selected.EconomicCode;
        PhoneBox.Text = _selected.Phone;
        FormError.Visibility = Visibility.Collapsed;
    }

    private void NewParty_Click(object sender, RoutedEventArgs e) => Clear_Click(sender, e);

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        _selected = null;
        FormTitle.Text = "طرف جدید";
        CodeBox.IsEnabled = true;
        NameBox.Text = CodeBox.Text = EconomicBox.Text = PhoneBox.Text = "";
        TypeCombo.SelectedItem = PartyType.Customer;
        FormError.Visibility = Visibility.Collapsed;
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        FormError.Visibility = Visibility.Collapsed;
        try
        {
            if (_session.Company is null) return;

            if (_selected is null)
            {
                await _parties.CreateAsync(new CreatePartyRequest(
                    _session.Company.Id,
                    NameBox.Text.Trim(),
                    (PartyType)TypeCombo.SelectedItem!,
                    string.IsNullOrWhiteSpace(CodeBox.Text) ? null : CodeBox.Text.Trim(),
                    string.IsNullOrWhiteSpace(EconomicBox.Text) ? null : EconomicBox.Text.Trim(),
                    string.IsNullOrWhiteSpace(PhoneBox.Text) ? null : PhoneBox.Text.Trim()));
                StatusText.Text = "ایجاد شد";
            }
            else
            {
                await _parties.UpdateAsync(new UpdatePartyRequest(
                    _selected.Id,
                    NameBox.Text.Trim(),
                    (PartyType)TypeCombo.SelectedItem!,
                    string.IsNullOrWhiteSpace(EconomicBox.Text) ? null : EconomicBox.Text.Trim(),
                    string.IsNullOrWhiteSpace(PhoneBox.Text) ? null : PhoneBox.Text.Trim(),
                    null, _selected.DefaultAccountId));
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

    private async void Search_Click(object sender, RoutedEventArgs e) => await ReloadAsync();

    private async void Search_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            await ReloadAsync();
    }
}
