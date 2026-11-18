using Microsoft.EntityFrameworkCore;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.Domain.Entities;
using RadOne.Domain.Enums;
using RadOne.Domain.Errors;

namespace RadOne.Infrastructure.Services;

public sealed class ReconcileService : IReconcileService
{
    private readonly Data.RadOneDbContext _db;
    private readonly Audit.IAuditWriter _audit;

    public ReconcileService(Data.RadOneDbContext db, Audit.IAuditWriter audit)
    {
        _db = db;
        _audit = audit;
    }

    public async Task<VoucherLinkDto> LinkAsync(
        long sourceId, long targetId, long actorUserId,
        VoucherLinkType type = VoucherLinkType.Match,
        string? note = null, CancellationToken ct = default)
    {
        var source = await _db.Vouchers.FirstAsync(v => v.Id == sourceId, ct);
        var target = await _db.Vouchers.FirstAsync(v => v.Id == targetId, ct);

        var link = VoucherLink.Create(source.CompanyId, source, target, actorUserId, type, note);
        _db.VoucherLinks.Add(link);

        source.MarkReconciled();
        if (target.State == VoucherState.Posted)
            target.MarkReconciled();

        await _db.SaveChangesAsync(ct);

        await _audit.WriteAsync("RECONCILE_LINK", "VoucherLink", link.Id,
            actorUserId, null, source.CompanyId,
            after: new { Source = source.VoucherNoText, Target = target.VoucherNoText, Type = type.ToString() });

        return new VoucherLinkDto(
            link.Id, link.SourceVoucherId, link.TargetVoucherId,
            target.VoucherNoText, type, note, link.CreatedAt);
    }

    public async Task UnlinkAsync(long linkId, long actorUserId, CancellationToken ct = default)
    {
        var link = await _db.VoucherLinks.FirstAsync(l => l.Id == linkId, ct);
        var source = await _db.Vouchers.FirstAsync(v => v.Id == link.SourceVoucherId, ct);
        var target = await _db.Vouchers.FirstAsync(v => v.Id == link.TargetVoucherId, ct);

        _db.VoucherLinks.Remove(link);
        source.MarkPostedFromReconcile();
        if (target.State == VoucherState.Reconciled)
            target.MarkPostedFromReconcile();

        await _db.SaveChangesAsync(ct);

        await _audit.WriteAsync("RECONCILE_UNLINK", "VoucherLink", linkId,
            actorUserId, null, source.CompanyId,
            before: new { Source = source.VoucherNoText, Target = target.VoucherNoText });
    }
}
