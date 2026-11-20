#!/usr/bin/env node
/**
 * Reverses generate-module.mjs: deletes the 14 files it wrote (across all four
 * backend layers and the client) and un-patches the two client router files it
 * edited. Works for both the base module and the --table variant, since
 * generate-module.mjs writes the same 14 paths either way - only their
 * contents differ by template.
 *
 *   node tools/remove-module.mjs Invoice
 *   node tools/remove-module.mjs Person --plural=People
 *   node tools/remove-module.mjs Invoice --force   (skip the confirmation)
 *   node tools/remove-module.mjs Invoice --partial --force   (only some of the module's
 *                                                              files exist - see below)
 *
 * The generated SQL script (references/database/Sql/Generated/<schema>.<Entities>.sql)
 * is reported but never deleted: it may already have run against a real
 * database, and removing the file would not undo that. Deleting it is a
 * decision for a human who knows the target database's state, not for this
 * script.
 *
 * Lists everything it will delete before deleting anything, and validates the
 * shape of both router files up front so a mid-run surprise can never leave
 * files half-deleted and the router half-patched.
 */
import { existsSync, readdirSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { createInterface } from "node:readline/promises";
import { deriveNames } from "./lib/naming.mjs";

const toolsDir = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(toolsDir, "..");
const client = path.join(root, "src", "cas.coretrack.web.client");

function fail(message) {
  console.error(`\n  ${message}\n`);
  process.exit(1);
}

// ---------- arguments ----------

const args = process.argv.slice(2);
const name = args.find((a) => !a.startsWith("--"));
const pluralArg = args.find((a) => a.startsWith("--plural="));
const force = args.includes("--force");
const partial = args.includes("--partial");

if (!name) {
  fail(
    "Usage: node tools/remove-module.mjs <Entity> [--plural=<Plural>] [--force] [--partial]\n" +
      "  e.g. node tools/remove-module.mjs Invoice\n" +
      "       node tools/remove-module.mjs Person --plural=People\n" +
      "       node tools/remove-module.mjs Invoice --force\n" +
      "       node tools/remove-module.mjs Invoice --partial --force   (only some of the module's files exist)",
  );
}

// Same guard as generate-module.mjs: a bare "--plural=" has a flag but no
// value, and naming.mjs's own check would reject it anyway - this just names
// the flag in the message instead of surfacing the library's generic one.
const pluralValue = pluralArg?.slice("--plural=".length);
if (pluralArg && pluralValue.trim() === "") {
  fail(
    `--plural was given with no value: "${pluralArg}"\n` +
      `  Usage: --plural=<Plural>, e.g. --plural=People`,
  );
}

let names;
try {
  names = deriveNames(name, pluralValue);
} catch (error) {
  fail(error.message);
}

// Every foundation-owned entity: the access-control and roster tables under Domain/Entities/
// CurrentApplication/Tables/App, the template core tables (SystemSetting, AuditLog), the
// SavedSignature feature, and the HRIS view entities. None were made by generate-module.mjs, so
// this script could only half-delete them (a service, a controller, router entries, or a
// Domain/Configuration file) and break access control. The list is explicit so it can be audited:
// module plans add their entities here only if they become core.
// (SavedSignature is the feature/controller name; its entity is EmployeeSavedSignature.
// The Vw* view entities live under Views/, which this script does not target, but are listed
// so a same-named feature folder or controller cannot be removed either.)
// Matched on the derived Entity (not the raw argument or the plural), so --plural cannot
// be used to route around the check: deriveNames always sets Entity to the literal singular
// input, regardless of any --plural override.
const RESERVED_ENTITIES = [
  "UserAccess", "UserAccessType", "Permission", "UserAccessTypePermission", "SystemMenu",
  "UserAccessTypeMenu", "EmployeeSavedSignature", "RosterTeam", "EmployeeRoster",
  "SavedSignature", "SystemSetting", "AuditLog",
  "VwCombinedUserInformation", "VwEvrShiftAttendanceLog", "VwEvrTraineeEmployee",
  "VwOperationEmployee", "VwStaffing",
];
if (RESERVED_ENTITIES.includes(names.Entity)) {
  fail(
    `"${names.Entity}" is a foundation-owned CoreTrack entity ` +
      `(${RESERVED_ENTITIES.join(", ")}) and cannot be removed by this script.
` +
      `  The templates and docs were modelled on these modules, and they gate access for the whole system.
` +
      `  If you genuinely need to remove one, delete its files by hand.`,
  );
}

// ---------- targets: must match generate-module.mjs's write list path-for-path ----------
//
// generate-module.mjs writes 14 files:
//   Domain/{Entity}.cs                                 (1 file)
//   Infrastructure/{Entity}Configuration.cs             (1 file)
//   Application/Features/{Entities}/*.cs                (4 files: Dtos, Validators, IService, Service)
//   WebServer/Controllers/{Entities}Controller.cs       (1 file)
//   client/src/features/{entities}/**                   (7 files: types, api, queries, schema,
//                                                         components/columns, components/FormDialog, pages/Page)
// The Application and client entries are directories created solely for this
// module (generate-module.mjs mkdir's them fresh), so deleting the directory
// removes exactly those files and nothing belonging to another module. The
// Domain, Infrastructure and Controller entries are single files inside
// directories shared with other modules, so only the one file is targeted.
const candidates = [
  `src/CAS.CoreTrack.Domain/Entities/CurrentApplication/Tables/${names.Entity}.cs`,
  `src/CAS.CoreTrack.Infrastructure/Persistence/Configurations/CurrentApplication/Tables/${names.Entity}Configuration.cs`,
  `src/CAS.CoreTrack.Application/Features/${names.Entities}`,
  `src/CAS.CoreTrack.Web.Server/Controllers/${names.Entities}Controller.cs`,
  `src/cas.coretrack.web.client/src/features/${names.entities}`,
];
const targets = candidates.filter((relative) => existsSync(path.join(root, relative)));

// A partial match (some but not all of the 5 candidates exist) is not a
// smaller version of "nothing found" below - it is more dangerous to act on
// blindly than a clean absence, and has two equally plausible causes: a
// --plural mismatch (generate-module.mjs always writes all five together, so
// in a genuine, untouched removal they are either all present or all absent -
// the Domain/Infrastructure paths are derived from the singular Entity and
// are plural-independent, while the Application/Controller/client paths are
// derived from Entities (plural), so omitting --plural on removal after
// generating with one matches the first two and misses the rest), or simply
// some of the module's files having already been deleted by hand. Refuse by
// default rather than guessing which - but --partial (below) gives an
// explicit way forward for the second case without this script ever having
// to guess a plural.
if (!partial && targets.length > 0 && targets.length < candidates.length) {
  const missing = candidates.filter((relative) => !targets.includes(relative));
  fail(
    `Found ${targets.length} of ${candidates.length} expected paths for module "${names.Entity}" ` +
      `with plural "${names.Entities}" - refusing to remove a partial match:\n\n` +
      `  Found:\n${targets.map((f) => `    ${f}`).join("\n")}\n\n` +
      `  Missing:\n${missing.map((f) => `    ${f}`).join("\n")}\n\n` +
      `Two equally plausible causes: (1) a --plural value that differs from the one used at ` +
      `generation time, or (2) some of the module's files were already removed by hand. ` +
      `Nothing has been deleted.\n\n` +
      `  If (1): re-run with the --plural value used at generation time.\n` +
      `  If (2), or to remove whatever exists regardless of cause: re-run with --partial to ` +
      `delete the found paths above and un-patch both router files, converging to a clean tree.`,
  );
}

const generatedSqlDir = path.join(root, "references", "database", "Sql", "Generated");
const seedFile = existsSync(generatedSqlDir)
  ? readdirSync(generatedSqlDir).find((f) => f.endsWith(`.${names.Entities}.sql`))
  : undefined;

// ---------- pre-flight: validate the router edits before deleting anything ----------
//
// Mirrors generate-module.mjs's own philosophy: every planned mutation is
// checked for shape up front, so a router.tsx that doesn't look like what we
// expect fails loudly before a single file is deleted, rather than leaving
// the module's files gone and the router half-patched.

const routesConfigPath = path.join(client, "src/app/routes/routes.config.tsx");
const routesConfigSource = readFileSync(routesConfigPath, "utf8");
const routesEntryText = `${names.entities}: "${names.route}",`;
// generate-module.mjs patches two maps in this file - ROUTES and ROUTE_TITLES -
// so both entries must come back out, or a removed module leaves a stale
// breadcrumb label behind with nothing pointing at it.
const titlesEntryText = `"${names.route}": "${names.Entities}",`;
const routesConfigEntries = [routesEntryText, titlesEntryText];
const routesConfigHasEntry = routesConfigSource
  .split("\n")
  .some((line) => routesConfigEntries.includes(line.trim()));

const routerPath = path.join(client, "src/app/routes/router.tsx");
const routerSource = readFileSync(routerPath, "utf8");

const sentinelText = "generate-module inserts routes above this line";
const sentinelRe = new RegExp(`^[ \\t]*// ${sentinelText}`, "m");
if (!sentinelRe.test(routerSource)) {
  fail(
    `router.tsx is missing the sentinel comment:\n    // ${sentinelText}\n` +
      `Refusing to touch it - restore the sentinel before removing modules.`,
  );
}

/** Index just after the "\n" that starts the line containing `idx` (0 if none). */
function lineStart(text, idx) {
  return text.lastIndexOf("\n", idx - 1) + 1;
}
/** Index just after the "\n" that ends the line containing `idx` (text.length if none). */
function lineEnd(text, idx) {
  const nl = text.indexOf("\n", idx);
  return nl === -1 ? text.length : nl + 1;
}

// Locate this module's guarded-route block by its unique permission string,
// then use brace-depth counting (not a regex like [^}]*?) to find its true
// extent: the block's own `children: [{ ... }]` contains a nested "}", which
// a negated-character-class match cannot span correctly.
const marker = `element: <PermissionGuard permission="${names.permissionPrefix}.view" />`;
const markerIndex = routerSource.indexOf(marker);

let routeBlockStart = -1;
let routeBlockEnd = -1;
if (markerIndex !== -1) {
  const markerLineStart = lineStart(routerSource, markerIndex);
  const openLineStart = lineStart(routerSource, markerLineStart - 1);
  const openLine = routerSource.slice(openLineStart, markerLineStart);
  if (openLine.trim() !== "{") {
    fail(
      `router.tsx's route block for "${names.permissionPrefix}" doesn't have the ` +
        `expected shape (line before the PermissionGuard element isn't a bare "{").\n` +
        `Refusing to edit it automatically - remove the block by hand.`,
    );
  }
  const openBraceIndex = openLineStart + openLine.indexOf("{");

  let depth = 0;
  let i = openBraceIndex;
  for (; i < routerSource.length; i++) {
    const ch = routerSource[i];
    if (ch === "{") depth++;
    else if (ch === "}") {
      depth--;
      if (depth === 0) break;
    }
  }
  if (depth !== 0) {
    fail(
      `router.tsx's route block for "${names.permissionPrefix}" has no matching ` +
        `closing brace. Refusing to edit it automatically - remove the block by hand.`,
    );
  }

  routeBlockStart = openLineStart;
  routeBlockEnd = lineEnd(routerSource, i); // through the trailing "}," line
}

// A truly-nothing-to-do exit must check all three places this module can
// leave a trace, not just the file targets. Checking targets alone means a
// module whose files were deleted out from under this script (e.g.
// `git clean -fd src db`, which removes the untracked generated files but
// leaves the tracked router.tsx/routes.config.tsx edits in place) reports
// "nothing to remove" and exits before ever looking at either router file -
// leaving the ROUTES key and guarded route stranded with no file behind
// them, and no tool able to fix it (generate-module.mjs then refuses too,
// since the ROUTES entry is still there).
if (targets.length === 0 && !routesConfigHasEntry && markerIndex === -1) {
  fail(
    `No files, ROUTES entry, or router block found for module "${names.Entity}". ` +
      `Nothing to remove.`,
  );
}

// ---------- report the plan ----------

if (targets.length > 0) {
  console.log(`\n  Will delete:\n${targets.map((t) => `    ${t}`).join("\n")}`);
} else {
  console.log(`\n  No files found for module "${names.Entity}" - only router edits remain.`);
}
console.log(
  `\n  Will edit:\n` +
    `    src/cas.coretrack.web.client/src/app/routes/routes.config.tsx\n` +
    `    src/cas.coretrack.web.client/src/app/routes/router.tsx`,
);
if (seedFile) {
  console.log(
    `\n  Will NOT delete (it may already have run against a database):\n    references/database/Sql/Generated/${seedFile}`,
  );
}
if (markerIndex === -1) {
  console.log(
    `\n  Note: no route block found for permission "${names.permissionPrefix}.view" - ` +
      `router.tsx will only have its import line (if any) removed.`,
  );
}
// Loud by design, matching the router.tsx path above: a silent no-op here
// would leave a stale ROUTES key with nothing telling the operator it happened.
if (!routesConfigHasEntry) {
  console.warn(
    `\n  Warning: routes.config.tsx has no entries matching:\n` +
      routesConfigEntries.map((entry) => `    ${entry}`).join("\n") +
      `\n  (already removed, or hand-edited?) It will be left untouched.`,
  );
}

// ---------- confirm ----------

if (!force) {
  // rl.question() on a non-TTY stdin with nothing piped in never settles -
  // Node's unsettled-await safety net eventually force-exits (with an internal
  // warning and exit code 13) instead of reaching our own "Cancelled." path.
  // Fail fast and readably instead of silently hanging toward that exit.
  if (!process.stdin.isTTY) {
    fail(
      "Refusing to prompt for confirmation: stdin is not a TTY.\n" +
        "  Re-run with --force to confirm non-interactively.",
    );
  }
  const rl = createInterface({ input: process.stdin, output: process.stdout });
  const answer = await rl.question(`\n  Type "${names.Entity}" to confirm: `);
  rl.close();
  if (answer.trim() !== names.Entity) fail("Cancelled.");
}

// ---------- delete ----------

for (const relative of targets) {
  rmSync(path.join(root, relative), { recursive: true, force: true });
}

// ---------- un-patch routes.config.tsx ----------

writeFileSync(
  routesConfigPath,
  routesConfigSource
    .split("\n")
    .filter((line) => !routesConfigEntries.includes(line.trim()))
    .join("\n"),
);

// ---------- un-patch router.tsx ----------

// Remove the route block first, by slicing the exact offsets found against
// routerSource - then remove the import line from the result. Doing it in
// this order (rather than the reverse) keeps every offset used for slicing
// paired with the exact string it was computed against.
let router = routerSource;
if (markerIndex !== -1) {
  router = router.slice(0, routeBlockStart) + router.slice(routeBlockEnd);
}
router = router
  .split("\n")
  .filter((line) => !line.includes(`@features/${names.entities}/pages/`))
  .join("\n");
writeFileSync(routerPath, router);

console.log(`\n  Removed ${names.Entities}.\n  Review with: git status\n`);
