import { useEffect, useId, useRef, useState, type PointerEvent, type ReactNode } from "react";
import { IconEraser } from "@tabler/icons-react";
import { Button } from "@shared/components/ui/button";
import { cn } from "@shared/lib/cn";
import {
  SIGNATURE_LINE_WIDTH, SIGNATURE_MESSAGES, inkContext, strokesToPngDataUrl, traceDot, traceLatestSegment, traceStrokeEnd, traceStrokes,
  type StrokePoint,
} from "@shared/coretrack/lib/signatureImage";

export interface SignHerePadProps {
  /**
   * Called after every stroke with the D5 PNG data URL (transparent background, within the server's
   * length and pixel-size caps, see signatureLimits.ts), and with `null` when the pad is cleared or
   * holds no ink.
   */
  onChange: (dataUrl: string | null) => void;
  /** Visible label above the pad. Default "Sign Here". */
  label?: string;
  /** Text under the pad. Default: drawing needs a mouse, finger or pen. */
  hint?: ReactNode;
  disabled?: boolean;
  /** Inline error, e.g. "Draw your signature first." from the form. */
  error?: string;
  /** Pad height in CSS pixels. Default 160. */
  height?: number;
  className?: string;
}


/**
 * The dashed "Sign Here" pad. Draws with mouse, touch or pen (pointer events, DPR-scaled,
 * smooth curves) and hands back a PNG data URL. Uncontrolled: remount it (`key`) to reset.
 * Keyboards cannot draw, so the hint says so; SignatureDialog offers Saved as the alternative.
 */
export function SignHerePad({
  onChange, label = "Sign Here", hint, disabled = false, error, height = 160, className,
}: SignHerePadProps) {
  const baseId = useId();
  const boxRef = useRef<HTMLDivElement>(null);
  const canvasRef = useRef<HTMLCanvasElement>(null);
  const strokes = useRef<StrokePoint[][]>([]);
  const current = useRef<StrokePoint[] | null>(null);
  const [hasInk, setHasInk] = useState(false);
  const [problem, setProblem] = useState<string | null>(null);

  // Size the backing store to the box at device resolution and redraw; again on resize or theme change.
  useEffect(() => {
    const box = boxRef.current;
    const canvas = canvasRef.current;
    if (!box || !canvas) return;
    const redraw = () => {
      const dpr = window.devicePixelRatio || 1;
      canvas.width = Math.round(box.clientWidth * dpr);
      canvas.height = Math.round(box.clientHeight * dpr);
      const ctx = inkContext(canvas);
      if (ctx) traceStrokes(ctx, strokes.current);
    };
    redraw();
    const resize = new ResizeObserver(redraw);
    resize.observe(box);
    const theme = new MutationObserver(redraw);
    theme.observe(document.documentElement, { attributes: true, attributeFilter: ["class"] });
    return () => {
      resize.disconnect();
      theme.disconnect();
    };
  }, []);

  function pointOf(event: PointerEvent<HTMLCanvasElement> | globalThis.PointerEvent): StrokePoint {
    const rect = canvasRef.current!.getBoundingClientRect();
    return { x: event.clientX - rect.left, y: event.clientY - rect.top };
  }

  function start(event: PointerEvent<HTMLCanvasElement>) {
    if (disabled || (event.pointerType === "mouse" && event.button !== 0)) return;
    event.preventDefault();
    event.currentTarget.setPointerCapture(event.pointerId);
    const point = pointOf(event);
    current.current = [point];
    strokes.current.push(current.current);
    const ctx = inkContext(canvasRef.current);
    if (ctx) traceDot(ctx, point);
  }

  function move(event: PointerEvent<HTMLCanvasElement>) {
    const points = current.current;
    const ctx = points ? inkContext(canvasRef.current) : null;
    if (!points || !ctx) return;
    const events = event.nativeEvent.getCoalescedEvents?.() ?? [];
    for (const e of events.length > 0 ? events : [event.nativeEvent]) {
      points.push(pointOf(e));
      traceLatestSegment(ctx, points);
    }
  }

  function end() {
    const points = current.current;
    if (!points) return;
    current.current = null;
    const ctx = inkContext(canvasRef.current);
    if (ctx) traceStrokeEnd(ctx, points);
    const dataUrl = strokesToPngDataUrl(strokes.current, SIGNATURE_LINE_WIDTH);
    setHasInk(true);
    setProblem(dataUrl ? null : SIGNATURE_MESSAGES.tooLarge);
    onChange(dataUrl);
  }

  function clear() {
    strokes.current = [];
    current.current = null;
    const canvas = canvasRef.current;
    canvas?.getContext("2d")?.clearRect(0, 0, canvas.width, canvas.height);
    setHasInk(false);
    setProblem(null);
    onChange(null);
  }

  const message = problem ?? error;
  return (
    <div className={cn("space-y-1.5", className)}>
      <p className="text-sm font-medium">{label}</p>
      <div
        ref={boxRef}
        style={{ height }}
        className={cn(
          "relative overflow-hidden rounded-lg border-2 border-dashed bg-background",
          message ? "border-destructive/60" : "border-border",
          disabled && "opacity-60",
        )}
      >
        {!hasInk ? (
          <span aria-hidden className="pointer-events-none absolute inset-0 flex items-center justify-center text-sm text-muted-foreground">
            {disabled ? "Signing is not available" : "Sign here"}
          </span>
        ) : null}
        <canvas
          ref={canvasRef}
          role="img"
          aria-describedby={`${baseId}-hint${message ? ` ${baseId}-error` : ""}`}
          aria-roledescription="signature pad"
          aria-label={hasInk ? `${label}: signature drawn` : `${label}: empty`}
          className={cn("absolute inset-0 size-full touch-none text-foreground", disabled ? "cursor-not-allowed" : "cursor-crosshair")}
          onPointerDown={start}
          onPointerMove={move}
          onPointerUp={end}
          onPointerCancel={end}
        />
      </div>
      <div className="flex items-start justify-between gap-3">
        <p id={`${baseId}-hint`} className="text-xs text-muted-foreground">
          {hint ?? "Draw with a mouse, finger or pen. Drawing is not possible with a keyboard."}
        </p>
        <Button type="button" variant="ghost" size="sm" onClick={clear} disabled={disabled || !hasInk}>
          <IconEraser aria-hidden />
          Clear
        </Button>
      </div>
      {message ? <p id={`${baseId}-error`} role="alert" className="text-sm text-destructive">{message}</p> : null}
    </div>
  );
}
