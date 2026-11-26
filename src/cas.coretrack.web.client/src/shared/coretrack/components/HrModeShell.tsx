import { Link, Navigate, Outlet, useLocation } from "react-router-dom";
import { IconArrowLeft, IconEyeOff } from "@tabler/icons-react";
import { Button } from "@shared/components/ui/button";
import { StatusScreen } from "@shared/components/common/StatusScreen";
import { HR_MODE_HOME, isHrModePath, useIsHrMode } from "@shared/coretrack/lib/hrMode";

/**
 * HR view-only mode's route frame (BR-PEV-011; prototype "HR mode"). Wraps every page of the shell:
 * in HR mode a page outside the evaluation dashboard, My Records and an evaluation's detail sends the
 * user to the evaluation dashboard; otherwise it renders the page. The rest of the mode lives where it
 * shows:
 * - the blue "HR view-only" bar: `Header` (HrViewOnlyBar, with "Exit HR preview" in a preview);
 * - the sidebar cut to Performance Evaluation → Dashboard and My Records: `Sidebar` (`hrModeMenus`);
 * - the row menu cut to View and Download: `RowActionsMenu` leaves every write out of a read-only view,
 *   and the evaluation's only `readonly` actions are View Evaluation Detail and Download Evaluation Record;
 * - a 404 reads "Not available": `RecordBoundary` (`HrNotAvailable`).
 * The server is the gate (menus, 404 out of scope, 403 / 409 on writes); this is defence in depth.
 */
export function HrModeShell() {
  const hrMode = useIsHrMode();
  const { pathname } = useLocation();
  if (hrMode && !isHrModePath(pathname)) return <Navigate to={HR_MODE_HOME} replace />;
  return <Outlet />;
}

/**
 * What HR mode shows for a record it cannot see (a non-SFR3 evaluation answers 404, exactly as a
 * missing one). Never says whether the record exists.
 */
export function HrNotAvailable() {
  return (
    <StatusScreen
      embedded
      code="404"
      icon={<IconEyeOff />}
      title="Not available"
      description="This record is not available in HR view-only mode."
      action={
        <Button asChild>
          <Link to={HR_MODE_HOME}>
            <IconArrowLeft />
            Back to the evaluation dashboard
          </Link>
        </Button>
      }
    />
  );
}
