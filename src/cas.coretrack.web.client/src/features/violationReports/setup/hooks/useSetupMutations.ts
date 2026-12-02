import type { UseMutationResult } from "@tanstack/react-query";
import { toast } from "sonner";
import type { ApiError } from "@shared/api/httpClient";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { useInvalidateSetup } from "@features/violationReports/setup/queries";

interface Mutating<D, C, U> {
  useCreate(): UseMutationResult<D, ApiError, C>;
  useUpdate(): UseMutationResult<D, ApiError, { id: number; payload: U }>;
  useRemove(): UseMutationResult<void, ApiError, number>;
}

/**
 * Create / update / retire of one setup list. Each call refetches every setup list and the report form's cascade
 * (names and options depend on each other). Failures (the server's 409 text included) surface through `attempt`.
 */
export function useSetupMutations<D, C, U>(queries: Mutating<D, C, U>) {
  const create = queries.useCreate();
  const update = queries.useUpdate();
  const remove = queries.useRemove();
  const invalidate = useInvalidateSetup();
  return {
    create: async (body: C) => { await create.mutateAsync(body); await invalidate(); },
    update: async (id: number, payload: U) => { await update.mutateAsync({ id, payload }); await invalidate(); },
    retire: async (id: number) => { await remove.mutateAsync(id); await invalidate(); },
  };
}

/** Runs a change, toasts the outcome and never throws, so a confirm dialog closes either way. */
export async function attempt(change: () => Promise<unknown>, success: string): Promise<void> {
  try {
    await change();
    toast.success(success);
  } catch (error) {
    toast.error(apiErrorMessage(error, "Could not save that."));
  }
}
