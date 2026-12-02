import { useMemo } from "react";
import { useForm } from "react-hook-form";
import { useQueryClient } from "@tanstack/react-query";
import { yupResolver } from "@hookform/resolvers/yup";
import { useNavigate } from "react-router-dom";
import { toast } from "sonner";
import { ApiError } from "@shared/api/httpClient";
import { applyServerErrors } from "@shared/lib/applyServerErrors";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { useOvrTickCascade } from "@features/violationReports/hooks/useOvrTickCascade";
import { keptFromDetail, ticksFromDetail, toTickRequests } from "@features/violationReports/lib/cascade";
import { isStaleTick, remapOvrErrors, tickFieldNames } from "@features/violationReports/lib/formErrors";
import { ovrPath } from "@features/violationReports/lib/ovrRules";
import { withCurrentLeads } from "@features/violationReports/lib/recordView";
import { ovrQueries, useInvalidateOvrs, useOvrTeamLeads } from "@features/violationReports/queries";
import { ovrEditSchema, type OvrEditValues } from "@features/violationReports/schema";
import type { OvrDetailDto } from "@features/violationReports/types";

const FIELDS = Object.keys(ovrEditSchema.fields);

/** The edit form's starting values: the report as saved. */
function valuesFrom(record: OvrDetailDto): OvrEditValues {
  return {
    employeeId: record.employeeId,
    teamLead1Id: record.teamLeads[0]?.employeeId ?? 0,
    teamLead2Id: record.teamLeads[1]?.employeeId ?? 0,
    ...ticksFromDetail(record),
    discussionSummary: record.discussionSummary ?? "",
    violationSummary: record.violationSummary ?? "",
    supervisorCommentsCommitments: record.supervisorCommentsCommitments ?? "",
    additionalNotes: record.additionalNotes ?? "",
  };
}

/**
 * The edit page (BR-SIG-002): team leads, ticks and the four write-ups, until the employee signs. The employee and
 * the signatures never change here (the supervisor signs from the report). The report's own ticks stay even if the
 * setup retired them since (ruling R14). A 409 (signed or changed meanwhile) or a 404 shows the server's message
 * and reloads the report; a 400 lands on its field or tick.
 */
export function useOvrEditForm(record: OvrDetailDto) {
  const navigate = useNavigate();
  const update = ovrQueries.useUpdate();
  const invalidate = useInvalidateOvrs();
  const queryClient = useQueryClient();
  const picker = useOvrTeamLeads();
  const values = useMemo(() => valuesFrom(record), [record]);
  const kept = useMemo(() => keptFromDetail(record), [record]);
  const form = useForm<OvrEditValues>({ resolver: yupResolver(ovrEditSchema), values, mode: "onSubmit" });
  const cascade = useOvrTickCascade(form, kept);
  const teamLeads = { data: withCurrentLeads(picker.data, record), isLoading: picker.isLoading };

  const save = form.handleSubmit(async (edited) => {
    try {
      await update.mutateAsync({
        id: record.id,
        payload: {
          teamLeadIds: [edited.teamLead1Id, edited.teamLead2Id].filter((id) => id > 0),
          ...toTickRequests(edited),
          discussionSummary: edited.discussionSummary,
          violationSummary: edited.violationSummary,
          supervisorCommentsCommitments: edited.supervisorCommentsCommitments,
          additionalNotes: edited.additionalNotes,
        },
      });
      toast.success("Violation report updated successfully.");
      void navigate(ovrPath(record.id));
    } catch (error) {
      if (isStaleTick(error)) void queryClient.invalidateQueries({ queryKey: [...ovrQueries.keys.all, "cascade"] });
      if (applyServerErrors(form, [...FIELDS, ...tickFieldNames(edited)], remapOvrErrors(error))) return;
      toast.error(apiErrorMessage(error, "Failed to update the violation report. Please try again."));
      if (error instanceof ApiError && (error.status === 409 || error.status === 404)) void invalidate();
    }
  });

  return { form, cascade, teamLeads, save, isSaving: update.isPending };
}

export type OvrEdit = ReturnType<typeof useOvrEditForm>;
