using System.Windows;
using System.Windows.Controls;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.App.Services;

namespace RadOne.App.Views;

public partial class AuditView : UserControl
{
    private readonly IAuditQueryService _audit;
    private readonly SessionContext _session;
    private AuditLogDto? _selected;

    public AuditView(IAuditQueryService audit, SessionContext session)
    {
        InitializeComponent();
        _audit = audit;
        _session = session;
        Loaded += async (_, _) => await SafeLoad.RunAsync(() => { }, ReloadAsync, msg => StatusText.Text = msg);
    }

    private async Task ReloadAsync()
    {
        var filter = new AuditFilter(
            CompanyId: _session.Company?.Id,
            EventCode: string.IsNullOrWhiteSpace(EventBox.Text) ? null : EventBox.Text.Trim(),
            ActorSearch: string.IsNullOrWhiteSpace(ActorBox.Text) ? null : ActorBox.Text.Trim());

        var result = await _audit.SearchAsync(filter);
        LogGrid.ItemsSource = result.Items;
        StatusText.Text = $"{result.TotalCount} رویداد";
    }

    private async void Search_Click(object sender, RoutedEventArgs e) => await ReloadAsync();

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selected = LogGrid.SelectedItem as AuditLogDto;
    }

    private void Detail_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null)
        {
            MessageBox.Show("یک رویداد را انتخاب کنید.", "جزئیات");
            return;
        }

        MessageBox.Show(
            $"رویداد: {_selected.EventCode}\n" +
            $"زمان: {_selected.OccurredAtLocal}\n" +
            $"کاربر: {_selected.ActorName}\n" +
            $"نوع: {_selected.EntityType} #{_selected.EntityId}\n\n" +
            $"قبل:\n{_selected.BeforeJson ?? "—"}\n\n" +
            $"بعد:\n{_selected.AfterJson ?? "—"}",
            $"جزئیات {_selected.EventCode}");
    }
}
