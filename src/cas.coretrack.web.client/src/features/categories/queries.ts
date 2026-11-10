import { createCrudQueries } from "@shared/api/queryFactory";
import { categoriesApi } from "@features/categories/api";
import type { CategoryDto, CreateCategoryRequest, UpdateCategoryRequest } from "@features/categories/types";

export const categoryQueries = createCrudQueries<CategoryDto, CreateCategoryRequest, UpdateCategoryRequest>(
  "categories",
  categoriesApi,
);
