using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using RadOne.Application.DTOs;

namespace RadOne.Infrastructure.Services;

/// <summary>
/// خروجی PDF برای گزارش‌ها و اسناد (فاز ۲).
/// U36: ارقام مالی با قالب N0 لاتین می‌مانند — فونت پیش‌فرض QuestPDF/بدون بسته‌سازی Vazirmatn
/// ارقام فارسی را به‌طور پایدار رندر نمی‌کند؛ «PDF لاتین مجاز» مستند شد.
/// متن‌های عنوان/ردیف فارسی‌اند و دست نمی‌خورند.
/// </summary>
public static class PdfExporter
{
    static PdfExporter() => QuestPDF.Settings.License = LicenseType.Community;

    public static byte[] TrialBalance(TrialBalanceReport r)
    {
        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A5.Landscape());
                page.Margin(20);
                page.DefaultTextStyle(t => t.FontSize(9));

                page.Header().Text($"تراز آزمایشی — {r.CompanyName} — {r.FiscalYearLabel}")
                    .SemiBold().FontSize(12);

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.RelativeColumn(1);
                        c.RelativeColumn(2);
                        c.RelativeColumn(1);
                        c.RelativeColumn(1);
                        c.RelativeColumn(1);
                        c.RelativeColumn(1);
                    });

                    table.Header(h =>
                    {
                        foreach (var t in new[] { "کد", "نام حساب", "بدهکار", "بستانکار", "مانده بدهکار", "مانده بستانکار" })
                        {
                            h.Cell().Background("#EEEEEE").Padding(3).Text(t).SemiBold();
                        }
                    });

                    foreach (var row in r.Rows)
                    {
                        table.Cell().Padding(3).Text(row.AccountCode);
                        table.Cell().Padding(3).Text(row.AccountName);
                        table.Cell().Padding(3).Text(row.TotalDebit.ToString("N0"));
                        table.Cell().Padding(3).Text(row.TotalCredit.ToString("N0"));
                        table.Cell().Padding(3).Text(row.BalanceDebit.ToString("N0"));
                        table.Cell().Padding(3).Text(row.BalanceCredit.ToString("N0"));
                    }

                    table.Cell().ColumnSpan(2).Padding(3).Background("#E8F1F8").Text("جمع کل").SemiBold();
                    table.Cell().Padding(3).Background("#E8F1F8").Text(r.TotalDebit.ToString("N0")).SemiBold();
                    table.Cell().Padding(3).Background("#E8F1F8").Text(r.TotalCredit.ToString("N0")).SemiBold();
                    table.Cell().Padding(3).Background("#E8F1F8").Text("");
                    table.Cell().Padding(3).Background("#E8F1F8").Text("");
                });

                page.Footer().AlignCenter().Text(t =>
                {
                    t.Span("صفحه ");
                    t.CurrentPageNumber();
                    t.Span(" از ");
                    t.TotalPages();
                });
            });
        });

        return doc.GeneratePdf();
    }

    public static byte[] ProfitLoss(ProfitLossReport r)
    {
        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A5);
                page.Margin(20);
                page.DefaultTextStyle(t => t.FontSize(9));

                page.Header().Text($"صورت سود و زیان — {r.FiscalYearLabel}")
                    .SemiBold().FontSize(12);

                page.Content().Column(col =>
                {
                    col.Item().PaddingBottom(4).Text("درآمدها").SemiBold();
                    foreach (var x in r.Revenues)
                        col.Item().Row(row =>
                        {
                            row.RelativeItem().Text(x.AccountName);
                            row.ConstantItem(90).AlignRight().Text(x.Amount.ToString("N0"));
                        });
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Text("جمع درآمدها").SemiBold();
                        row.ConstantItem(90).AlignRight().Text(r.TotalRevenue.ToString("N0")).SemiBold();
                    });

                    col.Item().PaddingTop(10).PaddingBottom(4).Text("هزینه‌ها").SemiBold();
                    foreach (var x in r.Expenses)
                        col.Item().Row(row =>
                        {
                            row.RelativeItem().Text(x.AccountName);
                            row.ConstantItem(90).AlignRight().Text(x.Amount.ToString("N0"));
                        });
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Text("جمع هزینه‌ها").SemiBold();
                        row.ConstantItem(90).AlignRight().Text(r.TotalExpense.ToString("N0")).SemiBold();
                    });

                    col.Item().PaddingTop(12).LineHorizontal(1);
                    col.Item().PaddingTop(6).Row(row =>
                    {
                        row.RelativeItem().Text(r.NetIncome >= 0 ? "سود خالص" : "زیان خالص").SemiBold().FontSize(11);
                        row.ConstantItem(100).AlignRight()
                            .Text(Math.Abs(r.NetIncome).ToString("N0")).SemiBold().FontSize(11);
                    });
                });
            });
        });

        return doc.GeneratePdf();
    }

    public static byte[] Journal(JournalReport r)
    {
        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A5.Landscape());
                page.Margin(16);
                page.DefaultTextStyle(t => t.FontSize(8));

                page.Header().Text($"دفتر روزنامه — {r.FiscalYearLabel} — {r.FromDate} تا {r.ToDate}")
                    .SemiBold().FontSize(11);

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.RelativeColumn(1); c.RelativeColumn(1); c.RelativeColumn(0.8f);
                        c.RelativeColumn(2); c.RelativeColumn(1); c.RelativeColumn(1);
                    });

                    table.Header(h =>
                    {
                        foreach (var t in new[] { "تاریخ", "شماره", "نوع", "حساب", "بدهکار", "بستانکار" })
                            h.Cell().Background("#EEEEEE").Padding(2).Text(t).SemiBold();
                    });

                    foreach (var row in r.Rows)
                    {
                        table.Cell().Padding(2).Text(row.Date);
                        table.Cell().Padding(2).Text(row.VoucherNo);
                        table.Cell().Padding(2).Text(row.Kind);
                        table.Cell().Padding(2).Text($"{row.AccountCode} {row.AccountName}");
                        table.Cell().Padding(2).AlignRight().Text(row.Debit.ToString("N0"));
                        table.Cell().Padding(2).AlignRight().Text(row.Credit.ToString("N0"));
                    }
                });
            });
        });
        return doc.GeneratePdf();
    }

    public static byte[] AccountBalances(AccountBalanceReport r)
    {
        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A5.Landscape());
                page.Margin(16);
                page.DefaultTextStyle(t => t.FontSize(8));

                page.Header().Text($"مانده حساب‌ها — {r.FiscalYearLabel} تا {r.ToDate}")
                    .SemiBold().FontSize(11);

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.RelativeColumn(1); c.RelativeColumn(2);
                        c.RelativeColumn(1); c.RelativeColumn(1); c.RelativeColumn(1);
                    });

                    table.Header(h =>
                    {
                        foreach (var t in new[] { "کد", "نام حساب", "ابتدای بدهکار", "حرکت", "پایان" })
                            h.Cell().Background("#EEEEEE").Padding(3).Text(t).SemiBold();
                    });

                    foreach (var row in r.Rows)
                    {
                        table.Cell().Padding(3).Text(row.AccountCode);
                        table.Cell().Padding(3).Text(row.AccountName);
                        table.Cell().Padding(3).AlignRight().Text(row.ClosingDebit.ToString("N0"));
                        table.Cell().Padding(3).AlignRight().Text((row.PeriodDebit + row.PeriodCredit).ToString("N0"));
                        table.Cell().Padding(3).AlignRight().Text(row.ClosingDebit.ToString("N0"));
                    }
                });
            });
        });
        return doc.GeneratePdf();
    }

    public static byte[] CashFlow(CashFlowReport r)
    {
        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A5.Landscape());
                page.Margin(16);
                page.DefaultTextStyle(t => t.FontSize(9));

                page.Header().Text($"جریان وجوه — {r.FiscalYearLabel} — {r.FromDate} تا {r.ToDate}")
                    .SemiBold().FontSize(11);

                page.Content().Row(row =>
                {
                    row.RelativeItem().Column(col =>
                    {
                        col.Item().Text("ورودی‌ها").SemiBold();
                        foreach (var x in r.Inflows)
                            col.Item().Row(rr =>
                            {
                                rr.RelativeItem().Text($"{x.AccountCode} {x.AccountName}");
                                rr.ConstantItem(80).AlignRight().Text(x.Inflow.ToString("N0"));
                            });
                    });

                    row.ConstantItem(16);

                    row.RelativeItem().Column(col =>
                    {
                        col.Item().Text("خروجی‌ها").SemiBold();
                        foreach (var x in r.Outflows)
                            col.Item().Row(rr =>
                            {
                                rr.RelativeItem().Text($"{x.AccountCode} {x.AccountName}");
                                rr.ConstantItem(80).AlignRight().Text(x.Outflow.ToString("N0"));
                            });
                    });
                });

                page.Footer().AlignCenter().Text(t =>
                {
                    t.Span("خالص: ");
                    t.Span(r.NetCashFlow.ToString("N0")).SemiBold();
                });
            });
        });
        return doc.GeneratePdf();
    }



    public static byte[] Voucher(VoucherDto v)
    {
        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A5.Landscape());
                page.Margin(16);
                page.DefaultTextStyle(t => t.FontSize(9));

                page.Header().Row(row =>
                {
                    row.RelativeItem().Text($"سند {v.VoucherNoText}").SemiBold().FontSize(12);
                    row.ConstantItem(120).AlignRight().Text($"تاریخ: {v.VoucherDate}");
                    row.ConstantItem(100).AlignRight().Text($"وضعیت: {v.State}");
                });

                page.Content().PaddingTop(8).Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.RelativeColumn(0.5f);
                        c.RelativeColumn(2);
                        c.RelativeColumn(1);
                        c.RelativeColumn(1);
                        c.RelativeColumn(1);
                    });

                    table.Header(h =>
                    {
                        foreach (var t in new[] { "#", "حساب", "طرف", "بدهکار", "بستانکار" })
                            h.Cell().Background("#EEEEEE").Padding(3).Text(t).SemiBold();
                    });

                    foreach (var l in v.Lines)
                    {
                        table.Cell().Padding(3).Text(l.LineNo.ToString());
                        table.Cell().Padding(3).Text($"{l.AccountCode} {l.AccountName}");
                        table.Cell().Padding(3).Text(l.PartyName ?? "");
                        table.Cell().Padding(3).AlignRight().Text(l.Debit.ToString("N0"));
                        table.Cell().Padding(3).AlignRight().Text(l.Credit.ToString("N0"));
                    }

                    table.Cell().ColumnSpan(3).Padding(3).Background("#E8F1F8").Text("جمع").SemiBold();
                    table.Cell().Padding(3).Background("#E8F1F8").AlignRight()
                        .Text(v.TotalDebit.ToString("N0")).SemiBold();
                    table.Cell().Padding(3).Background("#E8F1F8").AlignRight()
                        .Text(v.TotalCredit.ToString("N0")).SemiBold();
                });

                if (!string.IsNullOrWhiteSpace(v.Description))
                    page.Footer().PaddingTop(8).Text($"شرح: {v.Description}");
            });
        });

        return doc.GeneratePdf();
    }
}
