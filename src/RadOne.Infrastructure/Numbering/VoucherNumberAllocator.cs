using Microsoft.EntityFrameworkCore;
using RadOne.Domain.Entities;
using RadOne.Domain.Enums;

namespace RadOne.Infrastructure.Numbering;

/// <summary>
/// شماره‌گذاری امن در شبکه با PostgreSQL Advisory Lock.
/// قفل تراکنش تا ثبت سند نگه داشته می‌شود تا شماره تکراری ندهد.
/// </summary>
public sealed class VoucherNumberAllocator
{
    private readonly Data.RadOneDbContext _db;

    public VoucherNumberAllocator(Data.RadOneDbContext db) => _db = db;

    /// <summary>
    /// صدور شماره + ثبت سند Draft در یک تراکنش با قفل سراسری شرکت.
    /// </summary>
    public async Task<(long Number, string Text, long VoucherId)> AllocateAndSaveAsync(
        Voucher draft,
        NumberingRule rule,
        int displayYear,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(rule);

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        var lockKey = LockKeyForCompany(draft.CompanyId);
        await _db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock({lockKey})",
            ct);

        var query = _db.Vouchers
            .AsNoTracking()
            .Where(v => v.CompanyId == draft.CompanyId && v.DeletedAt == null);

        if (rule.Mode != NumberingMode.Continuous)
            query = query.Where(v => v.FiscalYearId == draft.FiscalYearId);

        var max = await query
            .Select(v => (long?)v.VoucherNo)
            .MaxAsync(ct) ?? 0;

        var number = max + 1;
        var text = rule.Format(number, displayYear);
        draft.AssignNumber(number, text);

        _db.Vouchers.Add(draft);
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return (number, text, draft.Id);
    }

    /// <summary>فقط محاسبه شماره (بدون ثبت) — برای پیش‌نمایش UI.</summary>
    public async Task<(long Number, string Text)> PeekNextAsync(
        long companyId,
        long fiscalYearId,
        NumberingRule rule,
        int displayYear,
        CancellationToken ct = default)
    {
        var query = _db.Vouchers
            .AsNoTracking()
            .Where(v => v.CompanyId == companyId && v.DeletedAt == null);

        if (rule.Mode != NumberingMode.Continuous)
            query = query.Where(v => v.FiscalYearId == fiscalYearId);

        var max = await query.Select(v => (long?)v.VoucherNo).MaxAsync(ct) ?? 0;
        var number = max + 1;
        return (number, rule.Format(number, displayYear));
    }

    public static long LockKeyForCompany(long companyId)
    {
        unchecked
        {
            var hash = (int)(companyId * 397) & int.MaxValue;
            return 1_000_000_000L + hash;
        }
    }
}
