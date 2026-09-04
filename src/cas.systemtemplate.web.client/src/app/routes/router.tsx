import { createBrowserRouter, Navigate } from "react-router-dom";
import { DashboardLayout } from "@app/layouts/DashboardLayout";
import { AuthGuard } from "@app/routes/AuthGuard";
import { PermissionGuard } from "@app/routes/PermissionGuard";
import { ROUTES } from "@app/routes/routes.config";
import CategoriesPage from "@features/categories/pages/CategoriesPage";
import ItemsPage from "@features/items/pages/ItemsPage";

export const router = createBrowserRouter(
  [
    {
      element: <AuthGuard />,
      children: [
        {
          element: <DashboardLayout />,
          children: [
            { path: ROUTES.dashboard, element: <Navigate to={ROUTES.categories} replace /> },
            {
              element: <PermissionGuard permission="category.view" />,
              children: [{ path: ROUTES.categories, element: <CategoriesPage /> }],
            },
            {
              element: <PermissionGuard permission="item.view" />,
              children: [{ path: ROUTES.items, element: <ItemsPage /> }],
            },
          ],
        },
      ],
    },
    { path: "*", element: <div className="p-8">Page not found.</div> },
  ],
  { basename: "/cas/systemtemplate" },
);
