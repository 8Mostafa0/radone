# گزارش نتیجه — پذیرش زنده U9 / U32

**تاریخ:** ۲۷ نوامبر ۲۰۲۶ / آبان ۱۴۰۵  
**اجراکننده:** AI (UIA + اسکرین‌شات زنده روی `RadOne.exe` Debug)  
**مرجع:** `docs/INCOMPLETE-ACTIONS.md` (U9) · `docs/PHASE2-REMAINING-ACTIONS.md` (U32)  
**منبع واحد حقیقت (U43):** `artifacts/u9-u32-accept/clean-results.md`  
**کامیت‌ها:** `658380a` (فیکس کد) · `ef2723d` (U40 پرچم صریح) · بستن U9 با لاگ `closeout`

---

## ۱. خلاصه نتیجه

| شماره | موضوع | نتیجه | شاهد |
|-------|--------|-------|------|
| **U32** | پذیرش فاز ۲: نقش غیرمدیر + جریان وجوه | ✅ **کامل (زنده)** | `artifacts/u9-u32-accept/` |
| **U9** | جستجو / حذف Draft / میان‌برها / بازگشایی | ✅ **بسته — PASS در `clean-results.md`** | همان پوشه + `u9-816-steps45.png` |

---

## ۲. جدول سناریوها — مرجع = `clean-results.md` (U43)

| ID | سناریو | نتیجه | شاهد |
|----|--------|-------|------|
| ۸.۱۲ | جستجوی نوار بالا (U9) | ✅ **PASS** | `02-global-search.png` |
| ۸.۱۳ | حذف Draft با تأیید (U9) | ✅ **PASS** | `u9-813-dialog.png` — «تایید حذف سند موقت» OK/Cancel (UIA #32770 گاه نادیده می‌گیرد؛ PNG مرجع) |
| ۸.۱۴ | نقش غیرمدیر ناوبری (U32) | ✅ **PASS** | `09-viewer-main.png` — `viewer`/`VIEWER` |
| ۸.۱۶ | چک‌لیست بازگشایی ۵ گام (U9) | ✅ **PASS** | وضعیت «گام ۴–۵ انجام شد — بازگشایی پایان یافت.» · `u9-816-steps45.png` هر ۵ تیک |
| ۸.۱۷ | F1 / راهنما (U9) | ✅ **PASS** | ناوبری راهنما ۹ موضوع · KeyBinding F1 در XAML (SendKeys در UIA نامعتبر — مستند) |
| ۸.۲۳ | جریان وجوه (U32) | ✅ **PASS** | `07-cash-flow.png` · `08-cash-flow-run.png` |
| ۸.۲۳b | جریان وجوه با VIEWER (U32) | ✅ **PASS** | `10-viewer-cash-flow.png` |

---

## ۳. باگ‌های یافته و اصلاح‌شده

| # | مشکل | اصلاح | کامیت |
|---|-------|-------|-------|
| ۱ | `DeleteDraftBtn` هاردکد `IsEnabled=False` | `Binding CanDeleteDraft` | `658380a` |
| ۲ | `AllowsVoucherEntry` TwoWay روی anonymous | `Mode=OneWay` | `658380a` |
| ۳ | تشخیص موفقیت بازگشایی با `Contains` | پرچم `LastBegin/EndReopenSucceeded` (U40) | `ef2723d` |
| ۴ | داده محلی `14041230` نامعتبر | اصلاح DB محلی · **ریشه رسمی ندارد** (U44) | docs — محیط تست |

---

## ۴. شواهد کیفیت

```
Build:        exit 0
Domain:       71 / 71  ✅
Integration:  15 / 15  ✅
SSOT:         artifacts/u9-u32-accept/clean-results.md
Scripts:      scripts/Accept-U9-Closeout.ps1 (+ Accept-U9-*.ps1)
```

---

## ۵. وضعیت نهایی

| مورد | وضعیت |
|------|-------|
| **U32** | ✅ **بسته** |
| **U9** | ✅ **بسته** — ۸.۱۲/۸.۱۳/۸.۱۶/۸.۱۷ PASS در `clean-results.md` |
| **U40** | ✅ `ef2723d` — پرچم صریح |
| **U43** | ✅ — `clean-results.md` = منبع واحد |
| **U44** | ✅ — `rg 14041230 src tests scripts` = 0 · فقط DB محلی |
| باقی‌مانده | U34 اختیاری · U38–U42 سند/پولیش · U10 خارج دامنه |

---

## ۶. محدودیت‌های اتوماسیون (نه باگ محصول)

- UIA گاه `#32770` MessageBox را نمی‌بیند → اسکرین‌شات مرجع ۸.۱۳.
- `SendKeys {F1}` بدون foreground قابل اتکا نیست → راهنما با ناوبری + KeyBinding تأیید شد.

---

*گزارش بر اساس `clean-results.md` (U43)، اسکرین‌شات‌ها و `git log`.*
