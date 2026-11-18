using System.Diagnostics;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.Domain.Errors;
using RadOne.Domain.Primitives;

namespace RadOne.Infrastructure.Services;

public sealed class BackupService : IBackupService
{
    private readonly Data.RadOneDbContext _db;
    private readonly Audit.IAuditWriter _audit;
    private readonly string _backupDir;

    public BackupService(Data.RadOneDbContext db, Audit.IAuditWriter audit)
    {
        _db = db;
        _audit = audit;
        _backupDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "RadOne", "Backups");
        Directory.CreateDirectory(_backupDir);
    }

    public async Task<BackupFileDto> BackupNowAsync(CreateBackupRequest request, CancellationToken ct = default)
    {
        var cs = _db.Database.GetConnectionString()
            ?? throw new DomainException(ErrorCodes.NotAuthorized, "اتصال دیتابیس یافت نشد.");

        var b = new Npgsql.NpgsqlConnectionStringBuilder(cs);
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var fileName = $"radone_{stamp}.sql";
        var path = Path.Combine(_backupDir, fileName);

        var pgDump = FindPgDump();
        if (pgDump is null)
            throw new DomainException(ErrorCodes.NotAuthorized,
                "pg_dump پیدا نشد. مسیر PostgreSQL را در connection.json تنظیم کنید.");

        var psi = new ProcessStartInfo
        {
            FileName = pgDump,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        psi.ArgumentList.Add("-h"); psi.ArgumentList.Add(b.Host!);
        psi.ArgumentList.Add("-p"); psi.ArgumentList.Add(b.Port.ToString());
        psi.ArgumentList.Add("-U"); psi.ArgumentList.Add(b.Username!);
        psi.ArgumentList.Add("-d"); psi.ArgumentList.Add(b.Database!);
        psi.ArgumentList.Add("-f"); psi.ArgumentList.Add(path);
        psi.ArgumentList.Add("--no-owner");
        psi.Environment["PGPASSWORD"] = b.Password!;

        using var proc = Process.Start(psi)
            ?? throw new DomainException(ErrorCodes.NotAuthorized, "اجرای pg_dump ممکن نشد.");
        var stderr = await proc.StandardError.ReadToEndAsync(ct);
        await proc.WaitForExitAsync(ct);

        if (proc.ExitCode != 0)
            throw new DomainException(ErrorCodes.NotAuthorized, $"خطای pg_dump: {stderr}");

        var fi = new FileInfo(path);

        // ثبت در دیتابیس با SQL ساده
        await _db.Database.ExecuteSqlInterpolatedAsync(
            $@"INSERT INTO backup_files (""FilePath"", ""FileSize"", ""TakenBy"", ""Note"", ""TakenAt"")
               VALUES ({path}, {fi.Length}, {1}, {request.Note}, now())",
            ct);

        await _audit.WriteAsync("BACKUP_CREATE", "Backup", null,
            null, "system", request.CompanyId,
            after: new { File = fileName, Size = fi.Length });

        return new BackupFileDto(0, fileName, path, fi.Length,
            Solar(DateTime.Now), request.Note);
    }

    private static string Solar(DateTime dt)
    {
        var s = Domain.Primitives.SolarDate.FromGregorian(dt);
        var y = s.Year.ToString("0000");
        var m = s.Month.ToString("00");
        var d = s.Day.ToString("00");
        return $"{y}/{m}/{d} {dt:HH:mm}";
    }

    public Task<IReadOnlyList<BackupFileDto>> ListAsync(CancellationToken ct = default)
    {
        var files = Directory.Exists(_backupDir)
            ? new DirectoryInfo(_backupDir).GetFiles("*.sql")
                .OrderByDescending(f => f.LastWriteTime)
                .ToList()
            : new List<FileInfo>();

        IReadOnlyList<BackupFileDto> result = files.Select(f => new BackupFileDto(
            0, f.Name, f.FullName, f.Length,
            Solar(f.LastWriteTime), null)).ToList();
        return Task.FromResult(result);
    }

    public async Task RestoreAsync(long backupId, string confirmText, CancellationToken ct = default)
    {
        if (!string.Equals(confirmText, "بازیابی", StringComparison.Ordinal))
            throw new DomainException(ErrorCodes.NotAuthorized,
                "برای بازیابی باید عبارت «بازیابی» را تایید کنید.");

        // M7: بازیابی کامل از فایل — نیاز به psql
        var files = await ListAsync(ct);
        var file = files.FirstOrDefault(f => f.Id == backupId)
            ?? files.FirstOrDefault(f => f.FilePath.EndsWith(backupId.ToString()))
            ?? throw new DomainException(ErrorCodes.NotAuthorized, "فایل پشتیبان یافت نشد.");

        var psql = FindPsql();
        if (psql is null)
            throw new DomainException(ErrorCodes.NotAuthorized, "psql پیدا نشد.");

        var cs = _db.Database.GetConnectionString()!;
        var b = new Npgsql.NpgsqlConnectionStringBuilder(cs);

        var psi = new ProcessStartInfo
        {
            FileName = psql,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        psi.ArgumentList.Add("-h"); psi.ArgumentList.Add(b.Host!);
        psi.ArgumentList.Add("-p"); psi.ArgumentList.Add(b.Port.ToString());
        psi.ArgumentList.Add("-U"); psi.ArgumentList.Add(b.Username!);
        psi.ArgumentList.Add("-d"); psi.ArgumentList.Add(b.Database!);
        psi.ArgumentList.Add("-f"); psi.ArgumentList.Add(file.FilePath);
        psi.Environment["PGPASSWORD"] = b.Password!;

        using var proc = Process.Start(psi)!;
        var stderr = await proc.StandardError.ReadToEndAsync(ct);
        await proc.WaitForExitAsync(ct);

        if (proc.ExitCode != 0)
            throw new DomainException(ErrorCodes.NotAuthorized, $"خطای بازیابی: {stderr}");

        await _audit.WriteAsync("RESTORE", "Backup", null,
            null, "system", null,
            after: new { file.FileName });
    }

    private static string? FindPgDump()
    {
        var candidates = new[]
        {
            @"C:\Program Files\PostgreSQL\17\bin\pg_dump.exe",
            @"C:\Program Files\PostgreSQL\16\bin\pg_dump.exe",
            @"C:\Program Files\PostgreSQL\15\bin\pg_dump.exe"
        };
        var env = Environment.GetEnvironmentVariable("PG_BIN");
        if (!string.IsNullOrEmpty(env))
            candidates = new[] { Path.Combine(env, "pg_dump.exe") }.Concat(candidates).ToArray();

        return candidates.FirstOrDefault(File.Exists)
            ?? FindOnPath("pg_dump.exe");
    }

    private static string? FindPsql()
    {
        var candidates = new[]
        {
            @"C:\Program Files\PostgreSQL\17\bin\psql.exe",
            @"C:\Program Files\PostgreSQL\16\bin\psql.exe"
        };
        return candidates.FirstOrDefault(File.Exists) ?? FindOnPath("psql.exe");
    }

    private static string? FindOnPath(string exe)
    {
        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var dir in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var full = Path.Combine(dir.Trim(), exe);
            if (File.Exists(full))
                return full;
        }
        return null;
    }
}
