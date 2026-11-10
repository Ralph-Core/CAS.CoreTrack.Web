import { createContext, useContext, type ReactNode } from "react";
import { useQuery } from "@tanstack/react-query";
import { request } from "@shared/api/httpClient";
import { API_ROUTES } from "@shared/config/api.config";
import { useAuth } from "@app/providers/AuthProvider";

export interface UserSystemMenu {
  menuId: number;
  menuName: string;
  path: string;
  icon?: string | null;
  parentId?: number | null;
  isParent?: boolean | null;
  isSubParent?: boolean | null;
  subMenus: UserSystemMenu[];
}

interface MenuContextValue {
  menus: UserSystemMenu[];
  isLoading: boolean;
}

const MenuContext = createContext<MenuContextValue>({ menus: [], isLoading: false });

export function MenuProvider({ children }: { children: ReactNode }) {
  const { isAuthenticated } = useAuth();

  const { data, isLoading } = useQuery({
    queryKey: ["menus"],
    queryFn: () => request<UserSystemMenu[]>({ url: API_ROUTES.auth.userMenus, method: "GET" }),
    enabled: isAuthenticated,
    staleTime: 5 * 60 * 1000,
  });

  return (
    <MenuContext.Provider value={{ menus: data ?? [], isLoading }}>
      {children}
    </MenuContext.Provider>
  );
}

// Colocated with MenuProvider deliberately — see the identical note in AuthProvider.tsx.
// eslint-disable-next-line react-refresh/only-export-components
export function useMenus(): MenuContextValue {
  return useContext(MenuContext);
}
