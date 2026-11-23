# CoreTrack Plan 06: Policies and File Manager

> **For agentic workers:** Execute task by task with the agents named. Checkbox steps. Close
> each task with the hand-off block (`docs/AGENT-WORKFLOW.md` §3).

**Window:** Tue Dec 15 – Wed Dec 16, 2026 (timeline 2.5.6). **Depends on:** Plan 00
(`IFileStore`).

**Goal:**

- **Policies:** publish Word documents assigned at one level (department, business unit or
  specific employees); management signatures by signer role; employee "Acknowledge and sign"
  (one per employee per document); an Acknowledged/Pending view; add employees later; the
  card and table dashboards.
- **File Manager:** Admin-only folders of PDFs on tracked storage, with Trash and Restore.

**Architecture:**

- Map the `pol` tables (`ManagementRoles`, `Documents`, `DocumentManagementRoleMap`,
  `DocumentPermissions`, `Acknowledgments`, `ManagementSignatures`, `EmployeeAdminSignatures`).
- Map the `fmg` tables (`AllowedFileTypes`, `Folders`, `Files`, `FolderPermissions`,
  `ActivityLog`).
- `ScopePolicies.Policy` gives the deck's own access table: Admin/OM/BPM/HR all documents;
  Department Lead own department; others assigned documents only.
- File Manager: rename and move are DB updates; delete sets `IsDeleted` (Trash); purge is
  admin-triggered, and a scheduled purge comes later.
- **Migration:** `pol` and `evr` scripts are not written yet. The fmg import (walking the old
  folder) is written in this plan's Task 2 by database-engineer, and run by Ralph before
  Plan 11.

**Spec:**
- `business-rules-reference.md` §6;
- `prototype-reference.md` §2 Policies and File Manager;
- `Policy_Schema.sql`, `FileManager_Schema.sql`;
- old portal `src/features/document_policy` (File Manager pages are inside it or in `global`;
  check);
- the old storage paths `ops_portal/policies/{id}/`.

## Global constraints

Design §3. Branch `ct/06-policies-file-manager`. Permissions: `policy.view/create/edit/delete/sign/acknowledge`,
`filemanager.view/create/edit/delete`.

## Review focus

1. A second acknowledgment by the same employee for one document gets 409, from the service
   and from the unique key (BR-POL-005).
2. A Team Lead sees only the documents assigned to them; a Department Lead sees their own
   department's.
3. An `.html` / `.svg` / `.js` file is never served inline; File Manager only accepts types in
   `fmg.AllowedFileTypes` (BR-FMG-004).
4. A trashed file is gone from the folder view and comes back on Restore; its disk file stays
   until purged.
5. A document's required signers come from its `DocumentManagementRoleMap`; with no rows, the
   "Management" signer applies, as today.

## Tasks

### Task 1: Rules (business-analyst)

- [ ] Register BR-POL-001…006 and BR-FMG-001…004.
- [ ] Create `docs/modules/policies.md` and `docs/modules/file-manager.md`.
- [ ] Commit `docs: policy and file manager rules`.

### Task 2: Mapping and migration scripts (database-engineer)

- [ ] Map all `pol` and `fmg` tables.
- [ ] Write `references/database/Migration/08_Policy_Migration.sql` following the migration
  pattern (old ids kept; file paths preserved).
- [ ] Write `09_FileManager_Import.sql`, plus a PowerShell walker
  `references/database/Migration/09_FileManager_Import.ps1` that lists the old folder tree into
  a staging table. Ralph runs both.
- [ ] **My records menu row:** add a `My Records` row for `/policies/my-records` (Policy
  Documents only, not File Manager) to `references/database/Sql/App_Menus_And_Grants.sql` (the
  fresh-build `#Menus` table and the align script), granted to all 8 access types, including HR (BR-ACC-002; HR-only edge: open question (d)).
  See `docs/ADDING-A-MODULE.md`, "My records page".
- [ ] Commit `feat(pol,fmg): map schemas and write migration scripts`.

### Task 3: Policy service (backend-engineer)

Endpoints under `api/policies`:

| Endpoint | Behaviour |
| --- | --- |
| `POST /table` | Card and table data with progress = acknowledged / assigned |
| `GET /{id}/summary` | Management signatures + per-employee status; Acknowledged/Pending filter |
| `POST` (multipart, Word only) | Assignment level + targets; exactly one level (BR-POL-002) |
| `POST /{id}/employees` | Add employees later |
| `POST /{id}/management-signatures` | Sign Copy / Re-sign Copy, per signer role |
| `GET /mine` | Documents assigned to me |
| `POST /{id}/acknowledge` | Acknowledge and sign |
| `GET /{id}/preview`, `GET /{id}/download` | Document files |
| `DELETE /{id}` | Delete the document |

- [ ] Add the Home awaiting-signature and recent-activity sources (Policy Documents only, not File Manager; key `policy`). See `docs/ADDING-A-MODULE.md`, "Home (Portal dashboard) sources".
- [ ] Add the **Policy acknowledgement** Home tile source (`IHomeTileSource`, `TileKey` =
  `DashboardTileKeys.PolicyAcknowledgement`, "policy-acknowledgement"; unit `percent`). Provisional
  definition (open question (m)): acknowledgements given ÷ acknowledgements required, over active
  documents that require acknowledgement and the employees in the caller's scope (through
  `IRecordScope`, BR-ACC-009), rounded to a whole 0 to 100. Hint = `"{given} of {required}
  signatures"`. Confirm with Ralph who must acknowledge a document before building it. With
  nothing required, return 0 with no hint. See `docs/ADDING-A-MODULE.md`, "Tile sources".
- [ ] Tests:
  - `BR_POL_002_exactly_one_assignment_level`;
  - `BR_POL_005_one_acknowledgment_per_employee`;
  - `BR_POL_001_team_lead_sees_only_assigned`;
  - `BR_POL_006_default_signer_when_no_roles`;
  - `BR_POL_003_non_word_refused`;
  - `BR_ACC_009_policy_acknowledgement_counts_only_in_scope_employees`;
  - `BR_ACC_009_policy_acknowledgement_percent_and_hint_agree`.
- [ ] Commit `feat(pol): policy service and endpoints`.

### Task 4: File Manager service (backend-engineer)

Endpoints under `api/file-manager`, Admin only (`filemanager.*` + the `ADMIN` type guard):

- folder tree; `POST /folders`; rename and move (folder and file);
- upload (PDF);
- delete → Trash; `GET /trash`; restore; purge (Admin).

- [ ] Downloads set `Content-Disposition: attachment` for any type not on the inline
  allow-list.
- [ ] Tests:
  - `BR_FMG_003_delete_moves_to_trash_and_restores`;
  - `BR_FMG_004_disallowed_type_refused`;
  - `BR_FMG_004_svg_never_inline`;
  - `BR_FMG_001_non_admin_refused`.
- [ ] Commit `feat(fmg): file manager service`.

### Task 5: Client (frontend-engineer)

- [ ] **Policy dashboard:** cards with progress bars by default; table view with
  `RowActionsMenu` (Preview Document, View Document Summary, Download Document | Delete
  Document Policy).
- [ ] **Upload Document dialog:** Assignment Level with cascading pickers.
- [ ] **Document Summary page:** Management Signatures, filter, Sign Copy / Re-sign Copy, Add
  Employee.
- [ ] **Employee page:** "ACKNOWLEDGE AND SIGN".
- [ ] **File Manager:** folder tree, breadcrumb, New Folder, Upload Files, Rename, Move to
  Folder, Delete, Trash view with Restore.
- [ ] **My records page** at `/policies/my-records` (route constant in `routes.config.tsx`; title
  "Policy Documents"): only documents assigned to the signed-in employee, from `GET /mine`.
  Home's row links here. See `docs/ADDING-A-MODULE.md`, "My records page".
- [ ] Commit `feat(pol-client): policies and file manager pages`.

### Task 6: Verify and hand off

- [ ] Run build, test and lint; walk through as Admin, Department Lead, TL and Agent.
- [ ] security-auditor reviews the uploads and downloads.
- [ ] Add gotchas to both module docs.
