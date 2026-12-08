# رادوان — گزارش اقدامات باقی‌مانده UI/UX

تاریخ: آبان ۱۴۰۵ / نوامبر ۲۰۲۶  
مرجع: `docs/UI-UX-AUDIT.md` (ممیزی اولیه) + `git log` + `docs/FOLLOWUP-RESULT-REPORT.md` + `docs/INCOMPLETE-ACTIONS.md`  
دامنه: **تمام موارد باقی‌مانده به‌جز «تم تاریک» (I2 / P1-7)** — آن مورد عمداً از این گزارش حذف شده  
**وضعیت فعلی (پس از REQUIRED-ACTIONS A–F + FOLLOWUP R1–R5/R6c + فاز ۲):** P0/P1/P2 عمدتاً ✅ در جدول §4؛ باقی‌مانده‌های واقعی در `docs/INCOMPLETE-ACTIONS.md` (U1–U5, U8–U9) و `docs/INCOMPLETE-PHASE2-ACTIONS.md` (U32, U34+) — **نه «۶۰–۷۰٪» و نه «P0 باز» کهنه**

---

## ۱. خلاصه مدیریتی

پوسته بصری و هسته حسابداری سالم است؛ **مسیر طلایی ثبت سند (C1)**، **جلوگیری از کرش (C2)**، **ناوبری نقش (M16)**، **جستجوی بالا (M5)**، **حذف Draft (M8)**، **PDF (M14)** و **چک‌لیست بازگشایی (P2-4/R2)** حل/پیاده‌سازی شده‌اند. باقی‌مانده‌های باز/ناقص:

- **کد:** U1 (جزئیات چک‌لیست — اکنون ✅ `76d54c4`) · U34 نازک‌ترکردن FiscalYearsView · U36 ارقام PDF  
- **سند:** U2 (همین سند — این به‌روزرسانی) · U3 (ACCEPTANCE 8.5–8.18) · U4 (تناقض R6c) · U37  
- **پذیرش دستی/کاربر:** U5 smoke پس از تغییر UI · U9/U32 GUI زنده  
- **اختیاری/خارج دامنه:** U8 RENDER-AUDIT (اکنون tracked) · U10 تم تاریک خارج دامنه

**این گزارش مبتنی بر گیت است:** هر تغییر = یک commit مرحله‌ای، قابل بازگشت، با معیار پذیرش روشن. پروژه دارای مخزن گیت است؛ پروتکل کامیت مرحله‌ای در `REQUIRED-ACTIONS.md §0.1`.

| شاخص | مقدار |
|------|-------|
| جدول §4 (این سند) | عمدتاً ✅ پس از A–F + FOLLOWUP + فاز ۲ |
| باقی‌مانده واقعی کد/سند | در `INCOMPLETE-ACTIONS` + `INCOMPLETE-PHASE2-ACTIONS` |
| فاز P0 باز (کهنه) | **۰** (C5/C6/C7/C3b ✅) |
| خطر تغییر رفتار Domain/Application | **پایین** (اصلاحات عمدتاً در `RadOne.App`) |
| پیش‌نیاز اجرایی | Git + PowerShell env پیوست الف + (برای سناریو) PostgreSQL |

---

## ۲. قواعد الزامی پیش از هر تغییر (چارچوب و هماهنگی)

این قواعد از `UI-UX-AUDIT.md §5.0` و `ARCHITECTURE.md` گرفته شده‌اند؛ **در همه commitها لازم‌الرعایه‌اند**:

1. **بدون بازنویسی لایه‌ای** — `Domain` و `Application` دست نمی‌خورند (مگر تکمیل همان interfaceهای موجود). همه اصلاحات در `RadOne.App` و در صورت نیاز تکمیل `Infrastructure` همان سرویس‌ها.
2. **Resource-first** — هر رنگ/فونت/اندازه جدید ابتدا در `Themes/*.xaml`، سپس در View مصرف می‌شود. **هیچ hex/FontFamily هاردکد جدیدی وارد XAML نمی‌شود.**
3. **منبع واحد فارسی‌سازی** — همه تاریخ/عدد UI فقط از `RadOne.App.Services.PersianFormat`. قالب در آینده = تغییر یک فایل.
4. **تکمیل، نه جایگزینی** — `UnpostAsync`، `EndReopenAsync`، `IReconcileService`، `IAutoVoucherService` از قبل در DI هستند؛ سرویس جدید ابداع نمی‌شود.
5. **هر تغییر = یک معیار پذیرش** — سناریوی مربوط به `ACCEPTANCE.md §8` (یا ردیف جدید همان بخش) قبل از `done` چک می‌شود.
6. **پیام کاربر فارسی** — هیچ `ex.Message` خام در `MessageBox` / `StatusLabel` / `FormError` / `StatusText` نمایش داده نمی‌شود (به‌جز لاگ فنی).
7. **بیلد سبز پیش از commit** — `dotnet build` بدون خطا؛ در صورت نیاز `dotnet test` پروژه Domain.

### ۲.۱ محیط بیلد (K1 — قبل از هر build/test)

در هر ترمینال PowerShell **پیش از** `dotnet`:

```powershell
$env:ProgramFiles='C:\Program Files'
${env:ProgramFiles(x86)}='C:\Program Files (x86)'
$env:ProgramW6432='C:\Program Files'
$env:MSBUILDDISABLENODEREUSE='1'
dotnet build RadOne.sln -nr:false
```

دائمی‌سازی (یک‌بار):

```powershell
setx ProgramFiles "C:\Program Files"
setx ProgramFiles(x86) "C:\Program Files (x86)"
setx ProgramW6432 "C:\Program Files"
```

---

## ۳. پروتکل پیش‌رانی با Git (الزامی)

### ۳.۱ وضعیت فعلی

پروژه **git repository است** (main). همه مراحل زیر قبلاً روی main اجرا/merge شده‌اند؛ از `git log` با پیشوند `U<n>` / `R<n>` / `fix(ui)` پیگیری کنید. **این بخش دیگر «از صفر» نیست.**

### ۳.۲ قدم صفر — راه‌اندازی مخزن (فقط یک‌بار)

```powershell
cd C:\Users\Mosix\XiaomiMiMoProjects\RadOne

# فایل .gitignore (اگر نیست) — حداقل شامل:
#   bin/ obj/ .vs/ *.user *.suo artifacts/ tools/pkgs/ .mimocode/

git init -b main
git add .
git commit -m "chore: baseline before UI/UX remaining actions"

# شاخه کاری برای هر فاز:
git checkout -b uiux/p0-remaining
# … اجرا … commit … merge به main …
git checkout -b uiux/p1-remaining
# …
```

### ۳.۳ قواعد commit مرحله‌ای

| قاعده | توضیح |
|-------|--------|
| **یک موضوع = یک commit** | هرگز «چند یافته» در یک commit مخلوط نشود |
| **پیام فارسی/انگلیسی الگویی** | `fix(ui): …` · `feat(ui): …` · `refactor(ui): …` · `docs: …` · `test: …` |
| **فایل‌های مرتبط فقط** | `git add <paths>` — نه `git add -A` کور پس از ویرایش‌های بزرگ |
| **بیلد قبل از commit** | build سبز → add → commit → `git status` تمیز |
| **هر فاز = یک PR/merge محلی** | `git checkout main; git merge uiux/…` یا Fast-forward |
| **هرگز force-push / reset --hard روی main** | بازگشت فقط با `git revert <sha>` |
| **WIP اگر ناقص ماند** | `git commit -m "wip(ui): …"` و ادامه در commit بعدی — هرگز نیمه‌کاره در main نماند |
| **قبل از ریسک‌دار** | `git tag pre-<topic>` مثلاً `pre-mv- voucher` |

### ۳.۴ الگوی اجرای هر آیتم از این گزارش

```
1. git checkout -b uiux/<id>-<slug>     # مثلا. uiux/c5-syncnav
2. اجرای گام‌های «نحوه پیاده‌سازی» همان آیتم
3. بیلد + چک معیار پذیرش (دستی یا grep/grep)
4. افزودن سناریوی پذیرش به ACCEPTANCE.md §8 در صورت نیاز
5. git add <فایل‌ها> && git commit -m "fix(ui): C5 تکمیل SyncNavCheck"
6. git checkout main && git merge uiux/<id>-<slug>
7. تیک‌زدن آیتم در همین سند (جدول وضعیت) + commit docs
```

### ۳.۵ نمودار جریان گیت برای کل نقشه

```mermaid
gitgraph
    commit id: "baseline"
    branch uiux/p0
    commit id: "C5 SyncNav"
    commit id: "C6 Shutdown"
    commit id: "C7 Password"
    commit id: "C3 Finish Persian"
    checkout main
    merge uiux/p0
    branch uiux/p1
    commit id: "Numbers/Dates/Tabular"
    commit id: "Hardcodes/Resources"
    commit id: "Settings polish"
    checkout main
    merge uiux/p1
    branch uiux/p2
    commit id: "Search/Badge/Delete"
    commit id: "Role/Reopen/PDF"
    commit id: "Wizard/Busy/Buttons"
    checkout main
    merge uiux/p2
    branch uiux/p3
    commit id: "MVVM + DI + Docs"
    checkout main
    merge uiux/p3
    commit id: "release checklist"
```

---

## ۴. جدول وضعیت فعلی موارد باقی‌مانده

| ID | فاز | شدت | موضوع | وضعیت | commit پیشنهادی |
|----|-----|-----|-------|-------|-----------------|
| C5 | P0 | 🟡 | تکمیل `SyncNavCheck` (۱۷ کلید) | ✅ انجام‌شده | `fix(ui): C5 complete SyncNavCheck` |
| C6 | P0 | 🟡 | خروج امن هنگام بستن ورود بدون لاگین | ✅ انجام‌شده | `fix(ui): C6 shutdown on login close` |
| C7 | P0 | 🟡 | حذف رمز پیش‌پر‌شده در فرم ورود | ✅ انجام‌شده | `fix(ui): C7 remove prefilled password` |
| C3b | P0 | 🟠 | پاک‌سازی `ex.Message` خام | ✅ انجام‌شده | `fix(ui): C3 route remaining raw ex.Message` |
| H4 | P1 | 🟠 | استایل `Text.Numeric` | ✅ انجام‌شده | `feat(ui): H4 tabular numeric style` |
| H5 | P1 | 🟡 | ارقام فارسی در Dashboard | ✅ انجام‌شده | `fix(ui): H5 Persian digits in dashboard` |
| H6 | P1 | 🟡 | تاریخ امروز در فرم سند | ✅ انجام‌شده | `fix(ui): H6 Persian defaults in voucher form` |
| H7 | P1 | 🟡 | تراز ستون‌های عددی جدول‌ها | ✅ `15b69b4` | `feat(ui): H7 apply numeric cell style` |
| I1 | P1 | 🟡 | `Brush.DangerSoft` | ✅ انجام‌شده | `fix(ui): I1 resource for expense bar bg` |
| I3 | P1 | 🟡 | KPI پیشخوان با `Text.Metric` | ✅ انجام‌شده (P1) | `fix(ui): I3 dashboard KPI typography` |
| I8 | P1 | ⚪ | `Brush.OnAccent` | ✅ انجام‌شده | `fix(ui): I8 OnAccent brush` |
| I6 | P1 | ⚪ | پدینگ‌های خارج شبکه ۸px | ✅ `a39ab15` | `style(ui): I6 snap layout paddings` |
| M5 | P2 | 🟠 | جستجوی واقعی نوار بالا | ✅ انجام‌شده | `feat(ui): M5 global search box` |
| M8 | P2 | 🟠 | حذف Draft از فهرست + تأیید | ✅ `044b4f1` | `feat(ui): M8 delete draft from list` |
| M9 | P2 | 🟡 | پیاده‌سازی «سند نمونه» در ویزارد | ✅ `eced592` | `feat(ui): M9 create sample voucher` |
| M11 | P2 | 🟡 | کلیک بَج سال فعال | ✅ انجام‌شده | `feat(ui): M11 fiscal year badge click` |
| M12 | P2 | 🟡 | دابل‌کلیک ردیف اخیر | ✅ انجام‌شده | `feat(ui): M12 dashboard interactions` |
| M13 | P2 | 🟡 | دکمه اختتامیه/افتتاحیه در سال مالی | ✅ انجام‌شده | `feat(ui): M13 auto vouchers in FY view` |
| M14 | P2 | 🟡 | PDF روزنامه و مانده | ✅ انجام‌شده | `feat(ui): M14 PDF journal and balances` |
| M16 | P2 | 🟡 | فیلتر ناوبری نقش | ✅ انجام‌شده | `feat(ui): M16 role-based nav filter` |
| P2-4 | P2 | 🟠 | چک‌لیست زنده ۵ گام بازگشایی | ✅ `7344611` (صادقانه R2) | `feat(ui): honest live reopen checklist` |
| P2-11 | P2 | 🟡 | نشانگر بارگذاری | ✅ انجام‌شده | `feat(ui): busy indicator in status bar` |
| P3 | P3 | — | MVVM + DI + docs + warnings | ✅ `486fd06`+E | `refactor(ui): migrate VouchersView to ViewModel` |

---

## ۵. فاز P0 — فوری (جلوگیری از ایراد تعاملی و تکمیل پایه)

> ریسک پایین · تغییر موضعی · **هفته ۱** · هر آیتم یک branch

### P0-1 · C5 — تکمیل `SyncNavCheck`

| | |
|--|--|
| **مشکل** | بعد از `NavigateTo("audit")` و موارد مشابه، آیتم منو تیک نمی‌خورد (فقط ۹ کلید از ۱۷). |
| **محل** | `src/RadOne.App/MainWindow.xaml.cs` — متد `SyncNavCheck` (حدود خط ۲۵۲) |
| **نحوه پیاده‌سازی** | ۱) در switch همان متد، همه کلیدهای `Nav_*` را اضافه کن: `audit→NavAudit`، `backup→NavBackup`، `import→NavImport`، `settings→NavSettings`، `help→NavHelp`، `approval→NavApproval`، `inventory→NavInventory`، `financial→NavFinancial`. **یا (بهتر)** ۲) یک متد کمکی `NavKeyFor(pageKey)` بنویس که هم در `Nav_Checked` و هم در `SyncNavCheck` استفاده شود تا نگاشت دوبار تکرار نشود. |
| **حفظ چارچوب** | فقط داخل `MainWindow.xaml.cs`؛ بدون تغییر Domain. |
| **معیار پذیرش** | `NavigateTo("audit")` → `NavAudit.IsChecked == true` (دستی یا تست دود). |
| **گیت** | branch: `uiux/c5-syncnav` · message: `fix(ui): C5 complete SyncNavCheck for all nav keys` |

### P0-2 · C6 — خروج امن هنگام بستن ورود

| | |
|--|--|
| **مشکل** | `ShutdownMode.OnExplicitShutdown` + بستن `LoginWindow` بدون ورود → اپ بدون پنجره در حافظه می‌ماند. |
| **محل** | `App.xaml.cs:24`، `LoginWindow.xaml.cs` (رویداد Closing) |
| **نحوه پیاده‌سازی** | در `LoginWindow` اگر `Closing` رخ داد **و** `SessionContext.IsAuthenticated == false` → `Application.Current.Shutdown()`. (جایگزین: `ShutdownMode=OnMainWindowClose` فقط اگر مطمئن شوید `MainWindow` بعد از لاگین درست ست می‌شود — ترجیح همان Shutdown صریح در Closing.) |
| **حفظ چارچوب** | فقط لایه App. |
| **معیار پذیرش** | اجرا → Esc/بستن پنجره ورود بدون لاگین → پروسه WPF تمام می‌شود (Task Manager). |
| **گیت** | `fix(ui): C6 shutdown app when login closed without auth` |

### P0-3 · C7 — حذف رمز پیش‌پر‌شده

| | |
|--|--|
| **مشکل** | `PasswordBox.Password = "RadOne@1405"` — هم امنیت، هم UX بد. |
| **محل** | `LoginWindow.xaml.cs:20` |
| **نحوه پیاده‌سازی** | حذف خط ۲۰. در `LoginWindow.xaml` متن «پیش‌فرض: admin / RadOne@1405» را حذف یا به راهنمای `HelpView` منتقل کن (اگر برای دمو لازم است فقط در Help بماند). |
| **معیار پذیرش** | باز کردن اپ → فیلد رمز خالی است. |
| **گیت** | `fix(ui): C7 remove prefilled password from login` |

### P0-4 · C3b — تکمیل فارسی‌سازی پیام خطاها

| | |
|--|--|
| **مشکل** | هنوز `ex.Message` خام در: |
| | • `BackupView.xaml.cs:49` → `StatusText` |
| | • `FinancialStatementsView.xaml.cs:61` → `SummaryLeft` |
| | • `ReportsView.xaml.cs:189,232` → `StatusText` |
| | • `ImportView.xaml.cs:47,111` → `StatusText` |
| | • `AccountsView.xaml.cs:135` · `PartiesView.xaml.cs:103` · `CompaniesView.xaml.cs:79` → `FormError` |
| | • `App.xaml.cs:63` → MessageBox اتصال DB (می‌تواند بخشی از متن فارسی بماند ولی `ex.Message` حذف/ترجمه شود) |
| **نحوه پیاده‌سازی** | در همه موارد بالا: `ErrorTranslator.ToFarsi(ex)`. اگر `ToFarsi` برای استثنای خاصی پیام ضعیف دارد، اول `ErrorTranslator` را گسترش دهید، **نه** اینکه پیام خام برگردد. |
| **معیار پذیرش** | `rg "ex\\.Message" src/RadOne.App --glob "*.cs"` → فقط داخل `ErrorTranslator` / comment / log مجاز. |
| **گیت** | `fix(ui): C3 replace remaining raw ex.Message with ErrorTranslator` |

### P0-5 (اختیاری در P0) — بیلد سبز

```powershell
# env از بخش ۲.۱
dotnet build RadOne.sln -nr:false
dotnet test tests/RadOne.Domain.Tests -nr:false
```

---

## ۶. فاز P1 — یکدستی عدد، تاریخ، تایپوگرافی (بدون تم تاریک)

> ریسک پایین–متوسط · بیشتر resource/styling · **هفته ۲–۳**

### P1-1 · H4 + H7 — هم‌ترازی و Tabular اعداد

| | |
|--|--|
| **مشکل** | صفر `FontVariantNumeric`؛ ستون‌های بدهکار/بستانکار نه لینهای‌اند نه هم‌تراز. |
| **گام‌ها** | ۱) در `Themes/Typography.xaml` اضافه کنید:<br>`<Style x:Key="Text.Numeric" TargetType="TextBlock">` → `FontFamily=Font.Persian`، `FontWeight=500`، `FontVariantNumeric=TabularNum`، `FlowDirection=LeftToRight` (یا `TextAlignment=Left`).<br>۲) برای `DataGridTextColumn` عددی در همه Viewها (Vouchers, VoucherEdit, VoucherDetail, Dashboard, Inventory, Reports):<br>`ElementStyle`/`EditingElementStyle` یا ساده‌تر: `Binding` + `StringFormat` + استایل ستون مشترک در `Controls.xaml`.<br>۳) یک استایل `DataGrid.NumericColumn` بسازید و در ستون‌های مالی `Style="{StaticResource …}"` بزنید. |
| **حفظ چارچوب** | فقط Themes + صفت ستون‌ها؛ بدون تغییر DTO. |
| **معیار پذیرش** | `rg "FontVariantNumeric" src/RadOne.App` ≥ ۱ hit در Typography؛ ستون‌های بدهکار در `VouchersView` و `VoucherEditView` هم‌راستا. |
| **گیت** | `feat(ui): H4/H7 tabular numeric text style for money columns` |

### P1-2 · H5 + H6 — ارقام و پیش‌فرض‌های فارسی

| | |
|--|--|
| **مشکل** | `DashboardView.xaml.cs:33–39` هنوز `ToString("N0")` لاتین؛ `VoucherEditViewModel` تاریخ `1405/08/12` و `NumberingView`/`NewFiscalYearWindow` پیش‌فرض لاتین. |
| **گام‌ها** | ۱) Dashboard: `PersianFormat.Number(d.TotalDebit)` و … به‌جای `ToString("N0")` (یا اگر فرمت N0 با جداکننده لازم است، `PersianFormat` همان را با ارقام فارسی می‌دهد — استفاده فقط از helper).<br>۲) تاریخ پیش‌فرض VM: `Date = PersianFormat.Date(SolarDate.Today)` (یا مقدار خام شمسی بدون ارقام لاتین اگر binding خودش ToDigits می‌زند — یکسان‌سازی).<br>۳) `SolarDate.Today.Year` در ویزارد → `PersianFormat`.<br>۴) اعداد جدول‌ها با `StringFormat=N0` می‌مانند **اگر** culture کلی اصلاح شده؛ وگرنه به helper وصل کنید. |
| **معیار پذیرش** | باز کردن پیشخوان → KPIها با ارقام فارسی؛ فرم سند → تاریخ امروز شمسی. |
| **گیت** | `fix(ui): H5/H6 Persian digits and today date defaults` |

### P1-3 · I1 + I8 + I3 — هاردکدهای بصری

| | |
|--|--|
| **مشکل** | `#FDECEA` در Dashboard؛ `Foreground="White"` در VoucherEdit/Numbering/FirstRun؛ KPI با FontSize دستی ۲۰/۲۲. |
| **گام‌ها** | ۱) `Colors.xaml`: `Brush.DangerSoft` (مقدار `#FDECEA`) و `Brush.OnAccent` (`#FFFFFF`).<br>۲) جایگزینی همه `#FDECEA` و `Foreground="White"` مرتبط با Accent.<br>۳) Dashboard: حذف `FontSize="22"` و استفاده `Style="{StaticResource Text.Metric}"` (۲۸) یا افزودن `Text.Kpi` اگر Metric سنگین است. |
| **معیار پذیرش** | `rg "#FDECEA|Foreground=\"White\"" src/RadOne.App/Views` → صفر (یا فقط در استثنای مستندشده). |
| **گیت** | `fix(ui): I1/I3/I8 resource brushes and KPI typography` |

### P1-4 · I6 — شبکه ۸px

| | |
|--|--|
| **مشکل** | Margin/Padding با `12, 6, 4, 2` خارج ریتم ۸. |
| **گام‌ها** | در Viewهای فهرست‌شده در ممیزی (`ReportsView`, `DashboardView`, `MainWindow`) مقادیر را به نزدیک‌ترین مضرب ۸ ببرید (`8,16,24,32`). **استثنا:** `4` برای آیکون داخل بَج مجاز است اگر در تم مستند شود. |
| **گیت** | `style(ui): I6 snap margins to 8px grid` |

### P1-5 · تکمیل Settings (M1 بدون تم تاریک)

| | |
|--|--|
| **مشکل** | `SettingsView` هست ولی: قالب تاریخ فقط متن راهنماست (تعویض ندارد)؛ اندازه فونت باید resource واقعی عوض کند. |
| **گام‌ها** | ۱) ذخیره ترجیح (ساده: `Properties.Settings` یا فایل `config/ui.json` در AppData).<br>۲) اندازه فونت: تغییر `Text.Body`/`Text.Caption` base size یا `App.Resources` key مرکزی `Ui.FontScale`.<br>۳) قالب تاریخ: اگر فقط یک قالب شمسی است، دکمه «اعمال» غیرفعال/توضیح کافی است؛ اگر دو قالب (`yyyy/MM/dd` vs `yyyy-MM-dd`) لازم است، `PersianFormat` یک enum قالب بگیرد. |
| **معیار پذیرش** | ACCEPTANCE ۸.۱۰: تغییر اندازه فونت → سراسر اپ. |
| **گیت** | `feat(ui): settings apply font size and date format prefs` |

> **نکته:** تم تاریک (I2/Dark.xaml) **عمداً خارج از این گزارش** است.

---

## ۷. فاز P2 — تکمیل جریان‌های کاربری

> ریسک متوسط · صفحات/تعامل جدید · **هفته ۴–۶**

### P2-1 · M5 — جستجوی واقعی نوار بالا

| | |
|--|--|
| **مشکل** | `MainWindow.xaml:230` یک `TextBlock` ثابت «🔍 جستجو…» است. |
| **گام‌ها** | ۱) تبدیل به `TextBox x:Name="GlobalSearchBox"` + `KeyDown` روی Enter.<br>۲) در Enter: `NavigateTo("vouchers")` سپس به `VouchersView` پیام دهید (بهتر: event در MainWindow یا `IVoucherService` filter از طریق SessionContext موقت `PendingSearch`).<br>۳) ساده‌ترین راه سازگار: `MainWindow` بعد از Navigate، به `VouchersView` بگوید `ApplyExternalFilter(text)` (یک متد public). |
| **معیار پذیرش** | تایپ شماره سند + Enter → فهرست اسناد فیلترشده. |
| **گیت** | `feat(ui): M5 global search navigates to filtered vouchers` |

### P2-2 · M8 — حذف سند موقت با تأیید

| | |
|--|--|
| **مشکل** | در `VoucherEditViewModel.SaveAsync` هنگام ویرایش Draft، `DeleteAsync` **بی‌سروصدا** اجرا می‌شود؛ دکمه حذف در فهرست نیست. |
| **گام‌ها** | ۱) قبل از `DeleteAsync` در VM: `MessageBox`/`InputDialog` تأیید با شماره و شرح (جدول SCREENS §4).<br>۲) در `VouchersView`: دکمه «حذف» فقط وقتی `State==Draft` فعال → تأیید → `IVoucherService.DeleteAsync` → Reload.<br>۳) مجوز حذف همچنان در Domain چک می‌شود (دست نخورده). |
| **معیار پذیرش** | حذف Draft بدون تأیید ممکن نیست؛ حذف Posted با پیام فارسی Domain رد می‌شود. |
| **گیت** | `feat(ui): M8 confirm draft delete in edit and list` |

### P2-3 · M9 — سند نمونه در ویزارد

| | |
|--|--|
| **مشکل** | `_ = withSample;` در `FirstRunWizard.Finish` — چک‌باکس بی‌اثر. |
| **گام‌ها** | اگر `withSample == true` و شرکت/سال آماده: صدا زدن همان مسیر `IAutoVoucherService` یا ساخت سند دوخطی صندوق←بانک مثل previewهای موجود (الگو: `VouchersView` auto vouchers) با try/catch و `ErrorTranslator`. اگر سرویس نمونه نداریم، حداقل یک سند Draft ساده از طریق `IVoucherService.CreateAsync`. |
| **گیت** | `feat(ui): M9 create sample voucher from wizard checkbox` |

### P2-4 · M11 + M12 — تعامل‌های پیشخوان

| | |
|--|--|
| **مشکل** | بَج سال و کارت «اسناد موقت» کلیک‌ناپذیر؛ ردیف اخیر double-click ندارد. |
| **گام‌ها** | ۱) `YearBadge` → `MouseLeftButtonUp` → پنجره خلاصه سال + دکمه رفتن به `fiscal-years`.<br>۲) کارت KPI اسناد موقت (یا Border آن) → `NavigateTo("vouchers")` + فیلتر Draft (نیاز به همان مکانیزم فیلتر خارجی M5).<br>۳) `RecentGrid.MouseDoubleClick` → `NavigateToVoucherDetail(id)`. |
| **گیت** | `feat(ui): M11/M12 dashboard badge, drafts card, recent double-click` |

### P2-5 · M13 — دکمه‌های اختتامیه/افتتاحیه در سال مالی

| | |
|--|--|
| **مشکل** | فقط در `VouchersView`؛ SCREENS §3.4 در `FiscalYearsView` می‌خواهد. |
| **گام‌ها** | کپی/انتقال هندلرهای `AutoClosing_Click`/`AutoOpening_Click` (یا اشتراک‌گذاری یک سرویس UI کوچک) به `FiscalYearsView`؛ **دکمه‌های فعلی VouchersView برای سازگاری حفظ شوند.** |
| **گیت** | `feat(ui): M13 auto closing/opening buttons in fiscal years view` |

### P2-6 · M14 — PDF روزنامه و مانده

| | |
|--|--|
| **مشکل** | `ReportsView.ExportPdf_Click` برای mode 1 و 2 مقدار `null` می‌دهد. |
| **گام‌ها** | در `RadOne.Infrastructure/Services/PdfExporter.cs` متدهای `Journal(...)` و `BalanceSheet`/`Trial`-مشابه را کامل کن (الگوی `TrialBalance` و `Voucher`)؛ در switch وصل کنید. اگر ساختار داده آماده است، فقط render. |
| **معیار پذیرش** | خروجی PDF هر سه تب گزارش. |
| **گیت** | `feat(ui): M14 PDF export for journal and balances` |

### P2-7 · M16 — فیلتر ناوبری بر اساس نقش

| | |
|--|--|
| **مشکل** | مشاهده‌گر همه آیتم‌ها را می‌بیند. |
| **گام‌ها** | ۱) ماتریس نقش از `DESIGN.md §7` را در `MainWindow.UpdateChrome` پیاده کن (مثلاً اگر فقط گزارش‌دهنده است: مخفی کردن `NavNewVoucher`, `NavSettings`, `NavCompanies`, …).<br>۲) از `SessionContext.User` (نقش/`IsSystemAdmin`) استفاده کنید — **کنترل مجوز نهایی همچنان Domain**؛ این فقط UI.<br>۳) با تغییر کاربر (login مجدد) `UpdateChrome` صدا زده شود. |
| **معیار پذیرش** | مشاهده‌گر آیتم ممنوع را نمی‌بیند؛ تلاش مستقیم `NavigateTo` → پیام مجوز فارسی. |
| **گیت** | `feat(ui): M16 role-based navigation visibility` |

### P2-8 · P2-4b — چک‌لیست زنده بازگشایی سال

| | |
|--|--|
| **مشکل** | گام‌ها فقط `MessageBox` ایستا؛ دکمه پایان هست ولی وضعیت گام‌ها زنده نیست. |
| **گام‌ها** | ۱) در `FiscalYearsView` یک `ItemsControl` یا ۵ `CheckBox` غیرفعال (read-only) بسازید که از `BeginReopenAsync` و وضعیت فعلی آپدیت شود.<br>۲) پس از هر اکشن (بستن سال، تغییر شماره‌گذاری، …) وضعیت refresh.<br>۳) دکمه «پایان بازگشایی» → `EndReopenAsync` (از قبل وصل است) → refresh + لاگ. |
| **ترتیب گام‌ها** از `SCREENS.md §2.3` قابل تغییر نیست. |
| **گیت** | `feat(ui): live 5-step fiscal year reopen checklist` |

### P2-9 · P2-11 — نشانگر بارگذاری

| | |
|--|--|
| **مشکل** | گزارش/بکاپ بدون بازخورد کافی (بکاپ جزئی دارد). |
| **گام‌ها** | ۱) در نوار وضعیت `MainWindow` یک `ProgressBar` متناوب (IsIndeterminate) + متن «در حال محاسبه…».<br>۲) helper کوچک `BusyScope` یا استفاده از پارامتر `setBusy`/`setIdle` موجود در `SafeLoad.RunAsync` برای همه صفحات.<br>۳) حین عملیات `IsEnabled=false` دکمه اصلی. |
| **گیت** | `feat(ui): busy indicator in status bar and SafeLoad` |

---

## ۸. فاز P3 — معماری UI (بدون ریسک رفتاری)

> برای کاربر نامحسوس · **مداوم، view-by-view**

### P3-1 · مهاجرت MVVM تدریجی

| | |
|--|--|
| **وضعیت** | فقط `VoucherEditViewModel` + ثبت `CommunityToolkit.Mvvm`. |
| **اولویت انتقال** | ۱) `VouchersView` ۲) `FiscalYearsView` ۳) `DashboardView` ۴) بقیه. |
| **الگو** | View = XAML + binding حداقلی؛ منطق در ViewModel؛ سرویس‌ها constructor injection؛ **رفتار کاربر تغییر نمی‌کند.** |
| **گیت** | هر ViewModel = یک commit: `refactor(ui): migrate VouchersView to ViewModel` |

### P3-2 · ثبت همه Viewها در DI

| | |
|--|--|
| **وضعیت** | Dashboard/Vouchers/FiscalYears/Reports/Settings/Help/VoucherEdit ثبت‌اند؛ `AuditView`, `BackupView`, `ImportView`, `CompaniesView`, `AccountsView`, `PartiesView`, `NumberingView`, `ApprovalView`, `InventoryView`, `FinancialStatementsView` هنوز `new` در `NavigateTo`. |
| **گام‌ها** | `sc.AddTransient<…>()` در `App.OnStartup` + جایگزینی `new` با `App.Get<T>()`. |
| **گیت** | `refactor(ui): P3-2 register remaining views in DI` |

### P3-3 · مستندسازی قواعد UI

| | |
|--|--|
| **گام** | افزودن بخش **«UI Development Rules»** به `ARCHITECTURE.md`: resource-first، بدون هاردکد، View جدید = ViewModel، PersianFormat منفرد، معیار پذیرش هر تغییر، پروتکل گیت همین سند. |
| **گیت** | `docs: UI development rules and git workflow` |

### P3-4 · بستن هشدارهای بیلد

| | |
|--|--|
| **وضعیت** | هشدارهای nullability/async در `BackupService.cs` (میزبان‌های `!` و `Process`). |
| **گام** | null-check صریح + `await` درست؛ **بدون تغییر رفتار**. |
| **گیت** | `chore: fix nullable/async warnings in BackupService` |

---

## ۹. چک‌لیست اجرایی مرحله‌به‌مرحله (روند کار)

> **به‌روزرسانی U2:** مراحل ۰–۴ عمدتاً انجام شده (git · P0–P3 در جدول §4 · tagهای uiux-*)؛ باقی‌مانده در `INCOMPLETE-ACTIONS` / `INCOMPLETE-PHASE2-ACTIONS`.

### مرحله ۰ — آماده‌سازی (یک‌بار)

- [x] راه‌اندازی Git + `.gitignore` + commit baseline (بخش ۳.۲)
- [x] env پیوست الف در اسکریپت build
- [x] `dotnet build` + `dotnet test` سبز روی baseline → tag `baseline-uiux`
- [x] این سند را در انتهای هر phase به‌روز کنید (این به‌روزرسانی: U2)

### مرحله ۱ — P0 (یک هفته)

- [x] `uiux/c5-syncnav` → merge
- [x] `uiux/c6-shutdown` → merge
- [x] `uiux/c7-password` → merge
- [x] `uiux/c3-remaining-errors` → merge
- [x] بیلد + تست + به‌روزرسانی ACCEPTANCE ۸.۵–۸.۷ (U3: ردیف‌های رسمی)
- [x] tag: `uiux-p0-done`

### مرحله ۲ — P1 (۲ هفته)

- [x] H4/H7 → H5/H6 → I1/I3/I8 → I6 → Settings
- [x] tag: `uiux-p1-done`

### مرحله ۳ — P2 (۲–۳ هفته)

- [x] M5 جستجو → M8 حذف → M9 ویزارد → M11/M12 پیشخوان
- [x] M13 → M14 PDF → M16 نقش → چک‌لیست بازگشایی → Busy
- [x] tag: `uiux-p2-done`

### مرحله ۴ — P3 (مداوم)

- [x] ViewModel بعدی بعد از هر feature (VoucherEdit · Vouchers · FiscalYears)
- [x] DI باقی Viewها (تدریجی)
- [x] ARCHITECTURE UI Rules
- [x] هشدارهای BackupService
- [x] tag: `uiux-p3-milestone`

### مرحله ۵ — پذیرش نهایی

- [ ] اجرای چک‌لیست دستی `UI-UX-AUDIT.md §7` + سناریوهای §8 این گزارش (**U9/U32 — کاربر**)
- [x] به‌روزرسانی وضعیت جدول §4 این سند به ✅ (R3 + این U2)
- [ ] commit نهایی: `docs: mark UI/UX remaining actions complete` (پس از پذیرش دستی)

---

## ۱۰. معیارهای پذیرش (تکمیلی بر `ACCEPTANCE.md §8`)

| # | سناریو | نتیجه | فاز |
|---|--------|-------|-----|
| ۸.۵ | قطع DB + باز کردن صفحه | پیام فارسی، بدون کرش | P0 (تأیید مجدد) |
| ۸.۶ | جستجوی `ex.Message` در UI | صفر خارج از ErrorTranslator | P0 |
| ۸.۷ | مسیر طلایی ثبت سند | حساب/طرف + ثبت موفق | P0 (تأیید) |
| ۸.۱۰ | تنظیمات اندازه فونت | اعمال سراسری | P1 |
| ۸.۱۱ | ارقام فارسی پیشخوان | KPI فارسی + تاریخ امروز | P1 |
| ۸.۱۲ | جستجوی نوار بالا | Enter → فهرست فیلترشده | P2 |
| ۸.۱۳ | حذف Draft | فقط با تأیید | P2 |
| ۸.۱۴ | نقش مشاهده‌گر | آیتم‌های ممنوع پنهان | P2 |
| ۸.۱۵ | PDF هر سه گزارش | سه فایل خروجی | P2 |
| ۸.۱۶ | بازگشایی ۵ گام | چک‌لیست زنده + پایان + لاگ | P2 |
| ۸.۱۷ | میان‌برها | Ctrl+N / F1 / Esc | P2 (تأیید) |
| ۸.۱۸ | بستن ورود بدون لاگین | پروسه تمام می‌شود | P0 |

---

## ۱۱. ریسک‌ها و نکات اجرایی

| ریسک | کاهش |
|------|------|
| شکست بیلد به‌خاطر env ویندوز (K1) | اسکریپت پیوست الف؛ هرگز بدون آن commit نکنید |
| تغییر ناخواسته رفتار Domain | فقط `RadOne.App`؛ اگر Domain لازم شد، اول با کاربر چک کنید |
| گیت‌نشدن فایل‌های bin/obj | `.gitignore` در قدم صفر |
| پیام‌های نیمه‌فارسی بعد از ErrorTranslator | معیار `rg ex.Message` قبل از هر merge P0/P2 |
| MVVM همزمان با feature | قاعده: feature اول (اگر urgent)، سپس refactor در commit جدا |
| حذف تصادفی PlaceholderView | فقط وقتی هیچ navigation به آن نماند؛ `rg PlaceholderView` قبل از delete |

---

## ۱۲. فهرست فایل‌هایی که در هر فاز لمس می‌شوند (مرجع سریع)

| فاز | فایل‌های اصلی |
|-----|----------------|
| P0 | `MainWindow.xaml.cs`, `LoginWindow.xaml.cs(.xaml)`, `App.xaml.cs`, `BackupView`, `ReportsView`, `ImportView`, `AccountsView`, `PartiesView`, `CompaniesView`, `FinancialStatementsView` |
| P1 | `Themes/Typography.xaml`, `Themes/Colors.xaml`, `DashboardView.*`, `VoucherEditViewModel`, `NumberingView`, `NewFiscalYearWindow`, `SettingsView.*`, `Controls.xaml` |
| P2 | `MainWindow.xaml(.cs)`, `VouchersView.*`, `VoucherEditViewModel`, `FirstRunWizard.*`, `DashboardView.*`, `FiscalYearsView.*`, `ReportsView`, `PdfExporter.cs` |
| P3 | `App.xaml.cs`, `ViewModels/*`, `Views/*` (مهاجرت), `ARCHITECTURE.md`, `BackupService.cs` |

---

## ۱۳. جمع‌بندی

1. **هسته UI/UX عمدتاً کامل است** — P0/P1/P2 در جدول §4 ✅؛ باقی‌مانده‌های باز در `INCOMPLETE-ACTIONS` (U2–U5, U8–U9) و `INCOMPLETE-PHASE2-ACTIONS` (U32, U34+); **تم تاریک از این برنامه حذف است** (U10).
2. **گیت فعال است** — ادامه فقط با commit مرحله‌ای روی main؛ هرگز force/reset.
3. **ترتیب پیشنهادی:** U3 → U4 → U37 → U5 smoke → U34/U36 اختیاری → پذیرش دستی U9/U32.
4. **منبع حقیقت رفتار:** `DESIGN.md` · `SCREENS.md` · `ACCEPTANCE.md`؛ منبع حقیقت پیشرفت: **`git log` + `INCOMPLETE-ACTIONS` + `INCOMPLETE-PHASE2-ACTIONS`**.

---

*پایان گزارش — مرجع اجرایی باقی‌مانده‌های UI/UX (بدون تم تاریک) با پروتکل Git مرحله‌ای.*
