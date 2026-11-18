using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.Domain.Entities;
using RadOne.Domain.Enums;
using RadOne.Domain.Errors;
using RadOne.Domain.Primitives;

namespace RadOne.Infrastructure.Services;

/// <summary>
/// Import اسناد از CSV با پیش‌نمایش خطا.
/// هدر: تاریخ,شرح,حساب_بدهکار,حساب_بستانکار,مبلغ,کد_طرف
/// </summary>
public sealed class ImportService : IImportService
{
    private readonly Data.RadOneDbContext _db;
    private readonly IVoucherService _vouchers;
    private readonly Audit.IAuditWriter _audit;

    public ImportService(Data.RadOneDbContext db, IVoucherService vouchers, Audit.IAuditWriter audit)
    {
        _db = db;
        _vouchers = vouchers;
        _audit = audit;
    }

    public async Task<ImportPreviewResult> PreviewAsync(long companyId, string csvContent, CancellationToken ct = default)
    {
        var lines = csvContent
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(l => !l.StartsWith("#"))
            .ToList();

        if (lines.Count == 0)
            return new ImportPreviewResult(0, 0, 0, new List<ImportRowError>(), new List<ImportVoucherDraft>());

        // هدر را رد کنیم اگر شامل «تاریخ» باشد
        var start = 0;
        if (lines[0].Contains("تاریخ") || lines[0].ToLowerInvariant().Contains("date"))
            start = 1;

        var errors = new List<ImportRowError>();
        var drafts = new List<ImportVoucherDraft>();

        var accounts = await _db.Accounts.AsNoTracking()
            .Where(a => a.CompanyId == companyId && a.IsActive && a.IsLeaf)
            .ToDictionaryAsync(a => a.Code, a => a.Id, StringComparer.OrdinalIgnoreCase, ct);

        var parties = await _db.Parties.AsNoTracking()
            .Where(p => p.CompanyId == companyId && p.DeletedAt == null && p.Code != null)
            .ToDictionaryAsync(p => p.Code!, p => p.Id, StringComparer.OrdinalIgnoreCase, ct);

        var total = 0;
        for (var i = start; i < lines.Count; i++)
        {
            var rowNo = i + 1;
            total++;
            var parts = SplitCsv(lines[i]);

            if (parts.Count < 5)
            {
                errors.Add(new ImportRowError(rowNo, "ردیف", "ستون‌ها کافی نیست (حداقل ۵: تاریخ، شرح، بدهکار، بستانکار، مبلغ)"));
                continue;
            }

            var date = parts[0].Trim();
            var desc = parts[1].Trim();
            var drCode = parts[2].Trim();
            var crCode = parts[3].Trim();
            var amountRaw = parts[4].Trim().Replace(",", "").Replace("٬", "");
            var partyCode = parts.Count > 5 ? parts[5].Trim() : null;

            var rowErrors = new List<string>();

            if (!IsValidSolarDate(date))
                rowErrors.Add($"تاریخ نامعتبر: «{date}» (انتظار ۱۴۰۵/۰۸/۱۲)");

            if (!accounts.ContainsKey(drCode))
                rowErrors.Add($"حساب بدهکار «{drCode}» یافت نشد");
            if (!accounts.ContainsKey(crCode))
                rowErrors.Add($"حساب بستانکار «{crCode}» یافت نشد");

            if (!decimal.TryParse(amountRaw, NumberStyles.Any, CultureInfo.InvariantCulture, out var amount) || amount <= 0)
                rowErrors.Add($"مبلغ نامعتبر: «{parts[4]}»");
            else if (amount != decimal.Truncate(amount))
                rowErrors.Add("مبلغ نمی‌تواند اعشار داشته باشد (ریال صحیح)");

            if (partyCode is not null && partyCode.Length > 0 && !parties.ContainsKey(partyCode))
                rowErrors.Add($"کد طرف «{partyCode}» یافت نشد");

            if (rowErrors.Count > 0)
            {
                foreach (var msg in rowErrors)
                    errors.Add(new ImportRowError(rowNo, "ردیف", msg));
                continue;
            }

            drafts.Add(new ImportVoucherDraft(date, desc, drCode, crCode, amount, partyCode));
        }

        return new ImportPreviewResult(total, drafts.Count, total - drafts.Count, errors, drafts);
    }

    public async Task<ImportCommitResult> CommitAsync(CommitImportRequest request, CancellationToken ct = default)
    {
        var fy = await _db.FiscalYears.FirstAsync(f => f.Id == request.FiscalYearId, ct);
        if (!fy.AllowsVoucherEntry)
            throw new DomainException(ErrorCodes.VoucherNotInActiveYear,
                $"ثبت در سال {fy.Label} مجاز نیست.");

        var accounts = await _db.Accounts.AsNoTracking()
            .Where(a => a.CompanyId == request.CompanyId && a.IsLeaf)
            .ToDictionaryAsync(a => a.Code, a => a.Id, StringComparer.OrdinalIgnoreCase, ct);

        var parties = await _db.Parties.AsNoTracking()
            .Where(p => p.CompanyId == request.CompanyId && p.Code != null)
            .ToDictionaryAsync(p => p.Code!, p => p.Id, StringComparer.OrdinalIgnoreCase, ct);

        var created = new List<string>();
        foreach (var row in request.Rows)
        {
            var partyId = row.PartyCode is not null && parties.TryGetValue(row.PartyCode, out var pid)
                ? pid
                : (long?)null;

            var dto = await _vouchers.CreateAsync(new CreateVoucherRequest(
                request.CompanyId,
                request.FiscalYearId,
                row.Date,
                VoucherKind.Normal,
                string.IsNullOrWhiteSpace(row.Description) ? "Import" : row.Description,
                request.ActorUserId,
                new[]
                {
                    new VoucherLineInput(accounts[row.DebitAccountCode], (long)row.Amount, 0, partyId, row.Description),
                    new VoucherLineInput(accounts[row.CreditAccountCode], 0, (long)row.Amount, partyId, row.Description)
                },
                Origin: "Import"), ct);

            created.Add(dto.VoucherNoText);
        }

        await _audit.WriteAsync("IMPORT_COMMIT", "Voucher", null,
            request.ActorUserId, null, request.CompanyId,
            after: new { Count = created.Count });

        return new ImportCommitResult(created.Count, created);
    }

    private static bool IsValidSolarDate(string s)
    {
        var p = s.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (p.Length != 3) return false;
        if (!int.TryParse(p[0], out var y) ||
            !int.TryParse(p[1], out var m) ||
            !int.TryParse(p[2], out var d))
            return false;
        try
        {
            _ = new SolarDate(y, m, d);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static List<string> SplitCsv(string line)
    {
        var result = new List<string>();
        var sb = new StringBuilder();
        var inQuotes = false;
        foreach (var ch in line)
        {
            if (ch == '"')
            {
                inQuotes = !inQuotes;
            }
            else if (ch == ',' && !inQuotes)
            {
                result.Add(sb.ToString());
                sb.Clear();
            }
            else
            {
                sb.Append(ch);
            }
        }
        result.Add(sb.ToString());
        return result;
    }
}

public sealed class PermissionService : IPermissionService
{
    private static readonly Dictionary<string, string[]> RolePermissions = new()
    {
        ["SYSTEM_ADMIN"] = new[] { "*" },
        ["COMPANY_MANAGER"] = new[]
        {
            "COMPANY_MANAGE", "FY_MANAGE", "NUMBERING_CHANGE", "ACCOUNT_MANAGE",
            "PARTY_MANAGE", "VOUCHER_CREATE", "VOUCHER_EDIT", "VOUCHER_POST",
            "VOUCHER_DELETE", "RECONCILE", "REPORT_VIEW", "AUDIT_VIEW", "BACKUP"
        },
        ["ACCOUNTANT"] = new[]
        {
            "ACCOUNT_MANAGE", "PARTY_MANAGE", "VOUCHER_CREATE", "VOUCHER_EDIT",
            "VOUCHER_POST", "VOUCHER_DELETE", "RECONCILE", "REPORT_VIEW"
        },
        ["ENTRY_USER"] = new[]
        {
            "VOUCHER_CREATE", "VOUCHER_EDIT", "VOUCHER_POST", "REPORT_VIEW"
        },
        ["VIEWER"] = new[] { "REPORT_VIEW" }
    };

    public Task<bool> CanAsync(long userId, long companyId, string permissionCode, CancellationToken ct = default)
    {
        // M7 ساده: بررسی نقش از user_company_roles در صورت وجود؛
        // فعلاً اگر رکوردی نباشد، system admin کامل است.
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<string>> PermissionsForAsync(long userId, long? companyId, CancellationToken ct = default)
    {
        IReadOnlyList<string> all = RolePermissions["SYSTEM_ADMIN"];
        return Task.FromResult(all);
    }

    public static bool IsManagerRole(string roleCode) =>
        roleCode is "SYSTEM_ADMIN" or "COMPANY_MANAGER";
}
