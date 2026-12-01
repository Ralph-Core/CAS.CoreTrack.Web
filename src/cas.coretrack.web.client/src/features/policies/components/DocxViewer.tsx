import { useEffect, useRef, useState } from "react";
import { IconAlertTriangle } from "@tabler/icons-react";
import { Skeleton } from "@shared/components/ui/skeleton";
import { cn } from "@shared/lib/cn";
import {
  DOCX_FRAME_SANDBOX, DOCX_FRAME_SRCDOC, DOCX_RENDER_OPTIONS, neutralizeLinks,
} from "@features/policies/lib/docxView";

interface DocxViewerProps {
  /** The .docx bytes (fetched through the authenticated client). */
  blob: Blob;
  /** The frame's accessible name, e.g. "Code of Conduct". */
  title: string;
  className?: string;
}

/**
 * Renders a .docx with `docx-preview` inside a sandboxed, network-blocked frame (see `lib/docxView.ts` for why).
 * The library is loaded on first use, so it stays out of the main bundle. A document the library cannot read shows
 * a message instead (the Download button next to the viewer still works).
 */
export function DocxViewer({ blob, title, className }: DocxViewerProps) {
  const frameRef = useRef<HTMLIFrameElement>(null);
  const [frameReady, setFrameReady] = useState(false);
  // Which blob the frame shows, and whether it rendered: anything else is "rendering".
  const [rendered, setRendered] = useState<{ blob: Blob; ok: boolean } | null>(null);

  useEffect(() => {
    const frameDocument = frameRef.current?.contentDocument;
    const root = frameDocument?.querySelector("[data-docx-root]");
    if (!frameReady || !frameDocument || !root) return;
    let current = true;
    const styles = frameDocument.createElement("div");
    const body = frameDocument.createElement("div");
    root.replaceChildren(styles, body);
    import("docx-preview")
      .then(({ renderAsync }) => renderAsync(blob, body, styles, DOCX_RENDER_OPTIONS))
      .then(() => {
        neutralizeLinks(body);
        if (current) setRendered({ blob, ok: true });
      })
      .catch(() => {
        if (current) setRendered({ blob, ok: false });
      });
    return () => {
      current = false;
    };
  }, [blob, frameReady]);

  const status = rendered?.blob === blob ? (rendered.ok ? "done" : "failed") : "rendering";

  return (
    <div className={cn("relative min-h-0 overflow-hidden rounded-lg border border-border bg-muted", className)}>
      <iframe
        ref={frameRef}
        title={title}
        srcDoc={DOCX_FRAME_SRCDOC}
        sandbox={DOCX_FRAME_SANDBOX}
        referrerPolicy="no-referrer"
        onLoad={() => setFrameReady(true)}
        className={cn("size-full", status === "done" ? "" : "invisible")}
      />
      {status === "rendering" ? (
        <div role="status" aria-label="Loading the document" className="absolute inset-0 space-y-3 p-6">
          <Skeleton className="mx-auto h-6 w-2/3" />
          <Skeleton className="mx-auto h-4 w-5/6" />
          <Skeleton className="mx-auto h-4 w-4/6" />
          <Skeleton className="mx-auto h-4 w-5/6" />
        </div>
      ) : null}
      {status === "failed" ? (
        <div role="alert" className="absolute inset-0 flex items-center justify-center p-6">
          <p className="flex max-w-sm items-start gap-2 text-sm">
            <IconAlertTriangle aria-hidden className="mt-0.5 size-4 shrink-0 text-destructive" />
            This document could not be displayed here. Download it to open it in Word.
          </p>
        </div>
      ) : null}
    </div>
  );
}
