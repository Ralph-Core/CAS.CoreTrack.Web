# File Manager

## Purpose

A folder tree where an Administrator keeps organisation files: New Folder, Upload Files, Rename,
Move to Folder, Delete (to Trash), Restore and Purge. Files are stored through the shared file store;
folders, files and an activity log are tables. Plan 06. Prototype:
`docs/superpowers/specs/2026-11-20-coretrack/prototype-reference.md` section 2, Policies and File
Manager.

The File Manager is not where policy documents live: those belong to Policies and have their own
store (see `policies.md`). It is Admin only (BR-FMG-001).

## Carried over vs new

Old portal paths are under `C:\Users\Ralph.Magat\repos\core-ops-portal` (read only). In the old
portal the File Manager shared one controller with Policies (`PolicyController.cs:604-986`), one
service (`FileManagerServices.cs`, shown as `FMS`) and one client page
(`features/document_policy/pages/FileManager.jsx`).

Carried over (verified in the old code):

- Folder tree with breadcrumb, New Folder, Upload, Rename, Move to Folder, Delete
  (`FileManager.jsx:133,660-761`; `FMS:145-488`).
- Duplicate-name refusals with the old texts "A file with the same name already exists." and a folder
  equivalent (`FMS:226-227`).
- Rename keeps the extension: the client edits the base name (`FileManager.jsx:232-233`;
  `FMS:466-488`).
- Move refuses moving a folder into itself (`FMS:340-464`).
- Permissions `filemanager.view|create|edit|delete`, on the Admin menu.

New in CoreTrack:

- Folders, files and an activity log are tables (`fmg.Folders`, `fmg.Files`, `fmg.ActivityLog`); the old
  File Manager was a file-system walk with no tables and no log (BR-FMG-002).
- Admin only, checked on the effective access type on every route; the old portal also granted OM and
  BPM and relied on the permission (BR-FMG-001).
- Delete goes to Trash and can be restored; Purge removes the disk file for good (the row stays); the old
  delete was a hard delete (BR-FMG-003).
- Types come from `fmg.AllowedFileTypes` and are content-checked by the file store; the old server
  accepted any type (BR-FMG-002, BR-FMG-004).
- html, js, css, svg and other web files never open inline (BR-FMG-004); the old view route served
  them inline by extension (`FMS:306-329`).
- Names are validated and the old traversal gaps are closed (BR-FMG-002; `FMS:288-300,348,408`).
- Rename and move change rows only; nothing moves on disk.
- The activity log records create, upload, rename, move, delete, restore and purge (BR-FMG-002).
- Several files per upload request, all or nothing.

## Main entities

Schema `fmg` (`references/database/Sql/FileManager_Schema.sql`, DESIGN NOTES at its top):

- `fmg.Folders`: the tree (parent, name), soft delete with who and when.
- `fmg.Files`: one row per file: original name, extension, content type, size, SHA-256 checksum,
  storage path, the file store's generated name, type, uploader, soft delete; unique live name per
  folder (`UX_Files_Folder_Name_Active`). A purged file keeps its row (BR-SIG-007).
- `fmg.AllowedFileTypes`: extension, content type, `AllowInlineView`, `MaxSizeMb`, active. It is the
  server's allow-list, narrowed to the types the file store can verify (BR-FMG-002).
- `fmg.FolderPermissions`: mapped and not used. No rows means everyone with the module permission and
  Admin access, as today (BR-SIG-009).
- `fmg.ActivityLog`: one row per action with old and new value and the Admin's employee id.

## Lifecycle

1. An Admin creates folders and uploads files into a folder (BR-FMG-002).
2. Rename and move edit rows (BR-FMG-002).
3. Delete: the file or folder, with everything below it, goes to Trash with one time stamp
   (BR-FMG-003).
4. Restore: back to the tree, if its folder is live and the name is free (BR-FMG-003).
5. Purge: the disk file is removed, the row is kept and a PURGE is logged; it leaves Trash for good.
   Purging a trashed folder purges every trashed, unpurged item below it, whatever its stamp, and the
   folder rows (BR-FMG-003).

## Business rules

IDs are in `docs/BUSINESS-RULES.md`; all are `Proposed`.

- BR-FMG-001: Admin only; 409 for anyone else; 403 for a missing permission.
- BR-FMG-002: folder tree and actions; names; unique names; allowed types; all-or-nothing upload; activity log.
- BR-FMG-003: Trash, Restore, Purge.
- BR-FMG-004: inline only for safe types; everything else attachment; nosniff.
- Related: BR-SIG-007, BR-SIG-009, BR-ACC-005.

### Acceptance criteria

Test names start with the rule ID, e.g. `BR_FMG_004_svg_never_inline`,
`BR_FMG_003_RestoreChildOfTrashedFolder_Gets409` (`tests/CAS.CoreTrack.Application.Tests/FileManager/`).

- BR-FMG-001: Given an Admin, then every route works; given any other access type holding
  `filemanager.view`, then 409 "File Manager is for Administrators only."; given no `filemanager.*`
  permission, then 403.
- BR-FMG-001: Given an Admin previewing a Team Lead, then 409 (the effective access types are
  judged) (`BR_FMG_001_AdminPreviewingTeamLead_Gets409`).
- BR-FMG-001: Given a login with no HRIS employee id, then a write answers 403 and nothing is stored
  (`BR_FMG_001_LoginWithNoHrisId_Gets403_BeforeAnythingIsStored`).
- BR-FMG-002: Given a folder name "  Policies 2026  ", then it is saved as "Policies 2026"; given "", a
  256-character name, "a/b", "a:b", "a|b", "." or "..", then 400.
- BR-FMG-002: Given a live folder "Forms" in a parent, then a second "forms" in the same parent is 409
  "A folder with the same name already exists."; the same name in another parent succeeds.
- BR-FMG-002: Given "handbook.pdf" in a folder, then uploading another "handbook.pdf" there is 409 "A
  file with the same name already exists."; given the first is in Trash, then the upload succeeds.
- BR-FMG-002: Given a rename of "handbook.pdf" to "handbook v2.pdf", then it succeeds and nothing
  moves on disk; given a rename to "handbook.docx", then 400.
- BR-FMG-002: Given a move of folder A into its own child, then 409; into itself, 409; into a trashed
  folder, 404.
- BR-FMG-002: Given an upload of `a.pdf`, `b.png` and `c.exe`, then 400, nothing is stored and no row is
  written; given `a.pdf` and `b.png`, then both are stored, with SHA-256 checksums, and two UPLOAD rows
  are logged.
- BR-FMG-002: Given an `mp4` file (active in the seed but not verifiable), then 400; given the types
  list, then it contains the seeded types the file store can verify; given a file over its row's
  `MaxSizeMb`, then 400.
- BR-FMG-002: Given create, upload, rename, move, delete, restore and purge, then one ActivityLog row
  each with the Admin's employee id; given view or download, then none.
- BR-FMG-003: Given deleting folder F with live children, then F and the children are trashed with the
  same time stamp; the folder view no longer lists them and Trash lists F only.
- BR-FMG-003: Given Restore of F, then F and its stamped children return and their disk files were
  never touched; given a child of a trashed folder, then Restore is 409 "Restore its folder first."
- BR-FMG-003: Given Restore of an item whose name is now taken, then 409.
- BR-FMG-003: Given Purge of a trashed file, then the disk file is removed, the row remains, a PURGE row
  is logged, the file is not in Trash and Restore is 409; given a live file, then Purge is 409.
- BR-FMG-003: Given a file and a sub-folder (holding a file) trashed on their own at T1 inside folder F, and
  F trashed at T2, then Purge of F removes all four disk files, writes a PURGE row for each item and folder
  (7 rows), empties the Trash and makes Restore of F, the file or the sub-folder 409 "purged"
  (`BR_FMG_003_PurgeOfATrashedFolder_PurgesEverythingTrashedBelowIt_AndNothingIsLeftInTheTrash`).
- BR-FMG-003: Given a trashed item, then the Trash row carries `deletedByName`, resolved from HRIS with the
  fallback "Employee #id" (`BR_FMG_003_Trash_ShowsTheDeletedByName_ResolvedFromHris`).
- BR-FMG-003: Given a trashed or purged file, then view and download are 404.
- BR-FMG-004: Given `report.pdf` whose type has `AllowInlineView` set, then view is inline with
  `X-Content-Type-Options: nosniff` and `Content-Security-Policy: sandbox`.
- BR-FMG-004: Given `page.html`, `page.htm`, `app.js`, `site.css`, `logo.svg`, `data.xml` or `x.xhtml`,
  then view is `Content-Disposition: attachment`, even if the type row says inline; given a docx, then
  attachment (`BR_FMG_004_WebContent_IsAlwaysAnAttachment_EvenIfTheRowSaysInline`, `BR_FMG_004_svg_never_inline`).
- BR-FMG-004: Given a type row with `AllowInlineView` unset, even for a png, then attachment.
- BR-FMG-004: Given the download route, then it is always an attachment under the cleaned original name.
- BR-FMG-004: Given an upload with an extension not in the table, or inactive, then 400
  (`BR_FMG_004_disallowed_type_refused`, `BR_FMG_004_InactiveTypeRow_IsRefused`).
- BR-FMG-002: Given `GET /allowed-types`, then each entry's content type and limit are the file store's
  (`FileContentCheck.ContentTypeFor`, the smaller of the purpose default and the row's `MaxSizeMb`) and the
  response is no-store (`BR_FMG_002_AllowedTypes_ComeFromTheStoresTypeSource_WithTheStoresContentTypeAndLimit`).

## Roles and permissions

| Role / access type | Permission string | What it allows |
|--------------------|-------------------|----------------|
| Admin | `filemanager.view` | Open the tree, Trash and the allowed-types list; view and download files |
| Admin | `filemanager.create` | New Folder, Upload |
| Admin | `filemanager.edit` | Rename, Move, Restore |
| Admin | `filemanager.delete` | Delete to Trash, Purge |
| Everyone else | none | No File Manager permission; and even a holder of a `filemanager.*` permission is refused (409) unless their effective access types include Admin (BR-FMG-001) |

Menus: File Manager is its own sidebar row, for Admin.

## Endpoints

<!-- Summary only. The full API reference lives in Swagger/OpenAPI. -->

All under `api/file-manager` (`FileManagerController`). 403 = missing `filemanager.*` permission; 409 = a
caller whose effective access types lack Admin, or a rule broken on a visible item; 404 = missing or
trashed item; 400 = validation. There is no activity-log endpoint: the log is written, not read.
Listings, views, downloads and `allowed-types` are `no-store`.

| Method | Route | Permission | Purpose and codes |
|--------|-------|------------|-------------------|
| GET | `folders/tree` | `filemanager.view` | The folder tree. 200, 409 |
| GET | `folders/root` | `filemanager.view` | Top-level folders and files. 200, 409 |
| GET | `folders/{id}` | `filemanager.view` | A folder's contents and breadcrumb. 200, 404, 409 |
| GET | `allowed-types` | `filemanager.view` | The types the upload dialog may offer (see Dependencies). 200, 409 |
| POST | `folders` | `filemanager.create` | New folder (body up to 16,000 bytes). 200, 400, 404, 409 (duplicate name) |
| PUT | `folders/{id}/rename` | `filemanager.edit` | Rename. 200, 400, 404, 409 |
| PUT | `folders/{id}/move` | `filemanager.edit` | Move. 200, 404 (into a trashed folder), 409 (into itself or below; name taken) |
| DELETE | `folders/{id}` | `filemanager.delete` | To Trash with everything below it. 200, 404, 409 |
| POST | `files` | `filemanager.create` | Upload: multipart `FolderId` (omitted = top level) and up to 5 files in `files`, all or nothing (up to 53,000,000 bytes). 200, 400, 403 (a login with no HRIS id), 404, 409 (duplicate name) |
| PUT | `files/{id}/rename` | `filemanager.edit` | Rename, extension kept. 200, 400, 404, 409 |
| PUT | `files/{id}/move` | `filemanager.edit` | Move. 200, 404, 409 |
| DELETE | `files/{id}` | `filemanager.delete` | To Trash; the disk file stays. 200, 404, 409 |
| GET | `files/{id}/view` | `filemanager.view` | Inline (CSP `sandbox`) only for a safe allowed type, else an attachment; nosniff. 200, 404 (trashed or purged), 409 |
| GET | `files/{id}/download` | `filemanager.view` | Always an attachment under the cleaned original name. 200, 404, 409 |
| GET | `trash` | `filemanager.view` | Top-level trashed items with `deletedByName`. 200, 409 |
| POST | `trash/folders/{id}/restore` | `filemanager.edit` | Restore a folder with the items carrying its stamp. 200, 404, 409 (name taken; purged) |
| POST | `trash/files/{id}/restore` | `filemanager.edit` | Restore a file. 200, 404, 409 ("Restore its folder first."; name taken; purged) |
| DELETE | `trash/files/{id}` | `filemanager.delete` | Purge a trashed file. 200, 404, 409 (live file) |
| DELETE | `trash/folders/{id}` | `filemanager.delete` | Purge a trashed folder and every trashed, unpurged item below it. 200, 404, 409 |

## Dependencies on other modules

- File store: `IFileStore` saves each upload under `FilePurpose.FileManager` (10 MB default per file; a
  type row's `MaxSizeMb` can only lower it); `IFileReader` is read by `FileManagerFileService` after the
  Admin guard and the live-row lookup. `Files:Root` must be set.
- `IFileTypePolicySource` (`FileManagerFileTypePolicySource`): the allow-list is the active
  `fmg.AllowedFileTypes` rows intersected with `FileContentCheck` (the types whose content can be
  verified). The file store and `GET /allowed-types` read the same source.
- `fmg.ActivityLog`: one row per create, upload, rename, move, delete, restore and purge.
- Access: the effective access-type lookup (an Admin previewing another role is refused, BR-FMG-001);
  `[HasPermission]` per action.
- Names in Trash come from `app.OperationEmployeeView` (one query, names never logged).
- `IDateTimeProvider`; the audit interceptor.

## Known gotchas

- Step 0: run `references/database/Sql/App_Menus_And_Grants.sql` twice (the second run reports 0/0/0/0)
  and set `Files:Root`. Old files need Ralph's import scripts (`Migration/09_FileManager_Import.ps1` and its
  SQL; run the SQL with `sqlcmd -I -x -f 65001`; open question (ao)).
- Purge is permanent for the disk file: the row is kept and a PURGE row is logged, and nothing restores it.
  Purging a folder purges every trashed, unpurged item below it whatever its stamp, plus the folder rows.
  Restore still follows the stamp. (A comment on `PurgeFolder` in the controller still says "files carrying
  the trashed folder's stamp"; the code purges everything trashed below.)
- A restore and a purge racing on the same item is possible: Admin only, low contention, no concurrency
  tokens. Accepted residual.
- Upload limit: 5 files per request and `UploadRequestLimit` 53,000,000 bytes, above IIS's default
  `maxAllowedContentLength` (30,000,000). Coaching's 70,000,000 precondition covers it; without it the
  upload answers a bare 413.
- The `/allowed-types` size hint ignores a configured `Files:Purposes:FileManager:MaxBytes`; the upload
  enforces the configured value.
- The Trash view shows "Deleted by" names (`deletedByName`, fallback "Employee #id").
- A non-Admin, including an Admin previewing another role, gets 409 on every route; a login with no HRIS
  id gets 403 on a write.
- The PDF viewer frame is not sandboxed (Chrome blocks sandboxed PDF blobs). Accepted with conditions in
  `docs/SECURITY-NOTES.md` (open question (at)).
- The deck says PDF but the server follows the allowed-types table (open question (an)).

## Open questions

Lettered, in `docs/BUSINESS-RULES.md`:

- (an) PDF-only File Manager versus the allowed-types seed.
- (ao) Old files must be copied before they appear in CoreTrack.
- (at) The PDF viewer frame is not sandboxed; accepted with conditions, confirm.
