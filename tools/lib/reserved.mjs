/**
 * What remove-module.mjs must never delete: everything CoreTrack's foundation owns.
 * One list, imported by remove-module.mjs and naming.selfcheck.mjs, so the guard and its
 * self-check cannot drift. Explicit on purpose (auditable); module plans add their names
 * here only if they become core.
 *
 * Covers the CurrentApplication entities (Domain/Entities/CurrentApplication/Tables, App,
 * Views) and the foundation feature folders, controllers and client features. The
 * SuperApplication entities are outside the remover's targets (it only looks under
 * CurrentApplication/Tables), so they are not listed.
 */

/** Singular entity names (matched against deriveNames().Entity). */
export const RESERVED_ENTITIES = [
  "UserAccess", "UserAccessType", "Permission", "UserAccessTypePermission", "SystemMenu",
  "UserAccessTypeMenu", "EmployeeSavedSignature", "RosterTeam", "EmployeeRoster",
  "SavedSignature", "SystemSetting", "AuditLog",
  // View entities live under Views/, which the remover does not target; listed so a
  // same-named feature folder or controller cannot be removed either.
  "VwCombinedUserInformation", "VwEvrShiftAttendanceLog", "VwEvrTraineeEmployee",
  "VwOperationEmployee", "VwStaffing",
];

/**
 * Feature-folder / controller-stem / client-folder names (matched against
 * deriveNames().Entities, i.e. what --plural controls). Listed from the actual tree:
 * Application/Features/*, Web.Server/Controllers/*Controller.cs, client src/features/*.
 */
export const RESERVED_FEATURE_NAMES = [
  "Authentication", "Health", "SavedSignatures", "SystemMenus", "UserAccess", "UserAccesses",
  "UserAccessTypes", "system-configuration",
];

/** Repo-relative paths the remover must never resolve to (the backstop check). */
export const RESERVED_PATHS = [
  ...["Authentication", "SavedSignatures", "SystemMenus", "UserAccesses", "UserAccessTypes"].map(
    (f) => `src/CAS.CoreTrack.Application/Features/${f}`,
  ),
  ...["Authentication", "Health", "SavedSignatures", "SystemMenus", "UserAccess", "UserAccessTypes"].map(
    (c) => `src/CAS.CoreTrack.Web.Server/Controllers/${c}Controller.cs`,
  ),
  "src/cas.coretrack.web.client/src/features/system-configuration",
  ...RESERVED_ENTITIES.flatMap((e) => [
    `src/CAS.CoreTrack.Domain/Entities/CurrentApplication/Tables/${e}.cs`,
    `src/CAS.CoreTrack.Domain/Entities/CurrentApplication/Tables/App/${e}.cs`,
    `src/CAS.CoreTrack.Infrastructure/Persistence/Configurations/CurrentApplication/Tables/${e}Configuration.cs`,
    `src/CAS.CoreTrack.Infrastructure/Persistence/Configurations/CurrentApplication/Tables/App/${e}Configuration.cs`,
  ]),
];

const norm = (p) => p.split(String.fromCharCode(92)).join("/").replace(/\/+$/, "").toLowerCase();
const lower = (list) => new Set(list.map((x) => x.toLowerCase()));

const entities = lower(RESERVED_ENTITIES);
const features = lower(RESERVED_FEATURE_NAMES);
const paths = new Set(RESERVED_PATHS.map(norm));

/** Case-insensitive: is this singular entity name reserved? */
export const isReservedEntity = (name) => entities.has(name.toLowerCase());
/** Case-insensitive: is this plural / feature name reserved? (entities count too) */
export const isReservedFeature = (name) => features.has(name.toLowerCase()) || entities.has(name.toLowerCase());
/** Case-insensitive: does this repo-relative path name a reserved file or folder? */
export const isReservedPath = (relative) => paths.has(norm(relative));
