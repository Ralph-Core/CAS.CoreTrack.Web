import { IconFileTypeDocx, IconX } from "@tabler/icons-react";
import { useWatch } from "react-hook-form";
import { Button } from "@shared/components/ui/button";
import {
  Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle,
} from "@shared/components/ui/dialog";
import { Input } from "@shared/components/ui/input";
import { Label } from "@shared/components/ui/label";
import { CheckTileGroup } from "@shared/coretrack/components/CheckTileGroup";
import { FileDropzone } from "@shared/coretrack/components/FileDropzone";
import { formatBytes } from "@shared/coretrack/lib/filePurposes";
import { AssignmentFields } from "@features/policies/components/AssignmentFields";
import { useUploadPolicyForm } from "@features/policies/hooks/useUploadPolicyForm";
import { MAX_DOCUMENT_NAME } from "@features/policies/schema";

/**
 * Upload Document (old PolicyTable.jsx dialog; rulings R3, R6, R7): Document Name, the Word file (.docx only,
 * 10 MB), the Assignment Level with its cascading pickers, and the optional required signers. Server 400s land on
 * their fields (`applyServerErrors`).
 */
export function UploadPolicyDialog({ open, onClose }: { open: boolean; onClose: () => void }) {
  const upload = useUploadPolicyForm(open, onClose);
  const { form, roles, setIds, isSubmitting } = upload;
  const [file, roleIds] = useWatch({ control: form.control, name: ["file", "managementRoleIds"] });
  const errors = form.formState.errors;

  return (
    <Dialog open={open} onOpenChange={(next) => !next && upload.close()}>
      <DialogContent className="max-h-[92dvh] overflow-y-auto sm:max-w-2xl">
        <DialogHeader>
          <DialogTitle>Upload Document</DialogTitle>
          <DialogDescription>Publish a Word policy document to the employees who must acknowledge it.</DialogDescription>
        </DialogHeader>
        <form noValidate onSubmit={(event) => void upload.submit(event)} aria-label="Upload document" className="min-w-0 space-y-5">
          <div className="space-y-1.5">
            <Label htmlFor="policy-document-name">Document Name</Label>
            <Input
              id="policy-document-name" maxLength={MAX_DOCUMENT_NAME} disabled={isSubmitting}
              aria-invalid={errors.documentName ? true : undefined}
              aria-describedby={errors.documentName ? "policy-document-name-error" : undefined}
              {...form.register("documentName")}
            />
            {errors.documentName ? <p id="policy-document-name-error" className="text-sm text-destructive">{errors.documentName.message}</p> : null}
          </div>

          {file ? (
            <div className="space-y-1.5">
              <p className="text-sm font-medium">Document File</p>
              <div className="flex items-center gap-3 rounded-lg border border-border px-3 py-2 text-sm">
                <IconFileTypeDocx aria-hidden className="size-5 shrink-0 text-muted-foreground" />
                <span className="min-w-0 flex-1 truncate" title={file.name}>{file.name}</span>
                <span className="shrink-0 text-xs text-muted-foreground">{formatBytes(file.size)}</span>
                <Button
                  type="button" variant="ghost" size="icon-sm" disabled={isSubmitting} aria-label={`Remove ${file.name}`}
                  onClick={() => form.setValue("file", null, { shouldValidate: form.formState.isSubmitted })}
                >
                  <IconX aria-hidden />
                </Button>
              </div>
              {errors.file ? <p className="text-sm text-destructive">{errors.file.message}</p> : null}
            </div>
          ) : (
            <FileDropzone
              purpose="PolicyDocument"
              label="Document File"
              hint="placeholders such as {EmployeeSignature} are filled when signed"
              onFiles={([chosen]) => form.setValue("file", chosen, { shouldValidate: form.formState.isSubmitted })}
              disabled={isSubmitting}
              error={errors.file?.message}
            />
          )}

          <AssignmentFields upload={upload} />

          <CheckTileGroup
            label="Required signers"
            description="Leave empty to use Management."
            options={(roles.data ?? []).map((role) => ({ value: String(role.managementRoleId), label: role.roleLabel, description: role.templatePlaceholder }))}
            value={roleIds.map(String)}
            onChange={(next) => setIds("managementRoleIds", next.map(Number))}
            disabled={isSubmitting}
            error={errors.managementRoleIds?.message}
          />

          <DialogFooter>
            <Button type="button" variant="outline" onClick={upload.close} disabled={isSubmitting}>Close</Button>
            <Button type="submit" disabled={isSubmitting}>{isSubmitting ? "Uploading..." : "Submit"}</Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
