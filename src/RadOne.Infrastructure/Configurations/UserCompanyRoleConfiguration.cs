using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RadOne.Domain.Entities;

namespace RadOne.Infrastructure.Configurations;

public class UserCompanyRoleConfiguration : IEntityTypeConfiguration<UserCompanyRole>
{
    public void Configure(EntityTypeBuilder<UserCompanyRole> b)
    {
        b.ToTable("user_company_roles");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityAlwaysColumn();
        b.Property(x => x.UserId).IsRequired();
        b.Property(x => x.CompanyId);
        b.Property(x => x.RoleCode).HasMaxLength(32).IsRequired();
        b.HasIndex(x => new { x.UserId, x.CompanyId, x.RoleCode }).IsUnique();
        // company_id NULL برای نقش سراسری — unique با NULL در PG مجاز است
    }
}
