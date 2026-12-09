# RadOne — P0 Remediation Plan (Approved, Implementation-Ready)

**Document:** `docs/audits/P0-REMEDIATION-PLAN.md`  
**Date:** 2026-11-27  
**Status:** Planning basis approved for implementation under a **separate** explicit authorization  
**Nature:** Documentation only. No application source, project configuration, dependency versions, DB schema/data, migrations, credentials, Git history, or commits were modified. No finding is marked fixed. Nothing is claimed implemented or tested.

**Evidence labels:** **Verified** = observed in current source · **Recommendation / Approved design** = planning decision · **Assumption** = must be confirmed · **Deferred** = out of P0 implementation, residual risk documented · **Requires inspection** = not verified from source in this pass.

---

## 1. Scope and non-goals

### 1.1 In scope (P0)

| Area | Goal |
|------|------|
| F1 Authorization | Real permissions, multi-role union, fail-closed, trusted `ActorContext` |
| F2/F3 Company isolation | Trusted company scope + ownership on every sensitive mutation |
| F4 Secrets | Hygiene **plan** and safe remediation preparation (no rotation/history rewrite in this doc’s execution) |
| F5 Migrations | Classification, operator baseline, single bootstrap; no silent pending-migrate on existing DBs |
| Backup | One scheduler, designated host, distributed lock, SYSTEM_ADMIN-only interactive backup/restore |
| Coverage | Approval, Inventory, Import **must** be in scope before P0 is declared complete (Q7) |

### 1.2 Non-goals

- Implementing any of the above in this task  
- Web API implementation (trust-boundary notes only)  
- Dark theme, PDF digit rendering, MVVM polish, repository-layer rewrite  
- Company-scoped logical backup product  
- Claiming production safety from automated tests alone  

### 1.3 Execution restrictions (this task)

**MUST NOT:** modify application source · project config/deps · DB schema/data · run migrations/init · change/rotate/expose credentials · rewrite Git history · create commits · mark findings fixed · claim implemented/tested.

**MAY modify:** only `docs/audits/P0-REMEDIATION-PLAN.md`.  
Future file changes are **documented in §12**, not performed here.

---

## 2. Verified current implementation findings

### 2.1 Identity and roles

| Finding | Evidence |
|---------|----------|
| Login: username + PBKDF2 → `UserSessionDto` | `AuthService.LoginAsync` in `AuthAndFirstRunServices.cs:23–58` |
| `IsSystemAdmin` from `users` row | same; `Dtos.cs:73–78` |
| Single `RoleCode` string on session DTO | `Dtos.cs:73–78` |
| Role load: if not system admin, **one** row `CompanyId IS NULL`, `OrderByDescending(Id).FirstOrDefault` | `AuthAndFirstRunServices.cs:46–55` |
| **No** company-role load on `SetCompany` | `SessionContext.cs:29–34` |
| Unique index `(UserId, CompanyId, RoleCode)` — **allows multiple RoleCodes per user+company** | `UserCompanyRoleConfiguration.cs:17`; `AddUserCompanyRoles` migration |
| `CompanyId` NULL = global row; PG unique allows multiple NULL-CompanyId rows | configuration comment + PG semantics |
| Seed creates **no** `user_company_roles` rows | `DbInitializer.SeedAsync` |
| **No** runtime assignment API/UI found | repo grep (`UserCompanyRole.Create` / `UserCompanyRoles.Add` outside Domain/config) |
| `PermissionService.CanAsync` **always true**; unused `RolePermissions` dictionary | `ImportAndPermissionServices.cs:200–232` |
| No `CanAsync(` call sites in App/Infrastructure | repo grep |
| UI: `ApplyRoleFilter`, `SessionContext.IsManager` | `MainWindow.xaml.cs`, `SessionContext.cs:42–48` |

### 2.2 Company isolation

| Finding | Evidence |
|---------|----------|
| Many **lists** filter `CompanyId` | Voucher search, accounts/parties/inventory lists, reports |
| Many **by-id mutations** do **not** verify ownership | `VoucherService` Get/Post/Unpost/Delete; `ReconcileService`; `FiscalYearService`; `AccountPartyServices`; `InventoryService`; `ApprovalService`; `VoucherRelatedServices`; import commit; etc. |
| No EF `HasQueryFilter` for company | `RadOneDbContext.OnModelCreating` only partial unique indexes |
| Callers pass `_session.Company.Id` — **not** a security boundary by itself | Views/VMs → service filters |

### 2.3 Backup / restore / scheduler

| Finding | Evidence |
|---------|----------|
| `BackupNowAsync` = **whole DB** `pg_dump` | `BackupService.cs:28–66` |
| `RestoreAsync` = `psql -f` after confirm `"بازیابی"`; **no permission check** | `BackupService.cs:106–149` |
| **Live scheduler:** `App.StartScheduledBackup` `Task.Run` + `while(true)` 24h; **skips if `session.Company is null`** | `App.xaml.cs:85, 89–118` |
| **Unused:** `ScheduledBackupService : BackgroundService` **not registered** | `ScheduledBackupService.cs`; no `AddHostedService` |

### 2.4 Migrations / startup

| Finding | Evidence |
|---------|----------|
| App startup `EnsureCreated()` | `App.xaml.cs:71` |
| LoginWindow second `EnsureCreatedAsync` | `LoginWindow.xaml.cs:29–40` |
| DbTool `init` → EnsureCreated + seed; **no migrate** | `DbInitializer`, `Program.cs` |
| Three migrations with full `Up()` | InitialCreate (11 tables), AddApprovalInventory (5), AddUserCompanyRoles (1) |
| **No** `Migrate()` on ordinary app start | verified |

### 2.5 Secrets

Tracked `config/connection.json` + `src/RadOne.Infrastructure/connection.json` with passwords; `publish.ps1` copies config; seed admin `RadOne@1405`; automation scripts hardcode password. Env `RADONE_CONNECTION` exists in `ConnectionStringProvider`.

---

## 3. Security architecture and trust boundaries

### 3.1 Desktop-process boundary (current product)

```text
┌─────────────────────────────────────────────────────────┐
│  Windows process (RadOne.App)                           │
│  SessionContext holds ActorContext (built by factory)   │
│  UI may hide nav — NOT the security boundary            │
└──────────────────────────┬──────────────────────────────┘
                           │  services receive ActorContext
                           │  + ownership checks vs Actor.CompanyId
┌──────────────────────────▼──────────────────────────────┐
│  PostgreSQL  (users.IsSystemAdmin, user_company_roles)  │
└─────────────────────────────────────────────────────────┘
```

**What this boundary does:** reduces confused-deputy bugs inside the app; enforces role/membership/ownership in services.

**What it does NOT do (documented limitation):**  
It is **not** protection against a user or attacker who **controls the machine**, **DB credentials**, or can **edit the database** (e.g. set `users.IsSystemAdmin = true`). Local desktop = single-user OS trust model.

### 3.2 Future Web API boundary (consideration only — not P0 implementation)

- Identity from TLS + server session/JWT; roles loaded server-side.  
- `CompanyId` from server claim, not client body (or body must match claim).  
- Same `ActorContextFactory` pattern; short-TTL role cache + invalidation.  
- Out of scope for implementation in this plan.

### 3.3 SYSTEM_ADMIN — single authoritative source (Approved)

| Rule | Detail |
|------|--------|
| **Only** `users.IsSystemAdmin = true` grants system-wide `*` | Loaded from DB user record into `ActorContext.IsSystemAdmin` |
| `ActorContext.IsSystemAdmin` origin | **DB-backed user row only** — never ViewModel, DTO, request body, or role string |
| Role row `SYSTEM_ADMIN` (any CompanyId) | **Must not grant `*`**. Prefer **reject** as invalid configuration on assign; if found in data, **ignore for system privileges** (fail closed for `*`) |
| Company-scoped roles | Only **company-scoped** permission codes (no system-wide admin) |
| Company management | Explicit scoped codes (`COMPANY_MANAGE`, `FY_MANAGE`, …), not “admin by role name” |
| DB backup/restore, cross-company admin workflows | **Only** verified `users.IsSystemAdmin = true` |

**Approved tests (§13):** (1) company-scoped SYSTEM_ADMIN role cannot grant global privileges; (2) forged role string cannot grant system admin; (3) only `users.IsSystemAdmin = true` grants system-wide admin.

---

## 4. Multi-role and ActorContext design

### 4.1 Multi-role (Approved)

Keep multi-role support (schema already allows it).

| Rule | Behavior |
|------|----------|
| Load | **All** global rows (`CompanyId IS NULL`) **and** all rows for selected `CompanyId` |
| Combine | **Union** of explicitly defined permission codes |
| Global vs company | Company roles **never silently replace** global roles; both apply |
| Union semantics | **Any applicable role can grant** a permission — **not** deny-overrides |
| Unknown `RoleCode` | Grants **nothing** |
| Unknown permission code in matrix lookup | Grants **nothing** (fail closed) |
| No roles at all (and not system admin) | **No operational permissions** (Q1 fail-closed) |
| Authorization source | Combined permission set on `ActorContext` — **not** a single `RoleCode` |
| Compatibility `RoleCode` | Optional field for existing UI (`SessionContext.IsManager` etc.) — **not authoritative**; must not drive service authz |

### 4.2 ActorContext (Approved)

```csharp
// Application — proposed shape (not implemented in this task)
public sealed record ActorContext(
    long UserId,
    bool IsSystemAdmin,              // ONLY from users.IsSystemAdmin
    long? CompanyId,                 // null = no active company
    IReadOnlyList<string> RoleCodes, // loaded from DB; not trusted from callers
    IReadOnlySet<string> Permissions,// union of known role permissions
    DateTimeOffset BuiltAtUtc);
```

| Rule | Detail |
|------|--------|
| `CompanyId == null` | No active company; **company-owned ops denied** |
| Company-owned ops | Require non-null `CompanyId` + ownership match |
| Caller-supplied company IDs | **Never** trusted; cross-check vs `Actor.CompanyId` or ignore and use Actor |
| Factory | **Only** `ActorContextFactory` (or `AuthService` + post-select step) loads roles/`IsSystemAdmin` from DB |
| `SessionContext` | May **hold** ActorContext; **must not construct** authority fields (`IsSystemAdmin`, role union, permissions) |
| Company selection | **Must rebuild** ActorContext (new company roles) |
| Freshness on sensitive mutations | Prefer **reload authorization data at service entry** for P0 desktop (no long-lived stale grant) |
| Unknown roles/permissions | Deny |
| `ChangeNumberingRequest.ActorIsManager` | **Not** used for authz; derive from ActorContext only |

### 4.3 Role assignment interim (Q2 — Approved)

**SQL runbook only initially; UI deferred.** Not a long-term authz management solution.

**Design (runbook — not executed in this task):**

```text
Prechecks:
  - Backup DB
  - Target user exists and IsActive
  - Target company exists (or CompanyId NULL for global — discouraged for non-admin)
  - RoleCode ∈ allowed set: COMPANY_MANAGER | ACCOUNTANT | ENTRY_USER | VIEWER
      — NOT SYSTEM_ADMIN (never insert SYSTEM_ADMIN via this runbook)
  - No duplicate (UserId, CompanyId, RoleCode)
  - Operator is documented admin; change ticket/id recorded

Procedure (parameterized SQL — example shape only):
  INSERT INTO user_company_roles ("UserId","CompanyId","RoleCode","CreatedAt")
  VALUES (@userId, @companyIdOrNull, @roleCode, now())
  ON CONFLICT DO NOTHING;  -- or unique violation → abort

Postchecks:
  - SELECT row back; RoleCode matches
  - users.IsSystemAdmin unchanged (false for non-admin subjects)
  - Optional: login as subject in new session → verify effective nav/ops

Audit:
  - INSERT audit_logs EventCode='PERMISSION_CHANGE'
    EntityType='UserCompanyRole', AfterJson={userId, companyId, roleCode, operator}

Session refresh:
  - Affected user: next login or next SetCompany rebuilds ActorContext
  - Same-process admin UI later: SessionContext.Invalidate + rebuild
  - Sensitive mutations: reload at service entry (P0)

Forbidden:
  - INSERT RoleCode='SYSTEM_ADMIN' for anyone via this runbook
  - UPDATE users.IsSystemAdmin except via separate, audited break-glass procedure
```

### 4.4 Fail-closed without roles (Q1, Q9 — Approved)

- **Fail-closed** for users without applicable roles (and not `IsSystemAdmin`).  
- **No temporary grandfather period** (Q9).  
- Non-admin with zero role rows → no operational permissions; clear Persian error.

---

## 5. Company membership and ownership model

### 5.1 Membership policy (Q4 — Approved: membership-based)

| Rule | Detail |
|------|--------|
| Normal user company list | **Only** companies with explicit membership = row in `user_company_roles` for that user **and** that `CompanyId` (non-null) |
| Global role alone | Does **not** grant membership in every company |
| SYSTEM_ADMIN (`users.IsSystemAdmin`) | Sees **all** companies |
| Company detail/update/deactivate | Independently verify access (membership or system admin) |
| Picker | **Not** a security control — UI convenience only; services re-check |

### 5.2 Data-model limitation (documented — no invented mechanism)

**Verified limitation:** Membership is represented **only** as `user_company_roles` rows with **non-null** `CompanyId`. There is no separate membership table, no “all companies” flag except `users.IsSystemAdmin`, and no assignment UI.

**Minimum safe design (no new invented tables required for P0):**

1. Membership = existence of any `user_company_roles` row with `UserId` and `CompanyId = <target>` (any allowed RoleCode).  
2. SYSTEM_ADMIN bypasses membership for **listing** all companies and for explicit cross-company admin workflows.  
3. Accounting mutations still require **selected** `Actor.CompanyId` + ownership (admin included for normal ops).

**If product later needs “member without a functional role”:** add an explicit membership concept (e.g. row with a dedicated read-only role code, or a real membership table) — **requires design approval; not invented here.**

### 5.3 Ownership

Every company-owned entity in any operation must satisfy:

`entity.CompanyId == Actor.CompanyId` (non-null)

Multi-entity ops: **all** related entities (both vouchers on reconcile; voucher+levels+flow on approval; FY+accounts+parties on import; product+move on inventory; etc.).

### 5.4 SYSTEM_ADMIN normal ops vs cross-company (Approved)

| Op type | Rule |
|---------|------|
| Normal accounting (voucher, FY, reports for a company) | **Still requires** selected active company (`Actor.CompanyId != null`) + ownership |
| Cross-company / system-level | **Explicit only:** company list (all), `USER_ROLE_MANAGE`, `DB_BACKUP`/`DB_RESTORE`, designated backup host duties, optional global audit |
| | Never implicit “any companyId on any voucher call” |

---

## 6. Permission matrix

### 6.1 Codes

| Code | Scope | Purpose |
|------|-------|---------|
| *(none via role name SYSTEM_ADMIN)* | — | Role string `SYSTEM_ADMIN` **does not grant `*`** |
| `users.IsSystemAdmin` | System | Sole source of `*` and DB backup/restore / cross-company admin |
| `COMPANY_CREATE` | System | Create company — **SYSTEM_ADMIN only** (Q11) |
| `COMPANY_MANAGE` | Company | Update/deactivate company metadata within permitted scope |
| `FY_MANAGE` | Company | Create/activate/close FY |
| `FY_REOPEN` | Company | Reopen workflow |
| `NUMBERING_CHANGE` | Company | Change numbering after lock |
| `ACCOUNT_MANAGE` / `PARTY_MANAGE` | Company | Chart/party writes |
| `VOUCHER_CREATE` / `VOUCHER_EDIT` / `VOUCHER_POST` / `VOUCHER_DELETE` | Company | Voucher lifecycle |
| **`VOUCHER_UNPOST`** | Company | Unpost — **distinct from POST** (Q6) |
| `RECONCILE` | Company | Link/unlink |
| `REPORT_VIEW` | Company (read) | Reports, dashboard, soft reads |
| `AUDIT_VIEW` | Company (read) | Audit search |
| **`DB_BACKUP` / `DB_RESTORE`** | **System** | Whole-DB dump/restore — **SYSTEM_ADMIN only** (Q3) |
| `APPROVAL_LEVEL_MANAGE` / `APPROVAL_ACT` | Company | Levels vs approve/reject |
| `INVENTORY_MANAGE` | Company | Products/moves |
| `IMPORT_MANAGE` | Company | Import preview **and** commit (Q5) |
| `USER_ROLE_MANAGE` | System | Assign `user_company_roles` (interim SQL until UI) |

### 6.2 Role → permission (union model)

Unknown roles grant nothing. Rows with `RoleCode = 'SYSTEM_ADMIN'` are **invalid for granting `*`** (treat as no system admin; company-scoped codes from that row only if any were explicitly mapped — **prefer reject on write**).

| Permission | COMPANY_MANAGER | ACCOUNTANT | ENTRY_USER | VIEWER |
|------------|:---------------:|:----------:|:----------:|:------:|
| COMPANY_MANAGE | ✓ | | | |
| FY_MANAGE / FY_REOPEN | ✓ | | | |
| NUMBERING_CHANGE | ✓ | | | |
| ACCOUNT_MANAGE / PARTY_MANAGE | ✓ | ✓ | | |
| VOUCHER_CREATE / EDIT / POST | ✓ | ✓ | ✓ | |
| **VOUCHER_UNPOST** | ✓ | ✓ | | |
| VOUCHER_DELETE | ✓ | ✓ | | |
| RECONCILE | ✓ | ✓ | | |
| REPORT_VIEW | ✓ | ✓ | ✓ | ✓ |
| AUDIT_VIEW | ✓ | ✓ | | |
| APPROVAL_LEVEL_MANAGE | ✓ | | | |
| APPROVAL_ACT | ✓ | ✓ | | |
| INVENTORY_MANAGE | ✓ | ✓ | | |
| IMPORT_MANAGE | ✓ | ✓ | | |
| **COMPANY_CREATE** | | | | |
| **DB_BACKUP / DB_RESTORE** | | | | |
| **USER_ROLE_MANAGE** | | | | |

**SYSTEM_ADMIN (`users.IsSystemAdmin = true`):** `*` for all of the above including COMPANY_CREATE, DB_*, USER_ROLE_MANAGE.

**Read vs mutation:** `REPORT_VIEW` / `AUDIT_VIEW` / list endpoints are **reads** — never sufficient for Create/Update/Delete/Post/Unpost/Restore.

**Scheduler:** system process — **not** an interactive role; not in user matrix.

**Union ≠ deny-overrides:** if any loaded role grants `CODE`, access is granted (unless unknown code or fail-closed empty set).

---

## 7. Complete sensitive-operation map

**Trusted company scope** = `ActorContext.CompanyId` (`long?`). **Ownership** = all entities match when non-null.

| Service method | Permission | Trusted company scope | Ownership validation | Tests |
|----------------|------------|----------------------|----------------------|-------|
| `AuthService.LoginAsync` | *(public)* | n/a | n/a | unit auth |
| Company **list for picker** | authenticated; filter = membership **or** IsSystemAdmin | n/a | membership rule | IT membership |
| `CompanyService.GetAsync` | membership or IsSystemAdmin | as list | independent verify | IT |
| `CompanyService.CreateAsync` | **IsSystemAdmin only** (`COMPANY_CREATE`) | n/a | n/a | IT |
| `CompanyService.UpdateAsync` / `DeactivateAsync` | `COMPANY_MANAGE` **or** IsSystemAdmin | actor co / admin | company in scope | IT |
| FY list/get active/create/activate/close/history | as matrix + reads `REPORT_VIEW` | Actor.CompanyId required for mutations | FY owned | IT |
| FY Begin/End reopen | `FY_REOPEN` | required | all FYs owned | IT |
| Numbering get/lock read | `REPORT_VIEW` | required | rule owned | IT |
| `NumberingService.ChangeAsync` | `NUMBERING_CHANGE` | required | rule owned; **not** request.ActorIsManager | IT |
| Voucher Create | `VOUCHER_CREATE` | required | request+FY+accounts+parties+rule | IT |
| Voucher Get/Search | `REPORT_VIEW` | required | voucher/filter | IT cross-co |
| Voucher Post | `VOUCHER_POST` | required | owned | IT cross-co |
| **Voucher Unpost** | **`VOUCHER_UNPOST`** | required | owned | IT; **not** authorized by POST alone |
| Voucher Delete | `VOUCHER_DELETE` | required | owned | IT cross-co |
| Voucher Links | `REPORT_VIEW` | required | voucher owned | IT |
| Reconcile Link/Unlink | `RECONCILE` | required | **both** vouchers + link | IT multi-entity |
| Auto closing/opening preview+commit | `VOUCHER_CREATE` (+`FY_MANAGE` as applicable) | required | FY/accounts/ref voucher | IT |
| Reports / financial / dashboard | `REPORT_VIEW` | required | filter co+FY | IT |
| Audit search | `AUDIT_VIEW` | required | company filter | IT |
| **BackupNow / List backups** | **IsSystemAdmin** (`DB_BACKUP`) | database-level | n/a | IT deny non-admin |
| **Restore** | **IsSystemAdmin** (`DB_RESTORE`) | database-level | confirm phrase | IT deny; never scheduled |
| Import Preview | `IMPORT_MANAGE` | required | companyId | IT |
| Import Commit | `IMPORT_MANAGE` | required | FY+accounts+parties | IT |
| Account create/update/deactivate | `ACCOUNT_MANAGE` | required | owned | IT cross-co |
| Party create/update/softdelete | `PARTY_MANAGE` | required | owned | IT cross-co |
| Approval levels add/remove | `APPROVAL_LEVEL_MANAGE` | required | level owned | IT cross-co |
| Approval start/approve/reject | `APPROVAL_ACT` (+POST if start posts) | required | voucher+flow+levels | IT multi |
| Inventory product/move | `INVENTORY_MANAGE` | required | product/move | IT multi |
| `PermissionService.Can*` | n/a (checker) | — | fail-closed union | unit |
| FirstRun status/complete | authenticated / wizard | company being provisioned | company exists | — |
| **ScheduledBackupService** | **system** | database-level | n/a | integration |

**P0 completeness (Q7):** Approval + Inventory + Import mutations **must** be implemented in the same P0 program (may be sequential PRs) **before** declaring P0 complete. Any unchecked mutation row = **open residual risk**.

### 7.1 Deferred (explicit residual risk — not “fixed”)

| Item | Until implemented |
|------|-------------------|
| Role assignment UI | SQL runbook only (interim) |
| EF global query filters | Residual by-id risk if any ownership check missing |
| Web API principal | Desktop trust model only |
| Company logical backup | N/A |
| Any unimplemented mutation row in §7 | **Open gap — P0 not complete** |

---

## 8. Database classification

**FRESH requires:** connection OK · **no application tables** · **no migration history**.  
Absence of `companies`/`users` alone is **not** sufficient.

```text
Connect fail → CONNECTION_FAILED (stop)

has_history_table, history_rows = probe __EFMigrationsHistory
required_tables = all tables from three Up() methods
present = which required_tables exist

if history_rows > 0:
  → HAS_HISTORY (pending = migrations not in history)
elif has_history_table && history_rows == 0:
  → EMPTY_HISTORY → INSPECT_REQUIRED
elif present is empty:
  → FRESH
elif present == all required_tables:
  → INSPECT_REQUIRED  // likely EnsureCreated full model; NOT auto-fresh, NOT auto-baseline
else:
  → INSPECT_REQUIRED  // partial / unknown

extra unknown tables or missing columns vs model → DIVERGENT / INSPECT_REQUIRED
```

| Class | Auto schema change? | Login |
|-------|---------------------|-------|
| FRESH | Bootstrapper **may** Migrate+Seed (safe fresh workflow) | Allowed after success |
| HAS_HISTORY + pending=0 | None | Allowed |
| HAS_HISTORY + pending>0 | **No silent Migrate** | **Block login** + operator instructions (Q10) |
| INSPECT_REQUIRED / DIVERGENT / EMPTY_HISTORY | **No** | **Block login** + inspection (Q10) |

**No partially implemented read-only mode** (Q10).

---

## 9. Migration and baseline workflow

### 9.1 Single implementation

`DatabaseBootstrapper` (Infrastructure) is the **only** classification/migrate/baseline/seed engine. DbTool = CLI. App startup = classify only (plus FRESH path). LoginWindow = **no** EnsureCreated/migrate (Q10). DbInitializer = seed only after schema ready.

### 9.2 Ordinary startup (Q10 — Approved)

| Class | Behavior |
|-------|----------|
| FRESH | Migrate + Seed per §8 fresh workflow, then login |
| HAS_HISTORY pending=0 | Continue to login |
| HAS_HISTORY pending>0 | **Block normal login**; message: backup then `DbTool migrate` |
| INSPECT / DIVERGENT / EMPTY_HISTORY | **Block normal login**; message: `DbTool status` + inspection |

**No silent pending migration on existing databases during ordinary startup.**

### 9.3 Operator workflow (existing DB)

```text
1. Full pg_dump (mandatory)
2. DbTool status → classification + pending + inspect report
3. INSPECT_REQUIRED: pg_dump --schema-only; compare to §9.4 per migration
4. Technical verification of each migration's full Up() effects (§9.4)
5. Only if verification passes: DbTool baseline --ids … --i-verified-effects
6. DbTool migrate (pending only) after backup
7. Seed if needed
8. Failure → restore dump; no blind history deletes
```

### 9.4 Baseline verification (actual `Up()` source — not table names alone)

For **each** migration ID, verify **all** objects created/changed by that `Up()`:

| Object class | Verify |
|--------------|--------|
| Tables | Existence |
| Columns | Name, **data type**, **nullability**, **defaults** |
| Primary keys | Present, correct columns |
| Foreign keys | Referenced tables/columns, actions where specified |
| Unique constraints / indexes | Columns + uniqueness |
| Regular indexes | Columns |
| **Partial indexes** | Columns **and predicates** (e.g. `Status='Active'`, `IsActive`) |
| Check constraints | Expression |
| Other `Up()` objects | Any remaining `Create*` in source |

**Source of truth:** migration `.cs` `Up()` methods (and Designer for fidelity), **not** “table exists”.

**Operator flag** `--i-verified-effects` **does not replace** technical verification — command runs automated checks first; flag is **additional** acknowledgment after checks pass. **Failed/incomplete verification → refuse baseline.**

**Production testing:** run migration/baseline first on a **restorable clone** of the actual database, never first on production.

### 9.5 `Up()` inventory (Verified)

| Migration | Primary objects |
|-----------|-----------------|
| `20261117182618_InitialCreate` | accounts, audit_logs, companies, fiscal_years, numbering_rules, parties, users, voucher_links, vouchers, fiscal_year_events, voucher_lines + FKs/indexes incl. partial unique FY Active and numbering IsActive |
| `20261119124936_AddApprovalInventory` | approval_flows, approval_levels, approval_steps, products, stock_moves + FKs/indexes |
| `20261127153626_AddUserCompanyRoles` | user_company_roles + unique (UserId, CompanyId, RoleCode) |

### 9.6 Rollback

| Step | Action |
|------|--------|
| Before baseline/migrate on non-empty data | Full `pg_dump` |
| Migrate/baseline fails | Restore dump |
| App rollback | Prior binaries; DB ahead only if migrations backward-compatible or DB restored |
| History row wrongly inserted | Do not delete casually; restore from dump or repair with DBA |

---

## 10. Backup and restore architecture

### 10.1 Authorization (Q3 — Approved)

| Operation | Who |
|-----------|-----|
| Interactive backup / list backups | **`users.IsSystemAdmin` only** (`DB_BACKUP`) |
| Interactive restore | **`users.IsSystemAdmin` only** (`DB_RESTORE`) + typed confirm |
| Scheduled backup | **System process** (not interactive user) |
| Restore | **Never scheduled** |

### 10.2 Single scheduler (Approved)

- **Authoritative:** `ScheduledBackupService` as hosted/background service, registered once.  
- **Remove when implementing:** `App.StartScheduledBackup()` loop.  
- **No dependency** on logged-in user or selected company.  
- Success **and** failure recorded (audit + logs); **no silent swallow**.  
- Respect cancellation/shutdown; write **temp file → atomic rename** only after successful `pg_dump` exit 0.

### 10.3 Multi-instance (Q12 — Approved)

| Mechanism | Role |
|-----------|------|
| **Designated backup host** | **Primary operational policy** — one configured machine runs scheduled backups |
| **PostgreSQL-backed distributed lock/lease** | **Additional** protection against overlapping/turn-taking duplicates across machines |
| Local Windows Mutex | **Insufficient** across different computers — do not treat as multi-machine solution |
| Per-execution advisory lock alone | Prevents **simultaneous** dump only; **does not** stop two machines taking turns — **not sufficient alone** |

**Specified behaviors (design — not implemented here):**

| Topic | Design |
|-------|--------|
| Designated host config | e.g. `connection.json` / app config key `Backup:DesignatedHostId` (stable machine id) or env `RADONE_BACKUP_HOST`; empty → scheduler disabled or manual-only (**approve default: disabled if unset**) |
| Acquire lease | Before run: `pg_try_advisory_lock` / lease row `backup_lease(host_id, acquired_at, expires_at)` with TTL (e.g. 2× interval + margin) |
| Release | On success/failure/`finally` after dump completes |
| Host unavailable | Other hosts **do not** start scheduled backup (fail closed for schedule); optional alert in Backup UI |
| Stale lease | After `expires_at`, another designated-capable host may take over only if policy allows **or** only designated host retries; recover by deleting/updating expired lease in transaction |
| Duplicate execution | Lease held → skip with audit `BACKUP_SKIPPED_LEASE`; two machines cannot both hold lease |
| Failures | Audit `BACKUP_FAILED` + log; temp file discarded; retry policy documented (e.g. next interval, not tight loop) |

---

## 11. Secrets remediation plan (plan only — not executed)

| Step | Action |
|------|--------|
| 1 | `.gitignore` connection.json paths |
| 2 | Ship `connection.json.example` placeholders |
| 3 | `publish.ps1` copies **example only** |
| 4 | Prefer `RADONE_CONNECTION` / user-local config |
| 5 | **Rotate** passwords on any shared PG (ops — not in this doc’s execution) |
| 6 | Optional later history purge — **coordinate; rewrites history** |
| 7 | Seed admin / scripts: stop hardcoding `RadOne@1405` in shipped artifacts |

---

## 12. File/class-level implementation roadmap

| Future file | Expected change (documented only) |
|-------------|-----------------------------------|
| `Dtos.cs` | `UserSessionDto.RoleCodes` list; `RoleCode` compat non-authoritative |
| `AuthAndFirstRunServices.cs` | Load all global roles; feed factory |
| **New** `ActorContext` + `ActorContextFactory` | Build from DB only |
| `SessionContext.cs` | Hold ActorContext; rebuild on SetCompany; no authority construction |
| `ImportAndPermissionServices.cs` / `PermissionService` | Real union, fail-closed, reject SYSTEM_ADMIN role rows for `*` |
| `VoucherService.cs` | POST/UNPOST/DELETE separate + ownership |
| `FiscalYearService.cs` | FY_MANAGE/FY_REOPEN + ownership |
| `NumberingService.cs` | Authz from Actor not `ActorIsManager` |
| `ReconcileService.cs`, `AccountPartyServices.cs`, `InventoryService.cs`, `ApprovalService.cs`, `VoucherRelatedServices.cs`, Import, `CompanyService.cs` | Permission + ownership per §7 |
| `BackupService.cs` | IsSystemAdmin checks; atomic temp finalize |
| **New** `DatabaseBootstrapper` | Classify/migrate/baseline/status/seed |
| `App.xaml.cs` | Remove EnsureCreated; remove `StartScheduledBackup`; register hosted backup; classify-on-start |
| `LoginWindow.xaml.cs` | Remove `EnsureDbAsync` EnsureCreated |
| `DbInitializer.cs` | Seed only |
| `RadOne.DbTool/Program.cs` | status/migrate/baseline with verification |
| `ScheduledBackupService.cs` | Designated host + lease + atomic file + audit |
| `.gitignore`, example connection, `publish.ps1` | Secrets hygiene |
| SQL runbook doc | Interim role assignment (new ops doc — not implemented here) |

---

## 13. Automated test plan

### 13.1 Unit

- Multi-role union; empty roles → no perms  
- **Company-scoped `SYSTEM_ADMIN` role row → no `*`**  
- **Forged RoleCode / IsSystemAdmin from DTO → ignored**  
- **Only `users.IsSystemAdmin=true` → system admin**  
- Unknown role/permission denied  
- Ownership helper  
- Classification decision table (mock schema probes)  
- Baseline verifier: incomplete `Up()` effects → **refuse**  
- VOUCHER_UNPOST not granted by POST alone  
- COMPANY_CREATE not granted by COMPANY_MANAGE alone  

### 13.2 Integration

- Membership picker vs independent access checks  
- Global-only user **cannot** access every company by default  
- Company switch reloads permissions  
- Revoked role not retained indefinitely (reload at entry / invalidate)  
- Cross-company mutations rejected; multi-entity ownership  
- UNPOST requires `VOUCHER_UNPOST`; CREATE requires `COMPANY_CREATE`  
- Backup/restore denied to non-admins  
- Scheduled backup without interactive session  
- **Two machines:** lease prevents duplicate scheduled execution  
- Stale lease recovery  
- Fresh / EnsureCreated-like / partial / divergent classification  
- Baseline refuses incomplete effects  
- **Pending migration blocks ordinary login**  
- Failure/recovery paths  

### 13.3 What tests do **not** prove

Passing automated tests ≠ full production safety, multi-user field correctness, or resistance to a hostile DB administrator.

---

## 14. Manual acceptance plan

| ID | Scenario | Expected |
|----|----------|----------|
| A1 | Admin full accounting path | Success with selected company |
| A2 | Viewer / no-role user mutations via service | Fail closed, Persian NotAuthorized |
| A3 | Entry user: create/post; unpost/delete/numbering/backup | Allow create/post; deny others |
| A4 | Cross-company ids | Denied |
| A5 | Multi-role user | Union of permissions |
| A6 | Company switch | Effective permissions change |
| A7 | FRESH DB | Migrate+seed; login works |
| A8 | Existing EnsureCreated-like DB | Status INSPECT; **login blocked**; no auto baseline |
| A9 | Operator baseline after full verification | Status clean; login works |
| A10 | Scheduled backup without session company | Runs on designated host; audit success |
| A11 | Non-admin restore attempt | Denied |
| A12 | Second machine while lease held | Skip / no duplicate dump |

---

## 15. Runtime verification requirements

Separate from unit/integration:

1. On a **clone** of a real existing DB: classification output matches expectation.  
2. Operator baseline/migrate on clone before any production use.  
3. One full manual pass of A1–A12 on Release build.  
4. Confirm LoginWindow does not create schema.  
5. Confirm single backup scheduler logs; App loop gone.  
6. Confirm audit rows for backup success/failure/skip.  

**Do not** describe automated green tests alone as production proof.

---

## 16. Implementation order and dependencies

Each phase: **scope · expected files · dependencies · tests · acceptance · rollback · residual risks**.  
**Do not** combine unrelated security changes into one giant step.

### Phase A — Secrets hygiene planning
- **Scope:** gitignore, example config, publish.ps1 behavior, rotation checklist.  
- **Files:** `.gitignore`, `config/connection.json.example` (future), `scripts/publish.ps1` (future).  
- **Dep:** none.  
- **Tests:** publish does not contain live password (checklist).  
- **Accept:** plan approved; no secrets in new artifacts.  
- **Rollback:** revert config packaging.  
- **Residual:** old git history may still contain secrets until purge (ops).

### Phase B — Bootstrapper classification + DbTool status
- **Scope:** classify FRESH/HAS_HISTORY/INSPECT/DIVERGENT; status CLI; **no** silent pending migrate; tests on FRESH + restorable clone.  
- **Files:** `DatabaseBootstrapper`, `DbTool/Program.cs`, later App wiring.  
- **Dep:** none (can parallel A).  
- **Tests:** classification unit+integration.  
- **Accept:** correct class on fresh and clone; no auto baseline.  
- **Rollback:** don’t ship App wiring yet.  
- **Residual:** clone may differ from prod.

### Phase C — ActorContextFactory, multi-role, PermissionService, session refresh
- **Scope:** §4; fail-closed; no grandfather; membership list query.  
- **Files:** Dtos, AuthService, ActorContext*, SessionContext, PermissionService, MainWindow SetCompany.  
- **Dep:** none hard; before D.  
- **Tests:** §13 unit+integration identity tests.  
- **Accept:** only IsSystemAdmin grants `*`; union works; no-role denied.  
- **Rollback:** feature-flag off enforcement if needed (**Q9: no grandfather for users**, but a **kill-switch for the whole P0 enforcement** may be ops-approved — default: ship enforcement with tests).  
- **Residual:** field users without roles locked out (Q1 fail-closed accepted).

### Phase D — Ownership on all sensitive mutations
- **Scope:** full §7 including Approval, Inventory, Import.  
- **Files:** all services in §12 + App call sites.  
- **Dep:** C.  
- **Tests:** cross-co + multi-entity.  
- **Accept:** every mutation row implemented; no P0 claim until done (Q7).  
- **Rollback:** per-PR revert.  
- **Residual:** missed method until review complete.

### Phase E — COMPANY_CREATE / COMPANY_MANAGE + VOUCHER_UNPOST
- **Scope:** matrix split; call sites.  
- **Files:** CompanyService, VoucherService, PermissionService, UI if needed.  
- **Dep:** C (and D for voucher paths).  
- **Tests:** CREATE not implied by MANAGE; UNPOST not implied by POST.  
- **Accept:** matrix tests green.  
- **Rollback:** revert those PRs.  
- **Residual:** UI labels if not updated.

### Phase F — Single backup scheduler + designated host + lease
- **Scope:** remove App loop; hosted service; atomic file; audit; IsSystemAdmin interactive backup/restore; lease design.  
- **Files:** `App.xaml.cs`, `ScheduledBackupService.cs`, `BackupService.cs`, config keys.  
- **Dep:** C for interactive authz; B optional.  
- **Tests:** no-session backup; lease; failure audit; non-admin deny.  
- **Accept:** one scheduler; restore never scheduled; admin-only interactive.  
- **Rollback:** re-enable manual-only backup.  
- **Residual:** multi-host ops runbook needed.

### Phase G — Automated tests, manual acceptance, runtime verification
- **Scope:** §13–15 full.  
- **Dep:** A–F as applicable per feature.  
- **Accept:** §14 A1–A12 + clone verification; **no** “production safe” claim from tests alone.  
- **Rollback:** n/a (verification).  
- **Residual:** residual risks §18.

**Recommended sequence:** A → B → C → D → E → F → G (E may fold into D if same PR train, but keep reviewable).

---

## 17. Rollback procedures

| Phase | Rollback |
|-------|----------|
| A | Revert packaging; keep rotated passwords if already rotated |
| B | Remove bootstrapper calls; do not baseline prod without process |
| C | Disable enforcement switch only with explicit ops decision; prefer fix-forward |
| D/E | Revert offending PR; DB unchanged |
| F | Stop hosted scheduler; do not restore App loop without review |
| Any migrate/baseline failure | Restore `pg_dump` |

Git: no force/reset of shared history as part of this plan.

---

## 18. Residual risks and limitations

| Risk | Notes |
|------|-------|
| Desktop process compromise | Outside app authz (§3.1) |
| DB credential holder | Can rewrite `IsSystemAdmin` |
| Fail-closed locks non-admins without roles | Accepted Q1/Q9; SQL runbook required (Q2) |
| Interim SQL roles | Not long-term governance (Q2) |
| Multi-host backup ops | Needs designated host runbook (Q12) |
| Schema divergence on field DBs | INSPECT; no auto-fix |
| Incomplete mutation coverage if D deferred | **P0 not complete** (Q7) |
| Secrets in old git history | Until purge (ops) |
| Tests ≠ production proof | §13.3, §15 |

---

## 19. Approved architectural decisions

| ID | Decision |
|----|----------|
| **Q1** | Fail-closed without roles |
| **Q2** | SQL role-assignment runbook initially; UI deferred; **no** unrestricted SYSTEM_ADMIN insert |
| **Q3** | DB backup/restore **SYSTEM_ADMIN-only** |
| **Q4** | Picker = **explicit membership**; IsSystemAdmin sees all companies |
| **Q5** | Import preview requires **IMPORT_MANAGE** |
| **Q6** | **VOUCHER_UNPOST** separate from VOUCHER_POST |
| **Q7** | Approval + Inventory + Import **required before P0 complete** |
| **Q8** | ProductVersion from **actual EF migration metadata** at implementation time |
| **Q9** | **No** temporary grandfather |
| **Q10** | **Block login** on pending migrations or INSPECT/DIVERGENT/EMPTY_HISTORY; no half read-only mode |
| **Q11** | **COMPANY_CREATE = SYSTEM_ADMIN only** |
| **Q12** | **Designated backup host + PostgreSQL distributed lock/lease** |
| **A-SADMIN** | `users.IsSystemAdmin` **sole** system-admin source; role `SYSTEM_ADMIN` never grants `*` |
| **A-ACTOR** | `long? CompanyId`; factory-only construction; rebuild on company select; fresh check on sensitive mutations |
| **A-UNION** | Multi-role union; unknown deny; no single RoleCode as authz source |
| **A-FRESH** | FRESH = no app tables + no history |
| **A-STARTUP** | No silent pending-migrate; block login when needed |
| **A-BACKUP-ONE** | Single hosted scheduler; remove App loop; no user/company dependency |

---

## 20. Deferred P1/P2 work

| Item | Phase |
|------|-------|
| Role assignment UI | P1 after Q2 runbook stabilizes |
| EF global query filters | P1 after §7 ownership complete |
| Web API / JWT principal | P2+ (trust boundary documented only) |
| Company logical backup | P2 |
| Repository layer | Not required for P0 |
| Grandfather/migration flags for old field data | Rejected for authz (Q9); schema repair remains INSPECT |
| Dark theme / PDF Persian digits / MVVM polish | Out of P0 |

---

## 21. Evidence and source references

### 21.1 Verified sources (this plan)

Application: `App.xaml.cs`, `MainWindow.xaml.cs`, `SessionContext.cs`, `LoginWindow.xaml.cs`, `FiscalYearsViewModel.cs`, `NumberingView.xaml.cs`  

Application contracts: `IServices.cs`, `Dtos.cs`, DTO modules  

Domain: `UserCompanyRole.cs`, `User.cs`, `Voucher.cs`, `FiscalYear.cs`  

Infrastructure: `AuthAndFirstRunServices.cs`, `ImportAndPermissionServices.cs`, `VoucherService.cs`, `ReconcileService.cs`, `FiscalYearService.cs`, `NumberingService.cs`, `AccountPartyServices.cs`, `InventoryService.cs`, `ApprovalService.cs`, `VoucherRelatedServices.cs`, `BackupService.cs`, `ScheduledBackupService.cs`, `CompanyService.cs`, `ServiceCollectionExtensions.cs`, `RadOneDbContext.cs`, `DbInitializer.cs`, `DbContextFactory.cs`, `UserCompanyRoleConfiguration.cs`, `EntityConfigurations.cs`, migrations (InitialCreate, AddApprovalInventory, AddUserCompanyRoles, snapshot), `connection.json`  

Tools/scripts: `DbTool/Program.cs`, `publish.ps1`, Capture/Accept scripts, `config/connection.json`  

Tests (listed, not modified): Domain + Integration suites  

Prior: `ARCHITECTURE-AUDIT.md`, earlier revisions of this plan  

### 21.2 Label discipline

| Label | Meaning in this document |
|-------|--------------------------|
| Verified | Observed in source with path |
| Approved design / Recommendation | Planning decision (incl. Q1–Q12) |
| Assumption | Confirm before coding |
| Deferred | Not P0; residual risk stated |
| Requires inspection | Not fully verified this pass |

---

## 22. Change log and confirmation

### 22.1 Change log (documentation only)

| Rev | Summary |
|-----|---------|
| Prior | Architecture audit + iterative P0 plan drafts |
| This | **Final approved implementation-ready plan:** single SYSTEM_ADMIN source; `long? CompanyId` ActorContext; multi-role union + fail-closed; membership picker; COMPANY_CREATE admin-only; VOUCHER_UNPOST split; one backup scheduler + designated host + PG lease; conservative classification + full Up() baseline verification; startup login blocking (Q10); Q1–Q12 locked; phased A–G with tests/rollback; full §1–22 structure |

### 22.2 Confirmation of restrictions

| Action | Status |
|--------|--------|
| Modify application source | **Not done** |
| Modify project configuration / dependency versions | **Not done** |
| Modify database schema or data | **Not done** |
| Run migrations or DB initialization | **Not done** |
| Change, rotate, or expose credentials | **Not done** |
| Rewrite Git history | **Not done** |
| Create commits | **Not done** |
| Mark security findings fixed | **Not done** |
| Claim implementation or tests completed | **Not done** |
| File modified in this task | **Only** `docs/audits/P0-REMEDIATION-PLAN.md` |

**Stop here.** Implementation requires a **separate explicit authorization**.

---

*End of approved P0 remediation plan.*
