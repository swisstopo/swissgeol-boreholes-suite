import { FC } from "react";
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

/** The options of a filter as a row of buttons, each with its number of matching boreholes once known. */
export const FilterButtonGroup: FC<FilterButtonGroupProps> = ({ item, options, selectedVariant }) => (
  <Box data-cy={`${item.key}-formSelect`}>
    <FilterLabel labelKey={item.label} />
    <Stack direction="row" flexWrap="wrap" gap={0.5}>
      {options.map(option => (
        <Button
          key={String(option.key)}
          size="small"
          variant={option.isSelected ? selectedVariant : "outlined"}
          className={option.isSelected ? "selected" : undefined}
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
