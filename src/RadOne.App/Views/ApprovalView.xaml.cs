using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.App.Services;
using RadOne.Domain.Enums;

namespace RadOne.App.Views;

public partial class ApprovalView : UserControl
{
    private readonly IApprovalService _approval;
    private readonly IVoucherService _vouchers;
    private readonly SessionContext _session;
    private long? _selectedVoucherId;

    public ApprovalView(IApprovalService approval, IVoucherService vouchers, SessionContext session)
    {
        InitializeComponent();
        _approval = approval;
        _vouchers = vouchers;
        _session = session;
        Loaded += async (_, _) => await SafeLoad.RunAsync(() => { }, ReloadAsync, msg => StatusText.Text = msg);
    }

    private async Task ReloadAsync()
    {
        if (_session.Company is null)
        {
            StatusText.Text = "شرکت فعال نیست.";
            return;
        }

        LevelsGrid.ItemsSource = await _approval.GetLevelsAsync(_session.Company.Id);

        // اسناد قطعی بدون گردش تکمیل‌شده
        var posted = await _vouchers.SearchAsync(new VoucherFilter(
            _session.Company.Id, _session.ActiveFiscalYear?.Id,
            State: VoucherState.Posted, PageSize: 100));

        var pending = new List<object>();
        foreach (var v in posted.Items)
        {
            var flow = await _approval.GetFlowAsync(v.Id);
            if (flow is null || flow.State == "Awaiting")
                pending.Add(new { v.VoucherNoText, State = flow?.State ?? "بدون گردش", Id = v.Id });
        }

        PendingGrid.ItemsSource = pending;
        StatusText.Text = $"{LevelsGrid.Items.Count} سطح تأیید — {pending.Count} سند در جریان";
    }

    private async void AddLevel_Click(object sender, RoutedEventArgs e)
    {
        if (_session.Company is null) return;

        var title = InputDialog.Ask(Window.GetWindow(this), "عنوان سطح (مثلاً «تأیید حسابدار»):", "سطح تأیید جدید");
        if (string.IsNullOrWhiteSpace(title)) return;

        var role = InputDialog.Ask(Window.GetWindow(this),
            "نقش لازم (ACCOUNTANT یا COMPANY_MANAGER — خالی = هر کس):", "نقش");
        var no = (LevelsGrid.Items.Count + 1);

        try
        {
            await _approval.AddLevelAsync(new CreateApprovalLevelRequest(
                _session.Company.Id, no, title, string.IsNullOrWhiteSpace(role) ? null : role));
            StatusText.Text = "سطح اضافه شد";
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ErrorTranslator.ToFarsi(ex), "سطح تأیید", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void Pending_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (PendingGrid.SelectedItem is not { } item) return;

        var idProp = item.GetType().GetProperty("Id");
        _selectedVoucherId = idProp?.GetValue(item) as long?;
        if (_selectedVoucherId is null) return;

        await ShowFlowAsync(_selectedVoucherId.Value);
    }

    private async Task ShowFlowAsync(long voucherId)
    {
        var flow = await _approval.GetFlowAsync(voucherId);
        if (flow is null)
        {
            FlowTitle.Text = "گردشی برای این سند نیست — «شروع تأیید» را بزنید";
            StepsGrid.ItemsSource = null;
            ApproveBtn.IsEnabled = false;
            RejectBtn.IsEnabled = false;

            if (MessageBox.Show("گردش تأیید برای این سند شروع شود؟", "شروع گردش",
                    MessageBoxButton.OKCancel, MessageBoxImage.Question) == MessageBoxResult.OK)
            {
                try
                {
                    flow = await _approval.StartFlowAsync(voucherId, _session.UserId ?? 1);
                    await ShowFlowAsync(voucherId);
                }
                catch (Exception ex)
                {
                    StatusText.Text = ErrorTranslator.ToFarsi(ex);
                }
            }
            return;
        }

        FlowTitle.Text = $"گردش سند {flow.VoucherNoText} — {flow.State}";
        StepsGrid.ItemsSource = flow.Steps;
        ApproveBtn.IsEnabled = flow.CanApprove;
        RejectBtn.IsEnabled = flow.CanReject;
    }

    private async void Approve_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedVoucherId is not long vid) return;
        try
        {
            var flow = await _approval.ApproveAsync(new ApprovalActionRequest(
                vid, _session.UserId ?? 1, _session.User?.IsSystemAdmin == true ? "SYSTEM_ADMIN" : "ACCOUNTANT",
                null));
            StatusText.Text = $"تأیید شد — {flow.State}";
            await ShowFlowAsync(vid);
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ErrorTranslator.ToFarsi(ex), "تأیید", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void Reject_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedVoucherId is not long vid) return;
        var reason = InputDialog.Ask(Window.GetWindow(this), "دلیل رد سند:", "رد تأیید");
        if (string.IsNullOrWhiteSpace(reason)) return;

        try
        {
            var flow = await _approval.RejectAsync(new ApprovalActionRequest(
                vid, _session.UserId ?? 1, "ACCOUNTANT", null), reason);
            StatusText.Text = $"رد شد — {flow.State}";
            await ShowFlowAsync(vid);
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ErrorTranslator.ToFarsi(ex), "رد", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
