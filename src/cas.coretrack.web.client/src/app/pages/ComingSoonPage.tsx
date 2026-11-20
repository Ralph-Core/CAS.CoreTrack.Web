import { PageHeader } from "@shared/components/common/PageHeader";

interface ComingSoonPageProps {
  title: string;
  description: string;
}

/**
 * Holds a route inside the shell until its module plan lands (Dashboard: Plan 01;
 * Executive view: Plan 13). Ungated on purpose: it shows nothing but this text, and
 * "/" must always render inside the shell, so a user (or an Admin in a preview) who
 * lacks a page's permission is never stranded outside the profile menu.
 */
export default function ComingSoonPage({ title, description }: ComingSoonPageProps) {
  return <PageHeader title={title} description={description} />;
}
