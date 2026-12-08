import { getRoleForStatus, getRoleIndex, Role, WorkflowStatus } from "@swissgeol/ui-core";
import {
  Role as GeneratedRole,
  WorkflowStatus as GeneratedWorkflowStatus,
  User,
  UserWorkgroupRole,
  Workgroup,
} from "../../../../api/generated";

type WorkflowUser = Pick<User, "isAdmin" | "workgroupRoles">;

const toWorkflowRole = (role: GeneratedRole | undefined): Role => (role ? Role[role] : Role.Reader);

// A user holds one role per workgroup, and only the role in the borehole's workgroup grants rights on it.
export const getWorkflowRoleInWorkgroup = (
  workgroupRoles: UserWorkgroupRole[] | undefined,
  workgroupId: number,
): Role => toWorkflowRole(workgroupRoles?.find(workgroupRole => workgroupRole.workgroupId === workgroupId)?.role);

// Every editor of the workgroup can view the status, also in statuses they cannot change.
export const canViewWorkflow = (user: WorkflowUser | undefined, workgroupId: number): boolean =>
  user?.isAdmin === true || getWorkflowRoleInWorkgroup(user?.workgroupRoles, workgroupId) !== Role.Reader;

export const canPublishInWorkgroup = (user: WorkflowUser | undefined, workgroupId: number): boolean =>
  user?.isAdmin === true || getWorkflowRoleInWorkgroup(user?.workgroupRoles, workgroupId) === Role.Publisher;

// A moved borehole keeps its status, so only enabled workgroups where the user holds the role that status needs are
// offered; a borehole without a status counts as a draft, as on the server. Admins get the same list as everyone else.
// The current workgroup comes first, also when it could not be picked as a target, so the field can show it.
export const getWorkgroupsToMoveInto = (
  user: Pick<User, "workgroupRoles"> | undefined,
  status: GeneratedWorkflowStatus | undefined,
  currentWorkgroup: Workgroup,
): Workgroup[] => {
  const requiredRoleIndex = getRoleIndex(getRoleForStatus(status ? WorkflowStatus[status] : WorkflowStatus.Draft));
  const targets = (user?.workgroupRoles ?? [])
    .filter(workgroupRole => getRoleIndex(toWorkflowRole(workgroupRole.role)) >= requiredRoleIndex)
    .map(workgroupRole => workgroupRole.workgroup)
    .filter(
      (workgroup): workgroup is Workgroup => workgroup?.isDisabled === false && workgroup.id !== currentWorkgroup.id,
    );
  return [currentWorkgroup, ...targets];
};
