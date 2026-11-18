using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RadOne.Application.Abstractions;

namespace RadOne.Infrastructure.Services;

/// <summary>
/// پشتیبان خودکار زمان‌بندی‌شده (فاز ۲ — پشتیبان پیشرفته).
/// هر N ساعت پشتیبان می‌گیرد؛ در اپ دسکتاپ به صورت Hosted Service اجرا می‌شود.
/// </summary>
public sealed class ScheduledBackupService : BackgroundService
{
    private readonly IBackupService _backup;
    private readonly ILogger<ScheduledBackupService> _logger;
    private readonly TimeSpan _interval;

    public ScheduledBackupService(
        IBackupService backup,
        ILogger<ScheduledBackupService> logger,
        int intervalHours = 24)
    {
        _backup = backup;
        _logger = logger;
        _interval = TimeSpan.FromHours(Math.Max(1, intervalHours));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("پشتیبان زمان‌بندی‌شده فعال هر {Hours} ساعت", _interval.TotalHours);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(_interval, stoppingToken);
                var dto = await _backup.BackupNowAsync(
                    new Application.DTOs.CreateBackupRequest(0, "خودکار"),
                    stoppingToken);
                _logger.LogInformation("پشتیبان خودکار ذخیره شد: {File}", dto.FileName);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "خطای پشتیبان خودکار");
            }
        }
    }
}
