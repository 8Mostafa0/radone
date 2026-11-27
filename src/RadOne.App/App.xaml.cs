using System.Windows;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RadOne.App.Services;
using RadOne.App.Views;
using RadOne.Infrastructure;
using RadOne.Infrastructure.Data;
using WpfApplication = System.Windows.Application;

namespace RadOne.App;

public partial class App : WpfApplication
{
    private static ServiceProvider? _services;

    public static IServiceProvider Services =>
        _services ?? throw new InvalidOperationException("DI هنوز راه‌اندازی نشده.");

    public static T Get<T>() where T : notnull => Services.GetRequiredService<T>();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        RadOne.App.Services.SafeLoad.AttachGlobalHandler(this);
        RadOne.App.Services.PersianFormat.ApplyCulture();
        UiPreferences.Load().Apply();

        var sc = new ServiceCollection();
        sc.AddDbContext<RadOneDbContext>(options =>
        {
            var cs = ConnectionStringProvider.Get();
            options.UseNpgsql(cs);
        }, ServiceLifetime.Transient);
        sc.AddLogging(b => b.AddConsole().SetMinimumLevel(LogLevel.Warning));
        sc.AddSingleton<SessionContext>();

        sc.AddTransient<RadOne.App.ViewModels.VoucherEditViewModel>();
        sc.AddTransient<RadOne.App.ViewModels.VouchersViewModel>();
        sc.AddTransient<RadOne.App.ViewModels.FiscalYearsViewModel>();
        sc.AddTransient<Views.VoucherEditView>();
        sc.AddTransient<Views.VouchersView>();
        sc.AddTransient<Views.FiscalYearsView>();
        sc.AddTransient<Views.DashboardView>();
        sc.AddTransient<Views.ReportsView>();
        sc.AddTransient<Views.SettingsView>();
        sc.AddTransient<Views.HelpView>();
        sc.AddTransient<Views.AuditView>();
        sc.AddTransient<Views.BackupView>();
        sc.AddTransient<Views.ImportView>();
        sc.AddTransient<Views.CompaniesView>();
        sc.AddTransient<Views.AccountsView>();
        sc.AddTransient<Views.PartiesView>();
        sc.AddTransient<Views.NumberingView>();
        sc.AddTransient<Views.ApprovalView>();
        sc.AddTransient<Views.InventoryView>();
        sc.AddTransient<Views.FinancialStatementsView>();
        sc.AddTransient<Views.CashFlowView>();
        sc.AddTransient<Views.VoucherDetailView>();
        sc.AddRadOneInfrastructure();
        sc.AddSingleton<LoginWindow>();
        sc.AddTransient<MainWindow>();
        _services = sc.BuildServiceProvider();

        try
        {
            using var scope = _services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<RadOneDbContext>();
            db.Database.EnsureCreated();
        }
        catch (Exception)
        {
            MessageBox.Show(
                "اتصال به دیتابیس برقرار نشد.\n\nتنظیمات connection.json را بررسی کنید.",
                "رادوان — خطا",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }

        var login = Get<LoginWindow>();
        MainWindow = login;
        login.Show();
        StartScheduledBackup();
    }

    /// <summary>فاز۲: پشتیبان خودکار هر ۲۴ ساعت (ساده، بدون Host).</summary>
    private static void StartScheduledBackup()
    {
        _ = Task.Run(async () =>
        {
            while (true)
            {
                await Task.Delay(TimeSpan.FromHours(24));
                try
                {
                    using var scope = Services.CreateScope();
                    var backup = scope.ServiceProvider.GetRequiredService<Application.Abstractions.IBackupService>();
                    await backup.BackupNowAsync(new Application.DTOs.CreateBackupRequest(0, "خودکار"));
                }
                catch { /* بی‌صدا — در صورت نیاز لاگ بعدی */ }
            }
        });
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        base.OnExit(e);
    }
}
