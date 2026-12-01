import { Fragment } from "react";
import {
  Breadcrumb, BreadcrumbItem, BreadcrumbList, BreadcrumbPage, BreadcrumbSeparator,
} from "@shared/components/ui/breadcrumb";
import type { BreadcrumbDto } from "@features/fileManager/types";

interface FolderBreadcrumbProps {
  /** Top level first, ending with the open folder (empty at the top level). */
  trail: readonly BreadcrumbDto[];
  onOpen: (folderId: number | null) => void;
}

const link = "rounded-sm underline-offset-4 outline-none hover:text-foreground hover:underline focus-visible:ring-3 focus-visible:ring-ring/50";

/** "All files / Forms / 2026": every step but the last is a button that opens that folder. */
export function FolderBreadcrumb({ trail, onOpen }: FolderBreadcrumbProps) {
  return (
    <Breadcrumb aria-label="Folder path">
      <BreadcrumbList>
        <BreadcrumbItem>
          {trail.length === 0 ? <BreadcrumbPage>All files</BreadcrumbPage> : (
            <button type="button" className={link} onClick={() => onOpen(null)}>All files</button>
          )}
        </BreadcrumbItem>
        {trail.map((step, index) => (
          <Fragment key={step.folderId}>
            <BreadcrumbSeparator />
            <BreadcrumbItem className="min-w-0">
              {index === trail.length - 1 ? <BreadcrumbPage className="break-words">{step.folderName}</BreadcrumbPage> : (
                <button type="button" className={`${link} break-words`} onClick={() => onOpen(step.folderId)}>{step.folderName}</button>
              )}
            </BreadcrumbItem>
          </Fragment>
        ))}
      </BreadcrumbList>
    </Breadcrumb>
  );
}
