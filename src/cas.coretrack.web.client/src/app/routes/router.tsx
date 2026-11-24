import { createBrowserRouter } from "react-router-dom";
import { DashboardLayout } from "@app/layouts/DashboardLayout";
import HomePage from "@features/dashboard/pages/HomePage";
import ComingSoonPage from "@app/pages/ComingSoonPage";
import NotFoundPage from "@app/pages/NotFoundPage";
import UnauthorizedPage from "@app/pages/UnauthorizedPage";
import { AuthGuard } from "@app/routes/AuthGuard";
import { PermissionGuard } from "@app/routes/PermissionGuard";
import { ROUTES } from "@app/routes/routes.config";
import SystemConfigurationPage from "@features/system-configuration/pages/SystemConfigurationPage";
import MyScorecardsPage from "@features/scorecards/pages/MyScorecardsPage";
import ScorecardAcknowledgePage from "@features/scorecards/pages/ScorecardAcknowledgePage";
import ScorecardDashboardPage from "@features/scorecards/pages/ScorecardDashboardPage";
import ScorecardDetailPage from "@features/scorecards/pages/ScorecardDetailPage";
import ScorecardEntryPage from "@features/scorecards/pages/ScorecardEntryPage";

export const router = createBrowserRouter(
  [
    {
      element: <AuthGuard />,
      children: [
        {
          element: <DashboardLayout />,
          children: [
            // "/" is the Home page (Plan 01); Executive view is a placeholder until Plan 13. "/" stays
            // ungated and inside the shell: every dead end links back to it, and the old
            // redirect to a gated page left a previewing Admin on the full-screen 403 with
            // no profile menu to exit the preview from.
            {
              path: ROUTES.dashboard,
              element: <HomePage />,
            },
            {
              path: ROUTES.executive,
              element: <ComingSoonPage title="Executive view" description="Executive view — coming soon." />,
            },
            {
              element: <PermissionGuard permission="systemsettings.view" />,
              children: [
                { path: ROUTES.systemConfiguration, element: <SystemConfigurationPage /> },
              ],
            },
            // Scorecard (Plan 02). Guards spell the ScorecardsController [HasPermission] strings.
            {
              element: <PermissionGuard permission="scorecard.view" />,
              children: [
                { path: ROUTES.scorecards, element: <ScorecardDashboardPage /> },
                { path: ROUTES.scorecardMyRecords, element: <MyScorecardsPage /> },
                { path: ROUTES.scorecardDetail, element: <ScorecardDetailPage /> },
              ],
            },
            {
              element: <PermissionGuard permission="scorecard.create" />,
              children: [{ path: ROUTES.scorecardNew, element: <ScorecardEntryPage /> }],
            },
            {
              element: <PermissionGuard permission="scorecard.acknowledge" />,
              children: [{ path: ROUTES.scorecardAcknowledge, element: <ScorecardAcknowledgePage /> }],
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
