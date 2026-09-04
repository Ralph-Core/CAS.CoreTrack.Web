import { Outlet } from "react-router-dom";
import { usePermission } from "@shared/hooks/usePermission";

/** Route-level counterpart to <Can>. Renders a plain message rather than
 *  redirecting, so a user who followed a stale link sees why. */
export function PermissionGuard({ permission }: { permission: string }) {
  const { has } = usePermission();

  if (!has(permission)) {
    return (
      <div className="rounded-md border border-dashed p-8 text-center text-sm text-muted-foreground">
        You do not have permission to view this page.
      </div>
    );
  }

  return <Outlet />;
}
