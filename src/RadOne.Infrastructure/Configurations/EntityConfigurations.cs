using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RadOne.Domain.Entities;
using RadOne.Infrastructure.Converters;

namespace RadOne.Infrastructure.Configurations;

public class CompanyConfiguration : IEntityTypeConfiguration<Company>
{
    public void Configure(EntityTypeBuilder<Company> b)
    {
        b.ToTable("companies");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityAlwaysColumn();
        b.Property(x => x.Code).HasMaxLength(32).IsRequired();
        b.HasIndex(x => x.Code).IsUnique();
        b.Property(x => x.Name).HasMaxLength(128).IsRequired();
        b.Property(x => x.LegalName).HasMaxLength(256);
        b.Property(x => x.EconomicCode).HasMaxLength(32);
        b.Property(x => x.Address).HasMaxLength(512);
        b.Property(x => x.Phone).HasMaxLength(32);
        b.Property(x => x.IsActive).HasDefaultValue(true);
    }
}

public class FiscalYearConfiguration : IEntityTypeConfiguration<FiscalYear>
{
    public void Configure(EntityTypeBuilder<FiscalYear> b)
    {
        b.ToTable("fiscal_years");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityAlwaysColumn();
        b.Property(x => x.CompanyId).IsRequired();
        b.Property(x => x.Label).HasMaxLength(32).IsRequired();
        b.HasIndex(x => new { x.CompanyId, x.Label }).IsUnique();

        b.Property(x => x.StartDate)
            .HasConversion(new SolarDateToIntConverter())
            .HasColumnName("start_date");
        b.Property(x => x.EndDate)
            .HasConversion(new SolarDateToIntConverter())
            .HasColumnName("end_date");

        b.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(24)
            .IsRequired();
        b.HasIndex(x => x.Status);

        b.Ignore(x => x.Events);
        b.Ignore(x => x.AllowsVoucherEntry);

        // مجموعه خصوصی _events
        b.HasMany(typeof(FiscalYearEvent), "_events")
            .WithOne()
            .HasForeignKey("FiscalYearId")
            .OnDelete(DeleteBehavior.Cascade);
        b.Navigation("_events").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public class FiscalYearEventConfiguration : IEntityTypeConfiguration<FiscalYearEvent>
{
    public void Configure(EntityTypeBuilder<FiscalYearEvent> b)
    {
        b.ToTable("fiscal_year_events");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityAlwaysColumn();
        b.Property(x => x.FiscalYearId).IsRequired();
        b.Property(x => x.CompanyId).IsRequired();
        b.Property(x => x.FromStatus).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.ToStatus).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.ActorUserId).IsRequired();
        b.Property(x => x.Reason);
        b.HasIndex(x => new { x.FiscalYearId, x.OccurredAt });
    }
}

public class NumberingRuleConfiguration : IEntityTypeConfiguration<NumberingRule>
{
    public void Configure(EntityTypeBuilder<NumberingRule> b)
    {
        b.ToTable("numbering_rules");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityAlwaysColumn();
        b.Property(x => x.CompanyId).IsRequired();
        b.Property(x => x.Mode).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.PrefixFormat).HasMaxLength(64);
        b.Property(x => x.Padding).HasDefaultValue(6);
        b.Property(x => x.IsActive).HasDefaultValue(true);
        b.Property(x => x.EffectiveFrom)
            .HasConversion(new SolarDateToIntConverter())
            .HasColumnName("effective_from");
        b.Property(x => x.ChangeReason).HasMaxLength(256);
        b.HasIndex(x => x.CompanyId);
    }
}

public class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> b)
    {
        b.ToTable("accounts");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityAlwaysColumn();
        b.Property(x => x.CompanyId).IsRequired();
        b.Property(x => x.ParentId);
        b.Property(x => x.Code).HasMaxLength(32).IsRequired();
        b.HasIndex(x => new { x.CompanyId, x.Code }).IsUnique();
        b.Property(x => x.Name).HasMaxLength(128).IsRequired();
        b.Property(x => x.NameEn).HasMaxLength(128);
        b.Property(x => x.AccountType).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Nature).HasConversion<string>().HasMaxLength(8);
        b.Property(x => x.IsLeaf).HasDefaultValue(true);
        b.Property(x => x.IsActive).HasDefaultValue(true);
        b.Property(x => x.SortOrder).HasDefaultValue(0);
        b.HasIndex(x => new { x.CompanyId, x.ParentId });
        b.Ignore(x => x.IsProfitAndLoss);
        b.Ignore(x => x.IsPermanent);
    }
}

public class PartyConfiguration : IEntityTypeConfiguration<Party>
{
    public void Configure(EntityTypeBuilder<Party> b)
    {
        b.ToTable("parties");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityAlwaysColumn();
        b.Property(x => x.CompanyId).IsRequired();
        b.Property(x => x.Code).HasMaxLength(32);
        b.Property(x => x.Name).HasMaxLength(128).IsRequired();
        b.HasIndex(x => new { x.CompanyId, x.Code }).IsUnique()
            .HasFilter("\"Code\" IS NOT NULL");
        b.Property(x => x.PartyType).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.EconomicCode).HasMaxLength(32);
        b.Property(x => x.Phone).HasMaxLength(32);
        b.Property(x => x.Address).HasMaxLength(512);
        b.Property(x => x.DefaultAccountId);
        b.Property(x => x.IsActive).HasDefaultValue(true);
        b.HasIndex(x => new { x.CompanyId, x.Name });
        b.HasIndex(x => new { x.CompanyId, x.PartyType });
    }
}

public class VoucherConfiguration : IEntityTypeConfiguration<Voucher>
{
    public void Configure(EntityTypeBuilder<Voucher> b)
    {
        b.ToTable("vouchers");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityAlwaysColumn();
        b.Property(x => x.CompanyId).IsRequired();
        b.Property(x => x.FiscalYearId).IsRequired();
        b.Property(x => x.VoucherNo).IsRequired();
        b.Property(x => x.VoucherNoText).HasMaxLength(32).IsRequired();
        b.HasIndex(x => new { x.CompanyId, x.FiscalYearId, x.VoucherNo }).IsUnique();
        b.HasIndex(x => new { x.CompanyId, x.VoucherNoText }).IsUnique();

        b.Property(x => x.VoucherDate)
            .HasConversion(new SolarDateToIntConverter())
            .HasColumnName("voucher_date");
        b.HasIndex(x => x.VoucherDate);

        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.State).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Description).HasMaxLength(512);
        b.Property(x => x.TotalDebit).HasConversion(new MoneyConverter()).HasPrecision(18, 2);
        b.Property(x => x.TotalCredit).HasConversion(new MoneyConverter()).HasPrecision(18, 2);
        b.Property(x => x.ReferenceVoucherId);
        b.Property(x => x.Origin).HasMaxLength(16).HasDefaultValue("Manual");
        b.HasIndex(x => new { x.CompanyId, x.State });
        b.HasIndex(x => new { x.CompanyId, x.Kind });

        b.Ignore(x => x.Lines);
        b.Ignore(x => x.IsPosted);

        b.HasMany(typeof(VoucherLine), "_lines")
            .WithOne()
            .HasForeignKey("VoucherId")
            .OnDelete(DeleteBehavior.Cascade);
        b.Navigation("_lines").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public class VoucherLineConfiguration : IEntityTypeConfiguration<VoucherLine>
{
    public void Configure(EntityTypeBuilder<VoucherLine> b)
    {
        b.ToTable("voucher_lines");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityAlwaysColumn();
        b.Property(x => x.VoucherId).IsRequired();
        b.Property(x => x.LineNo).IsRequired();
        b.HasIndex(x => new { x.VoucherId, x.LineNo }).IsUnique();
        b.Property(x => x.AccountId).IsRequired();
        b.Property(x => x.PartyId);
        b.Property(x => x.Debit).HasConversion(new MoneyConverter()).HasPrecision(18, 2);
        b.Property(x => x.Credit).HasConversion(new MoneyConverter()).HasPrecision(18, 2);
        b.Property(x => x.Description).HasMaxLength(512);
        b.HasIndex(x => x.AccountId);
        b.HasIndex(x => x.PartyId);
    }
}

public class VoucherLinkConfiguration : IEntityTypeConfiguration<VoucherLink>
{
    public void Configure(EntityTypeBuilder<VoucherLink> b)
    {
        b.ToTable("voucher_links");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityAlwaysColumn();
        b.Property(x => x.CompanyId).IsRequired();
        b.Property(x => x.SourceVoucherId).IsRequired();
        b.Property(x => x.TargetVoucherId).IsRequired();
        b.HasIndex(x => new { x.SourceVoucherId, x.TargetVoucherId }).IsUnique();
        b.HasIndex(x => x.TargetVoucherId);
        b.Property(x => x.LinkType).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.Note).HasMaxLength(512);
    }
}

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        b.ToTable("audit_logs");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityAlwaysColumn();
        b.Property(x => x.OccurredAt).IsRequired();
        b.Property(x => x.ActorUserId);
        b.Property(x => x.ActorUsername).HasMaxLength(64);
        b.Property(x => x.CompanyId);
        b.Property(x => x.EntityType).HasMaxLength(64).IsRequired();
        b.Property(x => x.EntityId);
        b.Property(x => x.EventCode).HasMaxLength(64).IsRequired();
        b.Property(x => x.BeforeJson);
        b.Property(x => x.AfterJson);
        b.Property(x => x.CorrelationId).HasMaxLength(64);
        b.Property(x => x.DeviceInfo).HasMaxLength(256);
        b.HasIndex(x => x.OccurredAt);
        b.HasIndex(x => new { x.EventCode, x.OccurredAt });
        b.HasIndex(x => new { x.CompanyId, x.OccurredAt });
        b.HasIndex(x => new { x.ActorUserId, x.OccurredAt });
    }
}
