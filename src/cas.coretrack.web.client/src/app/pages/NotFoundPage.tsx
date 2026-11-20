import { Link } from "react-router-dom";
import { IconArrowLeft, IconFileOff } from "@tabler/icons-react";
import { ROUTES } from "@app/routes/routes.config";
import { Button } from "@shared/components/ui/button";
import { StatusScreen } from "@shared/components/common/StatusScreen";

/** `embedded` renders it inside the app shell (record routes); the default is full-screen. */
export default function NotFoundPage({ embedded = false }: { embedded?: boolean }) {
  return (
    <StatusScreen
      embedded={embedded}
      code="404"
      icon={<IconFileOff />}
      title="Page not found"
      description="The page you are looking for does not exist, or it may have been moved or renamed."
      action={
        <Button asChild>
          <Link to={ROUTES.dashboard}>
            <IconArrowLeft />
            Back to dashboard
          </Link>
        </Button>
      }
    />
  );
}
