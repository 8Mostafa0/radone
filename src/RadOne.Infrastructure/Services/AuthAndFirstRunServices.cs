using Microsoft.EntityFrameworkCore;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.Domain.Entities;
using RadOne.Domain.Enums;
using RadOne.Domain.Errors;
using RadOne.Domain.Primitives;
using RadOne.Infrastructure.Security;

namespace RadOne.Infrastructure.Services;

public sealed class AuthService : IAuthService
{
    private readonly Data.RadOneDbContext _db;
    private readonly Audit.IAuditWriter _audit;

    public AuthService(Data.RadOneDbContext db, Audit.IAuditWriter audit)
    {
        _db = db;
        _audit = audit;
    }

    public async Task<UserSessionDto> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
            throw new DomainException(ErrorCodes.NotAuthorized, "نام کاربری و رمز عبور را وارد کنید.");

        var username = request.Username.Trim().ToLowerInvariant();
        var user = await _db.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Username == username && u.IsActive, ct);

        if (user is null || !PasswordHasher.Verify(request.Password, user.PasswordHash))
        {
            await _audit.WriteAsync(
                "USER_LOGIN_FAILED", "User", null,
                null, username, null,
                after: new { Success = false });
            throw new DomainException(ErrorCodes.NotAuthorized, "نام کاربری یا رمز نادرست است.");
        }

        await _audit.WriteAsync(
            "USER_LOGIN", "User", user.Id,
            user.Id, user.Username, null,
            after: new { Success = true });

        // بارگذاری نقش کاربر (user_company_roles) — اول سراسری، سپس شرکت جاری
        string? roleCode = user.IsSystemAdmin ? "SYSTEM_ADMIN" : null;
        if (roleCode is null)
        {
            var role = await _db.UserCompanyRoles.AsNoTracking()
                .Where(r => r.UserId == user.Id && r.CompanyId == null)
                .OrderByDescending(r => r.Id)
                .FirstOrDefaultAsync(ct);
            roleCode = role?.RoleCode;
        }

        return new UserSessionDto(user.Id, user.Username, user.DisplayName, user.IsSystemAdmin, roleCode);
    }
}

public sealed class FirstRunService : IFirstRunService
{
    private readonly Data.RadOneDbContext _db;

    public FirstRunService(Data.RadOneDbContext db) => _db = db;

    public async Task<FirstRunStatus> GetStatusAsync(long? companyId, CancellationToken ct = default)
    {
        var hasCompany = await _db.Companies.AnyAsync(c => c.IsActive, ct);

        long? activeCompanyId = companyId;
        if (activeCompanyId is null && hasCompany)
            activeCompanyId = await _db.Companies
                .Where(c => c.IsActive)
                .Select(c => (long?)c.Id)
                .FirstAsync(ct);

        var hasActiveFy = activeCompanyId is long cid &&
            await _db.FiscalYears.AnyAsync(
                f => f.CompanyId == cid && f.Status == FiscalYearStatus.Active, ct);

        var hasVoucher = activeCompanyId is long cid2 &&
            await _db.Vouchers.AnyAsync(
                v => v.CompanyId == cid2 && v.DeletedAt == null, ct);

        var needsCompany = !hasCompany;
        var needsFy = hasCompany && !hasActiveFy;
        var needsVoucher = hasActiveFy && !hasVoucher;

        return new FirstRunStatus(needsCompany, needsFy, needsVoucher,
            needsCompany || needsFy || needsVoucher);
    }

    public async Task MarkWizardCompletedAsync(long companyId, CancellationToken ct = default)
    {
        // M3: علامت‌گذاری در app_settings
        var key = $"wizard_completed_{companyId}";
        var existing = await _db.Set<Domain.Entities.AuditLog>().FirstOrDefaultAsync(
            a => a.EventCode == "FIRST_RUN_COMPLETE" && a.CompanyId == companyId, ct);
        if (existing is null)
        {
            _db.AuditLogs.Add(AuditLog.Record(
                "FIRST_RUN_COMPLETE", "System", companyId,
                null, "wizard", companyId));
            await _db.SaveChangesAsync(ct);
        }
    }
}
