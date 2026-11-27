using Microsoft.EntityFrameworkCore;
using RadOne.Domain.Entities;
using RadOne.Infrastructure.Configurations;

namespace RadOne.Infrastructure.Data;

public class RadOneDbContext : DbContext
{
    public RadOneDbContext(DbContextOptions<RadOneDbContext> options)
        : base(options)
    {
    }

    public DbSet<Company> Companies => Set<Company>();
    public DbSet<User> Users => Set<User>();
    public DbSet<UserCompanyRole> UserCompanyRoles => Set<UserCompanyRole>();
    public DbSet<FiscalYear> FiscalYears => Set<FiscalYear>();
    public DbSet<FiscalYearEvent> FiscalYearEvents => Set<FiscalYearEvent>();
    public DbSet<NumberingRule> NumberingRules => Set<NumberingRule>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Party> Parties => Set<Party>();
    public DbSet<Voucher> Vouchers => Set<Voucher>();
    public DbSet<VoucherLine> VoucherLines => Set<VoucherLine>();
    public DbSet<VoucherLink> VoucherLinks => Set<VoucherLink>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ApprovalLevel> ApprovalLevels => Set<ApprovalLevel>();
    public DbSet<ApprovalFlow> ApprovalFlows => Set<ApprovalFlow>();
    public DbSet<ApprovalStep> ApprovalSteps => Set<ApprovalStep>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<StockMove> StockMoves => Set<StockMove>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(RadOneDbContext).Assembly);

        // فقط یک سال Active به ازای هر شرکت (ایندکس جزئی)
        modelBuilder.Entity<FiscalYear>()
            .HasIndex("CompanyId", "Status")
            .IsUnique()
            .HasFilter("\"Status\" = 'Active'");

        modelBuilder.Entity<NumberingRule>()
            .HasIndex(x => x.CompanyId)
            .IsUnique()
            .HasFilter("\"IsActive\" = TRUE");

        base.OnModelCreating(modelBuilder);
    }
}
