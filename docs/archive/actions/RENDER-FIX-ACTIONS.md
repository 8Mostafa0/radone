# رادوان — گزارش اقدامات لازم (رفع مشکلات و کمبودهای گزارش رندر)

تاریخ: آبان ۱۴۰۵ / نوامبر ۲۰۲۶  
وضعیت این سند: **فقط دستورالعمل اجرا** — توسط بازبینِ `RENDER-AUDIT-RESULT-REPORT.md` آماده شده  
مرجع بازبینی: `docs/RENDER-AUDIT-RESULT-REPORT.md` · `docs/UI-UX-RENDER-AUDIT.md` · بررسی کد · `git log` · `dotnet test`  
پیش‌نیازها: `docs/INCOMPLETE-ACTIONS.md` (U1–U10) · `docs/FOLLOWUP-ACTIONS.md` · `docs/REQUIRED-ACTIONS.md`

---

## ۰. نقش‌ها، شماره‌گذاری و کامیت

| نقش | وظیفه |
|-----|--------|
| **گزارش‌دهنده / بازبین** | فقط این سند را می‌سازد · **اجرا نمی‌کند** · **کامیت نمی‌زند** |
| **اجراکننده** | هر بند را با شماره **`U…`** اجرا می‌کند → معیار → **یک کامیت با پیام همان شماره** → ✅ + `sha` در همین سند |

### ۰.۱ ادامه شماره‌گذاری (از `INCOMPLETE-ACTIONS.md`)

شماره‌های **U1–U10** قبلاً تعریف شده‌اند و **باز/استفاده‌شده** محسوب می‌شوند.  
**از این گزارش شماره‌ها از U11 ادامه می‌یابند** و دوباره استفاده نمی‌شوند.

| محدوده | مرجع |
|--------|------|
| U1–U10 | `INCOMPLETE-ACTIONS.md` (بسیاری هنوز ⬜ — دست نزدن به شماره‌ها) |
| **U11 به بعد** | همین سند |

> اگر ردیفی از U1–U10 قبلاً کامل شده، فقط در همان سند قبلی ✅ شود؛ **شماره جدید برای کارِ همان U نگیرید.**

### ۰.۲ قاعده کامیت (الزامی)

```powershell
git add <فقط فایل‌های همان U>
git commit -m "U<n>: <خلاصه>"
git status
```

1. **یک U = یک کامیت** (مگر اتمیک).  
2. تغییر سند‌ها در همان کامیت یا `docs: U<n> …` بلافاصله بعد.  
3. بدون `add -A` کور؛ بدون `amend`/`force` روی main.  
4. پیش از commit: **بیلد بدون خطا** (+ تست در صورت تغییر Domain/App معنادار).  
5. شکست → commit نزن (یا فقط `wip(ui): U<n> …`).

### ۰.۳ محیط

```powershell
$env:ProgramFiles='C:\Program Files'
${env:ProgramFiles(x86)}='C:\Program Files (x86)'
$env:ProgramW6432='C:\Program Files'
$env:MSBUILDDISABLENODEREUSE='1'
# قبل از rebuild: بستن RadOne.exe باز
```

### ۰.۴ قواعد فنی

1. تغییر عمدتاً `RadOne.App`؛ `Domain` فقط اگر باگ با تست (مثل P0-1).  
2. اعداد/تاریخ UI ← `PersianFormat`؛ خطا ← `ErrorTranslator`.  
3. resource-first در `Themes` برای استایل جدید.  
4. هیچ ادعای «کامل/0 هشدار/100٪ بصری» بدون شاهد تازه.

---

## ۱. چرا این اقدامات لازم‌اند؟ (یافته‌های بازبینی)

| # | مشکل در گزارش/کد | دلیل |
|---|-------------------|------|
| ۱ | P1-2 ادعا کرده جمع گزارش‌ها `PersianFormat.Number` است؛ کد هنوز `:N0` لاتین | نادرستی شواهد + UX مالی |
| ۲ | تیتر «P1 کامل» با خودِ `UI-UX-RENDER-AUDIT` (P1-8/9/10 باز) ناسازگار | صداقت تحویل |
| ۳ | `artifacts/*.zip` قدیمی‌تر از کامیت‌های رندر (SolarDate/مهاجرت) | تحویل بدون P0 |
| ۴ | Capture-Ui / تأیید بصری ۱۹ صفحه انجام نشده | معیار P1-1 خودِ ممیزی |
| ۵ | U1–U10 قبلی همچنان باز (بازگشایی، ACCEPTANCE ۸.۵–۸.۱۸، …) | ادغام با `INCOMPLETE-ACTIONS` |
| ۶ | R7/R8/R23/R24 و Style هدر طبق ممیزی رندر باز‌اند | کمبود UX ثبت‌شده |

**تأییدشده و نیاز به تکرار ندارد (فقط اطلاع):**  
P0 (SolarDate، Transient DbContext، مهاجرت، ErrorTranslator، NumberPreview) · تست Domain 71/71 · Integration 12/12 · تگ `uiux-render-done` · اکثر هدرهای دوستونه · Scroll ناوبری · `PersianEnum` · حذف مسیر کامل بکاپ.

---

## ۲. فهرست اقدامات (به ترتیب اجرا)

---

### U11 — فارسی‌سازی جمع گزارش‌ها (`:N0` → `PersianFormat.Number`)

| | |
|--|--|
| **شماره** | **U11** |
| **چه باید شود** | در `ReportsView.xaml.cs` حدود خطوط `SummaryRight` برای تراز/روزنامه: `r.TotalDebit:N0` و `r.TotalCredit:N0` → `PersianFormat.Number(...)`. بررسی بقیه `:N0` در همین View و در صورت وجود در `FinancialStatementsView`/جاهای خلاصه. |
| **چرا** | بازبینی RENDER-RESULT: ادعای P1-2/P1-5 «انجام» بود ولی کد هنوز لاتین است (`ReportsView.xaml.cs:97,126`). |
| **محل** | `src/RadOne.App/Views/ReportsView.xaml.cs` (و grep `:N0` در `Views/*.cs`) |
| **توضیح** | فقط لایه نمایش؛ DTO/Domain دست نمی‌خورد. |
| **معیار پذیرش** | `rg ':N0' src/RadOne.App/Views` صفر یا فقط استثنای مستند؛ در UI گزارش «جمع بدهکار: ۱٬۲۳۴» با ارقام فارسی |
| **کامیت اجراکننده** | `U11: fix — Persian numbers in report summary lines` |
| **وضعیت** | ✅ انجام‌شده |

---

### U12 — بازساخت بسته Release پس از اصلاحات رندر

| | |
|--|--|
| **شماره** | **U12** |
| **چه باید شود** | بستن اپ → `powershell -File scripts\publish.ps1` → تأیید `RadOne.exe` و ZIP **تازه‌تر از آخرین کامیت محصولی رندر** (حداقل شامل SolarDate + مهاجرت + U11). |
| **چرا** | `RadOne-1.0.0.zip` مورخ ~۱۷ نوامبر است؛ کامیت‌های رندر ۱۹ نوامبر → بسته P0 ندارد. |
| **معیار پذیرش** | `LastWriteTime` exe/zip ≥ تاریخ commit مرتبط؛ در صورت امکان smoke کوتاه Release |
| **کامیت** | `U12: chore — rebuild release package after render fixes` (اگر artifact در مخزن است) |
| **وضعیت** | ✅ انجام‌شده — exe+zip تازه، Release smoke OK |

---

### U13 — اصلاح تیتر/خلاصه گزارش رندر (صداقت P1)

| | |
|--|--|
| **شماره** | **U13** |
| **چه باید شود** | در `RENDER-AUDIT-RESULT-REPORT.md`:<br>• «P1 کامل» → **«P1 عمدتاً انجام؛ باز: P1-2 بخش N0 (پیش از U11)، P1-8، P1-9، P1-10 + تأیید بصری»**<br>• بعد از U11 ردیف N0 را ✅ کن.<br>• در خلاصه، لینک `INCOMPLETE-ACTIONS.md` (U1–U10) و این سند (U11+) بگذار. |
| **چرا** | تیتر با ممیزی خودِ `UI-UX-RENDER-AUDIT` و کد ناسازگار بود. |
| **معیار** | خواندن تیتر + §3–4 با §7–8 و کد، تناقض نداشته باشد |
| **کامیت** | `U13: docs — correct P1 completeness and link incomplete U-items` |
| **وضعیت** | ✅ انجام‌شده |

---

### U14 — تأیید بصری: اجرای مجدد `Capture-Ui.ps1`

| | |
|--|--|
| **شماره** | **U14** |
| **چه باید شود** | اجرای `scripts/Capture-Ui.ps1` روی بیلد جدید؛ مقایسه اسکرین‌شوت‌ها با R5 (هم‌پوشانی هدر)، R19 (اسکرول ناوبری)، رفع `??????`، پیشخوان. ثبت نتیجه در گزارش رندر یا همین سند. |
| **چرا** | معیار P1-1 «۱۹ اسکرین‌شوت» است؛ خودِ گزارش گفته این نوبت با کد+بیلد بوده نه بصری ۱۰۰٪. |
| **پیش‌نیاز** | U12 (ترجیحاً) + بستن اپ باز |
| **معیار** | لاگ `artifacts/ui-audit/capture-log.txt` تازه؛ فهرست PNG به‌روز |
| **کامیت** | `U14: docs — record post-fix UI capture evidence` |
| **وضعیت** | ⬜ باز |

---

### U15 — هم‌پوشانی باقی‌مانده جزئی (R7 / R8)

| | |
|--|--|
| **شماره** | **U15** |
| **چه باید شود** | ۱) `ApprovalView`: جداسازی دکمه «جزئیات JSON» از متن راهنما (DockPanel/Grid). ۲) هدر کارت «سند انتخاب شده» بدون فرگمنت/به‌هم‌ریختگی (R8). |
| **چرا** | خودِ گزارش رندر §8 اعتراف کرده R7/R8 ممکن است باقی باشند؛ P1-9 ناقص است. |
| **معیار پذیرش** | بازبینی XAML + در صورت امکان یک اسکرین‌شوت `c4`/`c9` جدید |
| **کامیت** | `U15: fix — approval JSON button and selected-card header layout` |
| **وضعیت** | ⬜ باز |

---

### U16 — حالت خالی مشترک (P1-8 / R23)

| | |
|--|--|
| **شماره** | **U16** |
| **چه باید شود** | استایل/کامپوننت `EmptyState` در `Themes/Controls.xaml` + استفاده در جدول‌های خالی: اسناد، طرف حساب‌ها، گزارش، موجودی، تأیید، لاگ. |
| **چرا** | در §7 گزارش به‌عنوان باقی‌مانده آمده؛ SCREENS §5. |
| **معیار** | لیست خالی متن فارسی + در صورت امکان دکمه اقدام |
| **کامیت** | `U16: feat — shared EmptyState for empty grids` |
| **وضعیت** | ⬜ باز |

---

### U17 — نمودار صفر پیشخوان (P1-10 / R24)

| | |
|--|--|
| **شماره** | **U17** |
| **چه باید شود** | اگر درآمد/هزینه صفر است: نمایش «داده‌ای ثبت نشده»/«—» به‌جای دو نوار پر رنگی. |
| **چرا** | R24؛ گمراه‌کننده حتی پس از سالم‌شدن SolarDate. |
| **محل** | `DashboardView.xaml(.cs)` — بخش `BarRevenue`/`BarExpense` |
| **معیار** | با داده صفر، نوارهای «پر» نمایش داده نمی‌شوند |
| **کامیت** | `U17: fix — hide full chart bars when dashboard values are zero` |
| **وضعیت** | ⬜ باز |

---

### U18 — استایل واحد هدر صفحه (P2-1)

| | |
|--|--|
| **شماره** | **U18** |
| **چه باید شود** | Style/Template «عنوان + اکشن» در `Controls.xaml` و مهاجرت هدرهای تکرارشده به آن (پیشگیری از R5 در Viewهای جدید). |
| **چرا** | P2 در گزارش «جزئی»؛ Style هدر در باقی‌مانده §7. |
| **معیار** | دست‌کم ۳–۵ View با Style مشترک؛ الگوی دستی کمتر |
| **کامیت** | `U18: style — shared page header style in Controls.xaml` |
| **وضعیت** | ⬜ باز (متوسط/پایین اولویت) |

---

### U19 — ادغام وضعیت با `INCOMPLETE-ACTIONS.md` (U1–U10)

| | |
|--|--|
| **شماره** | **U19** |
| **چه باید شود** | ۱) در `RENDER-AUDIT-RESULT-REPORT` §7 یا پیوست: فهرست U1–U10 که **هنوز باز‌اند** (مخصوصاً U1 چک‌لیست، U2 متن remaining، U3 ACCEPTANCE 8.5–8.18، U4 تناقض R6c، U5 smoke، …). ۲) در صورت انجام هرکدام در این دور، فقط در همان `INCOMPLETE-ACTIONS` ✅ کن. |
| **چرا** | دو سند اقدام موازی‌اند؛ بدون پیوند، اجراکننده Uهای قدیمی را فراموش می‌کند. |
| **معیار** | `rg "U1|U11" docs/RENDER-AUDIT-RESULT-REPORT.md` حداقل یک بخش پیوند |
| **کامیت** | `U19: docs — cross-link incomplete U1-U10 with render result` |
| **وضعیت** | ⬜ باز |

---

### U20 — (در صورت نیاز) P1-4 تکمیلی: تاریخ/شماره‌گذاری لاتین باقی

| | |
|--|--|
| **شماره** | **U20** |
| **چه باید شود** | `rg "yyyy/MM|:N0|ToString\(" src/RadOne.App/Views` و فارسی‌سازی باقی‌مانده (تاریخ‌های ستون سال مالی اگر DTO لاتین می‌دهد، خط اطلاعات شماره‌گذاری، …). |
| **چرا** | P1-4 ممیزی ممکن است ۱۰۰٪ بسته نشده باشد؛ U11 فقط جمع گزارش است. |
| **معیار** | grep نمونه‌های رندر R12–R16 در UI صفر/حداقل |
| **کامیت** | `U20: fix — remaining Persian date/number display gaps` |
| **وضعیت** | ⬜ باز (پس از U11، با بازبینی grep) |

---

## ۳. خارج از دامنه / انجام‌شده (شماره جدید نمی‌گیرند)

| مورد | توضیح |
|------|--------|
| P0-1 … P0-6 رندر | ✅ تأیید شد — **U جدید نمی‌گیرد** |
| U1–U10 | در `INCOMPLETE-ACTIONS` — ادامه همان شماره‌ها |
| تم تاریک (U10) | خارج دامنه |
| بازنویسی کامل Domain/Layer | خارج دامنه |

---

## ۴. ترتیب پیشنهادی اجرا + کامیت

```mermaid
flowchart TD
  A[خواندن این سند + INCOMPLETE-ACTIONS] --> B[U11 N0 گزارش‌ها]
  B --> C[build + test]
  C --> D{Pass؟}
  D -->|خیر| B
  D -->|بله| E["commit U11"]
  E --> F[U12 بازساخت بسته]
  F --> G["commit U12"]
  G --> H[U13 اصلاح تیتر گزارش رندر]
  H --> I["commit U13"]
  I --> J[U14 Capture-Ui]
  J --> K["commit U14"]
  K --> L[U15–U18 UX باقی]
  L --> M[U19 پیوند U1–U10]
  M --> N[U20 در صورت grep باقی]
  N --> O["به‌روزرسانی وضعیت همین سند + docs commit"]
```

| ترتیب | شماره | کامیت |
|-------|-------|-------|
| 1 | U11 | `U11: fix — Persian numbers in report summary lines` |
| 2 | U12 | `U12: chore — rebuild release package after render fixes` |
| 3 | U13 | `U13: docs — correct P1 completeness and link incomplete U-items` |
| 4 | U14 | `U14: docs — record post-fix UI capture evidence` |
| 5 | U15 | `U15: fix — approval JSON button and selected-card header layout` |
| 6 | U16 | `U16: feat — shared EmptyState for empty grids` |
| 7 | U17 | `U17: fix — hide full chart bars when dashboard values are zero` |
| 8 | U18 | `U18: style — shared page header style in Controls.xaml` |
| 9 | U19 | `U19: docs — cross-link incomplete U1-U10 with render result` |
| 10 | U20 | `U20: fix — remaining Persian date/number display gaps` |

**اولویت پیشنهادی:** U11 → U12 → U13 → U14 → U15/U17 → U16 → U19 → U20 → U18  

(U1–U10 قبلی را در `INCOMPLETE-ACTIONS.md` ادامه دهید — مثلاً U1 چک‌لیست بازگشایی همچنان بالا.)

---

## ۵. چک‌لیست پایان (اجراکننده)

- [ ] **U11** + commit  
- [ ] **U12** + commit  
- [ ] **U13** + commit  
- [ ] **U14** + commit  
- [ ] **U15** … **U20** در صورت اولویت/نیاز  
- [ ] وضعیت U1–U10 در `INCOMPLETE-ACTIONS.md` به‌روز (فقط آن‌هایی که واقعاً رفتند)  
- [ ] تست‌ها پس از تغییر کدی: Domain+Integration  
- [ ] `git log` با پیشوند/متن **U\<n\>**  
- [ ] `git status` تمیز (پس از U8 یا تصمیم صریح درباره فایل‌های بیگانه)

---

## ۶. پیام به اجراکننده

> این سند **وظیفهٔ شماست**؛ گزارش‌دهنده فقط بازبینی و سند نوشته.  
> **U11 را اجرا کن → معیار → `git commit` با پیام U11 → ✅ و sha در همین فایل → U12.**  
> شماره‌های قدیمی U1–U10 را از `INCOMPLETE-ACTIONS.md` ادامه دهید؛ در اینجا **از U11 شروع می‌شود.**

---

*پایان گزارش — اقدامات لازم برای رفع مشکلات/کمبودهای بازبینی `RENDER-AUDIT-RESULT-REPORT.md`؛ ادامه شماره‌گذاری از U11.*
