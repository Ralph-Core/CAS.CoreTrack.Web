import { createContext, useContext, useMemo, type ReactNode } from "react";
import { useQuery } from "@tanstack/react-query";
import { request } from "@shared/api/httpClient";
import { API_ROUTES, IDENTITY_URL } from "@shared/config/api.config";
import { getToken } from "@shared/lib/storage";
import { isTokenValid } from "@shared/lib/jwt";

export interface CurrentUser {
  userId: number;
  referenceId: number;
  firstName?: string | null;
  lastName?: string | null;
  email: string;
  fullName: string;
  /** Null when the view's LEFT JOIN finds no employee/client record for the user. */
  departmentId: number | null;
  /** Effective access-type codes (e.g. "ADMIN"). Type only; stored and used from Task 10. */
  accessTypes: string[];
  userAccessId: number;
  accessType: string;
  /** Resolved server-side from this application's own tables, not from the token. */
  permissions: string[];
}

interface AuthContextValue {
  user: CurrentUser | undefined;
  permissions: string[];
  isAuthenticated: boolean;
  isLoading: boolean;
}

const AuthContext = createContext<AuthContextValue | undefined>(undefined);

export function AuthProvider({ children }: { children: ReactNode }) {
  const token = getToken();
  const tokenValid = isTokenValid(token);

  const { data: user, isLoading } = useQuery({
    queryKey: ["auth", "verify"],
    queryFn: () => request<CurrentUser>({ url: API_ROUTES.auth.verifyToken, method: "GET" }),
    enabled: tokenValid,
    retry: false,
    staleTime: Infinity,
  });

  const value = useMemo<AuthContextValue>(
    () => ({
      user,
      // From the verify_token payload, not the token's claims: permissions live in this
      // application's database, so a grant applies on the next load without the super
      // application having to reissue anything.
      permissions: user?.permissions ?? [],
      isAuthenticated: tokenValid && user !== undefined,
      isLoading: tokenValid && isLoading,
    }),
    [user, tokenValid, isLoading],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

// The provider and its hook are deliberately colocated — react-refresh's
// only-export-components rule wants a file to export components only, but
// splitting the hook into its own file would separate it from the context it
// closes over for no reader benefit.
// eslint-disable-next-line react-refresh/only-export-components
export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext);
  if (!context) throw new Error("useAuth must be used inside <AuthProvider>.");
  return context;
}

// eslint-disable-next-line react-refresh/only-export-components
export function redirectToIdentityServer(): void {
  if (IDENTITY_URL) window.location.href = IDENTITY_URL;
}
