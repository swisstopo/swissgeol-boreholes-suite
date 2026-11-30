import { FC } from "react";
import { DelayedFilterField, DelayedFilterInput } from "./DelayedFilterField.tsx";
import { SearchData } from "./filterData/filterInterfaces.ts";
import { plainTextCodec } from "./useFilterText.ts";

interface FilterDateFieldProps {
  item: SearchData;
  rangeTitleKey: string | undefined;
  filterValue: string | null;
  onUpdate: (value: string | null) => void;
}

const dateInput: DelayedFilterInput = {
  type: "date",
  inputComponent: undefined,
  htmlInputProps: { max: "9999-01-01" },
};

/** A bound of a range filter that takes a date from the date picker, as `yyyy-MM-dd`. */
export const FilterDateField: FC<FilterDateFieldProps> = ({ item, rangeTitleKey, filterValue, onUpdate }) => (
  <DelayedFilterField
    item={item}
    rangeTitleKey={rangeTitleKey}
    filterValue={filterValue}
    onUpdate={onUpdate}
    codec={plainTextCodec}
    input={dateInput}
  />
);
