import { saveForm } from "../helpers/buttonHelpers";
import {
  checkAllVisibleRows,
  checkRowWithText,
  showTableAndWaitForData,
  waitForTableData,
} from "../helpers/dataGridHelpers";
import {
  evaluateInput,
  evaluateMultiSelect,
  evaluateSelect,
  evaluateYesNoSelect,
  setInput,
  setSelect,
  toggleMultiSelect,
} from "../helpers/formHelpers";
import {
  createBorehole,
  giveAdminUser1workgroup,
  giveAdminUser2workgroups,
  goToDetailRouteAndAcceptTerms,
  goToRouteAndAcceptTerms,
  startBoreholeEditing,
} from "../helpers/testHelpers";

function createBoreholes() {
  createBorehole({ originalName: "AAA_NINTIC", name: "AAA_NINTIC" }).as("borehole_id_1");
  createBorehole({ originalName: "AAA_LOMONE", name: "AAA_LOMONE" }).as("borehole_id_2");
}

function startBulkEditing() {
  // select the boreholes for bulk edit
  cy.get('[data-cy="borehole-table"]').within(() => {
    checkRowWithText("AAA_NINTIC");
    checkRowWithText("AAA_LOMONE");
  });
  cy.contains("button", "Bulk editing").click();
}

function expandBulkEditAccordion(title: string) {
  cy.contains('[data-cy="bulk-edit-accordion"]', title).find(".MuiAccordionSummary-root").click();
}

describe("Test the borehole bulk edit feature.", () => {
  it("opens the bulk edit dialog with all boreholes selected", () => {
    giveAdminUser1workgroup();
    goToRouteAndAcceptTerms(`/`);
    showTableAndWaitForData();
    checkAllVisibleRows();
    cy.contains("button", "Bulk editing").click({ force: true });
    cy.get("h1").should("have.text", "Bulk editing");
  });

  it("displays workgroup accordion only if user has permission for more than one workgroup", () => {
    giveAdminUser1workgroup();
    goToRouteAndAcceptTerms("/");
    showTableAndWaitForData();
    checkAllVisibleRows();
    cy.contains("button", "Bulk editing").click({ force: true });
    // With a single workgroup the workgroup accordion is hidden, leaving 21 of the 22 fields.
    cy.get("[data-cy='bulk-edit-accordion']").should("have.length", 21);

    giveAdminUser2workgroups();
    goToRouteAndAcceptTerms(`/`);
    // The overview restores the table opened above from the session, so clicking "Show table" would close it again.
    waitForTableData();
    checkAllVisibleRows();
    cy.contains("button", "Bulk editing").click({ force: true });

    cy.get('[data-cy="bulk-edit-accordion"]').should("have.length", 22);
    cy.get(".MuiAccordionSummary-expandIconWrapper").click({ multiple: true, force: true });

    cy.get('[data-cy="workgroup-formSelect"]').should("have.length", 1);
    cy.get('[data-cy="workgroup-formSelect"]').each(el => {
      cy.wrap(el).scrollIntoView();
      cy.wrap(el).click();
      cy.get('[role="option"]').eq(0).click({ force: true });
    });
  });

  it("fills all bulkedit fields and saves.", () => {
    createBoreholes();
    goToRouteAndAcceptTerms(`/`);
    showTableAndWaitForData();
    startBulkEditing();

    // select all bulk edit fields and insert values
    cy.get('[data-cy="bulk-edit-accordion"] .MuiAccordionSummary-expandIconWrapper').click({
      multiple: true,
      force: true,
    });

    cy.get('[data-cy$="-formInput"] input[type=text]:not([inputmode="decimal"])').should("have.length", 1);
    cy.get('[data-cy$="-formInput"] input[type=text]:not([inputmode="decimal"])').each(($input, index) => {
      cy.wrap($input).scrollIntoView();
      cy.wrap($input).clear();
      cy.wrap($input).type(`A${index}`);
    });

    cy.get('input[type="date"]').should("have.length", 1);
    cy.get('input[type="date"]').each($input => {
      cy.wrap($input).clear();
      cy.wrap($input).type("2024-09-25");
    });

    cy.get('input[type="date"]')
      .should("have.length", 1)
      .each($input => {
        cy.wrap($input).should("have.value", "2024-09-25");
      });

    cy.get('input[inputmode="decimal"]').should("have.length", 3);
    cy.get('input[inputmode="decimal"]').each(($input, index) => {
      cy.wrap($input).scrollIntoView();
      cy.wrap($input).clear();
      cy.wrap($input).type(`${index}`);
    });

    cy.get('[role="combobox"]').each(el => {
      cy.wrap(el).scrollIntoView();
      cy.wrap(el).click();
      cy.get('li[role="option"]').last().click();
    });

    saveForm();
    cy.wait("@bulk-edit").its("response.statusCode").should("eq", 200);

    // check if form was reset after saving
    startBulkEditing();
    cy.get('[data-cy="bulk-edit-accordion"] .MuiAccordionSummary-expandIconWrapper').click({
      multiple: true,
      force: true,
    });

    cy.get('[data-cy$="-formInput"] input[type=text]:not([inputmode="decimal"])').should("have.length", 1);
    cy.get('[data-cy$="-formInput"] input[type=text]:not([inputmode="decimal"])').each($input => {
      cy.wrap($input).scrollIntoView();
      cy.wrap($input).should("have.value", "");
    });

    cy.get('input[type="date"]').should("have.length", 1);
    cy.get('input[type="date"]').each($input => {
      cy.wrap($input).scrollIntoView();
      cy.wrap($input).should("have.value", "");
    });

    cy.get('input[inputmode="decimal"]').should("have.length", 3);
    cy.get('input[inputmode="decimal"]').each($input => {
      cy.wrap($input).scrollIntoView();
      cy.wrap($input).should("have.value", "");
    });

    cy.get('[data-cy$="-formSelect"] input[type=text]').should("have.length", 15);
    cy.get('[data-cy$="-formSelect"] input[type=text]').each($input => {
      cy.wrap($input).scrollIntoView();
      cy.wrap($input).should("have.value", "");
    });
    evaluateMultiSelect("sourceType", []);
  });

  it("can reset bulkedit fields", () => {
    createBoreholes();
    giveAdminUser2workgroups();
    goToRouteAndAcceptTerms(`/`);
    showTableAndWaitForData();
    startBulkEditing();

    cy.get(".MuiAccordionSummary-expandIconWrapper").click({ multiple: true, force: true });
    setInput("projectName", "new name");
    setSelect("workgroup", 1);
    setSelect("restriction", 2);
    setSelect("nationalInterest", 0);

    let visibleCount = 0;

    // expect 4 visible reset buttons
    cy.get('[data-cy="bulk-edit-reset-button"]').each(button => {
      cy.wrap(button).scrollIntoView();
      cy.wrap(button).then($el => {
        if ($el.css("visibility") !== "hidden") {
          visibleCount += 1;
        }
      });
    });
    cy.then(() => {
      expect(visibleCount).to.equal(4);
    });

    cy.get("h6").contains("Project name").scrollIntoView();
    evaluateInput("projectName", "new name");
    evaluateSelect("restriction", "restricted until");
    evaluateSelect("workgroup", "Blue");
    evaluateSelect("nationalInterest", "yes");

    cy.get('[data-cy="bulk-edit-reset-button"]').click({ multiple: true, force: true });
    cy.get("h6").contains("Project name").scrollIntoView();
    evaluateInput("projectName", "");
    evaluateSelect("restriction", "");
    evaluateSelect("workgroup", "");
    evaluateSelect("nationalInterest", "");
  });

  it("bulk edits core repository stored and source types", () => {
    createBoreholes();
    goToRouteAndAcceptTerms(`/`);
    showTableAndWaitForData();
    startBulkEditing();
    expandBulkEditAccordion("Stored in the drill core repository");
    expandBulkEditAccordion("Source document type");

    setSelect("coreRepositoryStored", 0);
    toggleMultiSelect("sourceType", [2]);
    evaluateMultiSelect("sourceType", ["borehole profile"]);
    saveForm();
    cy.wait("@bulk-edit").its("response.statusCode").should("eq", 200);

    cy.get("@borehole_id_2").then(id => {
      goToDetailRouteAndAcceptTerms(`/${id}/borehole`);
      evaluateYesNoSelect("coreRepositoryStored", "yes");
      evaluateMultiSelect("sourceTypeCodelistIds", ["borehole profile"]);
    });
  });

  it("leaves source types untouched when the multi-select is emptied", () => {
    createBoreholes();
    goToRouteAndAcceptTerms(`/`);
    showTableAndWaitForData();
    startBulkEditing();
    expandBulkEditAccordion("Source document type");

    const sourceTypeResetButton = () =>
      cy.contains('[data-cy="bulk-edit-accordion"]', "Source document type").find('[data-cy="bulk-edit-reset-button"]');

    toggleMultiSelect("sourceType", [2]);
    sourceTypeResetButton().should("have.css", "visibility", "visible");
    cy.get('[data-cy="save-button"]').should("be.enabled");

    toggleMultiSelect("sourceType", [0]);
    evaluateMultiSelect("sourceType", []);
    sourceTypeResetButton().should("have.css", "visibility", "hidden");
    cy.get('[data-cy="save-button"]').should("be.disabled");
  });

  it("cannot select locked boreholes for bulk edit", () => {
    createBorehole({ originalName: "AAA_JUNIORSOUFFLE", name: "AAA_JUNIORSOUFFLE" }).as("borehole_id");
    cy.get("@borehole_id").then(id => {
      goToDetailRouteAndAcceptTerms(`/${id}/borehole`);
      startBoreholeEditing();
      goToRouteAndAcceptTerms(`/`);
      showTableAndWaitForData();
      cy.contains(".MuiDataGrid-row", "AAA_JUNIORSOUFFLE")
        .find('.MuiCheckbox-root input[type="checkbox"]')
        .should("be.disabled");
    });
  });
});
