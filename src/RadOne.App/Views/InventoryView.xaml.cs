using System.Windows;
using System.Windows.Controls;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.App.Services;

namespace RadOne.App.Views;

public partial class InventoryView : UserControl
{
    private readonly IInventoryService _inventory;
    private readonly SessionContext _session;

    public InventoryView(IInventoryService inventory, SessionContext session)
    {
        InitializeComponent();
        _inventory = inventory;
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

        var d = await _inventory.DashboardAsync(_session.Company.Id);
        ProductsGrid.ItemsSource = d.Products;
        MovesGrid.ItemsSource = d.RecentMoves;
        KpiProducts.Text = $"کالا: {d.ProductCount}";
        KpiBelow.Text = $"زیر حداقل: {d.BelowMinCount}";
        KpiValue.Text = $"ارزش موجودی: {PersianFormat.Number(d.TotalStockValue)}";
        StatusText.Text = $"{d.ProductCount} کالا — {d.RecentMoves.Count} حرکت اخیر";
    }

    private async void NewProduct_Click(object sender, RoutedEventArgs e)
    {
        if (_session.Company is null) return;

        var code = InputDialog.Ask(Window.GetWindow(this), "کد کالا:", "کالای جدید");
        if (string.IsNullOrWhiteSpace(code)) return;
        var name = InputDialog.Ask(Window.GetWindow(this), "نام کالا:", "کالای جدید");
        if (string.IsNullOrWhiteSpace(name)) return;
        var unit = InputDialog.Ask(Window.GetWindow(this), "واحد (اختیاری):", "کالای جدید");
        var minRaw = InputDialog.Ask(Window.GetWindow(this), "حداقل موجودی (پیش‌فرض 0):", "کالای جدید");
        decimal.TryParse(minRaw, out var min);

        try
        {
            await _inventory.CreateProductAsync(new CreateProductRequest(
                _session.Company.Id, code.Trim(), name.Trim(),
                string.IsNullOrWhiteSpace(unit) ? null : unit.Trim(), min));
            StatusText.Text = "کالا ایجاد شد";
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ErrorTranslator.ToFarsi(ex), "کالا", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void NewMove_Click(object sender, RoutedEventArgs e)
    {
        if (_session.Company is null) return;

        var products = await _inventory.ListProductsAsync(_session.Company.Id);
        if (products.Count == 0)
        {
            MessageBox.Show("ابتدا یک کالا ایجاد کنید.", "حرکت موجودی");
            return;
        }

        var code = InputDialog.Ask(Window.GetWindow(this),
            $"کد کالا ({string.Join("، ", products.Take(5).Select(p => p.Code))}):", "حرکت موجودی");
        if (string.IsNullOrWhiteSpace(code)) return;
        var product = products.FirstOrDefault(p =>
            string.Equals(p.Code, code.Trim(), StringComparison.OrdinalIgnoreCase));
        if (product is null)
        {
            MessageBox.Show("کالا یافت نشد.", "حرکت موجودی");
            return;
        }

        var type = InputDialog.Ask(Window.GetWindow(this),
            "نوع: In (رسید) / Out (حواله) / Adjust (اصلاح):", "حرکت موجودی");
        if (string.IsNullOrWhiteSpace(type)) return;

        var qtyRaw = InputDialog.Ask(Window.GetWindow(this), "تعداد:", "حرکت موجودی");
        if (!decimal.TryParse(qtyRaw, out var qty) || qty <= 0)
        {
            MessageBox.Show("تعداد نامعتبر.", "حرکت موجودی");
            return;
        }

        var priceRaw = InputDialog.Ask(Window.GetWindow(this), "قیمت واحد (ریال):", "حرکت موجودی");
        decimal.TryParse(priceRaw, out var price);

        var date = InputDialog.Ask(Window.GetWindow(this), "تاریخ (1405/08/12):", "حرکت موجودی");
        if (string.IsNullOrWhiteSpace(date)) return;

        try
        {
            await _inventory.AddMoveAsync(new CreateStockMoveRequest(
                _session.Company.Id, product.Id, type.Trim(),
                qty, price, date.Trim(), _session.UserId ?? 1));
            StatusText.Text = "حرکت ثبت شد";
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ErrorTranslator.ToFarsi(ex), "حرکت موجودی", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
