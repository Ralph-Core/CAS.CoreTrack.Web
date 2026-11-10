import { createCrudApi } from "@shared/api/crudFactory";
import type { CategoryDto, CreateCategoryRequest, UpdateCategoryRequest } from "@features/categories/types";

export const categoriesApi = createCrudApi<CategoryDto, CreateCategoryRequest, UpdateCategoryRequest>("categories");
