using Microsoft.EntityFrameworkCore;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.Domain.Entities;
using RadOne.Domain.Errors;
using RadOne.Domain.Primitives;

namespace RadOne.Infrastructure.Services;

public sealed class CompanyService : ICompanyService
{
    private readonly Data.RadOneDbContext _db;
    private readonly Audit.IAuditWriter _audit;

    public CompanyService(Data.RadOneDbContext db, Audit.IAuditWriter audit)
    {
        _db = db;
        _audit = audit;
    }

    public async Task<IReadOnlyList<CompanyDto>> ListAsync(CancellationToken ct = default)
    {
        var list = await _db.Companies.AsNoTracking()
            .OrderBy(c => c.Name)
            .ToListAsync(ct);
        return list.Select(Map).ToList();
    }

    public async Task<CompanyDto?> GetAsync(long id, CancellationToken ct = default)
    {
        var c = await _db.Companies.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return c is null ? null : Map(c);
    }

    public async Task<CompanyDto> CreateAsync(CreateCompanyRequest request, CancellationToken ct = default)
    {
        var company = Company.Create(request.Code, request.Name, request.LegalName);
        if (!string.IsNullOrWhiteSpace(request.EconomicCode) ||
            !string.IsNullOrWhiteSpace(request.Address) ||
            !string.IsNullOrWhiteSpace(request.Phone))
        {
            company.Update(request.Name, request.LegalName, request.EconomicCode, request.Address, request.Phone);
        }

        _db.Companies.Add(company);
        await _db.SaveChangesAsync(ct);

        await _audit.WriteAsync(
            "COMPANY_CREATE", "Company", company.Id,
            actorUserId: null, actorUsername: "system",
            companyId: company.Id,
            after: new { company.Code, company.Name });

        return Map(company);
    }

    public async Task<CompanyDto> UpdateAsync(UpdateCompanyRequest request, CancellationToken ct = default)
    {
        var company = await _db.Companies.FirstAsync(c => c.Id == request.Id, ct);
        var before = new { company.Name, company.LegalName, company.EconomicCode, company.Address, company.Phone };

        company.Update(request.Name, request.LegalName, request.EconomicCode, request.Address, request.Phone);
        await _db.SaveChangesAsync(ct);

        await _audit.WriteAsync(
            "COMPANY_UPDATE", "Company", company.Id,
            null, "system", company.Id,
            before, new { company.Name, company.LegalName });

        return Map(company);
    }

    public async Task DeactivateAsync(long id, CancellationToken ct = default)
    {
        var company = await _db.Companies.FirstAsync(c => c.Id == id, ct);
        company.Deactivate();
        await _db.SaveChangesAsync(ct);
        await _audit.WriteAsync("COMPANY_DEACTIVATE", "Company", id, null, "system", id);
    }

    private static CompanyDto Map(Company c) => new(
        c.Id, c.Code, c.Name, c.LegalName, c.EconomicCode,
        c.Address, c.Phone, c.IsActive);
}
