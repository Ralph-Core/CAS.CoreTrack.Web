# 0005. Access control uses the `app` schema tables

- **Status:** Accepted (code not yet moved)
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

The following still read the `dbo` tables and must move to `app.*`, mapped per ADR 0003:

- `CurrentUser` (permissions);
- `UserAccessRepository` (logged-in user and menu tree);
- the System Configuration slice (services, DTOs, client);
- the entities and configurations for `UserAccess`, `UserAccessType`, `Permission`,
  `UserAccessTypePermission` and `SystemMenu`, plus a new `UserAccessTypeMenu`.

Until that work is done, grants written to `app.*` (including the generator's, ADR 0004)
have no effect on the running API. The move should also merge `IAuditableEntity` into
`IAuditableRecord`.

Record-level access (scope by role, the senior-staff overlay) is a separate decision.
It builds on these tables and on each module's RBAC matrix.
