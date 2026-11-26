/**
 * HR view-only mode (BR-PEV-011, decision #2 = D2: SFR3 Performance Evaluation only). The mode is
 * on when every effective access type is HR_PERSONNEL (`isAllReadOnly`): a real HR user (incl. one
 * granted through the authorized-HR-email list, whom the server gives HR_PERSONNEL) or an Admin
 * previewing HR. UI only: the server's menu tree, scope (404) and permissions (403/409) are the gate;
 * this keeps an HR user from landing on pages that would only fail.
 */
import { matchPath } from "react-router-dom";
import { useAuth } from "@app/providers/AuthProvider";
import { ROUTES } from "@app/routes/routes.config";
import { usePreviewChoice } from "@shared/coretrack/lib/preview";
import { isAllReadOnly } from "@shared/coretrack/lib/readOnlyView";

/** Where HR mode lands, and where every other page sends it. */
export const HR_MODE_HOME = ROUTES.performanceEvaluations;

/** The only menu pages HR mode shows: Performance Evaluation → Dashboard and My Records (ruling, open question (d)). */
export const HR_MODE_MENU_PATHS: readonly string[] = [ROUTES.performanceEvaluations, ROUTES.performanceEvaluationMyRecords];

/**
 * True for the pages HR mode may open: the evaluation dashboard, My Records, and an evaluation's
 * detail page. Data entry and the acknowledgement page are not among them.
 *
 * @example
 * isHrModePath("/performance-evaluations")             // → true
 * isHrModePath("/performance-evaluations/42")          // → true
 * isHrModePath("/performance-evaluations/new")         // → false
 * isHrModePath("/performance-evaluations/42/acknowledge") // → false
 * isHrModePath("/scorecards/my-records")               // → false
 */
export function isHrModePath(pathname: string): boolean {
  if (HR_MODE_MENU_PATHS.some((path) => matchPath({ path, end: true }, pathname))) return true;
  const detail = matchPath({ path: ROUTES.performanceEvaluationDetail, end: true }, pathname);
  return detail !== null && detail.params.id !== "new";
}

/** The shape of a menu row this filter needs (MenuProvider's UserSystemMenu satisfies it). */
interface MenuRow {
  path: string;
  subMenus: MenuRow[];
}

/**
 * The menu tree cut down to HR mode's pages: a page row stays when its path is one of `allowed`; a
 * section or group stays when something under it stays. The server already limits HR's menus; this
 * also drops the rows it grants HR outside the evaluation (e.g. Scorecard → My Records).
 *
 * @example
 * hrModeMenus([{ path: "#performance", subMenus: [
 *   { path: "#scorecard", subMenus: [{ path: "/scorecards/my-records", subMenus: [] }] },
 *   { path: "#performance-evaluation", subMenus: [{ path: "/performance-evaluations", subMenus: [] }] },
 * ] }])
 * // → [{ path: "#performance", subMenus: [{ path: "#performance-evaluation", subMenus: [{ path: "/performance-evaluations", … }] }] }]
 */
export function hrModeMenus<T extends MenuRow>(menus: readonly T[], allowed: readonly string[] = HR_MODE_MENU_PATHS): T[] {
  return menus.flatMap((menu) => {
    const children = hrModeMenus(menu.subMenus as T[], allowed);
    if (children.length > 0) return [{ ...menu, subMenus: children }];
    return allowed.includes(menu.path) && menu.subMenus.length === 0 ? [{ ...menu, subMenus: [] }] : [];
  });
}

/**
 * True while HR view-only mode applies: every effective type is HR_PERSONNEL and, during an Admin
 * preview, the client is still asking for the HR preview. The second half matters on "Exit HR
 * preview": the Admin is sent home before the access types reload, and must not be bounced back to
 * the evaluation dashboard by the stale HR types.
 */
export function useIsHrMode(): boolean {
  const { accessTypes, preview } = useAuth();
  const choice = usePreviewChoice();
  return isAllReadOnly(accessTypes) && (preview === null || choice === preview);
}
