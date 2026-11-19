using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using RadOne.App.Services;
using RadOne.App.ViewModels;

namespace RadOne.App.Views;

/// <summary>
/// View فهرست اسناد — فقط binding به VouchersViewModel. (E1 مهاجرت MVVM)
/// </summary>
public partial class VouchersView : UserControl
{
    private readonly VouchersViewModel _vm;

    public VouchersView(VouchersViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        VouchersGrid.ItemsSource = vm.Items;

        Loaded += async (_, _) =>
            await SafeLoad.RunAsync(() => { }, vm.ReloadAsync, msg => vm.StatusText = msg);
    }

    public void ApplyExternalFilter(string text) => _vm.ApplyExternalFilter(text);

    private void NewVoucher_Click(object sender, RoutedEventArgs e) => _vm.OpenEditCommand.Execute(null);

    private async void Search_Click(object sender, RoutedEventArgs e) => await _vm.ReloadAsync();

    private async void Search_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            await _vm.ReloadAsync();
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        _vm.Selected = VouchersGrid.SelectedItem as RadOne.Application.DTOs.VoucherDto;

    private void Grid_DoubleClick(object sender, MouseButtonEventArgs e) => _vm.OpenDetailCommand.Execute(null);

    private void Detail_Click(object sender, RoutedEventArgs e) => _vm.OpenDetailCommand.Execute(null);

    private async void DeleteDraft_Click(object sender, RoutedEventArgs e) => await _vm.DeleteDraftCommand.ExecuteAsync(null);

    private async void AutoClosing_Click(object sender, RoutedEventArgs e) => await _vm.AutoClosingCommand.ExecuteAsync(null);

    private async void AutoOpening_Click(object sender, RoutedEventArgs e) => await _vm.AutoOpeningCommand.ExecuteAsync(null);
}
