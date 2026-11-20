#!/usr/bin/env node
/**
 * Proves the module templates still produce code that compiles against the
 * current shared machinery, then removes every trace.
 *
 *   node tools/verify-templates.mjs
 *
 * What this guarantees, and what it does not:
 *
 *   A byte-exact diff of a generated module against the real Categories/Items
 *   modules is not achievable, and this script does not attempt one - those
 *   modules legitimately carry domain specifics a generic template must not
 *   have. What it does guarantee is the drift that actually matters: if
 *   someone changes createCrudApi's signature, renames IQueryExecutor, or
 *   alters DataTableOptions, a module generated from today's templates stops
 *   compiling, and this check fails loudly instead of that discovery
 *   happening weeks later when a generated module is built for real. It also
 *   asserts a handful of conventions a compiler cannot see (no try/catch in
 *   controllers, no hand-set timestamps, no envelope-unwrapping, etc).
 *
 *   Runs the check twice - once for the base module shape, once for --table -
 *   since drift can hit either template independently.
 *
 * Refuses to run on a dirty tree: it generates and deletes files, and must
 * never be able to destroy uncommitted work.
 */
import { execFileSync, execSync } from "node:child_process";
import { readFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { deriveNames } from "./lib/naming.mjs";

const toolsDir = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(toolsDir, "..");
const client = path.join(root, "src", "cas.coretrack.web.client");

// npm is npm.cmd (a batch file) on Windows. execFileSync launches processes
// directly with no shell, so a batch file can't run at all there: even
// naming "npm.cmd" explicitly fails with EINVAL, because a .cmd needs cmd.exe
// to interpret it and nothing here provides that. execSync always goes
// through a shell (cmd.exe on Windows, /bin/sh on POSIX), which both
// supplies PATHEXT resolution and interprets the batch file. The command
// string is built only from literals this file controls (never from
// argv/env), so there is no injection surface despite the shell.
function runNpm(args, cwd) {
  return execSync(["npm", ...args].join(" "), { cwd, encoding: "utf8", stdio: "pipe" });
}

// A probe name that cannot collide with a real or plausible module, and is
// not one of the reserved reference modules (Category, Item) that
// remove-module.mjs refuses to delete by name.
//
// naming.mjs is the single source of truth for every derived form of this
// name - no other script may derive names by hand, generate-module.mjs and
// remove-module.mjs both call deriveNames() rather than, say, lowercasing a
// literal. This script follows the same rule: names.entities below is
// "templateProbes" (camelCase, capital P), not "templateprobes" - getting
// that wrong only fails loudly on a case-sensitive filesystem, since NTFS
// resolves the wrong-cased path anyway.
const PROBE = "TemplateProbe";
const PROBE_SCHEMA = "probe";
const names = deriveNames(PROBE);

let failures = 0;
function check(label, condition, detail = "") {
  if (condition) {
    console.log(`  ok    ${label}`);
  } else {
    console.error(`  FAIL  ${label}${detail ? `\n        ${detail}` : ""}`);
    failures += 1;
  }
}

function run(command, args, cwd = root) {
  return execFileSync(command, args, { cwd, encoding: "utf8", stdio: "pipe" });
}

if (run("git", ["status", "--porcelain"]).trim() !== "") {
  console.error(
    "\n  Working tree is dirty. Commit or stash first - this script generates and " +
      "deletes files, and must never be able to destroy uncommitted work.\n",
  );
  process.exit(1);
}

/**
 * Removes every trace of one probe run: the generated files (via
 * remove-module.mjs --force, so it never blocks on a confirmation prompt),
 * the routes.config.tsx/router.tsx edits it made, and - because
 * remove-module.mjs deliberately never deletes a generated SQL script (it
 * may already have run against a real database, so only a human who knows
 * that database's state should remove it) - the leftover
 * references/database/Sql/Generated/probe.TemplateProbes.sql, via `git clean`
 * on that directory. remove-module.mjs is best-effort here (it can itself fail, e.g.
 * if generate-module.mjs never got far enough to write anything); the git
 * reset that follows is the real guarantee and is what makes this function
 * safe to call from a `finally`, on every exit path, including a failed
 * build.
 */
function cleanup() {
  try {
    run("node", [path.join(toolsDir, "remove-module.mjs"), PROBE, "--force"]);
  } catch {
    /* removal is best-effort; the git reset below is the real guarantee */
  }
  run("git", ["checkout", "--", "."]);
  // The Generated path is what deletes the SQL draft remove-module.mjs leaves
  // behind (see doc comment above) - it is untracked, so `git clean` removes it;
  // committed scripts are untouched.
  run("git", ["clean", "-fdq", "src", path.join("references", "database", "Sql", "Generated")]);
}

/**
 * Generates the probe module in one shape, builds the backend and
 * type-checks the client against it, asserts the conventions a compiler
 * can't see, then tears everything down again regardless of whether any of
 * the above failed - so the next shape (or the next run entirely) starts
 * from a clean tree.
 */
function verifyShape(withTable) {
  const shape = withTable ? "--table" : "base";
  console.log(`\n  --- ${shape} shape ---\n`);
  try {
    console.log(`  Generating probe module "${PROBE}" (${shape})…\n`);
    const genArgs = [path.join(toolsDir, "generate-module.mjs"), PROBE, `--schema=${PROBE_SCHEMA}`];
    if (withTable) genArgs.push("--table");
    run("node", genArgs);

    // The check that matters: does generated code compile against today's machinery?
    try {
      run("dotnet", ["build", path.join(root, "CAS.CoreTrack.Web.sln"), "--nologo"]);
      check(`[${shape}] generated backend compiles`, true);
    } catch (error) {
      check(`[${shape}] generated backend compiles`, false, String(error.stdout ?? error.message).slice(-1500));
    }

    try {
      runNpm(["run", "typecheck"], client);
      check(`[${shape}] generated client type-checks`, true);
    } catch (error) {
      check(`[${shape}] generated client type-checks`, false, String(error.stdout ?? error.message).slice(-1500));
    }

    // Conventions a compiler cannot see.
    const controller = readFileSync(
      path.join(root, `src/CAS.CoreTrack.Web.Server/Controllers/${names.Entities}Controller.cs`),
      "utf8",
    );
    check(`[${shape}] controller has no try/catch`, !/\btry\b/.test(controller));

    // All four CRUD verbs, not just "view": that attribute alone appearing
    // once would let a regression that strips [HasPermission] from Create,
    // Update or Delete pass silently under a single check labeled
    // "declares permissions".
    const permissionVerbs = ["view", "create", "edit", "delete"];
    const missingPermissions = permissionVerbs.filter(
      (verb) => !controller.includes(`HasPermission("${names.permissionPrefix}.${verb}")`),
    );
    check(
      `[${shape}] controller declares view/create/edit/delete permissions`,
      missingPermissions.length === 0,
      missingPermissions.length > 0
        ? `missing HasPermission for: ${missingPermissions.map((v) => `${names.permissionPrefix}.${v}`).join(", ")}`
        : "",
    );

    const service = readFileSync(
      path.join(root, `src/CAS.CoreTrack.Application/Features/${names.Entities}/${names.Entity}Service.cs`),
      "utf8",
    );
    check(`[${shape}] service uses the generic repository`, service.includes("unitOfWork.Repository<"));
    check(`[${shape}] service sets no timestamps`, !/CreatedAt\s*=|UpdatedAt\s*=/.test(service));
    check(`[${shape}] service uses no direct clock`, !/DateTime\.(Now|UtcNow)/.test(service));
    // ADR 0002: every read goes through the available-rows query; nothing un-deletes.
    check(`[${shape}] service reads available rows only`, service.includes("Where(e => !e.IsDeleted)"));
    check(`[${shape}] service never sets IsDeleted = false`, !/IsDeleted\s*=\s*false/.test(service));

    const api = readFileSync(path.join(client, `src/features/${names.entities}/api.ts`), "utf8");
    check(`[${shape}] client api uses the factory`, api.includes("createCrudApi<"));

    const queries = readFileSync(path.join(client, `src/features/${names.entities}/queries.ts`), "utf8");
    check(`[${shape}] client queries use the factory`, queries.includes("createCrudQueries<"));

    const page = readFileSync(
      path.join(client, `src/features/${names.entities}/pages/${names.Entities}Page.tsx`),
      "utf8",
    );
    const lineCount = page.split("\n").length;
    check(`[${shape}] page is ${lineCount} lines (<= 100)`, lineCount <= 100);
    check(`[${shape}] page does not unwrap the envelope`, !page.includes("data.data"));

    const configuration = readFileSync(
      path.join(
        root,
        `src/CAS.CoreTrack.Infrastructure/Persistence/Configurations/CurrentApplication/Tables/${names.Entity}Configuration.cs`,
      ),
      "utf8",
    );
    check(`[${shape}] configuration avoids HasDefaultValue`, !configuration.includes("HasDefaultValue"));
    // ADR 0003: schema-qualified table, <Table>Id key, PascalCase columns.
    check(
      `[${shape}] configuration maps ${PROBE_SCHEMA}.${names.Table} with key ${names.Key}`,
      configuration.includes(`ToTable("${names.Table}", "${PROBE_SCHEMA}")`) &&
        configuration.includes(`HasColumnName("${names.Key}")`),
    );
    check(`[${shape}] configuration has no snake_case columns`, !/HasColumnName\("[a-z]/.test(configuration));
    check(`[${shape}] unique index is scoped to available rows`, configuration.includes(`HasFilter("[IsDeleted] = 0")`));

    const sql = readFileSync(
      path.join(root, "references", "database", "Sql", "Generated", `${PROBE_SCHEMA}.${names.Entities}.sql`),
      "utf8",
    );
    check(`[${shape}] SQL creates ${PROBE_SCHEMA}.${names.Table}`, sql.includes(`CREATE TABLE ${PROBE_SCHEMA}.${names.Table}`));
    check(`[${shape}] SQL seeds permissions into app.Permissions`, sql.includes("INSERT INTO app.Permissions"));
    check(`[${shape}] SQL filters the unique index to available rows`, sql.includes("WHERE IsDeleted = 0"));
  } finally {
    console.log(`\n  Cleaning up ${shape} shape…`);
    cleanup();
  }
}

try {
  verifyShape(false);
  verifyShape(true);
} finally {
  // Belt and suspenders: verifyShape's own finally already cleans up after
  // each shape, but this final pass and assertion is the actual guarantee -
  // the thing this whole script exists to assert - that no path through it,
  // including one not anticipated above, leaves the tree dirty.
  console.log("\n  Final cleanup…");
  cleanup();
  const dirty = run("git", ["status", "--porcelain"]).trim();
  check("tree is clean after cleanup", dirty === "", dirty);
}

if (failures > 0) {
  console.error(
    `\n  ${failures} template conformance failure(s). See the FAIL line(s) above for what broke; ` +
      `fix the templates under tools/templates (or the shared machinery they depend on) so a ` +
      `freshly generated module compiles again, then re-run this check.\n`,
  );
  process.exit(1);
}
console.log("\n  Templates conform to the current machinery.\n");
