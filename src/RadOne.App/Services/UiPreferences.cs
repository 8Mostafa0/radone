using System.IO;
using System.Text.Json;

namespace RadOne.App.Services;

/// <summary>ذخیره ترجیحات UI (فونت، ارقام) — C3.</summary>
public sealed class UiPreferences
{
    public double FontSize { get; set; } = 14;
    public bool UsePersianDigits { get; set; } = true;

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "RadOne", "ui.json");

    public static UiPreferences Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var json = File.ReadAllText(FilePath);
                return JsonSerializer.Deserialize<UiPreferences>(json) ?? new UiPreferences();
            }
        }
        catch { /* اولین اجرا یا فایل خراب */ }
        return new UiPreferences();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this,
                new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { /* بی‌صدا */ }
    }

    /// <summary>اعمال ترجیحات به Application.Current.</summary>
    public void Apply()
    {
        PersianFormat.UsePersianDigits = UsePersianDigits;
        if (System.Windows.Application.Current?.MainWindow is { } mw)
            mw.FontSize = FontSize;
    }
}
