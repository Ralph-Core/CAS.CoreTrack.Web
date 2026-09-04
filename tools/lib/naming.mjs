/**
 * Every name a generated module needs, derived from one PascalCase singular.
 * This is the single source of truth: no other script may derive a name itself,
 * so an irregular plural is fixed here once rather than in four places.
 */

/**
 * English pluralisation, good enough for entity names.
 * Covers the cases this template actually hits: Category -> Categories (y after
 * a consonant), Box -> Boxes (sibilant), Invoice -> Invoices (default).
 * Anything irregular takes the --plural override rather than a rule here.
 */
export function pluralize(word) {
  if (/[^aeiouAEIOU]y$/.test(word)) return `${word.slice(0, -1)}ies`;
  if (/(s|x|z|ch|sh)$/i.test(word)) return `${word}es`;
  return `${word}s`;
}

function lowerFirst(value) {
  return value.charAt(0).toLowerCase() + value.slice(1);
}

/** PascalCase -> snake_case: UnitPrice -> unit_price, Invoice -> invoice. */
export function toSnake(value) {
  return value
    .replace(/([a-z0-9])([A-Z])/g, "$1_$2")
    .replace(/([A-Z]+)([A-Z][a-z])/g, "$1_$2")
    .toLowerCase();
}

/**
 * @param {string} input PascalCase singular, e.g. "Invoice"
 * @param {string} [pluralOverride] PascalCase plural for irregulars, e.g. "People"
 */
export function deriveNames(input, pluralOverride) {
  if (!/^[A-Z][A-Za-z0-9]*$/.test(input)) {
    throw new Error(
      `Module name must be PascalCase with no spaces or punctuation. Got: "${input}"`,
    );
  }
  // Test for "was an override passed at all" (!== undefined), not for truthiness:
  // a truthy check lets a present-but-empty "--plural=" string skip validation
  // entirely and flow through to `pluralOverride ?? pluralize(Entity)` below,
  // where `??` only falls back on null/undefined and never on "". That silently
  // derives an empty Entities, and every downstream path collapses (folders
  // land in the parent directory, the route becomes "/", the ROUTES entry
  // renders as an invalid `  : "/",` with no key) with no thrown error at all.
  if (pluralOverride !== undefined && !/^[A-Z][A-Za-z0-9]*$/.test(pluralOverride)) {
    throw new Error(
      `--plural must be PascalCase with no spaces or punctuation, and cannot be ` +
        `empty or blank. Got: "${pluralOverride}"`,
    );
  }

  const Entity = input;
  const Entities = pluralOverride !== undefined ? pluralOverride : pluralize(Entity);

  if (Entities === Entity) {
    throw new Error(
      `Plural of "${Entity}" equals the singular. Pass --plural=<Plural> so the ` +
        `route, folder and controller do not collide with the entity.`,
    );
  }

  return Object.freeze({
    Entity,                                  // Invoice
    entity: lowerFirst(Entity),              // invoice
    Entities,                                // Invoices
    entities: lowerFirst(Entities),          // invoices
    entitiesSnake: toSnake(Entities),        // invoices
    entityUpperSnake: toSnake(Entity).toUpperCase(), // INVOICE
    route: `/${lowerFirst(Entities)}`,       // /invoices
    permissionPrefix: lowerFirst(Entity),    // invoice
  });
}
