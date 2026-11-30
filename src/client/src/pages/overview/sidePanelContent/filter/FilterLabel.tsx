import { FC } from "react";
import { useTranslation } from "react-i18next";
import { Typography } from "@mui/material";

interface FilterLabelProps {
  labelKey: string | undefined;
}

/** The title above a filter field. Fields without one, such as the upper bound of a range, show none. */
export const FilterLabel: FC<FilterLabelProps> = ({ labelKey }) => {
  const { t } = useTranslation();
  if (!labelKey) return null;
  return (
    <Typography variant="body2" sx={{ mb: 0.5 }}>
      {t(labelKey)}
    </Typography>
  );
};
