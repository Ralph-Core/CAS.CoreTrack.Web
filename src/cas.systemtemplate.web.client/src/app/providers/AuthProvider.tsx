import { createContext, useContext, useMemo, type ReactNode } from "react";
import { useQuery } from "@tanstack/react-query";
import { request } from "@shared/api/httpClient";
import { API_ROUTES, IDENTITY_URL } from "@shared/config/api.config";
import { getToken } from "@shared/lib/storage";
import { isTokenValid, permissionsFrom } from "@shared/lib/jwt";

export interface CurrentUser {
  userId: number;
  referenceId: number;
  firstName?: string | null;
  lastName?: string | null;
  email: string;
  fullName: string;
  departmentId: number;
  userAccessId: number;
  accessType: string;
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
      permissions: permissionsFrom(token),
      isAuthenticated: tokenValid && user !== undefined,
      isLoading: tokenValid && isLoading,
    }),
    [user, token, tokenValid, isLoading],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext);
  if (!context) throw new Error("useAuth must be used inside <AuthProvider>.");
  return context;
}

export function redirectToIdentityServer(): void {
  if (IDENTITY_URL) window.location.href = IDENTITY_URL;
}
