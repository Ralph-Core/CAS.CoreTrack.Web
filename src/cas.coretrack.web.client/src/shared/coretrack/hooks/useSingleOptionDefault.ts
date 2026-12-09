import { useEffect, useRef } from "react";
import type { DropDownDto } from "@shared/types/api.types";

/**
 * Selects the only option of a picker (ISS-001: a Team Lead with one roster team, a Department Lead with one
 * department). When `options` has exactly one item and `current` is not its id, `select` is called with that id.
 *
 * Fires once per distinct list (keyed by the sole option's id): after the user changes the value to something else
 * it does not fight them, and a different single option (another department's one team) defaults again. `current`
 * is read through a ref, so a saved value loaded into the form is judged at the moment the list arrives, and
 * changing `select`'s identity (it is usually a fresh closure each render) never re-fires the effect.
 */
export function useSingleOptionDefault(
  options: DropDownDto[] | undefined,
  current: number | null | undefined,
  select: (id: number) => void,
): void {
  const currentRef = useRef(current);
  const selectRef = useRef(select);
  const applied = useRef<number | null>(null);
  useEffect(() => {
    currentRef.current = current;
    selectRef.current = select;
  });

  const only = options?.length === 1 ? options[0].id : null;
  useEffect(() => {
    if (only === null) {
      applied.current = null;
      return;
    }
    if (applied.current === only) return;
    applied.current = only;
    if (currentRef.current !== only) selectRef.current(only);
  }, [only]);
}
