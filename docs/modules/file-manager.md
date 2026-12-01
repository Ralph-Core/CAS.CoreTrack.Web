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
- Delete goes to Trash and can be restored; Purge removes the disk file; the old delete was a hard
  delete (BR-FMG-003).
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
5. Purge: the disk file is removed, the row is kept and a PURGE is logged; it leaves Trash for good
   (BR-FMG-003).

## Business rules

IDs are in `docs/BUSINESS-RULES.md`; all are `Proposed`.

- BR-FMG-001: Admin only; 409 for anyone else; 403 for a missing permission.
- BR-FMG-002: folder tree and actions; names; unique names; allowed types; all-or-nothing upload; activity log.
- BR-FMG-003: Trash, Restore, Purge.
- BR-FMG-004: inline only for safe types; everything else attachment; nosniff.
- Related: BR-SIG-007, BR-SIG-009, BR-ACC-005.

### Acceptance criteria

Test names start with the rule ID, e.g. `BR_FMG_004_HtmlFile_NeverInline`,
`BR_FMG_003_RestoreChildOfTrashedFolder_Gets409` (`tests/CAS.CoreTrack.Application.Tests/FileManager/`).

- BR-FMG-001: Given an Admin, then every route works; given any other access type holding
  `filemanager.view`, then 409 "File Manager is for Administrators only."; given no `filemanager.*`
  permission, then 403.
- BR-FMG-001: Given an Admin previewing a Team Lead, then 409 (the effective access types are
  judged).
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
- BR-FMG-003: Given a trashed or purged file, then view and download are 404.
- BR-FMG-004: Given `report.pdf` whose type has `AllowInlineView` set, then view is inline with
  `X-Content-Type-Options: nosniff` and `Content-Security-Policy: sandbox`.
- BR-FMG-004: Given `page.html`, `page.htm`, `app.js`, `site.css`, `logo.svg`, `data.xml` or `x.xhtml`,
  then view is `Content-Disposition: attachment`, even if the type row says inline; given a docx, then
  attachment.
- BR-FMG-004: Given a type row with `AllowInlineView` unset, even for a png, then attachment.
- BR-FMG-004: Given the download route, then it is always an attachment under the cleaned original name.
- BR-FMG-004: Given an upload with an extension not in the table, or inactive, then 400.

## Roles and permissions

| Role / access type | Permission string | What it allows |
|--------------------|-------------------|----------------|
| Admin | `filemanager.view` | Open the tree, Trash and activity; view and download files |
| Admin | `filemanager.create` | New Folder, Upload |
| Admin | `filemanager.edit` | Rename, Move, Restore |
| Admin | `filemanager.delete` | Delete to Trash, Purge |
| Everyone else | none | No File Manager permission; and even a holder of a `filemanager.*` permission is refused (409) unless their effective access types include Admin (BR-FMG-001) |

Menus: File Manager is its own sidebar row, for Admin.

## Endpoints

<!-- Placeholder: filled in the Task 6 documentation pass (PIP precedent). -->

To be written in Plan 06 Task 6, after the controller is built. All routes will be under
`api/file-manager`.

| Method | Route | Permission | Purpose and codes |
|--------|-------|------------|-------------------|
| TBD | TBD | TBD | Task 6 |

## Dependencies on other modules

<!-- Placeholder: filled in the Task 6 documentation pass. -->

To be written in Plan 06 Task 6. Expected: the shared file store with the `FileManager` purpose; a file
type policy over `fmg.AllowedFileTypes` replacing the deny-all default; the effective access-type
lookup; the audit interceptor and `IDateTimeProvider`.

## Known gotchas

<!-- Placeholder: filled in the Task 6 documentation pass. -->

To be written in Plan 06 Task 6. Known already: the File Manager import of the old files needs
Ralph's scripts (open question (ao)); the deck says PDF but the server follows the allowed-types
table (open question (an)); the request size limit against IIS's 30 MB default will be stated there.

## Open questions

Lettered, in `docs/BUSINESS-RULES.md`:

- (an) PDF-only File Manager versus the allowed-types seed.
- (ao) Old files must be copied before they appear in CoreTrack.
