import { useForm } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { useNavigate } from "react-router-dom";
import { toast } from "sonner";
import { ROUTES } from "@app/routes/routes.config";
import { ApiError } from "@shared/api/httpClient";
import { applyServerErrors } from "@shared/lib/applyServerErrors";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { useAcknowledgeOvr, useInvalidateOvrs } from "@features/violationReports/queries";
import { ovrAcknowledgeSchema, type OvrAcknowledgeValues } from "@features/violationReports/schema";

const DEFAULTS: OvrAcknowledgeValues = { employeeCommentsCommitments: "", signature: "" };

/**
 * The subject's acknowledgement (BR-OVR-004): comments and commitments, and the signature, both required, with the
 * `version` of the report on screen, so an edit or a supervisor signature made since is refused (409, BR-SIG-008).
 * A 409/404 toasts the server's message and reloads the report; what was typed stays for a reviewed resubmit. On
 * success the employee returns to My records.
 */
export function useAcknowledgeOvrForm(id: number, version: string) {
  const navigate = useNavigate();
  const acknowledge = useAcknowledgeOvr();
  const invalidate = useInvalidateOvrs();
  const form = useForm<OvrAcknowledgeValues>({
    resolver: yupResolver(ovrAcknowledgeSchema),
    defaultValues: DEFAULTS,
    mode: "onSubmit",
  });

  const submit = form.handleSubmit(async (values) => {
    try {
      await acknowledge.mutateAsync({ id, body: { ...values, version } });
      toast.success("Your acknowledgement has been submitted.");
      void navigate(ROUTES.violationReportMyRecords);
    } catch (error) {
      if (applyServerErrors(form, Object.keys(ovrAcknowledgeSchema.fields), error)) return;
      toast.error(apiErrorMessage(error, "Failed to submit your acknowledgement. Please try again."));
      if (error instanceof ApiError && (error.status === 409 || error.status === 404)) void invalidate();
    }
  });

  return { form, submit, isSubmitting: acknowledge.isPending };
}
