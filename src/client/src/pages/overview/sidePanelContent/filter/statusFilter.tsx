import { FC } from "react";
import { WorkflowStatus } from "@swissgeol/ui-core";
import { useCapitalizedTranslation } from "../../../../hooks/useCapitalizedTranslation.ts";
import { FilterKey } from "../../filterParsers.ts";
import { FilterAdaptiveSelect } from "./FilterAdaptiveSelect.tsx";
import { SearchData } from "./filterData/filterInterfaces.ts";

// No title: the filter section heading names it.
const workflowStatusItem: SearchData = { key: "workflow-status" };

interface StatusFilterProps {
  selectedWorkflowStatus?: string[];
  setFilterField: (key: FilterKey, value: string | string[] | number[] | boolean | null | undefined) => void;
  counts?: Record<string, number>;
}

export const StatusFilter: FC<StatusFilterProps> = ({ selectedWorkflowStatus, setFilterField, counts }) => {
  const ct = useCapitalizedTranslation();

  const workflowStatus = [
    WorkflowStatus.Draft,
    WorkflowStatus.InReview,
    WorkflowStatus.Reviewed,
    WorkflowStatus.Published,
  ];

  return (
    <FilterAdaptiveSelect<string>
      item={workflowStatusItem}
      options={workflowStatus.map(status => ({ key: status, label: ct(`statuses.${status}`) }))}
      filterValue={selectedWorkflowStatus}
      onUpdate={value => setFilterField("workflowStatus", value ?? null)}
      counts={counts}
    />
  );
};
