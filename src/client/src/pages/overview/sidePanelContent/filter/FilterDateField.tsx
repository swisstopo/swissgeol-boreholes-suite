import { FC } from "react";
import { isFilterDate } from "../../filterParsers.ts";
import { DelayedFilterField, DelayedFilterInput } from "./DelayedFilterField.tsx";
import { SearchData } from "./filterData/filterInterfaces.ts";
import { FilterTextCodec } from "./useFilterText.ts";

interface FilterDateFieldProps {
  item: SearchData;
  rangeTitleKey: string | undefined;
  filterValue: string | null;
  onUpdate: (value: string | null) => void;
}

// Some browsers let a year run past four digits, which the API cannot read; such a date applies no filter.
const dateCodec: FilterTextCodec<string> = {
  toValue: text => (isFilterDate(text) ? text : null),
  toText: value => value ?? "",
};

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
    codec={dateCodec}
    input={dateInput}
  />
);
