import { NavLink, useMatch } from "react-router-dom";
import {
  IconChevronRight,
  IconLayoutDashboard,
  IconPackage,
  IconSettings,
  IconTags,
  type Icon,
} from "@tabler/icons-react";
import { useMenus } from "@app/providers/MenuProvider";
import { CoreMark } from "@shared/components/common/CoreMark";
import {
  Collapsible,
  CollapsibleContent,
  CollapsibleTrigger,
} from "@shared/components/ui/collapsible";
import {
  Sidebar as SidebarRoot,
  SidebarContent,
  SidebarFooter,
  SidebarGroup,
  SidebarGroupContent,
  SidebarHeader,
  SidebarMenu,
  SidebarMenuAction,
  SidebarMenuButton,
  SidebarMenuItem,
  SidebarMenuSub,
  SidebarMenuSubButton,
  SidebarMenuSubItem,
} from "@shared/components/ui/sidebar";
import type { UserSystemMenu } from "@app/providers/MenuProvider";

/** The server stores an icon name; map it to a component, defaulting rather than crashing. */
const ICONS: Record<string, Icon> = { tags: IconTags, package: IconPackage, settings: IconSettings };

/** end:false so a parent stays highlighted while one of its children is open. */
function useIsActive(path: string): boolean {
  return useMatch({ path, end: false }) !== null;
}

/**
 * Submenus recurse through this component, so a third level still renders
 * rather than silently flattening.
 */
function SubMenuItem({ menu }: { menu: UserSystemMenu }) {
  const isActive = useIsActive(menu.path);
  const hasChildren = Boolean(menu.subMenus?.length);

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
  const isActive = useIsActive(menu.path);
  const hasChildren = Boolean(menu.subMenus?.length);

  // SidebarMenuButton renders the anchor itself via asChild, so NavLink goes
  // inside it. Wrapping it instead nests one anchor in another and leaves
  // isActive on the wrapper, where the button's active styling never sees it.
  const button = (
    <SidebarMenuButton asChild isActive={isActive} tooltip={menu.menuName}>
      <NavLink to={menu.path}>
        <MenuIcon />
        <span>{menu.menuName}</span>
      </NavLink>
    </SidebarMenuButton>
  );

  if (!hasChildren) return <SidebarMenuItem>{button}</SidebarMenuItem>;

  return (
    // defaultOpen when a child route is active, so a deep link does not land
    // the user on a page whose menu group is collapsed.
    <Collapsible asChild defaultOpen={isActive} className="group/collapsible">
      <SidebarMenuItem>
        {button}
        <CollapsibleTrigger asChild>
          <SidebarMenuAction className="data-[state=open]:rotate-90">
            <IconChevronRight />
            <span className="sr-only">Toggle {menu.menuName}</span>
          </SidebarMenuAction>
        </CollapsibleTrigger>
        <CollapsibleContent>
          <SidebarMenuSub>
            {menu.subMenus!.map((submenu) => (
              <SubMenuItem key={submenu.menuId} menu={submenu} />
            ))}
          </SidebarMenuSub>
        </CollapsibleContent>
      </SidebarMenuItem>
    </Collapsible>
  );
}

export function Sidebar() {
  const { menus } = useMenus();

  return (
    <SidebarRoot collapsible="icon">
      <SidebarHeader>
        {/* The mark stays visible in the collapsed rail; only the wordmark hides. */}
        <div className="flex h-10 items-center gap-2 px-2 group-data-[collapsible=icon]:px-0 group-data-[collapsible=icon]:justify-center">
          <CoreMark className="size-6 shrink-0 text-[#E82629]" />
          <span className="truncate font-semibold group-data-[collapsible=icon]:hidden">
            CORE AGILE SYSTEM
          </span>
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
      <SidebarFooter>
        <div className="px-2 py-1 text-xs text-muted-foreground group-data-[collapsible=icon]:hidden">
          v{__APP_VERSION__}
        </div>
      </SidebarFooter>
    </SidebarRoot>
  );
}
