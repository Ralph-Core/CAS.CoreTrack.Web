import { fileURLToPath } from "node:url";
import { spawnSync } from "node:child_process";
import { RESERVED_ENTITIES, RESERVED_FEATURE_NAMES } from "./reserved.mjs";
import { deriveNames, pluralize, toSnake } from "./naming.mjs";

let failures = 0;

function check(label, actual, expected) {
  if (actual !== expected) {
    console.error(`FAIL ${label}: expected ${JSON.stringify(expected)}, got ${JSON.stringify(actual)}`);
    failures += 1;
  }
}

check("pluralize Category", pluralize("Category"), "Categories");
check("pluralize Item", pluralize("Item"), "Items");
check("pluralize Invoice", pluralize("Invoice"), "Invoices");
check("pluralize Box", pluralize("Box"), "Boxes");
check("pluralize Address", pluralize("Address"), "Addresses");
check("pluralize Day (vowel+y)", pluralize("Day"), "Days");
check("toSnake UnitPrice", toSnake("UnitPrice"), "unit_price");
check("toSnake Invoices", toSnake("Invoices"), "invoices");

const invoice = deriveNames("Invoice");
check("Entity", invoice.Entity, "Invoice");
check("entity", invoice.entity, "invoice");
check("Entities", invoice.Entities, "Invoices");
check("entities", invoice.entities, "invoices");
check("entitiesSnake", invoice.entitiesSnake, "invoices");
check("entityUpperSnake", invoice.entityUpperSnake, "INVOICE");
check("route", invoice.route, "/invoices");
check("permissionPrefix", invoice.permissionPrefix, "invoice");

const purchaseOrder = deriveNames("PurchaseOrder");
check("PurchaseOrder entityUpperSnake", purchaseOrder.entityUpperSnake, "PURCHASE_ORDER");
check("PurchaseOrder entitiesSnake", purchaseOrder.entitiesSnake, "purchase_orders");
check("PurchaseOrder route", purchaseOrder.route, "/purchaseOrders");
check("PurchaseOrder permissionPrefix", purchaseOrder.permissionPrefix, "purchaseorder");
check("PurchaseOrder Table", purchaseOrder.Table, "PurchaseOrders");
check("PurchaseOrder Key", purchaseOrder.Key, "PurchaseOrderId");
check("PurchaseOrder key", purchaseOrder.key, "purchaseOrderId");

const pipSignature = deriveNames("PipSignature", undefined, { table: "Signatures", key: "SignatureId" });
check("override Table", pipSignature.Table, "Signatures");
check("override Key", pipSignature.Key, "SignatureId");
check("override key", pipSignature.key, "signatureId");
check("override keeps Entities", pipSignature.Entities, "PipSignatures");

const category = deriveNames("Category");
check("Category plural", category.Entities, "Categories");
check("Category route", category.route, "/categories");

const person = deriveNames("Person", "People");
check("override plural", person.Entities, "People");
check("override route", person.route, "/people");

for (const [label, fn] of [
  ["lowercase input rejected", () => deriveNames("invoice")],
  ["spaced input rejected", () => deriveNames("Sales Invoice")],
  ["uncountable rejected", () => deriveNames("Equipment", "Equipment")],
  ["empty plural override rejected", () => deriveNames("Invoice", "")],
  ["blank plural override rejected", () => deriveNames("Invoice", "   ")],
  ["snake table rejected", () => deriveNames("Invoice", undefined, { table: "invoice_items" })],
  ["empty key rejected", () => deriveNames("Invoice", undefined, { key: "" })],
]) {
  try {
    fn();
    console.error(`FAIL ${label}: expected a throw`);
    failures += 1;
  } catch {
    /* expected */
  }
}

// remove-module.mjs must refuse the core modules (also via --plural) before deleting anything.
const removeScript = fileURLToPath(new URL("../remove-module.mjs", import.meta.url));
for (const args of [
  ...RESERVED_ENTITIES.map((name) => [name]),
  ...RESERVED_FEATURE_NAMES.filter((n) => /^[A-Z]/.test(n)).map((n) => ["Foo", `--plural=${n}`, "--partial", "--force"]),
  ["Foo", "--plural=UserAccesses", "--partial", "--force"],
  ["Foo", "--plural=SystemMenus", "--partial", "--force"],
  ["Foo", "--plural=SavedSignatures", "--partial", "--force"],
  ["SystemMenu", "--plural=Menus", "--partial", "--force"],
  ["Permission", "--partial", "--force"],
]) {
  const run = spawnSync(process.execPath, [removeScript, ...args], { encoding: "utf8" });
  check(`remove-module refuses ${args.join(" ")}`, run.status === 1 && run.stderr.includes("cannot be removed by this script"), true);
}

if (failures > 0) {
  console.error(`\n${failures} naming self-check failure(s).`);
  process.exit(1);
}
console.log("naming self-check: all assertions passed");
