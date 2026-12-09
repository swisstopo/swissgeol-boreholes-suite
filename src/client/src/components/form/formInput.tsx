import { ChangeEvent, ElementType, FC, useContext, useEffect } from "react";
import { useFormContext, useFormState, useWatch } from "react-hook-form";
import { useTranslation } from "react-i18next";
import { InputBaseComponentProps, InputProps, TextField, Theme } from "@mui/material";
import { SystemStyleObject } from "@mui/system";
import { isValid } from "date-fns";
import { EditStateContext } from "../../pages/detail/editStateContext.tsx";
import { FormInputValue, FormValueType, getFormFieldError } from "./form";
import { getFieldBorderColor } from "./formUtils.ts";
import { NumericFormatWithThousandSeparator } from "./numericFormatWithThousandSeparator.tsx";
import { useLabelOverflow } from "./useLabelOverflow.tsx";

const toFormatterValue = (v: FormInputValue | undefined): string => {
  if (v == null) return "";
  if (typeof v === "number") return String(v);
  return v;
};

interface FormInputProps {
  fieldName: string;
  label: string;
  required?: boolean;
  disabled?: boolean;
  readonly?: boolean;
  type?: FormValueType;
  multiline?: boolean;
  rows?: number;
  value?: FormInputValue;
  sx?: SystemStyleObject<Theme>;
  className?: string;
  inputProps?: InputProps;
  onUpdate?: (value: string) => void;
  placeholder?: string;
}

export const FormInput: FC<FormInputProps> = ({
  fieldName,
  label,
  required,
  disabled,
  readonly,
  type,
  multiline,
  rows,
  value,
  sx,
  className,
  inputProps,
  onUpdate,
  placeholder,
}) => {
  const { t } = useTranslation();
  const { editingEnabled } = useContext(EditStateContext);
  const { register, setValue, control, getValues } = useFormContext();
  const { errors } = useFormState({ control, name: fieldName });
  const isDateTimeInput = type === FormValueType.DateTime;
  const isDateInput = type === FormValueType.Date;
  const isNumberInput = type === FormValueType.Number;
  const isReadOnly = readonly ?? !editingEnabled;
  const { labelWithTooltip } = useLabelOverflow(label);

  // Read the form value so the input can be controlled by it.
  // Without controlled mode, the formatter rewrites the number on mount and marks the field dirty.
  // useWatch is untyped because the form itself is, so the assertion states the shape this
  // component is written for.
  const watchedValue = useWatch({
    control,
    name: fieldName,
    disabled: !isNumberInput,
  }) as FormInputValue | undefined;

  // On mount, push the initial value into the form if nothing is there yet.
  // Required validation reads the form value, so without this it always fails.
  // We store it as a string to match what the formatter writes back when the user types.
  useEffect(() => {
    if (isNumberInput && value != null && getValues(fieldName) === undefined) {
      setValue(fieldName, toFormatterValue(value));
    }
    // oxlint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  // What the input shows: the form value if it has one, otherwise the prop.
  // On the first render the form is still empty; without the prop fallback the input would
  // flash empty and then jump to the value, and that jump would be treated as a user change.
  const controlledValue = toFormatterValue(watchedValue ?? value);

  const isReadOnlyNumberInput = isNumberInput && isReadOnly;

  const getDefaultValue = (value: FormInputValue | undefined) => {
    if (value == undefined) {
      return "";
    } else if (isDateTimeInput && typeof value === "string") {
      // re-format from 'YYYY-MM-DDTHH:mm:ss.sssZ' to 'YYYY-MM-DDTHH:mm'.
      return value.slice(0, 16);
    } else {
      return value;
    }
  };

  const formFieldError = getFormFieldError(fieldName, errors);

  const registerProps = register(fieldName, {
    required: required ? "required" : false,
    validate: (value: string | number) => {
      if (value === "") {
        return true;
      }
      if (isDateInput || isDateTimeInput) {
        const date = new Date(value);
        return isValid(date) && date.getFullYear() > 1800 && date.getFullYear() < 3000;
      }
      return true;
    },
    onChange: (e: ChangeEvent<HTMLInputElement>) => {
      setValue(fieldName, e.target.value, { shouldValidate: true });
      if (onUpdate) {
        onUpdate(e.target.value);
      }
    },
  });
  // Read-only number fields: drop the DOM ref that react-hook-form would normally use.
  // Without this, a form reset (e.g. switching the rock type) writes the raw value
  // "1123" straight into the input and erases NumericFormat's formatted "1'123" — the
  // formatting only comes back the next time the user clicks into the field. Editable
  // fields still need the ref so the form can validate user input.
  // The blur handler goes too: on blur react-hook-form reads the value from the ref, so without
  // one it would store undefined and a read-only field the user clicked into would lose its value.
  // oxlint-disable-next-line @typescript-eslint/no-unused-vars
  const { ref: _ref, onBlur: _onBlur, ...registerPropsWithoutRef } = registerProps;
  const fieldProps = isReadOnlyNumberInput ? registerPropsWithoutRef : registerProps;

  return (
    <TextField
      required={required || false}
      error={!!formFieldError}
      helperText={formFieldError?.message ? t(formFieldError.message) : ""}
      sx={{
        flex: "1",
        ...sx,
        ...getFieldBorderColor(isReadOnly),
      }}
      className={`${isReadOnly ? "readonly" : ""} ${className ?? ""}`}
      type={isNumberInput ? FormValueType.Text : type || FormValueType.Text} // Numeric values need to be of type text due to the thousands separators
      multiline={multiline || false}
      placeholder={placeholder && t(placeholder)}
      rows={rows}
      label={labelWithTooltip}
      {...fieldProps}
      defaultValue={getDefaultValue(value)}
      value={isNumberInput ? controlledValue : undefined}
      disabled={disabled || false}
      data-cy={fieldName + "-formInput"}
      slotProps={{
        input: {
          ...inputProps,
          ...(isNumberInput && {
            inputComponent: NumericFormatWithThousandSeparator as ElementType<InputBaseComponentProps>,
          }),
          ...(isDateTimeInput && { max: "9999-01-01T00:00" }),
          ...(isDateInput && { max: "9999-01-01" }),
          readOnly: isReadOnly,
          disabled: disabled,
        },
      }}
    />
  );
};
