import { request, requestVoid } from "@shared/api/httpClient";
import type { DataTableRequest, DataTableResponse, DropDownDto } from "@shared/types/api.types";

export interface CrudApi<TDto, TCreate, TUpdate> {
  readonly resource: string;
  getAll(): Promise<TDto[]>;
  getById(id: number): Promise<TDto>;
  getDropDown(): Promise<DropDownDto[]>;
  getTable(body: DataTableRequest, params?: Record<string, unknown>): Promise<DataTableResponse<TDto>>;
  create(payload: TCreate): Promise<TDto>;
  update(id: number, payload: TUpdate): Promise<TDto>;
  remove(id: number): Promise<void>;
}

/**
 * One resource name in, a complete typed API surface out.
 * Replaces the ~35-line hand-written api file every feature used to carry.
 * A feature that needs an extra endpoint spreads this and adds it.
 */
export function createCrudApi<TDto, TCreate, TUpdate>(
  resource: string,
): CrudApi<TDto, TCreate, TUpdate> {
  const base = `/api/${resource}`;

  return {
    resource,
    getAll: () => request<TDto[]>({ url: base, method: "GET" }),
    getById: (id) => request<TDto>({ url: `${base}/${id}`, method: "GET" }),
    getDropDown: () => request<DropDownDto[]>({ url: `${base}/dropdown`, method: "GET" }),
    getTable: (body, params) =>
      request<DataTableResponse<TDto>>({ url: `${base}/table`, method: "POST", data: body, params }),
    create: (payload) => request<TDto>({ url: base, method: "POST", data: payload }),
    update: (id, payload) => request<TDto>({ url: `${base}/${id}`, method: "PUT", data: payload }),
    remove: (id) => requestVoid({ url: `${base}/${id}`, method: "DELETE" }),
  };
}
