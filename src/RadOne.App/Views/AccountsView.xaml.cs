using System.Windows;
using System.Windows.Controls;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.App.Services;
using RadOne.Domain.Enums;

namespace RadOne.App.Views;

public partial class AccountsView : UserControl
{
    private readonly IAccountService _accounts;
    private readonly SessionContext _session;
    private AccountDto? _selected;
    private List<AccountDto> _flat = new();

    public AccountsView(IAccountService accounts, SessionContext session)
    {
        InitializeComponent();
        _accounts = accounts;
        _session = session;

        TypeCombo.ItemsSource = Enum.GetValues<AccountType>();
        TypeCombo.SelectedItem = AccountType.Asset;
        NatureCombo.ItemsSource = Enum.GetValues<AccountNature>();
        NatureCombo.SelectedItem = AccountNature.Debit;

        Loaded += async (_, _) => await SafeLoad.RunAsync(() => { }, ReloadAsync, msg => StatusText.Text = msg);
    }

    private async Task ReloadAsync()
    {
        if (_session.Company is null)
        {
            StatusText.Text = "شرکت فعال نیست.";
            return;
        }

        _flat = (await _accounts.TreeAsync(_session.Company.Id)).ToList();
        AccountsTree.Items.Clear();
        foreach (var root in _flat)
            AccountsTree.Items.Add(BuildItem(root));

        ParentCombo.ItemsSource = new[] { new ParentItem(null, "— (ریشه)") }
            .Concat(Flatten(_flat).Select(a => new ParentItem(a.Id, $"{a.Code} — {a.Name}")))
            .ToList();

        StatusText.Text = $"{Flatten(_flat).Count()} سرفصل";
    }

    private static IEnumerable<AccountDto> Flatten(IEnumerable<AccountDto> nodes)
    {
        foreach (var n in nodes)
        {
            yield return n;
            foreach (var c in Flatten(n.Children))
                yield return c;
        }
    }

    private TreeViewItem BuildItem(AccountDto a)
    {
        var item = new TreeViewItem
        {
            Header = $"{a.Code} — {a.Name}{(a.IsActive ? "" : " (غیرفعال)")}",
            Tag = a,
            IsExpanded = true
        };
        foreach (var c in a.Children)
            item.Items.Add(BuildItem(c));
        return item;
    }

    private void Tree_Selected(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is not TreeViewItem { Tag: AccountDto a })
            return;

        _selected = a;
        FormTitle.Text = "ویرایش سرفصل";
        CodeBox.Text = a.Code;
        CodeBox.IsEnabled = false;
        NameBox.Text = a.Name;
        TypeCombo.SelectedItem = a.AccountType;
        NatureCombo.SelectedItem = a.Nature;
        ParentCombo.IsEnabled = false;
        DeactivateBtn.Visibility = a.IsActive ? Visibility.Visible : Visibility.Collapsed;
        FormError.Visibility = Visibility.Collapsed;
    }

    private void NewAccount_Click(object sender, RoutedEventArgs e)
    {
        _selected = null;
        FormTitle.Text = "سرفصل جدید";
        CodeBox.IsEnabled = true;
        CodeBox.Text = NameBox.Text = "";
        ParentCombo.IsEnabled = true;
        ParentCombo.SelectedIndex = 0;
        TypeCombo.SelectedItem = AccountType.Asset;
        NatureCombo.SelectedItem = AccountNature.Debit;
        DeactivateBtn.Visibility = Visibility.Collapsed;
        FormError.Visibility = Visibility.Collapsed;
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        FormError.Visibility = Visibility.Collapsed;
        try
        {
            if (_session.Company is null)
                return;

            if (_selected is null)
            {
                var parentId = (ParentCombo.SelectedItem as ParentItem)?.Id;
                var type = (AccountType)TypeCombo.SelectedItem!;
                var nature = (AccountNature)NatureCombo.SelectedItem!;
                await _accounts.CreateAsync(new CreateAccountRequest(
                    _session.Company.Id, parentId, CodeBox.Text.Trim(), NameBox.Text.Trim(),
                    type, nature));
                StatusText.Text = "سرفصل ایجاد شد";
            }
            else
            {
                await _accounts.UpdateAsync(new UpdateAccountRequest(
                    _selected.Id, NameBox.Text.Trim(), _selected.NameEn));
                StatusText.Text = "ذخیره شد";
            }

            NewAccount_Click(sender, e);
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            FormError.Text = ErrorTranslator.ToFarsi(ex);
            FormError.Visibility = Visibility.Visible;
        }
    }

    private async void Deactivate_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        try
        {
            await _accounts.DeactivateAsync(_selected.Id);
            StatusText.Text = "غیرفعال شد";
            NewAccount_Click(sender, e);
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ErrorTranslator.ToFarsi(ex), "غیرفعال‌سازی", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private sealed record ParentItem(long? Id, string Display);
}
