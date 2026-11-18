using System.IO;
using System.Windows;
using System.Windows.Controls;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.App.Services;

namespace RadOne.App.Views;

public partial class BackupView : UserControl
{
    private readonly IBackupService _backup;
    private readonly SessionContext _session;
    private IReadOnlyList<BackupFileDto> _files = Array.Empty<BackupFileDto>();

    public BackupView(IBackupService backup, SessionContext session)
    {
        InitializeComponent();
        _backup = backup;
        _session = session;
        Loaded += async (_, _) => await SafeLoad.RunAsync(() => { }, ReloadAsync, msg => StatusText.Text = msg);
    }

    private async Task ReloadAsync()
    {
        _files = await _backup.ListAsync();
        FilesList.ItemsSource = _files.Select(f =>
            $"{f.FileName}  —  {FormatSize(f.FileSize)}  —  {PersianFormat.DateTime(DateTime.Parse(f.TakenAtLocal))}").ToList();
        StatusText.Text = $"{_files.Count} فایل در {Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RadOne", "Backups")}";
    }

    private static string FormatSize(long bytes) =>
        bytes >= 1_048_576 ? $"{bytes / 1_048_576.0:F1} MB" : $"{bytes / 1024.0:F0} KB";

    private async void Backup_Click(object sender, RoutedEventArgs e)
    {
        BackupBtn.IsEnabled = false;
        StatusText.Text = "در حال پشتیبان‌گیری…";
        try
        {
            var dto = await _backup.BackupNowAsync(
                new CreateBackupRequest(_session.Company?.Id ?? 0, null));
            StatusText.Text = $"✓ ذخیره شد: {dto.FileName}";
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            StatusText.Text = $"✗ {ErrorTranslator.ToFarsi(ex)}";
        }
        finally
        {
            BackupBtn.IsEnabled = true;
        }
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await ReloadAsync();
}
