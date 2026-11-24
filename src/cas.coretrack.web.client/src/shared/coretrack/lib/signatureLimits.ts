/**
 * D5 / SEC H1 signature limits, the client's ONE copy. MUST MATCH
 * `src/CAS.CoreTrack.Application/Common/Records/SignatureImage.cs` (`MaxLength`, `MaxWidth`,
 * `MaxHeight`); the server refuses anything larger. No imports, so the sizing maths can be checked
 * with plain Node.
 */
export const SIGNATURE_MAX_LENGTH = 500_000;
export const SIGNATURE_MAX_WIDTH = 2000;
export const SIGNATURE_MAX_HEIGHT = 1000;

/** The export's preferred resolution: device pixels per CSS pixel, at most this. */
export const SIGNATURE_MAX_SCALE = 2;

/**
 * The first export scale for ink `width` x `height` CSS pixels: `preferred` (at most
 * SIGNATURE_MAX_SCALE), lowered so the image fits SIGNATURE_MAX_WIDTH x SIGNATURE_MAX_HEIGHT with the
 * aspect ratio kept. Never refuses ink: wide ink just gets a smaller scale.
 *
 * @example
 * fitScale(480, 176)  // → 2       (960 x 352)
 * fitScale(1016, 176) // → 1.968…  (2000 x 347)
 */
export function fitScale(width: number, height: number, preferred: number = SIGNATURE_MAX_SCALE): number {
  return Math.min(preferred, SIGNATURE_MAX_SCALE, SIGNATURE_MAX_WIDTH / width, SIGNATURE_MAX_HEIGHT / height);
}

/**
 * The canvas size for ink `width` x `height` CSS pixels at scale `s`: rounded up, at least 1 x 1,
 * and never over the caps (rounding cannot push 2000.0000001 to 2001).
 */
export function canvasSize(width: number, height: number, s: number): { width: number; height: number } {
  return {
    width: Math.min(SIGNATURE_MAX_WIDTH, Math.max(1, Math.ceil(width * s))),
    height: Math.min(SIGNATURE_MAX_HEIGHT, Math.max(1, Math.ceil(height * s))),
  };
}
