using Microsoft.Extensions.DependencyInjection;
using RadOne.Application.Abstractions;
using RadOne.Infrastructure.Audit;
using RadOne.Infrastructure.Services;

namespace RadOne.Infrastructure;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddRadOneInfrastructure(this IServiceCollection services)
    {
        services.AddScoped<IAuditWriter, EfAuditWriter>();
        services.AddScoped<ICompanyService, CompanyService>();
        services.AddScoped<IFiscalYearService, FiscalYearService>();
        services.AddScoped<INumberingService, NumberingService>();
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<IPartyService, PartyService>();
        services.AddScoped<IVoucherService, VoucherService>();
        services.AddScoped<IReconcileService, ReconcileService>();
        services.AddScoped<IAutoVoucherService, AutoVoucherAppService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IAuditQueryService, AuditQueryService>();
        services.AddScoped<IBackupService, BackupService>();
        services.AddScoped<IImportService, ImportService>();
        services.AddScoped<IPermissionService, PermissionService>();
        services.AddScoped<IFinancialStatementService, FinancialStatementService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IApprovalService, ApprovalService>();
        services.AddScoped<IInventoryService, InventoryService>();
        services.AddScoped<Numbering.VoucherNumberAllocator>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IFirstRunService, FirstRunService>();
        return services;
    }
}
