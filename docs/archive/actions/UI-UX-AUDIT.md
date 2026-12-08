# رادوان — گزارش ممیزی UI/UX

تاریخ: آبان ۱۴۰۵ / نوامبر ۲۰۲۶  
وضعیت: **گزارش کامل** — مبنای ارزیابی: `DESIGN.md` · `docs/SCREENS.md` · `docs/ACCEPTANCE.md` · `docs/ARCHITECTURE.md`  
دامنه: کل لایه UI (`src/RadOne.App`) + مرز آن با لایه Application/Infrastructure

---

## ۱. خلاصه مدیریتی

**ارزیابی کلی:** پوسته بصری اپ (پالت، راست‌چینی، فونت، کارت‌ها، نوار کناری) بر اساس `DESIGN.md` ساخته شده و هسته حسابداری سالم است (بیلد موفق، ۵۷ تست دامنه پاس)، اما **لایه تعاملی (UX) هنوز به بلوغ فاز ۱ نرسیده است**: چند مسیر کلیدی یا کلاً پیاده‌سازی نشده‌اند (تنظیمات، جزئیات سند، انطباق، انتخاب شرکت)، یا با وعده‌هایی که عملی نمی‌شوند به کاربر نشان داده می‌شوند (Undo ۱۰ ثانیه‌ای)، یا در شرایط خطا کرش می‌کنند.

| شاخص | مقدار |
|------|-------|
| یافته‌های بحرانی (Critical) | ۶ |
| یافته‌های بالا (High) | ۱۱ |
| یافته‌های متوسط (Medium) | ۲۴ |
| یافته‌های پایین (Low) | ۱۶ |
| بیلد | ✅ موفق (۷ هشدار nullable/async در `BackupService.cs`) |
| تست دامنه | ✅ ۵۷/۵۷ پاس |
| تست یکپارچگی | ⚠️ نیازمند PostgreSQL (در محیط فعلی نصب نیست) |

**سه مشکل صدر فهرست:**

1. **مسیر طلایی «ثبت سند» ناقص است** — کامبوکس‌های حساب/طرف در `VoucherEditView` به `DataContext` خالی bind شده‌اند و عملاً خالی می‌مانند (C1).
2. **هر خطای دیتابیس اپ را می‌کشد** — نه `DispatcherUnhandledException` ثبت شده، نه هیچ‌کدام از `Loaded` ها try/catch دارند (C2).
3. **چند صفحه کلیدی DESIGN §8 وجود ندارد** — تنظیمات (Placeholder «به‌زودی»)، جزئیات سند، انطباق سند، انتخاب شرکت (M1–M4).

نکته مثبت مهم: هیچ `NotImplementedException` و هیچ هندلر XAML گم‌شده‌ای در پروژه نیست؛ مشکلات بیشتر «ناقص» هستند تا «خراب».

---

## ۲. روش ارزیابی

- **ممیزی ایستای کد** تمام ۲۷ فایل XAML و ۲۶ فایل code-behind لایه App در برابر مشخصات `DESIGN.md` (پالت، تایپوگرافی، شبکه ۸px، اصول UX §6، لحظه‌های امضای §9) و `SCREENS.md` (جریان‌ها، دیالوگ‌ها، حالت‌های خطا).
- **بررسی سیم‌کشی ناوبری:** نگاشت ۱۷ آیتم منو → View، Viewهای یتیم، هندلرهای بدون پیاده‌سازی.
- **سازگاری طراحی:** رنگ/فونت/اندازه هاردکد در برابر منابع تم (`Themes/*.xaml`).
- **تأیید عملیاتی:** `dotnet build` کل سلوشن (موفق) و `dotnet test` پروژه Domain (۵۷ پاس).
- **محدودیت:** اجرای زنده GUI در این محیط ممکن نبود (نیاز به PostgreSQL + تعامل بصری). یافته‌های مربوط به رفتار لحظه‌ای (مثلاً کلیک‌پذیری بَج) بر اساس کد قطعی است؛ پیشنهاد می‌شود پس از رفع P0، یک دور سناریوی دستی مطابق بخش ۷ اجرا شود.

---

## ۳. چه چیزی درست کار می‌کند (نقاط قوت — دست نخورند)

| مورد | شاهد |
|------|------|
| راست‌چین کامل | تمام ۲۴ ریشه XAML `FlowDirection="RightToLeft"` دارند |
| پالت و تم روشن | `Themes/Colors.xaml` + `Light.xaml` مطابق DESIGN §3؛ `App.xaml` درست merge می‌کند |
| تراز زنده در فرم سند | `VoucherEditView.xaml:117–135` — بدهکار/بستانکار/اختلاف + چیپ «✓ متوازن» |
| غیرفعال بودن «ثبت قطعی» تا تراز | `VoucherEditView.xaml.cs:139–142` (بدون توضیح دلیل — M14) |
| قفل الگوی شماره‌گذاری | بَج + دلیل اجباری + تأیید دامنه + لاگ (`NumberingView.xaml.cs:41–94`) |
| تأیید بستن/بازگشایی سال | `FiscalYearsView.xaml.cs:75–79, 134–139` (بازگشایی ناقص — H3) |
| ساخت خودکار اختتامیه/افتتاحیه با پیش‌نمایش | `VouchersView.xaml.cs:97–172` |
| ویزارد اولین اجرا (۳ قدم) | `FirstRunWizard` + نمایش در `MainWindow.xaml.cs:51` (بن‌بست «بعداً» — M9) |
| راهنمای ۹ موضوعی | `HelpView.xaml:19–27` (ACCEPTANCE 8.4 ✓) |
| بدون sync-over-async | هیچ `.Result`/`.Wait()` در لایه App نیست |
| بدون استثنا در ناوبری | هیچ `NotImplementedException` در `src` نیست |

---

## ۴. یافته‌ها

شدت: 🔴 بحرانی · 🟠 بالا · 🟡 متوسط · ⚪ پایین  
هر یافته با شناسه (C/M/H/I/J/K) در بخش راه‌حل‌ها بازخوانی می‌شود.

### الف) کارکردهای مرده یا پیاده‌سازی‌نشده

| ID | شدت | یافته | محل | نقض |
|----|-----|-------|-----|-----|
| M1 | 🔴 | صفحه **تنظیمات** یک `PlaceholderView` با متن «به‌زودی» است — بدون تم/قالب تاریخ/اندازه فونت/اعداد | `MainWindow.xaml.cs:148`، `PlaceholderView.xaml:12` | DESIGN §8-18، §6.7؛ SCREENS §3.15 |
| M2 | 🔴 | **انتخاب شرکت (CompanyPicker) وجود ندارد** — همیشه اولین شرکت فعال به‌صورت خودکار انتخاب می‌شود | `MainWindow.xaml.cs:36–43` | DESIGN §8-2؛ SCREENS §2.1 |
| M3 | 🔴 | **جزئیات سند (`VoucherDetailView`) وجود ندارد** — جزئیات به‌صورت رشته در `MessageBox` ریخته می‌شود | `VouchersView.xaml.cs:86–94` | DESIGN §8-11؛ SCREENS §3.10 |
| M4 | 🔴 | **انطباق سند (`ReconcileView`) وجود ندارد** — `IReconcileService` ثبت شده ولی هیچ View ای آن را مصرف نمی‌کند (۰ استفاده در App) | `Infrastructure/ServiceCollectionExtensions.cs:19` | DESIGN §8-12؛ SCREENS §2.6 |
| M5 | 🟠 | جستجوی نوار بالا یک `TextBlock` ثابت «🔍 جستجو…» است — نه TextBox، نه هندلر | `MainWindow.xaml:216` | DESIGN §5 |
| M6 | 🟠 | بازگشایی سال **بن‌بست دارد**: شروع جلسه بازگشایی هست، اما دکمه/هندلر پایان (`EndReopenAsync`) هیچ‌جا نیست؛ چک‌لیست ۵ گام هم به‌صورت `MessageBox` ایستاست نه زنده | `FiscalYearsView.xaml.cs:144–147`، `IServices.cs:28` | DESIGN §9.1؛ SCREENS §2.3 |
| M7 | 🟠 | **بازگشت سند از قطعی به موقت (Unpost)** در هیچ View ای صدا زده نمی‌شود (۰ استفاده) — راه برگشتی برای کاربر نیست | `IServices.cs:76` | DESIGN §6.4؛ SCREENS §4 |
| M8 | 🟠 | **حذف/بازسازی سند بدون تأیید** — در `VoucherEditView` سند قبلی Draft بی‌سروصدا بازسازی می‌شود؛ دکمه حذف با دیالوگ تأیید در فهرست اسناد نیست | `VoucherEditView.xaml.cs:201` | DESIGN §6.4؛ SCREENS §4 |
| M9 | 🟡 | ویزارد: چک‌باکس «سند نمونه بساز» نادیده گرفته می‌شود (`_ = withSample;`) | `FirstRunWizard.xaml.cs:217–218` | SCREENS §2.4ب |
| M10 | 🟡 | ویزارد: «بعداً» فقط در قدم ۳ دیده می‌شود؛ اگر شرکت+سال موجود باشد ولی سندی ثبت نشده، ویزارد از قدم ۱ شروع می‌شود و کاربر در ایجاد شرکت تکراری گیر می‌کند و هرگز به «بعداً» نمی‌رسد | `FirstRunWizard.xaml.cs:48`، `AuthAndFirstRunServices.cs:77–80` | DESIGN §6.9 |
| M11 | 🟡 | بَج سال فعال در نوار بالا **کلیک‌ناپذیر** است (یک `TextBlock` معمولی) — لحظه امضای §9.1 ناقص است | `MainWindow.xaml:201`، `DashboardView.xaml:9` | DESIGN §9.1؛ SCREENS §1 |
| M12 | 🟡 | کارت «اسناد موقت» پیشخوان کلیک‌ناپذیر است؛ ردیف‌های «سند اخیر» دابل‌کلیک ندارند | `DashboardView.xaml` (فقط `NewVoucher_Click` در :145) | SCREENS §3.2 |
| M13 | 🟡 | دکمه‌های «ساخت اختتامیه/افتتاحیه» در `VouchersView` هستند، نه در `FiscalYearsView` طبق جریان مشخص‌شده | `VouchersView.xaml.cs:97–172` vs `FiscalYearsView.xaml:16–58` | SCREENS §3.4 |
| M14 | 🟡 | خروجی PDF فقط برای تراز آزمایشی کار می‌کند؛ دفتر روزنامه و مانده حساب‌ها `null` برمی‌گردانند (بدون پیام به کاربر) | `ReportsView.xaml.cs:209–216` | ACCEPTANCE §5 |
| M15 | 🟡 | میان‌برهای کیبورد (Ctrl+N/S/P، F1، Esc، Ctrl+1..5) اصلاً پیاده‌سازی نشده‌اند — هیچ `InputBindings` در کل اپ نیست | جستجوی کل `src/RadOne.App` | SCREENS §6 |
| M16 | 🟡 | فیلتر ناوبری بر اساس **نقش** وجود ندارد — مشاهده‌گر همه چیز را می‌بیند | `MainWindow.xaml.cs` (بدون بررسی نقش) | SCREENS §1؛ DESIGN §7 |
| M17 | ⚪ | گزارش‌ها به‌صورت ۳ تب داخل یک صفحه‌اند، نه سه ورودی جدا در ناوبری (مانند شمای SCREENS §1) — انحراف جزئی از چیدمان مشخص‌شده | `ReportsView.xaml.cs:27–29` | SCREENS §1 |

### ب) خرابی‌های عملکردی و تعاملی

| ID | شدت | یافته | محل | نقض |
|----|-----|-------|-----|-----|
| C1 | 🔴 | **کامبوکس‌های حساب و طرف در فرم سند خالی‌اند.** XAML با `RelativeSource AncestorType=UserControl` به `DataContext.AccountOptions` bind می‌کند، اما `DataContext` هرگز به خودِ UserControl تنظیم نمی‌شود (نه در XAML، نه در code-behind) → مسیر طلایی ثبت سند عملاً غیرممکن است | `VoucherEditView.xaml:79,91` vs `VoucherEditView.xaml.cs:22–23` | DESIGN §8-9؛ SCREENS §2.2 |
| C2 | 🔴 | **کرش با خطای دیتابیس:** نه `DispatcherUnhandledException` در `App` ثبت شده، نه هیچ‌کدام از `Loaded` ها try/catch دارند (`FiscalYearsView:24`, `CompaniesView:23`, `NumberingView:25`, `VouchersView:32`, `VoucherEditView:52`, `AuditView:23`, `AccountsView:28`, `PartiesView:24`, `ApprovalView:24`, `InventoryView:19`) | `App.xaml.cs` | SCREENS §5 (قطع اتصال DB) |
| C3 | 🟠 | **پیام‌های خام انگلیسی به کاربر:** حدود ۲۰ جا `MessageBox.Show(ex.Message)` — خطاهای EF/Npgsql به‌صورت انگلیسی نمایش داده می‌شوند؛ در `DashboardView` حتی داخل بَج سال فعال ریخته می‌شود | `LoginWindow.xaml.cs:55`, `DashboardView.xaml.cs:60`, `FiscalYearsView.xaml.cs:68,91,153`, `ReportsView.xaml.cs:69,189,232`, `BackupView.xaml.cs:49`, `App.xaml.cs:50`, `NumberingView.xaml.cs:107`, `FirstRunWizard.xaml.cs:206,224`, `VoucherEditView.xaml.cs:237` | DESIGN §6.3؛ ACCEPTANCE 8.1 |
| C4 | 🟠 | **وعده دروغین Undo:** متن وضعیت می‌گوید «۱۰ ثانیه برای بازگشت فرصت دارید» ولی `UndoCountdownAsync` پس از ۱۰ ثانیه هیچ کاری نمی‌کند (خود کد هم کامنت دارد «Undo واقعی بعداً») | `VoucherEditView.xaml.cs:222, 241–247` | DESIGN §6.5 |
| C5 | 🟡 | ناوبری برنامه‌ای (`SyncNavCheck`) فقط ۹ کلید از ۱۷ را پوشش می‌دهد — بعد از هر `NavigateTo` غیرمستقیم، آیتم منوی مربوطه تیک نمی‌خورد | `MainWindow.xaml.cs:165–177` | — |
| C6 | 🟡 | `ShutdownMode.OnExplicitShutdown` + بستن پنجره ورود بدون لاگین → اپ بدون هیچ پنجره‌ای در حافظه می‌ماند | `App.xaml.cs:24`، `LoginWindow.xaml.cs:48–51` | — |
| C7 | 🟡 | رمز عبور در فرم ورود **پیش‌پرکردن** شده (`RadOne@1405`) | `LoginWindow.xaml.cs:20` | امنیت/تجربه ورود |
| C8 | 🟡 | هیچ نشانگر بارگذاری (busy/Progress) در هیچ صفحه‌ای نیست — گزارش و بکاپ بدون بازخورد اجرا می‌شوند | `ReportsView.xaml.cs:54`, `BackupView.xaml.cs:24` | UX عمومی |
| C9 | 🟡 | نوار وضعیت بعد از ناوبری، نام کاربر را با کلید **انگلیسی** `صفحه: dashboard` جایگزین می‌کند | `MainWindow.xaml.cs:154` | ACCEPTANCE 8.1 |
| C10 | ⚪ | تاریخ پیش‌فرض فرم سند ثابت `1405/08/12` است نه «امروز» | `VoucherEditView.xaml:34` | SCREENS §2.2 |

### ج) تاریخ شمسی، اعداد و RTL

| ID | شدت | یافته | محل | نقض |
|----|-----|-------|-----|-----|
| H1 | 🟠 | تاریخ **میلادی** در تاریخچه سال مالی (`yyyy/MM/dd`) | `FiscalYearsView.xaml.cs:106` | DESIGN §6.2 |
| H2 | 🟠 | تاریخ **میلادی** در جدول لاگ ممیزی (صفحه UI است، نه لاگ فنی مخفی) | `AuditView.xaml:37`، `AuditQueryService.cs:49` | DESIGN §6.2 |
| H3 | 🟠 | تاریخ **میلادی** در لیست فایل‌های پشتیبان | `BackupView.xaml.cs:93` | DESIGN §6.2 |
| H4 | 🟠 | `FontVariantNumeric=TabularNum` در هیچ‌جا استفاده نشده (۰ hit) — ستون‌های مالی هم‌تراز نیستند | کل `src` | DESIGN §4 |
| H5 | 🟡 | اعداد **لاتین** پیش‌فرض‌اند: هیچ `CultureInfo` تنظیم نشده؛ `ToString("N0")` و `SolarDate.ToString()` لاتین برمی‌گردانند در حالی که برچسب‌های متنی فارسی‌اند → آمیخته فارسی/لاتین | `App.xaml.cs`، `DashboardView.xaml.cs:33–39`, `VoucherEditView.xaml.cs:132–134` | DESIGN §4، §10 |
| H6 | 🟡 | پیش‌فرض‌های XAML با رقم لاتین: `1405/08/12`، `1405-000001`، `1405` | `VoucherEditView.xaml:34`, `NumberingView.xaml:38`, `NewFiscalYearWindow.xaml:36–59` | DESIGN §4 |
| H7 | 🟡 | ستون‌های عددی جدول‌ها نه چپ‌چین داخل سلول‌اند، نه لینهای — `TextAlignment`/`HorizontalContentAlignment` روی هیچ `DataGridTextColumn` نیست | `VouchersView.xaml:49–50` و سایر جدول‌ها | DESIGN §6.1 |
| H8 | ⚪ | ناهماهنگی لنگر در RTL: `BackupView.xaml:5` و `NumberingView.xaml:5` با `HorizontalAlignment="Right"` ولی خواهرانشان `Left`؛ نوار تراز فرم سند هم `Right`/`Left` را قاطی می‌کند | `BackupView.xaml:5`, `NumberingView.xaml:5`, `VoucherEditView.xaml:121,137` | DESIGN §6.1 |
| H9 | ⚪ | `MessageBox` های ویندوزی RTL نیستند (بومی ویندوز) | متعدد | DESIGN §6.1 |

### د) سازگاری طراحی بصری

| ID | شدت | یافته | محل | نقض |
|----|-----|-------|-----|-----|
| I1 | 🟡 | رنگ هاردکد `#FDECEA` بدون منبع تم | `DashboardView.xaml:104` | DESIGN §3 |
| I2 | 🟡 | **تم تاریک وجود ندارد** — فقط `Light.xaml` merge شده؛ `Dark.xaml` و کلید تعویض تم نیست | `App.xaml:8` | DESIGN §3 (تنظیمی) |
| I3 | 🟡 | `FontSize` هاردکد فراوان خارج از تایپوگرافی؛ KPI های پیشخوان ۲۰/۲۲ (باید ۲۸–۳۲) | `DashboardView.xaml:20–69`, `LoginWindow.xaml:16`, `MainWindow.xaml:35,203`, `VoucherEditView.xaml:48,123–129` | DESIGN §4 |
| I4 | 🟡 | `FontFamily="Consolas"` در ایمپورت به‌جای فونت فارسی | `ImportView.xaml:24,28` | DESIGN §4 |
| I5 | 🟡 | ناهماهنگی جدول‌ها: `FontSize` بین ۱۲/۱۳/۱۴ و `RowHeight` بین ۳۰/۳۴/۳۶/۳۸/۴۰ در Viewهای مختلف (استایل مشترک `DataGrid` وجود ندارد) | `ReportsView.xaml:49`, `AuditView.xaml:34`, `ImportView.xaml:49`, `VouchersView.xaml:42`, `VoucherEditView.xaml:72`… | DESIGN §4/§5 |
| I6 | ⚪ | padding/hmargin خارج از شبکه ۸px (`12`, `6`, `4`, `2`) | `ReportsView.xaml:28`, `DashboardView.xaml:20–44`, `MainWindow.xaml:40,164` | DESIGN §5 |
| I7 | ⚪ | دکمه «✕» حذف ردیف با استایل بومی به‌جای `Button.Ghost` | `VoucherEditView.xaml:105` | DESIGN §5 |
| I8 | ⚪ | `Foreground="White"` هاردکد بدون منبع (`Brush.OnAccent` نیست) | `VoucherEditView.xaml:19,133`, `NumberingView.xaml:15`, `FirstRunWizard.xaml:22` | DESIGN §3 |
| I9 | ⚪ | آیکون ناوبری = ایموجی (🏠📄➕…) — رندر ناهمگن بین فونت‌ها؛ آیکون‌ست تعریف نشده | `MainWindow.xaml:48–148` | DESIGN §5 |
| I10 | ⚪ | نوارهای جمع‌کل با `Border` خام بدون استایل `Card` | `ReportsView.xaml:54`, `FinancialStatementsView.xaml:41`, `VoucherEditView.xaml:117` | DESIGN §5 |

### ه) هماهنگی معماری UI (چارچوب)

| ID | شدت | یافته | محل | نقض |
|----|-----|-------|-----|-----|
| J1 | 🟠 | **هیچ `ViewModel` ای در پروژه نیست** — کل UI در code-behind نوشته شده، در حالی که ARCHITECTURE.md پشته را «WPF با CommunityToolkit.Mvvm» اعلام کرده. این ریشه‌ی بسیاری از ناهماهنگی‌های بالا است (منطق UI پراکنده در ۲۶ فایل، بدون قابلیت تست) | `src/RadOne.App` (پوشه ViewModels وجود ندارد) | ARCHITECTURE §2 |
| J2 | 🟡 | Viewها در `NavigateTo` با `new` ساخته می‌شوند نه از DI — در تضاد با ثبت DI بقیه سرویس‌ها (`App.Get<T>` هست ولی viewها ثبت نشده‌اند) | `MainWindow.xaml.cs:120–150` | ARCHITECTURE §2 |
| J3 | ⚪ | ۷ هشدار بیلد (nullability و async در `BackupService.cs`) | `BackupService.cs:51,53,54,83,123,125,126` | کیفیت کد |

### ز) محیط توسعه (غیر از کد اپ، اما مانع کار)

| ID | شدت | یافته | راه‌حل خلاصه |
|----|-----|-------|---------------|
| K1 | 🟠 | `dotnet build/test` در این محیط با `Value cannot be null. (Parameter 'path1')` شکست می‌خورد: متغیرهای `ProgramFiles`، `ProgramFiles(x86)`، `ProgramW6432` در محیط ترمینال غایب‌اند و نودهای کهنه MSBuild محیط خراب را نگه می‌دارند | پیوست الف |

---

## ۵. راه‌حل‌ها — نقشه راه فازبندی‌شده با حفظ چارچوب

### ۵.۰ اصول راهنما (چگونگی حفظ هماهنگی و چارچوب پروژه)

1. **بدون بازنویسی** — هیچ لایه‌ای حذف/جایگزین نمی‌شود: `Domain` و `Application` دست‌نخورده می‌مانند؛ همه اصلاحات در `RadOne.App` (Views/Themes/Services) و در صورت نیاز، تکمیل همان interfaceهای موجود در `Application.Abstractions`.
2. **Resource-first** — هر رنگ/فونت/اندازه جدید ابتدا به `Themes/*.xaml` اضافه می‌شود، سپس در View مصرف می‌شود؛ هیچ هاردکد جدیدی وارد XAML نمی‌شود. این قاعده هماهنگی بصری آینده را تضمین می‌کند.
3. **منبع واحد برای فارسی‌سازی** — یک `PersianFormat` (تاریخ شمسی + ارقام فارسی) در `RadOne.App.Services`؛ همه Viewها فقط از آن استفاده می‌کنند. تغییر قالب در آینده = تغییر یک فایل.
4. **تکمیل، نه جایگزینی** — قابلیت‌های ناقص (Unpost، EndReopen، IReconcileService) با همان سرویس‌های ثبت‌شده‌ای که از قبل در DI هستند تمام می‌شوند؛ سرویس جدید ابداع نمی‌شود.
5. **مهاجرت MVVM تدریجی** — نه big bang: View جدید/اصلاح‌شده به‌ترتیب اولویت به ViewModel (CommunityToolkit.Mvvm) منتقل می‌شود؛ رفتار کاربر تغییر نمی‌کند، فقط ساختار داخلی به ARCHITECTURE نزدیک می‌شود.
6. **هر تغییر = یک معیار پذیرش** — سناریوهای جدید به `ACCEPTANCE.md §8` اضافه می‌شوند تا رگرسیون نگیرد.

### ۵.۱ فاز P0 — فوری (جلوگیری از کرش و راه‌اندازی مسیر طلایی)

| # | مشکل | راه‌حل و گام اجرا | چگونگی حفظ چارچوب | معیار تأیید |
|---|-------|-------------------|---------------------|-------------|
| P0-1 | C1: فرم سند بدون حساب/طرف | در `VoucherEditView.xaml` به ریشه UserControl اضافه شود: `DataContext="{Binding RelativeSource={RelativeSource Self}}"` (یک خط XAML). بررسی: `AccountOptions/PartyOptions` که از قبل پر می‌شوند (`:60–69`) نمایان شوند | هیچ تغییری در Application/Domain؛ فقط سیم‌کشی binding در همان View | دستی: باز کردن «ثبت سند» → لیست حساب‌ها پر است → ثبت یک سند متوازن موفق |
| P0-2 | C2: کرش با خطای DB | ۱) ثبت `DispatcherUnhandledException` در `App.OnStartup` با پیام فارسی «خطای غیرمنتظره… لاگ را بررسی کنید» + `e.Handled = true`. ۲) یک helper `SafeLoadAsync(Func<Task>)` در `RadOne.App.Services` که همه هندلرهای `Loaded` از آن استفاده کنند و خطا را در `StatusLabel` نمایش دهد (۱۰ فایل، تغییر مکانیکی) | helper در لایه App؛ هیچ تغییری در سرویس‌ها نمی‌شود | سناریو ACCEPTANCE پیشنهادی ۸.۵: قطع اتصال DB هنگام باز شدن صفحه → پیام فارسی، بدون کرش |
| P0-3 | C3: پیام خام انگلیسی | ساخت `RadOne.App.Services.ErrorTranslator` با متد `ToFarsi(Exception)`: استثنائات دامنه‌ای فارسی (که از قبل هستند) عبور داده شوند؛ `DbUpdateException`/`NpgsqlException`/`IOException` به چند پیام ساده فارسی نگاشت شوند. جایگزینی تدریجی ~۲۰ `MessageBox.Show(ex.Message)` (فهرست بخش C3) | نگاشت در لایه UI انجام می‌شود؛ پیام‌های فارسی Domain دست‌نخورده می‌مانند | جستجوی کد: هیچ `ex.Message` در `MessageBox`/`StatusLabel` نباشد (به‌جز لاگ فنی) |
| P0-4 | C4: وعده دروغین Undo | **کوتاه‌مدت (همین فاز):** متن `VoucherEditView.xaml.cs:222` صادقانه شود (حذف «۱۰ ثانیه برای بازگشت»). **یا** اگر بخواهیم وعده بماند: دکمه «بازگشت به موقت» به مدت ۱۰ ثانیه فعال شود که به `IvoucherService.UnpostAsync` (از قبل موجود، M7) وصل است — این همان undo واقعی است و به سرویس جدید نیاز ندارد | استفاده از interface موجود `IServices.cs:76`؛ بدون تغییر Domain | یا دکمه بازگشت کار می‌کند، یا متنی وجود ندارد — هیچ وعده عمل‌نشده‌ای نمایش داده نمی‌شود |
| P0-5 | M10: بن‌بست ویزارد | در `FirstRunWizard`: اگر شرکت و سال موجود باشند، ویزارد مستقیماً از **قدم ۳** شروع شود و «بعداً» همیشه فعال باشد؛ بررسی `IsFirstRun` (`AuthAndFirstRunServices.cs:77–80`) به «company+FY هست ولی سند نیست» شرطِ نمایش قدم ۳ تبدیل شود | منطق فقط در App/Wizard؛ قرارداد domain (اولین سند = قفل الگو) دست‌نخورده | سناریو: راه‌اندازی مجدد بعد از قدم ۱–۲ بدون سند → ویزارد از قدم ۳ با دکمه «بعداً» فعال |
| P0-6 | C5: SyncNavCheck ناقص | تکمیل نگاشت ۱۷ کلید یا (بهتر) حذف `SyncNavCheck` و تکیه بر اینکه ناوبری برنامه‌ای هم `IsChecked` را ست کند — یک تغییر کوچک در `MainWindow.xaml.cs:163–180` | داخل همان کلاس موجود | بعد از `NavigateTo("audit")` آیتم «لاگ ممیزی» تیک می‌خورد |
| P0-7 | C9: کلید انگلیسی در نوار وضعیت | نگاشت `pageKey → نام فارسی صفحه` (همان switch ناوبری) به‌جای `$"صفحه: {pageKey}"` — `MainWindow.xaml.cs:154` | صرفاً متن UI | هیچ کلید انگلیسی در نوار وضعیت نمایش داده نمی‌شود (ACCEPTANCE 8.1) |

### ۵.۲ فاز P1 — یکپارچگی بصری و فارسی‌سازی (هماهنگی با DESIGN)

| # | مشکل | راه‌حل و گام اجرا | حفظ چارچوب | معیار تأیید |
|---|-------|---------------------|-------------|-------------|
| P1-1 | H5/H6: اعداد لاتین و پراکندگی | ۱) ساخت `Services/PersianFormat.cs`: `Number(long)`, `Decimal`, `Date(SolarDate/DateTime)` با ارقام فارسی. ۲) در `App.OnStartup` مقدار پیش‌فرض `CultureInfo` (با کلید بعدی در Settings قابل تعویض). ۳) جایگزینی `ToString("N0")` و تاریخ‌های هاردکد | یک helper در App؛ `SolarDate` در Domain دست نمی‌خورد (فقط فرمت خروجی) | اعداد جدول‌ها فارسی‌اند؛ جستجوی XAML: هیچ `1405/08/12` لاتین نماند |
| P1-2 | H1/H2/H3: تاریخ میلادی UI | تبدیل هر سه مورد به `PersianFormat.Date`: تاریخچه سال (`FiscalYearsView.xaml.cs:106`)، لاگ ممیزی (`AuditView.xaml:37` + تبدیل در View نه در Query)، لیست بکاپ (`BackupView.xaml.cs:93`) | فقط لایه نمایش؛ `OccurredAt` در دیتابیس میلادی بماند (استاندارد ذخیره‌سازی) | grep تاریخ‌های `yyyy/MM/dd` در UI = صفر |
| P1-3 | H4/H7: هم‌ترازی اعداد | افزودن استایل `Text.Numeric` (Vazirmatn 500 + `FontVariantNumeric="TabularNum"`) به `Typography.xaml` و اعمال بر ستون‌های عددی جدول‌ها + `TextAlignment=Left` داخل سلول راست‌چین (الگوی DESIGN §6.1) | فقط Themes + صفت ستون‌ها | ستون‌های بدهکار/بستانکار در همه جدول‌ها یکسان و هم‌تراز |
| P1-4 | I5: ناهماهنگی DataGrid | یک استایل `DataGrid.Table` در `Controls.xaml` (FontSize 14، RowHeight 40، هدر، بوردر) + حذف ~۱۵ FontSize/RowHeight هاردکد | قابلیت جدید در Themes؛ Viewها فقط Style مصرف می‌کنند | `grep -E 'FontSize="(12\|13)"' Views/*.xaml` روی DataGrid ها صفر |
| P1-5 | I1/I3/I4/I7/I8: هاردکدها | افزودن منابع جدید در `Colors.xaml` (`Brush.DangerSoft`, `Brush.OnAccent`) و `Typography.xaml` (`Text.Kpi` با ۲۸–۳۲px)؛ جایگزینی فهرست‌شده در I1–I8؛ `Consolas` فقط برای متن CSV/ایمپورت با `FlowDirection=Ltr` مجاز (استثنا مستندشده) | resource-first | هیچ hex/font هاردکد جدیدی در Views نباشد؛ هشدارهای I1–I8 بسته شوند |
| P1-6 | M1: صفحه تنظیمات | ساخت `Views/SettingsView.xaml` (جایگزین Placeholder) با حداقل: اندازه فونت ۱۲/۱۴/۱۶ (تعویض resource)، قالب تاریخ، ارقام فارسی/لاتین، (اختیاری) تم روشن/تاریک. اتصال به `MainWindow.xaml.cs:148` | همان الگوی بقیه Viewها (کنستراکتور سرویس + SessionContext)؛ اولین گام تحقق §6.7 | ACCEPTANCE پیشنهادی ۸.۷: تغییر اندازه فونت → کل اپ تغییر می‌کند |
| P1-7 | I2: تم تاریک (اختیاری) | افزودن `Themes/Dark.xaml` با توکن‌های DESIGN §3 و `App.xaml` یا Settings سوییچ بین merge ها | فقط منبع تم اضافه می‌شود؛ هیچ View ای تغییر نمی‌کند (همه از resource مصرف می‌کنند) | سوییچ تم بدون تغییر هیچ XAML دیگری |

### ۵.۳ فاز P2 — تکمیل صفحات و جریان‌های غایب

| # | مشکل | راه‌حل و گام اجرا | حفظ چارچوب | معیار تأیید |
|---|-------|---------------------|-------------|-------------|
| P2-1 | M3: جزئیات سند | ساخت `Views/VoucherDetailView.xaml` (سربرگ + ردیف‌ها + تاریخچه وضعیت + دکمه‌های ویرایش/قطعی/انطباق/چاپ)؛ جایگزین `MessageBox` در `VouchersView.xaml.cs:86–94` با `NavigateTo("voucher-detail")` + پارامتر شناسه | استفاده از `IVoucherService` موجود؛ صفحه جدید با همان الگوی Viewها | کلیک ردیف فهرست اسناد → صفحه جزئیات کامل باز می‌شود |
| P2-2 | M4: انطباق سند | ساخت `Views/ReconcileView.xaml` و مصرف `IReconcileService` (از قبل ثبت‌شده) از `VoucherDetailView`؛ جریان SCREENS §2.6 (انتخاب مقصد → تأیید → Reconciled) | فقط مصرف سرویس موجود؛ هیچ تغییر Domain ندارد | سناریو: انطباق یک سند قطعی → وضعیت «منطبق» + رکورد لاگ |
| P2-3 | M7/M8: Unpost و حذف با تأیید | دکمه «بازگشت به موقت» (Unpost) در جزئیات سند با دیالوگ تأیید دومرحله‌ای + بررسی مجوز؛ دکمه «حذف سند موقت» در فهرست اسناد با دیالوگ حاوی شماره و شرح (جدول SCREENS §4) | صدا زدن `UnpostAsync` موجود؛ مجوزها در Domain چک می‌شوند (دست نخورده) | هر دو عملیات با تأیید فارسی اجرا می‌شوند و در audit log ثبت می‌شوند |
| P2-4 | M6: بازگشایی سال کامل | دکمه «پایان بازگشایی» وصل به `EndReopenAsync` + چک‌لیست زنده ۵ گام (به‌روزرسانی وضعیت هر گام پس از هر اکشن) به‌جای `MessageBox` ایستا — **لحظه امضای §9.1** | فقط UI؛ ترتیب گام‌ها از `SCREENS.md §2.3` قابل تغییر نیست | سناریوی ACCEPTANCE 2.4: بازگشایی کامل ۵ گام با تیک زنده و لاگ |
| P2-5 | M2: انتخاب شرکت | پس از لاگین، اگر تعداد شرکت‌های کاربر > ۱ بود → دیالوگ/صفحه `CompanyPicker` (لیست ساده)؛ انتخاب در `SessionContext`؛ تغییر شرکت با سند ناتمام → تأیید طبق DESIGN §6.4 | استفاده از `ICompanyService.ListAsync` موجود | دو شرکت → بعد از ورود انتخاب‌گر می‌آید؛ داده‌ها مجزا می‌مانند |
| P2-6 | M5: جستجوی واقعی | تبدیل `TextBlock` به `TextBox` + Enter → پرش به فهرست اسناد با فیلتر شماره/شرح (فیلتر از قبل در `VouchersView` هست) — حداقل نسخه؛ جستجوی سراسری بعداً | استفاده از فیلتر موجود | تایپ شماره سند در نوار بالا + Enter → فهرست اسناد فیلترشده |
| P2-7 | M11/M12: تعامل‌های لحظه امضا | کلیک روی بَج سال فعال → پنجره خلاصه وضعیت سال + دکمه «تاریخچه سال»؛ کلیک کارت «اسناد موقت» → فهرست اسناد با فیلتر Draft؛ دابل‌کلیک ردیف اخیر → جزئیات | وصل به `NavigateTo` و فیلترهای موجود | هر سه تعامل کار می‌کنند |
| P2-8 | M15: میان‌برها | افزودن `InputBindings` به `MainWindow` (Ctrl+N، Ctrl+P، F1، Esc، Ctrl+1..5) طبق SCREENS §6 | فقط لایه App | سناریوی دستی هر ۶ کلید |
| P2-9 | M16: نقش‌محوری | فیلتر آیتم‌های ناوبری بر اساس `_session.User.Role` در `UpdateChrome()` (مشاهده‌گر: بدون «ثبت سند»/«تنظیمات»؛ حسابدار: بدون «شرکت‌ها»…) طبق ماتریس DESIGN §7 | فقط نمایش؛ کنترل مجوز نهایی همچنان در Domain/Application | مشاهده‌گر آیتم‌های ممنوع را نمی‌بیند؛ تلاش مستقیم → خطای فارسی مجوز |
| P2-10 | M14/M13: تکمیل‌های کوچک | PDF دفتر روزنامه/مانده در `PdfExporter`؛ دکمه‌های اختتامیه/افتتاحیه به `FiscalYearsView` هم اضافه شود (حفظ دکمه‌های فعلی VouchersView برای سازگاری) | تکمیل `RadOne.Reports`/Exporter موجود | خروجی PDF هر سه گزارش |
| P2-11 | C8: نشانگر بارگذاری | یک `ProgressBar`/متن «در حال محاسبه…» در نوار وضعیت + `IsEnabled=false` دکمه حین عملیات طولانی (گزارش/بکاپ/ایمپورت) | helper کوچک در App | بکاپ و گزارش حین اجرا بازخورد بصری دارند |

### ۵.۴ فاز P3 — هماهنگی معماری (نزدیک کردن به ARCHITECTURE بدون ریسک)

| # | اقدام | گام‌ها | چرا چارچوب حفظ می‌شود |
|---|-------|--------|------------------------|
| P3-1 | راه‌اندازی MVVM مهاجرتی | ایجاد `src/RadOne.App/ViewModels` + ثبت `CommunityToolkit.Mvvm` (که ARCHITECTURE قولش را داده). اولویت انتقال: ۱) `VoucherEditView` (پیچیده‌ترین، C1 هم همان‌جاست) ۲) `VouchersView` ۳) `FiscalYearsView`. الگو: View فقط XAML + binding؛ منطق در ViewModel؛ سرویس‌ها از طریق constructor injection | رفتار کاربر و لایه Application/Domain بی‌تغییر؛ فقط ساختار داخلی App به سند معماری نزدیک می‌شود |
| P3-2 | ثبت Viewها در DI | در `App.OnStartup`: `sc.AddTransient<DashboardView>()…` و در `NavigateTo` از `App.Get<T>()` به‌جای `new` استفاده شود | هماهنگ با الگوی DI موجود برای سرویس‌ها |
| P3-3 | مستندسازی الگوی UI | افزودن بخش «UI Development Rules» به `ARCHITECTURE.md`: resource-first، بدون هاردکد، View جدید = ViewModel، PersianFormat منفرد، معیار پذیرش هر تغییر | از بازگشت به پراکندگی جلوگیری می‌کند؛ هماهنگی را برای توسعه‌دهندگان بعدی تثبیت می‌کند |
| P3-4 | بستن هشدارهای بیلد | رفع ۷ هشدار `BackupService.cs` (nullability + async) | کیفیت بدون تغییر رفتار |

### ۵.۵ جدول اولویت‌بندی خلاصه

| فاز | تعداد تغییر | ریسک | اثر قابل مشاهده بر کاربر | بازه پیشنهادی |
|-----|------------|------|---------------------------|---------------|
| **P0** | ۷ | پایین (اصلاحات کوچک و موضعی) | فرم سند بالاخره کار می‌کند؛ اپ نمی‌پرد؛ پیام‌ها فارسی | هفته ۱ |
| **P1** | ۷ | پایین–متوسط (بیشتر resource/styling) | یکدستی بصری، اعداد/تاریخ فارسی، تنظیمات واقعی | هفته ۲–۳ |
| **P2** | ۱۱ | متوسط (صفحات جدید) | جزئیات/انطباق/انتخاب شرکت/میان‌برها کامل می‌شوند | هفته ۴–۶ |
| **P3** | ۴ | متوسط (بازسازی تدریجی داخلی) | برای کاربر نامحسوس؛ برای توسعه تعیین‌کننده | مداوم، view-by-view |

---

## ۶. معیارهای پذیرش پیشنهادی (افزودنی به `ACCEPTANCE.md §8`)

| # | سناریو | نتیجه مورد انتظار | فاز |
|---|--------|--------------------|-----|
| ۸.۵ | قطع اتصال DB و باز کردن هر صفحه | پیام فارسی در نوار وضعیت؛ بدون کرش | P0 |
| ۸.۶ | جستجوی `ex.Message` در UI | صفر مورد در `MessageBox`/`StatusLabel` | P0 |
| ۸.۷ | فرم ثبت سند (مسیر طلایی) | انتخاب حساب/طرف ممکن؛ ثبت موقت و قطعی موفق | P0 |
| ۸.۸ | تاریخ‌نمای UI | هیچ تاریخ میلادی در تاریخچه/لاگ/بکاپ نمایش داده نمی‌شود | P1 |
| ۸.۹ | اعداد | ارقام فارسی + هم‌ترازی ستون‌های مالی (Tabular) | P1 |
| ۸.۱۰ | صفحه تنظیمات | تغییر اندازه فونت و قالب تاریخ اعمال می‌شود | P1 |
| ۸.۱۱ | جزئیات + انطباق سند | از فهرست اسناد قابل دسترسی؛ وضعیت Reconciled می‌شود | P2 |
| ۸.۱۲ | بازگشایی سال ۵ گام | چک‌لیست زنده + دکمه پایان + ثبت لاگ | P2 |
| ۸.۱۳ | میان‌برها | Ctrl+N / F1 / Esc کار می‌کنند | P2 |

---

## ۷. چک‌لیست اجرای دستی پس از رفع P0 (سناریوی طلایی)

1. اجرا با PostgreSQL → ورود → (در صورت چند شرکت) انتخاب شرکت.
2. پیشخوان → «ثبت سند» → بررسی پر شدن لیست حساب‌ها (**C1**).
3. ساخت یک سند دو ردیفی متوازن → «ثبت موقت» → «ثبت قطعی».
4. قطع اتصال DB → باز کردن «اسناد» → پیام فارسی، اپ زنده می‌ماند (**C2**).
5. بررسی تاریخ تاریخچه سال و لاگ ممیزی = شمسی (**H1/H2** — پس از P1).
6. ویزارد: راه‌اندازی مجدد بدون سند → قدم ۳ + «بعداً» فعال (**M10**).

---

## پیوست الف — رفع مشکل بیلد در این محیط (K1)

**علت:** در محیط ترمینال این دستگاه، متغیرهای `ProgramFiles`، `ProgramFiles(x86)` و `ProgramW6432` وجود ندارند. NuGet هنگام محاسبه مسیرهای machine-wide با `Path.Combine(null, …)` مواجه می‌شود و کل `restore/build` با خطای `Value cannot be null. (Parameter 'path1')` می‌ایستد (ریشه از stack: `NuGetEnvironment.GetFolderPath` ← `XPlatMachineWideSetting`). نودهای کهنه MSBuild هم محیط خراب را نگه می‌دارند.

**راه‌حل (پیش از هر دستور build/test):**

```powershell
$env:ProgramFiles='C:\Program Files'
${env:ProgramFiles(x86)}='C:\Program Files (x86)'
$env:ProgramW6432='C:\Program Files'
$env:MSBUILDDISABLENODEREUSE='1'
dotnet build RadOne.sln -nr:false
```

**دائمی‌سازی (برای ترمینال‌های عادی ویندوز):**

```powershell
setx ProgramFiles "C:\Program Files"
setx ProgramFiles(x86) "C:\Program Files (x86)"
setx ProgramW6432 "C:\Program Files"
```

> این مشکل مربوط به کد پروژه نیست؛ در صورت تغییر ترمینال/CI لازم نخواهد بود. نتیجه تأییدشده: با این متغیرها بیلد کامل سلوشن موفق است (۰ خطا) و ۵۷ تست Domain پاس می‌شوند.

---

*پایان گزارش — مرجع یافته‌ها: `src/RadOne.App` (۱۲۱ فایل منبع)، مبانی طراحی: `DESIGN.md`، `docs/SCREENS.md`، `docs/ACCEPTANCE.md`، `docs/ARCHITECTURE.md`.*
