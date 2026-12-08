// sgc-workflow fixes its tabs column at 650px in its shadow root and offers no part or variable to change that.
// While the history tab is open, this rule lets the column shrink to the width of its tab headers, which depends on the
// language (about 325px in German, 412px in Italian). The review and approval tabs keep 650px, because their tables
// split rows when narrower. The rule outranks the component's own one, which comes in a later sheet.
const shrinkableHistoryCss = ":host sgc-tabs:has(> #history:not([hidden])) { flex: 0 1 650px; min-width: auto; }";

/**
 * Lets the tabs column of an sgc-workflow shrink while its history tab is open, so the workflow fits beside the PDF
 * panel. The review and approval tabs keep their full width. Pass it as the ref of SgcWorkflow.
 */
export const allowWorkflowHistoryToShrink = (workflowElement: HTMLElement | null) => {
  const shadowRoot = workflowElement?.shadowRoot;
  if (!shadowRoot) return;
  const sheet = new CSSStyleSheet();
  sheet.replaceSync(shrinkableHistoryCss);
  shadowRoot.adoptedStyleSheets = [...shadowRoot.adoptedStyleSheets, sheet];
};
