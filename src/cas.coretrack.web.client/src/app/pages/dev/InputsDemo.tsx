import { useState } from "react";
import { FileDropzone } from "@shared/coretrack/components/FileDropzone";
import { FormSection } from "@shared/coretrack/components/FormSection";
import { RichTextField } from "@shared/coretrack/components/RichTextField";
import { formatBytes } from "@shared/coretrack/lib/filePurposes";
import { ShowcaseSection } from "@app/pages/dev/ShowcaseSection";

function FileList({ files }: { files: readonly File[] }) {
  if (files.length === 0) return <p className="text-xs text-muted-foreground">No files handed over yet.</p>;
  return (
    <ul className="text-xs text-muted-foreground" aria-label="Accepted files">
      {files.map((file) => <li key={`${file.name}-${file.size}`}>{file.name} · {formatBytes(file.size)}</li>)}
    </ul>
  );
}

/** The rich-text editor (lazy chunk) and the file dropzones per purpose. */
export function InputsDemo({ readOnly }: { readOnly: boolean }) {
  const [concern, setConcern] = useState("<p>The agent was <strong>late</strong> three times.</p>");
  const [issue, setIssue] = useState("");
  const [pdfs, setPdfs] = useState<File[]>([]);
  const [docs, setDocs] = useState<File[]>([]);

  return (
    <ShowcaseSection
      title="Rich text and file inputs"
      description="The editor loads in its own chunk on first use. Dropzones show the accepted types and limit from the server's purpose table and reject other files before any upload."
    >
      <FormSection title="Concern / Issue" description="Minimal toolbar: bold, italic, underline, lists, link. Tab leaves the editor.">
        <RichTextField label="Concern" value={concern} onChange={setConcern} readOnly={readOnly} placeholder="Describe the concern" />
        <p className="text-xs break-all text-muted-foreground" aria-live="polite">HTML: {concern || "(empty)"}</p>
        <RichTextField
          label="Issue"
          value={issue}
          onChange={setIssue}
          readOnly={readOnly}
          placeholder="Required"
          error={issue ? undefined : "Issue is required."}
          minHeight="5rem"
        />
        <RichTextField label="Incident (read-only)" value={concern} onChange={() => undefined} readOnly />
      </FormSection>

      <FormSection title="Supporting Documents" description="One PDF (coaching attachment), or several Word files (policy document).">
        <FileDropzone purpose="CoachingAttachment" label="Supporting Documents" onFiles={setPdfs} disabled={readOnly} />
        <FileList files={pdfs} />
        <FileDropzone purpose="PolicyDocument" label="Policy documents" multiple onFiles={setDocs} disabled={readOnly} />
        <FileList files={docs} />
      </FormSection>

      <FormSection title="File Manager" description="Allowed types are data (Plan 06). With none passed, nothing is accepted; with an override, those types are.">
        <FileDropzone purpose="FileManager" label="Upload Files (no types configured)" onFiles={() => undefined} />
        <FileDropzone
          purpose="FileManager"
          label="Upload Files (PDF, XLSX override, 2 MB)"
          accept={["pdf", "xlsx"]}
          maxBytes={2 * 1024 * 1024}
          multiple
          hint="Types from the File Manager settings"
          onFiles={() => undefined}
        />
      </FormSection>
    </ShowcaseSection>
  );
}
