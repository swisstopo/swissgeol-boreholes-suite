import { FC } from "react";
import { useTranslation } from "react-i18next";
import { Theme, ToggleButton, ToggleButtonGroup } from "@mui/material";
import { SystemStyleObject } from "@mui/system";
import { theme } from "../../../AppTheme.ts";
import { useBoreholeUrlParams } from "../../../pages/overview/useBoreholeUrlParams.ts";
import { ContentSegment, contentSegments } from "./legendThemes.ts";

// The theme's toggle buttons on a grey track without shadow, like the active/inactive switch in the settings. The track
// spans the legend; each button grows from its own width, so longer labels keep their larger button.
const segmentGroupSx: SystemStyleObject<Theme> = {
  display: "flex",
  boxShadow: "none",
  backgroundColor: theme.palette.background.header,
};

const segmentSx: SystemStyleObject<Theme> = { flexGrow: 1 };

/**
 * Selects which attachments the contents theme shows. The segment is kept in the URL, where the legend theme reads it.
 * The segments are named like the translation keys of their labels.
 */
export const ContentSegmentControl: FC = () => {
  const { t } = useTranslation();
  const { legendContent, setLegendContent } = useBoreholeUrlParams();

  return (
    <ToggleButtonGroup
      exclusive
      value={legendContent}
      onChange={(_event, segment: ContentSegment | null) => {
        if (segment !== null) setLegendContent(segment);
      }}
      aria-label={t("availableContents")}
      sx={segmentGroupSx}
      data-cy="map-legend-content">
      {contentSegments.map(segment => (
        <ToggleButton key={segment} value={segment} sx={segmentSx} data-cy={`map-legend-content-${segment}`}>
          {t(segment)}
        </ToggleButton>
      ))}
    </ToggleButtonGroup>
  );
};
