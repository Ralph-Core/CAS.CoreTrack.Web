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
 *
 * The generated SQL script (db/seed/NNN_<entities>.sql) is reported but never
 * deleted: it may already have run against a real database, and removing the
 * file would not undo that migration - it would just make the numbering lie
 * about what has and hasn't been applied. Deleting it is a decision for a
 * human who knows the target database's state, not for this script.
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
const client = path.join(root, "src", "cas.systemtemplate.web.client");

function fail(message) {
  console.error(`\n  ${message}\n`);
  process.exit(1);
}

// ---------- arguments ----------

const args = process.argv.slice(2);
const name = args.find((a) => !a.startsWith("--"));
const pluralArg = args.find((a) => a.startsWith("--plural="));
const force = args.includes("--force");

if (!name) {
  fail(
    "Usage: node tools/remove-module.mjs <Entity> [--plural=<Plural>] [--force]\n" +
      "  e.g. node tools/remove-module.mjs Invoice\n" +
      "       node tools/remove-module.mjs Person --plural=People\n" +
      "       node tools/remove-module.mjs Invoice --force",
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
  `src/CAS.SystemTemplate.Domain/Entities/CurrentApplication/Tables/${names.Entity}.cs`,
  `src/CAS.SystemTemplate.Infrastructure/Persistence/Configurations/CurrentApplication/Tables/${names.Entity}Configuration.cs`,
  `src/CAS.SystemTemplate.Application/Features/${names.Entities}`,
  `src/CAS.SystemTemplate.Web.Server/Controllers/${names.Entities}Controller.cs`,
  `src/cas.systemtemplate.web.client/src/features/${names.entities}`,
];
const targets = candidates.filter((relative) => existsSync(path.join(root, relative)));

if (targets.length === 0) {
  fail(`No files found for module "${names.Entity}". Nothing to remove.`);
}

const seedDir = path.join(root, "db", "seed");
const seedFile = readdirSync(seedDir).find((f) => f.endsWith(`_${names.entities}.sql`));

// ---------- pre-flight: validate the router edits before deleting anything ----------
//
// Mirrors generate-module.mjs's own philosophy: every planned mutation is
// checked for shape up front, so a router.tsx that doesn't look like what we
// expect fails loudly before a single file is deleted, rather than leaving
// the module's files gone and the router half-patched.

const routesConfigPath = path.join(client, "src/app/routes/routes.config.tsx");
const routesConfigSource = readFileSync(routesConfigPath, "utf8");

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

// ---------- report the plan ----------

console.log(`\n  Will delete:\n${targets.map((t) => `    ${t}`).join("\n")}`);
console.log(
  `\n  Will edit:\n` +
    `    src/cas.systemtemplate.web.client/src/app/routes/routes.config.tsx\n` +
    `    src/cas.systemtemplate.web.client/src/app/routes/router.tsx`,
);
if (seedFile) {
  console.log(
    `\n  Will NOT delete (it may already have run against a database):\n    db/seed/${seedFile}`,
  );
}
if (markerIndex === -1) {
  console.log(
    `\n  Note: no route block found for permission "${names.permissionPrefix}.view" - ` +
      `router.tsx will only have its import line (if any) removed.`,
  );
}

// ---------- confirm ----------

if (!force) {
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
    .filter((line) => line.trim() !== `${names.entities}: "${names.route}",`)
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
