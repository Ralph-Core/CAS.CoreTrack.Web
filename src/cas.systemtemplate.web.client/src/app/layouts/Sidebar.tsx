import { NavLink, useMatch } from "react-router-dom";
import { IconPackage, IconTags, IconLayoutDashboard, type Icon } from "@tabler/icons-react";
import { useMenus } from "@app/providers/MenuProvider";
import {
  Sidebar as SidebarRoot,
  SidebarContent,
  SidebarGroup,
  SidebarGroupContent,
  SidebarHeader,
  SidebarMenu,
  SidebarMenuButton,
  SidebarMenuItem,
  SidebarMenuSub,
  SidebarMenuSubButton,
  SidebarMenuSubItem,
} from "@shared/components/ui/sidebar";
import type { UserSystemMenu } from "@app/providers/MenuProvider";

/** The server stores an icon name; map it to a component, defaulting rather than crashing. */
const ICONS: Record<string, Icon> = { tags: IconTags, package: IconPackage };

/**
 * Submenus render through SidebarMenuSub, which only styles one level. Deeper
 * nesting recurses through the same component, so a three-level menu still
 * renders correctly rather than silently flattening.
 */
function SubMenuItem({ menu }: { menu: UserSystemMenu }) {
  const hasChildren = Boolean(menu.subMenus?.length);
  const isActive = useMatch({ path: menu.path, end: false }) !== null;

  return (
    <SidebarMenuSubItem>
      <SidebarMenuSubButton asChild isActive={isActive}>
        <NavLink to={menu.path}>{menu.menuName}</NavLink>
      </SidebarMenuSubButton>
      {hasChildren && (
        <SidebarMenuSub>
          {menu.subMenus!.map((submenu) => (
            <SubMenuItem key={submenu.menuId} menu={submenu} />
          ))}
        </SidebarMenuSub>
      )}
    </SidebarMenuSubItem>
  );
}

function MenuItem({ menu }: { menu: UserSystemMenu }) {
  const MenuIcon = ICONS[menu.icon ?? ""] ?? IconLayoutDashboard;
  const hasChildren = Boolean(menu.subMenus?.length);
  // end:false so a parent stays highlighted while a child route is open.
  const isActive = useMatch({ path: menu.path, end: false }) !== null;

  return (
    <SidebarMenuItem>
      {/*
        SidebarMenuButton renders the anchor itself via asChild. Wrapping a
        NavLink around the button instead would nest one anchor inside another
        and leave isActive on the wrapper, where the button's active styling
        never sees it.
      */}
      <SidebarMenuButton asChild isActive={isActive} tooltip={menu.menuName}>
        <NavLink to={menu.path}>
          <MenuIcon />
          <span>{menu.menuName}</span>
        </NavLink>
      </SidebarMenuButton>
      {hasChildren && (
        <SidebarMenuSub>
          {menu.subMenus!.map((submenu) => (
            <SubMenuItem key={submenu.menuId} menu={submenu} />
          ))}
        </SidebarMenuSub>
      )}
    </SidebarMenuItem>
  );
}

export function Sidebar() {
  const { menus } = useMenus();

  return (
    <SidebarRoot collapsible="icon">
      <SidebarHeader>
        <div className="flex h-10 items-center px-2 font-semibold group-data-[collapsible=icon]:hidden">
          CAS System Template
        </div>
      </SidebarHeader>
      <SidebarContent>
        <SidebarGroup>
          <SidebarGroupContent>
            <SidebarMenu>
              {menus.map((menu) => (
                <MenuItem key={menu.menuId} menu={menu} />
              ))}
            </SidebarMenu>
          </SidebarGroupContent>
        </SidebarGroup>
      </SidebarContent>
    </SidebarRoot>
  );
}
