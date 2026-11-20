import { Navigate, Outlet } from "react-router-dom";
import { ROUTES } from "@app/routes/routes.config";
import { useAuth } from "@app/providers/AuthProvider";
import {
  satisfiesAccessTypes,
  type AccessTypeCode,
} from "@shared/coretrack/lib/accessTypes";

/**
 * Route guard for pages that are type-based rather than permission-based (Administration,
 * HR mode). Use PermissionGuard for anything a `[HasPermission]` string already covers.
 *
 * Reads the EFFECTIVE access types from auth, so an Admin preview narrows it automatically.
 * Same fallback as PermissionGuard: replace-redirect to the standalone denial screen.
 *
 * @example
 * {
 *   element: <AccessTypeGuard anyOf={[ACCESS_TYPE_CODES.Admin, ACCESS_TYPE_CODES.OperationsManager]} />,
 *   children: [{ path: "/administration/foo", element: <FooPage /> }],
 * }
 */
export function AccessTypeGuard({
  anyOf,
  allOf,
}: {
  anyOf: readonly AccessTypeCode[];
  allOf?: readonly AccessTypeCode[];
}) {
  const { accessTypes } = useAuth();

  if (!satisfiesAccessTypes(accessTypes, { anyOf, allOf })) {
    return <Navigate to={ROUTES.unauthorized} replace />;
  }

  return <Outlet />;
}
