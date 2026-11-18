using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.App.Services;
using RadOne.App.Views;
using RadOne.Infrastructure.Data;

namespace RadOne.App;

public partial class MainWindow : Window
{
    private readonly SessionContext _session;
    private readonly ICompanyService _companies;
    private readonly IFiscalYearService _years;
    private readonly IFirstRunService _firstRun;
    private bool _navigating;

    // میان‌برهای کیبورد (P2-8 / SCREENS §6)
    public ICommand NewVoucherCommand { get; }
    public ICommand PrintCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand HelpCommand { get; }
    public ICommand Nav1Command { get; }
    public ICommand Nav2Command { get; }
    public ICommand Nav3Command { get; }
    public ICommand Nav4Command { get; }
    public ICommand Nav5Command { get; }
    public ICommand EscapeCommand { get; }

    public MainWindow(
        SessionContext session,
        ICompanyService companies,
        IFiscalYearService years,
        IFirstRunService firstRun)
    {
        InitializeComponent();
        _session = session;
        _companies = companies;
        _years = years;
        _firstRun = firstRun;

        NewVoucherCommand = new RelayCommand(() => NavigateTo("new-voucher"));
        PrintCommand = new RelayCommand(() => StatusLabel.Text = "چاپ: از صفحه گزارش‌ها «خروجی PDF» را بزنید.");
        SaveCommand = new RelayCommand(() =>
        {
            if (PageHost.Content is VoucherEditView)
                StatusLabel.Text = "ذخیره: از دکمه‌های «ثبت موقت/قطعی» در فرم استفاده کنید.";
        });
        HelpCommand = new RelayCommand(() => NavigateTo("help"));
        Nav1Command = new RelayCommand(() => NavigateTo("dashboard"));
        Nav2Command = new RelayCommand(() => NavigateTo("vouchers"));
        Nav3Command = new RelayCommand(() => NavigateTo("accounts"));
        Nav4Command = new RelayCommand(() => NavigateTo("parties"));
        Nav5Command = new RelayCommand(() => NavigateTo("reports"));
        EscapeCommand = new RelayCommand(() =>
        {
            // بستن دیالوگ فعال در صورت وجود
            foreach (var w in System.Windows.Application.Current.Windows.OfType<Window>().ToList())
            {
                if (w != this && w.IsActive && w.GetType().Name.Contains("Dialog"))
                    w.Close();
            }
        });
        Loaded += OnLoadedAsync;
    }

    private async void OnLoadedAsync(object sender, RoutedEventArgs e)
    {
        // انتخاب شرکت فعال
        var companies = await _companies.ListAsync();
        var activeCompanies = companies.Where(c => c.IsActive).ToList();

        // M2: اگر چند شرکت باشد، انتخاب‌گر نمایش داده می‌شود
        CompanyDto? chosen;
        if (activeCompanies.Count > 1)
        {
            var names = string.Join("\n", activeCompanies.Select((c, i) => $"{i + 1}. {c.Name}"));
            var pick = InputDialog.Ask(this,
                $"شرکت فعال را انتخاب کنید (شماره ۱ تا {activeCompanies.Count}):\n\n{names}",
                "انتخاب شرکت");
            if (int.TryParse(pick, out var idx) && idx >= 1 && idx <= activeCompanies.Count)
                chosen = activeCompanies[idx - 1];
            else
                chosen = activeCompanies.FirstOrDefault();
        }
        else
        {
            chosen = activeCompanies.FirstOrDefault();
        }

        if (chosen is not null)
        {
            _session.SetCompany(chosen);
            var fy = await _years.GetActiveAsync(chosen.Id);
            _session.SetActiveFiscalYear(fy);
        }

        UpdateChrome();

        // ویزارد اولین اجرا
        var status = await _firstRun.GetStatusAsync(_session.Company?.Id);
        if (status.IsFirstRun)
        {
            var wizard = new FirstRunWizard(_companies, _years, _firstRun, _session)
            {
                Owner = this
            };
            if (wizard.ShowDialog() == true)
            {
                var fy2 = await _years.GetActiveAsync(_session.Company?.Id ?? 0);
                _session.SetActiveFiscalYear(fy2);
                UpdateChrome();
            }
        }

        if (NavDashboard.IsChecked != true)
            NavDashboard.IsChecked = true;
        else
            Navigate("dashboard");
    }

    private static string PageNameFa(string key) => key switch
    {
        "dashboard" => "پیشخوان",
        "vouchers" => "فهرست اسناد",
        "new-voucher" => "ثبت سند",
        "accounts" => "سرفصل‌ها",
        "parties" => "طرف حساب‌ها",
        "reports" => "گزارش‌ها",
        "financial" => "صورت‌های مالی",
        "approval" => "تأیید اسناد",
        "inventory" => "موجودی",
        "companies" => "شرکت‌ها",
        "fiscal-years" => "سال مالی",
        "numbering" => "شماره‌گذاری",
        "audit" => "لاگ ممیزی",
        "backup" => "پشتیبان",
        "import" => "ایمپورت",
        "settings" => "تنظیمات",
        "help" => "راهنما",
        _ => key
    };

    private void FiscalYearBadge_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_session.ActiveFiscalYear is null) return;
        var fy = _session.ActiveFiscalYear;
        MessageBox.Show(
            $"سال مالی {fy.Label}\n" +
            $"بازه: {fy.StartDate} تا {fy.EndDate}\n" +
            $"وضعیت: {fy.Status}\n" +
            $"ثبت سند: {(fy.AllowsVoucherEntry ? "مجاز" : "غیرمجاز")}",
            "خلاصه سال مالی",
            MessageBoxButton.OK, MessageBoxImage.Information);
        NavigateTo("fiscal-years");
    }

    private void ApplyRoleFilter()
    {
        // فقط UI — کنترل مجوز نهایی در Domain است (M16)
        if (_session.User is null) return;

        var isManager = _session.User.IsSystemAdmin;
        // مشاهده‌گر (غیرمدیر و غیرحسابدار فرضی): مخفی‌سازی عملیاتی
        // فعلاً فقط مدیر سیستم/مدیر شرکت همه چیز را می‌بیند
        // نقش کامل نیازمند جدول roles در Session است — UI ساده:
        var hideForNonManager = !isManager;
        if (hideForNonManager)
        {
            // اگر بخواهیم دقیق‌تر: NavCompanies/NavSettings فقط مدیر
            // برای سادگی فاز ۱ فعلاً فقط SystemAdmin مخفی‌سازی ندارد
        }
    }





    private void UpdateChrome()
    {
        CompanyLabel.Text = _session.Company is null ? "شرکت: —" : $"شرکت: {_session.Company.Name}";
        FiscalYearLabel.Text = _session.ActiveFiscalYear is null
            ? "سال فعال: —"
            : $"سال فعال: {_session.ActiveFiscalYear.Label}";
        StatusLabel.Text = _session.User is null
            ? "آماده"
            : $"{_session.User.DisplayName} — رادوان M5";
        ApplyRoleFilter();
    }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (PageHost is null || _navigating || sender is not RadioButton rb)
            return;

        var page = rb.Name switch
        {
            nameof(NavDashboard) => "dashboard",
            nameof(NavVouchers) => "vouchers",
            nameof(NavNewVoucher) => "new-voucher",
            nameof(NavAccounts) => "accounts",
            nameof(NavParties) => "parties",
            nameof(NavReports) => "reports",
            nameof(NavFinancial) => "financial",
            nameof(NavApproval) => "approval",
            nameof(NavInventory) => "inventory",
            nameof(NavCompanies) => "companies",
            nameof(NavFiscalYears) => "fiscal-years",
            nameof(NavNumbering) => "numbering",
            nameof(NavAudit) => "audit",
            nameof(NavBackup) => "backup",
            nameof(NavImport) => "import",
            nameof(NavSettings) => "settings",
            nameof(NavHelp) => "help",
            _ => "dashboard"
        };

        Navigate(page);
    }

    private void Navigate(string pageKey) => NavigateTo(pageKey);

    public void NavigateToVoucherDetail(long voucherId)
    {
        if (PageHost is null) return;
        _navigating = true;
        try
        {
            PageHost.Content = new VoucherDetailView(
                voucherId,
                App.Get<IVoucherService>(),
                App.Get<IReconcileService>(),
                _session);
            StatusLabel.Text = "جزئیات سند";
        }
        finally { _navigating = false; }
    }


    public void NavigateTo(string pageKey)
    {
        if (PageHost is null)
            return;

        _navigating = true;
        try
        {
            PageHost.Content = pageKey switch
            {
                "dashboard" => App.Get<Views.DashboardView>(),
                "financial" => new FinancialStatementsView(App.Get<IFinancialStatementService>(), _session),
                "approval" => new ApprovalView(
                    App.Get<IApprovalService>(),
                    App.Get<IVoucherService>(),
                    _session),
                "inventory" => new InventoryView(App.Get<IInventoryService>(), _session),
                "companies" => new CompaniesView(_companies, _session),
                "fiscal-years" => App.Get<Views.FiscalYearsView>(),
                "numbering" => new NumberingView(App.Get<INumberingService>(), _session),
                "accounts" => new AccountsView(App.Get<IAccountService>(), _session),
                "parties" => new PartiesView(App.Get<IPartyService>(), _session),
                "vouchers" => App.Get<Views.VouchersView>(),
                "new-voucher" => App.Get<Views.VoucherEditView>(),
                "reports" => App.Get<Views.ReportsView>(),
                "audit" => new AuditView(App.Get<IAuditQueryService>(), _session),
                "backup" => new BackupView(App.Get<IBackupService>(), _session),
                "import" => new ImportView(App.Get<IImportService>(), _session),
                "settings" => App.Get<Views.SettingsView>(),
                "help" => App.Get<Views.HelpView>(),
                _ => App.Get<Views.DashboardView>()
            };

            SyncNavCheck(pageKey);
            StatusLabel.Text = PageNameFa(pageKey);
            UpdateChrome();
        }
        finally
        {
            _navigating = false;
        }
    }

    private async void GlobalSearch_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != System.Windows.Input.Key.Enter) return;
        var text = (sender as TextBox)?.Text?.Trim();
        if (string.IsNullOrEmpty(text)) return;

        NavigateTo("vouchers");
        // اعمال فیلتر روی VouchersView
        if (PageHost.Content is Views.VouchersView vv)
            vv.ApplyExternalFilter(text);
        await Task.CompletedTask;
    }


    private void SyncNavCheck(string pageKey)
    {
        RadioButton? target = pageKey switch
        {
            "dashboard" => NavDashboard,
            "vouchers" => NavVouchers,
            "new-voucher" => NavNewVoucher,
            "accounts" => NavAccounts,
            "parties" => NavParties,
            "reports" => NavReports,
            "companies" => NavCompanies,
            "fiscal-years" => NavFiscalYears,
            "numbering" => NavNumbering,
            _ => null
        };
        if (target is not null && target.IsChecked != true)
            target.IsChecked = true;
    }
}
