import { HttpResponse, http } from "msw";
import type {
  LevelMapBody, OffenseItemBody, OffenseItemDto, SanctionMapBody, SetupListBody, SetupListDto,
} from "@features/violationReports/setup/types";
import { MOCK_ROLE, mockUser } from "./fixtures";
import { store, type StoredItem, type StoredList } from "./ovrSetupStore";

/**
 * Mirrors OvrSettingsController (`api/ovr-settings`, BR-OVR-006) for UI work: the DTO shapes, the envelope, retired rows kept
 * in the lists, retire = IsActive false, reactivate by PUT, real deletes for the two maps, 400 keys (`Code`, `Name`,
 * `DisplayOrder`), 404 for a missing row, and the 409s (not an Administrator, code already exists, retired code cannot be reused,
 * pair not mapped, pair still in use, missing or retired reference). Shape only; the contract is checked against the API.
 * It shares `ovrSetupStore` with the report form's cascade, so a change here shows there.
 *
 * Dev: `sessionStorage["coretrack.mock.ovrActAs"] = "2001"` makes these answer as that (non-Admin) employee: every call 409s.
 */
const base = "/api/ovr-settings";
const ADMIN = mockUser.referenceId;
const viewer = () => Number(sessionStorage.getItem("coretrack.mock.ovrActAs")) || ADMIN;

const ok = <T,>(data?: T, message = "") => HttpResponse.json({ isSuccess: true, message, data });
const fail = (status: number, message: string, errors?: Record<string, string[]>) => HttpResponse.json({ isSuccess: false, message, errors }, { status });
const notFound = (what: string, id: unknown) => fail(404, `${what} with id ${String(id)} was not found.`);
const conflict = (message: string) => fail(409, message);

/** No ovrsettings permission (HR, readonly role) is a 403; a real non-Admin is the server's 409 (reads included). */
function gate(): Response | undefined {
  if (MOCK_ROLE !== "full") return fail(403, "You do not have permission to perform this action.");
  return viewer() === ADMIN ? undefined : conflict("Only an Administrator can maintain the OVR setup.");
}

const byOrder = <T extends { displayOrder: number | null; name: string }>(a: T, b: T) =>
  (a.displayOrder ?? Number.MAX_SAFE_INTEGER) - (b.displayOrder ?? Number.MAX_SAFE_INTEGER) || a.name.localeCompare(b.name);

interface Kind {
  path: string;
  label: string;
  rows: () => StoredList[];
  description: boolean;
  explanation: boolean;
}

const KINDS: Kind[] = [
  { path: "violation-types", label: "violation type", rows: () => store.violations, description: true, explanation: true },
  { path: "offense-levels", label: "offense level", rows: () => store.levels, description: false, explanation: false },
  { path: "sanction-types", label: "sanction type", rows: () => store.sanctions, description: true, explanation: false },
];

const listDto = (kind: Kind, r: StoredList): SetupListDto => ({
  id: r.id, code: r.code, name: r.name, displayOrder: r.displayOrder, isActive: r.isActive,
  ...(kind.description ? { description: r.description } : {}),
  ...(kind.explanation ? { requiresExplanation: r.requiresExplanation === true } : {}),
});

const nameOf = (rows: StoredList[], id: number | null) => rows.find((r) => r.id === id)?.name;
const itemDto = (i: StoredItem): OffenseItemDto => ({
  id: i.id, violationTypeId: i.violationId, violationName: nameOf(store.violations, i.violationId),
  offenseLevelId: i.levelId, offenseLevelName: nameOf(store.levels, i.levelId),
  code: i.code, name: i.name, description: i.description, requiresExplanation: i.requiresExplanation,
  displayOrder: i.displayOrder, isActive: i.isActive,
});

/** `FluentValidation` of the setup requests: code and name required, display order not negative. */
function fieldErrors(body: { code?: string; name?: string; displayOrder?: number | null }): Record<string, string[]> | undefined {
  const errors: Record<string, string[]> = {};
  if (!body.code?.trim()) errors.Code = ["Code is required."];
  if (!body.name?.trim()) errors.Name = ["Name is required."];
  if (body.displayOrder != null && body.displayOrder < 0) errors.DisplayOrder = ["Display order cannot be negative."];
  return Object.keys(errors).length > 0 ? errors : undefined;
}

/** The code is unique across every row, retired ones too (`scope` is the violation + level for an item). */
function codeConflict(rows: StoredList[], code: string, label: string, selfId?: number, scope = ""): string | undefined {
  const same = rows.filter((r) => r.id !== selfId && r.code.toLowerCase() === code.trim().toLowerCase());
  if (same.length === 0) return undefined;
  return same.some((r) => r.isActive)
    ? `A ${label} with code '${code.trim()}' already exists${scope}.`
    : `Code '${code.trim()}' belongs to a retired ${label}${scope} and cannot be reused.`;
}

function kindHandlers(kind: Kind) {
  const url = `${base}/${kind.path}`;
  const apply = (r: StoredList, b: SetupListBody) => {
    r.code = b.code.trim();
    r.name = b.name.trim();
    r.displayOrder = b.displayOrder ?? null;
    if (kind.description) r.description = b.description?.trim() || undefined;
    if (kind.explanation) r.requiresExplanation = b.requiresExplanation === true;
  };
  return [
    http.get(url, () => gate() ?? ok([...kind.rows()].sort(byOrder).map((r) => listDto(kind, r)))),
    http.post(url, async ({ request }) => {
      const denied = gate();
      if (denied) return denied;
      const body = (await request.json()) as SetupListBody;
      const errors = fieldErrors(body);
      if (errors) return fail(400, "One or more validation errors occurred.", errors);
      const clash = codeConflict(kind.rows(), body.code, kind.label);
      if (clash) return conflict(clash);
      const created: StoredList = { id: store.nextId++, code: "", name: "", displayOrder: null, isActive: true };
      apply(created, body);
      kind.rows().push(created);
      return ok(listDto(kind, created), `Created ${kind.label}.`);
    }),
    http.put(`${url}/:id`, async ({ request, params }) => {
      const denied = gate();
      if (denied) return denied;
      const row = kind.rows().find((r) => r.id === Number(params.id));
      if (!row) return notFound(kind.label, params.id);
      const body = (await request.json()) as SetupListBody;
      const errors = fieldErrors(body);
      if (errors) return fail(400, "One or more validation errors occurred.", errors);
      const clash = codeConflict(kind.rows(), body.code, kind.label, row.id);
      if (clash) return conflict(clash);
      apply(row, body);
      row.isActive = body.isActive !== false;
      return ok(listDto(kind, row), `Updated ${kind.label}.`);
    }),
    http.delete(`${url}/:id`, ({ params }) => {
      const denied = gate();
      if (denied) return denied;
      const row = kind.rows().find((r) => r.id === Number(params.id));
      if (!row) return notFound(kind.label, params.id);
      row.isActive = false;
      return ok(undefined, `${kind.label.charAt(0).toUpperCase()}${kind.label.slice(1)} retired.`);
    }),
  ];
}

const itemScope = (violationId: number | null, levelId: number) =>
  ` for ${nameOf(store.violations, violationId) ?? "Others"} at ${nameOf(store.levels, levelId)}`;

/** `OvrSetupService.CheckItemRefs`: the level, the violation rule, the violation and the mapped pair. */
function itemRefsProblem(b: OffenseItemBody): string | undefined {
  const level = store.levels.find((l) => l.id === b.offenseLevelId);
  if (!level?.isActive) return "The offense level is missing or retired.";
  if (b.violationTypeId === null) {
    return b.requiresExplanation ? undefined : "Choose the violation this item belongs to (only an \"Others\" item that asks for an explanation has none).";
  }
  const violation = store.violations.find((v) => v.id === b.violationTypeId);
  if (!violation?.isActive) return "The violation is missing or retired.";
  if (!store.levelMap.some((m) => m.violationId === violation.id && m.levelId === level.id)) {
    return `'${level.name}' is not mapped to '${violation.name}'. Add the pair to the violation x level map first.`;
  }
  return undefined;
}

const itemHandlers = [
  http.get(`${base}/offense-items`, () => gate() ?? ok([...store.items].sort(byOrder).map(itemDto))),
  http.post(`${base}/offense-items`, async ({ request }) => {
    const denied = gate();
    if (denied) return denied;
    const body = (await request.json()) as OffenseItemBody;
    const errors = fieldErrors(body);
    if (errors) return fail(400, "One or more validation errors occurred.", errors);
    const problem = itemRefsProblem(body);
    if (problem) return conflict(problem);
    const scoped = store.items.filter((i) => i.violationId === body.violationTypeId && i.levelId === body.offenseLevelId);
    const clash = codeConflict(scoped, body.code, "offense item", undefined, itemScope(body.violationTypeId, body.offenseLevelId));
    if (clash) return conflict(clash);
    const created: StoredItem = {
      id: store.nextId++, code: body.code.trim(), name: body.name.trim(), description: body.description?.trim() || undefined,
      requiresExplanation: body.requiresExplanation, displayOrder: body.displayOrder ?? null, isActive: true,
      violationId: body.violationTypeId, levelId: body.offenseLevelId,
    };
    store.items.push(created);
    return ok(itemDto(created), "Created offense item.");
  }),
  http.put(`${base}/offense-items/:id`, async ({ request, params }) => {
    const denied = gate();
    if (denied) return denied;
    const row = store.items.find((i) => i.id === Number(params.id));
    if (!row) return notFound("offense item", params.id);
    const body = (await request.json()) as OffenseItemBody;
    const errors = fieldErrors(body);
    if (errors) return fail(400, "One or more validation errors occurred.", errors);
    // An unchanged reference is not re-checked for "available": a retired item can be edited or reactivated.
    const unchanged = body.violationTypeId === row.violationId && body.offenseLevelId === row.levelId;
    const problem = unchanged ? undefined : itemRefsProblem(body);
    if (problem) return conflict(problem);
    const scoped = store.items.filter((i) => i.violationId === body.violationTypeId && i.levelId === body.offenseLevelId);
    const clash = codeConflict(scoped, body.code, "offense item", row.id, itemScope(body.violationTypeId, body.offenseLevelId));
    if (clash) return conflict(clash);
    Object.assign(row, {
      code: body.code.trim(), name: body.name.trim(), description: body.description?.trim() || undefined,
      requiresExplanation: body.requiresExplanation, displayOrder: body.displayOrder ?? null,
      violationId: body.violationTypeId, levelId: body.offenseLevelId, isActive: body.isActive !== false,
    });
    return ok(itemDto(row), "Updated offense item.");
  }),
  http.delete(`${base}/offense-items/:id`, ({ params }) => {
    const denied = gate();
    if (denied) return denied;
    const row = store.items.find((i) => i.id === Number(params.id));
    if (!row) return notFound("offense item", params.id);
    row.isActive = false;
    return ok(undefined, "Offense item retired.");
  }),
];

const levelMapDto = (m: { mapId: number; violationId: number; levelId: number }) => ({
  mapId: m.mapId, violationTypeId: m.violationId, violationName: nameOf(store.violations, m.violationId) ?? "",
  offenseLevelId: m.levelId, offenseLevelName: nameOf(store.levels, m.levelId) ?? "",
});

/** The violation and level of a map row: missing or retired is a 409. */
function pairProblem(violationId: number, levelId: number): string | undefined {
  if (!store.violations.find((v) => v.id === violationId)?.isActive) return "The violation is missing or retired.";
  if (!store.levels.find((l) => l.id === levelId)?.isActive) return "The offense level is missing or retired.";
  return undefined;
}

const mapHandlers = [
  http.get(`${base}/level-map`, () => gate() ?? ok(store.levelMap.map(levelMapDto))),
  http.post(`${base}/level-map`, async ({ request }) => {
    const denied = gate();
    if (denied) return denied;
    const b = (await request.json()) as LevelMapBody;
    const problem = pairProblem(b.violationTypeId, b.offenseLevelId);
    if (problem) return conflict(problem);
    if (store.levelMap.some((m) => m.violationId === b.violationTypeId && m.levelId === b.offenseLevelId)) return conflict("This violation and level are already mapped.");
    const created = { mapId: store.nextId++, violationId: b.violationTypeId, levelId: b.offenseLevelId };
    store.levelMap.push(created);
    return ok(levelMapDto(created), "Mapped the pair.");
  }),
  http.delete(`${base}/level-map/:mapId`, ({ params }) => {
    const denied = gate();
    if (denied) return denied;
    const row = store.levelMap.find((m) => m.mapId === Number(params.mapId));
    if (!row) return notFound("level map row", params.mapId);
    const inUse = store.items.some((i) => i.violationId === row.violationId && i.levelId === row.levelId)
      || store.sanctionMap.some((s) => s.violationId === row.violationId && s.levelId === row.levelId);
    if (inUse) return conflict("This pair still has offense items or sanction rules. Remove them first.");
    store.levelMap = store.levelMap.filter((m) => m !== row);
    return ok(undefined, "Removed the pair.");
  }),
  http.get(`${base}/sanction-map`, () => gate() ?? ok(store.sanctionMap.map((m) => ({
    ...levelMapDto(m), sanctionTypeId: m.sanctionId, sanctionName: nameOf(store.sanctions, m.sanctionId) ?? "",
  })))),
  http.post(`${base}/sanction-map`, async ({ request }) => {
    const denied = gate();
    if (denied) return denied;
    const b = (await request.json()) as SanctionMapBody;
    const problem = pairProblem(b.violationTypeId, b.offenseLevelId)
      ?? (store.sanctions.find((s) => s.id === b.sanctionTypeId)?.isActive ? undefined : "The sanction is missing or retired.");
    if (problem) return conflict(problem);
    if (!store.levelMap.some((m) => m.violationId === b.violationTypeId && m.levelId === b.offenseLevelId)) {
      return conflict(`'${nameOf(store.levels, b.offenseLevelId)}' is not mapped to '${nameOf(store.violations, b.violationTypeId)}'. Add the pair to the violation x level map first.`);
    }
    if (store.sanctionMap.some((m) => m.violationId === b.violationTypeId && m.levelId === b.offenseLevelId && m.sanctionId === b.sanctionTypeId)) {
      return conflict("This sanction is already mapped for the pair.");
    }
    const created = { mapId: store.nextId++, violationId: b.violationTypeId, levelId: b.offenseLevelId, sanctionId: b.sanctionTypeId };
    store.sanctionMap.push(created);
    return ok({ ...levelMapDto(created), sanctionTypeId: created.sanctionId, sanctionName: nameOf(store.sanctions, created.sanctionId) ?? "" }, "Added the sanction.");
  }),
  http.delete(`${base}/sanction-map/:mapId`, ({ params }) => {
    const denied = gate();
    if (denied) return denied;
    const row = store.sanctionMap.find((m) => m.mapId === Number(params.mapId));
    if (!row) return notFound("sanction map row", params.mapId);
    store.sanctionMap = store.sanctionMap.filter((m) => m !== row);
    return ok(undefined, "Removed the sanction.");
  }),
];

export const ovrSetupHandlers = [...KINDS.flatMap(kindHandlers), ...itemHandlers, ...mapHandlers];
