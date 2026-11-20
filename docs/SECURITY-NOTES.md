# Security Notes

Findings from a whole-branch security review of the backend foundation, plus two
findings raised earlier against the infrastructure layer.

**None of these are fully fixed** (the High item is partly resolved). They are recorded so that whoever builds on this
template decides deliberately rather than inheriting them unknowingly. Each entry
says what the actual exposure is, and why it was left alone.

Two things worth knowing before reading:

- Several findings are properties of the **existing CAS platform** that this
  template deliberately carries forward. Changing them is a platform migration
  affecting every system that reads the shared super-application database — not a
  change this template can make on its own.
- A separate list at the end records what the review checked and found **clean**.
  That half matters too: it tells you which attack surfaces have already been
  looked at, so you do not spend the effort twice.

---

## High

### `user_access` revocation is only partly effective (partly resolved 2026-11-20)

**Resolved:** access now reads the `app.*` tables (ADR 0005). Every `[HasPermission]`
request queries `app.UserAccess` and the grants through `CurrentUser`
(`UserAccess` -> `UserAccessTypes` -> `UserAccessTypePermissions` -> `Permissions`, every
row `IsActive`), once per request and not cached across requests. Deactivating a grant,
an access type or a permission therefore takes effect on the caller's next request, even
while their token is still alive.

**What remains:**

- For an **employee** login, deactivating every grant does not revoke access: with no
  active row the user is treated as Agent ("no row = Agent", App_Schema section 2.4) and
  keeps the Agent permissions. A client or unknown login with no active row gets nothing.
- Offboarding still depends on the login's `is_active`. Only the Agent fallback (employee
  resolution) reads it. An inactive login that still has active grants keeps those
  permissions, because the grant query does not look at the login. Deactivate the grants
  as well as the login.

**Why the rest was not fixed:** closing it means the permission query must also check the
login's `is_active`/`is_lock_out`, and the Agent fallback needs an explicit "revoked"
state distinct from "no row". Both are decisions for the platform owner.

`docs/CONVENTIONS.md` describes the per-request check in "Access control reads the `app`
schema".

---

## Medium

### Shared `CoreAgileSystem` audience with unscoped permission strings

Tokens are issued for a shared audience rather than per-system, and permission
strings (`category.edit`) carry no system scope. A token minted for one CAS
system presents the same audience to another, and identically-named permissions
mean the same thing everywhere.

**This affects every system generated from this template** — it is the finding
with the widest blast radius here. Scoping either the audience or the permission
namespace closes it, and both are platform-level changes.

### `is_active` and `is_lock_out` are mapped but never consulted

Both columns exist on the account entity and are mapped by EF, but no
authorization path reads either. Locking or deactivating an account in the
super-application database has no effect on API access.

Closely related to the High finding above, and most cheaply fixed alongside it —
whatever handler consults `user_access` should consult these at the same time.

### AES-CBC without integrity protection on connection-string ciphertext

Stored connection strings are encrypted with AES-CBC and no MAC. CBC without
integrity is malleable: an attacker with **write** access to the
`database_connections` table can tamper with ciphertext rather than merely read
it.

This is distinct from the accepted key-placement finding below, which concerns
read access. An authenticated-encryption mode (AES-GCM) would close it, at the
cost of a migration for existing rows.

### Validation is opt-in by convention, with MVC's implicit `[Required]` suppressed

FluentValidation runs only where a validator exists, and the project disables
MVC's implicit `[Required]` inference on non-nullable reference types. A DTO
shipped without a validator is therefore **not** validated — and nothing fails
loudly to tell you so.

`verify-templates.mjs` guarantees generated modules have validators. Hand-written
DTOs have no such guarantee.

---

## Low

- **Unbounded `Search` length.** `DataTableRequest.Search` has no maximum. Paging
  is bounded, so the impact is query cost rather than result size.
- **`LoginCredential.Password` is mapped with no consumer and no `[JsonIgnore]`.**
  Confirmed at `Domain/Entities/SuperApplication/LoginCredential.cs:8`. Nothing
  currently serializes this entity, but in a Mapster-by-convention codebase a
  future projection could pick the property up silently. Either annotate it or
  drop it from the entity.
- **`TrustServerCertificate=True` is the only connection-string example given**
  (`README.md:131`, `docs/CONVENTIONS.md:232`). It disables certificate
  validation, and examples get copied into production.
- **`ICurrentUser.Email` is always null.** `CurrentUser.cs:20` reads
  `FindFirst("email")`, but `MapInboundClaims` is not set and defaults to `true`,
  so inbound `email` claims are renamed to the long `ClaimTypes.Email` URI before
  that lookup runs. The property silently returns null rather than failing.
  Fix by setting `MapInboundClaims = false` or by reading the mapped claim type.
- **No HSTS.** No `UseHsts()` anywhere in the pipeline.
- ~~`CoreTrack` literal with no rewriter~~ — **resolved.** `tools/init-project.mjs`
  now rewrites this token during instantiation (`init-project.mjs:78`).

---

## Acknowledged platform-inherited findings

Raised against the infrastructure layer and accepted without code change, because
both are properties of the existing CAS platform that this template was
explicitly designed to carry forward.

### The AES key lives beside the ciphertext it decrypts

`DbManagerEncryptionKey` is stored in `application_settings`, in the **same**
super-application database as the `database_connections` ciphertext. Anyone who
can read that database holds both halves.

The encryption therefore defends against a leaked backup or a casual `SELECT` —
not against compromise of the database itself. Relocating the key to a KMS,
DPAPI, or an environment variable would break every other CAS system reading the
same shared database.

### Decrypted secrets are returned as ordinary strings

`ApplicationSettingsService.GetValue` returns decrypted values (for example
`AzureAdClientSecret`) as plain strings with no redaction wrapper, so a careless
caller can log one. `GetRequiredValue`'s exception message also names the missing
setting.

Both shapes are inherited. This template does at least omit the reference
repository's `EnableSensitiveDataLogging()`, which was deliberately not carried
into `AddInfrastructure`.

---

## Verified clean

The same review checked these and found no issue. Recorded so the work is not
repeated:

- **Dynamic-LINQ injection is genuinely closed** — the search term binds as a
  `ConstantExpression`, and sort columns resolve against a server-owned
  allow-list rather than client input.
- No raw SQL anywhere.
- JWT validation is complete, with nothing left defaulted open.
- `CurrentUser` fails closed on every claim shape.
- No user-impersonation surface.
- Error responses leak nothing — the unhandled branch returns only a trace id.
- Logging is not a secret sink.
- No secrets committed.
- CORS is environment-split and denies by default.
- Paging is bounded.
- Mass assignment is closed on write paths.

---

## If you act on one thing

The High finding and the two `is_active`/`is_lock_out` gaps are the same problem
wearing three hats: **this system trusts a token and never re-checks the account
behind it.** One handler consulting `user_access`, `is_active`, and `is_lock_out`
closes all three. The cost is a database round-trip per request, which is exactly
the tradeoff worth deciding deliberately rather than by default.
