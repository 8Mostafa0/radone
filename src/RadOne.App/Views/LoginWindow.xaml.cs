using System.Windows;
using Microsoft.EntityFrameworkCore;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.App.Services;
using RadOne.Infrastructure.Data;

namespace RadOne.App.Views;

public partial class LoginWindow : Window
{
    private readonly IAuthService _auth;
    private readonly SessionContext _session;

    public LoginWindow(IAuthService auth, SessionContext session)
    {
        InitializeComponent();
        _auth = auth;
        _session = session;
        Loaded += async (_, _) => await EnsureDbAsync();
        // C6: بستن ورود بدون لاگین → خروج کامل از اپ
        Closing += (_, _) =>
        {
            if (!_session.IsAuthenticated)
                System.Windows.Application.Current.Shutdown();
        };
    }

    private async Task EnsureDbAsync()
    {
        try
        {
            await using var db = DbContextFactory.Create();
            await db.Database.EnsureCreatedAsync();
        }
        catch
        {
            // پیام خطا در ادامه نمایش داده می‌شود
        }
    }

    private async void Login_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Visibility = Visibility.Collapsed;
        LoginButton.IsEnabled = false;
        try
        {
            var user = await _auth.LoginAsync(new LoginRequest(
                UsernameBox.Text, PasswordBox.Password));

            _session.SetUser(user);

            var main = App.Get<MainWindow>();
            System.Windows.Application.Current.MainWindow = main;
            main.Show();
            Close();
        }
        catch (Exception ex)
        {
            ErrorText.Text = ErrorTranslator.ToFarsi(ex);
            ErrorText.Visibility = Visibility.Visible;
        }
        finally
        {
            LoginButton.IsEnabled = true;
        }
    }
}
