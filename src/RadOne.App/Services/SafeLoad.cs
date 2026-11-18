using System.Windows;
using System.Windows.Threading;

namespace RadOne.App.Services;

/// <summary>
/// کمک‌کننده بارگذاری امن: خطای DB را می‌گیرد و پیام فارسی نشان می‌دهد
/// بدون اینکه اپ کرش کند. (ممیزی UI/UX — C2)
/// </summary>
public static class SafeLoad
{
    /// <summary>اجرای بارگذاری صفحه با گرفتن استثنا و نمایش پیام فارسی.</summary>
    public static async Task RunAsync(Action setBusy, Func<Task> load, Action<string> showError, Action? setIdle = null)
    {
        try
        {
            setBusy();
            await load();
        }
        catch (Exception ex)
        {
            showError(ErrorTranslator.ToFarsi(ex));
        }
        finally
        {
            setIdle?.Invoke();
        }
    }

    /// <summary>ثبت هندلر سراسری جلوگیری از کرش با خطای غیرمنتظره.</summary>
    public static void AttachGlobalHandler(System.Windows.Application app)
    {
        app.DispatcherUnhandledException += OnUnhandled;
    }

    private static void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        var message = ErrorTranslator.ToFarsi(e.Exception);
        MessageBox.Show(
            $"خطای غیرمنتظره:\n{message}\n\nلطفاً دوباره تلاش کنید. اگر ادامه یافت، لاگ را بررسی کنید.",
            "رادوان — خطا",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }
}
