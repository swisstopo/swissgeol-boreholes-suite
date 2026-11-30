import { FC, useId } from "react";
import { Box, Button, Stack } from "@mui/material";
import { SearchData } from "./filterData/filterInterfaces.ts";
import { FilterLabel } from "./FilterLabel.tsx";
import { hasNoMatches } from "./filterUtils.ts";

export interface FilterButtonOption {
  key: string | number;
  label: string;
  isSelected: boolean;
  count: number | undefined;
  onClick: () => void;
}

interface FilterButtonGroupProps {
  item: SearchData;
  options: FilterButtonOption[];
  selectedVariant: "contained" | "outlined";
}

/** The options of a filter as a row of toggle buttons, each with its number of matching boreholes once known. */
export const FilterButtonGroup: FC<FilterButtonGroupProps> = ({ item, options, selectedVariant }) => {
  const titleId = useId();
  return (
    <Box
      component="fieldset"
      aria-labelledby={item.label ? titleId : undefined}
      // Without the browser's fieldset frame, so it looks like any other block.
      sx={{ border: 0, m: 0, p: 0, minWidth: 0 }}
      data-cy={`${item.key}-formSelect`}>
      <FilterLabel id={titleId} labelKey={item.label} />
      <Stack direction="row" flexWrap="wrap" gap={0.5}>
        {options.map(option => (
          <Button
            key={String(option.key)}
            size="small"
            variant={option.isSelected ? selectedVariant : "outlined"}
            className={option.isSelected ? "selected" : undefined}
            aria-pressed={option.isSelected}
            onClick={option.onClick}
            disabled={hasNoMatches(option.count, option.isSelected)}
            sx={{ textTransform: "none" }}
            data-cy={`${item.key}-button-${option.key}`}>
            {option.count === undefined ? option.label : `${option.label} (${option.count})`}
          </Button>
        ))}
      </Stack>
    </Box>
  );
};
