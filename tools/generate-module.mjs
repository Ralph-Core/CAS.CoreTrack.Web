#!/usr/bin/env node
/**
 * Scaffolds a module across all four backend layers and the client.
 *
 *   node tools/generate-module.mjs Invoice
 *   node tools/generate-module.mjs Person --plural=People
 *   node tools/generate-module.mjs Shipment --table
 *
 * Writes 14 files, adds a ROUTES entry and a guarded route, and emits one SQL
 * script. No DI registration is written: AddApplication() discovers any
 * Features/*Service with a matching I{Name}Service by convention.
 */
import { existsSync, mkdirSync, readFileSync, readdirSync, writeFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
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
const withTable = args.includes("--table");

if (!name) {
  fail(
    "Usage: node tools/generate-module.mjs <Entity> [--plural=<Plural>] [--table]\n" +
      "  e.g. node tools/generate-module.mjs Invoice\n" +
      "       node tools/generate-module.mjs Person --plural=People\n" +
      "       node tools/generate-module.mjs Shipment --table",
  );
}

let names;
try {
  names = deriveNames(name, pluralArg?.split("=")[1]);
} catch (error) {
  fail(error.message);
}

// ---------- rendering ----------

// Longest-first: __Entities__ before __entities__ before __Entity__, so a
// shorter placeholder never shadows a longer one that contains it.
function render(text) {
  return text
    .split("__Entities__").join(names.Entities)
    .split("__entities_snake__").join(names.entitiesSnake)
    .split("__entities__").join(names.entities)
    .split("__Entity__").join(names.Entity)
    .split("__entity__").join(names.entity)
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

// ---------- backend ----------

const backend = [
  ["Domain/__Entity__.cs.tmpl", `src/CAS.SystemTemplate.Domain/Entities/CurrentApplication/Tables/${names.Entity}.cs`],
  ["Infrastructure/__Entity__Configuration.cs.tmpl", `src/CAS.SystemTemplate.Infrastructure/Persistence/Configurations/CurrentApplication/Tables/${names.Entity}Configuration.cs`],
  ["Application/__Entity__Dtos.cs.tmpl", `src/CAS.SystemTemplate.Application/Features/${names.Entities}/${names.Entity}Dtos.cs`],
  ["Application/__Entity__Validators.cs.tmpl", `src/CAS.SystemTemplate.Application/Features/${names.Entities}/${names.Entity}Validators.cs`],
  ["Application/I__Entity__Service.cs.tmpl", `src/CAS.SystemTemplate.Application/Features/${names.Entities}/I${names.Entity}Service.cs`],
  ["Application/__Entity__Service.cs.tmpl", `src/CAS.SystemTemplate.Application/Features/${names.Entities}/${names.Entity}Service.cs`],
  ["WebServer/__Entities__Controller.cs.tmpl", `src/CAS.SystemTemplate.Web.Server/Controllers/${names.Entities}Controller.cs`],
];

for (const [template, target] of backend) {
  write(path.join(root, target), readTemplate("backend", ...template.split("/")));
}

// ---------- client ----------

const clientFiles = [
  ["types.ts.tmpl", `src/features/${names.entities}/types.ts`],
  ["api.ts.tmpl", `src/features/${names.entities}/api.ts`],
  ["queries.ts.tmpl", `src/features/${names.entities}/queries.ts`],
  ["schema.ts.tmpl", `src/features/${names.entities}/schema.ts`],
  ["components/columns.tsx.tmpl", `src/features/${names.entities}/components/columns.tsx`],
  ["components/__Entity__FormDialog.tsx.tmpl", `src/features/${names.entities}/components/${names.Entity}FormDialog.tsx`],
  ["pages/__Entities__Page.tsx.tmpl", `src/features/${names.entities}/pages/${names.Entities}Page.tsx`],
];

for (const [template, target] of clientFiles) {
  write(path.join(client, target), readTemplate("client", ...template.split("/")));
}

// ---------- SQL ----------

const seedDir = path.join(root, "db", "seed");
const existing = readdirSync(seedDir).filter((f) => /^\d{3}_/.test(f));
const nextNumber = String(
  existing.reduce((max, f) => Math.max(max, Number(f.slice(0, 3))), 0) + 1,
).padStart(3, "0");

write(
  path.join(seedDir, `${nextNumber}_${names.entities}.sql`),
  readFileSync(path.join(toolsDir, "templates", "sql", "module.sql.tmpl"), "utf8"),
);

// ---------- router patches ----------

const routesConfigPath = path.join(client, "src/app/routes/routes.config.tsx");
let routesConfig = readFileSync(routesConfigPath, "utf8");
if (routesConfig.includes(`${names.entities}:`)) {
  fail(`ROUTES already has a "${names.entities}" entry. Remove the module first.`);
}
routesConfig = routesConfig.replace(
  /\n\} as const;/,
  `\n  ${names.entities}: "${names.route}",\n} as const;`,
);
writeFileSync(routesConfigPath, routesConfig);

const routerPath = path.join(client, "src/app/routes/router.tsx");
let router = readFileSync(routerPath, "utf8");

const importLine = `import ${names.Entities}Page from "@features/${names.entities}/pages/${names.Entities}Page";\n`;
router = router.replace(/(import [^\n]*routes\.config[^\n]*\n)/, `$1${importLine}`);

// The route array's exact bracket/comma nesting is not a stable target for a
// regex - any reformat of router.tsx silently breaks it, leaving a generated
// module with no route and no error. Instead we anchor on a sentinel comment
// that lives permanently just above the closing "]," of the guarded-routes
// children array, and read its own indentation so the inserted block matches
// however that array happens to be indented.
const sentinelText = "generate-module inserts routes above this line";
const sentinelRe = new RegExp(`^([ \\t]*)// ${sentinelText}`, "m");
const sentinelMatch = router.match(sentinelRe);
if (!sentinelMatch) {
  fail(
    `router.tsx is missing the sentinel comment the generator inserts routes above:\n` +
      `    // ${sentinelText}\n` +
      `Add it as its own line directly above the closing "]," of the guarded-routes ` +
      `children array in src/app/routes/router.tsx.`,
  );
}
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

  Next:
    1. Run db/seed/${nextNumber}_${names.entities}.sql against your application database
    2. Have ${names.permissionPrefix}.view/create/edit/delete issued by the identity server
    3. dotnet build && cd src/cas.systemtemplate.web.client && npm run typecheck
`);
