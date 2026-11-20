# 0005. Access control uses the `app` schema tables

- **Status:** Accepted; implemented 2026-11-20 on `ct/00-foundation`
- **Date:** 2026-11-20
- **Deciders:** Ralph Magat

## Context

The template resolves permissions and menus from its own `dbo` tables:

- `user_access`, `user_access_types`, `permissions`, `user_access_type_permissions`;
- `system_menus`, which repeats each menu row per access type.

CoreTrack already has these in the `app` schema (`references/database/Sql/App_Schema.sql`;
aligned and migrated by `01_App_Migration.sql`):

- `app.UserAccess`;
- `app.UserAccessTypes`, with a stable `AccessTypeCode`;
- `app.Permissions`, with 61 seeded codes;
- `app.UserAccessTypePermissions`;
- `app.SystemMenus` (one row per menu), plus the `app.UserAccessTypeMenus` map.

## Decision

CoreTrack's access control lives in the `app` schema tables. The template's `dbo` access
tables are not used.

## Alternatives considered

- **Keep the template's `dbo` tables beside `app`.** Rejected: two sources of truth for
  who may do what, and the CoreTrack data has already been migrated into `app`.

## Consequences

`CurrentUser`, `UserAccessRepository`, the System Configuration slice and the entities and
configurations for the `app` access tables now read `app.*`, mapped per ADR 0003. Grants
written to `app.*` (including the generator's, ADR 0004) take effect on the next request.
`IAuditableEntity` was merged into `IAuditableRecord` (INT `CreatedBy`/`UpdatedBy`).

Record-level access (scope by role, the senior-staff overlay) is a separate decision.
It builds on these tables and on each module's RBAC matrix.

## Implementation notes

Added 2026-11-20; the decision above is unchanged.

- **One seam.** `CurrentUser.GetAccessTypeCodesAsync`
  (`src/CAS.CoreTrack.Infrastructure/Identity/CurrentUser.cs`) is the only place that decides
  which access types a request acts as. Permissions, the menu tree and `verify_token` derive
  from it. Permissions are joined `UserAccess` -> `UserAccessTypes` ->
  `UserAccessTypePermissions` -> `Permissions`, all `IsActive`, memoised per request only.
- **System Configuration** (`SystemMenus`, `UserAccesses`, `UserAccessTypes` services) is
  gated by `systemsettings.view/create/edit/delete`, replacing the old `systemmenu.*`,
  `useraccess.*` and `useraccesstype.*` codes.
- **Agent fallback is employee-only.** A login with no active `UserAccess` row is treated as
  Agent (App_Schema section 2.4) only when it resolves to an HRIS employee; other logins get
  no access. Offboarding by `is_active` is still not enforced on the grant query (see
  `docs/SECURITY-NOTES.md`).
