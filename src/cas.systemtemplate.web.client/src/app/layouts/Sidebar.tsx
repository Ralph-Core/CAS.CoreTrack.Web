import { NavLink } from "react-router-dom";
import { IconPackage, IconTags, IconLayoutDashboard, type Icon } from "@tabler/icons-react";
import { useMenus } from "@app/providers/MenuProvider";
import { cn } from "@shared/lib/cn";
import type { UserSystemMenu } from "@app/providers/MenuProvider";

/** The server stores an icon name; map it to a component, defaulting rather than crashing. */
const ICONS: Record<string, Icon> = { tags: IconTags, package: IconPackage };

function MenuItem({ menu, depth = 0 }: { menu: UserSystemMenu; depth?: number }) {
  const Icon = ICONS[menu.icon ?? ""] ?? IconLayoutDashboard;
  const paddingLeft = depth * 12;

  return (
    <div>
      <NavLink
        to={menu.path}
        className={({ isActive }) =>
          cn(
            "flex items-center gap-2 rounded-md px-3 py-2 text-sm",
            isActive ? "bg-primary text-primary-foreground" : "hover:bg-muted",
          )
        }
        style={{ paddingLeft: `${0.75 + paddingLeft / 16}rem` }}
      >
        <Icon className="h-4 w-4" />
        {menu.menuName}
      </NavLink>
      {menu.subMenus && menu.subMenus.length > 0 && (
        <div>
          {menu.subMenus.map((submenu) => (
            <MenuItem key={submenu.menuId} menu={submenu} depth={depth + 1} />
          ))}
        </div>
      )}
    </div>
  );
}

export function Sidebar() {
  const { menus } = useMenus();

  return (
    <aside className="w-60 shrink-0 border-r bg-muted/30">
      <div className="flex h-14 items-center px-4 font-semibold">CAS System Template</div>
      <nav className="space-y-1 px-2">
        {menus.map((menu) => (
          <MenuItem key={menu.menuId} menu={menu} />
        ))}
      </nav>
    </aside>
  );
}
