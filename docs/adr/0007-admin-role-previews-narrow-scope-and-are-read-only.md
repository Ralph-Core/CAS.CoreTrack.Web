# 0007. Admin role previews narrow scope and are read-only

- **Status:** Accepted
- **Date:** 2026-11-21
- **Deciders:** Ralph Magat

## Context

The prototype lets an Admin look at the system as an Agent or as HR Personnel ("preview as"), so
they can check what those roles see and support them. CoreTrack decides what a caller sees from
the effective access types (ADR 0005) and which records they reach from those types (ADR 0006),
so a preview is only safe if it can never give the Admin more than they have, and never lets a
previewing Admin change data while the screen looks like another role's.

## Decision

- **The header.** The client sends `X-CoreTrack-Preview` with exactly `AGENT` or `HR_PERSONNEL`
  (`AccessPreview.PreviewableCodes`; case-sensitive, whitespace trimmed, sent once).
  `PreviewContext` is the only code that reads it.
- **Only a real Admin is previewed.** The header is honoured only when the caller's REAL access
  types contain `ADMIN`. For anyone else it is ignored silently (a Debug log line at most). An
  unrecognised value, or the header sent twice, is also ignored and never an error; only the
  value's length is logged, so nothing the caller sent reaches the log.
- **One seam.** `CurrentUser` computes the real types first, hands them to `PreviewContext`, and
  applies the answer. An honoured preview makes the effective types `[preview]`. Everything that
  derives from the effective types follows: record scope (ADR 0006), the menu tree, and the
  `accessTypes` in `verify_token`.
- **Narrow, never widen.** Permissions during a preview are the preview type's grants intersected
  with the caller's real grants. Menus are the preview type's menus intersected with the real
  types' menus (`ICurrentUser.GetPreviewCeilingAsync` returns the real types for this purpose
  only; it must not be used to grant, scope or authorise).
- **Identity is unchanged.** `UserId` and `Email` still come from the token. Audit stamps and
  "own" checks keep naming the Admin.
- **Read-only.** While a preview is honoured, `PreviewReadOnlyMiddleware` refuses every request
  that is not GET, HEAD or OPTIONS with 409 "Preview is read-only" (a `ConflictException`, so the
  usual 409 envelope). It runs after routing and authorization and before the endpoint, so it
  covers every endpoint, and no path prefix is trusted.
- **Read-only POSTs are an allow-list.** A POST that only reads (the DataTable `POST .../table`)
  carries `[ReadDuringPreview]` endpoint metadata, and the middleware lets exactly those through.
  The attribute is method-level only, and the module generator emits it on table actions. The
  service behind such an endpoint must be side-effect free: no insert, update, delete, signature,
  upload, email, file write or status change, directly or indirectly. A reflection test
  (`PreviewEndpointMetadataTests`) keeps it on every `[HttpPost("table")]` action and off every
  Create/Update/Delete/Toggle/Activate/Deactivate/Sign/Upload action and every PUT/PATCH/DELETE action.
- **Scope guard.** A test (`PreviewScopePolicyTests`) reflects over every `ScopePolicy` in
  `ScopePolicies` and checks that ADMIN's reach covers the reach of each previewable type. That
  is what makes "the preview narrows" true for every module policy: a policy that gave Agent or HR
  a wider reach than Admin would fail the build.
- **Client.** `verify_token` and `user_menus` return `preview` (the honoured code or null) and
  `canPreview` (the caller is a real Admin). The client keeps the choice in `sessionStorage`,
  sends the header on every API call, and clears the query cache when the choice changes.

## Alternatives considered

- **Impersonate the user (swap identity).** Rejected: audit rows and "own" checks would name
  someone who did nothing, and it is a much larger attack surface than narrowing.
- **A separate preview token or endpoint set.** Rejected: more moving parts, and the preview would
  stop exercising the code paths the previewed role really uses.
- **Client-side only (hide menus).** Rejected: the server would still return Admin data, so the
  preview would not show what the role really sees.
- **Block writes by path prefix.** Rejected: a new endpoint outside the prefix is silently
  writable. Deny-by-default with an endpoint-metadata allow-list fails safe.
- **A global MVC action filter for the write block.** Rejected: it would not cover non-MVC
  endpoints and it runs after model binding.
- **Allow previews for every access type.** Not decided here. Only `AGENT` and `HR_PERSONNEL`
  are previewable on the server. The Executive choice in the client is gated in Plan 13.

## Consequences

- A previewing Admin sees exactly what the previewed role sees, and every write fails with 409
  until they leave the preview. Write buttons are not yet hidden in the client (the 409 is the
  backstop); `useIsPreviewing` exists for that.
- **Residual risk.** `[ReadDuringPreview]` is only as safe as the service behind it. The
  reflection test checks the names and HTTP methods of actions, not what a service does. A module
  that puts the attribute on a POST that writes reopens writes for every previewing Admin.
  Reviewers check this on every new `[ReadDuringPreview]`.
- Every new module policy must keep Admin's reach at least as wide as Agent's and HR's, or the
  scope guard test fails.
- Downloads cannot rely on the browser sending the header: they must go through the client as
  blobs, or a previewing Admin would download as themselves.
- The write block is per request and needs no state; nothing is cached across requests.
