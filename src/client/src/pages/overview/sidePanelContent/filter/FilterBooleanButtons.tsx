import { FC } from "react";
import { useTranslation } from "react-i18next";
import { NullableBooleanCounts } from "../../../../api/borehole.ts";
import { FilterButtonGroup } from "./FilterButtonGroup.tsx";
import { SearchData } from "./filterData/filterInterfaces";
import { countOf } from "./filterUtils.ts";

interface FilterBooleanButtonsProps {
  item: SearchData;
  filterValue: boolean | null | undefined;
  onUpdate: (value: boolean | null | undefined) => void;
  allowNull: boolean;
  counts?: NullableBooleanCounts;
}

type OptionDef = {
  key: "yes" | "no" | "np";
  value: boolean | null;
  labelKey: string;
  countKey: keyof NullableBooleanCounts;
};

const optionsFor = (allowNull: boolean): OptionDef[] => {
  const base: OptionDef[] = [
    { key: "yes", value: true, labelKey: "yes", countKey: "true" },
    { key: "no", value: false, labelKey: "no", countKey: "false" },
  ];
  return allowNull ? [...base, { key: "np", value: null, labelKey: "np", countKey: "null" }] : base;
};

export const FilterBooleanButtons: FC<FilterBooleanButtonsProps> = ({
  item,
  filterValue,
  onUpdate,
  allowNull,
  counts,
}) => {
  const { t } = useTranslation();
  const options = optionsFor(allowNull);

  const toggle = (value: boolean | null) => {
    if (filterValue === value) {
      onUpdate(undefined);
    } else {
      onUpdate(value);
    }
  };

  return (
    <FilterButtonGroup
      item={item}
      selectedVariant="outlined"
      options={options.map(option => ({
        key: option.key,
        label: t(option.labelKey),
        isSelected: filterValue === option.value,
        count: countOf(counts, option.countKey),
        onClick: () => toggle(option.value),
      }))}
    />
  );
};
