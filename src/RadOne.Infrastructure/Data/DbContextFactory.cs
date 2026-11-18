using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace RadOne.Infrastructure.Data;

/// <summary>
/// خواندن connection string از connection.json یا متغیر محیطی RADONE_CONNECTION.
/// </summary>
public static class ConnectionStringProvider
{
    public const string EnvVar = "RADONE_CONNECTION";
    public const string JsonKey = "ConnectionStrings:RadOne";

    public static string Get(string? basePath = null)
    {
        var fromEnv = Environment.GetEnvironmentVariable(EnvVar);
        if (!string.IsNullOrWhiteSpace(fromEnv))
            return fromEnv;

        basePath ??= AppContext.BaseDirectory;
        var config = new ConfigurationBuilder()
            .SetBasePath(basePath)
            .AddJsonFile("connection.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var cs = config[JsonKey];
        if (string.IsNullOrWhiteSpace(cs))
            throw new InvalidOperationException(
                "اتصال دیتابیس پیدا نشد. فایل connection.json یا متغیر RADONE_CONNECTION را تنظیم کنید.");

        return cs;
    }

    public static string GetTest(string? basePath = null)
    {
        basePath ??= AppContext.BaseDirectory;
        var config = new ConfigurationBuilder()
            .SetBasePath(basePath)
            .AddJsonFile("connection.json", optional: true)
            .Build();
        return config["ConnectionStrings:RadOneTest"]
            ?? throw new InvalidOperationException("اتصال دیتابیس تست یافت نشد.");
    }
}

public static class DbContextFactory
{
    public static RadOneDbContext Create(string? connectionString = null)
    {
        var cs = connectionString ?? ConnectionStringProvider.Get();
        var options = new DbContextOptionsBuilder<RadOneDbContext>()
            .UseNpgsql(cs)
            .Options;
        return new RadOneDbContext(options);
    }

    public static RadOneDbContext CreateForDb(string databaseName)
    {
        var cs = ConnectionStringProvider.Get();
        var b = new NpgsqlConnectionStringBuilder(cs) { Database = databaseName };
        var options = new DbContextOptionsBuilder<RadOneDbContext>()
            .UseNpgsql(b.ConnectionString)
            .Options;
        return new RadOneDbContext(options);
    }
}
