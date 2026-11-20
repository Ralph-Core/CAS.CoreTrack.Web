import { createContext, useContext, type ReactNode } from "react";
import { useQuery } from "@tanstack/react-query";
import { request } from "@shared/api/httpClient";
import { API_ROUTES } from "@shared/config/api.config";
import { useAuth } from "@app/providers/AuthProvider";
import { usePreviewChoice } from "@shared/coretrack/lib/preview";

export interface UserSystemMenu {
  menuId: number;
  menuName: string;
  /** A client route, or "#…" for a section row (IsParent), which is a header and never a link. */
  path: string;
  icon?: string | null;
  parentId?: number | null;
  isParent?: boolean | null;
  isSubParent?: boolean | null;
  subMenus: UserSystemMenu[];
}

/**
 * user_menus data: the caller's effective access-type codes and their menu tree, plus the
 * honoured preview and whether the caller may preview. The auth context is the source for
 * the last two; they are typed here only so the payload is described in full.
 */
interface UserMenusPayload {
  accessTypes: string[];
  menus: UserSystemMenu[];
  preview: string | null;
  canPreview: boolean;
}

interface MenuContextValue {
  menus: UserSystemMenu[];
  isLoading: boolean;
}

const MenuContext = createContext<MenuContextValue>({ menus: [], isLoading: false });

export function MenuProvider({ children }: { children: ReactNode }) {
  const { isAuthenticated } = useAuth();
  // Keyed by the preview: the menu tree is the previewed type's while one is on.
  const previewChoice = usePreviewChoice();

  const { data, isLoading } = useQuery({
    queryKey: ["menus", previewChoice],
    queryFn: () =>
      request<UserMenusPayload>({ url: API_ROUTES.auth.userMenus, method: "GET" }),
    enabled: isAuthenticated,
    staleTime: 5 * 60 * 1000,
  });

  return (
    <MenuContext.Provider value={{ menus: data?.menus ?? [], isLoading }}>
      {children}
    </MenuContext.Provider>
  );
}

// Colocated with MenuProvider deliberately — see the identical note in AuthProvider.tsx.
// eslint-disable-next-line react-refresh/only-export-components
export function useMenus(): MenuContextValue {
  return useContext(MenuContext);
}
