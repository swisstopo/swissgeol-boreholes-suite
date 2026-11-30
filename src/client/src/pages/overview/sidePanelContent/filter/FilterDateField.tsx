import { FC } from "react";
import { DelayedFilterField } from "./DelayedFilterField.tsx";
import { SearchData } from "./filterData/filterInterfaces.ts";
import { plainTextCodec } from "./useFilterText.ts";

interface FilterDateFieldProps {
  item: SearchData;
  filterValue: string | null;
  onUpdate: (value: string | null) => void;
}

const dateFieldProps = {
  type: "date",
  slotProps: { inputLabel: { shrink: true }, htmlInput: { max: "9999-01-01" } },
};

/** A bound of a range filter that takes a date from the date picker, as `yyyy-MM-dd`. */
export const FilterDateField: FC<FilterDateFieldProps> = ({ item, filterValue, onUpdate }) => (
  <DelayedFilterField
    item={item}
    filterValue={filterValue}
    onUpdate={onUpdate}
    codec={plainTextCodec}
    textFieldProps={dateFieldProps}
  />
);
