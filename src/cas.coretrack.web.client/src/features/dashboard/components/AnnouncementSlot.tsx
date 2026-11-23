/**
 * Reserved place for the announcements carousel. Plan 14 fills it; until then it renders
 * nothing visible but keeps its position in the layout.
 */
export function AnnouncementSlot() {
  return <section aria-label="Announcements" data-slot="announcements" className="empty:hidden" />;
}
