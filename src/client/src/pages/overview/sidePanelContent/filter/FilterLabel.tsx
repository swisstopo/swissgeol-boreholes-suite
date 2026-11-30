import { FC } from "react";
import { useTranslation } from "react-i18next";
import { Typography } from "@mui/material";

interface FilterLabelProps {
  id: string;
  labelKey: string | undefined;
}

/**
 * The title above a filter field, with an id the field can name itself by. Fields without one, such as the upper
 * bound of a range, show none.
 */
export const FilterLabel: FC<FilterLabelProps> = ({ id, labelKey }) => {
  const { t } = useTranslation();
  if (!labelKey) return null;
  return (
    <Typography id={id} variant="body2" sx={{ mb: 0.5 }}>
      {t(labelKey)}
    </Typography>
  );
};
