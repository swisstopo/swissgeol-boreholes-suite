import { ElementType, FC } from "react";
import { InputBaseComponentProps } from "@mui/material";
import { NumericFormatWithThousandSeparator } from "../../../../components/form/numericFormatWithThousandSeparator.tsx";
import { DelayedFilterField, DelayedFilterInput } from "./DelayedFilterField.tsx";
import { SearchData } from "./filterData/filterInterfaces.ts";
import { FilterTextCodec } from "./useFilterText.ts";

interface FilterNumberFieldProps {
  item: SearchData;
  rangeTitleKey: string | undefined;
  filterValue: number | null;
  onUpdate: (value: number | null) => void;
}

// The number input hands over the typed number without separators, or the start of one such as "-".
const numberCodec: FilterTextCodec<number> = {
  toValue: text => {
    const number = Number.parseFloat(text);
    return Number.isNaN(number) ? null : number;
  },
  toText: value => (value === null ? "" : String(value)),
};

const numberInput: DelayedFilterInput = {
  type: "text",
  // MUI types the input component with its own props; NumericFormat takes the ones MUI passes to it.
  inputComponent: NumericFormatWithThousandSeparator as ElementType<InputBaseComponentProps>,
  htmlInputProps: {},
};

/** A bound of a range filter that only takes numbers. */
export const FilterNumberField: FC<FilterNumberFieldProps> = ({ item, rangeTitleKey, filterValue, onUpdate }) => (
  <DelayedFilterField
    item={item}
    rangeTitleKey={rangeTitleKey}
    filterValue={filterValue}
    onUpdate={onUpdate}
    codec={numberCodec}
    input={numberInput}
  />
);
