using System.Windows;

namespace RadOne.App.Views;

public partial class InputDialog : Window
{
    public string Result { get; private set; } = string.Empty;

    public InputDialog(string prompt, string title = "ورود اطلاعات", string defaultValue = "")
    {
        InitializeComponent();
        Title = title;
        PromptText.Text = prompt;
        InputBox.Text = defaultValue;
        Loaded += (_, _) => InputBox.Focus();
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        Result = InputBox.Text;
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    public static string? Ask(Window? owner, string prompt, string title = "ورود اطلاعات")
    {
        var dlg = new InputDialog(prompt, title);
        if (owner is not null) dlg.Owner = owner;
        return dlg.ShowDialog() == true ? dlg.Result : null;
    }
}
