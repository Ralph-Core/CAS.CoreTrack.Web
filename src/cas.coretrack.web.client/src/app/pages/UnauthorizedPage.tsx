import { Link } from "react-router-dom";
import { IconArrowLeft, IconLock, IconLogout } from "@tabler/icons-react";
import { redirectToIdentityServer } from "@app/providers/AuthProvider";
import { ROUTES } from "@app/routes/routes.config";
import { clearToken } from "@shared/lib/storage";
import { Button } from "@shared/components/ui/button";
import { StatusScreen } from "@shared/components/common/StatusScreen";

/** Same handoff as the user menu: drop the local token, then let the identity
 *  server decide who signs in next. */
function signOut(): void {
  clearToken();
  redirectToIdentityServer();
}

export default function UnauthorizedPage() {
  return (
    <StatusScreen
      code="403"
      icon={<IconLock />}
      title="Access denied"
      description="You do not have permission to view this page. If you think this is a mistake, contact your system administrator."
      action={
        <div className="flex flex-wrap items-center justify-center gap-2">
          <Button asChild>
            <Link to={ROUTES.dashboard}>
              <IconArrowLeft />
              Back to dashboard
            </Link>
          </Button>
          {/* Offered because the denial may simply be the wrong account. */}
          <Button variant="outline" onClick={signOut}>
            <IconLogout />
            Sign out
          </Button>
        </div>
      }
    />
  );
}
