import { FC, useEffect, useRef, useState } from "react";
import { useTranslation } from "react-i18next";
import { TextField, Typography } from "@mui/material";
import { useDebounce } from "@uidotdev/usehooks";
import { SearchData } from "./filterData/filterInterfaces.ts";

interface FilterTextFieldProps {
  item: SearchData;
  filterValue: string | null;
  onUpdate: (value: string | null) => void;
  type?: string;
}

// A date picker changes its value with every digit of the year typed, so a value applies only once typing stops.
const applyDelayMs = 1000;

export const FilterTextField: FC<FilterTextFieldProps> = ({ item, filterValue, onUpdate, type }) => {
  const { t } = useTranslation();
  const labelKey = item?.label || undefined;
  const [localValue, setLocalValue] = useState(filterValue ?? "");
  const debouncedValue = useDebounce(localValue, applyDelayMs);
  const lastCommittedRef = useRef<string | null>(filterValue || null);
  const onUpdateRef = useRef(onUpdate);

  useEffect(() => {
    onUpdateRef.current = onUpdate;
  });

  const [syncedFilterValue, setSyncedFilterValue] = useState(filterValue);
  if (filterValue !== syncedFilterValue) {
    setSyncedFilterValue(filterValue);
    setLocalValue(filterValue ?? "");
  }

  useEffect(() => {
    lastCommittedRef.current = filterValue || null;
  }, [filterValue]);

  useEffect(() => {
    const value = debouncedValue || null;
    if (value === lastCommittedRef.current) return;
    lastCommittedRef.current = value;
    onUpdateRef.current(value);
  }, [debouncedValue]);

  return (
    <>
      {labelKey ? (
        <Typography variant="body2" sx={{ mb: 0.5 }}>
          {t(labelKey)}
        </Typography>
      ) : null}
      <TextField
        placeholder={item?.placeholder && t(item.placeholder)}
        data-cy={`${item?.key}-formInput`}
        type={type}
        sx={labelKey ? { mt: 0 } : {}}
        slotProps={type === "date" ? { inputLabel: { shrink: true }, htmlInput: { max: "9999-01-01" } } : undefined}
        value={localValue}
        onChange={e => setLocalValue(e.target.value)}
        onBlur={() => {
          const value = localValue || null;
          if (value === lastCommittedRef.current) return;
          lastCommittedRef.current = value;
          onUpdateRef.current(value);
        }}
      />
    </>
  );
};
