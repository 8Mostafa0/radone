using Microsoft.EntityFrameworkCore;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.Domain.Entities;
using RadOne.Domain.Primitives;

namespace RadOne.Infrastructure.Services;

public sealed class NumberingService : INumberingService
{
    private readonly Data.RadOneDbContext _db;
    private readonly Audit.IAuditWriter _audit;

    public NumberingService(Data.RadOneDbContext db, Audit.IAuditWriter audit)
    {
        _db = db;
        _audit = audit;
    }

    public async Task<NumberingRuleDto?> GetActiveAsync(long companyId, CancellationToken ct = default)
    {
        var rule = await _db.NumberingRules.AsNoTracking()
            .FirstOrDefaultAsync(r => r.CompanyId == companyId && r.IsActive, ct);
        if (rule is null)
            return null;

        var locked = await IsLockedAsync(companyId, ct);
        return Map(rule, locked);
    }

    public async Task<bool> IsLockedAsync(long companyId, CancellationToken ct = default)
    {
        return await _db.Vouchers.AnyAsync(
            v => v.CompanyId == companyId && v.DeletedAt == null, ct);
    }

    public async Task<NumberingRuleDto> ChangeAsync(
        long companyId,
        ChangeNumberingRequest request,
        long actorUserId,
        CancellationToken ct = default)
    {
        var current = await _db.NumberingRules
            .FirstAsync(r => r.CompanyId == companyId && r.IsActive, ct);

        var actor = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == actorUserId, ct);
        var isManager = actor?.IsSystemAdmin == true || request.ActorIsManager;

        var locked = await IsLockedAsync(companyId, ct);
        var before = new { current.Mode, current.Padding, current.PrefixFormat };

        var next = NumberingRule.Change(
            current,
            request.Mode,
            current.EffectiveFrom,
            actorUserId,
            locked,
            isManager,
            request.Reason,
            request.Padding,
            request.PrefixFormat);

        current.DeactivateForChange();
        _db.NumberingRules.Add(next);
        await _db.SaveChangesAsync(ct);

        await _audit.WriteAsync(
            "NUMBERING_CHANGE", "NumberingRule", next.Id,
            actorUserId, actor?.Username, companyId,
            before, new { next.Mode, next.Padding, next.PrefixFormat, Reason = request.Reason });

        return Map(next, locked);
    }

    private static NumberingRuleDto Map(NumberingRule r, bool locked) => new(
        r.Id, r.CompanyId, r.Mode, r.Padding, r.PrefixFormat,
        r.IsActive, locked, r.EffectiveFrom.ToString(), r.ChangeReason);
}
