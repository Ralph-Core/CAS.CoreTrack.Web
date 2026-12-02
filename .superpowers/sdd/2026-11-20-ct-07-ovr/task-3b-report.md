# Task 3b report: OVR admin setup

Status: DONE. Build 0 warnings / 0 errors; `dotnet test` 1967 passed (1923 + 44 new).

## Routes and permissions (controller `OvrSettingsController`, base `api/ovr-settings`)
- Lists `violation-types`, `offense-levels`, `sanction-types`, `offense-items`: GET list (`ovrsettings.view`, all rows incl. retired, display order), GET `{id}` (view), POST (`ovrsettings.create`), PUT `{id}` (`ovrsettings.edit`, reactivate with `isActive: true`), DELETE `{id}` (`ovrsettings.delete`, retires: IsActive = 0, ADR 0002).
- Maps: GET/POST `level-map`, DELETE `level-map/{mapId}`; GET/POST `sanction-map`, DELETE `sanction-map/{mapId}` (view / create / delete; map rows have nothing to edit). Neither map table has IsActive, so remove is a real delete.
- Admin check: every service method (reads included, my choice: the report form reads options through `GET /cascade`) calls `ICurrentUser.IsRealAdminAsync` via `OvrSetupAccess.EnsureOvrSetupAdminAsync` -> 409 "Only an Administrator can maintain the OVR setup." Preview (ADR 0007): the real type stays ADMIN, writes are refused by `PreviewReadOnlyMiddleware` because no action is `[ReadDuringPreview]` (asserted by a test). Reads work during preview.

## Rule -> enforcement -> test
- BR-OVR-006 Admin only: `OvrSetupAccess`, `OvrSetupService`, `OvrSetupMapService` -> `BR_OVR_006_setup_is_admin_only` (26 calls, non-Admin TL: 409, tables unchanged), `..._admin_can_read_and_write_and_the_audit_is_stamped`, `OvrSettingsEndpointTests` (permission per verb, no ReadDuringPreview, route).
- Codes required / trimmed / unique across all rows (retired too), 409 not SQL error; migrated codes editable: `..._code_is_trimmed_and_unique_even_against_a_retired_row`, `..._migrated_code_stays_editable_...`, `..._item_code_is_unique_within_its_violation_and_level_only`, `..._code_and_name_are_required` (validators).
- Availability: `..._delete_retires_the_row_and_edit_reactivates_it`, `..._missing_row_is_404`.
- Composite FK: `..._item_needs_its_violation_level_pair_in_the_map`, `..._others_item_has_no_violation_only_when_...`, `..._item_refuses_a_missing_or_retired_...`, `..._retired_item_can_be_edited_in_place_...`, `..._level_map_add_is_unique_...`, `..._removing_a_pair_that_still_has_items_or_sanction_rules_is_409`, `..._sanction_map_needs_the_pair_...`, `..._map_lists_carry_the_names`.

## TDD
Tests and DTO/interface skeleton written first. Implementation was written before the first run (I did not capture a separate not-implemented RED). RED proof afterwards: with the guard disabled (`if (false && ...)`) `BR_OVR_006_setup_is_admin_only` failed on the Create/Update/Get/Add/Remove calls; restored, then GREEN: 44/44 new, 1967/1967 full.

## Decisions / notes
- Missing or retired referenced ids = 409 (CONVENTIONS). An unchanged reference on an edit is not re-checked for "available" (a retired item can be edited/reactivated). Unmapped pair = 409 "not mapped".
- Item violation may be null only for a level's "Others" item (`requiresExplanation`), matching the migrated data and the cascade; otherwise 409. Level is required on items.
- Old portal has no OVR settings screens, so DisplayOrder follows siblings: optional, >= 0, null sorts last.
- Codes compared case-insensitively (SQL Server collation); stored trimmed, case kept.
- Test harness: `ScorecardDb` now stubs `ICurrentUser.IsRealAdminAsync` from the session's access types (ADMIN) since it has no preview.
- Lists are plain arrays (dozens of rows), not DataTables.
- Mapping by projection expressions (renamed fields), not Mapster.

## API shapes (JSON camelCase)
- Violation type: `{id, code, name, description, requiresExplanation, displayOrder, isActive}`; create body without `isActive`, update body with it.
- Offense level: `{id, code, name, displayOrder, isActive}`. Sanction type: `{id, code, name, description, displayOrder, isActive}`.
- Offense item: `{id, violationTypeId, violationName, offenseLevelId, offenseLevelName, code, name, description, requiresExplanation, displayOrder, isActive}`; create/update body: `violationTypeId (nullable), offenseLevelId, code, name, description, requiresExplanation, displayOrder[, isActive]`.
- Level map `{mapId, violationTypeId, violationName, offenseLevelId, offenseLevelName}`; sanction map adds `sanctionTypeId, sanctionName`. POST bodies are the id fields only.
- Errors: 400 validation, 404 missing row, 409 (not Admin, duplicate/retired code, unmapped pair, retired/missing reference, pair still in use).

## Hand-off (AGENT-WORKFLOW section 3)
- frontend-engineer: build setup pages on the routes above; permission strings `ovrsettings.view|create|edit|delete`; show the menu only to ADMIN.
- database-engineer: `ovrsettings.*` rows and ADMIN-only grants need to be scripted (not done here); no schema change needed.
- security-auditor: review the real-Admin guard on reads and writes.
- code-reviewer: after 3c.

Files: Application/Features/Ovr/{IOvrSetupService,OvrSetupAccess,OvrSetupDtos,OvrSetupMapService,OvrSetupService,OvrSetupValidators}.cs; Web.Server/Controllers/OvrSettingsController.cs; tests Ovr/{OvrSetupTests,OvrSettingsEndpointTests}.cs; Scorecard/ScorecardDb.cs; docs/modules/ovr.md.
