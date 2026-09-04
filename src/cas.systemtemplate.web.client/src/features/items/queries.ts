import { createCrudQueries } from "@shared/api/queryFactory";
import { itemsApi } from "@features/items/api";
import type { CreateItemRequest, ItemDto, UpdateItemRequest } from "@features/items/types";

export const itemQueries = createCrudQueries<ItemDto, CreateItemRequest, UpdateItemRequest>("items", itemsApi);
