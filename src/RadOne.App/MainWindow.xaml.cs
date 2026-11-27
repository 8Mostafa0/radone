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
        "cash-flow" => "جریان وجوه",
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

    /// <summary>
    /// فیلتر ناوبری بر اساس نقش (M16 — فقط UI).
    /// کنترل مجوز نهایی همچنان در Domain/Application است.
    /// طبق DESIGN.md §7: غیرمدیر آیتم‌های مدیریتی را نمی‌بیند.
    /// </summary>
    private void ApplyRoleFilter()
    {
        if (_session.User is null) return;

        // نقش واقعی از user_company_roles (در Session) + fallback ادمین
        var role = _session.RoleCode;
        var fullAccess = _session.User.IsSystemAdmin || role is "SYSTEM_ADMIN" or "COMPANY_MANAGER";
        var canEntry = fullAccess || role is "ACCOUNTANT" or "ENTRY_USER";
        var canViewOnly = !canEntry;

        // مخفی‌سازی آیتم‌های مدیریتی برای غیرمدیر
        NavCompanies.Visibility = fullAccess ? Visibility.Visible : Visibility.Collapsed;
        NavFiscalYears.Visibility = fullAccess ? Visibility.Visible : Visibility.Collapsed;
        NavNumbering.Visibility = fullAccess ? Visibility.Visible : Visibility.Collapsed;
        NavAudit.Visibility = fullAccess ? Visibility.Visible : Visibility.Collapsed;
        NavBackup.Visibility = fullAccess ? Visibility.Visible : Visibility.Collapsed;
        NavImport.Visibility = fullAccess ? Visibility.Visible : Visibility.Collapsed;
        NavSettings.Visibility = fullAccess ? Visibility.Visible : Visibility.Collapsed;
        // مشاهده‌گر: ثبت سند/تأیید/موجودی مخفی
        NavNewVoucher.Visibility = canEntry ? Visibility.Visible : Visibility.Collapsed;
        NavApproval.Visibility = canEntry ? Visibility.Visible : Visibility.Collapsed;
        NavInventory.Visibility = canEntry || fullAccess ? Visibility.Visible : Visibility.Collapsed;
    }





    private void UpdateChrome()
    {
        CompanyLabel.Text = _session.Company is null ? "شرکت: —" : $"شرکت: {_session.Company.Name}";
        FiscalYearLabel.Text = _session.ActiveFiscalYear is null
            ? "سال فعال: —"
            : $"سال فعال: {_session.ActiveFiscalYear.Label}";
        StatusLabel.Text = _session.User is null
            ? "آماده"
            : $"{_session.User.DisplayName} — رادوان";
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
                        nameof(NavCashFlow) => "cash-flow",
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
                "financial" => App.Get<Views.FinancialStatementsView>(),
                "cash-flow" => App.Get<Views.CashFlowView>(),
                "approval" => App.Get<Views.ApprovalView>(),
                "inventory" => App.Get<Views.InventoryView>(),
                "companies" => App.Get<Views.CompaniesView>(),
                "fiscal-years" => App.Get<Views.FiscalYearsView>(),
                "numbering" => App.Get<Views.NumberingView>(),
                "accounts" => App.Get<Views.AccountsView>(),
                "parties" => App.Get<Views.PartiesView>(),
                "vouchers" => App.Get<Views.VouchersView>(),
                "new-voucher" => App.Get<Views.VoucherEditView>(),
                "reports" => App.Get<Views.ReportsView>(),
                "audit" => App.Get<Views.AuditView>(),
                "backup" => App.Get<Views.BackupView>(),
                "import" => App.Get<Views.ImportView>(),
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


    /// <summary>نگاشت مشترک کلید صفحه → آیتم ناوبری (B1 — همه ۱۷ کلید).</summary>
    private RadioButton? NavTargetFor(string pageKey) => pageKey switch
    {
        "dashboard" => NavDashboard,
        "vouchers" => NavVouchers,
        "new-voucher" => NavNewVoucher,
        "accounts" => NavAccounts,
        "parties" => NavParties,
        "reports" => NavReports,
        "financial" => NavFinancial,
        "cash-flow" => NavCashFlow,
        "approval" => NavApproval,
        "inventory" => NavInventory,
        "companies" => NavCompanies,
        "fiscal-years" => NavFiscalYears,
        "numbering" => NavNumbering,
        "audit" => NavAudit,
        "backup" => NavBackup,
        "import" => NavImport,
        "settings" => NavSettings,
        "help" => NavHelp,
        _ => null
    };

    private void SyncNavCheck(string pageKey)
    {
        var target = NavTargetFor(pageKey);
        if (target is not null && target.IsChecked != true)
            target.IsChecked = true;
    }
}
