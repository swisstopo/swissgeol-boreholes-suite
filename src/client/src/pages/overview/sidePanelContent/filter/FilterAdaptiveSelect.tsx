import { FilterButtonGroup } from "./FilterButtonGroup.tsx";
import { SearchData } from "./filterData/filterInterfaces.ts";
import { FilterMultiSelect, FilterMultiSelectOption } from "./FilterMultiSelect.tsx";
import { countOf } from "./filterUtils.ts";

const buttonThreshold = 7;

interface FilterAdaptiveSelectProps<K extends number | string> {
  item: SearchData;
  options: FilterMultiSelectOption<K>[];
  filterValue: K[] | undefined;
  onUpdate: (value: K[] | undefined) => void;
  counts?: Record<string | number, number>;
}

export const FilterAdaptiveSelect = <T extends number | string>({
  item,
  options,
  filterValue,
  onUpdate,
  counts,
}: FilterAdaptiveSelectProps<T>) => {
  if (options.length > buttonThreshold) {
    return (
      <FilterMultiSelect<T>
        item={item}
        filterValue={filterValue}
        onUpdate={onUpdate}
        options={options}
        counts={counts}
      />
    );
  }

  const selected = filterValue ?? [];
  const toggle = (key: T) => {
    const next = selected.includes(key) ? selected.filter(k => k !== key) : [...selected, key];
    onUpdate(next.length === 0 ? undefined : next);
  };

  return (
    <FilterButtonGroup
      item={item}
      selectedVariant="contained"
      options={options.map(option => ({
        key: option.key,
        label: option.label,
        isSelected: selected.includes(option.key),
        count: countOf(counts, option.key),
        onClick: () => toggle(option.key),
      }))}
    />
  );
};
