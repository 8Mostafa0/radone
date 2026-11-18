using System.Windows;
using System.Windows.Controls;
using RadOne.App.Services;
using RadOne.App.ViewModels;

namespace RadOne.App.Views;

/// <summary>
/// View فرم سند — فقط binding به VoucherEditViewModel. (ممیزی P3-1)
/// </summary>
public partial class VoucherEditView : UserControl
{
    private readonly VoucherEditViewModel _vm;

    public VoucherEditView(VoucherEditViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;

        // اتصال جدول به مجموعه‌های VM
        LinesGrid.ItemsSource = vm.Lines;

        Loaded += async (_, _) =>
            await SafeLoad.RunAsync(() => { }, vm.InitAsync, msg => vm.StatusText = msg);
    }

    private void AddLine_Click(object sender, RoutedEventArgs e) => _vm.AddRowCommand.Execute(null);

    private void RemoveLine_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: VoucherLineRow row })
            _vm.RemoveRowCommand.Execute(row);
    }

    private void SaveDraft_Click(object sender, RoutedEventArgs e) =>
        _vm.SaveDraftCommand.Execute(null);

    private void Post_Click(object sender, RoutedEventArgs e) =>
        _vm.PostCommand.Execute(null);

    private void Cancel_Click(object sender, RoutedEventArgs e) =>
        _vm.CancelCommand.Execute(null);
}
