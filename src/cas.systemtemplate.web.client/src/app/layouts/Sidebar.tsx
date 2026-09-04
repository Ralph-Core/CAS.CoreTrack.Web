import { NavLink } from "react-router-dom";
import { Package, Tags, LayoutDashboard, type LucideIcon } from "lucide-react";
import { useMenus } from "@app/providers/MenuProvider";
import { cn } from "@shared/lib/cn";

/** The server stores an icon name; map it to a component, defaulting rather than crashing. */
const ICONS: Record<string, LucideIcon> = { tags: Tags, package: Package };

export function Sidebar() {
  const { menus } = useMenus();

  return (
    <aside className="w-60 shrink-0 border-r bg-muted/30">
      <div className="flex h-14 items-center px-4 font-semibold">CAS System Template</div>
      <nav className="space-y-1 px-2">
        {menus.map((menu) => {
          const Icon = ICONS[menu.icon ?? ""] ?? LayoutDashboard;
          return (
            <NavLink
              key={menu.menuId}
              to={menu.path}
              className={({ isActive }) =>
                cn(
                  "flex items-center gap-2 rounded-md px-3 py-2 text-sm",
                  isActive ? "bg-primary text-primary-foreground" : "hover:bg-muted",
                )
              }
            >
              <Icon className="h-4 w-4" />
              {menu.menuName}
            </NavLink>
          );
        })}
      </nav>
    </aside>
  );
}
