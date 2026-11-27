# گزارش تحویل — تکمیل فاز ۲

**تاریخ:** آبان ۱۴۰۵  
**اجراکننده:** AI  
**مرجع:** `docs/PROJECT-STATUS-SUMMARY.md` (باقی‌مانده‌های فاز ۲)  
**وضعیت کلی:** ⚠️ **فاز ۲: سرویس/صفحه/نقش/بکاپ انجام · MVVM سال مالی تا U23 تکمیل · U18 در U24 · بسته در U25 · جزئیات در `PHASE2-REMAINING-ACTIONS.md`**

---

## ۱. خلاصه نتیجه

| # | اقدام | نتیجه | کامیت |
|---|-------|-------|-------|
| ۱ | **صورت جریان وجوه** (سرویس + صفحه + ناوبری) | ✅ | `4d093df` |
| ۲ | **نقش دقیق از `user_company_roles`** (Entity + Migration + Session + فیلتر ناوبری) | ✅ | `46399d7` |
| ۳ | **مهاجرت `FiscalYearsViewModel`** + **U18 Style هدر مشترک** | ✅ | `283e120` |
| ۴ | **پشتیبان زمان‌بندی‌شده** (هر ۲۴ ساعت، بدون Host) | ✅ | `e8ccbcf` |

---

## ۲. جزئیات

### ۲.۱ صورت جریان وجوه
- **DTO:** `CashFlowLine` / `CashFlowReport` (ورودی/خروجی/خالص)
- **سرویس:** `IReportService.CashFlowAsync` — حساب‌های نقدی (صندوق/بانک/کدهای ۱۱ و ۱۲)
- **صفحه:** `CashFlowView` — دو جدول ورودی/خروجی + جمع خالص با `PersianFormat`
- **منو:** آیتم «جریان وجوه» کنار صورت‌های مالی

### ۲.۲ نقش دقیق‌تر (جایگزین IsSystemAdmin خام)
- **Entity:** `UserCompanyRole` (userId, companyId?, roleCode)
- **Migration:** `AddUserCompanyRoles` اعمال شد + seed نقش `SYSTEM_ADMIN` برای admin
- **ورود:** `AuthService` هنگام login نقش را از `user_company_roles` می‌خواند → `UserSessionDto.RoleCode`
- **Session:** `IsManager` / `IsAccountant` / `RoleCode`
- **ناوبری:** `ApplyRoleFilter` بر اساس نقش واقعی:
  - مدیر: همه آیتم‌ها
  - غیرمدیر: مخفی شرکت/سال/شماره/لاگ/بکاپ/ایمپورت/تنظیمات
  - مشاهده‌گر: مخفی ثبت سند/تأیید/موجودی

### ۲.۳ مهاجرت MVVM + Style هدر
- **`FiscalYearsViewModel`** با `[ObservableProperty]` + `[RelayCommand]` (Reload/Close/Activate/BeginReopen/EndReopen)
- ثبت در DI
- **U18:** `PageHeader` + `PageHeader.Title` در `Controls.xaml` برای Viewهای جدید

### ۲.۴ پشتیبان زمان‌بندی
- `StartScheduledBackup()` در `App.OnStartup` — Task دوره‌ای هر ۲۴ ساعت
- با scope DI → `IBackupService.BackupNowAsync` («خودکار»)
- بدون نیاز به Generic Host (سازگار WPF)

---

## ۳. شواهد کیفیت

```
Build Debug:     exit 0
Domain Tests:    71 / 71  ✅
Integration:     12 / 12  ✅
Smoke:           «ورود — رادوان» ✓
DB:              user_company_roles ساخته + seed SYSTEM_ADMIN
```

---

## ۴. کامیت‌های فاز ۲ (این نوبت)

```
4d093df feat(phase2): cash flow statement service, view, and navigation
46399d7 feat(phase2): role-based permissions from user_company_roles with migration
283e120 feat(phase2): FiscalYearsViewModel migration and shared PageHeader style (U18)
e8ccbcf feat(phase2): scheduled backup task every 24h
```

---

## ۵. وضعیت کلی پروژه پس از این تحویل

| مرحله | وضعیت |
|-------|-------|
| فاز ۱ (M0–M8) | ✅ کامل |
| فاز ۲ — P0/P1/P2 اصلی | ✅ کامل |
| ممیزی UI/UX + FIX (تا U21) | ✅ کامل |
| **فاز ۲ — تکمیلی (این گزارش)** | ✅ **کامل** |
| فاز ۲ باقی‌مانده جزئی | ⬜ چاپ PDF جریان وجوه · سناریوی دستی زنده |
| فاز ۳ (آنلاین/شبکه) | ⬜ شروع نشده |

### باقی‌مانده پیشنهادی بعدی
1. **PDF** برای جریان وجوه (الگوی `PdfExporter`)
2. **اجرای دستی GUI** سناریوهای فاز ۲ (نقش‌ها، جریان وجوه)
3. **شروع فاز ۳:** Web API / دسترسی آنلاین طبق `ARCHITECTURE.md`

---

*گزارش بر اساس `git log` و اجرای تازه build/test/smoke.*
