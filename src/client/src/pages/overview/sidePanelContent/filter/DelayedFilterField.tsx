import { ElementType, InputHTMLAttributes, useCallback, useEffect, useId, useRef } from "react";
import { useTranslation } from "react-i18next";
import { InputBaseComponentProps, TextField } from "@mui/material";
import { useDebounce } from "@uidotdev/usehooks";
import { SearchData } from "./filterData/filterInterfaces.ts";
import { FilterLabel } from "./FilterLabel.tsx";
import { FilterTextCodec, useFilterText } from "./useFilterText.ts";

/** What a delayed filter field's input takes and how it shows it. */
export interface DelayedFilterInput {
  type: "text" | "date";
  inputComponent: ElementType<InputBaseComponentProps> | undefined;
  htmlInputProps: InputHTMLAttributes<HTMLInputElement>;
}

interface DelayedFilterFieldProps<Value> {
  item: SearchData;
  rangeTitleKey: string | undefined;
  filterValue: Value | null;
  onUpdate: (value: Value | null) => void;
  codec: FilterTextCodec<Value>;
  input: DelayedFilterInput;
}

// Number and date fields change their value with every digit typed, so a value applies only once typing stops.
const applyDelayMs = 1000;

/**
 * A bound of a range filter that applies its text a moment after typing stops, or at once on leaving the field.
 * Screen readers name it after its range and its own placeholder, such as "Total depth from".
 */
export const DelayedFilterField = <Value,>({
  item,
  rangeTitleKey,
  filterValue,
  onUpdate,
  codec,
  input,
}: DelayedFilterFieldProps<Value>) => {
  const { t } = useTranslation();
  const titleId = useId();
  const [text, setText] = useFilterText(filterValue, codec);
  const debouncedText = useDebounce(text, applyDelayMs);
  const lastAppliedRef = useRef(filterValue);
  const onUpdateRef = useRef(onUpdate);
  const accessibleName = [rangeTitleKey, item.placeholder]
    .filter((key): key is string => Boolean(key))
    .map(key => t(key))
    .join(" ");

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
      <FilterLabel id={titleId} labelKey={item.label} />
      <TextField
        type={input.type}
        placeholder={item.placeholder && t(item.placeholder)}
        data-cy={`${item.key}-formInput`}
        sx={item.label ? { mt: 0 } : {}}
        slotProps={{
          input: { inputComponent: input.inputComponent },
          htmlInput: { ...input.htmlInputProps, "aria-label": accessibleName },
        }}
        value={text}
        onChange={event => setText(event.target.value)}
        onBlur={() => apply(text)}
      />
    </>
  );
};
