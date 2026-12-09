// @vitest-environment jsdom
import { FC } from "react";
import { FormProvider, useForm } from "react-hook-form";
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import "@testing-library/jest-dom/vitest";
import { EditStateContext } from "../../pages/detail/editStateContext.tsx";
import { FormValueType } from "./form";
import { FormInput } from "./formInput.tsx";

vi.mock("react-i18next", () => ({
  useTranslation: () => ({ t: (key: string) => key, i18n: { language: "en" } }),
}));

interface DepthForm {
  depth: number;
}

interface DepthFormHarnessProps {
  onSubmit: (values: DepthForm) => void;
}

const DepthFormHarness: FC<DepthFormHarnessProps> = ({ onSubmit }) => {
  const formMethods = useForm<DepthForm>({ mode: "all", defaultValues: { depth: 270 } });
  return (
    <EditStateContext.Provider value={{ editingEnabled: false, setEditingEnabled: () => {} }}>
      <FormProvider {...formMethods}>
        <form onSubmit={event => void formMethods.handleSubmit(onSubmit)(event)}>
          <FormInput fieldName="depth" label="depth" required value={270} type={FormValueType.Number} />
          <button type="submit">submit</button>
        </form>
      </FormProvider>
    </EditStateContext.Provider>
  );
};

const depthInput = () => document.querySelector<HTMLInputElement>('[data-cy="depth-formInput"] input')!;

describe("FormInput", () => {
  afterEach(() => {
    cleanup();
  });

  it("keeps the value of a read-only number field the user clicked into", async () => {
    const onSubmit = vi.fn<(values: DepthForm) => void>();
    render(<DepthFormHarness onSubmit={onSubmit} />);

    fireEvent.focus(depthInput());
    fireEvent.blur(depthInput());
    fireEvent.click(screen.getByRole("button", { name: "submit" }));

    await vi.waitFor(() => expect(onSubmit).toHaveBeenCalledOnce());
    expect(onSubmit.mock.calls[0][0]).toEqual({ depth: 270 });
    expect(depthInput()).toHaveAttribute("aria-invalid", "false");
  });
});
