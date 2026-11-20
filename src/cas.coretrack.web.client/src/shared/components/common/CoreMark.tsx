/**
 * The CORE spiral mark, extracted from the official trademark SVG
 * ("One CoreDev IT (CORE) Registered trademark logo.svg") - the two red
 * paths, cropped to the spiral via viewBox. Brand red is #E82629.
 *
 * Inline rather than an <img> so it inherits currentColor: brand red in the
 * sidebar, legible on dark, with no second asset and no white raster box.
 * public/core-icon.svg is the same artwork for anything that needs a URL.
 *
 * `decorative` hides it from assistive tech, for when a visible wordmark next
 * to it already names the product (the CoreTrack lockup); otherwise it is an
 * image labelled "CORE".
 */
export function CoreMark({
  className,
  decorative = false,
}: {
  className?: string;
  decorative?: boolean;
}) {
  return (
    <svg
      viewBox="41.1 0.05 59.01 59.05"
      className={className}
      fill="currentColor"
      {...(decorative
        ? { "aria-hidden": true, focusable: false }
        : { role: "img", "aria-label": "CORE" })}
    >
      <path d="M55.2,4.4c7-4.3,15.8-5.5,23.6-3.2c7.1,2,13.3,6.8,17.1,13.1c2.9,4.8,4.4,10.5,4.2,16.1 C100,34.7,99,39.1,97,42.9c-3.2,6.3-8.7,11.4-15.2,14c-3.3,1.4-6.8,1.9-10.4,2.1c-1.5,0.2-2.9-0.1-4.4,0.1 c0.4-0.1,1.2-0.2,1.6-0.2l-1.4-0.2c2.3,0.4,4.6,0,6.8-0.5c7.3-1.7,13.6-6.7,17-13.4c3.3-6.4,3.6-14.3,0.9-21 c-0.6-1.6-1.4-3-2.3-4.5c1.9,3.8,2.9,8.1,2.4,12.3c-0.6,6.6-4.5,12.8-10.2,16.2c-3.3,2.1-7.2,3.1-11.1,3.1 c-4.5,0-9.1-1.5-12.7-4.2c-5.2-3.8-8.6-10.1-8.7-16.6c-0.1-3.8,0.8-7.7,2.7-11.1c2.1-3.8,5.5-7,9.4-8.9c2.3-1.1,4.9-2,7.5-1.9 c-6,0.5-11.5,4.4-14.3,9.7c-2,3.8-2.7,8.4-1.7,12.6c1.1,5,4.3,9.5,8.8,12.1c-2.5-1.8-4.6-4.3-5.7-7.2c-1.4-3.5-1.5-7.4-0.3-10.9 c1.2-3.7,3.8-6.9,7.2-8.9c2.7-1.6,5.9-2.3,9-2.1c3.7,0.2,7.4,1.8,10.1,4.5c2.7,2.6,4.5,6.3,4.8,10.1c0.3,3.7-0.7,7.5-2.9,10.6 C82.1,41,79.9,43,77.3,44c1.9-0.5,3.6-1.7,5.2-2.9c3-2.4,5.2-5.7,6.3-9.4c1-3.4,1-7.2-0.1-10.6c-1.1-3.6-3.4-6.9-6.4-9.2 c-6.8-4.5-15.8-5.4-23.3-2.4c-6.2,2.4-11.4,7.4-14,13.5c-2.1,4.7-2.7,10.1-1.7,15.2c0.4,2.3,1.3,4.5,2.3,6.7 C41.1,38,40,29.3,42.2,21.5C44.2,14.4,48.9,8.2,55.2,4.4z M69.9,18.2c-4.5,0.2-8.8,2.7-11.1,6.6c-1.6,2.7-2.3,6-1.8,9.1 c0.5,3.6,2.6,7,5.6,9.1c2.1,1.6,4.9,2.1,7.5,2.3c1.8,0,3.7,0,5.4-0.7c3.4-1.3,6.2-4.1,7.6-7.5c1.1-2.5,1.3-5.4,0.7-8.1 c-0.7-3.2-2.5-6.1-5.1-8C76.2,19,73,18.1,69.9,18.2z" />
      <path d="M68.9,21c1.7-0.3,3.5-0.2,5.1,0.5c2.7,1.1,4.7,3.7,5.2,6.7c0.7,3.9-1.7,8.1-5.4,9.4c-2.4,1-5.3,0.7-7.5-0.6 c-2.4-1.4-4-3.9-4.3-6.6c-0.2-2.1,0.4-4.3,1.6-6C64.9,22.7,66.8,21.4,68.9,21z" />
    </svg>
  );
}
