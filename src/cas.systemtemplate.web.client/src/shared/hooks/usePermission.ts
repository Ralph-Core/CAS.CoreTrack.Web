import { useCallback } from "react";
import { useAuth } from "@app/providers/AuthProvider";

/**
 * Mirrors the server's [HasPermission] attribute. The same string must appear
 * on both sides — if they drift, the element renders but every call it makes 403s.
 */
export function usePermission() {
  const { permissions } = useAuth();

  const has = useCallback(
    (permission: string) => permissions.some((p) => p.toLowerCase() === permission.toLowerCase()),
    [permissions],
  );

  const hasAny = useCallback(
    (...candidates: string[]) => candidates.some((candidate) => has(candidate)),
    [has],
  );

  return { permissions, has, hasAny };
}
