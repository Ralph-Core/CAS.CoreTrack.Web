/**
 * Fixtures for the dev-only component showcase. Never imported outside `app/pages/dev`.
 */
import { PNG_DATA_URL_PREFIX, SIGNATURE_MAX_LENGTH } from "@shared/coretrack/lib/signatureImage";

export const delay = (ms: number) => new Promise((resolve) => setTimeout(resolve, ms));

/** A cursive-looking PNG signature, drawn on a transparent canvas like a real one. */
export function demoSignature(name: string): string {
  const canvas = document.createElement("canvas");
  canvas.width = 360;
  canvas.height = 96;
  const ctx = canvas.getContext("2d");
  if (!ctx) return "";
  ctx.fillStyle = "#111111";
  ctx.font = "italic 44px 'Brush Script MT', 'Segoe Script', cursive";
  ctx.textBaseline = "middle";
  ctx.fillText(name, 12, 50);
  return canvas.toDataURL("image/png");
}

/** Not a PNG data URL: SignaturesPanel must refuse to put this in an <img>. */
export const UNSAFE_SIGNATURE = "data:image/svg+xml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciLz4=";

/** One line describing a signature data URL, for the walk-through. */
export function describeDataUrl(value: string | null): string {
  if (!value) return "No signature (null)";
  const prefix = value.startsWith(PNG_DATA_URL_PREFIX) ? "PNG data URL prefix OK" : "WRONG PREFIX";
  const size = `${value.length.toLocaleString("en-US")} characters (limit ${SIGNATURE_MAX_LENGTH.toLocaleString("en-US")})`;
  return `${prefix} · ${size}`;
}

/** Alpha (0–255) of the image's top-left pixel: 0 proves the background is transparent. */
export function cornerAlpha(dataUrl: string): Promise<number> {
  return new Promise((resolve, reject) => {
    const image = new Image();
    image.onload = () => {
      const canvas = document.createElement("canvas");
      canvas.width = image.width;
      canvas.height = image.height;
      const ctx = canvas.getContext("2d");
      if (!ctx) return reject(new Error("No 2D context"));
      ctx.drawImage(image, 0, 0);
      resolve(ctx.getImageData(0, 0, 1, 1).data[3]);
    };
    image.onerror = () => reject(new Error("Unreadable image"));
    image.src = dataUrl;
  });
}

export interface DemoRow {
  id: number;
  employee: string;
  status: "Pending" | "Completed";
}

export const DEMO_ROWS: readonly DemoRow[] = [
  { id: 31, employee: "Juan Dela Cruz", status: "Pending" },
  { id: 32, employee: "Ana Peña", status: "Completed" },
  { id: 33, employee: "Maria Santos", status: "Pending" },
];

/** Rows that break naive CSV writers: commas, quotes, newlines, formulas, accents, nulls. */
export const CSV_ROWS = [
  { name: "Dela Cruz, Juan", note: 'Said "hi" twice', score: 4.5, when: new Date("2026-11-20T01:15:00Z") },
  { name: "Peña, Ana", note: "=HYPERLINK(\"http://evil\")", score: -1, when: null },
  { name: "  =1+1", note: "line 1\nline 2", score: 0, when: undefined },
  { name: "@SUM(A1)", note: "-5 days", score: 3, when: new Date("2026-01-01T00:00:00Z") },
];

export const CHECK_OPTIONS = [
  { value: "late", label: "Late arrivals", description: "Three or more this period" },
  { value: "absent", label: "Unplanned absence" },
  { value: "breaks", label: "Extended breaks" },
  { value: "quality", label: "Quality score below target" },
  { value: "locked", label: "Already escalated", disabled: true },
  { value: "others", label: "Others" },
];
