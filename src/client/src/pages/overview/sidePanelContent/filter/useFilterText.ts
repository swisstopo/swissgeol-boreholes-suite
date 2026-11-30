import { useState } from "react";

/** Converts between the text a filter field shows and the filter value it applies. */
export interface FilterTextCodec<Value> {
  toValue: (text: string) => Value | null;
  toText: (value: Value | null) => string;
}

/** For fields whose text is the filter value itself, an empty text meaning no filter. */
export const plainTextCodec: FilterTextCodec<string> = {
  toValue: text => text || null,
  toText: value => value ?? "",
};

/**
 * The text a filter field shows. It follows a filter changed elsewhere (a chip, the reset), but keeps the text
 * while it still means the same value, so a typed "1." is not cut back to "1" once the filter applies.
 */
export const useFilterText = <Value>(filterValue: Value | null, codec: FilterTextCodec<Value>) => {
  const [text, setText] = useState(() => codec.toText(filterValue));
  const [syncedFilterValue, setSyncedFilterValue] = useState(filterValue);
  if (filterValue !== syncedFilterValue) {
    setSyncedFilterValue(filterValue);
    if (codec.toValue(text) !== filterValue) setText(codec.toText(filterValue));
  }
  return [text, setText] as const;
};
