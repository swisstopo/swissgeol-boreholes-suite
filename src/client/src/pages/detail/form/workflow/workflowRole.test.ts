import { Role } from "@swissgeol/ui-core";
import { describe, expect, it } from "vitest";
import { UserWorkgroupRole, Workgroup } from "../../../../api/generated";
import {
  canPublishInWorkgroup,
  canViewWorkflow,
  getWorkflowRoleInWorkgroup,
  getWorkgroupsToMoveInto,
} from "./workflowRole.ts";

const workgroupRoles: UserWorkgroupRole[] = [
  { userId: 7, workgroupId: 1, role: "Editor" },
  { userId: 7, workgroupId: 2, role: "Publisher" },
  { userId: 7, workgroupId: 3, role: "Reviewer" },
  { userId: 7, workgroupId: 4, role: "Reader" },
  { userId: 7, workgroupId: 5 },
];

describe("getWorkflowRoleInWorkgroup", () => {
  it("uses the role in the given workgroup, not the highest role across workgroups", () => {
    expect(getWorkflowRoleInWorkgroup(workgroupRoles, 1)).toBe(Role.Editor);
  });

  it("maps each role to its workflow role", () => {
    expect(getWorkflowRoleInWorkgroup(workgroupRoles, 2)).toBe(Role.Publisher);
    expect(getWorkflowRoleInWorkgroup(workgroupRoles, 3)).toBe(Role.Reviewer);
    expect(getWorkflowRoleInWorkgroup(workgroupRoles, 4)).toBe(Role.Reader);
  });

  it("falls back to reader without a role in the workgroup", () => {
    expect(getWorkflowRoleInWorkgroup(workgroupRoles, 5)).toBe(Role.Reader);
    expect(getWorkflowRoleInWorkgroup(workgroupRoles, 99)).toBe(Role.Reader);
    expect(getWorkflowRoleInWorkgroup(undefined, 1)).toBe(Role.Reader);
  });
});

describe("canViewWorkflow", () => {
  const user = { isAdmin: false, workgroupRoles };

  it("lets editors, reviewers and publishers of the workgroup view the status", () => {
    expect(canViewWorkflow(user, 1)).toBe(true);
    expect(canViewWorkflow(user, 2)).toBe(true);
    expect(canViewWorkflow(user, 3)).toBe(true);
  });

  it("hides the status from readers and users without a role in the workgroup", () => {
    expect(canViewWorkflow(user, 4)).toBe(false);
    expect(canViewWorkflow(user, 5)).toBe(false);
    expect(canViewWorkflow(user, 99)).toBe(false);
    expect(canViewWorkflow(undefined, 1)).toBe(false);
  });

  it("lets admins view the status of every workgroup", () => {
    expect(canViewWorkflow({ isAdmin: true, workgroupRoles: [] }, 99)).toBe(true);
  });
});

describe("canPublishInWorkgroup", () => {
  const user = { isAdmin: false, workgroupRoles };

  it("lets only publishers of the workgroup publish", () => {
    expect(canPublishInWorkgroup(user, 2)).toBe(true);
    expect(canPublishInWorkgroup(user, 1)).toBe(false);
    expect(canPublishInWorkgroup(user, 3)).toBe(false);
    expect(canPublishInWorkgroup(user, 4)).toBe(false);
    expect(canPublishInWorkgroup(undefined, 2)).toBe(false);
  });

  it("lets admins publish in every workgroup", () => {
    expect(canPublishInWorkgroup({ isAdmin: true, workgroupRoles: [] }, 99)).toBe(true);
  });
});

describe("getWorkgroupsToMoveInto", () => {
  const workgroup = (id: number, isDisabled = false): Workgroup => ({ id, name: `Workgroup ${id}`, isDisabled });
  const current = workgroup(1);
  const user = {
    workgroupRoles: [
      { userId: 7, workgroupId: 1, role: "Editor", workgroup: current },
      { userId: 7, workgroupId: 2, role: "Editor", workgroup: workgroup(2) },
      { userId: 7, workgroupId: 3, role: "Reviewer", workgroup: workgroup(3) },
      { userId: 7, workgroupId: 4, role: "Publisher", workgroup: workgroup(4) },
      { userId: 7, workgroupId: 5, role: "Reader", workgroup: workgroup(5) },
      { userId: 7, workgroupId: 6, role: "Publisher", workgroup: workgroup(6, true) },
    ] satisfies UserWorkgroupRole[],
  };
  const ids = (workgroups: Workgroup[]) => workgroups.map(w => w.id);

  it("offers a draft every enabled workgroup where the user is at least editor", () => {
    expect(ids(getWorkgroupsToMoveInto(user, "Draft", current))).toEqual([1, 2, 3, 4]);
  });

  it("offers a borehole in review only the workgroups where the user is at least reviewer", () => {
    expect(ids(getWorkgroupsToMoveInto(user, "InReview", current))).toEqual([1, 3, 4]);
  });

  it("treats a borehole without a status as a draft", () => {
    expect(ids(getWorkgroupsToMoveInto(user, undefined, current))).toEqual([1, 2, 3, 4]);
  });

  it("lists the current workgroup first, also when the user could not move a borehole into it", () => {
    expect(ids(getWorkgroupsToMoveInto(user, "Draft", workgroup(9, true)))).toEqual([9, 1, 2, 3, 4]);
  });

  it("offers only the current workgroup while the user is unknown", () => {
    expect(ids(getWorkgroupsToMoveInto(undefined, "Draft", current))).toEqual([1]);
  });
});
