// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import "@testing-library/jest-dom/vitest";
import { EditStateContext } from "../../editStateContext.tsx";
import { LogRun } from "./logInterfaces.ts";
import { LogRunModal } from "./logRunModal.tsx";

vi.mock("react-i18next", () => ({
  useTranslation: () => ({ t: (key: string) => key, i18n: { language: "en" } }),
}));

vi.mock("../../../../components/codelist.ts", async importOriginal => ({
  ...(await importOriginal<typeof import("../../../../components/codelist.ts")>()),
  useCodelists: () => ({ data: [] }),
}));

vi.mock("./logFilesTable.tsx", () => ({ LogFileTable: () => null }));

const logRun: LogRun = {
  id: 7,
  boreholeId: 42,
  tmpId: "7",
  runNumber: "3.2",
  fromDepth: 270,
  toDepth: 525,
  logFiles: [],
};

const renderModal = (editingEnabled: boolean) =>
  render(
    <EditStateContext.Provider value={{ editingEnabled, setEditingEnabled: () => {} }}>
      <LogRunModal logRun={logRun} updateLogRun={vi.fn()} runs={[logRun]} />
    </EditStateContext.Provider>,
  );

const input = (fieldName: string) =>
  document.querySelector<HTMLInputElement>(`[data-cy="${fieldName}-formInput"] input`)!;

const flushPromises = () => new Promise(resolve => setTimeout(resolve, 0));

const buttonLabels = () => screen.getAllByRole("button").map(button => button.textContent);

describe("LogRunModal", { timeout: 30_000 }, () => {
  afterEach(() => {
    cleanup();
  });

  it("offers only cancel when the borehole is not being edited", () => {
    renderModal(false);

    expect(buttonLabels()).toEqual(["Cancel"]);
  });

  it("offers cancel and apply while the borehole is being edited", () => {
    renderModal(true);

    expect(buttonLabels()).toEqual(expect.arrayContaining(["Cancel", "Apply"]));
  });

  it("shows no errors after clicking through the fields when the borehole is not being edited", async () => {
    renderModal(false);

    for (const fieldName of ["runNumber", "fromDepth", "toDepth"]) {
      fireEvent.focus(input(fieldName));
      // Validation on blur is asynchronous, so it is given a turn to settle.
      await act(async () => {
        fireEvent.blur(input(fieldName));
        await flushPromises();
      });
    }

    for (const fieldName of ["runNumber", "fromDepth", "toDepth"]) {
      expect(input(fieldName), fieldName).toHaveAttribute("aria-invalid", "false");
    }
  });
});
