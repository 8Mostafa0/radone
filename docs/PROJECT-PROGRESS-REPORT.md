# گزارش جامع پیشرفت پروژه رادوان

**تاریخ:** آبان ۱۴۰۵ / نوامبر ۲۰۲۶  
**وضعیت:** فاز ۱ کامل · فاز ۲ (P0/P1/P2/P3) عمدتاً پیاده‌سازی‌شده · **بازبینی و اقدامات تکمیلی باز است** — مرجع: `docs/REQUIRED-ACTIONS.md`  
**نام موقت:** رادوان (RadOne)  
**پشته:** C# · WPF (MVVM) · PostgreSQL · .NET 9

> **هشدار صداقت:** این گزارش بر اساس آخرین اجرای شناخته‌شده نوشته شده. ادعاهای «کامل/صفر مطلق» باید با `git log` و لاگ تست تازه تأیید شوند. فهرست اقدامات باز و تأییدنشده در `docs/REQUIRED-ACTIONS.md` است.

---

## ۱. خلاصه مدیریتی

پروژه **رادوان** — نرم‌افزار حسابداری چندشرکتی فارسی و شمسی — از صفر تا نسخه قابل تحویل اولیه پیاده‌سازی شد. مسیر کار شامل طراحی کامل، پیاده‌سازی فاز ۱ (M0–M8)، فاز ۲ (قابلیت‌های پیشرفته)، دو دور ممیزی UI/UX و رفع بخش زیادی از یافته‌ها بود. **بازبینی مستقل چند یافته را ناقص/stub یا بدون پذیرش دستی گزارش کرده** (C5, M16, M9, P2-4 و…) — جزئیات در `REQUIRED-ACTIONS.md`.

| شاخص | مقدار |
|------|-------|
| پروژه‌های Solution | **۸** (Domain, Application, Infrastructure, Reports, App, ۲ تست، DbTool) |
| فایل‌های منبع C# | **~۱۰۰** (~۱۱٬۳۵۰ خط) |
| فایل‌های XAML | **۲۹** (۲۳ View) |
| تست‌ها (آخرین اجرای ثبت‌شده) | **۶۹** (۵۷ Domain + ۱۲ یکپارچه/پذیرش) — **نیازمند اجرای تازه برای استناد** |
| Git commits | ۷+ (به‌روزرسانی در `REQUIRED-ACTIONS`) |
| وضعیت بیلد | ✅ Debug/Release در آخرین اجرا بدون خطا — **ممکن است هشدار جدید باشد** |
| وضعیت Smoke | ✅ در آخرین اجرا |

---

## ۲. مراحل انجام‌شده به ترتیب

### ۲.۱ طراحی و مستندات (قبل از کدنویسی)

پنج سند طراحی بر اساس نیازمندی‌های اولیه تولید شد:

| سند | محتوا |
|-----|--------|
| `DESIGN.md` | جهت سبک، پالت رنگ، تایپوگرافی، اصول UX فارسی/شمسی، ماتریس ۵ نقش، فهرست ۱۹ صفحه، لحظه‌های امضای محصول |
| `docs/ARCHITECTURE.md` | معماری لایه‌ای (Domain → Application → Infrastructure → App)، قواعد دامنه، ترتیب پیاده‌سازی، **قواعد توسعه UI** |
| `docs/DATABASE.md` | DDL کامل PostgreSQL: ۱۵+ جدول، ایندکس‌ها، کوئری‌های مالی |
| `docs/SCREENS.md` | جریان صفحه به صفحه، دیالوگ‌های حساس، حالت‌های خطا |
| `docs/ROADMAP.md` | ۸ مایل‌استون M0–M8، معیارهای پذیرش، بک‌لوگ |

### ۲.۲ آماده‌سازی محیط (M0)

- نصب **PostgreSQL 17** از طریق winget + ساخت دیتابیس `radone` و `radone_test`
- دانلود فونت **Vazirmatn** و قرار دادن در `assets/fonts/`
- ساخت Solution با ۷ پروژه + افزودن پکیج‌ها (EF Core، Npgsql، CommunityToolkit.Mvvm، FluentValidation، xUnit)
- پوسته Shell ویندوز با ناوبری فارسی راست‌چین

### ۲.۳ هسته Domain (M1)

- **موجودیت‌ها:** Company, FiscalYear (+تاریخچه گذارها), NumberingRule, Account, Party, Voucher/Line, VoucherLink, AuditLog, User, Approval (فاز ۲), Product/StockMove (فاز ۲)
- **Value Objects:** `Money` (ریال صحیح)، `SolarDate` (شمسی با کبیسه)
- **سرویس‌های خالص:** تراز سند، شماره‌گذاری با قفل، گردش ۵ مرحله‌ای بازگشایی سال، پیش‌نمایش اختتامیه/افتتاحیه
- **۵۷ Unit Test** پوشش‌دهنده همه قواعد

### ۲.۴ Infrastructure (M2)

- `RadOneDbContext` با تبدیل‌کننده‌های `Money`↔decimal و `SolarDate`↔int
- Migration اولیه `InitialCreate` و اعمال روی PostgreSQL
- **Advisory Lock** برای شماره‌گذاری امن شبکه (`AllocateAndSaveAsync`)
- `EfAuditWriter` برای لاگ ممیزی
- `PasswordHasher` با PBKDF2
- **DbTool** با دستورات `init` / `seed` / `test` / `drop`
- Seed: کاربر admin، شرکت نمونه، سال ۱۴۰۵، ۱۶ سرفصل، الگوی YearPrefix

### ۲.۵ فاز ۱ — قابلیت‌های اصلی (M3–M8)

| مایل‌استون | تحویل |
|-----------|-------|
| **M3** | فرم شرکت‌ها، سال مالی با بازگشایی ۵ گامی، شماره‌گذاری با قفل، ویزارد ۳ قدمی اولین اجرا، ورود با نقش‌ها |
| **M4** | درخت سرفصل‌ها، CRUD طرف حساب‌ها + جستجو |
| **M5 ★** | فرم ثبت سند با **تراز زنده**، فهرست/جزئیات، موقت/قطعی/انطباق، ساخت خودکار اختتامیه/افتتاحیه |
| **M6** | تراز آزمایشی، دفتر روزنامه، مانده حساب‌ها + خروجی CSV |
| **M7** | لاگ ممیزی، پشتیبان‌گیری با pg_dump، Import CSV با پیش‌نمایش خطا، ماتریس مجوز |
| **M8** | ۵ سناریوی پذیرش یکپارچه، راهنمای ۹ موضوعی، `ACCEPTANCE.md`، بسته Release با `publish.ps1` |

### ۲.۶ فاز ۲ — قابلیت‌های پیشرفته

| اولویت | تحویل |
|--------|-------|
| **P1** | صورت سود و زیان · ترازنامه · پیشخوان KPI با نمودار درآمد/هزینه |
| **P1** | گردش تأیید اسناد چندسطحی (سطوح قابل تعریف، تأیید/رد با دلیل) |
| **P1** | کنترل موجودی کالا (رسید/حواله/اصلاح + هشدار زیر حداقل) |
| **P2** | خروجی PDF با QuestPDF (تراز، سود/زیان، سند، روزنامه، مانده) |
| **P2** | پشتیبان زمان‌بندی‌شده (`ScheduledBackupService`) |

### ۲.۷ ممیزی UI/UX — دور اول (`UI-UX-AUDIT.md`)

گزارش کامل با **۵۷ یافته** (۶ بحرانی، ۱۱ بالا، ۲۴ متوسط، ۱۶ پایین) و نقشه راه فازبندی P0–P3:

| فاز | آیتم‌های اجراشده |
|-----|-----------------|
| **P0** | C1 رفع خالی بودن فرم سند (DataContext) · C2 جلوگیری از کرش (`SafeLoad` + `DispatcherUnhandledException`) · C3 `ErrorTranslator` فارسی · C4 حذف وعده دروغین Undo · C5 تکمیل SyncNav · C9 نام فارسی صفحه‌ها · M10 رفع بن‌بست ویزارد |
| **P1** | `PersianFormat` (ارقام فارسی) · تاریخ شمسی در لاگ/بکاپ/تاریخچه · `SettingsView` واقعی (اندازه فونت + ارقام) · یکدستی DataGrid |
| **P2** | `VoucherDetailView` · انطباق سند · «پایان بازگشایی» · انتخاب شرکت |
| **P3** | `VoucherEditViewModel` (اولین مهاجرت MVVM) · ثبت Viewها در DI · قواعد UI در ARCHITECTURE |

### ۲.۸ ممیزی UI/UX — دور دوم (`UI-UX-REMAINING-ACTIONS.md`)

۲۴ مورد باقی‌مانده با **پروتکل Git مرحله‌ای** اجرا شد:

| مرحله | commit | tag | محتوا |
|-------|--------|-----|-------|
| قدم صفر | `8a21d16` | `baseline-uiux` | `git init` + `.gitignore` + baseline |
| P0 | `edd1567` | `uiux-p0-done` | C6 خروج امن · C7 حذف رمز پیش‌پر · C3b پاک‌سازی `ex.Message` |
| P1 | `5d1537d` | `uiux-p1-done` | `Text.Numeric` · ارقام فارسی Dashboard · تاریخ امروز · براش‌های `DangerSoft`/`OnAccent` · KPI مدرن |
| P2 | `c131dcb` | `uiux-p2-done` | جستجوی نوار بالا · تأیید حذف Draft · بَج سال کلیک‌پذیر · دابل‌کلیک پیشخوان · دکمه‌ای اختتامیه/افتتاحیه · PDF روزنامه/مانده · فیلتر نقش · نشانگر بارگذاری |
| P3 | `adc7f18` | `uiux-p3-milestone` | ثبت **همه ۲۳ View** در DI + `NavigateTo` با `App.Get<T>` |

---

## ۳. معماری نهایی

```
RadOne/
├── src/
│   ├── RadOne.Domain/          هسته حسابداری خالص (بدون وابستگی)
│   ├── RadOne.Application/     DTO + اینترفیس‌ها
│   ├── RadOne.Infrastructure/  EF Core + سرویس‌ها + PDF + پشتیبان
│   ├── RadOne.Reports/         (محاسبات گزارش)
│   └── RadOne.App/             WPF فارسی RTL + ViewModels
│       ├── Views/              ۲۳ View
│       ├── ViewModels/         VoucherEditViewModel (الگوی MVVM)
│       ├── Services/           PersianFormat, ErrorTranslator, SafeLoad, Session
│       └── Themes/             Colors, Typography, Controls (مدرن)
├── tests/
│   ├── RadOne.Domain.Tests/    ۵۷ تست
│   └── RadOne.Integration.Tests/ ۱۲ تست (شامل ۵ پذیرش)
├── tools/RadOne.DbTool/        init / seed / test / drop
├── scripts/publish.ps1         بسته‌بندی Release
├── docs/                       طراحی + ممیزی + پذیرش
└── artifacts/RadOne-1.0.0/     بسته تحویل
```

**الگوی لایه‌ای:** Domain (خالص) ← Application (interface) ← Infrastructure (پیاده‌سازی) ← App (WPF/MVVM)

---

## ۴. قابلیت‌های کلیدی محصول

### حسابداری
- چندشرکتی با داده مستقل
- سال مالی تک‌فعال + بازگشایی ۵ گامی با لاگ کامل
- شماره‌گذاری ۳ الگو + **قفل پس از اولین سند**
- سند: عادی/افتتاحیه/اختتامیه/اصلاحی · موقت/قطعی/منطبق
- **تراز زنده** در فرم ثبت
- ساخت **خودکار** اختتامیه/افتتاحیه با پیش‌نمایش

### گزارش‌ها
- تراز آزمایشی · دفتر روزنامه · مانده حساب‌ها
- صورت سود و زیان · ترازنامه
- خروجی CSV و **PDF**

### مدیریتی
- پیشخوان KPI با نمودار
- گردش تأیید چندسطحی
- کنترل موجودی کالا
- لاگ ممیزی · پشتیبان‌گیری (دستی + زمان‌بندی)
- Import CSV با **پیش‌نمایش خطا**

### تجربه کاربری
- ۱۰۰٪ فارسی راست‌چین · تاریخ شمسی · ارقام فارسی
- ویزارد اولین اجرا · راهنمای ۹ موضوعی
- میان‌برهای کیبورد (Ctrl+N/P/S، F1، Esc، Ctrl+1..5)
- `ErrorTranslator` — هیچ پیام خام انگلیسی
- `SafeLoad` — هیچ کرش با خطای DB
- استایل‌های مدرن (دکمه/کارت/DataGrid/TextBox گوشه‌گرد)

---

## ۵. نتایج کیفیت

| معیار | نتیجه (آخرین اجرای ثبت‌شده) |
|-------|-------|
| Build Debug | ✅ exit 0 |
| Build Release | ✅ exit 0 |
| تست Domain | ✅ 57/57 |
| تست یکپارچگی + پذیرش | ✅ 12/12 (آخرین اجرا؛ **نیازمند اجرای تازه**) |
| **مجموع تست** | **69/69 در آخرین اجرا** |
| Smoke اپ (Debug/Release) | ✅ در آخرین اجرا |
| `ex.Message` خام در UI | ✅ ۰ در آخرین بررسی (فقط ErrorTranslator) |
| فایل mojibake | ✅ ۰ |
| هشدارهای بیلد | ⚠️ **ممکن است باقی باشد** — رفع در `REQUIRED-ACTIONS` B3/E3 |
| Git | برای وضعیت به‌روز: `git log` + `REQUIRED-ACTIONS.md` |

---

## ۶. بسته تحویل

| فایل | توضیح |
|------|-------|
| `artifacts/RadOne-1.0.0.zip` | بسته کامل (~۳۹ مگابایت) |
| `artifacts/RadOne-1.0.0/RadOne.exe` | اپلیکیشن |
| `artifacts/RadOne-1.0.0/README-FA.txt` | راهنمای فارسی |
| `artifacts/RadOne-1.0.0/connection.json` | تنظیم اتصال DB |
| `artifacts/DELIVERY.md` | سند تحویل نهایی |

**ورود پیش‌فرض:** `admin` / `RadOne@1405`  
**بازساخت:** `powershell -File scripts\publish.ps1`

---

## ۷. ریسک‌ها و باقی‌مانده‌ها

> **مرجع تفصیلی و به‌روز بازبینی:** `docs/REQUIRED-ACTIONS.md` (فازهای A–F). جدول زیر خلاصه است، نه فهرست کامل.

| مورد | وضعیت | توضیح |
|------|-------|-------|
| تم تاریک (I2) | خارج دامنه | طبق توافق حذف شد |
| C5 SyncNavCheck | ⚠️ نیازمند تأیید/تکمیل | بازبینی گزارش‌دهنده: ممکن است ناقص باشد — `REQUIRED-ACTIONS` B1 |
| M16 فیلتر نقش | ⚠️ stub | `ApplyRoleFilter` پرنشده — `REQUIRED-ACTIONS` B2 |
| M9 سند نمونه ویزارد | ⚠️ بی‌اثر | `_ = withSample` — `REQUIRED-ACTIONS` D1 |
| M8 حذف از فهرست | ⚠️ ناقص | فقط تأیید بازسازی در فرم — `REQUIRED-ACTIONS` D2 |
| P2-4 چک‌لیست زنده | ⚠️ باز | — `REQUIRED-ACTIONS` D3 |
| مهاجرت بقیه Viewها به MVVM | مداوم | فقط `VoucherEditViewModel` |
| I6 شبکه ۸px | پایین‌اولویت | — |
| هشدارهای بیلد | ⚠️ ممکن است باقی | CS0168 و… — `REQUIRED-ACTIONS` B3/E3 |
| چک‌لیست زنده بازگشایی | جزئی | دکمه پایان وصل است؛ UI زنده ۵ گام ساده |
| K1 (NuGet env) | مستند | با VS MSBuild کار می‌کند؛ در پیوست گزارش ممیزی راه‌حل هست |
| PostgreSQL در محیط توسعه | ✅ نصب | نصب و راه‌اندازی شد |

---

## ۸. دستورات کاربردی

```powershell
# بیルド (با env مخصوص این محیط)
$env:ProgramFiles='C:\Program Files'
${env:ProgramFiles(x86)}='C:\Program Files (x86)'
$env:ProgramW6432='C:\Program Files'
& "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe" RadOne.sln /t:Build

# اجرا
src\RadOne.App\bin\Debug\net9.0-windows\RadOne.exe

# دیتابیس
dotnet tools\RadOne.DbTool\bin\Debug\net9.0\RadOne.DbTool.dll init

# تست‌ها
vstest.console.exe tests\...\RadOne.Domain.Tests.dll

# بسته‌بندی
powershell -File scripts\publish.ps1
```

---

*گزارش در تاریخ آبان ۱۴۰۵ تولید شده — مرجع: `git log` · `docs/ACCEPTANCE.md` · `docs/UI-UX-AUDIT.md` · `docs/UI-UX-REMAINING-ACTIONS.md`*
