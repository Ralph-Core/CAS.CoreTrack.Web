import { useState } from "react";
import { toast } from "sonner";
import { ApiError } from "@shared/api/httpClient";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { useAcknowledgePolicy, useInvalidatePolicies } from "@features/policies/queries";

/**
 * ACKNOWLEDGE AND SIGN (BR-POL-005, ruling R5): POST /{id}/acknowledge with the chosen signature, through the shared
 * SignatureDialog. Success refetches the header (the button gives way to the acknowledged date) and the preview (now
 * stamped with the signature). A 409 ("You have already acknowledged this document.", "This document is not
 * assigned to you.") or 404 toasts the server's message, refetches and closes the dialog; any other failure keeps
 * the dialog open with the message.
 */
export function usePolicyAcknowledge(documentId: number) {
  const acknowledge = useAcknowledgePolicy();
  const invalidate = useInvalidatePolicies();
  const [signing, setSigning] = useState(false);

  async function sign(signature: string) {
    try {
      await acknowledge.mutateAsync({ id: documentId, signature });
      toast.success("Document acknowledged successfully!");
    } catch (error) {
      if (!(error instanceof ApiError && (error.status === 409 || error.status === 404))) throw error;
      toast.error(apiErrorMessage(error, "This document changed. It has been reloaded."));
      void invalidate();
    }
  }

  return { signing, setSigning, sign };
}
