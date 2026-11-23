import { decodeToken } from "@shared/lib/jwt";
import type { PreviewCode } from "@shared/coretrack/lib/preview";

/** A JWT-shaped token: base64url header.payload.signature. The signature is not
 *  verified anywhere in the client — only the server checks it — so a fixed
 *  placeholder is honest here rather than misleading. */
function encodeSegment(value: object): string {
  return btoa(JSON.stringify(value)).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");
}

/**
 * Two fixture roles, because a single all-permissions token leaves the client's
 * permission-denial code unexecuted: `<Can>`'s fallback branch and
 * `PermissionGuard`'s message branch only render for a user who lacks something.
 *
 * `readonly` carries `systemsettings.view` only, so a mocked run hides every create/edit/delete
 * control on the System Configuration page (`<Can>`) while the page itself still renders.
 * It also lacks `global.view`, so Home shows its no-permission empty state (another denial branch).
 */
export const MOCK_ROLE_PERMISSIONS = {
  full: [
    "global.view",
    "systemsettings.view", "systemsettings.create", "systemsettings.edit", "systemsettings.delete",
    "savedsignature.view", "savedsignature.create", "savedsignature.delete",
  ],
  readonly: ["systemsettings.view"],
} as const;

export type MockRole = keyof typeof MOCK_ROLE_PERMISSIONS;

/** Selected by VITE_MOCK_ROLE; anything but "readonly" (including unset) means full. */
export const MOCK_ROLE: MockRole =
  import.meta.env.VITE_MOCK_ROLE === "readonly" ? "readonly" : "full";

/** Comma-separated, exactly as the identity server issues the `permissions` claim. */
export const MOCK_PERMISSIONS = MOCK_ROLE_PERMISSIONS[MOCK_ROLE].join(",");

/** Marks a token as one this file issued. A real token has a real signature here. */
const MOCK_SIGNATURE = "mock-signature-not-verified-by-the-client";

export const MOCK_TOKEN = [
  encodeSegment({ alg: "RS256", typ: "JWT" }),
  encodeSegment({
    user_id: "1",
    email: "developer@onecoredevit.com",
    permissions: MOCK_PERMISSIONS,
    exp: Math.floor(Date.now() / 1000) + 60 * 60 * 8,
  }),
  MOCK_SIGNATURE,
].join(".");

/**
 * True for a token this file issued whose `permissions` claim no longer matches the
 * current VITE_MOCK_ROLE — a leftover from the previous role. Without this, changing
 * VITE_MOCK_ROLE would appear to do nothing, because `main.tsx` seeds a token only when
 * localStorage has none. Anything with a different signature segment is treated as a
 * real token and is never reported stale, so it is never clobbered.
 */
export function isStaleFixtureToken(token: string): boolean {
  if (token.split(".")[2] !== MOCK_SIGNATURE) return false;
  return decodeToken(token)?.permissions !== MOCK_PERMISSIONS;
}

export const mockUser = {
  userId: 1,
  referenceId: 1001,
  firstName: "Template",
  lastName: "Developer",
  email: "developer@onecoredevit.com",
  fullName: "Template Developer",
  departmentId: 1,
  accessTypes: ["ADMIN"],
  userAccessId: 1,
  accessType: "Administrator",
  // The client reads permissions from this payload, not from the token claim, so this
  // is what VITE_MOCK_ROLE actually switches. The claim below is kept in step only so
  // isStaleFixtureToken can still detect a token left over from the other role.
  permissions: MOCK_ROLE_PERMISSIONS[MOCK_ROLE],
  // Admin role previews. Only the full role may preview, so the readonly role shows the
  // profile menu without the preview options.
  preview: null as PreviewCode | null,
  canPreview: MOCK_ROLE === "full",
};

/**
 * What verify_token answers while the full-role fixture Admin previews a role. As on the
 * server, the previewed type's permissions are intersected with the Admin's own; Agent and
 * HR are both granted `global.view` and the fixture Admin holds it, so both previews keep
 * it (and nothing else: the systemsettings grants are not theirs).
 */
export const mockPreviewUser: Record<
  PreviewCode,
  { accessTypes: string[]; accessType: string; permissions: string[]; preview: PreviewCode }
> = {
  AGENT: { accessTypes: ["AGENT"], accessType: "Agent", permissions: ["global.view"], preview: "AGENT" },
  HR_PERSONNEL: {
    accessTypes: ["HR_PERSONNEL"],
    accessType: "HR Personnel",
    permissions: ["global.view"],
    preview: "HR_PERSONNEL",
  },
};

interface MockMenuRow {
  menuId: number;
  menuName: string;
  path: string;
  icon: string | null;
  parentId: number | null;
  isParent: boolean;
  isSubParent: boolean;
}

/** The 26 rows of references/database/Sql/App_Menus_And_Grants.sql, in its order. */
const MENU_ROWS: MockMenuRow[] = [
  ["Overview", "#overview", null, null, true, false],
  ["Dashboard", "/", "#overview", null, false, false],
  ["Performance", "#performance", null, null, true, false],
  ["Scorecard", "/scorecards", "#performance", null, false, false],
  ["Performance Evaluation", "/performance-evaluations", "#performance", null, false, false],
  ["Coaching", "/coaching", "#performance", null, false, false],
  ["PIP", "/pips", "#performance", null, false, false],
  ["Compliance", "#compliance", null, null, true, false],
  ["Violation Reports", "/violation-reports", "#compliance", null, false, false],
  ["Policies", "/policies", "#compliance", null, false, false],
  ["File Manager", "/file-manager", "#compliance", null, false, false],
  ["Analytics & training", "#analytics-training", null, null, true, false],
  ["SFR3 Analytic Dashboard", "/sfr3-analytics", "#analytics-training", null, false, false],
  ["Trainee Attendance", "/trainee-attendance", "#analytics-training", null, false, true],
  ["Attendance Tracker", "/trainee-attendance/tracker", "/trainee-attendance", null, false, false],
  ["Violation Reports", "/trainee-attendance/violation-reports", "/trainee-attendance", null, false, false],
  ["Certification Summary", "/trainee-attendance/certification-summary", "/trainee-attendance", null, false, false],
  ["Roster", "/trainee-attendance/roster", "/trainee-attendance", null, false, false],
  ["Team Roster", "/trainee-attendance/team-roster", "/trainee-attendance", null, false, false],
  ["Team Violation Reports", "/trainee-attendance/team-violation-reports", "/trainee-attendance", null, false, false],
  ["My EVRs", "/trainee-attendance/my-evrs", "/trainee-attendance", null, false, false],
  ["Rule Settings", "/trainee-attendance/rule-settings", "/trainee-attendance", null, false, false],
  ["Administration", "#administration", null, null, true, false],
  ["Announcements", "/announcements", "#administration", null, false, false],
  ["System Settings", "/system-settings", "#administration", "settings", false, false],
  ["System Configuration", "/system-configuration", "#administration", "settings", false, false],
].map(([menuName, path, parentPath, icon, isParent, isSubParent], index, rows) => ({
  menuId: index + 1,
  menuName: menuName as string,
  path: path as string,
  icon: icon as string | null,
  parentId: parentPath ? rows.findIndex((row) => row[1] === parentPath) + 1 : null,
  isParent: isParent as boolean,
  isSubParent: isSubParent as boolean,
}));

/** Menu grants per access type, from the same seed. ADMIN has every row. */
const MENU_GRANTS: Record<"ADMIN" | PreviewCode, ReadonlySet<string>> = {
  ADMIN: new Set(MENU_ROWS.map((row) => row.path)),
  AGENT: new Set([
    "#overview", "/", "#performance", "/scorecards", "/performance-evaluations", "/coaching", "/pips",
    "#compliance", "/violation-reports", "/policies", "#analytics-training", "/trainee-attendance",
    "/trainee-attendance/my-evrs",
  ]),
  HR_PERSONNEL: new Set(["#performance", "/performance-evaluations"]),
};

export interface MockMenu extends MockMenuRow {
  subMenus: MockMenu[];
}

/** The same nesting as UserAccessRepository.GetUserMenusAsync: children under parents, API order. */
export function mockMenusFor(accessType: "ADMIN" | PreviewCode): MockMenu[] {
  const granted = MENU_ROWS.filter((row) => MENU_GRANTS[accessType].has(row.path));
  const byId = new Map(granted.map((row) => [row.menuId, { ...row, subMenus: [] as MockMenu[] }]));
  for (const menu of byId.values()) {
    if (menu.parentId !== null) byId.get(menu.parentId)?.subMenus.push(menu);
  }
  return [...byId.values()].filter((menu) => menu.parentId === null || !byId.has(menu.parentId));
}



/**
 * GET /api/dashboard/home: one built module (Scorecard), the rest not built yet. Keys, titles and
 * routes are DashboardModuleCatalog's, in its order; tile labels and values follow HomeService
 * (awaiting total, modules with a count above 0, recent items listed).
 */
export const mockHome = {
  firstName: "Ralph",
  awaitingTotal: 3,
  tiles: [
    { label: "Awaiting your signature", value: 3 },
    { label: "Modules with items waiting", value: 1 },
    { label: "Recent updates", value: 2 },
  ],
  modules: [
    { key: "scorecard", title: "Scorecard", awaitingCount: 3, route: "/scorecards" },
    { key: "performance-evaluation", title: "Performance Evaluation", awaitingCount: null, route: "/performance-evaluations" },
    { key: "coaching", title: "Coaching", awaitingCount: null, route: "/coaching" },
    { key: "pip", title: "PIP", awaitingCount: null, route: "/pips" },
    { key: "ovr", title: "Violation", awaitingCount: null, route: "/violation-reports" },
    { key: "evr", title: "Attendance EVR", awaitingCount: null, route: "/trainee-attendance/my-evrs" },
    { key: "policy", title: "Policy Documents", awaitingCount: null, route: "/policies" },
  ],
  recent: [
    { module: "scorecard", moduleTitle: "Scorecard", recordId: 12, subjectName: "Ana Reyes", action: "Signed", at: "2026-11-20T09:15:00" },
    { module: "scorecard", moduleTitle: "Scorecard", recordId: 11, subjectName: "Ben Cruz", action: "Submitted", at: "2026-11-19T16:40:00" },
  ],
};
