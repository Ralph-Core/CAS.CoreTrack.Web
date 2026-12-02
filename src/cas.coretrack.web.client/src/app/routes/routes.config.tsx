export const ROUTES = {
  dashboard: "/",
  systemConfiguration: "/system-configuration",
  /** Placeholder until Plan 13 (Executive view). */
  executive: "/executive",
  /** Scorecard (Plan 02). `my-records` is fixed by DashboardModuleCatalog (Home's module row links to it). */
  scorecards: "/scorecards",
  scorecardNew: "/scorecards/new",
  scorecardMyRecords: "/scorecards/my-records",
  scorecardDetail: "/scorecards/:id",
  scorecardAcknowledge: "/scorecards/:id/acknowledge",
  /** Performance Evaluation (Plan 03). `my-records` is fixed by DashboardModuleCatalog (Home's module row links to it). */
  performanceEvaluations: "/performance-evaluations",
  performanceEvaluationNew: "/performance-evaluations/new",
  performanceEvaluationMyRecords: "/performance-evaluations/my-records",
  performanceEvaluationDetail: "/performance-evaluations/:id",
  performanceEvaluationAcknowledge: "/performance-evaluations/:id/acknowledge",
  /** Coaching (Plan 04). `my-records` is fixed by DashboardModuleCatalog (Home's module row links to it). */
  coaching: "/coaching",
  coachingNew: "/coaching/new",
  coachingMyRecords: "/coaching/my-records",
  coachingDetail: "/coaching/:id",
  coachingEdit: "/coaching/:id/edit",
  coachingAcknowledge: "/coaching/:id/acknowledge",
  /** PIP (Plan 05). `my-records` is fixed by DashboardModuleCatalog (Home's module row links to it). */
  pips: "/pips",
  pipNew: "/pips/new",
  pipMyRecords: "/pips/my-records",
  pipDetail: "/pips/:id",
  pipEdit: "/pips/:id/edit",
  pipAcknowledge: "/pips/:id/acknowledge",
  /** OVR (Plan 07). `my-records` is fixed by DashboardModuleCatalog (Home's module row links to it). */
  violationReports: "/violation-reports",
  violationReportNew: "/violation-reports/new",
  violationReportMyRecords: "/violation-reports/my-records",
  /** Admin setup (BR-OVR-006); its pages come with Plan 07 Task 4b. */
  violationReportSettings: "/violation-reports/settings",
  violationReportDetail: "/violation-reports/:id",
  violationReportEdit: "/violation-reports/:id/edit",
  violationReportAcknowledge: "/violation-reports/:id/acknowledge",
  unauthorized: "/unauthorized",
} as const;

/**
 * Breadcrumb labels, keyed by path. Kept separate from ROUTES so the shape
 * generate-module.mjs patches stays a plain path map; the generator appends
 * to both. A path with no entry falls back to a title-cased segment, so a
 * missing label degrades to something readable rather than blank.
 */
export const ROUTE_TITLES: Record<string, string> = {
  "/": "Dashboard",
  "/system-configuration": "System Configuration",
  "/executive": "Executive view",
  "/scorecards": "Scorecard",
  "/scorecards/new": "Data Entry",
  "/scorecards/my-records": "Scorecard Records",
  "/performance-evaluations": "Performance Evaluation",
  "/performance-evaluations/new": "Data Entry",
  "/performance-evaluations/my-records": "Performance Evaluation Records",
  "/coaching": "Coaching",
  "/coaching/new": "Data Entry",
  "/coaching/my-records": "Coaching Records",
  "/pips": "PIP",
  "/pips/new": "Data Entry",
  "/pips/my-records": "PIP Records",
  "/violation-reports": "Violation Reports",
  "/violation-reports/new": "Data Entry",
  "/violation-reports/my-records": "Violation Records",
};
