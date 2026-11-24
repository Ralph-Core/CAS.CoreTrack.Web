import { isPngDataUrl } from "@shared/coretrack/lib/recordView";
import {
  SIGNATURE_MAX_HEIGHT, SIGNATURE_MAX_LENGTH, SIGNATURE_MAX_SCALE, SIGNATURE_MAX_WIDTH, canvasSize, fitScale,
} from "@shared/coretrack/lib/signatureLimits";

export { SIGNATURE_MAX_HEIGHT, SIGNATURE_MAX_LENGTH, SIGNATURE_MAX_WIDTH };

/**
 * D5 signature images: a PNG data URL, the old portal's format, at most SIGNATURE_MAX_LENGTH
 * characters and SIGNATURE_MAX_WIDTH x SIGNATURE_MAX_HEIGHT pixels (SEC H1; the limits live in
 * signatureLimits.ts). MUST MATCH `src/CAS.CoreTrack.Application/Common/Records/SignatureImage.cs`
 * (prefix, limits, messages). The server validates every signature again.
 */
export const PNG_DATA_URL_PREFIX = "data:image/png;base64,";

export const SIGNATURE_MESSAGES = {
  empty: "Draw your signature first.",
  unreadable: "The signature could not be read. Clear it and sign again.",
  tooLarge: "The signature is too large. Clear it and sign again.",
} as const;

/**
 * Null when the data URL's shape and length are acceptable, otherwise the server's message for it.
 * The PNG header and pixel size are checked by the server only; strokesToPngDataUrl always
 * produces an image that passes them.
 *
 * @example
 * signatureProblem("")                           // → "Draw your signature first."
 * signatureProblem("data:image/jpeg;base64,AA")  // → "The signature could not be read. …"
 * signatureProblem("data:image/png;base64,AAAA") // → null
 */
export function signatureProblem(value: string | null | undefined): string | null {
  if (!value || !value.trim()) return SIGNATURE_MESSAGES.empty;
  if (!isPngDataUrl(value)) return SIGNATURE_MESSAGES.unreadable;
  if (value.length > SIGNATURE_MAX_LENGTH) return SIGNATURE_MESSAGES.tooLarge;
  return null;
}

/** Pen width in CSS pixels, on screen and in the exported image. */
export const SIGNATURE_LINE_WIDTH = 2.25;

/**
 * The canvas's 2D context drawing in CSS pixels at device resolution, with the on-screen ink
 * (the canvas's CSS `color`, i.e. the theme's foreground). Browser only.
 */
export function inkContext(canvas: HTMLCanvasElement | null): CanvasRenderingContext2D | null {
  const ctx = canvas?.getContext("2d");
  if (!canvas || !ctx) return null;
  const dpr = window.devicePixelRatio || 1;
  ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  ctx.strokeStyle = ctx.fillStyle = getComputedStyle(canvas).color;
  ctx.lineWidth = SIGNATURE_LINE_WIDTH;
  ctx.lineCap = "round";
  ctx.lineJoin = "round";
  return ctx;
}

/** A point in CSS pixels. A stroke is the points of one pointer-down to pointer-up. */
export type StrokePoint = { x: number; y: number };
export type Stroke = readonly StrokePoint[];

export function midpoint(a: StrokePoint, b: StrokePoint): StrokePoint {
  return { x: (a.x + b.x) / 2, y: (a.y + b.y) / 2 };
}

/** A dot for a stroke that never moved. */
export function traceDot(ctx: CanvasRenderingContext2D, point: StrokePoint): void {
  ctx.beginPath();
  ctx.arc(point.x, point.y, ctx.lineWidth / 2, 0, Math.PI * 2);
  ctx.fill();
}

/**
 * Traces strokes as smooth curves: a line to the first midpoint, quadratic segments
 * between midpoints (each point is the control), and a line to the last point. A
 * single-point stroke becomes a dot. SignHerePad draws the same path live, segment by
 * segment. The caller sets colour, width and transform.
 */
export function traceStrokes(ctx: CanvasRenderingContext2D, strokes: readonly Stroke[]): void {
  for (const stroke of strokes) {
    if (stroke.length === 0) continue;
    if (stroke.length === 1) {
      traceDot(ctx, stroke[0]);
      continue;
    }
    ctx.beginPath();
    ctx.moveTo(stroke[0].x, stroke[0].y);
    const first = midpoint(stroke[0], stroke[1]);
    ctx.lineTo(first.x, first.y);
    for (let i = 1; i < stroke.length - 1; i += 1) {
      const mid = midpoint(stroke[i], stroke[i + 1]);
      ctx.quadraticCurveTo(stroke[i].x, stroke[i].y, mid.x, mid.y);
    }
    const last = stroke[stroke.length - 1];
    ctx.lineTo(last.x, last.y);
    ctx.stroke();
  }
}

/** Live drawing: the segment that the newest point completes (same path as traceStrokes). */
export function traceLatestSegment(ctx: CanvasRenderingContext2D, points: Stroke): void {
  const n = points.length;
  if (n < 2) return;
  ctx.beginPath();
  if (n === 2) {
    const mid = midpoint(points[0], points[1]);
    ctx.moveTo(points[0].x, points[0].y);
    ctx.lineTo(mid.x, mid.y);
  } else {
    const from = midpoint(points[n - 3], points[n - 2]);
    const to = midpoint(points[n - 2], points[n - 1]);
    ctx.moveTo(from.x, from.y);
    ctx.quadraticCurveTo(points[n - 2].x, points[n - 2].y, to.x, to.y);
  }
  ctx.stroke();
}

/** Live drawing: the final line from the last midpoint to the last point, on pointer-up. */
export function traceStrokeEnd(ctx: CanvasRenderingContext2D, points: Stroke): void {
  const n = points.length;
  if (n < 2) return;
  const from = midpoint(points[n - 2], points[n - 1]);
  ctx.beginPath();
  ctx.moveTo(from.x, from.y);
  ctx.lineTo(points[n - 1].x, points[n - 1].y);
  ctx.stroke();
}

/** Export ink: near-black on transparent, as the old portal; SignaturesPanel inverts it in dark mode. */
const EXPORT_INK = "#111111";
const PADDING = 8;

/**
 * The strokes as a TRANSPARENT-background PNG data URL, cropped to the ink plus a margin, that the
 * server always accepts (SEC H1). Strokes are in CSS pixels, so the screen's devicePixelRatio does
 * not change the export. It starts at `scale` pixels per CSS pixel (at most 2), lowered so the
 * image fits SIGNATURE_MAX_WIDTH x SIGNATURE_MAX_HEIGHT with its aspect ratio kept (wide ink, or a
 * stroke that left the pad under pointer capture, just gets a smaller scale). It then steps down
 * by 3/4 until the data URL fits SIGNATURE_MAX_LENGTH; a tiny image always fits, so ink is never
 * refused. Null only when there is no ink or no 2D canvas.
 */
export function strokesToPngDataUrl(
  strokes: readonly Stroke[],
  lineWidth: number,
  scale = SIGNATURE_MAX_SCALE,
): string | null {
  const points = strokes.flat();
  if (points.length === 0) return null;
  const xs = points.map((p) => p.x);
  const ys = points.map((p) => p.y);
  const minX = Math.min(...xs) - PADDING;
  const minY = Math.min(...ys) - PADDING;
  const width = Math.max(...xs) - minX + PADDING;
  const height = Math.max(...ys) - minY + PADDING;

  for (let s = fitScale(width, height, scale); ; s *= 0.75) {
    const size = canvasSize(width, height, s);
    const canvas = document.createElement("canvas");
    canvas.width = size.width;
    canvas.height = size.height;
    const ctx = canvas.getContext("2d");
    if (!ctx) return null;
    ctx.setTransform(s, 0, 0, s, -minX * s, -minY * s);
    ctx.strokeStyle = EXPORT_INK;
    ctx.fillStyle = EXPORT_INK;
    ctx.lineWidth = lineWidth;
    ctx.lineCap = "round";
    ctx.lineJoin = "round";
    traceStrokes(ctx, strokes);
    const dataUrl = canvas.toDataURL("image/png");
    if (dataUrl.length <= SIGNATURE_MAX_LENGTH) return dataUrl;
    // Unreachable in practice (a 1 x 1 PNG is ~100 characters); stops the loop if a browser misbehaves.
    if (size.width === 1 && size.height === 1) return null;
  }
}
