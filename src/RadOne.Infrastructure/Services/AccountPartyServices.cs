using Microsoft.EntityFrameworkCore;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.Domain.Entities;
using RadOne.Domain.Errors;
using RadOne.Domain.Primitives;

namespace RadOne.Infrastructure.Services;

public sealed class AccountService : IAccountService
{
    private readonly Data.RadOneDbContext _db;
    private readonly Audit.IAuditWriter _audit;

    public AccountService(Data.RadOneDbContext db, Audit.IAuditWriter audit)
    {
        _db = db;
        _audit = audit;
    }

    public async Task<IReadOnlyList<AccountDto>> TreeAsync(long companyId, CancellationToken ct = default)
    {
        var all = await _db.Accounts.AsNoTracking()
            .Where(a => a.CompanyId == companyId)
            .OrderBy(a => a.SortOrder)
            .ThenBy(a => a.Code)
            .ToListAsync(ct);

        var lookup = all.ToDictionary(a => a.Id);
        var children = all.GroupBy(a => a.ParentId ?? 0)
            .ToDictionary(g => g.Key, g => g.ToList());

        AccountDto Build(Account a)
        {
            var kids = children.TryGetValue(a.Id, out var list)
                ? list.Select(Build).ToList()
                : new List<AccountDto>();
            return new AccountDto(
                a.Id, a.ParentId, a.Code, a.Name, a.NameEn,
                a.AccountType, a.Nature, a.IsLeaf, a.IsActive, a.SortOrder, kids);
        }

        return children.TryGetValue(0, out var roots)
            ? roots.Select(Build).ToList()
            : all.Where(a => a.ParentId is null).Select(Build).ToList();
    }

    public async Task<AccountDto> CreateAsync(CreateAccountRequest request, CancellationToken ct = default)
    {
        var account = Account.Create(
            request.CompanyId, request.Code, request.Name,
            request.AccountType, request.Nature, request.ParentId);

        if (!string.IsNullOrWhiteSpace(request.NameEn))
            account.UpdateNameEn(request.NameEn);

        // علامت‌گذاری والد به‌عنوان غیربرگ
        if (request.ParentId is long parentId)
        {
            var parent = await _db.Accounts.FirstOrDefaultAsync(a => a.Id == parentId, ct)
                ?? throw new DomainException(ErrorCodes.AccountCodeRequired, "والد یافت نشد.");
            if (parent.CompanyId != request.CompanyId)
                throw new DomainException(ErrorCodes.NotAuthorized, "والد متعلق به شرکت دیگر است.");
            if (parent.IsLeaf)
                parent.AddChild();
        }

        _db.Accounts.Add(account);
        await _db.SaveChangesAsync(ct);

        await _audit.WriteAsync("ACCOUNT_CREATE", "Account", account.Id,
            null, null, request.CompanyId,
            after: new { account.Code, account.Name, Type = account.AccountType.ToString() });

        return await MapAsync(account, ct);
    }

    public async Task<AccountDto> UpdateAsync(UpdateAccountRequest request, CancellationToken ct = default)
    {
        var account = await _db.Accounts.FirstAsync(a => a.Id == request.Id, ct);
        var before = new { account.Name, account.NameEn };

        account.UpdateName(request.Name);
        if (!string.IsNullOrWhiteSpace(request.NameEn) || request.NameEn is null)
            account.UpdateNameEn(request.NameEn);

        await _db.SaveChangesAsync(ct);

        await _audit.WriteAsync("ACCOUNT_UPDATE", "Account", account.Id,
            null, null, account.CompanyId,
            before, new { account.Name, account.NameEn });

        return await MapAsync(account, ct);
    }

    public async Task DeactivateAsync(long id, CancellationToken ct = default)
    {
        var account = await _db.Accounts.FirstAsync(a => a.Id == id, ct);
        var hasVouchers = await _db.VoucherLines.AnyAsync(l => l.AccountId == id, ct);
        account.Deactivate(hasVouchers);
        await _db.SaveChangesAsync(ct);
        await _audit.WriteAsync("ACCOUNT_DEACTIVATE", "Account", id, null, null, account.CompanyId);
    }

    private async Task<AccountDto> MapAsync(Account a, CancellationToken ct)
    {
        var kids = await _db.Accounts.AsNoTracking()
            .Where(x => x.ParentId == a.Id)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Code)
            .Select(x => new AccountDto(x.Id, x.ParentId, x.Code, x.Name, x.NameEn,
                x.AccountType, x.Nature, x.IsLeaf, x.IsActive, x.SortOrder,
                new List<AccountDto>()))
            .ToListAsync(ct);

        return new AccountDto(
            a.Id, a.ParentId, a.Code, a.Name, a.NameEn,
            a.AccountType, a.Nature, a.IsLeaf, a.IsActive, a.SortOrder, kids);
    }
}

public sealed class PartyService : IPartyService
{
    private readonly Data.RadOneDbContext _db;
    private readonly Audit.IAuditWriter _audit;

    public PartyService(Data.RadOneDbContext db, Audit.IAuditWriter audit)
    {
        _db = db;
        _audit = audit;
    }

    public async Task<IReadOnlyList<PartyDto>> ListAsync(long companyId, string? search = null, CancellationToken ct = default)
    {
        var q = _db.Parties.AsNoTracking()
            .Where(p => p.CompanyId == companyId && p.DeletedAt == null);

        if (!string.IsNullOrWhiteSpace(search))
            q = q.Where(p => p.Name.Contains(search) ||
                             (p.Code != null && p.Code.Contains(search)));

        var list = await q.OrderBy(p => p.Name).ToListAsync(ct);
        return list.Select(Map).ToList();
    }

    public async Task<PartyDto> CreateAsync(CreatePartyRequest request, CancellationToken ct = default)
    {
        var party = Party.Create(
            request.CompanyId, request.Name, request.PartyType,
            request.Code, request.EconomicCode, request.Phone,
            request.Address, request.DefaultAccountId);

        _db.Parties.Add(party);
        await _db.SaveChangesAsync(ct);

        await _audit.WriteAsync("PARTY_CREATE", "Party", party.Id,
            null, null, request.CompanyId,
            after: new { party.Name, Type = party.PartyType.ToString() });

        return Map(party);
    }

    public async Task<PartyDto> UpdateAsync(UpdatePartyRequest request, CancellationToken ct = default)
    {
        var party = await _db.Parties.FirstAsync(p => p.Id == request.Id, ct);
        var before = new { party.Name, party.PartyType };

        party.Update(request.Name, request.PartyType, request.EconomicCode,
            request.Phone, request.Address, request.DefaultAccountId);

        await _db.SaveChangesAsync(ct);

        await _audit.WriteAsync("PARTY_UPDATE", "Party", party.Id,
            null, null, party.CompanyId,
            before, new { party.Name });

        return Map(party);
    }

    public async Task SoftDeleteAsync(long id, CancellationToken ct = default)
    {
        var party = await _db.Parties.FirstAsync(p => p.Id == id, ct);
        var hasLines = await _db.VoucherLines.AnyAsync(l => l.PartyId == id, ct);
        if (hasLines)
            throw new DomainException(ErrorCodes.AccountHasVouchers,
                "این طرف حساب دارای سند است؛ غیرفعال کنید، حذف نکنید.");

        party.SoftDelete();
        await _db.SaveChangesAsync(ct);
        await _audit.WriteAsync("PARTY_DELETE", "Party", id, null, null, party.CompanyId);
    }

    private static PartyDto Map(Party p) => new(
        p.Id, p.Code, p.Name, p.PartyType, p.EconomicCode,
        p.Phone, p.Address, p.DefaultAccountId, p.IsActive);
}
