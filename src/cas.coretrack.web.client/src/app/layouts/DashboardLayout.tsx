import { Outlet } from "react-router-dom";
import { Footer } from "@app/layouts/Footer";
import { Header } from "@app/layouts/Header";
import { Sidebar } from "@app/layouts/Sidebar";
import { Card, CardContent } from "@shared/components/ui/card";
import { useThemeShortcut } from "@shared/lib/theme";
import { SidebarInset, SidebarProvider } from "@shared/components/ui/sidebar";
import { TooltipProvider } from "@shared/components/ui/tooltip";

export function DashboardLayout() {
  // "D" toggles light/dark from anywhere in the shell.
  useThemeShortcut();

  return (
    // SidebarMenuButton renders a Radix Tooltip when collapsed, which throws
    // without a provider above it. Wrapping here covers every tooltip in the app.
    <TooltipProvider delayDuration={0}>
      <SidebarProvider>
        <Sidebar />
        {/* min-w-0: as a flex item the inset would otherwise grow to its widest content (a wide
            table), pushing the page past the viewport instead of letting the table scroll. */}
        <SidebarInset className="min-h-svh min-w-0">
          <Header />
          <main className="flex-1 overflow-auto bg-gray-50 p-6 dark:bg-neutral-900">
            {/* One panel per page. Living here rather than in each page means a
                newly generated module gets it without opting in. */}
            <Card className="dark:bg-neutral-800">
              <CardContent>
                <Outlet />
              </CardContent>
            </Card>
          </main>
          <Footer />
        </SidebarInset>
      </SidebarProvider>
    </TooltipProvider>
  );
}
