using BDMS.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using NetTopologySuite.Features;
using NetTopologySuite.Geometries;
using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Text.RegularExpressions;

namespace BDMS.Services;

/// <summary>
/// Provides methods for filtering boreholes based on various criteria.
/// </summary>
public class FilterService : IFilterService
{
    // Limit the maximum number of items per request to 100.
    private const int MaxPageSize = 100;
    private const int LockTimeoutMinutes = 120;
    private readonly BdmsContext context;

    // The anonymous view instance does not reveal the workflow of a borehole.
    private readonly bool includeWorkflow;

    public FilterService(BdmsContext context, IConfiguration configuration)
    {
        this.context = context;
        includeWorkflow = !configuration.IsAnonymousModeEnabled();
    }

    // The availability filters, their counts and the map flags share these predicates, so they always agree.
    private Expression<Func<Borehole, bool>> HasAnyProfile => b => context.Profiles.Any(p => p.BoreholeId == b.Id);

    private Expression<Func<Borehole, bool>> HasAnyDocument => b => context.Documents.Any(d => d.BoreholeId == b.Id);

    private Expression<Func<Borehole, bool>> HasAnyPhoto => b => context.Photos.Any(p => p.BoreholeId == b.Id);

    /// <inheritdoc />
    public async Task<FilterResponse> FilterBoreholesAsync(FilterRequest? filterRequest, User user)
    {
        var lockExpiryTime = DateTime.UtcNow.AddMinutes(-LockTimeoutMinutes);

        // Base query, restricted to the workgroups the user may see
        var query = QueryVisibleBoreholes(user);

        // Default pagination
        var pageSize = MaxPageSize;
        var skip = 0;
        var orderedQuery = query;

        if (filterRequest != null)
        {
            query = ApplyFilters(query, filterRequest);
            orderedQuery = ApplyOrdering(query, filterRequest.OrderBy, filterRequest.Direction);

            // Pagination from filterRequest
            pageSize = Math.Min(MaxPageSize, Math.Max(1, filterRequest.PageSize));
            skip = (filterRequest.PageNumber - 1) * pageSize;
        }

        // One unordered query over the whole filtered set feeds the selectable ids and the total count.
        var filteredBoreholes = await query
            .Select(b => new SelectableBoreholeRow(b.Id, b.Locked))
            .ToListAsync()
            .ConfigureAwait(false);
        filteredBoreholes.Sort((a, b) => a.Id.CompareTo(b.Id));

        // Selectable boreholes (unlocked only) for client-side use (e.g., bulk selection in table)
        var allSelectableBoreholeIds = filteredBoreholes
            .Where(b => b.Locked == null || b.Locked < lockExpiryTime)
            .Select(b => b.Id)
            .ToList();

        // Execute query and map to list items
        var boreholes = await orderedQuery
            .Skip(skip)
            .Take(pageSize)
            .Select(b => new BoreholeListItem
            {
                Id = b.Id,
                OriginalName = b.OriginalName,
                Name = b.Name,
                WorkgroupId = b.WorkgroupId,
                WorkgroupName = b.Workgroup != null ? b.Workgroup.Name : null,
                StatusId = b.StatusId,
                TypeId = b.TypeId,
                PurposeId = b.PurposeId,
                RestrictionId = b.RestrictionId,
                RestrictionUntil = b.RestrictionUntil,
                NationalInterest = b.NationalInterest,
                LocationX = b.LocationX,
                LocationY = b.LocationY,
                ElevationZ = b.ElevationZ,
                TotalDepth = b.TotalDepth,
                Created = b.Created,
                Updated = b.Updated,
                Locked = b.Locked != null && b.Locked >= lockExpiryTime ? b.Locked : null,
            })
            .ToListAsync()
            .ConfigureAwait(false);

        var totalCount = filteredBoreholes.Count;
        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);

        return new FilterResponse(
            totalCount,
            filterRequest?.PageNumber ?? 1,
            pageSize,
            totalPages,
            boreholes,
            allSelectableBoreholeIds);
    }

    /// <inheritdoc />
    public async Task<FeatureCollection> GetMapFeaturesAsync(BoreholeFilterCriteria? filterCriteria, User user)
    {
        var query = QueryVisibleBoreholes(user);
        if (filterCriteria != null)
        {
            query = ApplyFilters(query, filterCriteria);
        }

        // A stable order keeps identical results equal, so the client keeps its cached map data
        // and the map does not jump after a refetch.
        var boreholes = await query
            .Where(b => b.LocationX.HasValue && b.LocationY.HasValue)
            .OrderBy(b => b.Id)
            .Select(SelectMapBoreholeRow())
            .ToListAsync()
            .ConfigureAwait(false);

        return BuildGeoJson(boreholes, includeWorkflow);
    }

    /// <inheritdoc />
    public async Task<FilterStatsResponse> GetFilterStatsAsync(FilterRequest? filterRequest, User user)
    {
        var baseQuery = QueryVisibleBoreholes(user);

        var req = filterRequest ?? new FilterRequest();

        // For each dimension, clone the request, null out that dimension's filter,
        // apply all remaining filters, then group/count by that dimension's value.
        IQueryable<Borehole> QueryExcluding(Action<FilterRequest> mutate)
        {
            var clone = CloneFilterRequest(req);
            mutate(clone);
            return ApplyFilters(baseQuery, clone);
        }

        return new FilterStatsResponse
        {
            StatusId = await CountByIntAsync(QueryExcluding(r => r.StatusId = null), b => b.StatusId).ConfigureAwait(false),
            TypeId = await CountByIntAsync(QueryExcluding(r => r.TypeId = null), b => b.TypeId).ConfigureAwait(false),
            PurposeId = await CountByIntAsync(QueryExcluding(r => r.PurposeId = null), b => b.PurposeId).ConfigureAwait(false),
            WorkgroupId = await CountByIntAsync(QueryExcluding(r => r.WorkgroupId = null), b => b.WorkgroupId).ConfigureAwait(false),
            RestrictionId = await CountByIntAsync(QueryExcluding(r => r.RestrictionId = null), b => b.RestrictionId).ConfigureAwait(false),
            IdentifierTypeId = await CountByIdentifierTypesAsync(QueryExcluding(r => r.IdentifierTypeId = null), req.IdentifierValue).ConfigureAwait(false),
            WorkflowStatusCount = await CountByWorkflowStatusAsync(QueryExcluding(r => r.WorkflowStatus = null)).ConfigureAwait(false),
            NationalInterest = await CountByNullableBoolAsync(QueryExcluding(r => r.NationalInterest = null), b => b.NationalInterest).ConfigureAwait(false),
            CoreRepositoryStored = await CountByNullableBoolAsync(QueryExcluding(r => r.CoreRepositoryStored = null), b => b.CoreRepositoryStored).ConfigureAwait(false),
            TopBedrockIntersected = await CountByNullableBoolAsync(QueryExcluding(r => r.TopBedrockIntersected = null), b => b.TopBedrockIntersected).ConfigureAwait(false),
            HasGroundwater = await CountByNullableBoolAsync(QueryExcluding(r => r.HasGroundwater = null), b => b.HasGroundwater).ConfigureAwait(false),
            HasGeometry = await CountByBooleanAsync(
                QueryExcluding(r => r.HasGeometry = null),
                b => b.BoreholeGeometry != null && b.BoreholeGeometry.Any()).ConfigureAwait(false),
            HasLogs = await CountByBooleanAsync(
                QueryExcluding(r => r.HasLogs = null),
                b => context.LogRuns.Any(lr => lr.BoreholeId == b.Id)).ConfigureAwait(false),
            HasProfiles = await CountByBooleanAsync(QueryExcluding(r => r.HasProfiles = null), HasAnyProfile).ConfigureAwait(false),
            HasPhotos = await CountByBooleanAsync(QueryExcluding(r => r.HasPhotos = null), HasAnyPhoto).ConfigureAwait(false),
            HasDocuments = await CountByBooleanAsync(QueryExcluding(r => r.HasDocuments = null), HasAnyDocument).ConfigureAwait(false),
            Canton = await CountByStringAsync(QueryExcluding(r => r.Canton = null), b => b.Canton).ConfigureAwait(false),
            Municipality = await CountByStringAsync(QueryExcluding(r => r.Municipality = null), b => b.Municipality).ConfigureAwait(false),
            LogToolTypeId = await CountByLogToolTypeAsync(QueryExcluding(r => r.LogToolTypeId = null)).ConfigureAwait(false),
            SourceTypeId = await CountBySourceTypeAsync(QueryExcluding(r => r.SourceTypeId = null)).ConfigureAwait(false),
        };
    }

    /// <inheritdoc />
    public async Task<IList<BoreholeSuggestion>> GetSuggestionsAsync(
        BoreholeSuggestionField field,
        string query,
        int limit,
        FilterRequest? filterRequest,
        User user,
        CancellationToken cancellationToken = default)
    {
        var rows = QuerySuggestionRows(field, filterRequest, user);
        var candidates = await QueryRankedCandidates(rows, TextFilterPatterns.From(query))
            .Take(limit)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (candidates.Count == 0) return [];

        var countByValue = await CountWordBoundaryMatchesAsync(rows, candidates.ConvertAll(c => c.Value), cancellationToken).ConfigureAwait(false);

        // OrderBy is stable, so values with equal counts keep the database's order by value.
        return candidates
            .Select(c => new RankedSuggestion(c.Value, RankOf(c), countByValue[c.Value]))
            .OrderBy(s => s.Rank)
            .ThenByDescending(s => s.Count)
            .Select(s => new BoreholeSuggestion(s.Value, s.Count))
            .ToList();
    }

    /// <summary>
    /// Selects one row per value of the suggested <paramref name="field"/> and borehole, from the visible
    /// boreholes that match every active filter except the suggested field's own.
    /// </summary>
    private IQueryable<SuggestionRow> QuerySuggestionRows(BoreholeSuggestionField field, FilterRequest? filterRequest, User user)
    {
        var boreholes = QueryVisibleBoreholes(user);
        if (filterRequest != null)
        {
            boreholes = ApplyFilters(boreholes, WithoutOwnFilter(filterRequest, field));
        }

        return field switch
        {
            BoreholeSuggestionField.OriginalName => boreholes
                .Where(b => b.OriginalName != null && b.OriginalName != "")
                .Select(b => new SuggestionRow { Value = b.OriginalName!, BoreholeId = b.Id }),
            BoreholeSuggestionField.ProjectName => boreholes
                .Where(b => b.ProjectName != null && b.ProjectName != "")
                .Select(b => new SuggestionRow { Value = b.ProjectName!, BoreholeId = b.Id }),
            BoreholeSuggestionField.Name => boreholes
                .Where(b => b.Name != null && b.Name != "")
                .Select(b => new SuggestionRow { Value = b.Name!, BoreholeId = b.Id }),
            BoreholeSuggestionField.IdentifierValue => QueryIdentifierSuggestionRows(boreholes, filterRequest?.IdentifierTypeId),
            _ => throw new InvalidOperationException("Unreachable: enum binding guarantees a valid field."),
        };
    }

    private static FilterRequest WithoutOwnFilter(FilterRequest filterRequest, BoreholeSuggestionField field)
    {
        // Filter-exclusion semantics: when computing suggestions for a field, drop that
        // field's own filter so the user can refine the value they're typing. All other
        // active filters still constrain the suggestion set (strict intersection).
        var effectiveFilter = CloneFilterRequest(filterRequest);
        switch (field)
        {
            case BoreholeSuggestionField.OriginalName:
                effectiveFilter.OriginalName = null;
                break;
            case BoreholeSuggestionField.ProjectName:
                effectiveFilter.ProjectName = null;
                break;
            case BoreholeSuggestionField.Name:
                effectiveFilter.Name = null;
                break;
            case BoreholeSuggestionField.IdentifierValue:
                effectiveFilter.IdentifierValue = null;
                break;
        }

        return effectiveFilter;
    }

    // The selected identifier types scope the suggested ID codes, as they scope the identifier filter.
    private static IQueryable<SuggestionRow> QueryIdentifierSuggestionRows(IQueryable<Borehole> boreholes, IEnumerable<int>? identifierTypeIds)
    {
        var hasIdentifierTypes = HasAny(identifierTypeIds);
        return boreholes.SelectMany(b => b.BoreholeCodelists!
            .Where(c => c.Value.Length > 0 && (!hasIdentifierTypes || identifierTypeIds!.Contains(c.CodelistId)))
            .Select(c => new SuggestionRow { Value = c.Value, BoreholeId = b.Id }));
    }

    /// <summary>
    /// Selects the distinct values that contain the typed text, or equal it once separators are removed,
    /// best rank first and, within a rank, the values held by the most boreholes first.
    /// </summary>
    private static IQueryable<SuggestionCandidate> QueryRankedCandidates(IQueryable<SuggestionRow> rows, TextFilterPatterns patterns)
    {
        var equalWithoutSeparators = patterns.EqualWithoutSeparators;
        var matchingRows = equalWithoutSeparators is null
            ? rows.Where(r => EF.Functions.ILike(r.Value, patterns.ContainsLike, TextFilterPatterns.LikeEscapeCharacter))
            : rows.Where(r => EF.Functions.ILike(r.Value, patterns.ContainsLike, TextFilterPatterns.LikeEscapeCharacter)
                || Regex.IsMatch(r.Value, equalWithoutSeparators, RegexOptions.IgnoreCase));

        var candidates = matchingRows
            .GroupBy(r => r.Value)
            .Select(g => new SuggestionCandidate
            {
                Value = g.Key,
                IsExact = EF.Functions.ILike(g.Key, patterns.ExactLike, TextFilterPatterns.LikeEscapeCharacter),
                IsWordBoundaryMatch = Regex.IsMatch(g.Key, patterns.WordBoundary, RegexOptions.IgnoreCase),
                StartsWithTypedText = EF.Functions.ILike(g.Key, patterns.PrefixLike, TextFilterPatterns.LikeEscapeCharacter),
                ContainsTypedText = EF.Functions.ILike(g.Key, patterns.ContainsLike, TextFilterPatterns.LikeEscapeCharacter),
                BoreholeCount = g.Select(r => r.BoreholeId).Distinct().Count(),
            });

        // An exact value is always a word-boundary match, and a word-boundary match always contains the
        // typed text. Starting with the typed text only ranks values that are no word-boundary match,
        // so within the word-boundary rank the borehole count decides.
        return candidates
            .OrderByDescending(c => c.IsExact)
            .ThenByDescending(c => c.IsWordBoundaryMatch)
            .ThenByDescending(c => c.StartsWithTypedText && !c.IsWordBoundaryMatch)
            .ThenByDescending(c => c.ContainsTypedText)
            .ThenByDescending(c => c.BoreholeCount)
            .ThenBy(c => c.Value);
    }

    private static SuggestionRank RankOf(SuggestionCandidate candidate)
    {
        if (candidate.IsExact) return SuggestionRank.Exact;
        if (candidate.IsWordBoundaryMatch) return SuggestionRank.WordBoundaryMatch;
        if (candidate.StartsWithTypedText) return SuggestionRank.StartsWithTypedText;
        if (candidate.ContainsTypedText) return SuggestionRank.ContainsTypedText;
        return SuggestionRank.EqualWithoutSeparators;
    }

    /// <summary>
    /// Counts, for each value, the boreholes the filter returns when that suggested value is picked.
    /// One query matches the rows against the patterns of all values, so the rows are scanned once.
    /// </summary>
    /// <remarks>
    /// A word-boundary match always contains the value, so the query first keeps the rows that contain one
    /// of the values, a cheap ILIKE, and runs the regular expressions only on those.
    /// </remarks>
    private static async Task<IReadOnlyDictionary<string, int>> CountWordBoundaryMatchesAsync(
        IQueryable<SuggestionRow> rows,
        IReadOnlyCollection<string> values,
        CancellationToken cancellationToken)
    {
        var patternsByValue = values.ToDictionary(v => v, TextFilterPatterns.From);
        var patterns = patternsByValue.Values.Select(p => p.WordBoundary).Distinct().ToList();
        var containsLikes = patternsByValue.Values.Select(p => p.ContainsLike).Distinct().ToList();
        var countByPattern = await rows
            .Where(r => containsLikes.Any(like => EF.Functions.ILike(r.Value, like)))
            .SelectMany(
                r => patterns.Where(p => Regex.IsMatch(r.Value, p, RegexOptions.IgnoreCase)),
                (r, p) => new { Pattern = p, r.BoreholeId })
            .GroupBy(m => m.Pattern)
            .Select(g => new { Pattern = g.Key, Count = g.Select(m => m.BoreholeId).Distinct().Count() })
            .ToDictionaryAsync(g => g.Pattern, g => g.Count, cancellationToken)
            .ConfigureAwait(false);

        return patternsByValue.ToDictionary(e => e.Key, e => countByPattern.GetValueOrDefault(e.Value.WordBoundary));
    }

    private IQueryable<Borehole> QueryVisibleBoreholes(User user)
    {
        var query = context.Boreholes.AsNoTracking();
        if (user.IsAdmin) return query;

        var allowedWorkgroupIds = user.WorkgroupRoles.Select(w => w.WorkgroupId).ToList();
        return query.Where(b => b.WorkgroupId.HasValue && allowedWorkgroupIds.Contains(b.WorkgroupId.Value));
    }

    private static async Task<Dictionary<WorkflowStatus, int>> CountByWorkflowStatusAsync(IQueryable<Borehole> query)
    {
        var grouped = await query
            .Where(b => b.Workflow != null)
            .GroupBy(b => b.Workflow!.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync()
            .ConfigureAwait(false);

        return grouped.ToDictionary(x => x.Status, x => x.Count);
    }

    private static async Task<Dictionary<int, int>> CountByIntAsync(
        IQueryable<Borehole> query,
        Expression<Func<Borehole, int?>> selector)
    {
        var grouped = await query
            .Select(selector)
            .Where(id => id.HasValue)
            .GroupBy(id => id!.Value)
            .Select(g => new { Key = g.Key, Count = g.Count() })
            .ToListAsync()
            .ConfigureAwait(false);

        return grouped.ToDictionary(x => x.Key, x => x.Count);
    }

    private static async Task<Dictionary<string, int>> CountByStringAsync(
        IQueryable<Borehole> query,
        Expression<Func<Borehole, string?>> selector)
    {
        var grouped = await query
            .Select(selector)
            .Where(v => v != null)
            .GroupBy(v => v!)
            .Select(g => new { Key = g.Key, Count = g.Count() })
            .ToListAsync()
            .ConfigureAwait(false);

        return grouped.ToDictionary(x => x.Key, x => x.Count);
    }

    private async Task<Dictionary<int, int>> CountByLogToolTypeAsync(IQueryable<Borehole> boreholeQuery)
    {
        // Distinct-borehole count per tool type codelist id. Avoids double-counting boreholes
        // with multiple log files referencing the same tool type.
        var grouped = await boreholeQuery
            .SelectMany(b => context.LogRuns
                .Where(lr => lr.BoreholeId == b.Id)
                .SelectMany(lr => context.LogFiles
                    .Where(lf => lf.LogRunId == lr.Id)
                    .SelectMany(lf => lf.LogFileToolTypeCodes!
                        .Select(t => new { CodelistId = t.CodelistId, BoreholeId = b.Id }))))
            .GroupBy(r => r.CodelistId)
            .Select(g => new { Key = g.Key, Count = g.Select(r => r.BoreholeId).Distinct().Count() })
            .ToListAsync()
            .ConfigureAwait(false);

        return grouped.ToDictionary(x => x.Key, x => x.Count);
    }

    private static async Task<Dictionary<int, int>> CountBySourceTypeAsync(IQueryable<Borehole> boreholeQuery)
    {
        // The join table's primary key is (borehole_id, codelist_id), so each row is a distinct borehole per type.
        var grouped = await boreholeQuery
            .SelectMany(b => b.BoreholeSourceTypeCodes!.Select(c => c.CodelistId))
            .GroupBy(codelistId => codelistId)
            .Select(g => new { Key = g.Key, Count = g.Count() })
            .ToListAsync()
            .ConfigureAwait(false);

        return grouped.ToDictionary(x => x.Key, x => x.Count);
    }

    private static async Task<BooleanCounts> CountByBooleanAsync(
        IQueryable<Borehole> query,
        Expression<Func<Borehole, bool>> isTrue)
    {
        var grouped = await query
            .Select(isTrue)
            .GroupBy(value => value)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToListAsync()
            .ConfigureAwait(false);

        return new BooleanCounts
        {
            True = grouped.FirstOrDefault(g => g.Key)?.Count ?? 0,
            False = grouped.FirstOrDefault(g => !g.Key)?.Count ?? 0,
        };
    }

    private static async Task<NullableBooleanCounts> CountByNullableBoolAsync(
        IQueryable<Borehole> query,
        Expression<Func<Borehole, bool?>> selector)
    {
        var grouped = await query
            .Select(selector)
            .GroupBy(value => value)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToListAsync()
            .ConfigureAwait(false);

        return new NullableBooleanCounts
        {
            True = grouped.FirstOrDefault(g => g.Key == true)?.Count ?? 0,
            False = grouped.FirstOrDefault(g => g.Key == false)?.Count ?? 0,
            Null = grouped.FirstOrDefault(g => g.Key == null)?.Count ?? 0,
        };
    }

    private async Task<Dictionary<int, int>> CountByIdentifierTypesAsync(
        IQueryable<Borehole> boreholeQuery,
        string? valueFilter)
    {
        var identifierRows = boreholeQuery
            .SelectMany(b => b.BoreholeCodelists!.Select(c => new { c.CodelistId, c.Value, b.Id }));
        if (WordBoundaryPatternOrNull(valueFilter) is { } valuePattern)
        {
            identifierRows = identifierRows.Where(r => Regex.IsMatch(r.Value, valuePattern, RegexOptions.IgnoreCase));
        }

        var grouped = await identifierRows
            .GroupBy(r => r.CodelistId)
            .Select(g => new { Key = g.Key, Count = g.Select(r => r.Id).Distinct().Count() })
            .ToListAsync()
            .ConfigureAwait(false);

        return grouped.ToDictionary(x => x.Key, x => x.Count);
    }

    private static FilterRequest CloneFilterRequest(FilterRequest src) => new()
    {
        Polygon = src.Polygon,
        OriginalName = src.OriginalName,
        ProjectName = src.ProjectName,
        Name = src.Name,
        StatusId = src.StatusId,
        TypeId = src.TypeId,
        PurposeId = src.PurposeId,
        WorkflowStatus = src.WorkflowStatus,
        WorkgroupId = src.WorkgroupId,
        RestrictionUntilFrom = src.RestrictionUntilFrom,
        RestrictionUntilTo = src.RestrictionUntilTo,
        TotalDepthMin = src.TotalDepthMin,
        TotalDepthMax = src.TotalDepthMax,
        TopBedrockFreshMdMin = src.TopBedrockFreshMdMin,
        TopBedrockFreshMdMax = src.TopBedrockFreshMdMax,
        TopBedrockWeatheredMdMin = src.TopBedrockWeatheredMdMin,
        TopBedrockWeatheredMdMax = src.TopBedrockWeatheredMdMax,
        IdentifierTypeId = src.IdentifierTypeId,
        IdentifierValue = src.IdentifierValue,
        RestrictionId = src.RestrictionId,
        Canton = src.Canton,
        Municipality = src.Municipality,
        LogToolTypeId = src.LogToolTypeId,
        SourceTypeId = src.SourceTypeId,
        NationalInterest = src.NationalInterest,
        CoreRepositoryStored = src.CoreRepositoryStored,
        TopBedrockIntersected = src.TopBedrockIntersected,
        HasGroundwater = src.HasGroundwater,
        HasGeometry = src.HasGeometry,
        HasLogs = src.HasLogs,
        HasProfiles = src.HasProfiles,
        HasPhotos = src.HasPhotos,
        HasDocuments = src.HasDocuments,
    };

    private IQueryable<Borehole> ApplyFilters(IQueryable<Borehole> query, BoreholeFilterCriteria filterCriteria)
    {
        if (filterCriteria == null) return query;

        query = ApplyPolygonAndTextFilters(query, filterCriteria);
        query = ApplySimplePropertyFilters(query, filterCriteria);
        query = ApplyNestedPropertyFilters(query, filterCriteria);
        query = ApplyRangeFilters(query, filterCriteria);
        query = ApplyBooleanFilters(query, filterCriteria);
        return ApplyAvailabilityFilters(query, filterCriteria);
    }

    private static IQueryable<Borehole> ApplyPolygonAndTextFilters(IQueryable<Borehole> query, BoreholeFilterCriteria filterCriteria)
    {
        // Polygon geometry filter
        if (filterCriteria.Polygon != null)
        {
            query = query.Where(b =>
                b.Geometry != null &&
                filterCriteria.Polygon.Intersects(b.Geometry));
        }

        // Text filters
        query = WhereWordBoundaryMatch(query, filterCriteria.OriginalName, b => b.OriginalName);
        query = WhereWordBoundaryMatch(query, filterCriteria.ProjectName, b => b.ProjectName);
        return WhereWordBoundaryMatch(query, filterCriteria.Name, b => b.Name);
    }

    private static IQueryable<Borehole> ApplySimplePropertyFilters(IQueryable<Borehole> query, BoreholeFilterCriteria filterCriteria)
    {
        // Simple property filters
        if (HasAny(filterCriteria.StatusId))
        {
            query = query.Where(b => b.StatusId.HasValue && filterCriteria.StatusId.Contains(b.StatusId.Value));
        }

        if (HasAny(filterCriteria.TypeId))
        {
            query = query.Where(b => b.TypeId.HasValue && filterCriteria.TypeId.Contains(b.TypeId.Value));
        }

        if (HasAny(filterCriteria.PurposeId))
        {
            query = query.Where(b => b.PurposeId.HasValue && filterCriteria.PurposeId.Contains(b.PurposeId.Value));
        }

        if (HasAny(filterCriteria.WorkgroupId))
        {
            query = query.Where(b => b.WorkgroupId.HasValue && filterCriteria.WorkgroupId.Contains(b.WorkgroupId.Value));
        }

        if (HasAny(filterCriteria.RestrictionId))
        {
            query = query.Where(b => b.RestrictionId.HasValue && filterCriteria.RestrictionId.Contains(b.RestrictionId.Value));
        }

        if (HasAny(filterCriteria.Canton))
        {
            query = query.Where(b => b.Canton != null && filterCriteria.Canton.Contains(b.Canton));
        }

        if (HasAny(filterCriteria.Municipality))
        {
            query = query.Where(b => b.Municipality != null && filterCriteria.Municipality.Contains(b.Municipality));
        }

        return query;
    }

    private IQueryable<Borehole> ApplyNestedPropertyFilters(IQueryable<Borehole> query, BoreholeFilterCriteria filterCriteria)
    {
        // Nested property filters (requires joining with related tables)
        if (HasAny(filterCriteria.LogToolTypeId))
        {
            query = query.Where(b =>
                context.LogRuns.Any(lr => lr.BoreholeId == b.Id
                    && context.LogFiles.Any(lf => lf.LogRunId == lr.Id
                        && lf.LogFileToolTypeCodes != null
                        && lf.LogFileToolTypeCodes.Any(t => filterCriteria.LogToolTypeId.Contains(t.CodelistId)))));
        }

        if (HasAny(filterCriteria.SourceTypeId))
        {
            query = query.Where(b => b.BoreholeSourceTypeCodes != null && b.BoreholeSourceTypeCodes.Any(c => filterCriteria.SourceTypeId.Contains(c.CodelistId)));
        }

        // Identifier filters — strict same-row semantics: when both type and value
        // are present, both predicates must hold on the *same* BoreholeCodelist row.
        var hasIdentifierTypes = HasAny(filterCriteria.IdentifierTypeId);
        var valuePattern = WordBoundaryPatternOrNull(filterCriteria.IdentifierValue);
        var hasIdentifierValue = valuePattern is not null;
        if (hasIdentifierTypes || hasIdentifierValue)
        {
            var typeIds = filterCriteria.IdentifierTypeId;

            query = query.Where(b => b.BoreholeCodelists!.Any(c =>
                (!hasIdentifierTypes || typeIds!.Contains(c.CodelistId)) &&
                (!hasIdentifierValue || Regex.IsMatch(c.Value, valuePattern!, RegexOptions.IgnoreCase))));
        }

        // Workflow status filter
        if (HasAny(filterCriteria.WorkflowStatus))
        {
            query = query.Where(b => b.Workflow != null && filterCriteria.WorkflowStatus.Contains(b.Workflow.Status));
        }

        return query;
    }

    private static IQueryable<Borehole> ApplyRangeFilters(IQueryable<Borehole> query, BoreholeFilterCriteria filterCriteria)
    {
        // Date range filters
        if (filterCriteria.RestrictionUntilFrom.HasValue)
        {
            query = query.Where(b => b.RestrictionUntil >= filterCriteria.RestrictionUntilFrom.Value);
        }

        if (filterCriteria.RestrictionUntilTo.HasValue)
        {
            query = query.Where(b => b.RestrictionUntil <= filterCriteria.RestrictionUntilTo.Value);
        }

        // Numeric range filters
        if (filterCriteria.TotalDepthMin.HasValue)
        {
            query = query.Where(b => b.TotalDepth >= filterCriteria.TotalDepthMin.Value);
        }

        if (filterCriteria.TotalDepthMax.HasValue)
        {
            query = query.Where(b => b.TotalDepth <= filterCriteria.TotalDepthMax.Value);
        }

        if (filterCriteria.TopBedrockFreshMdMin.HasValue)
        {
            query = query.Where(b => b.TopBedrockFreshMd >= filterCriteria.TopBedrockFreshMdMin.Value);
        }

        if (filterCriteria.TopBedrockFreshMdMax.HasValue)
        {
            query = query.Where(b => b.TopBedrockFreshMd <= filterCriteria.TopBedrockFreshMdMax.Value);
        }

        if (filterCriteria.TopBedrockWeatheredMdMin.HasValue)
        {
            query = query.Where(b => b.TopBedrockWeatheredMd >= filterCriteria.TopBedrockWeatheredMdMin.Value);
        }

        if (filterCriteria.TopBedrockWeatheredMdMax.HasValue)
        {
            query = query.Where(b => b.TopBedrockWeatheredMd <= filterCriteria.TopBedrockWeatheredMdMax.Value);
        }

        return query;
    }

    private static IQueryable<Borehole> ApplyBooleanFilters(IQueryable<Borehole> query, BoreholeFilterCriteria filterCriteria)
    {
        // Boolean filters
        query = WhereNullableBoolean(query, filterCriteria.NationalInterest, b => b.NationalInterest);
        query = WhereNullableBoolean(query, filterCriteria.CoreRepositoryStored, b => b.CoreRepositoryStored);
        query = WhereNullableBoolean(query, filterCriteria.TopBedrockIntersected, b => b.TopBedrockIntersected);
        query = WhereNullableBoolean(query, filterCriteria.HasGroundwater, b => b.HasGroundwater);
        return WhereHasData(query, filterCriteria.HasGeometry, b => b.BoreholeGeometry != null && b.BoreholeGeometry.Any());
    }

    private IQueryable<Borehole> ApplyAvailabilityFilters(IQueryable<Borehole> query, BoreholeFilterCriteria filterCriteria)
    {
        // Availability filters (requires joining with related tables)
        query = WhereHasData(query, filterCriteria.HasLogs, b => context.LogRuns.Any(lr => lr.BoreholeId == b.Id));
        query = WhereHasData(query, filterCriteria.HasProfiles, HasAnyProfile);
        query = WhereHasData(query, filterCriteria.HasPhotos, HasAnyPhoto);
        return WhereHasData(query, filterCriteria.HasDocuments, HasAnyDocument);
    }

    private static bool HasAny<T>([NotNullWhen(true)] IEnumerable<T>? values) => values != null && values.Any();

    /// <summary>
    /// Keeps the boreholes whose nullable boolean <paramref name="property"/> matches the three-state
    /// <paramref name="filter"/>, where <see cref="NullableBooleanFilterValue.Null"/> matches an unset value.
    /// </summary>
    private static IQueryable<Borehole> WhereNullableBoolean(IQueryable<Borehole> query, NullableBooleanFilterValue? filter, Expression<Func<Borehole, bool?>> property)
    {
        if (filter is null) return query;

        bool? expectedValue = filter == NullableBooleanFilterValue.Null ? null : filter == NullableBooleanFilterValue.True;
        var matchesFilter = Expression.Lambda<Func<Borehole, bool>>(
            Expression.Equal(property.Body, Expression.Constant(expectedValue, typeof(bool?))),
            property.Parameters);
        return query.Where(matchesFilter);
    }

    /// <summary>
    /// Keeps the boreholes whose text <paramref name="column"/> is a word-boundary match for
    /// <paramref name="typedText"/>, or all boreholes when nothing is typed.
    /// </summary>
    private static IQueryable<Borehole> WhereWordBoundaryMatch(IQueryable<Borehole> query, string? typedText, Expression<Func<Borehole, string?>> column)
    {
        if (string.IsNullOrWhiteSpace(typedText)) return query;

        var pattern = TextFilterPatterns.From(typedText).WordBoundary;
        Expression<Func<string?, bool>> matches = value => value != null && Regex.IsMatch(value, pattern, RegexOptions.IgnoreCase);
        var body = ReplacingExpressionVisitor.Replace(matches.Parameters[0], column.Body, matches.Body);
        return query.Where(Expression.Lambda<Func<Borehole, bool>>(body, column.Parameters));
    }

    private static string? WordBoundaryPatternOrNull(string? typedText) =>
        string.IsNullOrWhiteSpace(typedText) ? null : TextFilterPatterns.From(typedText).WordBoundary;

    /// <summary>
    /// Keeps the boreholes for which <paramref name="hasData"/> holds when the <paramref name="filter"/> is
    /// <see cref="BooleanFilterValue.True"/>, and those for which it does not hold otherwise.
    /// </summary>
    private static IQueryable<Borehole> WhereHasData(IQueryable<Borehole> query, BooleanFilterValue? filter, Expression<Func<Borehole, bool>> hasData)
    {
        if (filter is null) return query;
        if (filter == BooleanFilterValue.True) return query.Where(hasData);

        var hasNoData = Expression.Lambda<Func<Borehole, bool>>(Expression.Not(hasData.Body), hasData.Parameters);
        return query.Where(hasNoData);
    }

    private static IQueryable<Borehole> ApplyOrdering(IQueryable<Borehole> query, BoreholeOrderBy? orderBy, OrderDirection? direction)
    {
        var isDescending = direction == OrderDirection.Desc;

        // The id tiebreaker keeps pages from skipping or repeating boreholes with equal sort keys.
        if (orderBy is null)
        {
            return isDescending
                ? query.OrderByDescending(b => b.Name).ThenByDescending(b => b.Id)
                : query.OrderBy(b => b.Name).ThenBy(b => b.Id);
        }

        Expression<Func<Borehole, object>> orderExpression = orderBy switch
        {
            BoreholeOrderBy.Id => b => b.Id,
            BoreholeOrderBy.OriginalName => b => b.OriginalName ?? string.Empty,
            BoreholeOrderBy.Name => b => b.Name ?? string.Empty,
            BoreholeOrderBy.WorkgroupId => b => b.WorkgroupId ?? 0,
            BoreholeOrderBy.StatusId => b => b.StatusId ?? 0,
            BoreholeOrderBy.TypeId => b => b.TypeId ?? 0,
            BoreholeOrderBy.PurposeId => b => b.PurposeId ?? 0,
            BoreholeOrderBy.LocationX => b => b.LocationX ?? 0,
            BoreholeOrderBy.LocationY => b => b.LocationY ?? 0,
            BoreholeOrderBy.ElevationZ => b => b.ElevationZ ?? 0,
            BoreholeOrderBy.TotalDepth => b => b.TotalDepth ?? 0,
            _ => b => b.Name ?? string.Empty,
        };

        return isDescending
            ? query.OrderByDescending(orderExpression).ThenByDescending(b => b.Id)
            : query.OrderBy(orderExpression).ThenBy(b => b.Id);
    }

    /// <summary>
    /// Selects the map row of a borehole. The attachment flags apply the availability predicates, which EF
    /// translates to <c>EXISTS</c> subqueries, so the map flags exactly the boreholes the filters select.
    /// </summary>
    private Expression<Func<Borehole, MapBoreholeRow>> SelectMapBoreholeRow()
    {
        Expression<Func<Borehole, bool, bool, bool, MapBoreholeRow>> selectRow = (b, hasProfiles, hasDocuments, hasPhotos) => new MapBoreholeRow(
            b.Id,
            b.Name,
            b.TypeId,
            b.RestrictionId,
            b.PurposeId,
            b.TotalDepth,
            b.Workflow == null ? null : b.Workflow.Status,
            b.Workflow == null ? null : b.Workflow.HasRequestedChanges,
            hasProfiles,
            hasDocuments,
            hasPhotos,
            b.LocationX ?? 0,
            b.LocationY ?? 0);

        // The bool parameters are placeholders: each is replaced by its predicate, applied to the row's borehole.
        var borehole = selectRow.Parameters[0];
        var body = ReplacingExpressionVisitor.Replace(
            [selectRow.Parameters[1], selectRow.Parameters[2], selectRow.Parameters[3]],
            [ApplyTo(HasAnyProfile, borehole), ApplyTo(HasAnyDocument, borehole), ApplyTo(HasAnyPhoto, borehole)],
            selectRow.Body);
        return Expression.Lambda<Func<Borehole, MapBoreholeRow>>(body, borehole);
    }

    private static Expression ApplyTo(Expression<Func<Borehole, bool>> predicate, ParameterExpression borehole) =>
        ReplacingExpressionVisitor.Replace(predicate.Parameters[0], borehole, predicate.Body);

    private static FeatureCollection BuildGeoJson(IEnumerable<MapBoreholeRow> boreholes, bool includeWorkflow)
    {
        var featureCollection = new FeatureCollection();

        foreach (var borehole in boreholes)
        {
            var point = new Point(borehole.LocationX, borehole.LocationY) { SRID = SpatialReferenceIdentifier.LV95 };
            var attributes = new AttributesTable
            {
                // Include selected attributes needed for map display and popups.
                { "id", borehole.Id },
                { "type", borehole.TypeId },
                { "name", borehole.Name },
                { "restriction", borehole.RestrictionId },
                { "purpose", borehole.PurposeId },
                { "totalDepth", borehole.TotalDepth },
                { "hasProfiles", borehole.HasProfiles },
                { "hasDocuments", borehole.HasDocuments },
                { "hasPhotos", borehole.HasPhotos },
            };
            if (includeWorkflow)
            {
                attributes.Add("workflowStatus", borehole.WorkflowStatus?.ToString());
                attributes.Add("hasRequestedChanges", borehole.HasRequestedChanges);
            }

            var feature = new Feature(point, attributes);
            featureCollection.Add(feature);
        }

        return featureCollection;
    }

    private sealed record SelectableBoreholeRow(int Id, DateTime? Locked);

    private sealed record MapBoreholeRow(
        int Id,
        string? Name,
        int? TypeId,
        int? RestrictionId,
        int? PurposeId,
        double? TotalDepth,
        WorkflowStatus? WorkflowStatus,
        bool? HasRequestedChanges,
        bool HasProfiles,
        bool HasDocuments,
        bool HasPhotos,
        double LocationX,
        double LocationY);

    // A class with init properties rather than a positional record: EF Core translates later
    // operators on member-initialized projections, but not on constructor projections.
    private sealed class SuggestionRow
    {
        public required string Value { get; init; }

        public int BoreholeId { get; init; }
    }

    private sealed class SuggestionCandidate
    {
        public required string Value { get; init; }

        public bool IsExact { get; init; }

        public bool IsWordBoundaryMatch { get; init; }

        public bool StartsWithTypedText { get; init; }

        public bool ContainsTypedText { get; init; }

        public int BoreholeCount { get; init; }
    }

    private sealed record RankedSuggestion(string Value, SuggestionRank Rank, int Count);

    private enum SuggestionRank
    {
        Exact,
        WordBoundaryMatch,
        StartsWithTypedText,
        ContainsTypedText,
        EqualWithoutSeparators,
    }
}
