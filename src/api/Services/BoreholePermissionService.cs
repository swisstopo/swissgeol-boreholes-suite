using BDMS.Models;
using Microsoft.EntityFrameworkCore;

namespace BDMS.Services;

/// <inheritdoc cref="IBoreholePermissionService" />
public class BoreholePermissionService(BdmsContext context, ILogger<BoreholePermissionService> logger, TimeProvider timeProvider) : IBoreholePermissionService
{
    internal const int LockTimeoutInMinutes = 60;

    private readonly BdmsContext context = context;
    private readonly ILogger<BoreholePermissionService> logger = logger;
    private readonly TimeProvider timeProvider = timeProvider;

    /// <inheritdoc />
    public async Task<bool> HasUserRoleOnWorkgroupAsync(string? subjectId, int? workgroupId, Role expectedRole)
    {
        var user = await GetUserWithWorkgroupRolesAsync(subjectId).ConfigureAwait(false);
        return HasUserRoleOnWorkgroup(user, workgroupId, expectedRole);
    }

    internal bool HasUserRoleOnWorkgroup(User user, int? workgroupId, Role expectedRole)
    {
        return user.IsAdmin || HasUserSpecificRoleOnWorkgroup(user, workgroupId, expectedRole);
    }

    /// <summary>
    /// Returns whether the <paramref name="user"/> holds, in the workgroup with <paramref name="workgroupId"/>, the role that
    /// editing a borehole in the <paramref name="status"/> requires. Admins hold every role. Locks are not considered.
    /// </summary>
    internal static bool HasRoleToEditInWorkgroup(User user, WorkflowStatus status, int? workgroupId)
        => user.IsAdmin || HasUserSpecificRoleToEdit(user, status, workgroupId);

    /// <summary>
    /// Returns whether the <paramref name="user"/> may move the <paramref name="borehole"/> into the workgroup with
    /// <paramref name="targetWorkgroupId"/>. A moved borehole keeps its workflow status, so the user needs the role that
    /// editing it in its status requires in the target workgroup. A borehole without a workflow counts as a draft.
    /// </summary>
    internal static bool CanMoveBoreholeIntoWorkgroup(User user, Borehole borehole, int? targetWorkgroupId)
        => HasRoleToEditInWorkgroup(user, borehole.Workflow?.Status ?? WorkflowStatus.Draft, targetWorkgroupId);

    /// <summary>
    /// Returns whether the <paramref name="user"/> holds, in the workgroup with <paramref name="workgroupId"/>, at least the role
    /// <see cref="EditPermissionsStatusRoleMap"/> requires to edit a borehole in the <paramref name="status"/>. A status without a
    /// required role is not editable with any workgroup role. Admin rights are not considered.
    /// </summary>
    private static bool HasUserSpecificRoleToEdit(User user, WorkflowStatus status, int? workgroupId)
        => EditPermissionsStatusRoleMap.GetValueOrDefault(status) is Role requiredRole
            && HasUserSpecificRoleOnWorkgroup(user, workgroupId, requiredRole);

    /// <inheritdoc />
    public async Task<bool> CanViewBoreholeAsync(string? subjectId, int? boreholeId)
    {
        var user = await GetUserWithWorkgroupRolesAsync(subjectId).ConfigureAwait(false);
        var borehole = await GetBoreholeAsync(boreholeId).ConfigureAwait(false);
        if (borehole is null) return false;
        return CanViewBorehole(user, borehole);
    }

    internal bool CanViewBorehole(User user, Borehole borehole)
    {
        return user.IsAdmin || HasViewPermission(user, borehole);
    }

    /// <inheritdoc />
    public async Task<bool> CanEditBoreholeAsync(string? subjectId, int? boreholeId)
    {
        var user = await GetUserWithWorkgroupRolesAsync(subjectId).ConfigureAwait(false);
        var borehole = await GetBoreholeAsync(boreholeId).ConfigureAwait(false);
        if (borehole is null) return false;
        return CanEditBorehole(user, borehole);
    }

    /// <inheritdoc />
    public async Task<bool> CanManageBoreholeAsync(string? subjectId, int? boreholeId)
    {
        var user = await GetUserWithWorkgroupRolesAsync(subjectId).ConfigureAwait(false);
        var borehole = await GetBoreholeAsync(boreholeId).ConfigureAwait(false);
        if (borehole is null) return false;
        return CanManageBorehole(user, borehole);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<int>> GetBoreholeIdsUserCannotViewAsync(string? subjectId, IReadOnlyCollection<int> boreholeIds)
        => GetUnauthorizedBoreholeIdsAsync(subjectId, boreholeIds, LoadBoreholeWorkgroupsAsync, CanViewBorehole);

    /// <inheritdoc />
    public Task<IReadOnlyList<int>> GetBoreholeIdsUserCannotEditAsync(string? subjectId, IReadOnlyCollection<int> boreholeIds)
        => GetUnauthorizedBoreholeIdsAsync(subjectId, boreholeIds, LoadBoreholesWithWorkflowAsync, CanEditBorehole);

    /// <inheritdoc />
    public Task<IReadOnlyList<int>> GetBoreholeIdsUserCannotMoveAsync(string? subjectId, IReadOnlyCollection<int> boreholeIds, int? targetWorkgroupId)
        => GetUnauthorizedBoreholeIdsAsync(
            subjectId,
            boreholeIds,
            LoadBoreholesWithWorkflowAsync,
            (user, borehole) => CanMoveBoreholeIntoWorkgroup(user, borehole, targetWorkgroupId));

    /// <inheritdoc />
    public Task<IReadOnlyList<int>> GetBoreholeIdsUserCannotManageAsync(string? subjectId, IReadOnlyCollection<int> boreholeIds)
        => GetUnauthorizedBoreholeIdsAsync(subjectId, boreholeIds, LoadBoreholesWithWorkflowAsync, CanManageBorehole);

    /// <summary>
    /// Shared batch permission gate: loads the user and all referenced boreholes once, then evaluates
    /// <paramref name="isAuthorized"/> in memory. Mirrors the single-id checks, so a borehole id that does not
    /// exist is treated as unauthorized (the per-id checks return <see langword="false"/> for a missing borehole).
    /// </summary>
    /// <param name="subjectId">The <see cref="User.SubjectId"/> of the current user.</param>
    /// <param name="boreholeIds">The <see cref="Borehole.Id"/>s to check.</param>
    /// <param name="loadBoreholesById">Loads the boreholes with the distinct ids, keyed by id, with every property <paramref name="isAuthorized"/> reads.</param>
    /// <param name="isAuthorized">Decides whether the user is allowed to act on one borehole.</param>
    private async Task<IReadOnlyList<int>> GetUnauthorizedBoreholeIdsAsync(
        string? subjectId,
        IReadOnlyCollection<int> boreholeIds,
        Func<List<int>, Task<Dictionary<int, Borehole>>> loadBoreholesById,
        Func<User, Borehole, bool> isAuthorized)
    {
        var distinctIds = boreholeIds.Distinct().ToList();
        var user = await GetUserWithWorkgroupRolesAsync(subjectId).ConfigureAwait(false);
        var boreholesById = await loadBoreholesById(distinctIds).ConfigureAwait(false);

        return distinctIds
            .Where(id => !boreholesById.TryGetValue(id, out var borehole) || !isAuthorized(user, borehole))
            .ToList();
    }

    /// <summary>
    /// Determines if a user can manage a borehole. "Manage" is the broader permission check
    /// that ignores the current workflow status, unlike <see cref="CanEditBorehole"/> which
    /// blocks edits on Reviewed/Published boreholes. This is used for operations such as
    /// changing workflow status, deleting, or updating tab statuses.
    /// </summary>
    /// <param name="user">The user attempting to manage the borehole.</param>
    /// <param name="borehole">The borehole to be managed.</param>
    /// <returns>True if the user can manage the borehole; otherwise, false.</returns>
    internal bool CanManageBorehole(User user, Borehole borehole)
    {
        return IsBoreholeEditableByUser(user, borehole);
    }

    /// <summary>
    /// Determines if a user can edit a borehole.
    /// This checks if the borehole is not in Reviewed or Published status,
    /// and if the user has appropriate permissions to edit the borehole.
    /// </summary>
    /// <param name="user">The user attempting to edit the borehole.</param>
    /// <param name="borehole">The borehole to be edited.</param>
    /// <returns>True if the user can edit the borehole; otherwise, false.</returns>
    internal bool CanEditBorehole(User user, Borehole borehole)
    {
        var isReviewedOrPublished = borehole.Workflow?.Status is WorkflowStatus.Reviewed or WorkflowStatus.Published;
        if (isReviewedOrPublished)
        {
            return false;
        }

        return IsBoreholeEditableByUser(user, borehole);
    }

    /// <summary>
    /// Determines if a borehole can be edited by the specified user.
    /// Checks if the user has admin privileges, if the borehole is not locked by another user,
    /// and if the user has both view and edit permissions for the borehole.
    /// </summary>
    /// <param name="user">The user attempting to edit the borehole.</param>
    /// <param name="borehole">The borehole to be edited.</param>
    /// <returns>True if the borehole can be edited by the user; otherwise, false.</returns>
    private bool IsBoreholeEditableByUser(User user, Borehole borehole)
    {
        if (user.IsAdmin)
        {
            return true;
        }

        return !IsBoreholeLocked(user, borehole)
            && HasViewPermission(user, borehole)
            && HasEditPermission(user, borehole);
    }

    private static bool HasUserSpecificRoleOnWorkgroup(User user, int? workgroupId, Role expectedRole)
    {
        var workgroupRoles = user.WorkgroupRoles ?? Enumerable.Empty<UserWorkgroupRole>();
        var hasAtLeastExpectedRole = workgroupRoles.Any(x => x.WorkgroupId == workgroupId && (int)x.Role >= (int)expectedRole);

        return hasAtLeastExpectedRole;
    }

    private static bool HasUserAnyRoleOnWorkgroup(User user, int? workgroupId)
    {
        var userWorkgroupRoles = user.WorkgroupRoles ?? Enumerable.Empty<UserWorkgroupRole>();
        var hasAnyRoleOnWorkgroup = userWorkgroupRoles.Any(x => x.WorkgroupId == workgroupId);

        return hasAnyRoleOnWorkgroup;
    }

    private bool HasViewPermission(User user, Borehole borehole)
    {
        var hasAnyRoleOnWorkgroup = HasUserAnyRoleOnWorkgroup(user, borehole.WorkgroupId);
        if (!hasAnyRoleOnWorkgroup)
        {
            logger.LogWarning("User with SubjectId <{SubjectId}> lacks the permission to view BoreholeId <{BoreholeId}>.", user.SubjectId, borehole.Id);
            return false;
        }

        return true;
    }

    /// <summary>
    /// Checks whether the <paramref name="user"/> has permissions to edit the <paramref name="borehole"/>.
    /// "Permission to edit" refers to the user having the <see cref="Role"/> on the <see cref="Workgroup"/> of the <see cref="Borehole"/>, which has permission to
    /// change the borehole with the current <see cref="Workflow.Status"/>.
    /// </summary>
    private bool HasEditPermission(User user, Borehole borehole)
    {
        if (borehole.Workflow == null)
        {
            logger.LogWarning("User with SubjectId <{SubjectId}> attempted to edit BoreholeId <{BoreholeId}>, but it has no workflow.", user.SubjectId, borehole.Id);
            return false;
        }

        if (!HasUserSpecificRoleToEdit(user, borehole.Workflow.Status, borehole.WorkgroupId))
        {
            logger.LogWarning("User with SubjectId <{SubjectId}> lacks the required role to edit BoreholeId <{BoreholeId}>.", user.SubjectId, borehole.Id);
            return false;
        }

        return true;
    }

    private bool IsBoreholeLocked(User user, Borehole borehole)
    {
        if (borehole.Locked.HasValue && borehole.Locked.Value.AddMinutes(LockTimeoutInMinutes) > timeProvider.GetUtcNow() && borehole.LockedById != user.Id)
        {
            var lockedUserFullName = $"{borehole.LockedBy?.FirstName} {borehole.LockedBy?.LastName}";
            logger.LogWarning("Current user with subject_id <{SubjectId}> tried to edit borehole with id <{BoreholeId}>, but the borehole is locked by user <{LockedByUserName}>.", user.Id, borehole.Id, lockedUserFullName);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Loads only the id and workgroup of each borehole, the two properties <see cref="CanViewBorehole"/> reads.
    /// An export checks the view permission for thousands of boreholes it has already loaded itself, so loading
    /// full entities here a second time would double its database work.
    /// </summary>
    private Task<Dictionary<int, Borehole>> LoadBoreholeWorkgroupsAsync(List<int> boreholeIds)
    {
        return context.Boreholes
            .AsNoTracking()
            .Where(b => boreholeIds.Contains(b.Id))
            .Select(b => new Borehole { Id = b.Id, WorkgroupId = b.WorkgroupId })
            .ToDictionaryAsync(b => b.Id);
    }

    private Task<Dictionary<int, Borehole>> LoadBoreholesWithWorkflowAsync(List<int> boreholeIds)
    {
        return context.Boreholes
            .Include(b => b.Workflow)
            .AsNoTracking()
            .Where(b => boreholeIds.Contains(b.Id))
            .ToDictionaryAsync(b => b.Id);
    }

    private async Task<Borehole?> GetBoreholeAsync(int? boreholeId)
    {
        return await context.Boreholes
            .Include(b => b.Workflow)
            .AsNoTracking()
            .SingleOrDefaultAsync(b => b.Id == boreholeId)
            .ConfigureAwait(false);
    }

    private async Task<User> GetUserWithWorkgroupRolesAsync(string? subjectId)
    {
        return await context.Users
            .Include(u => u.WorkgroupRoles)
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.SubjectId == subjectId)
            .ConfigureAwait(false) ?? throw new InvalidOperationException($"Current user with subjectId <{subjectId}> does not exist.");
    }

    /// <summary>
    /// Maps workflow statuses to the minimum role required to edit a borehole in that status.
    /// Roles have a hierarchical relationship (Publisher > Reviewer > Editor > Reader),
    /// where a higher role includes all permissions of lower roles.
    ///
    /// This mapping defines which role is needed to edit a borehole based on its current workflow status:
    /// - Draft: Requires at least Editor role
    /// - InReview: Requires at least Reviewer role
    /// - Reviewed: Requires at least Reviewer role
    /// - Published: Requires Publisher role.
    /// </summary>
    internal static readonly Dictionary<WorkflowStatus, Role?> EditPermissionsStatusRoleMap = new()
    {
        { WorkflowStatus.Draft, Role.Editor },
        { WorkflowStatus.InReview, Role.Reviewer },
        { WorkflowStatus.Reviewed, Role.Reviewer },
        { WorkflowStatus.Published, Role.Publisher },
    };
}
