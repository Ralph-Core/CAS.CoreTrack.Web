#!/usr/bin/env node
/**
 * Scaffolds a module across all four backend layers and the client.
 *
 *   node tools/generate-module.mjs Invoice --schema=fin
 *   node tools/generate-module.mjs Person --schema=app --plural=People
 *   node tools/generate-module.mjs Shipment --schema=ops --table
 *   node tools/generate-module.mjs PipSignature --schema=pip --table-name=Signatures --key=SignatureId
 *
 * Writes 14 files, adds a ROUTES entry and a guarded route, and emits one draft
 * SQL script to references/database/Sql/Generated/<schema>.<Entities>.sql.
 * No DI registration is written: AddApplication() discovers any
 * Features/*Service with a matching I{Name}Service by convention.
 *
 * CoreTrack shape (ADRs 0001-0004): the table lives in its module's schema,
 * columns are PascalCase, the key is <Entity>Id (or --key), IsDeleted is the
 * availability flag, and CreatedBy/UpdatedBy are INT user ids.
 */
import { existsSync, mkdirSync, readFileSync, writeFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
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
const schemaArg = args.find((a) => a.startsWith("--schema="));
const tableNameArg = args.find((a) => a.startsWith("--table-name="));
const keyArg = args.find((a) => a.startsWith("--key="));
const withTable = args.includes("--table");

const usage =
  "Usage: node tools/generate-module.mjs <Entity> --schema=<schema> [--plural=<Plural>] [--table]\n" +
  "                                      [--table-name=<Table>] [--key=<KeyColumn>]\n" +
  "  e.g. node tools/generate-module.mjs Invoice --schema=fin\n" +
  "       node tools/generate-module.mjs Person --schema=app --plural=People\n" +
  "       node tools/generate-module.mjs Shipment --schema=ops --table\n" +
  "       node tools/generate-module.mjs PipSignature --schema=pip --table-name=Signatures --key=SignatureId";

if (!name) fail(usage);

// --schema is required: every CoreTrack table lives in its module's schema
// (app, scr, pev, cch, pip, ovr, sfr3, pol, fmg, evr, or a new one), never dbo.
const schema = schemaArg?.slice("--schema=".length);
if (!schema || !/^[a-z][a-z0-9]*$/.test(schema) || schema === "dbo") {
  fail(
    `--schema is required: the module's lowercase schema code, not dbo. Got: ${JSON.stringify(schema ?? null)}\n\n${usage}`,
  );
}

// A bare "--plural=" (or "--plural= " ) has a flag but no value. Catch it here
// with a message that names the flag, rather than passing "" down to
// deriveNames and relying solely on the library's own (also-fixed) guard.
const pluralValue = pluralArg?.slice("--plural=".length);
if (pluralArg && pluralValue.trim() === "") {
  fail(
    `--plural was given with no value: "${pluralArg}"\n` +
      `  Usage: --plural=<Plural>, e.g. --plural=People`,
  );
}

let names;
try {
  names = deriveNames(name, pluralValue, {
    table: tableNameArg?.slice("--table-name=".length),
    key: keyArg?.slice("--key=".length),
  });
} catch (error) {
  fail(error.message);
}

// ---------- rendering ----------

// Longest-first: __Entities__ before __entities__ before __Entity__, so a
// shorter placeholder never shadows a longer one that contains it.
function render(text) {
  return text
    .split("__schema__").join(schema)
    .split("__Table__").join(names.Table)
    .split("__Key__").join(names.Key)
    .split("__key__").join(names.key)
    .split("__Entities__").join(names.Entities)
    .split("__entities_snake__").join(names.entitiesSnake)
    .split("__entities__").join(names.entities)
    .split("__Entity__").join(names.Entity)
    .split("__entity__").join(names.entity)
    .split("__ENTITY_UPPER__").join(names.entityUpperSnake)
    .split("__permission__").join(names.permissionPrefix)
    .split("__route__").join(names.route);
}

/** Reads a template, preferring the --table override when one exists. */
function readTemplate(kind, ...segments) {
  const override = path.join(toolsDir, "templates", `${kind}-table`, ...segments);
  if (withTable && existsSync(override)) return readFileSync(override, "utf8");
  return readFileSync(path.join(toolsDir, "templates", kind, ...segments), "utf8");
}

function write(absolute, contents) {
  if (existsSync(absolute)) {
    fail(`Refusing to overwrite an existing file:\n    ${path.relative(root, absolute)}`);
  }
  mkdirSync(path.dirname(absolute), { recursive: true });
  writeFileSync(absolute, render(contents));
  written.push(path.relative(root, absolute));
}

const written = [];

// ---------- target lists ----------

const backend = [
  ["Domain/__Entity__.cs.tmpl", `src/CAS.CoreTrack.Domain/Entities/CurrentApplication/Tables/${names.Entity}.cs`],
  ["Infrastructure/__Entity__Configuration.cs.tmpl", `src/CAS.CoreTrack.Infrastructure/Persistence/Configurations/CurrentApplication/Tables/${names.Entity}Configuration.cs`],
  ["Application/__Entity__Dtos.cs.tmpl", `src/CAS.CoreTrack.Application/Features/${names.Entities}/${names.Entity}Dtos.cs`],
  ["Application/__Entity__Validators.cs.tmpl", `src/CAS.CoreTrack.Application/Features/${names.Entities}/${names.Entity}Validators.cs`],
  ["Application/I__Entity__Service.cs.tmpl", `src/CAS.CoreTrack.Application/Features/${names.Entities}/I${names.Entity}Service.cs`],
  ["Application/__Entity__Service.cs.tmpl", `src/CAS.CoreTrack.Application/Features/${names.Entities}/${names.Entity}Service.cs`],
  ["WebServer/__Entities__Controller.cs.tmpl", `src/CAS.CoreTrack.Web.Server/Controllers/${names.Entities}Controller.cs`],
].map(([template, target]) => [template, "backend", path.join(root, target)]);

const clientFiles = [
  ["types.ts.tmpl", `src/features/${names.entities}/types.ts`],
  ["api.ts.tmpl", `src/features/${names.entities}/api.ts`],
  ["queries.ts.tmpl", `src/features/${names.entities}/queries.ts`],
  ["schema.ts.tmpl", `src/features/${names.entities}/schema.ts`],
  ["components/columns.tsx.tmpl", `src/features/${names.entities}/components/columns.tsx`],
  ["components/__Entity__FormDialog.tsx.tmpl", `src/features/${names.entities}/components/${names.Entity}FormDialog.tsx`],
  ["pages/__Entities__Page.tsx.tmpl", `src/features/${names.entities}/pages/${names.Entities}Page.tsx`],
].map(([template, target]) => [template, "client", path.join(client, target)]);

// ADR 0001: references/database/ is the schema of record. A generated script is a
// draft that lands in Sql/Generated/ until it is folded into the module's
// <Module>_Schema.sql, so it never masquerades as a reviewed schema file.
const sqlRelative = `references/database/Sql/Generated/${schema}.${names.Entities}.sql`;
const sqlTarget = path.join(root, sqlRelative);

const fileTargets = [...backend, ...clientFiles];

// ---------- pre-flight: validate everything before writing anything ----------
//
// Writing 14 files plus one SQL script is not atomic: if a write failed
// partway through (most realistically because a target already exists - the
// per-file guard in write() below only discovers that one file at a time),
// everything written up to that point stayed on disk, and the process exited
// before the router patches ever ran. That leaves an orphaned partial module:
// files present, no route, no error explaining the state. A rollback would
// add its own failure modes for a cause (existing files) that is entirely
// predictable up front, so instead every target is checked for existence
// before any file is written.

const collisions = [...fileTargets.map(([, , target]) => target), sqlTarget]
  .filter((target) => existsSync(target))
  .map((target) => path.relative(root, target));

if (collisions.length > 0) {
  fail(
    `Refusing to generate: ${collisions.length} target file(s) already exist:\n` +
      collisions.map((f) => `    ${f}`).join("\n") +
      `\n\nRemove them, or remove the module first, before re-running.`,
  );
}

const routesConfigPath = path.join(client, "src/app/routes/routes.config.tsx");
const routesConfigSource = readFileSync(routesConfigPath, "utf8");
if (routesConfigSource.includes(`${names.entities}:`)) {
  fail(`ROUTES already has a "${names.entities}" entry. Remove the module first.`);
}

// The insert used to be a bare, non-global String.replace on "\n} as const;" -
// an anchor that (a) matches the FIRST such closer in the file, so a second
// "as const" object declared above ROUTES (PUBLIC_PATHS, say) silently steals
// the insert, and (b) is a silent no-op, with exit 0, when this file happens
// to be formatted without the trailing semicolon (Prettier's semi: false, or
// a trailing "satisfies" clause). Fix both by locating ROUTES's own closing
// brace with brace-depth counting from its declaration - immune to (a),
// since it starts from "export const ROUTES = {" specifically - and then
// requiring the literal "} as const;" right after it, failing loudly instead
// of (b)'s silent no-op if some other trailing syntax is found.
/**
 * Locates an object literal's closing brace by brace-depth counting from its
 * own declaration, and requires the expected suffix right after it.
 *
 * Starting from the declaration makes this immune to a second object literal
 * declared above the target stealing the insert; requiring the suffix makes a
 * reformat fail loudly instead of silently no-op-ing with exit 0.
 */
function locateObjectClose(source, declText, closeSuffix, fileLabel) {
  const declIndex = source.indexOf(declText);
  if (declIndex === -1) {
    fail(
      `${fileLabel} is missing the expected declaration:
    ${declText}
` +
        `Expected to find it verbatim.`,
    );
  }

  let depth = 0;
  let closeIndex = -1;
  for (let i = declIndex + declText.length - 1; i < source.length; i++) {
    const ch = source[i];
    if (ch === "{") depth++;
    else if (ch === "}") {
      depth--;
      if (depth === 0) {
        closeIndex = i;
        break;
      }
    }
  }
  if (closeIndex === -1) {
    fail(`${fileLabel}'s object (opened at "${declText}") has no matching closing brace.`);
  }

  const found = source.slice(closeIndex, closeIndex + closeSuffix.length);
  if (found !== closeSuffix) {
    fail(
      `${fileLabel}'s object does not close with the expected "${closeSuffix}":
` +
        `    found: ${JSON.stringify(found)}
` +
        `Expected it to end with "${closeSuffix}".`,
    );
  }

  // Match the indentation of the object's own entries (the line right after
  // its declaration), so the inserted key lines up whatever that happens to be.
  const afterDecl = source.slice(declIndex + declText.length);
  const indentMatch = afterDecl.match(/\n([ \t]*)\S/);
  return { closeIndex, indent: indentMatch ? indentMatch[1] : "  " };
}

const routesLoc = locateObjectClose(
  routesConfigSource,
  "export const ROUTES = {",
  "} as const;",
  "routes.config.tsx's ROUTES",
);
const titlesLoc = locateObjectClose(
  routesConfigSource,
  "export const ROUTE_TITLES: Record<string, string> = {",
  "};",
  "routes.config.tsx's ROUTE_TITLES",
);

// The route array's exact bracket/comma nesting is not a stable target for a
// regex - any reformat of router.tsx silently breaks it, leaving a generated
// module with no route and no error. Instead we anchor on a sentinel comment
// that lives permanently just above the closing "]," of the guarded-routes
// children array, and read its own indentation so the inserted block matches
// however that array happens to be indented.
const routerPath = path.join(client, "src/app/routes/router.tsx");
const routerSource = readFileSync(routerPath, "utf8");
const sentinelText = "generate-module inserts routes above this line";
const sentinelRe = new RegExp(`^([ \\t]*)// ${sentinelText}`, "m");
const sentinelMatch = routerSource.match(sentinelRe);
if (!sentinelMatch) {
  fail(
    `router.tsx is missing the sentinel comment the generator inserts routes above:\n` +
      `    // ${sentinelText}\n` +
      `Add it as its own line directly above the closing "]," of the guarded-routes ` +
      `children array in src/app/routes/router.tsx.`,
  );
}

// ---------- write: backend, client, SQL ----------

for (const [template, kind, target] of fileTargets) {
  write(target, readTemplate(kind === "backend" ? "backend" : "client", ...template.split("/")));
}

write(sqlTarget, readFileSync(path.join(toolsDir, "templates", "sql", "module.sql.tmpl"), "utf8"));

// ---------- router patches ----------

// Both maps are patched in one pass. ROUTE_TITLES sits below ROUTES in the
// file, so its insert is applied first: splicing the lower offset first would
// shift the higher one and corrupt the second insert.
const routesInsertText = `${routesLoc.indent}${names.entities}: "${names.route}",
`;
const titlesInsertText = `${titlesLoc.indent}"${names.route}": "${names.Entities}",
`;

const [firstLoc, firstText, secondLoc, secondText] =
  titlesLoc.closeIndex > routesLoc.closeIndex
    ? [titlesLoc, titlesInsertText, routesLoc, routesInsertText]
    : [routesLoc, routesInsertText, titlesLoc, titlesInsertText];

let routesConfig =
  routesConfigSource.slice(0, firstLoc.closeIndex) +
  firstText +
  routesConfigSource.slice(firstLoc.closeIndex);
routesConfig =
  routesConfig.slice(0, secondLoc.closeIndex) +
  secondText +
  routesConfig.slice(secondLoc.closeIndex);

// Belt and suspenders: the slice-based inserts above are positional and cannot
// silently no-op, but verify the content actually changed and contains both
// inserts rather than trusting it blindly.
if (
  routesConfig === routesConfigSource ||
  !routesConfig.includes(routesInsertText) ||
  !routesConfig.includes(titlesInsertText)
) {
  fail(`Failed to patch routes.config.tsx: content did not change as expected.`);
}
writeFileSync(routesConfigPath, routesConfig);

const importLine = `import ${names.Entities}Page from "@features/${names.entities}/pages/${names.Entities}Page";\n`;
let router = routerSource.replace(/(import [^\n]*routes\.config[^\n]*\n)/, `$1${importLine}`);

const indent = sentinelMatch[1];
const routeBlock =
  `${indent}{\n` +
  `${indent}  element: <PermissionGuard permission="${names.permissionPrefix}.view" />,\n` +
  `${indent}  children: [{ path: ROUTES.${names.entities}, element: <${names.Entities}Page /> }],\n` +
  `${indent}},\n`;
router = router.replace(sentinelRe, `${routeBlock}${indent}// ${sentinelText}`);

writeFileSync(routerPath, router);

// ---------- report ----------

console.log(`
  Generated ${names.Entities}${withTable ? " (server-side table)" : ""}

${written.map((f) => `    ${f}`).join("\n")}
    src/.../routes.config.tsx  (ROUTES.${names.entities})
    src/.../router.tsx         (guarded route)

  Table: ${schema}.${names.Table}   Key: ${names.Key}   Permissions: ${names.permissionPrefix}.view/create/edit/delete

  Next:
    1. Add the module's real columns to the entity, configuration, DTOs, validators,
       client types and schema - the generator writes a Name/Description skeleton.
    2. Fold ${sqlRelative}
       into references/database/Sql/<Module>_Schema.sql (or make it one, for a new module),
       grant the permissions per the module's RBAC matrix, and have it run.
    3. dotnet build && cd src/cas.coretrack.web.client && npm run typecheck
`);
