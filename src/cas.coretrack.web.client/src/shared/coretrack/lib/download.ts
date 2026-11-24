/**
 * Saves a Blob as a file through a temporary object URL. Browser only. Downloads that need the
 * token or the Admin preview header fetch the Blob with `requestBlob` first (never a URL with a
 * token in it), then hand it here.
 */
export function saveBlob(blob: Blob, fileName: string): void {
  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");
  link.href = url;
  link.download = fileName;
  link.rel = "noopener";
  document.body.appendChild(link);
  link.click();
  link.remove();
  // Give the browser a moment to start the download before the URL goes away.
  window.setTimeout(() => URL.revokeObjectURL(url), 1000);
}
