import { ElementType, FC } from "react";
import { InputBaseComponentProps } from "@mui/material";
import { NumericFormatWithThousandSeparator } from "../../../../components/form/numericFormatWithThousandSeparator.tsx";
import { DelayedFilterField } from "./DelayedFilterField.tsx";
import { SearchData } from "./filterData/filterInterfaces.ts";
import { FilterTextCodec } from "./useFilterText.ts";

interface FilterNumberFieldProps {
  item: SearchData;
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

const numberFieldProps = {
  slotProps: {
    input: {
      // MUI types the input component with its own props; NumericFormat takes the ones MUI passes to it.
      inputComponent: NumericFormatWithThousandSeparator as ElementType<InputBaseComponentProps>,
    },
  },
};

/** A bound of a range filter that only takes numbers. */
export const FilterNumberField: FC<FilterNumberFieldProps> = ({ item, filterValue, onUpdate }) => (
  <DelayedFilterField
    item={item}
    filterValue={filterValue}
    onUpdate={onUpdate}
    codec={numberCodec}
    textFieldProps={numberFieldProps}
  />
);
