import { useEffect, useState } from "react";
import { UseFormReturn } from "react-hook-form";
import { Card } from "@mui/material";
import { useCurrentUser } from "../../../../api/user.ts";
import { useAuth } from "../../../../auth/useBoreholesAuth.tsx";
import { FormContainer, FormInput, FormInputDisplayOnly, FormSelect } from "../../../../components/form/form.ts";
import { FormSegmentBox } from "../../../../components/styledComponents";
import { BoreholeFormInputs } from "../borehole/boreholePanelInterfaces.ts";
import { getWorkgroupsToMoveInto } from "../workflow/workflowRole.ts";
import { LocationBaseProps } from "./locationPanelInterfaces.tsx";

interface NameSegmentProps extends LocationBaseProps {
  formMethods: UseFormReturn<BoreholeFormInputs>;
}
const NameSegment = ({ borehole, formMethods }: NameSegmentProps) => {
  const auth = useAuth();
  const { data: currentUser } = useCurrentUser();
  const workgroupOptions = borehole.workgroup
    ? getWorkgroupsToMoveInto(currentUser, borehole.workflow?.status, borehole.workgroup)
    : [];
  const originalName = formMethods.watch("originalName");
  const alternateName = formMethods.watch("name");
  const { defaultValues } = formMethods.formState;

  const defaultNamesEqual = defaultValues?.originalName === defaultValues?.name;
  const syncInitialValue = defaultNamesEqual || defaultValues?.name === "";
  const alternateNameDiverges = alternateName !== "" && alternateName !== originalName;
  const [shouldSyncNames, setShouldSyncNames] = useState(syncInitialValue && !alternateNameDiverges);
  const [previous, setPrevious] = useState({ defaultValues, syncInitialValue, alternateName });

  const defaultsChanged = previous.defaultValues !== defaultValues || previous.syncInitialValue !== syncInitialValue;
  const alternateNameChanged = previous.alternateName !== alternateName;
  if (defaultsChanged || alternateNameChanged) {
    setPrevious({ defaultValues, syncInitialValue, alternateName });
    // reload initial state when the default values change on submit
    const reloadedShouldSyncNames = defaultsChanged ? syncInitialValue : shouldSyncNames;
    setShouldSyncNames(reloadedShouldSyncNames && !(alternateNameChanged && alternateNameDiverges));
  }

  useEffect(() => {
    if (shouldSyncNames) {
      formMethods.setValue("name", originalName);
    }
  }, [originalName, formMethods, shouldSyncNames]);

  return (
    <Card>
      <FormSegmentBox>
        <FormContainer>
          {!auth.anonymousModeEnabled && (
            <FormContainer direction="row">
              <FormInput fieldName={"originalName"} label={"originalName"} value={borehole?.originalName} />
              {workgroupOptions.length > 1 ? (
                <FormSelect
                  fieldName={"workgroupId"}
                  label={"workgroup"}
                  selected={borehole.workgroupId}
                  values={workgroupOptions.map(workgroup => ({ key: workgroup.id, name: workgroup.name }))}
                  canReset={false}
                />
              ) : (
                <FormInputDisplayOnly label={"workgroup"} value={borehole?.workgroup?.name} />
              )}
            </FormContainer>
          )}
          <FormContainer direction="row">
            <FormInput fieldName={"name"} label={"alternateName"} value={borehole?.name} />
            <FormInput fieldName={"projectName"} label={"projectName"} value={borehole?.projectName} />
          </FormContainer>
        </FormContainer>
      </FormSegmentBox>
    </Card>
  );
};

export default NameSegment;
