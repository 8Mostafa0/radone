using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RadOne.Application.Abstractions;
using RadOne.Application.DTOs;
using RadOne.App.Services;
using RadOne.Domain.Enums;

namespace RadOne.App.ViewModels;

/// <summary>
/// ViewModel فرم ثبت سند — مهاجرت MVVM (ممیزی P3-1).
/// View فقط binding دارد؛ منطق در این کلاس.
/// </summary>
public partial class VoucherEditViewModel : ObservableObject
{
    private readonly IVoucherService _vouchers;
    private readonly IAccountService _accounts;
    private readonly IPartyService _parties;
    private readonly INumberingService _numbering;
    private readonly SessionContext _session;

    public ObservableCollection<VoucherLineRow> Lines { get; } = new();
    public ObservableCollection<AccountOption> AccountOptions { get; } = new();
    public ObservableCollection<PartyOption> PartyOptions { get; } = new();

    [ObservableProperty] private string _title = "ثبت سند جدید";
    [ObservableProperty] private string _date = "";
    [ObservableProperty] private string? _description;
    [ObservableProperty] private string _numberPreview = "—";
    [ObservableProperty] private string _stateText = "موقت";
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private string _debitTotal = "0";
    [ObservableProperty] private string _creditTotal = "0";
    [ObservableProperty] private string _diffTotal = "0";
    [ObservableProperty] private bool _isBalanced;
    [ObservableProperty] private bool _canSave = true;
    [ObservableProperty] private bool _canPost;
    [ObservableProperty] private VoucherKind _kind = VoucherKind.Normal;
    [ObservableProperty] private long? _editingId;
    [ObservableProperty] private VoucherState _state = VoucherState.Draft;

    public VoucherEditViewModel(
        IVoucherService vouchers,
        IAccountService accounts,
        IPartyService parties,
        INumberingService numbering,
        SessionContext session)
    {
        _vouchers = vouchers;
        _accounts = accounts;
        _parties = parties;
        _numbering = numbering;
        _session = session;

        Lines.CollectionChanged += (_, _) => Recalc();
        _ = InitAsync();
    }

    public async Task InitAsync()
    {
        if (_session.Company is null || _session.ActiveFiscalYear is null)
        {
            StatusText = "شرکت یا سال فعال نیست.";
            return;
        }

        AccountOptions.Clear();
        foreach (var a in await FlattenAccountsAsync(_session.Company.Id))
        {
            if (a.IsActive)
                AccountOptions.Add(new AccountOption(a.Id, $"{a.Code} — {a.Name}"));
        }

        PartyOptions.Clear();
        foreach (var p in await _parties.ListAsync(_session.Company.Id))
            PartyOptions.Add(new PartyOption(p.Id, p.Name));

        var rule = await _numbering.GetActiveAsync(_session.Company.Id);
        if (rule is not null)
            NumberPreview = rule.Mode == NumberingMode.YearPrefix ? "۱۴۰۵-??????" : "??????";

        if (Lines.Count == 0)
        {
            AddRow();
            AddRow();
        }

        if (string.IsNullOrWhiteSpace(Date))
            Date = PersianFormat.Date(RadOne.Domain.Primitives.SolarDate.Today);

        Recalc();
    }

    private async Task<List<AccountDto>> FlattenAccountsAsync(long companyId)
    {
        var tree = await _accounts.TreeAsync(companyId);
        var list = new List<AccountDto>();
        void Walk(IEnumerable<AccountDto> nodes)
        {
            foreach (var n in nodes)
            {
                if (n.IsLeaf) list.Add(n);
                Walk(n.Children);
            }
        }
        Walk(tree);
        return list.OrderBy(a => a.Code).ToList();
    }

    [RelayCommand]
    private void AddRow()
    {
        Lines.Add(new VoucherLineRow { LineNo = Lines.Count + 1 });
        Recalc();
    }

    [RelayCommand]
    private void RemoveRow(VoucherLineRow? row)
    {
        if (row is null) return;
        Lines.Remove(row);
        for (var i = 0; i < Lines.Count; i++)
            Lines[i].LineNo = i + 1;
        Recalc();
    }

    private void Recalc()
    {
        var d = Lines.Sum(l => l.Debit);
        var c = Lines.Sum(l => l.Credit);
        var diff = d - c;

        DebitTotal = Services.PersianFormat.Number(d);
        CreditTotal = Services.PersianFormat.Number(c);
        DiffTotal = Services.PersianFormat.Number(Math.Abs(diff));

        IsBalanced = diff == 0 && Lines.Any(l => l.Debit > 0 || l.Credit > 0)
                     && Lines.All(l => l.AccountId > 0);
        CanPost = IsBalanced && State == VoucherState.Draft;
        CanSave = State == VoucherState.Draft;
    }

    private CreateVoucherRequest? BuildRequest()
    {
        if (_session.Company is null || _session.ActiveFiscalYear is null)
            return null;

        var lines = Lines
            .Where(l => l.AccountId > 0 && (l.Debit > 0 || l.Credit > 0))
            .Select(l => new VoucherLineInput(
                l.AccountId, (long)l.Debit, (long)l.Credit,
                l.PartyId > 0 ? l.PartyId : null,
                string.IsNullOrWhiteSpace(l.Description) ? null : l.Description))
            .ToList();

        if (lines.Count == 0)
            return null;

        return new CreateVoucherRequest(
            _session.Company.Id,
            _session.ActiveFiscalYear.Id,
            Date.Trim(),
            Kind,
            string.IsNullOrWhiteSpace(Description) ? null : Description.Trim(),
            _session.UserId ?? 1,
            lines);
    }

    [RelayCommand]
    private async Task SaveDraftAsync()
    {
        await SaveCoreAsync(post: false);
    }

    [RelayCommand]
    private async Task PostAsync()
    {
        await SaveCoreAsync(post: true);
    }

    private async Task SaveCoreAsync(bool post)
    {
        StatusText = "";
        try
        {
            var req = BuildRequest();
            if (req is null)
            {
                StatusText = "ردیف‌های معتبر (حساب + مبلغ) را کامل کنید.";
                return;
            }

            VoucherDto dto;
            if (EditingId is long id)
            {
                if (State == VoucherState.Draft)
                {
                    var confirm = System.Windows.MessageBox.Show(
                        "سند قبلی حذف و با محتوای جدید جایگزین می‌شود. ادامه می‌دهید؟",
                        "تایید بازسازی سند",
                        System.Windows.MessageBoxButton.OKCancel,
                        System.Windows.MessageBoxImage.Warning);
                    if (confirm != System.Windows.MessageBoxResult.OK)
                    {
                        StatusText = "انصراف داده شد.";
                        return;
                    }
                    await _vouchers.DeleteAsync(id);
                    dto = await _vouchers.CreateAsync(req);
                }
                else
                {
                    StatusText = "سند قطعی قابل ویرایش نیست.";
                    return;
                }
            }
            else
            {
                dto = await _vouchers.CreateAsync(req);
            }

            EditingId = dto.Id;
            State = dto.State;

            if (post)
            {
                dto = await _vouchers.PostAsync(dto.Id, _session.UserId ?? 1);
                State = dto.State;
                StatusText = $"سند {PersianFormat.ToDigits(dto.VoucherNoText)} قطعی شد.";
            }
            else
            {
                StatusText = $"سند {PersianFormat.ToDigits(dto.VoucherNoText)} به‌صورت موقت ذخیره شد.";
            }

            Title = $"سند {PersianFormat.ToDigits(dto.VoucherNoText)}";
            NumberPreview = PersianFormat.ToDigits(dto.VoucherNoText);
            UpdateStateBadge();
            Recalc();
        }
        catch (Exception ex)
        {
            StatusText = ErrorTranslator.ToFarsi(ex);
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        Lines.Clear();
        Description = "";
        EditingId = null;
        State = VoucherState.Draft;
        Title = "ثبت سند جدید";
        NumberPreview = "—";
        UpdateStateBadge();
        AddRow();
        AddRow();
        StatusText = "فرم پاک شد.";
    }

    private void UpdateStateBadge()
    {
        StateText = State switch
        {
            VoucherState.Posted => "قطعی",
            VoucherState.Reconciled => "منطبق",
            _ => "موقت"
        };
    }
}

/// <summary>ردیف قابل ویرایش در جدول سند.</summary>
public partial class VoucherLineRow : ObservableObject
{
    [ObservableProperty] private int _lineNo;
    [ObservableProperty] private long _accountId;
    [ObservableProperty] private long _partyId;
    [ObservableProperty] private decimal _debit;
    [ObservableProperty] private decimal _credit;
    [ObservableProperty] private string? _description;
}

public sealed record AccountOption(long Id, string Display);
public sealed record PartyOption(long Id, string Name);
