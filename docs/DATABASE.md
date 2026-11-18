# رادوان — شمای دیتابیس PostgreSQL

وضعیت: پیش‌نویس — فاز ۱  
نسخه هدف: PostgreSQL 16+  
کاراکترست: `utf8` · اعداد مالی: `NUMERIC(18,2)` (ریال — بدون اعشار کسری در نسخه ۱)

---

## ۱. اصول

1. همه جدول‌ها ستون `company_id` دارند (به جز `users` سراسری، `audit_log` سراسری و …).
2. `timestamptz` برای زمان‌ها؛ تاریخ مالی در `DATE` شمسی‌نگهداری نمی‌شود — **تاریخ‌های مالی به صورت `date` میلادی ذخیره و در UI شمسی نمایش داده می‌شوند**، مگر تصمیم بعدی: ذخیره شمسی.  
   **تصمیم فاز ۱:** ذخیره **شمسی به صورت `date` با ماهیت شمسی** در ستون‌های `*_sh` (مثلاً `voucher_date_sh`) + ستون کمکی `voucher_date_ad` برای ایندکس/مرتب‌سازی؟ — ساده‌تر: **یک ستون `DATE` مبنای شمسی** با ابزار تبدیل در Application و ایندکس روی همان. UI هیچ میلادی نشان نمی‌دهد.
3. حذف نرم (`deleted_at`) فقط برای طرف حساب و سرفصل غیرفعال؛ **اسناد Posted هرگز حذف فیزیکی نمی‌شوند** (فقط Unpost → Delete در Draft).
4. تمام IDها `BIGINT GENERATED ALWAYS AS IDENTITY` یا `UUID` — **تصمیم: BIGINT identity** (ساده، خوانا، کافی).
5. نام جدول/ستون انگلیسی؛ برچسب فارسی در Application.

---

## ۲. نمودار رابطه‌ای (متنی)

```
companies ─┬─ fiscal_years ─┬─ numbering_rules
           │                └─ vouchers ─┬─ voucher_lines
           ├─ accounts (tree)            └─ voucher_links
           ├─ parties
           └─ (user_company_roles)

users ──── user_roles ──── permissions
audit_logs
backup_files
```

---

## ۳. DDL کامل

```sql
-- ============================================================
-- 0. Extensions / helpers
-- ============================================================
CREATE EXTENSION IF NOT EXISTS "pgcrypto";  -- gen_random_uuid در صورت نیاز

-- ============================================================
-- 1. Users & permissions (global)
-- ============================================================
CREATE TABLE users (
  id              BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  username        VARCHAR(64)  NOT NULL UNIQUE,
  display_name    VARCHAR(128) NOT NULL,
  password_hash   VARCHAR(512) NOT NULL,
  is_system_admin BOOLEAN      NOT NULL DEFAULT FALSE,
  is_active       BOOLEAN      NOT NULL DEFAULT TRUE,
  created_at      TIMESTAMPTZ  NOT NULL DEFAULT now(),
  updated_at      TIMESTAMPTZ  NOT NULL DEFAULT now()
);

CREATE TABLE permissions (
  code        VARCHAR(64) PRIMARY KEY,          -- e.g. VOUCHER_POST
  title_fa    VARCHAR(128) NOT NULL,
  description_fa VARCHAR(256)
);

CREATE TABLE role_permissions (
  role_code      VARCHAR(32) NOT NULL,          -- SYSTEM_ADMIN | COMPANY_MANAGER | ACCOUNTANT | ENTRY_USER | VIEWER
  permission_code VARCHAR(64) NOT NULL REFERENCES permissions(code),
  PRIMARY KEY (role_code, permission_code)
);

-- نقش کاربر در هر شرکت (مدیر سیستم می‌تواند company_id NULL داشته باشد = سراسری)
CREATE TABLE user_company_roles (
  id         BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  user_id    BIGINT NOT NULL REFERENCES users(id) ON DELETE CASCADE,
  company_id BIGINT,                            -- NULL = all companies (system admin)
  role_code  VARCHAR(32) NOT NULL,
  created_at TIMESTAMPTZ NOT NULL DEFAULT now(),
  UNIQUE (user_id, company_id, role_code)
);
-- FK به companies بعد از ساخت آن اضافه می‌شود

-- ============================================================
-- 2. Companies
-- ============================================================
CREATE TABLE companies (
  id           BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  code         VARCHAR(32)  NOT NULL UNIQUE,     -- کد کوتاه
  name         VARCHAR(128) NOT NULL,            -- نام شرکت
  legal_name   VARCHAR(256),
  economic_code VARCHAR(32),
  address      VARCHAR(512),
  phone        VARCHAR(32),
  is_active    BOOLEAN      NOT NULL DEFAULT TRUE,
  created_at   TIMESTAMPTZ  NOT NULL DEFAULT now(),
  updated_at   TIMESTAMPTZ  NOT NULL DEFAULT now()
);

ALTER TABLE user_company_roles
  ADD CONSTRAINT fk_ucr_company
  FOREIGN KEY (company_id) REFERENCES companies(id);

-- ============================================================
-- 3. Fiscal years
-- ============================================================
CREATE TABLE fiscal_years (
  id          BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  company_id  BIGINT NOT NULL REFERENCES companies(id),
  label       VARCHAR(32) NOT NULL,              -- '1405'
  start_date  DATE NOT NULL,                     -- شمسی: 1405/01/01
  end_date    DATE NOT NULL,                     -- شمسی: 1405/12/30
  status      VARCHAR(24) NOT NULL,
              -- Future | Active | TemporarilyClosed | Closed | Reopened
  created_at  TIMESTAMPTZ NOT NULL DEFAULT now(),
  updated_at  TIMESTAMPTZ NOT NULL DEFAULT now(),
  CONSTRAINT uq_fy_label UNIQUE (company_id, label),
  CONSTRAINT chk_fy_range CHECK (end_date > start_date),
  CONSTRAINT chk_fy_status CHECK (
    status IN ('Future','Active','TemporarilyClosed','Closed','Reopened')
  )
);

-- فقط یک سال Active به ازای هر شرکت
CREATE UNIQUE INDEX uq_fy_one_active
  ON fiscal_years (company_id)
  WHERE status = 'Active';

-- فقط یک Reopened در هر لحظه (اختیاری، ایمنی)
CREATE UNIQUE INDEX uq_fy_one_reopened
  ON fiscal_years (company_id)
  WHERE status = 'Reopened';

CREATE INDEX ix_fy_company_dates ON fiscal_years (company_id, start_date, end_date);

-- تاریخچه گذارهای سال مالی (بازگشایی و …)
CREATE TABLE fiscal_year_events (
  id             BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  fiscal_year_id BIGINT NOT NULL REFERENCES fiscal_years(id),
  company_id     BIGINT NOT NULL REFERENCES companies(id),
  from_status    VARCHAR(24) NOT NULL,
  to_status      VARCHAR(24) NOT NULL,
  actor_user_id  BIGINT NOT NULL REFERENCES users(id),
  reason         TEXT,
  occurred_at    TIMESTAMPTZ NOT NULL DEFAULT now()
);
CREATE INDEX ix_fye_fy ON fiscal_year_events (fiscal_year_id, occurred_at);

-- ============================================================
-- 4. Numbering rules (تاریخچه‌دار)
-- ============================================================
CREATE TABLE numbering_rules (
  id             BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  company_id     BIGINT NOT NULL REFERENCES companies(id),
  mode           VARCHAR(24) NOT NULL,
                 -- PerYearFrom1 | Continuous | YearPrefix
  prefix_format  VARCHAR(64),                    -- مثلاً '{year}-' برای YearPrefix
  padding        INT NOT NULL DEFAULT 6,         -- 000001
  is_active      BOOLEAN NOT NULL DEFAULT TRUE,
  effective_from DATE NOT NULL,                  -- شمسی
  change_reason  VARCHAR(256),                   -- اجباری پس از قفل (اولین سند)
  created_by     BIGINT NOT NULL REFERENCES users(id),
  created_at     TIMESTAMPTZ NOT NULL DEFAULT now(),
  CHECK (mode IN ('PerYearFrom1','Continuous','YearPrefix')),
  CHECK (padding BETWEEN 1 AND 12)
);

-- قفل الگو: مشتق‌شده — وجود هر سند در شرکت
-- (در Application: IsLocked = EXISTS(any voucher for company))
-- تغییر پس از قفل فقط INSERT قانون جدید + change_reason الزامی

-- فقط یک قانون فعال در هر لحظه
CREATE UNIQUE INDEX uq_nr_active
  ON numbering_rules (company_id)
  WHERE is_active;

-- ============================================================
-- 5. Accounts (سرفصل‌ها — درختی)
-- ============================================================
CREATE TABLE accounts (
  id           BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  company_id   BIGINT NOT NULL REFERENCES companies(id),
  parent_id    BIGINT REFERENCES accounts(id),
  code         VARCHAR(32) NOT NULL,             -- '1000','1100',...
  name         VARCHAR(128) NOT NULL,
  name_en      VARCHAR(128),
  account_type VARCHAR(16) NOT NULL,
               -- Asset | Liability | Equity | Revenue | Expense | Contra
  nature       VARCHAR(8) NOT NULL,
               -- Debit | Credit   (ماهیت اولیه برای گزارش‌ها
               -- مثلاً دارایی=بدهکار، بدهی=بستانکار)
  is_leaf      BOOLEAN NOT NULL DEFAULT TRUE,    -- فقط برگ قابل سند است
  is_active    BOOLEAN NOT NULL DEFAULT TRUE,
  sort_order   INT NOT NULL DEFAULT 0,
  created_at   TIMESTAMPTZ NOT NULL DEFAULT now(),
  updated_at   TIMESTAMPTZ NOT NULL DEFAULT now(),
  CONSTRAINT uq_acc_code UNIQUE (company_id, code),
  CONSTRAINT chk_acc_type CHECK (
    account_type IN ('Asset','Liability','Equity','Revenue','Expense','Contra')
  ),
  CONSTRAINT chk_acc_nature CHECK (nature IN ('Debit','Credit'))
);

CREATE INDEX ix_acc_parent ON accounts (company_id, parent_id);

-- ============================================================
-- 6. Parties (طرف حساب)
-- ============================================================
CREATE TABLE parties (
  id           BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  company_id   BIGINT NOT NULL REFERENCES companies(id),
  code         VARCHAR(32),
  name         VARCHAR(128) NOT NULL,
  party_type   VARCHAR(24) NOT NULL DEFAULT 'Other',
               -- Customer | Supplier | Bank | Employee | Tax | Other
  economic_code VARCHAR(32),
  phone        VARCHAR(32),
  address      VARCHAR(512),
  default_account_id BIGINT REFERENCES accounts(id), -- حساب پیش‌فرض طرف (اختیاری)
  is_active    BOOLEAN      NOT NULL DEFAULT TRUE,
  deleted_at   TIMESTAMPTZ,
  created_at   TIMESTAMPTZ  NOT NULL DEFAULT now(),
  updated_at   TIMESTAMPTZ  NOT NULL DEFAULT now(),
  CONSTRAINT uq_party_code UNIQUE (company_id, code),
  CONSTRAINT chk_party_type CHECK (
    party_type IN ('Customer','Supplier','Bank','Employee','Tax','Other')
  )
);
CREATE INDEX ix_party_name ON parties (company_id, name);
CREATE INDEX ix_party_type ON parties (company_id, party_type);

-- ============================================================
-- 7. Vouchers (اسناد)
-- ============================================================
CREATE TABLE vouchers (
  id                BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  company_id        BIGINT NOT NULL REFERENCES companies(id),
  fiscal_year_id    BIGINT NOT NULL REFERENCES fiscal_years(id),
  voucher_no        BIGINT NOT NULL,             -- عددی برای مرتب‌سازی
  voucher_no_text   VARCHAR(32) NOT NULL,        -- متن نمایشی نهایی '1405-000012'
  voucher_date      DATE NOT NULL,               -- شمسی
  kind              VARCHAR(16) NOT NULL DEFAULT 'Normal',
                    -- Normal | Opening | Closing | Correction
  state             VARCHAR(16) NOT NULL DEFAULT 'Draft',
                    -- Draft | Posted | Reconciled
  description       VARCHAR(512),
  total_debit       NUMERIC(18,2) NOT NULL DEFAULT 0,
  total_credit      NUMERIC(18,2) NOT NULL DEFAULT 0,
  reference_voucher_id BIGINT REFERENCES vouchers(id), -- برای Correction
  created_by        BIGINT NOT NULL REFERENCES users(id),
  posted_by         BIGINT REFERENCES users(id),
  posted_at         TIMESTAMPTZ,
  created_at        TIMESTAMPTZ NOT NULL DEFAULT now(),
  updated_at        TIMESTAMPTZ NOT NULL DEFAULT now(),
  deleted_at        TIMESTAMPTZ,
  CONSTRAINT uq_voucher_no UNIQUE (company_id, fiscal_year_id, voucher_no),
  CONSTRAINT uq_voucher_no_text UNIQUE (company_id, voucher_no_text),
  CONSTRAINT chk_voucher_kind CHECK (
    kind IN ('Normal','Opening','Closing','Correction')
  ),
  CONSTRAINT chk_voucher_state CHECK (
    state IN ('Draft','Posted','Reconciled')
  ),
  CONSTRAINT chk_voucher_bal CHECK (total_debit = total_credit),
  CONSTRAINT chk_voucher_totals CHECK (
    total_debit >= 0 AND total_credit >= 0
  )
);

CREATE INDEX ix_voucher_date
  ON vouchers (company_id, fiscal_year_id, voucher_date);
CREATE INDEX ix_voucher_state
  ON vouchers (company_id, state);
CREATE INDEX ix_voucher_kind
  ON vouchers (company_id, kind);
CREATE INDEX ix_voucher_created
  ON vouchers (company_id, created_at DESC);

-- ============================================================
-- 8. Voucher lines (ردیف‌ها)
-- ============================================================
CREATE TABLE voucher_lines (
  id           BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  voucher_id   BIGINT NOT NULL REFERENCES vouchers(id) ON DELETE CASCADE,
  line_no      INT    NOT NULL,
  account_id   BIGINT NOT NULL REFERENCES accounts(id),
  party_id     BIGINT REFERENCES parties(id),
  debit        NUMERIC(18,2) NOT NULL DEFAULT 0,
  credit       NUMERIC(18,2) NOT NULL DEFAULT 0,
  description  VARCHAR(512),
  CONSTRAINT uq_vl_no UNIQUE (voucher_id, line_no),
  CONSTRAINT chk_vl_one_side CHECK (
    (debit > 0 AND credit = 0) OR (credit > 0 AND debit = 0)
  ),
  CONSTRAINT chk_vl_amount CHECK (debit >= 0 AND credit >= 0)
);

CREATE INDEX ix_vl_account ON voucher_lines (account_id);
CREATE INDEX ix_vl_party   ON voucher_lines (party_id);
CREATE INDEX ix_vl_voucher ON voucher_lines (voucher_id);

-- ============================================================
-- 9. Voucher links (انطباق)
-- ============================================================
CREATE TABLE voucher_links (
  id                BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  company_id        BIGINT NOT NULL REFERENCES companies(id),
  source_voucher_id BIGINT NOT NULL REFERENCES vouchers(id),
  target_voucher_id BIGINT NOT NULL REFERENCES vouchers(id),
  link_type         VARCHAR(24) NOT NULL DEFAULT 'Match',
                    -- Match | ClosingCarry | CorrectionOf
  note              VARCHAR(512),
  created_by        BIGINT NOT NULL REFERENCES users(id),
  created_at        TIMESTAMPTZ NOT NULL DEFAULT now(),
  CONSTRAINT chk_link_diff CHECK (source_voucher_id <> target_voucher_id),
  CONSTRAINT chk_link_type CHECK (
    link_type IN ('Match','ClosingCarry','CorrectionOf')
  )
);

CREATE UNIQUE INDEX uq_link_pair
  ON voucher_links (source_voucher_id, target_voucher_id);
CREATE INDEX ix_link_target ON voucher_links (target_voucher_id);

-- ============================================================
-- 10. Audit log
-- ============================================================
CREATE TABLE audit_logs (
  id              BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  occurred_at     TIMESTAMPTZ NOT NULL DEFAULT now(),
  actor_user_id   BIGINT REFERENCES users(id),
  actor_username  VARCHAR(64),                   -- snapshot
  company_id      BIGINT REFERENCES companies(id),
  entity_type     VARCHAR(64) NOT NULL,
  entity_id       BIGINT,
  event_code      VARCHAR(64) NOT NULL,
  before_json     JSONB,
  after_json      JSONB,
  correlation_id  VARCHAR(64),
  device_info     VARCHAR(256)
);

CREATE INDEX ix_audit_time  ON audit_logs (occurred_at DESC);
CREATE INDEX ix_audit_event ON audit_logs (event_code, occurred_at DESC);
CREATE INDEX ix_audit_co    ON audit_logs (company_id, occurred_at DESC);
CREATE INDEX ix_audit_user  ON audit_logs (actor_user_id, occurred_at DESC);

-- ============================================================
-- 11. Backups (فایل‌های پشتیبان در دیسک + متادیتا)
-- ============================================================
CREATE TABLE backup_files (
  id           BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  company_id   BIGINT REFERENCES companies(id),   -- NULL = کل نصب
  file_path    VARCHAR(512) NOT NULL,
  file_size    BIGINT NOT NULL,
  taken_by     BIGINT NOT NULL REFERENCES users(id),
  taken_at     TIMESTAMPTZ NOT NULL DEFAULT now(),
  note         VARCHAR(256),
  restore_at   TIMESTAMPTZ,
  restored_by  BIGINT REFERENCES users(id)
);

-- ============================================================
-- 12. Settings (تنظیمات شرکت/نصب)
-- ============================================================
CREATE TABLE app_settings (
  key         VARCHAR(64) PRIMARY KEY,
  value       TEXT NOT NULL,
  updated_at  TIMESTAMPTZ NOT NULL DEFAULT now()
);

CREATE TABLE company_settings (
  company_id  BIGINT NOT NULL REFERENCES companies(id),
  key         VARCHAR(64) NOT NULL,
  value       TEXT NOT NULL,
  updated_at  TIMESTAMPTZ NOT NULL DEFAULT now(),
  PRIMARY KEY (company_id, key)
);
-- مثال کلیدها: date_format = 'yyyy/MM/dd' (شمسی)، theme = 'light|dark',
-- number_format = 'fa|en', auto_migrate = 'true'
```

---

## ۴. قواعد محاسباتی مهم

### ۴.۱ مانده حساب (General)

```sql
-- مانده تا تاریخ برای یک حساب (مثبت = بدهکار، منفی = بستانکار)
SELECT
  SUM(vl.debit)  AS total_debit,
  SUM(vl.credit) AS total_credit,
  SUM(vl.debit) - SUM(vl.credit) AS balance
FROM voucher_lines vl
JOIN vouchers v ON v.id = vl.voucher_id
WHERE v.company_id = @companyId
  AND v.state IN ('Posted','Reconciled')     -- Draft داخل مانده نمی‌آید
  AND vl.account_id = @accountId
  AND v.voucher_date <= @toDate;
```

### ۴.۲ تراز آزمایشی (جمع سطح انتخابی)

```sql
SELECT
  a.code, a.name, a.account_type, a.nature,
  SUM(vl.debit)  AS debit,
  SUM(vl.credit) AS credit
FROM accounts a
LEFT JOIN voucher_lines vl ON vl.account_id = a.id
LEFT JOIN vouchers v ON v.id = vl.voucher_id
  AND v.company_id = a.company_id
  AND v.state IN ('Posted','Reconciled')
  AND v.voucher_date BETWEEN @from AND @to
WHERE a.company_id = @companyId
  AND a.is_active
GROUP BY a.id, a.code, a.name, a.account_type, a.nature
ORDER BY a.code;
```

### ۴.۳ شماره بعدی سند

```sql
-- PerYearFrom1 / YearPrefix: حداکثر در همان سال مالی
SELECT COALESCE(MAX(v.voucher_no), 0) + 1
FROM vouchers v
WHERE v.company_id = @companyId
  AND v.fiscal_year_id = @fiscalYearId;

-- Continuous: حداکثر کل شرکت
SELECT COALESCE(MAX(v.voucher_no), 0) + 1
FROM vouchers v
WHERE v.company_id = @companyId;
```

**نکته:** این SELECT داخل `Transaction` با `LOCK TABLE vouchers IN EXCLUSIVE MODE` یا `SELECT … FOR UPDATE` روی ردیف شمارنده (در صورت افزودن جدول `voucher_counters`) — ساده‌تر: `pg_advisory_xact_lock(company_id)` برای جلوگیری از دو شماره یکسان در شبکه.

---

## ۵. ایندکس‌های خلاصه

| ایندکس | هدف |
|--------|-----|
| `uq_fy_one_active` | تک‌سال فعال |
| `uq_nr_active` | تک قانون شماره‌گذاری فعال |
| `uq_voucher_no` | یکتایی شماره در سال |
| `ix_voucher_date` | گزارش‌های بازه‌ای |
| `ix_vl_account` / `ix_vl_party` | دفتر روزنامه و مانده |
| `ix_audit_time` / `ix_audit_event` | لاگ ممیزی |

---

## ۶. داده اولیه (Seed)

1. سطرهای `permissions` کامل (مطابق ماتریس DESIGN.md).
2. `role_permissions` برای ۵ نقش.
3. کاربر پیش‌فرض `admin` (رمز اولیه در اولین اجرا تغییر اجباری).
4. شرکت نمونه + سال ۱۴۰۵ فعال + الگوی `YearPrefix`.
5. چارت حساب‌ها نمونه (دارایی، بدهی، حقوق صاحبان، درآمد، هزینه) — قابل جایگزینی.
6. طرف حساب نمونه: «صندوق»، «بانک ملت»، «مشتری نمونه».

---

## ۷. تصمیم‌های دیتابیسی

| موضوع | تصمیم فاز ۱ | دلیل |
|-------|-------------|------|
| تاریخ | یک ستون `DATE` شمسی | سادگی UI؛ تبدیل در Application |
| پول | `NUMERIC(18,2)` ریال | رایج حسابداری ایران |
| چندشرکتی | ستون `company_id` + فیلتر | بکاپ و گزارش ساده‌تر از DB جدا |
| Soft delete سند | فقط Draft قابل حذف | ردپای ممیزی |
| JSONB | فقط audit | انعطاف بدون شکستن schema |
| Full-text فارسی | فاز ۲ | فاز ۱ LIKE/search ساده |
