using Microsoft.EntityFrameworkCore;
using RadOne.Domain.Entities;
using RadOne.Domain.Enums;
using RadOne.Domain.Primitives;
using RadOne.Infrastructure.Security;

namespace RadOne.Infrastructure.Data;

/// <summary>
/// ایجاد/به‌روزرسانی اسکیما و داده اولیه (Seed).
/// در M2 از EnsureCreated استفاده می‌شود؛ Migration رسمی در گام بعد.
/// </summary>
public static class DbInitializer
{
    public static async Task InitializeAsync(bool seed = true, CancellationToken ct = default)
    {
        await using var db = DbContextFactory.Create();
        await db.Database.EnsureCreatedAsync(ct);

        if (seed)
            await SeedAsync(db, ct);
    }

    public static async Task SeedAsync(RadOneDbContext db, CancellationToken ct = default)
    {
        // --- کاربر مدیر ---
        if (!await db.Users.AnyAsync(ct))
        {
            db.Users.Add(User.Create(
                "admin",
                "مدیر سیستم",
                PasswordHasher.Hash("RadOne@1405"),
                isSystemAdmin: true));
            await db.SaveChangesAsync(ct);
        }

        // --- شرکت نمونه ---
        var company = await db.Companies.FirstOrDefaultAsync(c => c.Code == "SAMPLE", ct);
        if (company is null)
        {
            company = Company.Create("SAMPLE", "شرکت نمونه رادوان", "شرت نمونه");
            db.Companies.Add(company);
            await db.SaveChangesAsync(ct);
        }

        // --- سال مالی ۱۴۰۵ فعال ---
        var fy = await db.FiscalYears
            .FirstOrDefaultAsync(f => f.CompanyId == company.Id && f.Label == "1405", ct);
        if (fy is null)
        {
            fy = FiscalYear.Create(
                company.Id, "1405",
                new SolarDate(1405, 1, 1),
                new SolarDate(1405, 12, 29));
            db.FiscalYears.Add(fy);
            await db.SaveChangesAsync(ct);
            fy.Activate(actorUserId: 1, anotherActiveExists: false);
            await db.SaveChangesAsync(ct);
        }

        // --- الگوی شماره‌گذاری ---
        if (!await db.NumberingRules.AnyAsync(r => r.CompanyId == company.Id, ct))
        {
            db.NumberingRules.Add(NumberingRule.Create(
                company.Id, NumberingMode.YearPrefix,
                new SolarDate(1405, 1, 1), createdBy: 1,
                padding: 6, prefixFormat: "{year}-"));
            await db.SaveChangesAsync(ct);
        }

        // --- چارت حساب‌ها نمونه ---
        if (!await db.Accounts.AnyAsync(a => a.CompanyId == company.Id, ct))
        {
            SeedChartOfAccounts(db, company.Id);
            await db.SaveChangesAsync(ct);
        }

        // --- طرف حساب نمونه ---
        if (!await db.Parties.AnyAsync(p => p.CompanyId == company.Id, ct))
        {
            db.Parties.Add(Party.Create(company.Id, "صندوق", PartyType.Bank, code: "CASH"));
            db.Parties.Add(Party.Create(company.Id, "بانک ملت", PartyType.Bank, code: "BANK"));
            db.Parties.Add(Party.Create(company.Id, "مشتری نمونه", PartyType.Customer, code: "CUST1"));
            await db.SaveChangesAsync(ct);
        }

        // --- لاگ Seed ---
        if (!await db.AuditLogs.AnyAsync(a => a.EventCode == "SYSTEM_SEED", ct))
        {
            db.AuditLogs.Add(AuditLog.Record(
                "SYSTEM_SEED", "System", null,
                actorUserId: 1, actorUsername: "system",
                companyId: company.Id,
                afterJson: "{\"note\":\"initial seed\"}"));
            await db.SaveChangesAsync(ct);
        }
    }

    private static void SeedChartOfAccounts(RadOneDbContext db, long companyId)
    {
        Account A(string code, string name, AccountType type, AccountNature nature, long? parent = null)
        {
            var a = Account.Create(companyId, code, name, type, nature, parent);
            if (parent is not null)
            {
                // علامت‌گذاری والد غیربرگ
                var p = db.Accounts.Local.FirstOrDefault(x => x.Id == parent)
                    ?? db.Accounts.FirstOrDefault(x => x.Id == parent);
                p?.AddChild();
            }
            db.Accounts.Add(a);
            return a;
        }

        // دارایی
        var assets = A("1000", "دارایی", AccountType.Asset, AccountNature.Debit);
        A("1100", "صندوق", AccountType.Asset, AccountNature.Debit, assets.Id);
        A("1200", "بانک", AccountType.Asset, AccountNature.Debit, assets.Id);
        A("1300", "حساب‌های دریافتنی", AccountType.Asset, AccountNature.Debit, assets.Id);

        // بدهی
        var liab = A("2000", "بدهی", AccountType.Liability, AccountNature.Credit);
        A("2100", "حساب‌های پرداختنی", AccountType.Liability, AccountNature.Credit, liab.Id);
        A("2200", "اسناد پرداختنی", AccountType.Liability, AccountNature.Credit, liab.Id);

        // حقوق صاحبان
        var equity = A("3000", "حقوق صاحبان", AccountType.Equity, AccountNature.Credit);
        A("3100", "سرمایه", AccountType.Equity, AccountNature.Credit, equity.Id);
        A("3200", "سود/زیان انباشته", AccountType.Equity, AccountNature.Credit, equity.Id);

        // درآمد
        var rev = A("4000", "درآمد", AccountType.Revenue, AccountNature.Credit);
        A("4100", "فروش کالا", AccountType.Revenue, AccountNature.Credit, rev.Id);

        // هزینه
        var exp = A("5000", "هزینه", AccountType.Expense, AccountNature.Debit);
        A("5100", "بهای تمام‌شده کالای فروخته‌شده", AccountType.Expense, AccountNature.Debit, exp.Id);
        A("5200", "حقوق و دستمزد", AccountType.Expense, AccountNature.Debit, exp.Id);

        // حساب سود/زیان (برای اختتامیه)
        A("3900", "سود/زیان سال جاری", AccountType.Equity, AccountNature.Credit, equity.Id);
    }
}
