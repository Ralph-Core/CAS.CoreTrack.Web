import { defaultImageMessages, type RichTextImageMessages, type RichTextLimits } from "@shared/coretrack/lib/richText";

/** The widest image the editor inserts; the server allows up to `maxImageWidth`. */
export const SHRINK_MAX_WIDTH = 1600;
/** JPEG quality for the second try, when the PNG is over `maxImageBytes`. */
export const SHRINK_JPEG_QUALITY = 0.85;

const ACCEPTED_TYPES = ["image/png", "image/jpeg"];

/**
 * The size an image of `width` x `height` is drawn at: at most SHRINK_MAX_WIDTH (and the limit's width)
 * wide and the limit's height tall, aspect ratio kept, never enlarged, at least 1 x 1.
 *
 * @example
 * shrinkSize(3200, 1800, limits) // → { width: 1600, height: 900 }
 * shrinkSize(800, 9000, limits)  // → { width: 356, height: 4000 }
 */
export function shrinkSize(width: number, height: number, limits: RichTextLimits): { width: number; height: number } {
  const scale = Math.min(1, SHRINK_MAX_WIDTH / width, limits.maxImageWidth / width, limits.maxImageHeight / height);
  return {
    width: Math.min(limits.maxImageWidth, SHRINK_MAX_WIDTH, Math.max(1, Math.round(width * scale))),
    height: Math.min(limits.maxImageHeight, Math.max(1, Math.round(height * scale))),
  };
}

function toBlob(canvas: HTMLCanvasElement, type: string, quality?: number): Promise<Blob | null> {
  return new Promise((resolve) => canvas.toBlob(resolve, type, quality));
}

function toDataUrl(blob: Blob): Promise<string> {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => resolve(String(reader.result));
    reader.onerror = () => reject(reader.error ?? new Error("The image could not be read."));
    reader.readAsDataURL(blob);
  });
}

/**
 * Prepares a pasted, dropped or picked image for the editor (BR-SCR-007). Accepts `image/png` and
 * `image/jpeg` only; scales down to at most 1,600 px wide and the limit's height, keeping the aspect
 * ratio; encodes PNG, then JPEG at quality 0.85 when the PNG is over `maxImageBytes`. Still too large,
 * or unreadable: an error from `messages` (the module's server wording, or the neutral defaults built
 * from `limits`), and nothing to insert. Browser only.
 */
export async function shrinkImage(
  file: File,
  limits: RichTextLimits,
  messages: RichTextImageMessages = defaultImageMessages(limits),
): Promise<{ dataUrl: string } | { error: string }> {
  if (!ACCEPTED_TYPES.includes(file.type)) return { error: messages.badImage };

  let bitmap: ImageBitmap;
  try {
    bitmap = await createImageBitmap(file);
  } catch {
    return { error: messages.badImage };
  }

  try {
    const size = shrinkSize(bitmap.width, bitmap.height, limits);
    const canvas = document.createElement("canvas");
    canvas.width = size.width;
    canvas.height = size.height;
    const ctx = canvas.getContext("2d");
    if (!ctx) return { error: messages.badImage };
    ctx.imageSmoothingQuality = "high";
    ctx.drawImage(bitmap, 0, 0, size.width, size.height);

    let blob = await toBlob(canvas, "image/png");
    if (!blob || blob.size > limits.maxImageBytes) {
      // JPEG has no transparency: paint white under the picture instead of black.
      ctx.globalCompositeOperation = "destination-over";
      ctx.fillStyle = "#ffffff";
      ctx.fillRect(0, 0, size.width, size.height);
      blob = await toBlob(canvas, "image/jpeg", SHRINK_JPEG_QUALITY);
    }
    // A browser that cannot encode the type falls back to PNG; anything else is not insertable.
    if (!blob || !ACCEPTED_TYPES.includes(blob.type)) return { error: messages.badImage };
    if (blob.size > limits.maxImageBytes) return { error: messages.imageTooLarge };
    return { dataUrl: await toDataUrl(blob) };
  } catch {
    return { error: messages.badImage };
  } finally {
    bitmap.close();
  }
}
