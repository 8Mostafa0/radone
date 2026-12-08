# گزارش کلی پروسه پروژه رادوان (RadOne)

**تاریخ:** ۲۷ نوامبر ۲۰۲۶ / آبان ۱۴۰۵  
**نام محصول:** رادوان — نرم‌افزار حسابداری چندشرکتی فارسی/شمسی  
**پشته:** C# · WPF (MVVM) · PostgreSQL · .NET 9  
**وضعیت:** فاز ۱ + فاز ۲ + حلقه‌های ممیزی UI/UX تا U54

---

## ۱. چرخه کلی کار

```mermaid
flowchart LR
  A[طراحی] --> B[فاز ۱ M0–M8]
  B --> C[فاز ۲ قابلیت‌ها]
  C --> D[ممیزی UI/UX]
  D --> E[حلقه‌های FIX U…]
  E --> F[پذیرش زنده + بسته]
  F --> G[بازبینی/گزارش‌های leftover]
  G --> H[آرشیو اقدامات]
```

### ۱.۱ طراحی (پیش از کد)
پنج سند مرجع: `DESIGN.md` · `ARCHITECTURE.md` · `DATABASE.md` · `SCREENS.md` · `ROADMAP.md`  
(همه **در `docs/` باقی می‌مانند** — اسناد دائمی محصول.)

### ۱.۲ فاز ۱ (M0–M8)
- راه‌اندازی solution (۸ پروژه)، Domain خالص، Infrastructure/EF، WPF shell  
- اسناد (سند/سال مالی/شماره‌گذاری)، گزارش‌ها، ممیزی، بکاپ، ایمپورت، پذیرش، بسته Release  
- **تست پایه:** Domain + Integration

### ۱.۳ فاز ۲
- صورت جریان وجوه + PDF · نقش‌ها (`user_company_roles`) · سال مالی→VM · بکاپ زمان‌بندی‌شده  
- **تست:** CashFlow + Role + Acceptance → **۷۱ + ۱۵**

### ۱.۴ ممیزی و حلقه‌های FIX (پروسه اصلی اقدامات)
چندین دور بازبینی مستقل با گزارش‌های `REQUIRED` → `FOLLOWUP` → `RENDER` → `PHASE2` → `INCOMPLETE` → `LEFTOVER` → `DONE-CHECK`:

| حلقه | دامنه | نمونه U |
|------|-------|---------|
| REQUIRED-ACTIONS | صداقت سند + P0/P1/P2/P3 باقی | A–F |
| FOLLOWUP | CS1998، چک‌لیست، R6 | R1–R6 |
| RENDER-FIX | فارسی‌سازی، Capture-Ui، EmptyState، هدر | U11–U20 |
| PHASE2-REMAINING | جریان وجوه، نقش، VM، بکاپ | U23–U32 |
| INCOMPLETE | U1–U10 قدیمی + U33–U37 | U1–U10, U33–U37 |
| U9/U32 پذیرش زنده | GUI از طریق UIA + اسکرین‌شات | U9, U32, U38–U44 |
| LEFTOVER / DONE-CHECK | تکمیل نیمه‌کاره‌ها | U45–U54 |

**قاعده ثابت هر حلقه:** خواندن گزارش → اجرا → معیار → **یک کامیت با پیام `U…`** → ✅ + sha → گزارش نتیجه.

### ۱.۵ پذیرش زنده (U9/U32)
- اسکریپت‌های UIA: `scripts/Accept-U9-*.ps1`  
- شواهد: `artifacts/u9-u32-accept/` (با بنر بازنشسته برای لاگ‌های قدیمی)  
- **SSOT:** `docs/archive/actions/U9-CLEAN-RESULTS.md` — همه سناریوها PASS  
- باگ‌های یافته و رفع‌شده: `CanDeleteDraft` · `AllowsVoucherEntry` OneWay · پرچم U40 · تاریخ seed محلی

### ۱.۶ آرشیو (این چرخه)
همه **گزارش‌های اقدامات** (ACTIONS / INCOMPLETE / LEFTOVER / RESULT / …) به  
**`docs/archive/actions/`** منتقل شدند.  
در `docs/` فقط اسناد دائمی + دو گزارش وضعیت باقی می‌ماند.

---

## ۲. کیفیت (آخرین اجرای ثبت‌شده)

```
Build (MSBuild):   exit 0 · 0 warnings
Domain:            71 / 71
Integration:       15 / 15
PageHeader:        19 View
تست پذیرش زنده:    8.12–8.17, 8.23 PASS (U9-CLEAN-RESULTS)
بسته Release:      RadOne.exe + zip · 27 Nov 2026
git:               ~115+ commit · یک‌جا روی main
```

---

## ۳. معماری در یک نگاه

| لایه | پروژه | نقش |
|------|-------|-----|
| Domain | `RadOne.Domain` | موجودیت‌ها، SolarDate، workflows — بدون EF/WPF |
| Application | `RadOne.Application` | DTO + interface |
| Infrastructure | `RadOne.Infrastructure` | EF/PostgreSQL، سرویس‌ها، PdfExporter، seed |
| App | `RadOne.App` | WPF MVVM، Themes، PersianFormat، SafeLoad |
| Tests | Domain + Integration | 71 + 15 |

**قواعد UI:** resource-first · `PersianFormat`/`PersianEnum`/`ErrorTranslator` · `PageHeader` · نقش از `user_company_roles`.

---

## ۴. درس‌های پروسه (خلاصه)

1. **گزارش‌بازبینی + کامیت شماره‌دار** چرخه را ردیابی‌پذیر کرد؛ خطر: انباشت سند کهنه → نیاز به leftover/done-check و در نهایت **آرشیو**.  
2. **پذیرش زنده با UIA** باگ‌های واقعی UI را گرفت (binding، دکمه غیرفعال) که تست واحد نمی‌گرفت.  
3. **SSOT** (یک فایل نتیجه) از تعارض لاگ‌های قدیمی/جدید جلوگیری کرد.  
4. Domain تست‌خور و خالی ماند؛ تغییر رفتار مالی همیشه با تست Integration.

---

*این سند چکیده پروسه است — تاریخچه کامل اقدامات در `docs/archive/actions/`.*
