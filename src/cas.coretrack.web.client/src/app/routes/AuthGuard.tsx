import { Outlet } from "react-router-dom";
import { useAuth, redirectToIdentityServer } from "@app/providers/AuthProvider";

export function AuthGuard() {
  const { isAuthenticated, isLoading } = useAuth();

  if (isLoading) return <div className="p-8 text-sm text-muted-foreground">Verifying session…</div>;

  if (!isAuthenticated) {
    redirectToIdentityServer();
    return <div className="p-8 text-sm text-muted-foreground">Redirecting to sign in…</div>;
  }

  return <Outlet />;
}
