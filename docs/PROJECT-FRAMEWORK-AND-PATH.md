# رادوان — گزارش کامل چارچوب‌ها و مسیر پروژه

**تاریخ:** ۲۷ نوامبر ۲۰۲۶ / آبان ۱۴۰۵  
**محصول:** RadOne (رادوان) — نرم‌افزار حسابداری چندشرکتی فارسی/شمسی  
**پشته:** C# · WPF (MVVM) · PostgreSQL · .NET 9  
**منابع این گزارش:** `ARCHITECTURE` · `DATABASE` · `ROADMAP` · `SCREENS` · `ACCEPTANCE` · `DESIGN.md` · `git log` (≈۱۱۷ commit) · `CURRENT-STATUS.md`

---

## بخش A — چارچوب محصول (Framework)

### A1. دامنه محصول

| هست (فاز ۱+۲) | نیست / بک‌لوگ |
|----------------|---------------|
| چند شرکت مستقل در یک نصب | پیشخوان مدیریتی پیشرفته ابری |
| یک سال فعال + بستن/بازگشایی ۵ گامی + لاگ | ماژول مالیات بر ارزش افزوده |
| شماره‌گذاری ۳ الگو + **قفل پس از اولین سند** | دسترسی آنلاین / Web API (فاز ۳) |
| ویزارد اولین اجرا (شرکت→سال→سند) | Offline sync چندکاربره پیشرفته |
| سرفصل درختی + طرف حساب | — |
| سند: Draft/Posted/Reconciled · عادی/افتتاحیه/اختتامیه/اصلاحی | — |
| اختتامیه/افتتاحیه خودکار با پیش‌نمایش | — |
| گزارش: تراز · روزنامه · مانده · **صورت‌های مالی + جریان وجوه + PDF** | — |
| گردش تأیید · موجودی کالا (فاز ۲) | — |
| Import CSV با پیش‌نمایش خطا | — |
| لاگ ممیزی · ۵ نقش (`user_company_roles`) | — |
| پشتیبان/بازیابی (+ زمان‌بندی‌شده) | — |
| UI فارسی RTL · شمسی (`SolarDate`) · `PageHeader` · تم روشن | تم تاریک (U10 خارج دامنه) |

### A2. معماری لایه‌ای

```
RadOne.App (WPF · MVVM · Themes · PersianFormat · SafeLoad)
        │
RadOne.Application (DTO · IServices · Session DTOs)
        │
        ├── RadOne.Domain      ← هسته محض: بدون EF/WPF
        ├── RadOne.Infrastructure ← EF Core 9 + Npgsql + Services + PdfExporter
        └── RadOne.Reports     ← (نوع سبک/کمکی در solution)
        
PostgreSQL 17 · connection.json
```

**اصول کلیدی:**
1. **Domain خالص** — تراز، سال مالی، شماره‌گذاری، SolarDate، گذارها فقط با تست واحد.
2. **Application** — interface سرویس‌ها + DTO؛ مجوز نهایی همین‌جا/Domain (نه فقط UI).
3. **Infrastructure** — `RadOneDbContext` (Transient در DI)، Migrations، seed، `PasswordHasher` PBKDF2.
4. **App** — MVVM تدریجی (`CommunityToolkit.Mvvm`)؛ Viewهای نازک + ViewModels؛ resource-first.

### A3. ساختار Solution

| پروژه | نقش |
|-------|-----|
| `RadOne.Domain` | موجودیت‌ها، `SolarDate` (jalaali)، `FiscalYearWorkflow`، خطاها |
| `RadOne.Application` | DTO، `IServices` |
| `RadOne.Infrastructure` | EF، سرویس‌ها، `DbInitializer`، `PdfExporter` |
| `RadOne.Reports` | محاسبات گزارش |
| `RadOne.App` | WPF: Views/ViewModels/Themes/Services |
| `RadOne.Domain.Tests` | xUnit — **۷۱ تست** |
| `RadOne.Integration.Tests` | xUnit + PostgreSQL — **۱۵ تست** |
| `tools/RadOne.DbTool` | ابزار DB/migration |

### A4. مدل داده (خلاصه DDL)

```
companies ─┬─ fiscal_years ─┬─ numbering_rules
           │                └─ vouchers ─┬─ voucher_lines
           ├─ accounts (درخت)            └─ voucher_links
           ├─ parties
           └─ user_company_roles

users · audit_logs · backup_files · approval_* · inventory_* · …
```

| تصمیم | جزئیات |
|-------|--------|
| ID | `BIGINT IDENTITY` |
| تاریخ مالی | ذخیره شمسی در `DATE` (converter `SolarDateToInt` = YYYYMMDD) |
| مبلغ | `NUMERIC` + `Money` VO |
| چندشرکتی | ستون `company_id` + scope در Application |
| تک‌سال فعال | قید یکتای جزئی روی `(company_id)` برای `Active` |
| نام‌ها | انگلیسی PascalCase در DB؛ فارسی فقط در UI |

**وضعیت سال مالی:**
```
Future → Active → Closed ⇄ TemporarilyClosed / Reopened (بازگشایی ۵ گامی فقط مدیر)
```

**وضعیت سند:**
```
Draft ──ثبت──► Posted ──انطباق──► Reconciled
 (حذف فقط Draft)   (Unpost با مجوز + لاگ)
```

### A5. قواعد غیرقابل مذاکره (Invariants)

1. `sum(Debit) == sum(Credit)` — Domain + DB  
2. ثبت سند فقط در سال `Active` و داخل بازه تاریخ  
3. حداکثر یک سال فعال به ازای هر شرکت  
4. شماره بعد از `Posted` تغییر نمی‌کند؛ الگو بعد از اولین سند **قفل**  
5. بازگشایی سال = فقط مدیر + چک‌لیست ۵ گام + `AuditLog`  
6. ارجاع حساب/طرف/سند فقط داخل همان شرکت  
7. SolarDate: روز/ماه/سال معتبر (مثلاً ۱۴۰۴/۱۲/۳۰ نامعتبر است)

### A6. چارچوب UI

| عنوان | پیاده‌سازی |
|-------|-----------|
| RTL / فارسی | `FlowDirection=RightToLeft` · فونت Vazirmatn |
| اعداد/تاریخ | فقط `PersianFormat` · enum → `PersianEnum` |
| خطاها | فقط `ErrorTranslator.ToFarsi` · `SafeLoad` بدون کرش |
| هدر صفحه | `PageHeader` + `PageHeader.Title` — **۱۹ View** |
| ناوبری | `ApplyRoleFilter` بر اساس `RoleCode` (SYSTEM_ADMIN / COMPANY_MANAGER / ACCOUNTANT / VIEWER…) |
| میان‌برها | Ctrl+N/P/S · F1 · Ctrl+1..5 · Esc |
| جستجوی بالا | `GlobalSearchBox` → فهرست اسناد با فیلتر |
| چک‌لیست بازگشایی | UI زنده ۵ گام + پرچم `Last*ReopenSucceeded` (U40) |
| PDF | QuestPDF — **ارقام لاتین مجاز** (U36/U51 مستند) |

### A7. چارچوب کیفیت

```
Build (VS MSBuild):  exit 0 · 0 warnings
Domain:              71 / 71
Integration:         15 / 15  (CashFlow + Role + Acceptance + Concurrent)
Pذیرش زنده U9/U32:   8.12–8.17, 8.23 PASS  → archive/actions/U9-CLEAN-RESULTS.md
بسته:                artifacts/RadOne-1.0.0 (exe+zip) · publish.ps1
اسکریپت UI:          Capture-Ui.ps1 · Accept-U9-*.ps1
```

**پروتکل توسعه:** هر تغییر = یک commit مرحله‌ای · بدون `add -A` کور · بدون amend/force روی main · پیش از commit بیلد سبز.

### A8. اسناد دائمی (در `docs/`)

| سند | نقش |
|-----|-----|
| `ARCHITECTURE.md` | لایه‌ها، invariants، سرویس‌ها، مجوز، گزارش‌ها |
| `DATABASE.md` | DDL کامل PostgreSQL |
| `ROADMAP.md` | M0–M8 + معیارهای پذیرش + بک‌لوگ |
| `SCREENS.md` | Shell، جریان‌ها، دیالوگ‌ها |
| `ACCEPTANCE.md` | سناریوهای پذیرش (۱–۸ + فاز ۲) |
| `PROJECT-PROCESS-REPORT.md` | چکیده پروسه اجرا |
| `CURRENT-STATUS.md` | وضعیت لحظه‌ای |

تاریخچه اقدامات: **`docs/archive/actions/`** (۲۹ سند)

---

## بخش B — مسیر پروژه (Project Path)

### B1. خط زمانی کلان

```
2026-11-18  baseline UI/UX + پیاده‌سازی P0–P3 باقی‌مانده UI
2026-11-19  REQUIRED-ACTIONS (صداقت سند + FIX) · RENDER audits
2026-11-19+ FOLLOWUP · RENDER-FIX (U11–U20)
            PHASE2 (جریان وجوه، نقش، VM، بکاپ) → tag phase2-*
            INCOMPLETE (U1–U10, U33–U37)
            پذیرش زنده U9/U32 (UIA) · U38–U44
            LEFTOVER (U45–U51) · DONE-CHECK (U52–U54)
            آرشیو اسناد اقدامات → docs/archive/actions/
```

**تگ‌های مهم:**  
`baseline-uiux` · `uiux-p0/p1/p2/p3` · `uiux-actions-done` · `uiux-followup-done` · `uiux-render-fix-done` · `phase2-complete` · `phase2-remaining-done`

### B2. مایل‌استون‌های فاز ۱ ( ROADMAP — M0…M8 )

| مایل‌استون | محتوا | وضعیت |
|------------|-------|-------|
| **M0** | Solution، PG، Shell RTL، اسناد طراحی | ✅ |
| **M1** | Domain + تست (تراز، FY، شماره‌گذاری، SolarDate) | ✅ |
| **M2** | DbContext · Migrations · Seed · Audit | ✅ |
| **M3** | شرکت · سال مالی · شماره‌گذاری · ویزارد · ورود | ✅ |
| **M4** | درخت حساب + طرف حساب + چارت نمونه | ✅ |
| **M5** ★ | ثبت سند · تراز زنده · Post/Unpost · انطباق · اختتام/افتتاحیه خودکار | ✅ |
| **M6** | روزنامه · تراز · مانده · CSV/Excel | ✅ |
| **M7** | مجوز · لاگ · پشتیبان · Import | ✅ |
| **M8** | تست یکپارچه · پذیرش · راهنما · بسته Release | ✅ |

### B3. فاز ۲ (بک‌لوگ ROADMAP → اجرا شده)

| آیتم | نتیجه |
|------|-------|
| پیشخوان با KPI/نمودار | ✅ (بدون صفر جعلی) |
| گردش تأیید چندسطحی | ✅ `ApprovalView` |
| موجودی کالا | ✅ `InventoryView` |
| صورت‌های مالی + **جریان وجوه** | ✅ + PDF QuestPDF |
| بکاپ پیشرفته/زمان‌بندی | ✅ `ScheduledBackup` |
| نقش‌های شرکتی | ✅ `user_company_roles` |

### B4. حلقه‌های ممیزی و FIX (مسیر کیفیت)

| حلقه | چه چیزی | خروجی |
|------|---------|-------|
| **UI/UX Audit** | ممیزی بصری/تعاملی | `UI-UX-AUDIT` + Capture PNG |
| **REQUIRED-ACTIONS** | صداقت ادعاها + P0/P1/P2/P3 باقی | A–F · `uiux-actions-done` |
| **FOLLOWUP** | CS1998، چک‌لیست صادقانه، هم‌ترازی جدول‌ها | R1–R6 · `uiux-followup-done` |
| **RENDER-FIX** | فارسی `:N0`، EmptyState، Approval، هدر، ۱۹ PNG | U11–U20 |
| **PHASE2-REMAINING** | جریان وجوه، نقش، VM سال مالی، بکاپ | U23–U32 |
| **INCOMPLETE / FIX** | U1–U10 + U33–U44 (SSOT، پرچم U40، PageHeader) | `76d54c4` … `465b40b` |
| **پذیرش زنده U9/U32** | UIA + اسکرین‌شات: جستجو، حذف، بازگشایی، نقش، جریان وجوه | `U9-CLEAN-RESULTS` همه PASS |
| **LEFTOVER / DONE-CHECK** | U45–U54 (PageHeader ۱۹ فایل، بهداشت لاگ، فرمت، هم‌ترازی) | `57df8fd` … `ab04e10` |
| **آرشیو** | انتقال همه گزارش‌های اقدامات | `docs/archive/actions/` · `ff85aeb` |

**قاعده ثابت هر حلقه:**  
خواندن گزارش بازبین → اجرا → معیار → **یک کامیت `U<n>: …`** → ✅ + sha → گزارش نتیجه.

### B5. نقش‌ها و مجوز

| نقش | دسترسی UI (نمونه) |
|------|-------------------|
| SYSTEM_ADMIN / COMPANY_MANAGER | همه آیتم‌ها + بازگشایی سال + تغییر الگو |
| ACCOUNTANT / ENTRY_USER | ثبت سند، تأیید، موجودی؛ بدون تنظیمات/شرکت/بکاپ |
| VIEWER | فقط مشاهده: پیشخوان، اسناد، گزارش‌ها، راهنما |

(مجوز نهایی در Application/Domain؛ UI فقط فیلتر ناوبری.)

### B6. مسیر اجرایی روزمره توسعه

```powershell
# محیط (K1)
$env:ProgramFiles='C:\Program Files'
${env:ProgramFiles(x86)}='C:\Program Files (x86)'
$env:ProgramW6432='C:\Program Files'
$env:MSBUILDDISABLENODEREUSE='1'

# بیلد — همیشه VS MSBuild (نه dotnet CLI خراب NuGet)
& "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe" RadOne.sln /t:Build /p:Configuration=Debug

# تست
vstest.console tests\...\RadOne.Domain.Tests.dll /TestAdapterPath:...\xunit.runner.visualstudio\2.8.2\build\net462
vstest.console tests\...\RadOne.Integration.Tests.dll /TestAdapterPath:...

# بسته
powershell -File scripts\publish.ps1
```

**ورود پیش‌فرض:** `admin` / `RadOne@1405`  
**DB محلی:** `radone` · کاربر `radone` / `radone_dev_1405`

### B7. وضعیت فعلی در یک خط

> **فاز ۱+۲ کامل و پذیرش زنده PASS · حلقه‌های FIX تا U54 بسته · اسناد اقدامات آرشیو شد · باقی: U34/U48/U52/U53 اختیاری/کاربری · فاز ۳ (Web) شروع نشده.**

---

## بخش C — ریسک‌های شناخته‌شده و تصمیم‌ها

| ریسک/تصمیم | وضعیت |
|-------------|-------|
| NuGet CLI با `dotnet` خراب | از MSBuild VS استفاده می‌شود |
| PowerShow UTF-8 فارسی | نوشتن با `UTF8Encoding(false)` / ابزار Write |
| ارقام PDF لاتین | مستند «مجاز» (U36/U51) |
| StringFormat=N0 در XAML | ~۹ بایندینگ مجاز/باز (U52 اختیاری) |
| تشخیص موفقیت بازگشایی | با پرچم VM حل شد (U40) |
| UIA/MessageBox | اسکرین‌شات مرجع پذیرش |
| تم تاریک | U10 خارج دامنه |

---

*گزارش توصیفی چارچوب و مسیر — مرجع رفتاری همچنان `ARCHITECTURE`/`SCREENS`/`ACCEPTANCE` است.*
