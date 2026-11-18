using System.Windows;
using System.Windows.Controls;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.App.Services;
using RadOne.Domain.Enums;
using RadOne.Domain.Primitives;

namespace RadOne.App.Views;

public partial class FirstRunWizard : Window
{
    private readonly ICompanyService _companies;
    private readonly IFiscalYearService _years;
    private readonly IFirstRunService _firstRun;
    private readonly SessionContext _session;

    private int _step = 1;
    private long? _createdCompanyId;

    // ورودی‌ها
    private TextBox _companyCode = null!;
    private TextBox _companyName = null!;
    private TextBox _fyLabel = null!;
    private CheckBox _createSampleVoucher = null!;

    public FirstRunWizard(
        ICompanyService companies,
        IFiscalYearService years,
        IFirstRunService firstRun,
        SessionContext session)
    {
        InitializeComponent();
        _companies = companies;
        _years = years;
        _firstRun = firstRun;
        _session = session;

        // ممیزی M10: اگر شرکت و سال موجود است، مستقیم قدم ۳ (ثبت سند)
        if (session.Company is not null && session.ActiveFiscalYear is not null)
        {
            _createdCompanyId = session.Company.Id;
            _step = 3;
        }

        ShowStep();
    }

    private void ShowStep()
    {
        Dot1.Background = _step >= 1 ? FindResource("Brush.Accent") as System.Windows.Media.Brush : FindResource("Brush.Border") as System.Windows.Media.Brush;
        Dot2.Background = _step >= 2 ? FindResource("Brush.Accent") as System.Windows.Media.Brush : FindResource("Brush.Border") as System.Windows.Media.Brush;
        Dot3.Background = _step >= 3 ? FindResource("Brush.Accent") as System.Windows.Media.Brush : FindResource("Brush.Border") as System.Windows.Media.Brush;

        BackBtn.IsEnabled = _step > 1;
        SkipBtn.Visibility = _step == 3 ? Visibility.Visible : Visibility.Collapsed;
        NextBtn.Content = _step == 3 ? "پایان" : "بعدی";

        StepHost.Content = _step switch
        {
            1 => BuildCompanyStep(),
            2 => BuildFiscalStep(),
            3 => BuildVoucherStep(),
            _ => BuildCompanyStep()
        };
    }

    private UIElement BuildCompanyStep()
    {
        var panel = new StackPanel();
        panel.Children.Add(MakeTitle("قدم ۱ — شرکت خود را معرفی کنید"));
        panel.Children.Add(Caption("نام و کد شرکت را وارد کنید. بعداً می‌توانید شرکت‌های بیشتری اضافه کنید."));
        panel.Children.Add(Label("کد *"));
        _companyCode = Input("SAMPLE");
        panel.Children.Add(_companyCode);
        panel.Children.Add(Label("نام شرکت *"));
        _companyName = Input("شرکت من");
        panel.Children.Add(_companyName);
        return panel;
    }

    private UIElement BuildFiscalStep()
    {
        var panel = new StackPanel();
        panel.Children.Add(MakeTitle("قدم ۲ — سال مالی فعال"));
        panel.Children.Add(Caption("سال جاری شمسی پیش‌فرض است. هر شرکت فقط یک سال فعال دارد."));
        panel.Children.Add(Label("برچسب سال *"));
        _fyLabel = Input(SolarDate.Today.Year.ToString());
        panel.Children.Add(_fyLabel);
        panel.Children.Add(new Border
        {
            Background = FindResource("Brush.ActiveYear") as System.Windows.Media.Brush,
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12),
            Margin = new Thickness(0, 16, 0, 0),
            Child = new TextBlock
            {
                Text = "الگوی شماره‌گذاری: ۱۴۰۵-۰۰۰۰۰۱ (YearPrefix) — بعداً از منوی «شماره‌گذاری» قابل تغییر است تا قبل از اولین سند.",
                TextWrapping = TextWrapping.Wrap,
                Style = (Style)FindResource("Text.Caption")
            }
        });
        return panel;
    }

    private UIElement BuildVoucherStep()
    {
        var panel = new StackPanel();
        panel.Children.Add(MakeTitle("قدم ۳ — شروع سریع"));
        panel.Children.Add(Caption("می‌توانید اولین سند نمونه را بسازید یا بعداً از منوی «ثبت سند» شروع کنید."));
        _createSampleVoucher = new CheckBox
        {
            Content = "یک سند نمونه متوازن (صندوق ← بانک) بساز",
            IsChecked = true,
            Margin = new Thickness(0, 16, 0, 0),
            FontFamily = (System.Windows.Media.FontFamily)FindResource("Font.Persian")
        };
        panel.Children.Add(_createSampleVoucher);
        panel.Children.Add(new Border
        {
            Background = FindResource("Brush.AccentSoft") as System.Windows.Media.Brush,
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12),
            Margin = new Thickness(0, 16, 0, 0),
            Child = new TextBlock
            {
                Text = "نکته: با ثبت اولین سند، الگوی شماره‌گذاری قفل می‌شود.",
                TextWrapping = TextWrapping.Wrap,
                Style = (Style)FindResource("Text.Caption")
            }
        });
        return panel;
    }

    private static TextBlock MakeTitle(string text) => new()
    {
        Text = text,
        Style = (Style)System.Windows.Application.Current.FindResource("Text.Section")
    };

    private static TextBlock Caption(string text) => new()
    {
        Text = text,
        Style = (Style)System.Windows.Application.Current.FindResource("Text.Caption"),
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 6, 0, 16)
    };

    private static TextBlock Label(string text) => new()
    {
        Text = text,
        Style = (Style)System.Windows.Application.Current.FindResource("Text.Caption"),
        Margin = new Thickness(0, 0, 0, 4)
    };

    private static TextBox Input(string defaultValue) => new()
    {
        Text = defaultValue,
        Padding = new Thickness(10, 8, 10, 8),
        FontSize = 14,
        FontFamily = (System.Windows.Media.FontFamily)System.Windows.Application.Current.FindResource("Font.Persian"),
        BorderBrush = (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource("Brush.Border")
    };

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (_step > 1) { _step--; ShowStep(); }
    }

    private void Skip_Click(object sender, RoutedEventArgs e) => Finish(withSample: false);

    private async void Next_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            switch (_step)
            {
                case 1:
                    if (string.IsNullOrWhiteSpace(_companyCode.Text) || string.IsNullOrWhiteSpace(_companyName.Text))
                    {
                        MessageBox.Show("کد و نام شرکت الزامی است.", "قدم ۱");
                        return;
                    }
                    var company = await _companies.CreateAsync(new CreateCompanyRequest(
                        _companyCode.Text.Trim(), _companyName.Text.Trim()));
                    _createdCompanyId = company.Id;
                    _session.SetCompany(company);
                    _step = 2;
                    ShowStep();
                    break;

                case 2:
                    if (!int.TryParse(_fyLabel.Text, out var year) || year < 1200)
                    {
                        MessageBox.Show("برچسب سال معتبر نیست (مثلاً ۱۴۰۵).", "قدم ۲");
                        return;
                    }
                    var fy = await _years.CreateAsync(new CreateFiscalYearRequest(
                        _createdCompanyId!.Value, _fyLabel.Text.Trim(),
                        year, 1, 1, year, 12, 29));
                    await _years.ActivateAsync(fy.Id, _session.UserId ?? 1);
                    _session.SetActiveFiscalYear(await _years.GetActiveAsync(_createdCompanyId.Value));
                    _step = 3;
                    ShowStep();
                    break;

                case 3:
                    Finish(withSample: _createSampleVoucher.IsChecked == true);
                    break;
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ErrorTranslator.ToFarsi(ex), "ویزارد", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>M9: سند نمونه دوخطی صندوق ← بانک (Draft).</summary>
    private async Task CreateSampleVoucherAsync(long companyId)
    {
        var accounts = App.Get<Application.Abstractions.IAccountService>();
        var vouchers = App.Get<Application.Abstractions.IVoucherService>();

        var tree = await accounts.TreeAsync(companyId);
        var flat = new List<Application.DTOs.AccountDto>();
        void Walk(IEnumerable<Application.DTOs.AccountDto> nodes)
        {
            foreach (var n in nodes)
            {
                if (n.IsLeaf) flat.Add(n);
                Walk(n.Children);
            }
        }
        Walk(tree);

        var cash = flat.FirstOrDefault(a => a.Code == "1100") ?? flat.FirstOrDefault();
        var bank = flat.FirstOrDefault(a => a.Code == "1200") ?? flat.Skip(1).FirstOrDefault();
        if (cash is null || bank is null || cash.Id == bank.Id)
            return;

        var fy = _session.ActiveFiscalYear;
        if (fy is null) return;

        await vouchers.CreateAsync(new Application.DTOs.CreateVoucherRequest(
            companyId, fy.Id,
            Domain.Primitives.SolarDate.Today.ToString(),
            Domain.Enums.VoucherKind.Normal,
            "سند نمونه (ویزارد)",
            _session.UserId ?? 1,
            new[]
            {
                new Application.DTOs.VoucherLineInput(bank.Id, 5_000_000, 0),
                new Application.DTOs.VoucherLineInput(cash.Id, 0, 5_000_000)
            }));
    }

    private async void Finish(bool withSample)
    {
        try
        {
            if (_createdCompanyId is long cid)
                await _firstRun.MarkWizardCompletedAsync(cid);

            // M9: ساخت سند نمونه در صورت فعال بودن چک‌باکس
            if (withSample && _createdCompanyId is long cidForSample)
            {
                try
                {
                    await CreateSampleVoucherAsync(cidForSample);
                }
                catch
                {
                    // شکست ساخت نمونه مانع پایان ویزارد نمی‌شود
                }
            }

            DialogResult = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ErrorTranslator.ToFarsi(ex), "پایان ویزارد", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
