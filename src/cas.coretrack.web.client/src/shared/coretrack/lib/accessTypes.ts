/**
 * Access-type codes (design D1: always codes, never display names). Mirrors the server's
 * seeded AccessType codes. No `enum` (erasableSyntaxOnly): a const object plus a union.
 */
export const ACCESS_TYPE_CODES = {
  Admin: "ADMIN",
  OperationsManager: "OPERATIONS_MANAGER",
  BusinessProcessManager: "BUSINESS_PROCESS_MANAGER",
  HrPersonnel: "HR_PERSONNEL",
  DepartmentLead: "DEPARTMENT_LEAD",
  SeniorTeamLead: "SENIOR_TEAM_LEAD",
  TeamLead: "TEAM_LEAD",
  Agent: "AGENT",
} as const;

export type AccessTypeCode = (typeof ACCESS_TYPE_CODES)[keyof typeof ACCESS_TYPE_CODES];

export interface AccessTypeRequirement {
  /** Pass when the user holds at least one of these. Empty/omitted means no constraint. */
  anyOf?: readonly AccessTypeCode[];
  /** Pass only when the user holds every one of these. */
  allOf?: readonly AccessTypeCode[];
}

/**
 * Pure predicate behind <AccessTypeGuard>. `held` should be the EFFECTIVE codes from
 * useAuth(), so an Admin preview narrows the result. UI convenience only; the server gates.
 */
export function satisfiesAccessTypes(
  held: readonly string[],
  { anyOf, allOf }: AccessTypeRequirement,
): boolean {
  const anyOk = !anyOf || anyOf.length === 0 || anyOf.some((c) => held.includes(c));
  const allOk = !allOf || allOf.every((c) => held.includes(c));
  return anyOk && allOk;
}
