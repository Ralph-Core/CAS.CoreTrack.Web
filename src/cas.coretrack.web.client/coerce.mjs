// Mirrors CheckboxField: value in (`?? false`) and out (`=== true`).
const valueIn  = (v) => v ?? false;
const valueOut = (c) => c === true;

const cases = [
  ["null (nullable schema: isParent)", null,            false],
  ["undefined (field not in reset)",   undefined,       false],
  ["true (isActive on edit)",          true,            true ],
  ["false",                            false,           false],
];
let ok = true;
for (const [name, input, expected] of cases) {
  const got = valueIn(input);
  const pass = got === expected;
  ok &&= pass;
  console.log(`${pass ? "PASS" : "FAIL"}  in   ${name.padEnd(34)} -> ${got}`);
  if (got !== expected) console.log(`      expected ${expected}`);
}
for (const [name, input, expected] of [
  ["indeterminate must not leak", "indeterminate", false],
  ["true",                        true,            true ],
  ["false",                       false,           false],
]) {
  const got = valueOut(input);
  const pass = got === expected && typeof got === "boolean";
  ok &&= pass;
  console.log(`${pass ? "PASS" : "FAIL"}  out  ${name.padEnd(34)} -> ${got} (${typeof got})`);
}
console.log(ok ? "\nAll coercion cases pass." : "\nFAILURES present.");
process.exit(ok ? 0 : 1);
