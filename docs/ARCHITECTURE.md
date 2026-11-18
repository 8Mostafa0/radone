# رادوان — معماری فنی (فاز ۱)

وضعیت: پیش‌نویس — قبل از کدنویسی  
پشته تأییدشده: **C# · WPF (MVVM) · PostgreSQL**  
محیط توسعه فعلی: Windows · .NET SDK 9.0.305 موجود · PostgreSQL/Docker نصب نیست (نیاز به نصب یا بسته‌سازی)

---

## ۱. نمای کلی

```
┌─────────────────────────────────────────────────────────┐
│  RadOne.App  (WPF · .NET 9 · MVVM)                      │
│  Views / ViewModels / Themes / Resources                │
└──────────────────────────┬──────────────────────────────┘
                           │  IMessenger / Service Locator
┌──────────────────────────▼──────────────────────────────┐
│  RadOne.Application  (Use-cases · DTO · Validation)     │
└──────────────────────────┬──────────────────────────────┘
                           │
        ┌──────────────────┼──────────────────┐
        ▼                  ▼                  ▼
┌───────────────┐  ┌───────────────┐  ┌───────────────┐
│ RadOne.Domain │  │RadOne.Infrastructure│ │ RadOne.Reports│
│ هسته حسابداری │  │ EF Core + PG │  │ تراز/روزنامه/ │
│ محض (Pure)    │  │ Repos · Log   │  │ مانده حساب‌ها │
└───────────────┘  └───────┬───────┘  └───────────────┘
                           │
                   ┌───────▼───────┐
                   │  PostgreSQL   │
                   │  (آفلاین/شبکه)│
                   └───────────────┘
```

**اصل کلیدی:** هسته حسابداری (`RadOne.Domain`) **هیچ وابستگی** به WPF، EF Core یا دیتابیس ندارد. تمام قواعد تراز، شماره‌گذاری، سال مالی و انطباق سند در این لایه و با Unit Test پوشش داده می‌شوند.

---

## ۲. راه‌حل‌ها (Projects)

| راه‌حل | نوع | مسئولیت |
|--------|-----|---------|
| `RadOne.sln` | Solution | کل پروژه |
| `RadOne.Domain` | classlib | موجودیت‌ها، Value Objects، قواعد حسابداری، خطاهای دامنه |
| `RadOne.Application` | classlib | Use-case‌ها (Command/Query)، DTO، Validatorهای FluentValidation |
| `RadOne.Infrastructure` | classlib | EF Core DbContext، Repositoryها، Migrations، لاگ ممیزی، پشتیبان‌گیری |
| `RadOne.Reports` | classlib | محاسبه تراز آزمایشی، دفتر روزنامه، مانده حساب‌ها |
| `RadOne.App` | net9.0-windows (WPF) | Views، ViewModels، Themes، Navigation، Dialogs |
| `RadOne.Domain.Tests` | xunit | تست هسته حسابداری |
| `RadOne.Integration.Tests` | xunit | تست EF + PostgreSQL (Testcontainers در CI؛ در محیط بدون Docker از PG محلی) |

**نسخه هدف:** .NET 9 LTS · C# 13 · WPF با CommunityToolkit.Mvvm.

---

## ۳. هسته حسابداری (Domain)

### ۳.۱ موجودیت‌های اصلی

```
Company                شرکت (داده مستقل)
 ├── FiscalYear        سال مالی (فقط یک Active=true به ازای شرکت)
 │    └── NumberingRule الگوی شماره‌گذاری (تاریخچه‌دار)
 ├── Account           سرفصل/حساب (درختی، کد یکتا در شرکت)
 ├── Party             طرف حساب
 ├── Voucher           سند (شماره، تاریخ، نوع، وضعیت)
 │    ├── VoucherLine  ردیف سند (بدهکار/بستانکار + حساب + طرف)
 │    └── VoucherLink  انطباق/پیوند سند (مرجع، اختتام، اصلاحی)
 └── AuditLog          لاگ ممیزی
```

### ۳.۲ وضعیت‌های سند (VoucherState)

```
Draft (موقت) ──ثبت──► Posted (قطعی) ──انطباق──► Reconciled (منطبق)
    │                     │
    └── حذف فقط در Draft   └── بازگشت به Draft فقط با مجوز حسابدار/مدیر
                            و ثبت رویداد لاگ
```

### ۳.۳ نوع سند (VoucherKind)

| Kind | نام فارسی | قاعده خاص |
|------|-----------|-----------|
| `Normal` | عادی | بدهکار = بستانکار الزامی |
| `Opening` | افتتاحیه | فقط در شروع سال؛ مرجع = سال قبل |
| `Closing` | اختتامیه | فقط پایان سال؛ بستن حساب‌های سود/زیان |
| `Correction` | اصلاحی | باید به سند مرجع (ReferenceVoucherId) متصل باشد |

### ۳.۴ قواعد غیرقابل مذاکره (Invariants)

1. **تراز:** `sum(Debit) == sum(Credit)` برای هر سند — در Domain و در DB Check.
2. **سال فعال:** ثبت/ویرایش سند فقط در `FiscalYear` با `Status=Active` و تاریخ سند داخل بازه آن سال.
3. **تک‌فعالی:** حداکثر یک `FiscalYear` فعال به ازای هر `CompanyId` — قید یکتای جزئی (Partial Unique Index).
4. **شماره سند:** پس از `Posted` تغییر نمی‌کند. الگوی جدید فقط به اسناد آینده اعمال می‌شود.
5. **بازگشایی سال:** فقط `SystemAdmin` یا `CompanyManager`؛ سال فعال فعلی باید اول `TemporarilyClosed` شود؛ تمام گذارها در `AuditLog`.
6. **یکپارچگی شرکتی:** هر ردیف سند فقط می‌تواند حساب/طرف/سندِ **همان شرکت** را ارجاع دهد.

### ۳.۵ وضعیت‌های سال مالی (FiscalYearStatus)

```
Future ──شروع──► Active ──بستن──► Closed ──(مدیر)──► TemporarilyClosed
                     ▲                                 │
                     └────────── فعال‌سازی مجدد ◄──────┘
  Closed ──(مدیر + تأیید)──► Reopened ──بستن دوباره──► Closed
```

- `Active`: تنها سالِ اجازه ثبت.
- `Closed`: فقط‌خواندنی برای ثبت؛ گزارش‌ها باز.
- `TemporarilyClosed` / `Reopened`: حالت‌های میانی ثبت‌شده در لاگ؛ پس از اتمام کار به `Closed` و `Active` برمی‌گردند.

### ۳.۶ الگوی شماره‌گذاری (NumberingRule)

```csharp
enum NumberingMode {
  PerYearFrom1,      // شروع از ۱ در هر سال مالی
  Continuous,        // شماره پیوسته بین سال‌ها
  YearPrefix         // قالب ۱۴۰۳-۰۰۰۰۰۱
}
```

- قواعد به صوره **تاریخچه‌دار** نگهداری می‌شوند (`NumberingRule` + `EffectiveFrom`).
- **قفل پس از اولین سند:** پس از ثبت اولین سند شرکت، الگو در UI قفل می‌شود. تغییر فقط با مجوز `SystemAdmin`/`CompanyManager` + دلیل اجباری → قانون جدید INSERT، قبلی `is_active=false`، رویداد `NUMBERING_LOCK`/`NUMBERING_CHANGE` در لاگ. **شماره‌های قبلی دست‌نخورده.**
- شماره بعدی از Max(شماره‌های صادرشده با همان الگو/سال) + ۱ محاسبه می‌شود — نه از شمارنده حافظه‌ای تنها (مقاوم در برابر ری‌استارت).

### ۳.۷ ثبت خودکار افتتاحیه/اختتامیه (Auto Voucher)

| عملیات | ورودی | خروجی |
|--------|-------|-------|
| `BuildClosingPreview(fiscalYearId)` | سال فعال | پیش‌نمایش ردیف‌ها: مانده هر حساب درآمد/هزینه → بستن به «سود/زیان سال جاری» |
| `CommitClosing(preview)` | پیش‌نمایش تأییدشده | Voucher kind=`Closing`، Draft؛ کاربر قطعی می‌کند |
| `BuildOpeningPreview(newFyId)` | سال جدید + سال قبل | ردیف افتتاحیه از مانده حساب‌های دائمی (دارایی/بدهی/حقوق صاحبان) |
| `CommitOpening(preview)` | پیش‌نمایش تأییدشده | Voucher kind=`Opening`، `reference_voucher_id`=سند اختتامیه |

**قواعد:**
- اختتامیه فقط برای سال `Active` (یا پیش از بستن)؛ افتتاحیه فقط برای سال جدید پس از بستن سال قبل.
- جلوگیری از دوباره‌سازی اگر سند همان نوع قبلاً ثبت شده.
- حساب‌های صفرمانده حذف؛ ردیف‌ها حتماً تراز.
- تاریخ: آخرین روز سال (اختتامیه) / اولین روز سال (افتتاحیه).
- شماره از `INumberingService`؛ در لاگ با `origin=Auto` و رویداد `AUTO_VOUCHER_*`.

### ۳.۸ ویزارد اولین اجرا (First-Run Wizard)

```
IsFirstRun = (شرکت ندارد) OR (سال فعال ندارد) OR (سندی ثبت نشده)
```

| قدم | محتوا | خروجی |
|-----|-------|-------|
| ۱ | نام/کد شرکت | `Company` |
| ۲ | سال مالی (پیش‌فرض امسال شمسی) + الگوی شماره‌گذاری (پیش‌فرض `YearPrefix`) | `FiscalYear=Active` + `NumberingRule` |
| ۳ | راهنمای/ثبت اولین سند | اولین `Voucher` → **قفل الگو** |

- نمایش Modal پس از ورود تا تکمیل.
- «بعداً» فقط پس از قدم‌های ۱ و ۲.
- پایان: AuditLog `FIRST_RUN_COMPLETE`.

---

## ۴. لایه Application (Use-caseها)

الگو: **MediatR-style** سبک یا مستقیم Service — برای سادگی فاز ۱، **سرویس‌های явی** با Interface:

| سرویس | مثال عملیات |
|-------|-------------|
| `ICompanyService` | Create, Update, List |
| `IFiscalYearService` | Activate, Close, TempClose, Reopen, History |
| `INumberingService` | GetNextNumber, IsLocked, ChangeRule (پس از قفل + مدیر + دلیل) |
| `IAutoVoucherService` | BuildClosingPreview, CommitClosing, BuildOpeningPreview, CommitOpening |
| `IFirstRunService` | IsFirstRun, CompleteStep1/2/3 |
| `IAccountService` | Tree, Create, Update, Deactivate |
| `IPartyService` | CRUD + جستجو |
| `IVoucherService` | Create(Draft), Edit, Post, Unpost, Delete, GetById, Search |
| `IReconcileService` | Link, Unlink, ListByVoucher |
| `IReportService` | TrialBalance, GeneralLedger, AccountBalances |
| `IAuditService` | Query filters |
| `IBackupService` | BackupNow, Restore, ListBackups |

**Validation:** FluentValidation در Application — پیام‌های فارسی، خطای دامنه از Domain با کد `ErrorCodes.*` به UI ترجمه می‌شود.

---

## ۵. دسترسی داده (Infrastructure)

- **EF Core 9 + Npgsql**
- یک `RadOneDbContext` با `ICompanyScope` (Filter بین شرکت‌ها در همان دیتابیس).
- **Strategy چنددیتابیسی برای فاز ۱:** یک دیتابیس مشترک با ستون `company_id` + Global Query Filter (ساده، بکاپ آسان).
- **گزینه آفلاین تک‌کاربره:** همان PostgreSQL محلی (سرویس Windows) — طبق نیازمندی سند.
- **گزینه شبکه‌ای:** یک سرور PostgreSQL مرکزی؛ کلاینت‌ها با Connection String پیکربندی‌شده از فایل `%AppData%\RadOne\connection.json`.
- Migrations: همیشه از Infrastructure؛ در استارت‌اپ اگر `AutoMigrate=true` باشد اعمال می‌شود.
- **Transaction:** ثبت سند + افزایش شمارنده + AuditLog در یک Transaction.

---

## ۶. لاگ ممیزی (Audit)

رویدادهای الزامی فاز ۱:

| EventCode | شرح |
|-----------|-----|
| `USER_LOGIN` / `USER_LOGOUT` | ورود/خروج |
| `COMPANY_CREATE` / `UPDATE` | شرکت |
| `FY_ACTIVATE` / `FY_CLOSE` / `FY_TEMP_CLOSE` / `FY_REOPEN` | سال مالی |
| `NUMBERING_CHANGE` | تغییر الگوی شماره‌گذاری (با دلیل) |
| `NUMBERING_LOCK` | قفل الگو پس از اولین سند |
| `AUTO_VOUCHER_CLOSING` / `AUTO_VOUCHER_OPENING` | ساخت خودکار اختتامیه/افتتاحیه |
| `FIRST_RUN_COMPLETE` | پایان ویزارد اولین اجرا |
| `VOUCHER_CREATE` / `EDIT` / `POST` / `UNPOST` / `DELETE` | سند |
| `RECONCILE_LINK` / `UNLINK` | انطباق |
| `BACKUP_CREATE` / `RESTORE` | پشتیبان |
| `PERMISSION_CHANGE` | تغییر مجوز |

ساختار رکورد: `Id, OccurredAtUtc, ActorUserId, CompanyId?, EntityType, EntityId, EventCode, BeforeJson?, AfterJson?, Ip/Device?, CorrelationId`.

UI: صفحه «لاگ ممیزی» با فیلتر تاریخ شمسی، کاربر، نوع رویداد.

---

## ۷. گزارش‌ها (RadOne.Reports)

| گزارش | ورودی | خروجی |
|-------|-------|-------|
| تراز آزمایشی | شرکت، سال، بازه تاریخ، سطح سرفصل | هر حساب: بدهکار، بستانکار، مانده، جمع کل‌ها |
| دفتر روزنامه | بازه تاریخ، حساب/طرف، نوع سند | ردیف‌های سند به ترتیب تاریخ+شماره |
| مانده حساب‌ها | بازه تا تاریخ، گروه حساب | مانده پایانی هر حساب/طرف |

- محاسبات در SQL (View/توضیحات) یا LINQ بهینه — با ایندکس روی `(company_id, fiscal_year_id, date)` و `(company_id, account_id)`.
- خروجی اولیه: Grid + چاپ/PDF ساده (فاز ۱: Grid و Export CSV/Excel کافی است).

---

## ۸. رابط کاربری WPF

### ۸.۱ الگوی MVVM

- **CommunityToolkit.Mvvm** (`ObservableObject`, `RelayCommand`, `ObservableRecipient`).
- Navigation: `INavigationService` با View-first یا ViewModel-first — پیشنهاد: **ViewModel-first** با `DataTemplate` mapping.
- Dialog: `IDialogService` (تأیید حساس، خطا، انتخاب شرکت).
- Тема: ResourceDictionaries برای Light/Dark + سوییچ زنده.

### ۸.۲ ساختار پوشه App

```
RadOne.App/
  Views/            XAML ها (MainWindow, Login, Dashboard, Vouchers, ...)
  ViewModels/       هر صفحه VM
  Services/         Navigation, Dialog, Session (کاربر/شرکت/سال فعال)
  Themes/           Light.xaml, Dark.xaml, Colors.xaml, Typography.xaml
  Resources/        فونت Vazirmatn، آیکون‌ها
  Converters/       ShamsiDate, MoneyFormat, BooleanToVisibility
```

### ۸.۳ جلسه (Session)

`ISessionContext` در حافظه:
- `CurrentUser`, `CurrentCompany`, `ActiveFiscalYear`, `Permissions`
- با تغییر شرکت یا سال → Refresh منو، پیشخوان، شمارنده سند.

---

## ۹. احراز هویت و مجوز (فاز ۱)

- کاربران داخل PostgreSQL (نه Azure AD).
- رمز: **PBKDF2** (یا Argon2 با پکیج managed) — ذخیره فقط Hash.
- نقش‌ها: ساده (Role per user per company) + جدول Permission برای انعطاف.
- بررسی مجوز در Application (نه فقط UI) — UI مخفی‌کردن + سرویس رد می‌کند.

---

## ۱۰. پشتیبان‌گیری

- **روش:** `pg_dump` با Connection String جاری یا `COPY` سطح پایه‌تر از اپ.
- خروجی: `%AppData%\RadOne\Backups\RadOne_1405-08-12_1430.sql.gz`
- بازیابی: فقط مدیر سیستم/مدیر شرکت + تأیید دومرحله + هشدار «جایگزینی داده‌ها».
- UI ساده: دکمه «پشتیبان حالا»، لیست فایل‌ها، «بازیابی از فایل».

---

## ۱۱. مهاجرت داده (Import)

- قالب ورود: Excel/CSV با هدر فارسی (سرفصل، طرف، بدهکار، بستانکار، تاریخ، شرح).
- **پیش‌نمایش خطا:** قبل از Commit، خطاهای هر ردیف (ردیف ۱۲: تاریخ نامعتبر؛ ردیف ۲۰: سرفصل وجود ندارد…) + دکمه «دانلود گزارش خطا».
- امکان «فقط ردیف‌های سالم وارد شوند» با تأیید.

---

## ۱۲. پیکربندی و انتشار

| مورد | مقدار |
|------|-------|
| Target | `net9.0-windows` · x64 |
| Connection | فایل JSON محلی + پنجره تست اتصال |
| AutoMigrate | true در دسکتاپ تک‌کاربر؛ false پیشنهادی در شبکه (اجرای Migration توسط مدیر) |
| زبان UI | فارسی (پیش‌فرض و تنها در فاز ۱) |
| Publish | `dotnet publish -c Release -r win-x64 --self-contained false` یا فریم‌ورک-دیپندنت |

**پیش‌نیاز محیط توسعه/اجرای شبکه:** نصب PostgreSQL 16+ (یا ارائه نسخه Portable/محلی در بسته نصب) — در حال حاضر روی این ماشین نصب نیست.

---

## ۱۳. تست

| سطح | ابزار | پوشش |
|-----|-------|------|
| Unit | xUnit | تراز سند، شماره‌گذاری + قفل، گذار سال مالی، انطباق، پیش‌نمایش اختتامیه/افتتاحیه، منطق ویزارد |
| Integration | xUnit + EF InMemory/SQLite یا PG | Repository، تراز دیتابیسی |
| UI Smoke | دستی / انتخابی Appium بعداً | ثبت سند، گزارش، بستن سال |

**Definition of Done هر Use-case:** Unit Test سبز + پیام خطای فارسی + لاگ رویداد.

---

## ۱۴. تصمیم‌های باز

| موضوع | گزینه‌ها | پیشنهاد فاز ۱ |
|-------|---------|----------------|
| MediatR vs سرویس مستقیم | هر دو | سرویس مستقیم (کم‌پیچیدگی) |
| دیتابیس مشترک vs هر شرکت یک DB | هر دو | مشترک + `company_id` |
| Embedded PG در نصب | بله/خیر | بعداً؛ فاز ۱ نصب PG سیستمی |
| Blazor Server جایگزین WPF | — | خیر؛ تأییدشده WPF |
| گزارش PDF با iText/QuestPDF | فاز ۱ فقط Grid+Excel | QuestPDF در فاز ۲ |

---

## ۱۵. نقشه راه کدی پیشنهادی (ترتیب پیاده‌سازی)

1. Solution + Domain (موجودیت‌ها + قواعد تراز/سال/شماره + قفل الگو) + Unit Tests  
2. Infrastructure (DbContext + Migrations + Repository)  
3. Application (شرکت، سال مالی، شماره‌گذاری، ویزارد اولین اجرا)  
4. App: Shell، تم فارسی، ورود، ناوبری، Wizard  
5. سرفصل + طرف حساب  
6. فرم سند + تراز زنده + لیست/جزئیات  
7. انطباق سند + **ساخت خودکار اختتامیه/افتتاحیه**  
8. گزارش‌های پایه  
9. لاگ ممیزی + مجوزها  
10. پشتیبان‌گیری + Import با پیش‌نمایش خطا  

ترتیب ۱–۴ «ستون فقرات»، ۵–۷ «هسته حسابداری»، ۸–۱۰ «تحویل فاز ۱» است.

---

## ۱۶. قواعد توسعه UI (UI Development Rules)

این قواعد برای حفظ هماهنگی و جلوگیری از پراکندگی است. (ممیزی P3-3)

### ۱۶.۱ اصول

1. **Resource-first** — هر رنگ/فونت/اندازه جدید ابتدا به `Themes/*.xaml` اضافه شود، سپس در View مصرف شود. هیچ هاردکد جدیدی وارد XAML نشود.
2. **منبع واحد فارسی‌سازی** — همه تاریخ‌ها و اعداد از `RadOne.App.Services.PersianFormat` بیایند. تغییر قالب = تغییر یک فایل.
3. **پیام خطا** — هرگز `ex.Message` خام نمایش داده نشود؛ فقط `ErrorTranslator.ToFarsi(ex)`.
4. **بارگذاری امن** — همه هندلرهای `Loaded` از `SafeLoad.RunAsync` استفاده کنند.
5. **MVVM** — View جدید = ViewModel با `CommunityToolkit.Mvvm` (`[ObservableProperty]`, `[RelayCommand]`). View فقط binding؛ منطق در VM. سرویس‌ها از constructor injection.
6. **DI** — Viewها و ViewModelها در `App.OnStartup` ثبت شوند؛ در `NavigateTo` از `App.Get<T>()` استفاده شود نه `new`.
7. **راست‌چینی** — هر ریشه XAML باید `FlowDirection="RightToLeft"` داشته باشد.
8. **معیار پذیرش** — هر تغییر UI باید یک سناریو به `ACCEPTANCE.md` اضافه کند.

### ۱۶.۲ الگوی View جدید

```
Views/FooView.xaml          ← FlowDirection=RTL + Style از Themes
Views/FooView.xaml.cs       ← کانستراکتور(سرویس‌ها, SessionContext) + SafeLoad
ViewModels/FooViewModel.cs  ← [ObservableProperty] + [RelayCommand]
App.xaml.cs                 ← sc.AddTransient<FooViewModel>(); sc.AddTransient<FooView>();
MainWindow.NavigateTo       ← "foo" => App.Get<FooView>()
```

### ۱۶.۳ فهرست Viewهای مهاجرت‌یافته به MVVM

| View | ViewModel | وضعیت |
|------|-----------|-------|
| `VoucherEditView` | `VoucherEditViewModel` | ✅ مهاجرت‌شده (P3-1) |
| سایر Viewها | — | code-behind (مهاجرت تدریجی) |