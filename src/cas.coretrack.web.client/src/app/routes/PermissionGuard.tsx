import { Navigate, Outlet } from "react-router-dom";
import { ROUTES } from "@app/routes/routes.config";
import { usePermission } from "@shared/hooks/usePermission";

/**
 * Route-level counterpart to <Can>. Redirects to the standalone denial screen
 * rather than rendering it here: that page is a full-screen layout, and
 * returning it from inside DashboardLayout would nest it in the app shell.
 *
 * `replace` keeps the denied path out of history, so Back returns to wherever
 * the user came from instead of bouncing off the guard again.
 */
export function PermissionGuard({ permission }: { permission: string }) {
  const { has } = usePermission();

  if (!has(permission)) return <Navigate to={ROUTES.unauthorized} replace />;

  return <Outlet />;
}
