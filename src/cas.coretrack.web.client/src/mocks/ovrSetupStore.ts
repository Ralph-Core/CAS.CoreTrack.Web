/**
 * The OVR setup data, shared by the report form's cascade (mocks/violationReports.ts) and the Admin setup handlers
 * (mocks/ovrSetup.ts), so a change made in Settings shows in the report form in mock mode.
 * Stand-in data (BR-OVR-008): the rows are placeholders, not final policy.
 *
 * 1 House Rules -> Moderate, Serious; 2 Attendance -> Minor, Moderate, Extreme; 3 Training Code of Conduct has NO level
 * mapped (every level is offered, every item of a ticked level, and every sanction: the fallback); 4 "Others" asks
 * "Please specify" and is unmapped too.
 */
export interface StoredList {
  id: number;
  code: string;
  name: string;
  description?: string;
  requiresExplanation?: boolean;
  displayOrder: number | null;
  isActive: boolean;
}

export interface StoredItem extends StoredList {
  violationId: number | null;
  levelId: number;
  requiresExplanation: boolean;
}

export interface StoredLevelMap { mapId: number; violationId: number; levelId: number }
export interface StoredSanctionMap extends StoredLevelMap { sanctionId: number }

const row = (id: number, code: string, name: string, extra: Partial<StoredList> = {}): StoredList =>
  ({ id, code, name, displayOrder: id, isActive: true, ...extra });

export const store = {
  violations: [
    row(1, "HOUSE_RULES", "Ops House Rules", { requiresExplanation: false }),
    row(2, "ATTENDANCE", "Attendance and Punctuality", { requiresExplanation: false }),
    row(3, "TRAINING_COC", "Training Code of Conduct", { requiresExplanation: false }),
    row(4, "OTHERS", "Others", { requiresExplanation: true }),
  ] as StoredList[],
  levels: [row(1, "MINOR", "Minor"), row(2, "MODERATE", "Moderate"), row(3, "SERIOUS", "Serious"), row(4, "EXTREME", "Extreme")],
  sanctions: [
    row(1, "VERBAL", "Verbal Warning"), row(2, "WRITTEN", "Written Warning"), row(3, "FINAL_WRITTEN", "Final Written Warning"),
    row(4, "SUSPENSION", "Suspension"), row(5, "TERMINATION", "Termination"),
  ],
  items: [
    { ...row(11, "HR-MOD-01", "Loitering on the production floor"), violationId: 1, levelId: 2, requiresExplanation: false },
    { ...row(12, "HR-SER-01", "Sleeping during shift"), violationId: 1, levelId: 3, requiresExplanation: false },
    { ...row(13, "HR-SER-02", "Use of a mobile phone on the floor"), violationId: 1, levelId: 3, requiresExplanation: false },
    { ...row(21, "AT-MIN-01", "Late login (under 15 minutes)"), violationId: 2, levelId: 1, requiresExplanation: false },
    { ...row(22, "AT-MOD-01", "Repeated late logins in one month"), violationId: 2, levelId: 2, requiresExplanation: false },
    { ...row(24, "AT-EXT-01", "No call, no show (3 days)"), violationId: 2, levelId: 4, requiresExplanation: false },
    { ...row(91, "OTH-MOD", "Others"), violationId: null, levelId: 2, requiresExplanation: true },
    { ...row(92, "OTH-SER", "Others"), violationId: null, levelId: 3, requiresExplanation: true },
  ] as StoredItem[],
  levelMap: [[1, 2], [1, 3], [2, 1], [2, 2], [2, 4]].map(([violationId, levelId], i): StoredLevelMap => ({ mapId: i + 1, violationId, levelId })),
  sanctionMap: [[1, 2, 1], [1, 2, 2], [1, 3, 2], [1, 3, 3], [2, 1, 1], [2, 2, 2], [2, 4, 4], [2, 4, 5]]
    .map(([violationId, levelId, sanctionId], i): StoredSanctionMap => ({ mapId: i + 1, violationId, levelId, sanctionId })),
  nextId: 100,
};

const available = (r: { isActive: boolean }) => r.isActive;

/** What the cascade offers: available rows only (ADR 0002). */
export const activeViolations = () => store.violations.filter(available);
export const activeLevels = () => store.levels.filter(available);
export const activeSanctions = () => store.sanctions.filter(available);
export const activeItems = () =>
  store.items.filter((i) =>
    i.isActive && store.levels.some((l) => l.id === i.levelId && l.isActive)
    && (i.violationId === null || store.violations.some((v) => v.id === i.violationId && v.isActive)));
export const levelMapTuples = (): [number, number][] =>
  store.levelMap
    .filter((m) => store.violations.some((v) => v.id === m.violationId && v.isActive) && store.levels.some((l) => l.id === m.levelId && l.isActive))
    .map((m) => [m.violationId, m.levelId]);
export const sanctionMapTuples = (): [number, number, number][] =>
  store.sanctionMap.filter((m) => store.sanctions.some((s) => s.id === m.sanctionId && s.isActive)).map((m) => [m.violationId, m.levelId, m.sanctionId]);
