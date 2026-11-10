import { createCrudApi } from "@shared/api/crudFactory";
import type { CreateItemRequest, ItemDto, UpdateItemRequest } from "@features/items/types";

export const itemsApi = createCrudApi<ItemDto, CreateItemRequest, UpdateItemRequest>("items");
