import type { ReactNode } from "react";
import { Toaster } from "sonner";
import { AuthProvider } from "@app/providers/AuthProvider";
import { MenuProvider } from "@app/providers/MenuProvider";
import { QueryProvider } from "@app/providers/QueryProvider";

/** One root wrapper, so main.tsx never grows a provider pyramid. */
export function AppProviders({ children }: { children: ReactNode }) {
  return (
    <QueryProvider>
      <AuthProvider>
        <MenuProvider>
          {children}
          <Toaster richColors position="top-right" />
        </MenuProvider>
      </AuthProvider>
    </QueryProvider>
  );
}
