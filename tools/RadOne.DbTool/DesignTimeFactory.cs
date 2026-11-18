using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using RadOne.Infrastructure.Data;

namespace RadOne.DbTool;

/// <summary>کشف Design-time در پروژه DbTool (اتصال به Infrastructure).</summary>
public class DesignTimeFactory : IDesignTimeDbContextFactory<RadOneDbContext>
{
    public RadOneDbContext CreateDbContext(string[] args)
    {
        var cs = args.FirstOrDefault(a => !a.StartsWith('-') && a.Contains('=')) is null
            ? ConnectionStringProvider.Get()
            : ConnectionStringProvider.Get();

        var options = new DbContextOptionsBuilder<RadOneDbContext>()
            .UseNpgsql(cs)
            .Options;
        return new RadOneDbContext(options);
    }
}
