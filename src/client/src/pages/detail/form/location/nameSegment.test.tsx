// @vitest-environment jsdom
import { FC } from "react";
import { FormProvider, useForm } from "react-hook-form";
import { cleanup, render } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import "@testing-library/jest-dom/vitest";
import { Borehole, User, UserWorkgroupRole } from "../../../../api/generated";
import { EditStateContext } from "../../editStateContext.tsx";
import { BoreholeFormInputs } from "../borehole/boreholePanelInterfaces.ts";
import NameSegment from "./nameSegment.tsx";

const useCurrentUser = vi.fn<() => { data: Pick<User, "id" | "isAdmin" | "workgroupRoles"> }>();

vi.mock("react-i18next", () => ({
  useTranslation: () => ({ t: (key: string) => key }),
}));

vi.mock("../../../../api/user.ts", async () => {
  const actual = await vi.importActual<typeof import("../../../../api/user.ts")>("../../../../api/user.ts");
  return { ...actual, useCurrentUser: () => useCurrentUser() };
});

vi.mock("../../../../auth/useBoreholesAuth.tsx", () => ({
  useAuth: () => ({ anonymousModeEnabled: false }),
}));

const currentWorkgroup = { id: 1, name: "Current workgroup", isDisabled: false };
const otherWorkgroup = { id: 2, name: "Other workgroup", isDisabled: false };

const borehole: Borehole = {
  id: 42,
  originalName: "Borehole",
  name: "Borehole",
  workgroupId: currentWorkgroup.id,
  workgroup: currentWorkgroup,
  workflow: { id: 1, boreholeId: 42, reviewedTabsId: 1, publishedTabsId: 1, status: "Draft" },
};

const givenUserWithRoles = (workgroupRoles: UserWorkgroupRole[]) => {
  useCurrentUser.mockReturnValue({ data: { id: 7, isAdmin: false, workgroupRoles } });
};

const Host: FC = () => {
  const formMethods = useForm<BoreholeFormInputs>({
    defaultValues: { originalName: "Borehole", name: "Borehole", projectName: "", workgroupId: currentWorkgroup.id },
  });

  return (
    <EditStateContext.Provider value={{ editingEnabled: true, setEditingEnabled: () => {} }}>
      <FormProvider {...formMethods}>
        <NameSegment borehole={borehole} formMethods={formMethods} />
      </FormProvider>
    </EditStateContext.Provider>
  );
};

// The repository does not configure data-cy as the testing library's test id attribute, so the
// fields are queried the way the other component tests query them.
const byDataCy = (value: string) => document.querySelector(`[data-cy="${value}"]`);

describe("NameSegment workgroup field", () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  afterEach(() => {
    cleanup();
  });

  it("offers a dropdown when the borehole can move into another workgroup", () => {
    givenUserWithRoles([
      { userId: 7, workgroupId: 1, role: "Editor", workgroup: currentWorkgroup },
      { userId: 7, workgroupId: 2, role: "Editor", workgroup: otherWorkgroup },
    ]);

    render(<Host />);

    expect(byDataCy("workgroupId-formSelect")).toBeInTheDocument();
    expect(byDataCy("workgroup-formInput")).toBeNull();
  });

  it("shows the workgroup as text when the borehole cannot move anywhere else", () => {
    givenUserWithRoles([
      { userId: 7, workgroupId: 1, role: "Editor", workgroup: currentWorkgroup },
      { userId: 7, workgroupId: 2, role: "Reader", workgroup: otherWorkgroup },
    ]);

    render(<Host />);

    expect(byDataCy("workgroupId-formSelect")).toBeNull();
    expect(byDataCy("workgroup-formInput")?.querySelector("input")).toHaveValue("Current workgroup");
  });
});
