import { useTranslation } from "react-i18next";
import { Box } from "@mui/material";
import { useWorkgroups } from "../../../../api/workgroup.ts";
import { CodelistLabelStyle, useCodelistLabel, useCodelists } from "../../../../components/codelist.ts";
import { useBoreholeUrlParams } from "../../useBoreholeUrlParams.ts";
import { FilterChip } from "./FilterChip.tsx";
import { buildFilterChipDescriptors } from "./filterChipDescriptors.ts";

const FilterChips = () => {
  const { t } = useTranslation();
  const { setFilterField, clearFilterField, activeFilters } = useBoreholeUrlParams();
  const { data: codelists } = useCodelists();
  const getCodelistLabel = useCodelistLabel(CodelistLabelStyle.TextOnly);
  const { data: workgroups } = useWorkgroups();

  const descriptors = buildFilterChipDescriptors({
    activeFilters,
    codelists: codelists ?? [],
    getCodelistLabel,
    workgroups: workgroups ?? [],
    t,
    setField: setFilterField,
    clearField: clearFilterField,
  });

  const hasAnyChip = descriptors.length > 0;

  return (
    <Box sx={{ marginBottom: hasAnyChip ? "14px" : undefined }}>
      {descriptors.map(descriptor => (
        <FilterChip key={descriptor.id} descriptor={descriptor} />
      ))}
    </Box>
  );
};

export default FilterChips;
