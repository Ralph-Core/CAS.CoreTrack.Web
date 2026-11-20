import { useState } from "react";
import { PageHeader } from "@shared/components/common/PageHeader";
import { cn } from "@shared/lib/cn";
import { PILL_CLASS, SELECTED_CLASS } from "@shared/coretrack/lib/pill";
import { DataPartsDemo } from "@app/pages/dev/DataPartsDemo";
import { FormPartsDemo } from "@app/pages/dev/FormPartsDemo";
import { InputsDemo } from "@app/pages/dev/InputsDemo";
import { RecordShellDemo } from "@app/pages/dev/RecordShellDemo";
import { RowMenuDemo } from "@app/pages/dev/RowMenuDemo";
import { SignatureDemo } from "@app/pages/dev/SignatureDemo";

/**
 * DEV ONLY: every CoreTrack shared part in its states, for the 1280 / 900 / 380 px light and
 * dark walk-through. Registered in the router only when `import.meta.env.DEV`, so it is not
 * in production builds. "Read-only view" passes readOnly to the parts (as HR view-only does);
 * a real Admin preview from the profile menu makes them read-only on its own.
 */
export default function DevComponentsPage() {
  const [readOnly, setReadOnly] = useState(false);

  return (
    <div className="space-y-6">
      <PageHeader
        title="CoreTrack component showcase"
        description="Development build only. Shared page parts in their states."
        action={
          <button
            type="button"
            aria-pressed={readOnly}
            data-selected={readOnly || undefined}
            className={cn(PILL_CLASS, SELECTED_CLASS)}
            onClick={() => setReadOnly((value) => !value)}
          >
            Read-only view
          </button>
        }
      />
      <RowMenuDemo readOnly={readOnly} />
      <RecordShellDemo />
      <SignatureDemo readOnly={readOnly} />
      <FormPartsDemo readOnly={readOnly} />
      <InputsDemo readOnly={readOnly} />
      <DataPartsDemo />
    </div>
  );
}
