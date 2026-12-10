import { FC, useRef, useState } from "react";
import { Chip, chipClasses, Tooltip } from "@mui/material";
import { CircleX } from "lucide-react";
import { ChipDescriptor } from "./filterChipDescriptors.ts";

interface FilterChipProps {
  descriptor: ChipDescriptor;
}

/**
 * A chip with a tooltip of its own always shows it. Any other chip shows its full label as a tooltip,
 * but only while the label is cut off by the panel width.
 */
export const FilterChip: FC<FilterChipProps> = ({ descriptor }) => {
  const wrapperRef = useRef<HTMLSpanElement>(null);
  const [isLabelCutOff, setIsLabelCutOff] = useState(false);
  const Icon = descriptor.icon;

  // Measured each time the tooltip would open, as the label changes with the filter value while the chip stays mounted.
  const measureLabelCutOff = () => {
    const label = wrapperRef.current?.querySelector(`.${chipClasses.label}`);
    setIsLabelCutOff(label ? label.scrollWidth > label.clientWidth : false);
  };

  const cutOffTooltip = isLabelCutOff ? descriptor.label : "";

  return (
    <Tooltip title={descriptor.tooltip ?? cutOffTooltip} onOpen={measureLabelCutOff}>
      <span ref={wrapperRef}>
        <Chip
          sx={{ marginRight: "10px", marginBottom: "10px" }}
          data-cy={descriptor.testId}
          color="primary"
          label={Icon ? <Icon style={{ marginTop: "5px", width: "14px", height: "14px" }} /> : descriptor.label}
          aria-label={Icon ? descriptor.label : undefined}
          onDelete={descriptor.onDelete}
          deleteIcon={<CircleX style={{ width: "16px", height: "16px" }} />}
        />
      </span>
    </Tooltip>
  );
};
