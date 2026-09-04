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
]) {
  try {
    fn();
    console.error(`FAIL ${label}: expected a throw`);
    failures += 1;
  } catch {
    /* expected */
  }
}

if (failures > 0) {
  console.error(`\n${failures} naming self-check failure(s).`);
  process.exit(1);
}
console.log("naming self-check: all assertions passed");
