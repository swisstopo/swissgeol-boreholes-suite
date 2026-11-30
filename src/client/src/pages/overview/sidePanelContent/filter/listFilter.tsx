import { FC, useCallback } from "react";
import { Box } from "@mui/material";
import { FilterStatsResponse } from "../../../../api/borehole.ts";
import { FormContainer } from "../../../../components/form/form.ts";
import { FilterKey } from "../../filterParsers.ts";
import { useBoreholeUrlParams } from "../../useBoreholeUrlParams.ts";
import { FilterAdaptiveSelect } from "./FilterAdaptiveSelect.tsx";
import { FilterAutocomplete } from "./FilterAutocomplete.tsx";
import { FilterBooleanButtons } from "./FilterBooleanButtons.tsx";
import { FilterInputConfig } from "./filterData/filterInterfaces.ts";
import { FilterDateField } from "./FilterDateField.tsx";
import { FilterDomainSelect } from "./FilterDomainSelect.tsx";
import { FilterNumberField } from "./FilterNumberField.tsx";
import {
  getBooleanCountsForField,
  getDomainCountsForField,
  parseBooleanFilterValue,
  textMultiSelectOptions,
} from "./filterUtils.ts";
import { useActiveFilterRequest } from "./useActiveFilterRequest.ts";

interface ListFilterProps {
  inputConfig: FilterInputConfig;
  stats: FilterStatsResponse | undefined;
}

export const ListFilter: FC<ListFilterProps> = ({ inputConfig, stats }) => {
  const { activeFilters, setFilterField } = useBoreholeUrlParams();
  const activeFilterRequest = useActiveFilterRequest();
  const searchData = inputConfig?.searchData;

  const updateChange = useCallback(
    (attribute: string, value: string | boolean | number | null | number[] | undefined) => {
      setFilterField(attribute as FilterKey, value as never);
    },
    [setFilterField],
  );

  return (
    <FormContainer>
      {searchData?.map((filterItem, index, items) => {
        const key = filterItem.key as FilterKey;
        const value = activeFilters?.[key];
        // A field without a title of its own, the upper bound of a range, sits under the title of the field before it.
        const rangeTitleKey = filterItem.label || items[index - 1]?.label;

        return (
          <Box key={filterItem.key}>
            <FormContainer mt={filterItem?.label ? -0.5 : -4} rowGap={0}>
              {filterItem.type === "Input" && filterItem.isNumber && (
                <FilterNumberField
                  item={filterItem}
                  rangeTitleKey={rangeTitleKey}
                  filterValue={typeof value === "number" ? value : null}
                  onUpdate={value => updateChange(filterItem.key, value)}
                />
              )}
              {filterItem.type === "Input" && !filterItem.isNumber && (
                <FilterAutocomplete
                  item={filterItem}
                  filterValue={(value as string) ?? null}
                  onUpdate={value => updateChange(filterItem.key, value)}
                  filterRequest={activeFilterRequest}
                />
              )}
              {filterItem.type === "Date" && (
                <FilterDateField
                  item={filterItem}
                  rangeTitleKey={rangeTitleKey}
                  filterValue={(value as string) ?? null}
                  onUpdate={value => updateChange(filterItem.key, value)}
                />
              )}
              {filterItem.type === "Dropdown" && filterItem?.schema && (
                <FilterDomainSelect
                  item={filterItem}
                  filterValue={value as number[] | undefined}
                  onUpdate={value => updateChange(filterItem.key, value)}
                  counts={getDomainCountsForField(stats, filterItem.key)}
                />
              )}
              {filterItem.type === "TextMultiSelect" && (
                <FilterAdaptiveSelect<string>
                  item={filterItem}
                  options={textMultiSelectOptions(filterItem.key, stats)}
                  filterValue={value as string[] | undefined}
                  onUpdate={value => updateChange(filterItem.key, value as never)}
                  counts={getDomainCountsForField(stats, filterItem.key)}
                />
              )}
              {(filterItem.type === "NullableBoolean" || filterItem.type === "Boolean") && (
                <FilterBooleanButtons
                  item={filterItem}
                  filterValue={parseBooleanFilterValue(value)}
                  onUpdate={value => updateChange(filterItem.key, value)}
                  allowNull={filterItem.type === "NullableBoolean"}
                  counts={getBooleanCountsForField(stats, filterItem.key)}
                />
              )}
            </FormContainer>
          </Box>
        );
      })}
    </FormContainer>
  );
};
