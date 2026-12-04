import { HttpResponse, http } from "msw";
import { PREVIEW_HEADER } from "@shared/coretrack/lib/preview";
import type {
  AllowedTypeDto, FileItemDto, FolderContentsDto, FolderItemDto, FolderNodeDto, TrashItemDto,
} from "@features/fileManager/types";
import { mockUser } from "./fixtures";
import { manilaNow, nameOf, person } from "./scorecards";

/**
 * Mirrors FileManagerController for UI work: the DTO shapes, the envelope, the names and texts of the 400 / 404 / 409
 * answers (ruling R13 to R16), the Trash with its shared delete stamp, Restore, and Purge. Shape only: the real
 * rules, the content check and the contract are the server's.
 *
 * Dev walk-throughs only: `sessionStorage["coretrack.mock.fmgActAs"] = "nonadmin"` makes every route answer the
 * way the server answers a caller whose effective access types lack ADMIN (409, ruling R13).
 */
const base = "/api/file-manager";
const MB = 1024 * 1024;
const ADMIN_ONLY = "File Manager is for Administrators only.";

const ALLOWED: AllowedTypeDto[] = [
  ["pdf", "application/pdf", 10], ["doc", "application/msword", 10],
  ["docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", 10],
  ["xls", "application/vnd.ms-excel", 10], ["xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", 10],
  ["csv", "text/csv", 5], ["ppt", "application/vnd.ms-powerpoint", 10],
  ["pptx", "application/vnd.openxmlformats-officedocument.presentationml.presentation", 10],
  ["txt", "text/plain", 2], ["jpg", "image/jpeg", 5], ["jpeg", "image/jpeg", 5], ["png", "image/png", 5], ["gif", "image/gif", 5],
].map(([ext, contentType, mb]) => ({ extension: `.${ext}`, contentType: contentType as string, maxBytes: (mb as number) * MB }));
const INLINE = new Set([".pdf", ".png", ".jpg", ".jpeg", ".gif", ".txt"]);

interface Stamp { at: string; by: number }
interface Folder { id: number; parent?: number; name: string; createdAt: string; trashed?: Stamp; purged?: boolean }
interface Stored { id: number; folder?: number; name: string; extension: string; contentType: string; uploadedAt: string; bytes: Uint8Array; trashed?: Stamp; purged?: boolean }

const PNG = Uint8Array.from(atob("iVBORw0KGgoAAAANSUhEUgAAADAAAAAQCAIAAADfzGvmAAAAKklEQVR42mNYLG9KEpImEdwkETCMOmjUQaMOGnXQqINGHTTqoFEH0ddBAM6X0y5MCo2lAAAAAElFTkSuQmCC"), (c) => c.charCodeAt(0));
const text = (value: string) => new TextEncoder().encode(value);
const PDF = text(`%PDF-1.4
1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj
2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj
3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 300 200]/Contents 4 0 R/Resources<</Font<</F1 5 0 R>>>>>>endobj
4 0 obj<</Length 55>>stream
BT /F1 18 Tf 30 100 Td (Sample PDF for the File Manager) Tj ET
endstream
endobj
5 0 obj<</Type/Font/Subtype/Type1/BaseFont/Helvetica>>endobj
trailer<</Root 1 0 R>>
%%EOF`);

const at = (day: number) => `2026-11-${String(day).padStart(2, "0")}T09:30:00`;
const folders: Folder[] = [
  { id: 1, name: "HR Forms", createdAt: at(3) },
  { id: 2, parent: 1, name: "2026", createdAt: at(4) },
  { id: 3, parent: 1, name: "Templates", createdAt: at(4) },
  { id: 4, name: "Training Materials", createdAt: at(5) },
  { id: 5, parent: 4, name: "Onboarding", createdAt: at(6) },
];
const files: Stored[] = [
  { id: 1, folder: 2, name: "Leave Form.pdf", extension: ".pdf", contentType: "application/pdf", uploadedAt: at(7), bytes: PDF },
  { id: 2, folder: 2, name: "Org Chart.png", extension: ".png", contentType: "image/png", uploadedAt: at(8), bytes: PNG },
  { id: 3, folder: 2, name: "Policy Draft.docx", extension: ".docx", contentType: ALLOWED[2].contentType, uploadedAt: at(9), bytes: text("PK mock docx") },
  { id: 4, folder: 3, name: "Notes.txt", extension: ".txt", contentType: "text/plain", uploadedAt: at(10), bytes: text("Template notes.\nSecond line.") },
  { id: 5, folder: 5, name: "Welcome Deck.pptx", extension: ".pptx", contentType: ALLOWED[8].contentType, uploadedAt: at(11), bytes: text("PK mock pptx") },
  { id: 6, name: "Company Handbook.pdf", extension: ".pdf", contentType: "application/pdf", uploadedAt: at(12), bytes: PDF },
];
let nextFolder = 6;
let nextFile = 7;

const ok = <T,>(data?: T, message = "") => HttpResponse.json({ isSuccess: true, message, data });
const fail = (status: number, message: string, errors?: Record<string, string[]>) => HttpResponse.json({ isSuccess: false, message, errors }, { status });
const invalid = (errors: Record<string, string[]>) => fail(400, "One or more validation errors occurred.", errors);
const noFolder = (id: unknown) => fail(404, `Folder with id ${String(id)} was not found.`);
const noFile = (id: unknown) => fail(404, `File with id ${String(id)} was not found.`);

const liveFolder = (id: unknown) => folders.find((f) => f.id === Number(id) && !f.trashed && !f.purged);
const liveFile = (id: unknown) => files.find((f) => f.id === Number(id) && !f.trashed && !f.purged);
const childrenOf = (parent?: number) => folders.filter((f) => f.parent === parent && !f.trashed && !f.purged);
const filesIn = (folder?: number) => files.filter((f) => f.folder === folder && !f.trashed && !f.purged);
const byName = (a: { name: string }, b: { name: string }) => a.name.localeCompare(b.name);
const same = (a: string, b: string) => a.toLowerCase() === b.toLowerCase();

function descendants(id: number): number[] {
  return folders.filter((f) => f.parent === id).flatMap((f) => [f.id, ...descendants(f.id)]);
}
function sizeOf(id: number): number {
  return filesIn(id).reduce((n, f) => n + f.bytes.length, 0) + childrenOf(id).reduce((n, f) => n + sizeOf(f.id), 0);
}
function trail(id?: number): { folderId: number; folderName: string }[] {
  const folder = folders.find((f) => f.id === id);
  return folder ? [...trail(folder.parent), { folderId: folder.id, folderName: folder.name }] : [];
}
function pathOf(id?: number): string {
  return trail(id).map((s) => s.folderName).join(" / ");
}

const fileDto = (f: Stored): FileItemDto => ({
  fileId: f.id, folderId: f.folder, fileName: f.name, extension: f.extension, contentType: f.contentType,
  sizeBytes: f.bytes.length, uploadedAt: f.uploadedAt, viewInline: INLINE.has(f.extension),
});
const folderDto = (f: Folder): FolderItemDto => ({
  folderId: f.id, parentFolderId: f.parent, folderName: f.name, createdAt: f.createdAt,
  itemCount: childrenOf(f.id).length + filesIn(f.id).length, sizeBytes: sizeOf(f.id),
});

const NAME_ERROR = 'The name contains invalid characters. It cannot contain \\ / : * ? " < > | or control characters, and cannot be . or ..';
function nameProblem(name: unknown): string | null {
  const value = typeof name === "string" ? name.trim() : "";
  if (!value) return "Enter a name.";
  return /[\\/:*?"<>|]/.test(value) || value === "." || value === ".." ? NAME_ERROR : null;
}

const refused = (request: Request) =>
  sessionStorage.getItem("coretrack.mock.fmgActAs") === "nonadmin" || request.headers.has(PREVIEW_HEADER);

function bytesResponse(f: Stored, inline: boolean) {
  const disposition = `${inline ? "inline" : "attachment"}; filename="${encodeURIComponent(f.name)}"`;
  return new HttpResponse(f.bytes as BodyInit, { headers: { "Content-Type": f.contentType, "Content-Disposition": disposition } });
}

/** Final fix wave (5b ruling): the server resolves the HRIS name of who deleted an item. */
const deletedByName = (by: number) =>
  by === mockUser.referenceId ? mockUser.fullName : person(by) ? nameOf(person(by)!) : `Employee #${by}`;

function trashList(): TrashItemDto[] {
  const top = (parent: number | undefined, stamp: Stamp) => {
    const p = folders.find((f) => f.id === parent);
    return !p || p.trashed?.at !== stamp.at;
  };
  const folderItems = folders.filter((f) => f.trashed && !f.purged && top(f.parent, f.trashed))
    .map((f): TrashItemDto => ({ itemType: "folder", id: f.id, name: f.name, location: pathOf(f.parent), deletedAt: f.trashed!.at, deletedBy: f.trashed!.by, deletedByName: deletedByName(f.trashed!.by) }));
  const fileItems = files.filter((f) => f.trashed && !f.purged && top(f.folder, f.trashed))
    .map((f): TrashItemDto => ({ itemType: "file", id: f.id, name: f.name, extension: f.extension, sizeBytes: f.bytes.length, location: pathOf(f.folder), deletedAt: f.trashed!.at, deletedBy: f.trashed!.by, deletedByName: deletedByName(f.trashed!.by) }));
  return [...folderItems, ...fileItems].sort((a, b) => b.deletedAt.localeCompare(a.deletedAt));
}

export const fileManagerHandlers = [
  http.all(`${base}/*`, ({ request }) => (refused(request) ? fail(409, ADMIN_ONLY) : undefined)),

  http.get(`${base}/folders/tree`, () =>
    ok<FolderNodeDto[]>(folders.filter((f) => !f.trashed && !f.purged).sort((a, b) => a.name.localeCompare(b.name))
      .map((f) => ({ folderId: f.id, parentFolderId: f.parent, folderName: f.name })))),

  http.get(`${base}/folders/:id`, ({ params }) => {
    const folder = params.id === "root" ? undefined : liveFolder(params.id);
    if (params.id !== "root" && !folder) return noFolder(params.id);
    return ok<FolderContentsDto>({
      folderId: folder?.id, folderName: folder?.name, parentFolderId: folder?.parent, breadcrumb: trail(folder?.id),
      folders: childrenOf(folder?.id).sort(byName).map(folderDto),
      files: filesIn(folder?.id).sort(byName).map(fileDto),
    });
  }),

  http.get(`${base}/allowed-types`, () => ok(ALLOWED)),

  http.post(`${base}/folders`, async ({ request }) => {
    const body = (await request.json()) as { parentFolderId?: number | null; name?: string };
    const problem = nameProblem(body.name);
    if (problem) return invalid({ Name: [problem] });
    const parent = body.parentFolderId ?? undefined;
    if (parent !== undefined && !liveFolder(parent)) return noFolder(parent);
    if (childrenOf(parent).some((f) => same(f.name, body.name!.trim()))) return fail(409, "A folder with the same name already exists.");
    const created: Folder = { id: nextFolder++, parent, name: body.name!.trim(), createdAt: manilaNow() };
    folders.push(created);
    return ok(folderDto(created), "Folder created successfully.");
  }),

  http.put(`${base}/folders/:id/rename`, async ({ request, params }) => {
    const folder = liveFolder(params.id);
    if (!folder) return noFolder(params.id);
    const body = (await request.json()) as { name?: string };
    const problem = nameProblem(body.name);
    if (problem) return invalid({ Name: [problem] });
    if (childrenOf(folder.parent).some((f) => f.id !== folder.id && same(f.name, body.name!.trim()))) return fail(409, "A folder with the same name already exists.");
    folder.name = body.name!.trim();
    return ok(undefined, "Folder renamed successfully.");
  }),

  http.put(`${base}/folders/:id/move`, async ({ request, params }) => {
    const folder = liveFolder(params.id);
    if (!folder) return noFolder(params.id);
    const target = ((await request.json()) as { targetFolderId?: number | null }).targetFolderId ?? undefined;
    if (target !== undefined && !liveFolder(target)) return noFolder(target);
    if (target === folder.id || (target !== undefined && descendants(folder.id).includes(target))) {
      return fail(409, "A folder cannot be moved into itself or one of its subfolders.");
    }
    if (childrenOf(target).some((f) => f.id !== folder.id && same(f.name, folder.name))) return fail(409, "A folder with the same name already exists.");
    folder.parent = target;
    return ok(undefined, "Folder moved successfully.");
  }),

  http.delete(`${base}/folders/:id`, ({ params }) => {
    const folder = liveFolder(params.id);
    if (!folder) return noFolder(params.id);
    const stamp: Stamp = { at: manilaNow(), by: mockUser.referenceId };
    const ids = new Set([folder.id, ...descendants(folder.id).filter((id) => liveFolder(id))]);
    folders.filter((f) => ids.has(f.id)).forEach((f) => { f.trashed = stamp; });
    files.filter((f) => f.folder !== undefined && ids.has(f.folder) && !f.trashed).forEach((f) => { f.trashed = stamp; });
    return ok(undefined, "Folder moved to the Trash.");
  }),

  http.post(`${base}/files`, async ({ request }) => {
    const form = await request.formData();
    const folderField = form.get("FolderId");
    const folder = folderField ? Number(folderField) : undefined;
    const uploads = form.getAll("files").filter((v): v is File => v instanceof File);
    if (uploads.length === 0) return invalid({ files: ["No file uploaded."] });
    if (uploads.length > 5) return invalid({ files: ["Upload at most 5 files at a time."] });
    if (folder !== undefined && !liveFolder(folder)) return noFolder(folder);
    const names = uploads.map((f) => f.name);
    if (new Set(names.map((n) => n.toLowerCase())).size !== names.length || names.some((n) => filesIn(folder).some((f) => same(f.name, n)))) {
      return fail(409, "A file with the same name already exists.");
    }
    const errors: Record<string, string[]> = {};
    uploads.forEach((file, i) => {
      const extension = file.name.includes(".") ? file.name.slice(file.name.lastIndexOf(".")).toLowerCase() : "";
      const type = ALLOWED.find((t) => t.extension === extension);
      // Dev only: a name containing "bad" stands for a file whose content does not match its type.
      if (!type) errors[`files[${i}]`] = ["This file type is not allowed."];
      else if (file.size > type.maxBytes) errors[`files[${i}]`] = ["The file is too large."];
      else if (/bad/i.test(file.name)) errors[`files[${i}]`] = ["The file's content does not match its type."];
    });
    if (Object.keys(errors).length > 0) return invalid(errors);
    const saved: Stored[] = [];
    for (const file of uploads) {
      const extension = file.name.slice(file.name.lastIndexOf(".")).toLowerCase();
      saved.push({
        id: nextFile++, folder, name: file.name, extension, contentType: ALLOWED.find((t) => t.extension === extension)!.contentType,
        uploadedAt: manilaNow(), bytes: new Uint8Array(await file.arrayBuffer()),
      });
    }
    files.push(...saved);
    return ok(saved.map(fileDto), `${saved.length} file(s) uploaded successfully.`);
  }),

  http.put(`${base}/files/:id/rename`, async ({ request, params }) => {
    const file = liveFile(params.id);
    if (!file) return noFile(params.id);
    const body = (await request.json()) as { name?: string };
    const problem = nameProblem(body.name);
    if (problem) return invalid({ Name: [problem] });
    const name = body.name!.trim();
    if ((name.includes(".") ? name.slice(name.lastIndexOf(".")).toLowerCase() : "") !== file.extension) return invalid({ Name: ["The file extension cannot be changed."] });
    if (filesIn(file.folder).some((f) => f.id !== file.id && same(f.name, name))) return fail(409, "A file with the same name already exists.");
    file.name = name;
    return ok(undefined, "File renamed successfully.");
  }),

  http.put(`${base}/files/:id/move`, async ({ request, params }) => {
    const file = liveFile(params.id);
    if (!file) return noFile(params.id);
    const target = ((await request.json()) as { targetFolderId?: number | null }).targetFolderId ?? undefined;
    if (target !== undefined && !liveFolder(target)) return noFolder(target);
    if (filesIn(target).some((f) => f.id !== file.id && same(f.name, file.name))) return fail(409, "A file with the same name already exists.");
    file.folder = target;
    return ok(undefined, "File moved successfully.");
  }),

  http.delete(`${base}/files/:id`, ({ params }) => {
    const file = liveFile(params.id);
    if (!file) return noFile(params.id);
    file.trashed = { at: manilaNow(), by: mockUser.referenceId };
    return ok(undefined, "File moved to the Trash.");
  }),

  http.get(`${base}/files/:id/view`, ({ params }) => {
    const file = liveFile(params.id);
    return file ? bytesResponse(file, INLINE.has(file.extension)) : noFile(params.id);
  }),
  http.get(`${base}/files/:id/download`, ({ params }) => {
    const file = liveFile(params.id);
    return file ? bytesResponse(file, false) : noFile(params.id);
  }),

  http.get(`${base}/trash`, () => ok(trashList())),

  http.post(`${base}/trash/folders/:id/restore`, ({ params }) => {
    const folder = folders.find((f) => f.id === Number(params.id) && f.trashed && !f.purged);
    if (!folder) return noFolder(params.id);
    if (folder.parent !== undefined && folders.find((f) => f.id === folder.parent)?.trashed) return fail(409, "Restore its folder first.");
    if (childrenOf(folder.parent).some((f) => same(f.name, folder.name))) return fail(409, "A folder with the same name already exists.");
    const stamp = folder.trashed!.at;
    folders.filter((f) => f.trashed?.at === stamp).forEach((f) => { f.trashed = undefined; });
    files.filter((f) => f.trashed?.at === stamp && !f.purged).forEach((f) => { f.trashed = undefined; });
    return ok(undefined, "Restored successfully.");
  }),

  http.post(`${base}/trash/files/:id/restore`, ({ params }) => {
    const file = files.find((f) => f.id === Number(params.id) && f.trashed);
    if (!file) return noFile(params.id);
    if (file.purged) return fail(409, "This item was purged and cannot be restored.");
    if (file.folder !== undefined && folders.find((f) => f.id === file.folder)?.trashed) return fail(409, "Restore its folder first.");
    if (filesIn(file.folder).some((f) => same(f.name, file.name))) return fail(409, "A file with the same name already exists.");
    file.trashed = undefined;
    return ok(undefined, "Restored successfully.");
  }),

  http.delete(`${base}/trash/files/:id`, ({ params }) => {
    const file = files.find((f) => f.id === Number(params.id));
    if (!file) return noFile(params.id);
    if (!file.trashed) return fail(409, "Only items in the Trash can be purged.");
    if (file.purged) return fail(409, "This item was already purged.");
    file.purged = true;
    return ok(undefined, "File purged.");
  }),

  http.delete(`${base}/trash/folders/:id`, ({ params }) => {
    const folder = folders.find((f) => f.id === Number(params.id));
    if (!folder) return noFolder(params.id);
    if (!folder.trashed) return fail(409, "Only items in the Trash can be purged.");
    if (folder.purged) return fail(409, "This item was already purged.");
    // Final review I1, ruling (a): everything trashed below the folder goes, whatever its stamp.
    const below = new Set([folder.id, ...descendants(folder.id)]);
    folders.filter((f) => below.has(f.id) && f.trashed).forEach((f) => { f.purged = true; });
    files.filter((f) => f.folder !== undefined && below.has(f.folder) && f.trashed).forEach((f) => { f.purged = true; });
    return ok(undefined, "Folder purged.");
  }),
];

