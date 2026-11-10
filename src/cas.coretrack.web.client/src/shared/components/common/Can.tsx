import type { ReactNode } from "react";
import { usePermission } from "@shared/hooks/usePermission";

interface CanProps {
  permission: string;
  children: ReactNode;
  fallback?: ReactNode;
}

/** Renders children only when the token carries `permission`. */
export function Can({ permission, children, fallback = null }: CanProps) {
  const { has } = usePermission();
  return <>{has(permission) ? children : fallback}</>;
}
