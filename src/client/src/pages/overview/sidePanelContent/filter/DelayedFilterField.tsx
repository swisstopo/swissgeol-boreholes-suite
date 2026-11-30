import { useCallback, useEffect, useRef } from "react";
import { useTranslation } from "react-i18next";
import { TextField, TextFieldProps } from "@mui/material";
import { useDebounce } from "@uidotdev/usehooks";
import { SearchData } from "./filterData/filterInterfaces.ts";
import { FilterLabel } from "./FilterLabel.tsx";
import { FilterTextCodec, useFilterText } from "./useFilterText.ts";

interface DelayedFilterFieldProps<Value> {
  item: SearchData;
  filterValue: Value | null;
  onUpdate: (value: Value | null) => void;
  codec: FilterTextCodec<Value>;
  textFieldProps: Pick<TextFieldProps, "type" | "slotProps">;
}

// Number and date fields change their value with every digit typed, so a value applies only once typing stops.
const applyDelayMs = 1000;

/** A filter field that applies its text a moment after typing stops, or at once on leaving the field. */
export const DelayedFilterField = <Value,>({
  item,
  filterValue,
  onUpdate,
  codec,
  textFieldProps,
}: DelayedFilterFieldProps<Value>) => {
  const { t } = useTranslation();
  const [text, setText] = useFilterText(filterValue, codec);
  const debouncedText = useDebounce(text, applyDelayMs);
  const lastAppliedRef = useRef(filterValue);
  const onUpdateRef = useRef(onUpdate);

  useEffect(() => {
    onUpdateRef.current = onUpdate;
  });

  useEffect(() => {
    lastAppliedRef.current = filterValue;
  }, [filterValue]);

  const apply = useCallback(
    (appliedText: string) => {
      const value = codec.toValue(appliedText);
      if (value === lastAppliedRef.current) return;
      lastAppliedRef.current = value;
      onUpdateRef.current(value);
    },
    [codec],
  );

  useEffect(() => {
    apply(debouncedText);
  }, [apply, debouncedText]);

  return (
    <>
      <FilterLabel labelKey={item.label} />
      <TextField
        {...textFieldProps}
        placeholder={item.placeholder && t(item.placeholder)}
        data-cy={`${item.key}-formInput`}
        sx={item.label ? { mt: 0 } : {}}
        value={text}
        onChange={event => setText(event.target.value)}
        onBlur={() => apply(text)}
      />
    </>
  );
};
