#!/usr/bin/env node
/**
 * Turns this template into a named project. Run once, from the repository root:
 *
 *   node tools/init-project.mjs CAS.Payroll.Web
 *
 * Rewrites every template token, renames the projects and the solution, drops
 * the planning history, and deletes itself. Refuses to run on a dirty tree so an
 * interruption can always be recovered: `git checkout .` alone undoes a content-only
 * interruption, but an interruption during the rename phase also leaves orphaned
 * (untracked) renamed copies behind — recover with `git checkout . && git clean -fd`.
 */
import { execFileSync } from "node:child_process";
import { existsSync, readFileSync, renameSync, rmSync, writeFileSync } from "node:fs";
import path from "node:path";

const root = process.cwd();

function fail(message) {
  console.error(`\n  ${message}\n`);
  process.exit(1);
}

function git(...args) {
  return execFileSync("git", args, { cwd: root, encoding: "utf8" });
}

// ---------- arguments ----------

const raw = process.argv[2];
if (!raw) {
  fail(
    "Usage: node tools/init-project.mjs <Company.Product.Web>\n" +
      "  e.g. node tools/init-project.mjs CAS.Payroll.Web",
  );
}
if (!/^[A-Z][A-Za-z0-9]*(\.[A-Z][A-Za-z0-9]*)+$/.test(raw)) {
  fail(`Project name must be dot-separated PascalCase, e.g. CAS.Payroll.Web. Got: "${raw}"`);
}

// "CAS.Payroll.Web" -> prefix "CAS.Payroll", product "Payroll"
const prefix = raw.endsWith(".Web") ? raw.slice(0, -4) : raw;
const product = prefix.split(".").pop();
const lowerPrefix = prefix.toLowerCase();          // cas.payroll
const kebabPrefix = lowerPrefix.replace(/\./g, "-"); // cas-payroll
const basePath = `/${lowerPrefix.replace(/\./g, "/")}/`; // /cas/payroll/

if (lowerPrefix === "cas.systemtemplate") {
  fail("That is the template's own name. Choose the name of your new system.");
}

// ---------- guards ----------

if (!existsSync(path.join(root, "CAS.SystemTemplate.Web.sln"))) {
  fail(
    "CAS.SystemTemplate.Web.sln not found. Run this from the repository root,\n" +
      "  and only once — it looks like this project has already been initialised.",
  );
}
if (git("status", "--porcelain").trim() !== "") {
  fail(
    "Working tree is dirty. Commit or stash first: an interruption partway through\n" +
      "  is recovered with `git checkout .`, but if it happens during the rename phase\n" +
      "  that also leaves orphaned copies you must remove with `git clean -fd`.",
  );
}

// ---------- content replacements, longest first ----------

// "CORE AGILE SYSTEM" is deliberately absent: it is the product brand shown in
// the sidebar, browser title, footer and Swagger title, and every system built
// from this template keeps it. Only the project's own identity - namespaces,
// paths, package name, database name - is rewritten here.
const replacements = [
  ["cas-systemtemplate-web-client", `${kebabPrefix}-web-client`],
  ["cas.systemtemplate.web.client", `${lowerPrefix}.web.client`],
  ["/cas/systemtemplate/", basePath],
  ["CAS.SystemTemplate", prefix],
  ["System_Template", product],
];

const BINARY = new Set([".png", ".jpg", ".jpeg", ".gif", ".ico", ".svg", ".woff", ".woff2", ".ttf", ".pdf", ".mp4"]);

// Cheap extension denylist first; then sniff the rest so a future tracked binary
// (.xlsx, .dll, .otf, .zip, ...) that happens to contain one of the tokens as a
// clean byte sequence is skipped instead of silently corrupted.
function looksBinary(buffer) {
  return buffer.subarray(0, 8000).includes(0);
}

const tracked = git("ls-files").split("\n").map((line) => line.trim()).filter(Boolean);

let filesChanged = 0;
for (const relative of tracked) {
  if (relative.startsWith("docs/superpowers/")) continue;   // deleted below
  if (relative === "tools/init-project.mjs") continue;      // deleted below
  if (BINARY.has(path.extname(relative).toLowerCase())) continue;

  const absolute = path.join(root, relative);
  const buffer = readFileSync(absolute);
  if (looksBinary(buffer)) continue;

  const before = buffer.toString("utf8");
  let after = before;
  for (const [from, to] of replacements) after = after.split(from).join(to);

  if (after !== before) {
    writeFileSync(absolute, after);
    filesChanged += 1;
  }
}

// ---------- path renames, deepest first ----------

const renames = [
  ["src/CAS.SystemTemplate.Domain/CAS.SystemTemplate.Domain.csproj", `src/CAS.SystemTemplate.Domain/${prefix}.Domain.csproj`],
  ["src/CAS.SystemTemplate.Application/CAS.SystemTemplate.Application.csproj", `src/CAS.SystemTemplate.Application/${prefix}.Application.csproj`],
  ["src/CAS.SystemTemplate.Infrastructure/CAS.SystemTemplate.Infrastructure.csproj", `src/CAS.SystemTemplate.Infrastructure/${prefix}.Infrastructure.csproj`],
  ["src/CAS.SystemTemplate.Web.Server/CAS.SystemTemplate.Web.Server.csproj", `src/CAS.SystemTemplate.Web.Server/${prefix}.Web.Server.csproj`],
  ["src/CAS.SystemTemplate.Domain", `src/${prefix}.Domain`],
  ["src/CAS.SystemTemplate.Application", `src/${prefix}.Application`],
  ["src/CAS.SystemTemplate.Infrastructure", `src/${prefix}.Infrastructure`],
  ["src/CAS.SystemTemplate.Web.Server", `src/${prefix}.Web.Server`],
  ["src/cas.systemtemplate.web.client", `src/${lowerPrefix}.web.client`],
  ["CAS.SystemTemplate.Web.sln", `${prefix}.Web.sln`],
];

for (const [from, to] of renames) {
  const source = path.join(root, from);
  if (!existsSync(source)) continue;
  renameSync(source, path.join(root, to));
}

// ---------- cleanup ----------

rmSync(path.join(root, "docs", "superpowers"), { recursive: true, force: true });
rmSync(path.join(root, "tools", "init-project.mjs"), { force: true });

console.log(`
  Initialised ${prefix}.Web

    ${filesChanged} files rewritten, ${renames.length} paths renamed
    docs/superpowers/ removed, tools/init-project.mjs removed

  Next:
    1. Add a '${product}' row to database_connections in the super application DB
    2. Set ConnectionStrings:DefaultConnection in appsettings.Development.json
    3. Run db/seed/001_template_tables.sql against your application database
    4. dotnet build ${prefix}.Web.sln
    5. cd src/${lowerPrefix}.web.client && npm install && npm run dev

  Review the rename before committing:  git status
`);
