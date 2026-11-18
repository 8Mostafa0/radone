using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace RadOne.Infrastructure.Data;

/// <summary>برای ابزار design-time مانند dotnet ef.</summary>
public class RadOneDbContextFactory : IDesignTimeDbContextFactory<RadOneDbContext>
{
    public RadOneDbContext CreateDbContext(string[] args)
    {
        var cs = args.FirstOrDefault() ?? ConnectionStringProvider.Get();
        var options = new DbContextOptionsBuilder<RadOneDbContext>()
            .UseNpgsql(cs)
            .Options;
        return new RadOneDbContext(options);
    }
}
