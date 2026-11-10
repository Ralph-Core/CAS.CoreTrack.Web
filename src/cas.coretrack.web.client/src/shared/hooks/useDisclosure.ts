import { useCallback, useState } from "react";

export interface Disclosure<T> {
  isOpen: boolean;
  data: T | undefined;
  open: (data?: T) => void;
  close: () => void;
}

/** Open/close plus the row being edited — `open()` with no argument means "create". */
export function useDisclosure<T = undefined>(): Disclosure<T> {
  const [isOpen, setIsOpen] = useState(false);
  const [data, setData] = useState<T | undefined>(undefined);

  const open = useCallback((value?: T) => {
    setData(value);
    setIsOpen(true);
  }, []);

  const close = useCallback(() => {
    setIsOpen(false);
    // Keep `data` until the dialog's exit animation finishes, so fields do not blank out mid-close.
    setTimeout(() => setData(undefined), 150);
  }, []);

  return { isOpen, data, open, close };
}
