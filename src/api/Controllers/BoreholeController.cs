using BDMS.Authentication;
using BDMS.Models;
using BDMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Features;
using NetTopologySuite.Geometries;
using System.Collections.ObjectModel;
using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace BDMS.Controllers;

[ApiController]
[Route("api/v{version:apiVersion}/[controller]")]
public class BoreholeController : BoreholeControllerBase<Borehole>
{
    private readonly IFilterService filterService;

    public BoreholeController(BdmsContext context, ILogger<BoreholeController> logger, IBoreholePermissionService boreholePermissionService, IFilterService filterService)
    : base(context, logger, boreholePermissionService)
    {
        this.filterService = filterService;
    }

    /// <inheritdoc />
    [Authorize(Policy = PolicyNames.Viewer)]
    public async override Task<ActionResult<Borehole>> CreateAsync(Borehole entity)
    {
        entity.Workflow = new Workflow
        {
            ReviewedTabs = new(),
            PublishedTabs = new(),
        };

        var subjectId = HttpContext.GetUserSubjectId();

        if (!await CanEditInWorkgroupAsync(subjectId, entity.WorkgroupId).ConfigureAwait(false))
        {
            return Unauthorized();
        }

        if (entity.Id > 0)
        {
            var errorMessage = "You cannot create a new borehole with a defined Id.";
            Logger?.LogError(errorMessage);
            return Problem(errorMessage);
        }

        var invalidSourceTypeIds = await GetInvalidSourceTypeCodelistIdsAsync(entity.SourceTypeCodelistIds).ConfigureAwait(false);
        if (invalidSourceTypeIds.Count > 0)
        {
            return InvalidSourceTypeCodelistIdsBadRequest(invalidSourceTypeIds);
        }

        if (entity.SourceTypeCodelistIds != null)
        {
            entity.SyncSourceTypeCodes(entity.SourceTypeCodelistIds);
        }

        await Context.AddAsync(entity).ConfigureAwait(false);
        try
        {
            await Context.UpdateChangeInformationAndSaveChangesAsync(HttpContext).ConfigureAwait(false);
            return Ok(entity);
        }
        catch (Exception ex)
        {
            var errorMessage = "An error occurred while saving the entity changes.";
            Logger?.LogError(ex, errorMessage);
            return Problem(errorMessage);
        }
    }

    /// <inheritdoc />
    [Authorize(Policy = PolicyNames.Viewer)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async override Task<ActionResult<Borehole>> EditAsync(Borehole entity)
    {
        if (entity == null)
        {
            return BadRequest(ModelState);
        }

        var existingBorehole = await Context.Boreholes
            .Include(b => b.BoreholeCodelists)
            .Include(b => b.BoreholeSourceTypeCodes)
            .Include(b => b.Workflow.ReviewedTabs)
            .Include(b => b.Workflow.PublishedTabs)
            .SingleOrDefaultAsync(l => l.Id == entity.Id)
            .ConfigureAwait(false);

        if (existingBorehole == null)
        {
            return NotFound();
        }

        var subjectId = HttpContext.GetUserSubjectId();

        // Check if associated borehole is locked or user has permissions
        if (!await BoreholePermissionService.CanEditBoreholeAsync(subjectId, existingBorehole.Id).ConfigureAwait(false)) return Unauthorized();

        // Moving the borehole to another workgroup additionally requires edit rights on the TARGET workgroup.
        var movesWorkgroup = entity.WorkgroupId != existingBorehole.WorkgroupId;
        if (movesWorkgroup)
        {
            var unmovableBoreholeIds = await BoreholePermissionService
                .GetBoreholeIdsUserCannotMoveAsync(subjectId, [existingBorehole.Id], entity.WorkgroupId)
                .ConfigureAwait(false);
            if (unmovableBoreholeIds.Count > 0) return Unauthorized();
        }

        var invalidSourceTypeIds = await GetInvalidSourceTypeCodelistIdsAsync(entity.SourceTypeCodelistIds).ConfigureAwait(false);
        if (invalidSourceTypeIds.Count > 0)
        {
            return InvalidSourceTypeCodelistIdsBadRequest(invalidSourceTypeIds);
        }

        if (movesWorkgroup && entity.WorkgroupId is int targetWorkgroupId
            && !await TryMoveToWorkgroupAsync([existingBorehole], targetWorkgroupId).ConfigureAwait(false))
        {
            return NotFound($"Workgroup with id {targetWorkgroupId} not found.");
        }

        var workflow = existingBorehole.Workflow;
        Context.Entry(existingBorehole).CurrentValues.SetValues(entity);

        // Ensure that the borehole has a workflow
        existingBorehole.Workflow = workflow ?? new Workflow
        {
            ReviewedTabs = new(),
            PublishedTabs = new(),
        };

        // Update the geometry if new coordinates are provided
        if (entity.LocationX.HasValue && entity.LocationY.HasValue)
        {
            existingBorehole.Geometry = new Point(entity.LocationX.Value, entity.LocationY.Value) { SRID = SpatialReferenceIdentifier.LV95 };
        }

        // Update borehole identifiers with borehole
        if (entity.BoreholeCodelists != null)
        {
            existingBorehole.BoreholeCodelists = entity.BoreholeCodelists;
        }

        // Source types are only replaced when the client sends them, like the borehole identifiers above.
        if (entity.SourceTypeCodelistIds != null)
        {
            existingBorehole.SyncSourceTypeCodes(entity.SourceTypeCodelistIds);
        }

        try
        {
            await Context.UpdateChangeInformationAndSaveChangesAsync(HttpContext).ConfigureAwait(false);
            return NoContent();
        }
        catch (Exception ex)
        {
            var errorMessage = "An error occurred while saving the entity changes.";
            Logger?.LogError(ex, errorMessage);
            return Problem(errorMessage);
        }
    }

    /// <summary>
    /// Acquires the edit lock on the borehole with the given <paramref name="id"/> for the current user.
    /// Touches only <see cref="Borehole.Locked"/> and <see cref="Borehole.LockedById"/>, so it cannot race
    /// with a concurrent full-entity edit on any other field.
    /// </summary>
    /// <param name="id">The id of the borehole to lock.</param>
    [HttpPost("{id:int}/lock")]
    [Authorize(Policy = PolicyNames.Viewer)]
    public async Task<IActionResult> LockAsync(int id)
    {
        var borehole = await Context.Boreholes.SingleOrDefaultAsync(b => b.Id == id).ConfigureAwait(false);
        if (borehole is null) return NotFound();

        var subjectId = HttpContext.GetUserSubjectId();
        if (!await BoreholePermissionService.CanEditBoreholeAsync(subjectId, id).ConfigureAwait(false))
        {
            return Unauthorized();
        }

        var user = await Context.Users.AsNoTracking().SingleOrDefaultAsync(u => u.SubjectId == subjectId).ConfigureAwait(false);
        if (user is null) return Unauthorized();

        borehole.Locked = DateTime.UtcNow;
        borehole.LockedById = user.Id;

        try
        {
            await Context.UpdateChangeInformationAndSaveChangesAsync(HttpContext).ConfigureAwait(false);
            return Ok();
        }
        catch (Exception ex)
        {
            var errorMessage = "An error occurred while acquiring the borehole lock.";
            Logger?.LogError(ex, errorMessage);
            return Problem(errorMessage);
        }
    }

    /// <summary>
    /// Releases the edit lock on the borehole with the given <paramref name="id"/>.
    /// Touches only <see cref="Borehole.Locked"/> and <see cref="Borehole.LockedById"/>, so it cannot race
    /// with a concurrent full-entity edit on any other field.
    /// </summary>
    /// <param name="id">The id of the borehole to unlock.</param>
    [HttpPost("{id:int}/unlock")]
    [Authorize(Policy = PolicyNames.Viewer)]
    public async Task<IActionResult> UnlockAsync(int id)
    {
        var borehole = await Context.Boreholes.SingleOrDefaultAsync(b => b.Id == id).ConfigureAwait(false);
        if (borehole is null) return NotFound();

        var subjectId = HttpContext.GetUserSubjectId();
        if (!await BoreholePermissionService.CanEditBoreholeAsync(subjectId, id).ConfigureAwait(false))
        {
            return Unauthorized();
        }

        borehole.Locked = null;
        borehole.LockedById = null;

        try
        {
            await Context.UpdateChangeInformationAndSaveChangesAsync(HttpContext).ConfigureAwait(false);
            return Ok();
        }
        catch (Exception ex)
        {
            var errorMessage = "An error occurred while releasing the borehole lock.";
            Logger?.LogError(ex, errorMessage);
            return Problem(errorMessage);
        }
    }

    /// <summary>
    /// Asynchronously applies the same set of field changes to multiple boreholes.
    /// Only the properties named in <see cref="BoreholeBulkUpdateRequest.FieldsToUpdate"/> are written.
    /// The whole batch is rejected (nothing is saved) if the current user cannot edit any selected borehole.
    /// Resets the workflow tab status of any tab whose fields were changed.
    /// Moving boreholes into another workgroup applies the workflow rules of <see cref="BoreholeExtensions.MoveToWorkgroup"/>,
    /// and the whole batch is rejected if the user lacks, in the target workgroup, the role a selected borehole's status requires.
    /// </summary>
    /// <param name="request">The boreholes to edit, the values to apply, and the field mask.</param>
    [HttpPost("bulkedit")]
    [Authorize(Policy = PolicyNames.Viewer)]
    public async Task<IActionResult> BulkEditAsync([FromBody] BoreholeBulkUpdateRequest request)
    {
        var unknownFields = request.FieldsToUpdate.Where(f => !BulkEditableFields.Contains(f)).ToList();
        if (unknownFields.Count > 0)
        {
            return BadRequest($"Unknown bulk edit field(s): {string.Join(", ", unknownFields)}.");
        }

        var subjectId = HttpContext.GetUserSubjectId();

        var movesWorkgroup = request.FieldsToUpdate.Any(f => string.Equals(f, "workgroupId", StringComparison.OrdinalIgnoreCase));
        if (movesWorkgroup && request.Update.WorkgroupId == null)
        {
            return BadRequest("A target workgroup is required when 'workgroupId' is updated.");
        }

        var fieldsWithoutValue = request.FieldsToUpdate
            .Where(field => IsBulkEditFieldMissingValue(request.Update, field))
            .ToList();
        if (fieldsWithoutValue.Count > 0)
        {
            return BadRequest($"A value is required for bulk edit field(s): {string.Join(", ", fieldsWithoutValue)}.");
        }

        if (request.FieldsToUpdate.Any(f => string.Equals(f, "sourceTypeCodelistIds", StringComparison.OrdinalIgnoreCase)))
        {
            var invalidSourceTypeIds = await GetInvalidSourceTypeCodelistIdsAsync(request.Update.SourceTypeCodelistIds).ConfigureAwait(false);
            if (invalidSourceTypeIds.Count > 0)
            {
                return InvalidSourceTypeCodelistIdsBadRequest(invalidSourceTypeIds);
            }
        }

        if (await ValidateBulkEditPermissionsAsync(subjectId, request, movesWorkgroup).ConfigureAwait(false) is { } forbidden)
        {
            return forbidden;
        }

        var boreholes = await Context.Boreholes
            .Include(b => b.Workflow.ReviewedTabs)
            .Include(b => b.Workflow.PublishedTabs)
            .Include(b => b.BoreholeSourceTypeCodes)
            .Where(b => request.BoreholeIds.Contains(b.Id))
            .ToListAsync()
            .ConfigureAwait(false);

        if (movesWorkgroup && request.Update.WorkgroupId is int targetWorkgroupId
            && !await TryMoveToWorkgroupAsync(boreholes, targetWorkgroupId).ConfigureAwait(false))
        {
            return NotFound($"Workgroup with id {targetWorkgroupId} not found.");
        }

        var resetLocationTab = request.FieldsToUpdate.Any(f => LocationTabFields.Contains(f));
        var resetGeneralTab = request.FieldsToUpdate.Any(f => GeneralTabFields.Contains(f));

        foreach (var borehole in boreholes)
        {
            foreach (var field in request.FieldsToUpdate)
            {
                ApplyBulkEditField(borehole, request.Update, field);
            }

            ResetAffectedTabs(borehole, resetLocationTab, resetGeneralTab);
        }

        try
        {
            await Context.UpdateChangeInformationAndSaveChangesAsync(HttpContext).ConfigureAwait(false);
            return Ok(request.BoreholeIds);
        }
        catch (Exception ex)
        {
            var errorMessage = "An error occurred while saving the bulk edit changes.";
            Logger?.LogError(ex, errorMessage);
            return Problem(errorMessage);
        }
    }

    /// <summary>
    /// Filters boreholes based on the provided criteria.
    /// </summary>
    /// <param name="filterRequest">The filter request with filtering criteria.</param>
    /// <returns>A paginated response with filtered boreholes and all selectable (unlocked) IDs. The map data comes from <see cref="FilterMapAsync"/>.</returns>
    [HttpPost("filter")]
    [Authorize(Policy = PolicyNames.Viewer)]
    public async Task<ActionResult<FilterResponse>> FilterAsync([FromBody] FilterRequest filterRequest)
    {
        if (ValidateFilterPolygon(filterRequest) is { } invalidPolygon) return invalidPolygon;

        return await ExecuteAsAuthenticatedUserAsync("filtering boreholes", user => filterService.FilterBoreholesAsync(filterRequest, user)).ConfigureAwait(false);
    }

    /// <summary>
    /// Returns the map features of all boreholes matching the filter criteria. The criteria carry no
    /// paging or ordering, so paging and sorting the borehole table never reload the map data.
    /// </summary>
    /// <param name="filterCriteria">The filter criteria; may be null to return all boreholes the caller can see.</param>
    /// <returns>A GeoJSON feature collection with one point per filtered borehole that has coordinates. Each feature carries the attributes id, type, name, restriction, purpose, totalDepth, hasProfiles, hasDocuments and hasPhotos, plus workflowStatus and hasRequestedChanges unless the anonymous mode is enabled.</returns>
    [HttpPost("filter/map")]
    [Authorize(Policy = PolicyNames.Viewer)]
    public async Task<ActionResult<FeatureCollection>> FilterMapAsync([FromBody] BoreholeFilterCriteria? filterCriteria)
    {
        if (ValidateFilterPolygon(filterCriteria) is { } invalidPolygon) return invalidPolygon;

        return await ExecuteAsAuthenticatedUserAsync("loading map features", user => filterService.GetMapFeaturesAsync(filterCriteria, user)).ConfigureAwait(false);
    }

    /// <summary>
    /// Computes per-option filter counts under the active filter request,
    /// using filter-exclusion semantics so each dimension's counts predict what
    /// adding that option would yield.
    /// </summary>
    /// <param name="filterRequest">The active filter request; may be null to compute unconstrained counts.</param>
    /// <returns>A <see cref="FilterStatsResponse"/> with counts for every filterable dimension.</returns>
    [HttpPost("filter/stats")]
    [Authorize(Policy = PolicyNames.Viewer)]
    public async Task<ActionResult<FilterStatsResponse>> FilterStatsAsync([FromBody] FilterRequest? filterRequest)
    {
        if (ValidateFilterPolygon(filterRequest) is { } invalidPolygon) return invalidPolygon;

        return await ExecuteAsAuthenticatedUserAsync("computing filter stats", user => filterService.GetFilterStatsAsync(filterRequest, user)).ConfigureAwait(false);
    }

    /// <summary>
    /// Returns ranked suggestions for a borehole text filter. Values equal to the typed text come first,
    /// then word-boundary matches, values starting with the typed text, values containing it, and values
    /// equal to it once separators are removed. Each suggestion counts the boreholes the filter returns
    /// when it is picked. When a <paramref name="filterRequest"/> is supplied, suggestions are restricted to boreholes
    /// matching every active filter except the filter on the field being autocompleted, so the
    /// user can refine that field's value (filter-exclusion on the self-field).
    /// </summary>
    /// <param name="field">The text filter to suggest values for (originalName, projectName, name or identifierValue).</param>
    /// <param name="query">The typed text; must hold 1 to 200 characters.</param>
    /// <param name="limit">Maximum number of suggestions to return (1–50, default 10).</param>
    /// <param name="filterRequest">The active filter request body; may be null/empty to compute suggestions over all boreholes the caller can see.</param>
    /// <param name="cancellationToken">Stops the remaining suggestion queries when the client aborts the request.</param>
    /// <returns>A list of <see cref="BoreholeSuggestion"/> ordered by rank, then by count.</returns>
    [HttpPost("suggest")]
    [Authorize(Policy = PolicyNames.Viewer)]
    public async Task<ActionResult<IList<BoreholeSuggestion>>> SuggestAsync(
        [FromQuery] BoreholeSuggestionField field,
        [FromQuery] string? query,
        [FromQuery] int limit = 10,
        [FromBody] FilterRequest? filterRequest = null,
        CancellationToken cancellationToken = default)
    {
        const int minQueryLength = 1;
        const int maxLimit = 50;

        if (string.IsNullOrWhiteSpace(query) || query.Length < minQueryLength)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid query", detail: $"'query' must be at least {minQueryLength} characters.");
        }

        if (query.Length > BoreholeFilterCriteria.MaxTextFilterLength)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid query", detail: $"'query' must be at most {BoreholeFilterCriteria.MaxTextFilterLength} characters.");
        }

        if (limit < 1 || limit > maxLimit)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid limit", detail: $"'limit' must be between 1 and {maxLimit}.");
        }

        if (ValidateFilterPolygon(filterRequest) is { } invalidPolygon) return invalidPolygon;

        return await ExecuteAsAuthenticatedUserAsync(
            "computing borehole suggestions",
            user => filterService.GetSuggestionsAsync(field, query, limit, filterRequest, user, cancellationToken)).ConfigureAwait(false);
    }

    /// <summary>
    /// Asynchronously gets the <see cref="Borehole"/> with the specified <paramref name="id"/>.
    /// </summary>
    /// <remarks>
    /// Loads only what the detail page reads from the borehole itself. The child data (stratigraphies,
    /// completions, observations, attachments and so on) is not loaded; <see cref="Borehole.Availability"/>
    /// tells which kinds exist, and each tab loads its data from its own endpoint.
    /// </remarks>
    /// <param name="id">The id of borehole to get.</param>
    [HttpGet("{id}")]
    [Authorize(Policy = PolicyNames.Viewer)]
    public async Task<ActionResult<Borehole>> GetByIdAsync(int id)
    {
        var borehole = await Context.Boreholes
            .Include(b => b.BoreholeCodelists)
            .Include(b => b.BoreholeSourceTypeCodes)
            .Include(b => b.Workflow).ThenInclude(w => w.ReviewedTabs)
            .Include(b => b.Workflow).ThenInclude(w => w.PublishedTabs)
            .Include(b => b.Workflow).ThenInclude(w => w.Assignee)
            .Include(b => b.Workgroup)
            .Include(b => b.UpdatedBy)
            .AsNoTracking()
            .SingleOrDefaultAsync(l => l.Id == id)
            .ConfigureAwait(false);

        if (borehole is null)
        {
            return NotFound();
        }

        if (!await BoreholePermissionService.CanViewBoreholeAsync(HttpContext.GetUserSubjectId(), id).ConfigureAwait(false)) return Unauthorized();

        borehole.MapSourceTypeCodelistIds();
        borehole.Availability = await Context.GetBoreholeDataAvailabilityAsync(id, HttpContext.RequestAborted).ConfigureAwait(false);
        return Ok(borehole);
    }

    /// <summary>
    /// Asynchronously copies a <see cref="Borehole"/>.
    /// </summary>
    /// <param name="id">The <see cref="Borehole.Id"/> of the borehole to copy.</param>
    /// <param name="workgroupId">The <see cref="Workgroup.Id"/> of the new <see cref="Borehole"/>.</param>
    /// <returns>The id of the newly created <see cref="Borehole"/>.</returns>
    [HttpPost("copy")]
    [Authorize(Policy = PolicyNames.Viewer)]
    public async Task<ActionResult<int>> CopyAsync([Required] int id, [Required] int workgroupId)
    {
        Logger.LogInformation("Copy borehole with id <{BoreholeId}> to workgroup with id <{WorkgroupId}>", id, workgroupId);

        var subjectId = HttpContext.GetUserSubjectId();

        var user = await Context.UsersWithIncludes
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.SubjectId == subjectId)
            .ConfigureAwait(false);

        if (user == null || !await CanEditInWorkgroupAsync(subjectId, workgroupId).ConfigureAwait(false))
        {
            return Unauthorized();
        }

        var workgroupExists = await Context.Workgroups
            .AsNoTracking()
            .AnyAsync(w => w.Id == workgroupId)
            .ConfigureAwait(false);

        if (!workgroupExists)
        {
            return NotFound($"Workgroup with id {workgroupId} not found.");
        }

        var borehole = await Context.BoreholesWithIncludes
            .AsNoTracking()
            .SingleOrDefaultAsync(b => b.Id == id)
            .ConfigureAwait(false);

        if (borehole == null) return NotFound();

        borehole.MarkBoreholeContentAsNew(user, workgroupId);

        // Do not copy borehole attachments
        borehole.Profiles.Clear();
        borehole.Photos.Clear();

        borehole.OriginalName += " (Copy)";
        borehole.Name += " (Copy)";

        // Do not copy borehole locked status
        borehole.Locked = null;
        borehole.LockedById = null;
        borehole.LockedBy = null;

        var entityEntry = await Context.AddAsync(borehole).ConfigureAwait(false);
        await Context.SaveChangesAsync().ConfigureAwait(false);

        return Ok(entityEntry.Entity.Id);
    }

    /// <summary>
    /// Asynchronously deletes the <see cref="Borehole"/> with the specified <paramref name="id"/>.
    /// Permission is checked via <see cref="IBoreholePermissionService.CanManageBoreholeAsync"/>,
    /// so admins can delete a borehole regardless of whether it is locked by another user or already in
    /// Reviewed/Published status.
    /// </summary>
    /// <param name="id">The id of the borehole to delete.</param>
    [HttpDelete]
    [Authorize(Policy = PolicyNames.Viewer)]
    public async override Task<IActionResult> DeleteAsync(int id)
    {
        var borehole = await Context.Boreholes
            .SingleOrDefaultAsync(b => b.Id == id)
            .ConfigureAwait(false);

        if (borehole == null)
        {
            return NotFound();
        }

        if (!await BoreholePermissionService.CanManageBoreholeAsync(HttpContext.GetUserSubjectId(), borehole.Id).ConfigureAwait(false))
        {
            return Unauthorized();
        }

        Context.Remove(borehole);

        try
        {
            await Context.SaveChangesAsync().ConfigureAwait(false);
            return Ok();
        }
        catch (Exception ex)
        {
            var errorMessage = "An error occurred while saving the entity changes.";
            Logger?.LogError(ex, errorMessage);
            return Problem(errorMessage);
        }
    }

    /// <summary>
    /// Asynchronously deletes multiple boreholes. The whole batch is rejected (nothing is deleted) if the
    /// current user is not allowed to delete any of the selected boreholes. Uses the same permission check
    /// as the single-borehole delete (<see cref="IBoreholePermissionService.CanManageBoreholeAsync"/>).
    /// </summary>
    /// <param name="boreholeIds">The ids of the boreholes to delete.</param>
    [HttpPost("bulkdelete")]
    [Authorize(Policy = PolicyNames.Viewer)]
    public async Task<IActionResult> BulkDeleteAsync([FromBody][Required][MinLength(1)] Collection<int> boreholeIds)
    {
        var distinctIds = boreholeIds.Distinct().ToList();
        var subjectId = HttpContext.GetUserSubjectId();

        var unauthorizedBoreholeIds = await BoreholePermissionService
            .GetBoreholeIdsUserCannotManageAsync(subjectId, distinctIds)
            .ConfigureAwait(false);

        if (unauthorizedBoreholeIds.Count > 0)
        {
            return UnauthorizedBoreholesProblem(unauthorizedBoreholeIds, "bulkDeleteUnauthorizedBoreholes");
        }

        var boreholes = await Context.Boreholes
            .Where(b => distinctIds.Contains(b.Id))
            .ToListAsync()
            .ConfigureAwait(false);

        Context.Boreholes.RemoveRange(boreholes);

        try
        {
            await Context.SaveChangesAsync().ConfigureAwait(false);
            return Ok();
        }
        catch (Exception ex)
        {
            var errorMessage = "An error occurred while deleting the boreholes.";
            Logger?.LogError(ex, errorMessage);
            return Problem(errorMessage);
        }
    }

    /// <inheritdoc />
    protected override async Task<int?> GetBoreholeId(Borehole entity)
    {
        if (entity == null) return default;
        return await Task.FromResult<int?>(entity.Id).ConfigureAwait(false);
    }

    private async Task<ActionResult<T>> ExecuteAsAuthenticatedUserAsync<T>(string operationDescription, Func<User, Task<T>> operation)
    {
        try
        {
            var subjectId = HttpContext.GetUserSubjectId();
            var user = await Context.UsersWithIncludes
                .AsNoTracking()
                .SingleOrDefaultAsync(u => u.SubjectId == subjectId)
                .ConfigureAwait(false);

            if (user == null) return Unauthorized($"No user with subject_id <{subjectId}> found.");

            var result = await operation(user).ConfigureAwait(false);
            return Ok(result);
        }
        catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
        {
            // The client is gone and never reads the response, so this is no error to log.
            return StatusCode(StatusCodes.Status499ClientClosedRequest);
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Unexpected error {Operation}", operationDescription);
            return Problem($"An unexpected error occurred while {operationDescription}.");
        }
    }

    // LV95 (EPSG:2056) valid area, the same extent the client map is limited to. Coordinates outside it
    // come from another coordinate system (WGS84, LV03) and would silently match no borehole.
    private static readonly Envelope Lv95ValidArea = new(2_420_000, 2_900_000, 1_030_000, 1_350_000);

    private ObjectResult? ValidateFilterPolygon(BoreholeFilterCriteria? filterCriteria)
    {
        var polygon = filterCriteria?.Polygon;
        if (polygon is null) return null;

        if (polygon is not Polygon)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid polygon", detail: $"'polygon' must be a Polygon, not a {polygon.GeometryType}.");
        }

        if (!Lv95ValidArea.Contains(polygon.EnvelopeInternal))
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid polygon", detail: "'polygon' must have LV95 (EPSG:2056) coordinates within East 2420000 to 2900000 and North 1030000 to 1350000.");
        }

        return null;
    }

    /// <summary>
    /// Returns whether the current user holds the <see cref="Role.Editor"/> role on the given workgroup.
    /// This is the gate for placing a new borehole into a workgroup, shared by create and copy.
    /// </summary>
    private Task<bool> CanEditInWorkgroupAsync(string? subjectId, int? workgroupId)
        => BoreholePermissionService.HasUserRoleOnWorkgroupAsync(subjectId, workgroupId, Role.Editor);

    /// <summary>
    /// Returns the error response if the current user may not apply the bulk edit <paramref name="request"/>: every selected
    /// borehole must be editable, and a move additionally needs, in the target workgroup, the role each borehole's status requires.
    /// </summary>
    /// <returns><see langword="null"/> if the user may apply the bulk edit.</returns>
    private async Task<ObjectResult?> ValidateBulkEditPermissionsAsync(string? subjectId, BoreholeBulkUpdateRequest request, bool movesWorkgroup)
    {
        var unauthorizedBoreholeIds = await BoreholePermissionService
            .GetBoreholeIdsUserCannotEditAsync(subjectId, request.BoreholeIds)
            .ConfigureAwait(false);

        if (unauthorizedBoreholeIds.Count > 0)
        {
            return UnauthorizedBoreholesProblem(unauthorizedBoreholeIds, "bulkEditUnauthorizedBoreholes");
        }

        if (movesWorkgroup)
        {
            // Reassigning the workgroup requires edit rights on the TARGET workgroup.
            // Without this check a user could move boreholes into a workgroup they have no role on.
            var unmovableBoreholeIds = await BoreholePermissionService
                .GetBoreholeIdsUserCannotMoveAsync(subjectId, request.BoreholeIds, request.Update.WorkgroupId)
                .ConfigureAwait(false);
            if (unmovableBoreholeIds.Count > 0)
            {
                return ForbiddenUserError(
                    "You are not authorized to move boreholes into the selected workgroup.",
                    "bulkEditUnauthorizedWorkgroup");
            }
        }

        return null;
    }

    /// <summary>
    /// Moves the <paramref name="boreholes"/> into the workgroup with <paramref name="targetWorkgroupId"/> as described in
    /// <see cref="BoreholeExtensions.MoveToWorkgroup"/>. Boreholes already in the target workgroup stay untouched.
    /// The boreholes must have their workflow and its tab statuses loaded.
    /// </summary>
    /// <returns><see langword="false"/>, with nothing changed, if the target workgroup does not exist.</returns>
    private async Task<bool> TryMoveToWorkgroupAsync(IReadOnlyCollection<Borehole> boreholes, int targetWorkgroupId)
    {
        var targetWorkgroupExists = await Context.Workgroups
            .AnyAsync(w => w.Id == targetWorkgroupId)
            .ConfigureAwait(false);
        if (!targetWorkgroupExists)
        {
            return false;
        }

        var boreholesToMove = boreholes.Where(b => b.WorkgroupId != targetWorkgroupId).ToList();
        var assigneeIds = boreholesToMove
            .Select(b => b.Workflow?.AssigneeId)
            .OfType<int>()
            .Distinct()
            .ToList();
        var assigneesById = await Context.Users
            .Include(u => u.WorkgroupRoles)
            .AsNoTracking()
            .Where(u => assigneeIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id)
            .ConfigureAwait(false);

        foreach (var borehole in boreholesToMove)
        {
            var assignee = borehole.Workflow?.AssigneeId is int assigneeId ? assigneesById.GetValueOrDefault(assigneeId) : null;
            borehole.MoveToWorkgroup(targetWorkgroupId, assignee);
        }

        return true;
    }

    /// <summary>
    /// Builds a <see cref="ProblemType.UserError"/> response (HTTP 403) listing the boreholes the current user
    /// is not allowed to operate on, so the client can show them. Shared by bulk edit and bulk delete; the
    /// caller supplies the i18n <paramref name="messageKey"/>. Mirrors the <c>conflictingNames</c> pattern.
    /// </summary>
    private ObjectResult UnauthorizedBoreholesProblem(IReadOnlyList<int> unauthorizedBoreholeIds, string messageKey)
    {
        var result = ForbiddenUserError("You are not authorized to perform this action on some of the selected boreholes.", messageKey);
        ((ProblemDetails)result.Value!).Extensions["unauthorizedBoreholeIds"] = unauthorizedBoreholeIds;
        return result;
    }

    /// <summary>
    /// Builds a <see cref="ProblemType.UserError"/> response (HTTP 403) carrying an i18n <paramref name="messageKey"/>,
    /// so the client can show a tailored message instead of the generic error handler.
    /// </summary>
    private ObjectResult ForbiddenUserError(string detail, string messageKey)
    {
        var result = Problem(
            detail: detail,
            statusCode: StatusCodes.Status403Forbidden,
            type: ProblemType.UserError);
        ((ProblemDetails)result.Value!).Extensions["messageKey"] = messageKey;
        return result;
    }

    /// <summary>
    /// Gets the ids in <paramref name="sourceTypeCodelistIds"/> that are no codelists of the
    /// <see cref="BoreholeSchemas.SourceTypeSchema"/> schema. Checked before saving, so an unknown id is rejected
    /// instead of failing on the foreign key, and a codelist of another schema is never linked as a source type.
    /// </summary>
    private async Task<IReadOnlyList<int>> GetInvalidSourceTypeCodelistIdsAsync(ICollection<int>? sourceTypeCodelistIds)
    {
        if (sourceTypeCodelistIds is null || sourceTypeCodelistIds.Count == 0)
        {
            return [];
        }

        var validIds = await Context.GetSourceTypeCodelistIdsAsync().ConfigureAwait(false);
        return sourceTypeCodelistIds.Where(id => !validIds.Contains(id)).Distinct().Order().ToList();
    }

    private BadRequestObjectResult InvalidSourceTypeCodelistIdsBadRequest(IReadOnlyList<int> invalidSourceTypeIds)
        => BadRequest($"Invalid source type codelist id(s): {string.Join(", ", invalidSourceTypeIds)}.");

    private static readonly HashSet<string> LocationTabFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "locationPrecisionId", "elevationPrecisionId", "referenceElevationPrecisionId", "referenceElevationTypeId",
    };

    private static readonly HashSet<string> GeneralTabFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "restrictionId", "restrictionUntil", "nationalInterest", "projectName", "typeId", "purposeId", "statusId",
        "depthPrecisionId", "totalDepth", "topBedrockFreshMd", "topBedrockWeatheredMd", "hasGroundwater",
        "lithologyTopBedrockId", "lithostratigraphyTopBedrockId", "chronostratigraphyTopBedrockId",
        "coreRepositoryStored", "sourceTypeCodelistIds",
    };

    // All fields that may be bulk-edited: the union of the tab field sets plus workgroupId
    // (workgroupId is shown on the General tab, but it is not in that tab set: a move resets the General
    // checkmarks itself, see BoreholeExtensions.MoveToWorkgroup, and selecting the current workgroup resets nothing).
    internal static readonly HashSet<string> BulkEditableFields = new(
        LocationTabFields.Concat(GeneralTabFields).Append("workgroupId"),
        StringComparer.OrdinalIgnoreCase);

    private static void ResetAffectedTabs(Borehole borehole, bool resetLocation, bool resetGeneral)
    {
        if (borehole.Workflow == null)
        {
            return;
        }

        if (resetLocation)
        {
            borehole.Workflow.ReviewedTabs.Location = false;
            borehole.Workflow.PublishedTabs.Location = false;
        }

        if (resetGeneral)
        {
            borehole.Workflow.ReviewedTabs.General = false;
            borehole.Workflow.PublishedTabs.General = false;
        }
    }

    // A masked field must carry a value, except nullable booleans where null is the deliberate
    // "not specified" tri-state offered by the UI. Matched case-insensitively against BoreholeBulkUpdate properties.
    private static bool IsBulkEditFieldMissingValue(BoreholeBulkUpdate update, string field)
    {
        var property = typeof(BoreholeBulkUpdate)
            .GetProperty(field, BindingFlags.IgnoreCase | BindingFlags.Public | BindingFlags.Instance);

        if (property is null || property.PropertyType == typeof(bool?))
        {
            return false;
        }

        return property.GetValue(update) is null;
    }

    internal static void ApplyBulkEditField(Borehole borehole, BoreholeBulkUpdate update, string field)
    {
        // Case labels are the ToUpperInvariant() of the camelCase field names (CA1308 requires
        // ToUpperInvariant over ToLowerInvariant). Keep them in sync with BulkEditableFields.
        switch (field.ToUpperInvariant())
        {
            case "WORKGROUPID": borehole.WorkgroupId = update.WorkgroupId; break;
            case "RESTRICTIONID": borehole.RestrictionId = update.RestrictionId; break;
            case "RESTRICTIONUNTIL": borehole.RestrictionUntil = update.RestrictionUntil; break;
            case "NATIONALINTEREST": borehole.NationalInterest = update.NationalInterest; break;
            case "COREREPOSITORYSTORED": borehole.CoreRepositoryStored = update.CoreRepositoryStored; break;
            case "SOURCETYPECODELISTIDS": borehole.SyncSourceTypeCodes(update.SourceTypeCodelistIds ?? []); break;
            case "PROJECTNAME": borehole.ProjectName = update.ProjectName; break;
            case "TYPEID": borehole.TypeId = update.TypeId; break;
            case "PURPOSEID": borehole.PurposeId = update.PurposeId; break;
            case "STATUSID": borehole.StatusId = update.StatusId; break;
            case "LOCATIONPRECISIONID": borehole.LocationPrecisionId = update.LocationPrecisionId; break;
            case "ELEVATIONPRECISIONID": borehole.ElevationPrecisionId = update.ElevationPrecisionId; break;
            case "REFERENCEELEVATIONPRECISIONID": borehole.ReferenceElevationPrecisionId = update.ReferenceElevationPrecisionId; break;
            case "REFERENCEELEVATIONTYPEID": borehole.ReferenceElevationTypeId = update.ReferenceElevationTypeId; break;
            case "DEPTHPRECISIONID": borehole.DepthPrecisionId = update.DepthPrecisionId; break;
            case "TOTALDEPTH": borehole.TotalDepth = update.TotalDepth; break;
            case "TOPBEDROCKFRESHMD": borehole.TopBedrockFreshMd = update.TopBedrockFreshMd; break;
            case "TOPBEDROCKWEATHEREDMD": borehole.TopBedrockWeatheredMd = update.TopBedrockWeatheredMd; break;
            case "HASGROUNDWATER": borehole.HasGroundwater = update.HasGroundwater; break;
            case "LITHOLOGYTOPBEDROCKID": borehole.LithologyTopBedrockId = update.LithologyTopBedrockId; break;
            case "LITHOSTRATIGRAPHYTOPBEDROCKID": borehole.LithostratigraphyTopBedrockId = update.LithostratigraphyTopBedrockId; break;
            case "CHRONOSTRATIGRAPHYTOPBEDROCKID": borehole.ChronostratigraphyTopBedrockId = update.ChronostratigraphyTopBedrockId; break;
            default: throw new InvalidOperationException($"Unhandled bulk edit field '{field}'.");
        }
    }
}
