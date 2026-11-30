import { ElementType, FC, useCallback, useEffect, useRef, useState } from "react";
import { useTranslation } from "react-i18next";
import { InputBaseComponentProps, TextField, Typography } from "@mui/material";
import { useDebounce } from "@uidotdev/usehooks";
import { NumericFormatWithThousandSeparator } from "../../../../components/form/numericFormatWithThousandSeparator.tsx";
import { SearchData } from "./filterData/filterInterfaces.ts";

interface FilterNumberFieldProps {
  item: SearchData;
  filterValue: number | null;
  onUpdate: (value: number | null) => void;
}

const applyDelayMs = 1000;

// The number input hands over the typed number without separators, or the start of one such as "-".
const toFilterNumber = (text: string): number | null => {
  const number = Number.parseFloat(text);
  return Number.isNaN(number) ? null : number;
};

const toText = (value: number | null) => (value === null ? "" : String(value));

/** A range filter bound that only takes numbers and applies them a moment after typing stops or on leaving the field. */
export const FilterNumberField: FC<FilterNumberFieldProps> = ({ item, filterValue, onUpdate }) => {
  const { t } = useTranslation();
  const labelKey = item.label || undefined;
  const [text, setText] = useState(toText(filterValue));
  const debouncedText = useDebounce(text, applyDelayMs);
  const lastAppliedRef = useRef(filterValue);
  const onUpdateRef = useRef(onUpdate);

  useEffect(() => {
    onUpdateRef.current = onUpdate;
  });

  // Follows a filter changed elsewhere (a chip, the reset), but keeps the text while it still means the same
  // number, so a typed "1." is not cut back to "1" once the filter applies.
  const [syncedFilterValue, setSyncedFilterValue] = useState(filterValue);
  if (filterValue !== syncedFilterValue) {
    setSyncedFilterValue(filterValue);
    if (toFilterNumber(text) !== filterValue) setText(toText(filterValue));
  }

  useEffect(() => {
    lastAppliedRef.current = filterValue;
  }, [filterValue]);

  const apply = useCallback((appliedText: string) => {
    const value = toFilterNumber(appliedText);
    if (value === lastAppliedRef.current) return;
    lastAppliedRef.current = value;
    onUpdateRef.current(value);
  }, []);

  useEffect(() => {
    apply(debouncedText);
  }, [apply, debouncedText]);

  return (
    <>
      {labelKey ? (
        <Typography variant="body2" sx={{ mb: 0.5 }}>
          {t(labelKey)}
        </Typography>
      ) : null}
      <TextField
        placeholder={item.placeholder && t(item.placeholder)}
        data-cy={`${item.key}-formInput`}
        sx={labelKey ? { mt: 0 } : {}}
        value={text}
        onChange={event => setText(event.target.value)}
        onBlur={() => apply(text)}
        slotProps={{
          input: {
            // MUI types the input component with its own props; NumericFormat takes the ones MUI passes to it.
            inputComponent: NumericFormatWithThousandSeparator as ElementType<InputBaseComponentProps>,
          },
        }}
      />
    </>
  );
};
