import { createBrowserRouter } from "react-router-dom";
import { DashboardLayout } from "@app/layouts/DashboardLayout";
import ComingSoonPage from "@app/pages/ComingSoonPage";
import NotFoundPage from "@app/pages/NotFoundPage";
import UnauthorizedPage from "@app/pages/UnauthorizedPage";
import { AuthGuard } from "@app/routes/AuthGuard";
import { PermissionGuard } from "@app/routes/PermissionGuard";
import { ROUTES } from "@app/routes/routes.config";
import CategoriesPage from "@features/categories/pages/CategoriesPage";
import ItemsPage from "@features/items/pages/ItemsPage";
import SystemConfigurationPage from "@features/system-configuration/pages/SystemConfigurationPage";

export const router = createBrowserRouter(
  [
    {
      element: <AuthGuard />,
      children: [
        {
          element: <DashboardLayout />,
          children: [
            // Placeholders until Plan 01 (Dashboard) and Plan 13 (Executive view). "/" stays
            // ungated and inside the shell: every dead end links back to it, and the old
            // redirect to a gated page left a previewing Admin on the full-screen 403 with
            // no profile menu to exit the preview from.
            {
              path: ROUTES.dashboard,
              element: <ComingSoonPage title="Dashboard" description="The home dashboard is coming soon." />,
            },
            {
              path: ROUTES.executive,
              element: <ComingSoonPage title="Executive view" description="Executive view — coming soon." />,
            },
            {
              element: <PermissionGuard permission="category.view" />,
              children: [{ path: ROUTES.categories, element: <CategoriesPage /> }],
            },
            {
              element: <PermissionGuard permission="item.view" />,
              children: [{ path: ROUTES.items, element: <ItemsPage /> }],
            },
            {
              element: <PermissionGuard permission="systemsettings.view" />,
              children: [
                { path: ROUTES.systemConfiguration, element: <SystemConfigurationPage /> },
              ],
            },
            // Dev-only component showcase. `import.meta.env.DEV` is the literal `false` in a
            // production build, so this branch and its lazy import are dropped from the bundle.
            ...(import.meta.env.DEV
              ? [
                  {
                    path: "/dev/components",
                    lazy: async () => ({
                      Component: (await import("@app/pages/dev/DevComponentsPage")).default,
                    }),
                  },
                ]
              : []),
            // generate-module inserts routes above this line
          ],
        },
      ],
    },
    // Outside AuthGuard: a bad URL should say so rather than bounce an
    // unauthenticated visitor to the identity server first.
    { path: ROUTES.unauthorized, element: <UnauthorizedPage /> },
    { path: "*", element: <NotFoundPage /> },
  ],
  // Derived from vite.config.ts's `base`, not repeated here: `base` is the documented
  // rename token, so a project generated from this template rewrites one string and the
  // router follows. A hard-coded copy would keep pointing at the template's path and
  // every route would 404, with no build or type error to catch it. React Router
  // accepts BASE_URL's trailing slash.
  { basename: import.meta.env.BASE_URL },
);
