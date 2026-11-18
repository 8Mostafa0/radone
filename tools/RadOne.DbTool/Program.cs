using Microsoft.EntityFrameworkCore;
using Npgsql;
using RadOne.Infrastructure.Data;

// ابزار مدیریت دیتابیس رادوان
// استفاده:
//   RadOne.DbTool init          → ایجاد اسکیما + Seed
//   RadOne.DbTool test          → تست اتصال
//   RadOne.DbTool migrate-list  → لیست Migrationها (اگر موجود)

var cmd = args.FirstOrDefault()?.ToLowerInvariant() ?? "help";

try
{
    switch (cmd)
    {
        case "init":
            Console.WriteLine("در حال ایجاد/بررسی اسکیما...");
            await DbInitializer.InitializeAsync(seed: true);
            Console.WriteLine("✓ اسکیما و Seed انجام شد.");
            await PrintSummaryAsync();
            break;

        case "seed":
            await using (var db = DbContextFactory.Create())
            {
                await DbInitializer.SeedAsync(db);
            }
            Console.WriteLine("✓ Seed انجام شد.");
            break;

        case "test":
        {
            var cs = ConnectionStringProvider.Get();
            Console.WriteLine($"Connection: {Mask(cs)}");
            await using var db = DbContextFactory.Create();
            var can = await db.Database.CanConnectAsync();
            Console.WriteLine(can ? "✓ اتصال برقرار است." : "✗ اتصال برقرار نشد.");
            if (can)
                await PrintSummaryAsync();
            break;
        }

        case "drop":
            Console.WriteLine("هشدار: همه داده‌ها حذف می‌شود. تایید: DROP");
            var confirm = Console.ReadLine();
            if (confirm != "DROP")
            {
                Console.WriteLine("لغو شد.");
                break;
            }
            await using (var db = DbContextFactory.Create())
            {
                await db.Database.EnsureDeletedAsync();
            }
            Console.WriteLine("✓ دیتابیس حذف شد.");
            break;

        default:
            Console.WriteLine("RadOne DbTool");
            Console.WriteLine("  init         ایجاد اسکیما + Seed");
            Console.WriteLine("  seed         فقط Seed");
            Console.WriteLine("  test         تست اتصال");
            Console.WriteLine("  drop         حذف کامل دیتابیس (تایید لازم)");
            break;
    }
}
catch (Exception ex)
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine($"✗ خطا: {ex.Message}");
    if (ex.InnerException is not null)
        Console.WriteLine($"  {ex.InnerException.Message}");
    Console.ResetColor();
    return 1;
}

return 0;

static string Mask(string cs)
{
    try
    {
        var b = new NpgsqlConnectionStringBuilder(cs);
        if (!string.IsNullOrEmpty(b.Password))
            b.Password = "***";
        return b.ConnectionString;
    }
    catch
    {
        return "(connection string)";
    }
}

static async Task PrintSummaryAsync()
{
    await using var db = DbContextFactory.Create();
    var companies = await db.Companies.CountAsync();
    var users = await db.Users.CountAsync();
    var fys = await db.FiscalYears.CountAsync();
    var accounts = await db.Accounts.CountAsync();
    var vouchers = await db.Vouchers.CountAsync();
    Console.WriteLine($"  شرکت‌ها: {companies} | کاربران: {users} | سال مالی: {fys}");
    Console.WriteLine($"  سرفصل‌ها: {accounts} | اسناد: {vouchers}");
}
