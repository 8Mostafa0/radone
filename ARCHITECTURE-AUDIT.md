# RadOne — Independent Architecture Audit

**Date:** 2026-11-27  
**Scope:** Source-only inspection of solution, DI, Domain/Application/Infrastructure/App boundaries, database access, permissions, scalability readiness.  
**Method:** Static reading of `.csproj`, service registration, DbContext, services, ViewModels, Views, connection config, migrations.  
**Constraints honored:** No source/schema/config/migration/test/doc edits (except this deliverable). No commits. Prior reports/tests treated as claims to verify, not proof.

---

## 1. Executive Summary

| Area | Verdict |
|------|---------|
| Layered solution shape | **Mostly correct** — Domain has zero EF/WPF package refs; Application only references Domain; Infrastructure implements Application interfaces. |
| Domain purity | **Verified good** — no `Microsoft.EntityFrameworkCore`, `System.Windows`, Npgsql, or QuestPDF usages under `src/RadOne.Domain`. |
| Application layer | **Thin by design** — only `Abstractions/IServices.cs` + DTOs; no use-case/orchestration types; **no authorization enforcement in Application**. |
| Infrastructure | **Contains business orchestration** (voucher create/post, FY reopen, auto-vouchers) — acceptable for current stage but **not a pure infra layer**. |
| WPF ↔ DI | **Partial** — some VMs take interfaces; many Views use **static service locator** `App.Get<T>()`; App directly references Infrastructure + EF. |
| Company isolation | **Partial** — list/search mostly filter `CompanyId`; **by-id mutations often do not**; **no EF global query filter**. |
| Authorization | **Critical gap** — `PermissionService.CanAsync` **always returns `true`**; not called from App/Infrastructure mutation paths. |
| Concurrency (numbering) | **Good pattern** — `pg_advisory_xact_lock` + transaction in `VoucherNumberAllocator`. |
| DB bootstrap | **Risky** — `EnsureCreated()` at startup instead of `Migrate()`; migrations exist but are not applied by App path. |
| Secrets | **High** — connection strings with passwords **tracked in git** (`config/connection.json`, `src/.../connection.json`). |
| Empty/misplaced projects | **`RadOne.Reports` has no non-obj source files** but is referenced by App. |

**Bottom line:** Suitable for continued **single-machine desktop** work with care. **Not ready** for multi-client central server or Web API without addressing permissions, company-scoped by-id operations, DI/lifetime hygiene, and secret handling.

---

## 2. Architecture Dependency Diagram

```text
                    ┌─────────────────────────────┐
                    │  RadOne.App (WPF)           │
                    │  Views / ViewModels /       │
                    │  SessionContext / SafeLoad  │
                    │  static App.Get<T>()        │
                    └───────────┬─────────────────┘
                                │ ProjectReference
          ┌─────────────────────┼─────────────────────┐
          ▼                     ▼                     ▼
┌──────────────────┐  ┌──────────────────┐  ┌──────────────────┐
│ RadOne.          │  │ RadOne.          │  │ RadOne.          │
│ Application      │  │ Infrastructure   │  │ Reports          │
│ (DTO + IServices)│◄─┤ EF + Services +  │  │ (no .cs outside  │
│ → Domain only    │  │ QuestPDF + PG    │  │  obj/bin — empty)│
└────────┬─────────┘  └────────┬─────────┘  └────────┬─────────┘
         │                     │                     │
         ▼                     ▼                     ▼
┌──────────────────┐  ┌──────────────────┐  ┌──────────────────┐
│ RadOne.Domain    │  │ PostgreSQL       │  │ (Domain only)    │
│ pure (no EF/WPF) │  │ connection.json  │  │                  │
└──────────────────┘  └──────────────────┘  └──────────────────┘

Tests:
  Domain.Tests        → Domain
  Integration.Tests   → Infrastructure (+ EF, Npgsql)
  tools/DbTool        → Infrastructure (design-time)
```

**Dependency direction (actual):**

```text
App → Application → Domain
App → Infrastructure → Application, Domain
App → Reports → Domain          (Reports appears empty)
Infrastructure → Domain (via Application interfaces implemented in Infra)
```

**Violations / smells vs clean architecture:**

| # | Observation | Evidence |
|---|-------------|----------|
| V1 | App **directly uses EF** (`RadOneDbContext`, `DbContextFactory`, `EnsureCreated`) | `App.xaml.cs:2,32–36,71`; `LoginWindow.xaml.cs:2,33`; `MainWindow.xaml.cs:5,10` |
| V2 | App **service locator** `App.Get<T>()` in navigation and Views | `App.xaml.cs:20`; `MainWindow.xaml.cs:249–286`; `FiscalYearsView.xaml.cs:199,227`; `FirstRunWizard.xaml.cs:221–222` |
| V3 | **Application has no service implementations** — all use-cases live in Infrastructure | `src/RadOne.Application` only `Abstractions` + `DTOs` (verified: no non-obj `.cs` under Application besides those) |
| V4 | **Reports project empty** but still referenced | `App.csproj` → `RadOne.Reports`; no `*.cs` outside `bin|obj` under `src/RadOne.Reports` |
| V5 | Error translation lives in App but depends on **EF + Npgsql types** | `ErrorTranslator.cs:2,43` |

**Not a circular dependency** between projects (graph is acyclic). No CS-level cycle found.

---

## 3. Findings — Verified Issues

### F1 — Critical — Authorization is a stub (always allow)

| Field | Value |
|-------|--------|
| **Severity** | **Critical** |
| **File** | `src/RadOne.Infrastructure/Services/ImportAndPermissionServices.cs` |
| **Type/Method** | `PermissionService.CanAsync` / `PermissionsForAsync` |
| **Lines** | 221–231 |
| **Observed** | `CanAsync` returns `Task.FromResult(true)` always. `PermissionsForAsync` always returns SYSTEM_ADMIN set. Comment admits “M7 ساده… system admin کامل”. |
| **Why it matters** | Interface `IPermissionService` exists (`IServices.cs:122–126`) but **no callers** in App or Infrastructure mutation paths (grep: zero `CanAsync(` call sites). Role hiding in `MainWindow.ApplyRoleFilter` is **UI-only**. Multi-user / multi-role deployments get **no server-side authorization**. |
| **Fix** | Enforce permissions inside Infrastructure services (Post/Unpost/Delete/Reopen/Backup/Numbering) using real `user_company_roles`; wire `CanAsync` to DB; call from every sensitive operation. |
| **Arch change?** | **Yes for Web/API** — need request principal + policy layer; desktop can start with in-service checks. |

### F2 — High — By-id voucher operations ignore company scope

| Field | Value |
|-------|--------|
| **Severity** | **High** |
| **File** | `src/RadOne.Infrastructure/Services/VoucherService.cs` |
| **Methods** | `GetAsync` (79–83), `PostAsync` (129–140), `UnpostAsync` (142–154), `DeleteAsync` (156+) |
| **Observed** | Load/update by `v.Id` only — **no `CompanyId` check**. `SearchAsync` filters company (88); create validates FY company (31–32). Cross-company IDOR-style access is possible if any caller passes a foreign id. |
| **Why** | Company isolation claimed at Application/DB design; **not enforced on mutations by id**. |
| **Fix** | Require `companyId` on all by-id APIs or filter `v.CompanyId == expected`; add integration tests for cross-company Post/Delete. |
| **Arch change?** | Medium — API surface change if you add companyId parameters. |

### F3 — High — No EF global company filter; isolation is per-query convention only

| Field | Value |
|-------|--------|
| **Severity** | **High** (risk for future modules) |
| **File** | `src/RadOne.Infrastructure/Data/RadOneDbContext.cs` |
| **Lines** | 32–48 |
| **Observed** | `OnModelCreating` sets partial unique indexes only. **No `HasQueryFilter`**, no ambient company context on DbContext. Isolation depends on every service remembering `.Where(CompanyId == …)`. |
| **Why** | New services will silently omit filters (already uneven: Get/Post by id). |
| **Fix** | Introduce `ICompanyContext` + global query filter on company-owned entities, **or** mandatory repository methods that inject scope; code-review checklist. |
| **Arch change?** | Yes if global filter — must carefully allow cross-company admin ops (users, global audit). |

### F4 — High — Secrets committed to repository

| Field | Value |
|-------|--------|
| **Severity** | **High** |
| **Files** | `config/connection.json` (tracked); `src/RadOne.Infrastructure/connection.json` (tracked) |
| **Observed** | Contains `Password=radone_dev_1405` (and test DB). `git ls-files` confirms both tracked. |
| **Why** | Credential leak in history; any clone gets DB password. |
| **Fix** | Move to user-local config / env `RADONE_CONNECTION` (already supported by `ConnectionStringProvider`); remove from git; rotate passwords; add `connection.json` to `.gitignore`. |
| **Arch change?** | No — config packaging only. |

### F5 — High — App uses `EnsureCreated()` instead of migrations

| Field | Value |
|-------|--------|
| **Severity** | **High** |
| **File** | `src/RadOne.App/App.xaml.cs` |
| **Lines** | 67–80 |
| **Observed** | `db.Database.EnsureCreated()` on startup. Migrations exist under `Infrastructure/Migrations` (InitialCreate, AddApprovalInventory, AddUserCompanyRoles) but **App path does not call `Migrate()`**. |
| **Why** | `EnsureCreated` **does not evolve** an existing database when the model changes; upgrades on machines that already created schema will **not** get new tables/columns from migrations. DbTool/migrate path may diverge from App path. |
| **Fix** | Single bootstrap: `db.Database.Migrate()` (or documented DbTool-only migrate); remove EnsureCreated from production path. |
| **Arch change?** | No — operational correctness. |

### F6 — Medium — DbContext registered Transient while services are Scoped

| Field | Value |
|-------|--------|
| **Severity** | **Medium** |
| **File** | `App.xaml.cs:32–36` (`ServiceLifetime.Transient` for `RadOneDbContext`); `ServiceCollectionExtensions.cs:12–32` (all services `Scoped`) |
| **Observed** | Non-default lifetime mix. Each Scoped service instance gets its **own** DbContext instance. `VoucherService` and `VoucherNumberAllocator` are separate Scoped types → **different contexts** (allocator owns the transaction; service reads after commit — works but fragile). Resolving Scoped from root provider is allowed only because `ValidateScopes` is not enabled. |
| **Why** | Harder to reason about transactions/unit-of-work; accidental double-save or detached entity issues; incompatible with typical Web API hosting later. |
| **Fix** | Register DbContext **Scoped**; create explicit scopes per UI operation (`CreateScope`); enable scope validation in Development. |
| **Arch change?** | Small code change; important before Web API. |

### F7 — Medium — Service locator + View code-behind coupling

| Field | Value |
|-------|--------|
| **Severity** | **Medium** |
| **Files** | `App.xaml.cs:20`; `MainWindow.xaml.cs:249–286`; multiple Views (`FiscalYearsView`, `FirstRunWizard`, …) |
| **Observed** | Navigation resolves views via `App.Get<Views.X>()`. Views call `App.Get<IService>()` instead of constructor injection. Largest code-behinds: `FirstRunWizard` 254 lines, `FiscalYearsView` 226, `ReportsView` 205. |
| **Why** | Hidden dependencies; harder unit testing; incomplete MVVM migration (several VMs exist, many screens still code-behind). |
| **Fix** | Constructor-inject services into Views/VMs; register views with their dependencies; continue migrating code-behind to VMs. |
| **Arch change?** | Incremental, no layer redraw. |

### F8 — Medium — N+1 mapping in voucher search

| Field | Value |
|-------|--------|
| **Severity** | **Medium** (performance) |
| **File** | `VoucherService.cs` |
| **Lines** | 113–124 |
| **Observed** | Page of IDs then `foreach` → `MapAsync(id)` per row (each likely loads voucher + lines). |
| **Why** | Degrades with page size; multi-client later multiplies load. |
| **Fix** | Single projected query with `Include(_lines)` or join. |
| **Arch change?** | No. |

### F9 — Medium — `RadOne.Reports` empty but referenced

| Field | Value |
|-------|--------|
| **Severity** | **Medium** (structure) |
| **Files** | `src/RadOne.Reports/**` (no product `.cs` outside bin/obj); `RadOne.App.csproj` ProjectReference |
| **Observed** | Report logic actually lives in `Infrastructure/Services/ReportService.cs` and `FinancialAndDashboardServices.cs`. Reports project is a dead assembly reference. |
| **Why** | Misleading module boundary; future contributors put code in the wrong place. |
| **Fix** | Either implement Reports there and move report calc, or delete the project and reference. |
| **Arch change?** | Optional cleanup. |

### F10 — Medium — Hardcoded seed admin password

| Field | Value |
|-------|--------|
| **Severity** | **Medium** |
| **File** | `src/RadOne.Infrastructure/Data/DbInitializer.cs` |
| **Line** | 32 |
| **Observed** | `PasswordHasher.Hash("RadOne@1405")` for default admin. |
| **Why** | Known default credential in every fresh install; fine for dev, dangerous if forgotten in production. |
| **Fix** | Force password change on first login; or generate random password printed once; document production hardening. |
| **Arch change?** | No. |

### F11 — Low/Medium — Scheduled backup: infinite loop, root scope, silent company skip

| Field | Value |
|-------|--------|
| **Severity** | **Medium** |
| **File** | `App.xaml.cs` `StartScheduledBackup` (89–118) |
| **Observed** | `while(true)` + `Task.Delay(24h)`; resolves **Scoped** services from root `Services` (no `CreateScope` for the service resolution pattern used at line 99 — actually uses `CreateScope` for session/backup — OK); if `session.Company is null` **continues without backup**; errors only appended to file. |
| **Why** | Unattended backup may never run if no company selected in that session; no host/lifetime management; delay not configurable. |
| **Fix** | Use `IHostedService`/`BackgroundService` or timer with config; backup all companies or last-known company from DB; metrics/alerts. |
| **Arch change?** | Small host abstraction helps Web API later. |

### F12 — Low — App catches all DB failures with MessageBox only

| Field | Value |
|-------|--------|
| **Severity** | **Low/Medium** |
| **File** | `App.xaml.cs:67–80` |
| **Observed** | `catch (Exception)` → MessageBox; app continues to login even if DB is down (login will fail later). |
| **Why** | Degraded UX; no structured logging at startup (Logging only Warning+ console). |
| **Fix** | Fail fast with retry UI or disable login until DB healthy; log via ILogger. |

### F13 — Low — `async void` event handlers without central exception handling per handler

| Field | Value |
|-------|--------|
| **Severity** | **Low** |
| **Files** | Many Views (`FiscalYearsView`, `LoginWindow`, `ImportView`, …) |
| **Observed** | Widespread `async void` click handlers; many wrap `try/catch` + `ErrorTranslator`, but coverage is manual. `SafeLoad` helps Loaded path only. |
| **Why** | Unhandled exceptions in `async void` go to Dispatcher; global handler exists (`SafeLoad.AttachGlobalHandler`) — **mitigating factor**. |
| **Fix** | Prefer `async Task` + Command; keep DispatcherUnhandledException as safety net. |
| **Arch change?** | No. |

### F14 — Low — Reopen session state is in-memory only

| Field | Value |
|-------|--------|
| **Severity** | **Low** (desktop) / **High** (multi-client) |
| **File** | `FiscalYearService.cs` (`_activeReopen` field ~line 18) |
| **Observed** | `BeginReopen`/`EndReopen` use instance field `_activeReopen`. Services are Scoped → state dies with scope; App resolves services in ways that may create new scopes per operation. |
| **Why** | EndReopen after restart/app reload cannot find session; multi-user reopen coordination not shared. |
| **Fix** | Persist reopen session in DB table (or rely purely on FY status machine without memory state). |
| **Arch change?** | Data model addition for multi-client. |

### F15 — Low — Duplicate domain numbering type name

| Field | Value |
|-------|--------|
| **Severity** | **Low** |
| **Files** | `Domain/Services/NumberingService.cs` vs `Infrastructure/Services/NumberingService.cs` |
| **Observed** | Two types same simple name different namespaces; Infrastructure implements `INumberingService`. |
| **Why** | Confusion when reading; not a runtime bug. |
| **Fix** | Rename domain helper (e.g. `NumberingCalculator`). |

---

## 4. Database Architecture Assessment

| Topic | Status | Notes |
|-------|--------|-------|
| DbContext config | OK shape | Single context, assembly config scan, partial unique indexes for Active FY and active numbering rule |
| FKs / uniques | Mostly solid | Company-scoped uniques (account code, party code, product code); FY label unique per company |
| **Company isolation** | **Weak beyond UI** | Query filters per method; **no global filter**; **Post/Get/Delete by id without company** (F2, F3) |
| Fiscal-year constraints | Strong | Partial unique `Status='Active'` per CompanyId; Domain `Activate`/`Close` invariants |
| Transactions | Partial | Numbering+insert in one tx with advisory lock (**good**); other multi-step ops (audit after SaveChanges) not always same tx |
| Concurrency | Good for numbers | `pg_advisory_xact_lock` in `VoucherNumberAllocator` |
| Migrations | Present but bypassed | App uses `EnsureCreated` (F5) |
| Indexes | Partial | Unique filters OK; heavy report queries rely on indexes documented in ARCHITECTURE — not fully re-verified here for every report |
| Query patterns | Mixed | Search uses filter+page; then N+1 map (F8) |

**Isolation verdict:** Enforced **in many list/report queries and create path**, **not uniformly on by-id mutations**, **not as a DB-environment guarantee**. For multi-tenant Web API this is insufficient without redesign (F1–F3).

---

## 5. Future Scalability Assessment

| Scenario | Can current architecture support it? | Blockers |
|----------|--------------------------------------|----------|
| **1. Standalone single Windows PC** | **Yes — current target** | Secrets in repo (F4), EnsureCreated upgrade path (F5), default password (F10) should be fixed before real users |
| **2. Multiple desktop clients → central PG** | **Partial** | Numbering lock OK; **permissions stub (F1)**; **company by-id gaps (F2)**; reopen memory state (F14); SessionContext is per-process — OK if each client has own session |
| **3. Future ASP.NET Core Web API** | **Not without work** | Service locator & WPF SessionContext; App↔EF; DI lifetimes (F6); authn/authz (F1); no HTTP concerns; PdfExporter/WPF assumptions; EnsureCreated |
| **4. Multiple companies isolated data** | **Partial** | Schema has `company_id`; filters exist; **not airtight (F2/F3)**; roles table exists but unused in checks (F1) |
| **5. New modules without breaking accounting** | **Partial** | Domain invariants + tests help; empty Reports project misleads; no module boundary enforcement; Infrastructure god-folder of services grows (~15+ files) |

### Expensive if postponed

1. **Real authorization + principal threading** (F1) — retrofitting checks into every service later is costly; Web API makes it mandatory.  
2. **Company-scoped data access convention / global filter** (F2/F3) — every new entity is another omission risk.  
3. **Move bootstrap from `EnsureCreated` to `Migrate`** (F5) — production DBs created the wrong way are painful to fix.  
4. **Strip secrets from git history** (F4) — rewrite/history scrub gets harder over time.  
5. **Unify DI lifetimes and remove `App.Get`** (F6/F7) — blocks clean Web API host and testability.  
6. **Decide fate of Reports project and Application “use-case” home** (V3/V4) — module map confusion compounds.

---

## 6. Code Quality Notes (non-style)

| Topic | Observation |
|-------|-------------|
| Duplicated business logic | Some report/balance logic in multiple Infrastructure services (`ReportService` vs `FinancialAndDashboardServices` vs `VoucherRelatedServices`) — overlapping balance queries |
| Large classes | Acceptable sizes for services (200–300 lines); Views with 200+ lines code-behind indicate incomplete MVVM |
| Hidden dependencies | `App.Get<T>()`, static `ConnectionStringProvider`, static `PasswordHasher` |
| Exception handling | Generally `ErrorTranslator` + log file; empty `catch {}` in logging/prefs paths (documented); startup swallows all exceptions |
| Validation | Domain invariants strong (balance, dates, state); Application FluentValidation package referenced but **little/no validator types found in Application** (only package ref in csproj) |
| Async | No `.Result`/`.Wait()` found in App grep; `async void` common in WPF (mitigated by global handler) |
| Resource leaks | DbContext Transient + long-lived root-resolved scoped services (F6); backup child processes use env password (F4 related) |
| Hardcoded config | Seed password (F10); connection.json (F4); no other secrets found in source |
| Dead code | `RadOne.Reports` empty (F9); `IPermissionService` unused callers (F1); `FluentValidation` package without visible validators |

---

## 7. What Was Verified vs Not

### Verified (from source)

- Project reference graph and Domain package-free status  
- DI registration list and lifetimes  
- Partial unique indexes in DbContext  
- Advisory lock numbering transaction  
- Permission stub always-true  
- By-id voucher ops without company filter  
- Tracked connection.json with password  
- `EnsureCreated` in App startup  
- Empty Reports project  
- App.Get service locator usage  
- Domain invariants present (Voucher balance, FY transitions, SolarDate)

### Potential risks (not fully proven under load)

- Exact EF connection behavior under Transient+Scoped mix in all call paths  
- Report query index performance  
- Multi-client reopen interleaving  

### Unverified assumptions

- Whether DbTool `Migrate` is the “official” path used by all installs (code shows both worlds)  
- Whether production deployments replace connection.json before ship  

### Not inspected

- Runtime UI behavior / screenshots  
- Full migration SQL correctness beyond structure  
- CI pipeline (none found in this pass)  
- Load/stress tests  
- `pkgs/` vendored NuGet tree maintenance  

---

## 8. Prioritized Remediation Plan

### P0 — Before any multi-user or external delivery

1. **Implement real `PermissionService` + enforce in services** (F1) — at least Post/Unpost/Delete/Reopen/Backup/Numbering.  
2. **Company-scope all by-id voucher (and similar) operations** (F2) + tests.  
3. **Remove secrets from git** (F4) — gitignore, env/config outside repo, rotate `radone_dev_1405`.  
4. **Replace `EnsureCreated` with `Migrate`** (or documented DbTool-only) (F5).

### P1 — Before Web API / central server

5. **DbContext → Scoped**; explicit `CreateScope` per operation; validate scopes (F6).  
6. **Remove App→EF and `App.Get` hotspots**; constructor injection (V1, V7).  
7. **Company ambient context + query filter strategy** (F3) with admin escape hatch.  
8. **Persist reopen workflow state** (F14) or drop in-memory session.  
9. **Decide Application vs Infrastructure home for use-cases** (V3); fix or delete **Reports** project (F9).

### P2 — Quality / maintainability

10. Fix voucher search N+1 (F8).  
11. First-run password policy (F10).  
12. Hosted backup service + config (F11).  
13. Startup logging / fail-fast UX (F12).  
14. Continue MVVM migration of large Views (F7).  
15. Overlap cleanup in report/balance queries.

---

## 9. Deliverable Checklist

| Item | Location |
|------|----------|
| This audit | `ARCHITECTURE-AUDIT.md` (repo root or `docs/` as placed by auditor) |
| Executive summary | §1 |
| Dependency diagram | §2 |
| Verified violations | §3 F1–F15, §2 V1–V5 |
| High-risk scalability issues | §5 + F1–F5 |
| Prioritized remediation | §8 |

**No project files were modified for fixes. No commits were created by this audit.**
