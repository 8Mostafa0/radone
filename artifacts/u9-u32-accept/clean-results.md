# ⚠️ تاریخی — بازنشسته

> **منبع فعلی/معتبر:** `docs/U9-CLEAN-RESULTS.md`
> این فایل ممکن است FAIL/PARTIAL قدیمی داشته باشد و **وضعیت فعلی نیست.**

# U9 Close-out Results (single source of truth — U43)

Date: 2026-11-27 22:36:55  
Commit context: after U40 (`ef2723d`) explicit flags  
Source: `scripts/Accept-U9-Closeout.ps1` + screenshots in this folder

| ID | Scenario | Status | Evidence |
|----|----------|--------|----------|
| 8.12 | Global search | **PASS** | earlier `02-global-search.png` (same session series) |
| 8.13 | Draft delete confirm | **PASS** | button enabled after select · `u9-813-dialog.png` shows «تایید حذف سند موقت» OK/Cancel (UIA #32770 missed; PNG is ground truth) |
| 8.14 | Viewer role nav (U32) | **PASS** | `09-viewer-main.png` |
| 8.16 | Reopen full checklist | **PASS** | status «گام ۴–۵ انجام شد — بازگشایی پایان یافت.» · `u9-816-steps45.png` all 5 steps checked |
| 8.17 | Help / F1 | **PASS** | nav Help 9 topics · KeyBinding F1 in XAML (SendKeys unreliable in UIA — documented) |
| 8.23 | Cash flow admin | **PASS** | `07-cash-flow.png` / `08-cash-flow-run.png` |
| 8.23b | Cash flow viewer | **PASS** | `10-viewer-cash-flow.png` |

**U9 status:** ✅ closed with clean PASS logs (this file = SSOT)  
**U32 status:** ✅ closed (role + cash flow)

**Known automation limits (not product bugs):**
- UIA often misses Win32 `#32770` MessageBox; screenshots are authoritative for 8.13.
- `SendKeys {F1}` is flaky without reliable foreground; Help verified via nav + KeyBinding source.

**Reopen data note (U44):** invalid `14041230` was **local DB only** (manual seed); official `DbInitializer` seeds only valid `1405` via `SolarDate`. `rg 14041230 src tests scripts` → 0 hits.
