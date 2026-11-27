using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.App.Services;

namespace RadOne.App.Views;

public partial class VoucherDetailView : UserControl
{
    private readonly IVoucherService _vouchers;
    private readonly IReconcileService _reconcile;
    private readonly SessionContext _session;
    private VoucherDto? _voucher;
    private readonly long _voucherId;

    public VoucherDetailView(long voucherId, IVoucherService vouchers,
        IReconcileService reconcile, SessionContext session)
    {
        InitializeComponent();
        _voucherId = voucherId;
        _vouchers = vouchers;
        _reconcile = reconcile;
        _session = session;
        Loaded += async (_, _) => await SafeLoad.RunAsync(() => { }, LoadAsync, msg => StatusText.Text = msg);
    }

    private async Task LoadAsync()
    {
        _voucher = await _vouchers.GetAsync(_voucherId);
        if (_voucher is null)
        {
            StatusText.Text = "سند یافت نشد.";
            return;
        }

        TitleText.Text = $"سند {_voucher.VoucherNoText}";
        NoText.Text = _voucher.VoucherNoText;
        DateText.Text = _voucher.VoucherDate;
        StateText.Text = _voucher.State switch
        {
            Domain.Enums.VoucherState.Draft => "موقت",
            Domain.Enums.VoucherState.Posted => "قطعی",
            Domain.Enums.VoucherState.Reconciled => "منطبق",
            _ => RadOne.App.Services.PersianEnum.T(_voucher.State)
        };
        StateBadge.Background = _voucher.State == Domain.Enums.VoucherState.Draft
            ? (System.Windows.Media.Brush)FindResource("Brush.Accent")
            : (System.Windows.Media.Brush)FindResource("Brush.Success");
        DescText.Text = _voucher.Description ?? "—";
        LinesGrid.ItemsSource = _voucher.Lines;
        TotalText.Text = PersianFormat.Number(_voucher.TotalDebit);

        UnpostBtn.Visibility = _voucher.State is Domain.Enums.VoucherState.Posted
            ? Visibility.Visible : Visibility.Collapsed;
        ReconcileBtn.Visibility = _voucher.State is Domain.Enums.VoucherState.Posted
            ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is MainWindow mw)
            mw.NavigateTo("vouchers");
    }

    private async void Unpost_Click(object sender, RoutedEventArgs e)
    {
        if (_voucher is null) return;
        var result = MessageBox.Show(
            $"سند {_voucher.VoucherNoText} به حالت موقت بازمی‌گردد.\nآیا مطمئنید؟",
            "بازگشت به موقت",
            MessageBoxButton.OKCancel, MessageBoxImage.Warning);
        if (result != MessageBoxResult.OK) return;

        try
        {
            await _vouchers.UnpostAsync(_voucher.Id, _session.UserId ?? 1);
            StatusText.Text = "سند به موقت بازگشت.";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusText.Text = ErrorTranslator.ToFarsi(ex);
        }
    }

    private async void Reconcile_Click(object sender, RoutedEventArgs e)
    {
        if (_voucher is null) return;

        var targetNo = InputDialog.Ask(Window.GetWindow(this),
            "شماره سند مقصد برای انطباق:", "انطباق سند");
        if (string.IsNullOrWhiteSpace(targetNo)) return;

        // یافتن سند با شماره
        var search = await _vouchers.SearchAsync(new VoucherFilter(
            _session.Company!.Id, Search: targetNo.Trim(), PageSize: 5));
        var target = search.Items.FirstOrDefault(v => v.Id != _voucher.Id);
        if (target is null)
        {
            StatusText.Text = "سند مقصد با این شماره پیدا نشد.";
            return;
        }

        try
        {
            await _reconcile.LinkAsync(_voucher.Id, target.Id, _session.UserId ?? 1);
            StatusText.Text = $"انطباق با سند {target.VoucherNoText} ثبت شد.";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusText.Text = ErrorTranslator.ToFarsi(ex);
        }
    }

    private void Pdf_Click(object sender, RoutedEventArgs e)
    {
        if (_voucher is null) return;
        try
        {
            var bytes = Infrastructure.Services.PdfExporter.Voucher(_voucher);
            var dlg = new SaveFileDialog
            {
                Filter = "PDF|*.pdf",
                FileName = $"voucher-{_voucher.VoucherNoText}.pdf"
            };
            if (dlg.ShowDialog() != true) return;
            System.IO.File.WriteAllBytes(dlg.FileName, bytes);
            StatusText.Text = "PDF ذخیره شد.";
        }
        catch (Exception ex)
        {
            StatusText.Text = ErrorTranslator.ToFarsi(ex);
        }
    }
}
