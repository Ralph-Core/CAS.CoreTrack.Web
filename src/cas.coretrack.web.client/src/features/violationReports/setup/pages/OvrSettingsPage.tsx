import type { ReactNode } from "react";
import { useSearchParams } from "react-router-dom";
import { PageHeader } from "@shared/components/common/PageHeader";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@shared/components/ui/tabs";
import { ItemsTab } from "@features/violationReports/setup/components/ItemsTab";
import { LevelMapTab } from "@features/violationReports/setup/components/LevelMapTab";
import { SanctionMapTab } from "@features/violationReports/setup/components/SanctionMapTab";
import { SimpleListTab } from "@features/violationReports/setup/components/SimpleListTab";
import { SETUP_TABS, type SetupTab, tabFrom } from "@features/violationReports/setup/lib/tabs";

/**
 * Violation report setup (Administrator only, BR-OVR-006): the lists a report is filed from and the two maps that decide
 * which levels, policy violations and sanctions it offers. Guarded by `ovrsettings.view`; the server also requires a real
 * Administrator and its 409 text shows in each tab. Changes apply to new reports; saved reports keep what they have.
 */
export default function OvrSettingsPage() {
  const [params, setParams] = useSearchParams();
  const tab = tabFrom(params.get("tab"));
  const content: Record<SetupTab, ReactNode> = {
    "violation-types": <SimpleListTab kind="violation-types" />,
    "offense-levels": <SimpleListTab kind="offense-levels" />,
    items: <ItemsTab />,
    "sanction-types": <SimpleListTab kind="sanction-types" />,
    "level-map": <LevelMapTab />,
    "sanction-map": <SanctionMapTab />,
  };
  return (
    <div className="min-w-0">
      <PageHeader title="Violation Report Setup" description="Maintain the violations, offense levels, policy violations and sanctions used on violation reports." />
      <Tabs value={tab} onValueChange={(value) => setParams({ tab: value }, { replace: true })}>
        <div className="max-w-full overflow-x-auto pb-1">
          <TabsList className="w-max">
            {SETUP_TABS.map((t) => <TabsTrigger key={t.key} value={t.key}>{t.label}</TabsTrigger>)}
          </TabsList>
        </div>
        {SETUP_TABS.map((t) => <TabsContent key={t.key} value={t.key} className="pt-2">{content[t.key]}</TabsContent>)}
      </Tabs>
    </div>
  );
}
