# PigFarmAI Constitution

## Core Principles

### I. Separation of Duties & 4-Role RBAC (NON-NEGOTIABLE)
- The system enforces four distinct roles: `ADMIN`, `CHUTRAI`, `QUANLY`, and `NHANVIEN`.
- **`ADMIN` isolation:** `ADMIN` MUST only manage accounts, roles, login/AI activity logs, and AI runtime settings; `ADMIN` MUST NOT access livestock data, livestock notifications, or livestock audit logs (`IsAdminRestrictedAsync`).
- **4-eyes approval:** `QUANLY` MUST NOT approve or reject tickets they created themselves, nor approve/reject/cancel `CHUTRAI`-only tickets (`MO_LO`, `XUAT_BAN`, `DIEU_CHINH`, mortality care tickets, weekly-feed care tickets).
- **Hierarchical assignment:** `CHUTRAI` assigns/hands over `QUANLY`; `QUANLY` assigns/hands over `NHANVIEN` only on actively assigned batches.

### II. Active Assignment Enforcement for Write Operations (NON-NEGOTIABLE)
- `CHUTRAI` has farm-wide read/write authority.
- `QUANLY` may retain read-only historical visibility after an assignment ends (`GetPermittedLoIdsAsync`), but ALL write, approval, shift-closing, and assignment-management actions MUST require an active assignment (`CanManageLoAsync` / `GetActiveManagedLoIdsAsync`).
- `NHANVIEN` read and write access MUST be scoped strictly to active assignments (`TuLuc <= now && (DenLuc == null || DenLuc > now)`).

### III. Ledger-First Stock Integrity & Immutable Audit Trail (NON-NEGOTIABLE)
- Live pig stock MUST be derived from `SoPhatSinhs` (opening `MO_LO`, mortality `CHET`, sale `XUAT_BAN`, and reversal entries `DaoButToan`), never mutated directly on batch profiles.
- Official (`CHINH_THUC`) tickets MUST NOT be edited or deleted directly; corrections MUST use `DIEU_CHINH` reversal tickets inside a database transaction with stock-timeline non-negative validation.
- Closed daily shifts (`NhatKyNgay.ChotLuc != null`) and locked monthly periods (`KyKhoa`) MUST block ledger-affecting writes until explicitly reopened with an audited reason.

### IV. Biosecurity & Barn Capacity Integrity
- One active barn MUST host at most one active batch at a time (`BR-01`).
- A batch MUST be opened (`MO_LO`) at most once; opening count MUST be `> 0` and MUST NOT exceed the sum of active barn capacities assigned to the batch.
- Sum of active barn capacities MUST NOT exceed configured total farm capacity (`CauHinhHeThong.SucChuaTongTrai`, default `2,000`).

### V. Read-Only, Role-Scoped AI Assistant
- The AI Assistant (`TroLyAI`) MUST remain strictly read-only, compute authoritative farm metrics on the server, filter all context and citations by the caller's role and batch scope, and MUST NEVER expose passwords, OTPs, API keys, tokens, or connection strings.

## Technology Stack & Architecture Constraints
- **Primary Language & Runtime:** C# on ASP.NET Core 10.0 MVC + Razor Pages, Entity Framework Core, SQL Server, ASP.NET Core Identity.
- **Security:** Anti-forgery tokens on all state-changing POST endpoints, URL-level authorization on every controller action (never UI-only hiding), and safe local-URL validation on redirects.
- **Verification:** Changes MUST build cleanly (`0 Warning / 0 Error`) and pass `tests/PigFarmAI.Checks` (`Program.cs`, SQL regression checks, and HTTP workflow checks where applicable).

## Governance
- This constitution reflects the canonical rules in `docs/DAC_TA_HE_THONG.md` and supersedes ad-hoc assumptions during `/speckit-analyze` and `/speckit-implement`.
- Any change to role boundaries, 4-eyes rules, or ledger immutability requires explicit user approval and corresponding updates to both `docs/DAC_TA_HE_THONG.md` and `tests/PigFarmAI.Checks`.

**Version**: 1.0.0 | **Ratified**: 2026-12-08 | **Last Amended**: 2026-12-08
