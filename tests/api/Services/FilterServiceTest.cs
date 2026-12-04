using BDMS.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NetTopologySuite.Geometries;
using NetTopologySuite.IO.Converters;
using Npgsql;
using System.Globalization;
using System.Text.Json;

namespace BDMS.Services;

[TestClass]
public class FilterServiceTest
{
    private const string AdminSubjectId = "sub_admin";
    private const string EditorSubjectId = "sub_editor";
    private const string HasProfilesAttribute = "hasProfiles";
    private const string HasDocumentsAttribute = "hasDocuments";
    private const string HasPhotosAttribute = "hasPhotos";

    // Boreholes added for the text filter tests live in this canton, so seeded data cannot change their counts.
    private const string TextFilterTestCanton = "Text filter test canton";

    // Starts with the ID code "ID-7" but is no word-boundary match for it, since a digit follows.
    private const string LongerIdCode = "ID-77";
    private BdmsContext context;
    private FilterService filterService;
    private User adminUser;
    private User editorUser;

    [TestInitialize]
    public async Task TestInitialize()
    {
        context = ContextFactory.GetTestContext();
        filterService = new FilterService(context, CreateConfiguration(anonymousModeEnabled: false));
        adminUser = await context.UsersWithIncludes.AsNoTracking().SingleAsync(u => u.SubjectId == AdminSubjectId);
        editorUser = await context.UsersWithIncludes.AsNoTracking().SingleAsync(u => u.SubjectId == EditorSubjectId);
    }

    private static IConfiguration CreateConfiguration(bool anonymousModeEnabled) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Auth:Authority"] = "http://localhost",
            ["Auth:Audience"] = "bdms",
            ["Auth:Scopes"] = "openid",
            ["Auth:AnonymousModeEnabled"] = anonymousModeEnabled.ToString(),
        })
        .Build();

    [TestCleanup]
    public async Task TestCleanup() => await context.DisposeAsync();

    [TestMethod]
    public async Task FilterBoreholesWithoutFiltersReturnsAllBoreholesForAdmin()
    {
        await AddTwoBoreholesToWorkgroupWithId3();
        var filterRequest = new FilterRequest
        {
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(102, result.TotalCount);
        Assert.IsNotNull(result.Boreholes);
        Assert.AreEqual(100, result.Boreholes.Count());
    }

    [TestMethod]
    public async Task FilterBoreholesWithoutFiltersReturnsOnlyWorkgroupBoreholesForEditor()
    {
        await AddTwoBoreholesToWorkgroupWithId3();
        var filterRequest = new FilterRequest
        {
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, editorUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(100, result.TotalCount);
        Assert.IsNotNull(result.Boreholes);
        Assert.AreEqual(100, result.Boreholes.Count());

        // Editor should only see boreholes from their workgroups
        var editor = await context.UsersWithIncludes
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.SubjectId == EditorSubjectId);

        Assert.IsNotNull(editor);
        var allowedWorkgroupIds = editor.WorkgroupRoles.Select(w => w.WorkgroupId).ToList();

        foreach (var borehole in result.Boreholes)
        {
            Assert.IsTrue(borehole.WorkgroupId.HasValue);
            Assert.IsTrue(allowedWorkgroupIds.Contains(borehole.WorkgroupId.Value));
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithOriginalNameFilterReturnsMatchingBoreholes()
    {
        var existingBoreholeName = "Luther Littel";

        // Use the first word of the name for the filter
        var searchTerm = existingBoreholeName.Split(' ')[0];

        var filterRequest = new FilterRequest
        {
            OriginalName = searchTerm,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(1, result.TotalCount);

        foreach (var borehole in result.Boreholes)
        {
            Assert.IsTrue(borehole.OriginalName != null && borehole.OriginalName.Contains(searchTerm, StringComparison.OrdinalIgnoreCase));
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithWorkgroupIdFilterReturnsMatchingBoreholes()
    {
        await AddTwoBoreholesToWorkgroupWithId3();
        var filterRequest = new FilterRequest
        {
            WorkgroupId = new List<int> { 3 },
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(2, result.TotalCount);

        foreach (var borehole in result.Boreholes)
        {
            Assert.AreEqual(3, borehole.WorkgroupId);
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithTotalDepthRangeReturnsMatchingBoreholes()
    {
        var filterRequest = new FilterRequest
        {
            TotalDepthMin = 100,
            TotalDepthMax = 500,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(20, result.TotalCount);
        foreach (var borehole in result.Boreholes)
        {
            if (borehole.TotalDepth.HasValue)
            {
                Assert.IsTrue(borehole.TotalDepth.Value >= 100);
                Assert.IsTrue(borehole.TotalDepth.Value <= 500);
            }
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithPolygonFilterReturnsMatchingBoreholes()
    {
        // Find a borehole with coordinates in the test data
        var existingBorehole = await context.Boreholes
            .Where(b => b.LocationX != null && b.LocationY != null)
            .FirstOrDefaultAsync();
        Assert.IsNotNull(existingBorehole);

        // Create a polygon that covers the borehole's location with a large buffer
        var coordX = existingBorehole!.LocationX.Value;
        var coordY = existingBorehole.LocationY.Value;
        var buffer = 10000; // 10km buffer to ensure it covers the point

        var coordinates = new Coordinate[]
        {
            new Coordinate(coordX - buffer, coordY - buffer),
            new Coordinate(coordX + buffer, coordY - buffer),
            new Coordinate(coordX + buffer, coordY + buffer),
            new Coordinate(coordX - buffer, coordY + buffer),
            new Coordinate(coordX - buffer, coordY - buffer),
        };

        var polygon = new Polygon(new LinearRing(coordinates)) { SRID = SpatialReferenceIdentifier.LV95 };

        var filterRequest = new FilterRequest
        {
            Polygon = polygon,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(1, result.TotalCount);

        // Verify that the borehole we used to create the polygon is in the results
        CollectionAssert.Contains(result.Boreholes.Select(b => b.Id).ToList(), existingBorehole.Id, $"Expected borehole with ID {existingBorehole.Id} to be in the filtered results");
    }

    [TestMethod]
    public void FilterRequestReadsPolygonAsLv95()
    {
        var filterRequest = DeserializeFilterRequestWithSquare(2600000, 1200000, 10000);

        Assert.IsNotNull(filterRequest.Polygon);
        Assert.AreEqual(SpatialReferenceIdentifier.LV95, filterRequest.Polygon.SRID);
    }

    [TestMethod]
    public async Task FilterBoreholesWithPolygonFromJsonReturnsMatchingBoreholes()
    {
        var existingBorehole = await context.Boreholes
            .Where(b => b.LocationX != null && b.LocationY != null && b.Geometry != null)
            .FirstAsync();
        var filterRequest = DeserializeFilterRequestWithSquare(existingBorehole.LocationX.Value, existingBorehole.LocationY.Value, 10000);
        filterRequest.PageNumber = 1;
        filterRequest.PageSize = 100;

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsTrue(result.TotalCount > 0);
        CollectionAssert.Contains(result.Boreholes.Select(b => b.Id).ToList(), existingBorehole.Id);
    }

    [TestMethod]
    public async Task FilterBoreholesWithWgs84SridPolygonFailsInPostGis()
    {
        // Control for FilterRequestReadsPolygonAsLv95: the global converter reads GeoJSON as SRID 4326,
        // which PostGIS refuses to intersect with the LV95 borehole points.
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new GeoJsonConverterFactory() } };
        var polygon = JsonSerializer.Deserialize<Geometry>(SquareGeoJson(2600000, 1200000, 10000), options);
        Assert.IsNotNull(polygon);
        Assert.AreEqual(4326, polygon.SRID);

        await Assert.ThrowsAsync<PostgresException>(
            () => filterService.FilterBoreholesAsync(new FilterRequest { Polygon = polygon, PageNumber = 1, PageSize = 100 }, adminUser));
    }

    [TestMethod]
    public async Task GetFilterStatsWithPolygonCountsOnlyBoreholesInPolygon()
    {
        var existingBorehole = await context.Boreholes
            .Where(b => b.LocationX != null && b.LocationY != null && b.Geometry != null)
            .FirstAsync();
        var filterRequest = DeserializeFilterRequestWithSquare(existingBorehole.LocationX.Value, existingBorehole.LocationY.Value, 10000);
        var totalBoreholes = await context.Boreholes.CountAsync();

        var filtered = await filterService.FilterBoreholesAsync(filterRequest, adminUser);
        var stats = await filterService.GetFilterStatsAsync(filterRequest, adminUser);

        Assert.IsTrue(filtered.TotalCount < totalBoreholes, "The test polygon must exclude some boreholes to prove the stats honour it.");
        Assert.AreEqual(filtered.TotalCount, stats.HasLogs.True + stats.HasLogs.False);
    }

    // Deserializes like the API does: the global converter as registered in Program.cs, plus whatever
    // FilterRequest declares on its properties.
    private static FilterRequest DeserializeFilterRequestWithSquare(double centerX, double centerY, double halfSize)
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new GeoJsonConverterFactory() } };
        return JsonSerializer.Deserialize<FilterRequest>($$"""{"polygon":{{SquareGeoJson(centerX, centerY, halfSize)}}}""", options)
            ?? throw new InvalidOperationException("The JSON did not contain a filter request.");
    }

    private static string SquareGeoJson(double centerX, double centerY, double halfSize)
    {
        var (minX, minY, maxX, maxY) = (centerX - halfSize, centerY - halfSize, centerX + halfSize, centerY + halfSize);
        return string.Create(
            CultureInfo.InvariantCulture,
            $$"""{"type":"Polygon","coordinates":[[[{{minX}},{{minY}}],[{{maxX}},{{minY}}],[{{maxX}},{{maxY}}],[{{minX}},{{maxY}}],[{{minX}},{{minY}}]]]}""");
    }

    [TestMethod]
    public async Task FilterBoreholesAsyncWithPaginationReturnsPaginatedResults()
    {
        var filterRequest = new FilterRequest
        {
            PageNumber = 1,
            PageSize = 5,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(5, result.Boreholes.Count());
        Assert.AreEqual(1, result.PageNumber);
        Assert.AreEqual(5, result.PageSize);
        Assert.AreEqual(20, result.TotalPages);
    }

    [TestMethod]
    public async Task FilterBoreholesWithOrderingReturnsOrderedResults()
    {
        var filterRequest = new FilterRequest
        {
            OrderBy = BoreholeOrderBy.TotalDepth,
            Direction = OrderDirection.Asc,
            PageNumber = 1,
            PageSize = 10,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(10, result.Boreholes.Count());

        var boreholesList = result.Boreholes.ToList();
        for (int i = 1; i < boreholesList.Count; i++)
        {
            var prev = boreholesList[i - 1].TotalDepth ?? 0;
            var current = boreholesList[i].TotalDepth ?? 0;
            Assert.IsTrue(prev <= current);
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithDescendingOrderingReturnsOrderedResults()
    {
        var filterRequest = new FilterRequest
        {
            OrderBy = BoreholeOrderBy.TotalDepth,
            Direction = OrderDirection.Desc,
            PageNumber = 1,
            PageSize = 10,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(10, result.Boreholes.Count());

        var boreholesList = result.Boreholes.ToList();
        for (int i = 1; i < boreholesList.Count; i++)
        {
            var prev = boreholesList[i - 1].TotalDepth ?? 0;
            var current = boreholesList[i].TotalDepth ?? 0;
            Assert.IsTrue(prev >= current);
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithBooleanFiltersReturnsMatchingBoreholes()
    {
        var filterRequest = new FilterRequest
        {
            NationalInterest = NullableBooleanFilterValue.True,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);

        foreach (var borehole in result.Boreholes)
        {
            Assert.IsTrue(borehole.NationalInterest == true);
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithBooleanFilterFalseReturnsMatchingBoreholes()
    {
        var filterRequest = new FilterRequest
        {
            NationalInterest = NullableBooleanFilterValue.False,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);

        foreach (var borehole in result.Boreholes)
        {
            Assert.IsTrue(borehole.NationalInterest == false);
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithBooleanFilterUndefinedReturnsBorehoresWithNullValue()
    {
        var filterRequest = new FilterRequest
        {
            NationalInterest = NullableBooleanFilterValue.Null,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);

        foreach (var borehole in result.Boreholes)
        {
            Assert.IsNull(borehole.NationalInterest);
        }
    }

    [TestMethod]
    public async Task FilterBoreholesAsyncReturnsSelectableBoreholeIdsAndTotalCount()
    {
        // Add locked borehole
        var lockedBorehole = new Borehole
        {
            OriginalName = "Locked borehole",
            Locked = DateTime.UtcNow,
        };

        await context.Boreholes.AddAsync(lockedBorehole);
        await context.SaveChangesAsync();

        var filterRequest = new FilterRequest
        {
            PageNumber = 1,
            PageSize = 5,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(5, result.Boreholes.Count());

        // should contain all results, not just paginated ones
        Assert.AreEqual(101, result.TotalCount); // all boreholes
        Assert.AreEqual(100, result.SelectableBoreholeIds.Count()); // unlocked boreholes
    }

    [TestMethod]
    public async Task FilterBoreholesWithHasLogsFilterReturnsMatchingBoreholes()
    {
        var filterRequest = new FilterRequest
        {
            HasLogs = BooleanFilterValue.True,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(100, result.TotalCount);

        // Verify that boreholes have logs
        foreach (var borehole in result.Boreholes)
        {
            var hasLogs = await context.LogRuns.AnyAsync(lr => lr.BoreholeId == borehole.Id);
            Assert.IsTrue(hasLogs);
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithHasLogsFilterFalseReturnsMatchingBoreholes()
    {
        var expectedCount = await context.Boreholes
            .CountAsync(b => !context.LogRuns.Any(lr => lr.BoreholeId == b.Id));

        var filterRequest = new FilterRequest
        {
            HasLogs = BooleanFilterValue.False,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(expectedCount, result.TotalCount);

        // Verify that no returned borehole has log runs
        foreach (var borehole in result.Boreholes)
        {
            var hasLogs = await context.LogRuns.AnyAsync(lr => lr.BoreholeId == borehole.Id);
            Assert.IsFalse(hasLogs);
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithHasProfilesFiltersReturnsMatchingBoreholes()
    {
        var filterRequest = new FilterRequest
        {
            HasProfiles = BooleanFilterValue.True,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(100, result.TotalCount);

        // Verify that boreholes have profiles (boreholefiles).
        foreach (var borehole in result.Boreholes)
        {
            var hasProfiles = await context.Profiles.AnyAsync(s => s.BoreholeId == borehole.Id);
            Assert.IsTrue(hasProfiles);
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithHasProfilesFilterFalseReturnsMatchingBoreholes()
    {
        var expectedCount = await context.Boreholes
            .CountAsync(b => !context.Profiles.Any(p => p.BoreholeId == b.Id));

        var filterRequest = new FilterRequest
        {
            HasProfiles = BooleanFilterValue.False,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(expectedCount, result.TotalCount);

        // Verify that no returned borehole has profiles (boreholefiles)
        foreach (var borehole in result.Boreholes)
        {
            var hasProfiles = await context.Profiles.AnyAsync(p => p.BoreholeId == borehole.Id);
            Assert.IsFalse(hasProfiles);
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithNameFilterReturnsMatchingBoreholes()
    {
        // Find a borehole with an alternate name and use the whole name for the filter
        var searchTerm = await context.Boreholes
            .Where(b => !string.IsNullOrEmpty(b.Name))
            .Select(b => b.Name)
            .FirstOrDefaultAsync();

        Assert.IsNotNull(searchTerm);

        var filterRequest = new FilterRequest
        {
            Name = searchTerm,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.IsTrue(result.TotalCount > 0);

        foreach (var borehole in result.Boreholes)
        {
            Assert.IsTrue(borehole.Name != null && borehole.Name.Contains(searchTerm, StringComparison.OrdinalIgnoreCase));
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithProjectNameFilterReturnsMatchingBoreholes()
    {
        // Find a borehole with a project name and use the whole project name for the filter
        var searchTerm = await context.Boreholes
            .Where(b => !string.IsNullOrEmpty(b.ProjectName))
            .Select(b => b.ProjectName)
            .FirstOrDefaultAsync();

        Assert.IsNotNull(searchTerm);

        var filterRequest = new FilterRequest
        {
            ProjectName = searchTerm,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.IsTrue(result.TotalCount > 0);

        // Get original Boreholes since ProjectName is not present in result BoreholeListItem.
        var originalBoreholes = context.Boreholes.Where(ob => result.Boreholes.Select(b => b.Id).Contains(ob.Id));
        Assert.AreEqual(result.Boreholes.Count(), await originalBoreholes.CountAsync());

        foreach (var borehole in originalBoreholes)
        {
            Assert.IsTrue(borehole.ProjectName != null && borehole.ProjectName.Contains(searchTerm, StringComparison.OrdinalIgnoreCase));
        }
    }

    [TestMethod]
    [DataRow("B1", "B1", true)]
    [DataRow("B1", "B1/2", true)]
    [DataRow("B1", "B1 neu", true)]
    [DataRow("B1", "KB B1", true)]
    [DataRow("B1", "B1a", true)]
    [DataRow("B1", "B12", false)]
    [DataRow("B1", "KB1", false)]
    [DataRow("B1", "GB12", false)]
    [DataRow("KB", "KB12", true)]
    [DataRow("KB", "KB 12", true)]
    [DataRow("KB", "SKB12", false)]
    [DataRow("12", "12", true)]
    [DataRow("12", "12345", false)]
    [DataRow("12", "991299", false)]
    [DataRow("Aarau", "Aarau Nord", true)]
    [DataRow("/2", "B1/2", true)]
    [DataRow("B1/", "B1/2", true)]
    [DataRow("B_1", "BX1", false)]
    [DataRow("B%1", "BX1", false)]
    [DataRow("kb b1", "KB B1", true)]
    [DataRow(" B1 ", "B1", true)]
    [DataRow("Z", "Zürich", false)]
    [DataRow("Gen", "Genève", false)]
    [DataRow("Fran", "Français", false)]
    [DataRow("C", "Cœuve", false)]
    [DataRow("zürich", "ZÜRICH", true)]
    [DataRow("cœuve", "CŒUVE", true)]
    public async Task TextFiltersMatchWholeWordsOnly(string typedText, string value, bool expectedMatch)
    {
        // A borehole holding exactly the typed text always matches, so the expected count is 2 or 1.
        var identifierTypeId = await GetFirstIdentifierTypeIdAsync();
        await AddTextFilterTestBoreholeAsync(typedText.Trim(), identifierTypeId);
        await AddTextFilterTestBoreholeAsync(value, identifierTypeId);
        var expectedCount = expectedMatch ? 2 : 1;
        var because = $"'{typedText}' against '{value}'";

        Assert.AreEqual(expectedCount, await CountInTestCantonAsync(new FilterRequest { Name = typedText }), $"Name filter, {because}");
        Assert.AreEqual(expectedCount, await CountInTestCantonAsync(new FilterRequest { OriginalName = typedText }), $"Original name filter, {because}");
        Assert.AreEqual(expectedCount, await CountInTestCantonAsync(new FilterRequest { ProjectName = typedText }), $"Project name filter, {because}");
        Assert.AreEqual(expectedCount, await CountInTestCantonAsync(new FilterRequest { IdentifierValue = typedText }), $"ID code filter, {because}");

        var stats = await filterService.GetFilterStatsAsync(InTestCanton(new FilterRequest { IdentifierValue = typedText }), adminUser);
        Assert.AreEqual(expectedCount, stats.IdentifierTypeId.GetValueOrDefault(identifierTypeId), $"ID type count, {because}");

        foreach (var field in Enum.GetValues<BoreholeSuggestionField>())
        {
            var suggestions = await filterService.GetSuggestionsAsync(field, typedText, 10, InTestCanton(new FilterRequest()), adminUser);
            Assert.AreEqual(expectedCount, suggestions.Single(s => s.Value == typedText.Trim()).Count, $"{field} suggestion count, {because}");
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithStatusIdFilterReturnsMatchingBoreholes()
    {
        // Find a borehole with a status
        var existingBorehole = await context.Boreholes
            .Where(b => b.StatusId.HasValue)
            .FirstOrDefaultAsync();

        Assert.IsNotNull(existingBorehole);
        Assert.IsTrue(existingBorehole.StatusId.HasValue);

        var filterRequest = new FilterRequest
        {
            StatusId = new List<int> { existingBorehole.StatusId.Value },
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.IsTrue(result.TotalCount > 0);

        foreach (var borehole in result.Boreholes)
        {
            Assert.AreEqual(existingBorehole.StatusId, borehole.StatusId);
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithTypeIdFilterReturnsMatchingBoreholes()
    {
        // Find a borehole with a type
        var existingBorehole = await context.Boreholes
            .Where(b => b.TypeId.HasValue)
            .FirstOrDefaultAsync();

        Assert.IsNotNull(existingBorehole);
        Assert.IsTrue(existingBorehole.TypeId.HasValue);

        var filterRequest = new FilterRequest
        {
            TypeId = new List<int> { existingBorehole.TypeId.Value },
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.IsTrue(result.TotalCount > 0);

        foreach (var borehole in result.Boreholes)
        {
            Assert.AreEqual(existingBorehole.TypeId, borehole.TypeId);
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithPurposeIdFilterReturnsMatchingBoreholes()
    {
        // Find a borehole with a purpose
        var existingBorehole = await context.Boreholes
            .Where(b => b.PurposeId.HasValue)
            .FirstOrDefaultAsync();

        Assert.IsNotNull(existingBorehole);
        Assert.IsTrue(existingBorehole.PurposeId.HasValue);

        var filterRequest = new FilterRequest
        {
            PurposeId = new List<int> { existingBorehole.PurposeId.Value },
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.IsTrue(result.TotalCount > 0);

        foreach (var borehole in result.Boreholes)
        {
            Assert.AreEqual(existingBorehole.PurposeId, borehole.PurposeId);
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithRestrictionIdFilterReturnsMatchingBoreholes()
    {
        // Find a borehole with a restriction
        var existingBorehole = await context.Boreholes
            .Where(b => b.RestrictionId.HasValue)
            .FirstOrDefaultAsync();

        Assert.IsNotNull(existingBorehole);
        Assert.IsTrue(existingBorehole.RestrictionId.HasValue);

        var filterRequest = new FilterRequest
        {
            RestrictionId = new List<int> { existingBorehole.RestrictionId.Value },
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.IsTrue(result.TotalCount > 0);

        foreach (var borehole in result.Boreholes)
        {
            Assert.AreEqual(existingBorehole.RestrictionId, borehole.RestrictionId);
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithRestrictionUntilRangeReturnsMatchingBoreholes()
    {
        // Find boreholes with restriction dates
        var existingBorehole = await context.Boreholes
            .Where(b => b.RestrictionUntil.HasValue)
            .OrderBy(b => b.RestrictionUntil)
            .FirstOrDefaultAsync();

        Assert.IsNotNull(existingBorehole);
        Assert.IsTrue(existingBorehole.RestrictionUntil.HasValue);

        var fromDate = existingBorehole.RestrictionUntil.Value.AddDays(-30);
        var toDate = existingBorehole.RestrictionUntil.Value.AddDays(30);

        var filterRequest = new FilterRequest
        {
            RestrictionUntilFrom = fromDate,
            RestrictionUntilTo = toDate,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.IsTrue(result.TotalCount > 0);

        foreach (var borehole in result.Boreholes)
        {
            if (borehole.RestrictionUntil.HasValue)
            {
                Assert.IsTrue(borehole.RestrictionUntil.Value >= fromDate);
                Assert.IsTrue(borehole.RestrictionUntil.Value <= toDate);
            }
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithRestrictionUntilFromOnlyReturnsMatchingBoreholes()
    {
        // Test filtering with only RestrictionUntilFrom (no upper bound)
        var testDate = new DateOnly(2025, 1, 1);

        // Add test boreholes with specific dates
        var testBoreholes = new List<Borehole>
        {
            new Borehole
            {
                OriginalName = "Test Borehole Before Date",
                WorkgroupId = 1,
                RestrictionUntil = new DateOnly(2024, 12, 31),
                Workflow = new Workflow { ReviewedTabs = new(), PublishedTabs = new() },
            },
            new Borehole
            {
                OriginalName = "Test Borehole On Date",
                WorkgroupId = 1,
                RestrictionUntil = testDate,
                Workflow = new Workflow { ReviewedTabs = new(), PublishedTabs = new() },
            },
            new Borehole
            {
                OriginalName = "Test Borehole After Date",
                WorkgroupId = 1,
                RestrictionUntil = new DateOnly(2025, 6, 1),
                Workflow = new Workflow { ReviewedTabs = new(), PublishedTabs = new() },
            },
        };

        await context.Boreholes.AddRangeAsync(testBoreholes);
        await context.SaveChangesAsync();

        var filterRequest = new FilterRequest
        {
            RestrictionUntilFrom = testDate,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(2, result.TotalCount);

        // Verify that all returned boreholes have restriction date on or after testDate
        foreach (var borehole in result.Boreholes)
        {
            if (borehole.RestrictionUntil.HasValue)
            {
                Assert.IsTrue(borehole.RestrictionUntil.Value >= testDate, $"Borehole {borehole.Id} has RestrictionUntil {borehole.RestrictionUntil.Value} which is before {testDate}");
            }
        }

        // Verify our test boreholes
        var returnedIds = result.Boreholes.Select(b => b.Id).ToList();
        Assert.IsFalse(returnedIds.Contains(testBoreholes[0].Id), "Borehole before date should not be included");
        Assert.IsTrue(returnedIds.Contains(testBoreholes[1].Id), "Borehole on date should be included");
        Assert.IsTrue(returnedIds.Contains(testBoreholes[2].Id), "Borehole after date should be included");
    }

    [TestMethod]
    public async Task FilterBoreholesWithRestrictionUntilToOnlyReturnsMatchingBoreholes()
    {
        // Test filtering with only RestrictionUntilTo (no lower bound)
        var testDate = new DateOnly(2025, 3, 1);

        // Add test boreholes with specific dates
        var testBoreholes = new List<Borehole>
        {
            new Borehole
            {
                OriginalName = "Test Borehole Before Limit",
                WorkgroupId = 1,
                RestrictionUntil = new DateOnly(2025, 1, 1),
                Workflow = new Workflow { ReviewedTabs = new(), PublishedTabs = new() },
            },
            new Borehole
            {
                OriginalName = "Test Borehole On Limit",
                WorkgroupId = 1,
                RestrictionUntil = testDate,
                Workflow = new Workflow { ReviewedTabs = new(), PublishedTabs = new() },
            },
            new Borehole
            {
                OriginalName = "Test Borehole After Limit",
                WorkgroupId = 1,
                RestrictionUntil = new DateOnly(2025, 12, 31),
                Workflow = new Workflow { ReviewedTabs = new(), PublishedTabs = new() },
            },
        };

        await context.Boreholes.AddRangeAsync(testBoreholes);
        await context.SaveChangesAsync();

        var filterRequest = new FilterRequest
        {
            RestrictionUntilTo = testDate,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.IsTrue(result.TotalCount >= 2);

        // Verify that all returned boreholes have restriction date on or before testDate
        foreach (var borehole in result.Boreholes)
        {
            if (borehole.RestrictionUntil.HasValue)
            {
                Assert.IsTrue(borehole.RestrictionUntil.Value <= testDate, $"Borehole {borehole.Id} has RestrictionUntil {borehole.RestrictionUntil.Value} which is after {testDate}");
            }
        }

        // Verify our test boreholes
        var returnedIds = result.SelectableBoreholeIds;
        Assert.IsTrue(returnedIds.Contains(testBoreholes[0].Id), "Borehole before limit should be included");
        Assert.IsTrue(returnedIds.Contains(testBoreholes[1].Id), "Borehole on limit should be included");
        Assert.IsFalse(returnedIds.Contains(testBoreholes[2].Id), "Borehole after limit should not be included");
    }

    [TestMethod]
    public async Task FilterBoreholesWithExactRestrictionUntilDateReturnsMatchingBoreholes()
    {
        // Test filtering with exact date match (both from and to are the same)
        var exactDate = new DateOnly(2025, 5, 15);

        // Add test borehole with exact date
        var testBorehole = new Borehole
        {
            OriginalName = "Test Borehole Exact Date",
            WorkgroupId = 1,
            RestrictionUntil = exactDate,
            Workflow = new Workflow { ReviewedTabs = new(), PublishedTabs = new() },
        };

        await context.Boreholes.AddAsync(testBorehole);
        await context.SaveChangesAsync();

        var filterRequest = new FilterRequest
        {
            RestrictionUntilFrom = exactDate,
            RestrictionUntilTo = exactDate,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.IsTrue(result.TotalCount > 0);

        // Verify that all returned boreholes have exactly this restriction date
        foreach (var borehole in result.Boreholes)
        {
            if (borehole.RestrictionUntil.HasValue)
            {
                Assert.AreEqual(exactDate, borehole.RestrictionUntil.Value, $"Borehole {borehole.Id} should have RestrictionUntil exactly {exactDate}");
            }
        }

        Assert.IsTrue(result.Boreholes.Any(b => b.Id == testBorehole.Id), "Test borehole with exact date should be in results");
    }

    [TestMethod]
    public async Task FilterBoreholesWithTopBedrockFreshMdRangeReturnsMatchingBoreholes()
    {
        var filterRequest = new FilterRequest
        {
            TopBedrockFreshMdMin = 10,
            TopBedrockFreshMdMax = 100,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(11, result.TotalCount);

        // Get original Boreholes since TopBedrockFreshMd is not present in result BoreholeListItem.
        var originalBoreholes = context.Boreholes.Where(ob => result.Boreholes.Select(b => b.Id).Contains(ob.Id));
        Assert.AreEqual(result.Boreholes.Count(), await originalBoreholes.CountAsync());

        foreach (var borehole in originalBoreholes)
        {
            Assert.IsTrue(borehole.TopBedrockFreshMd.Value >= 10);
            Assert.IsTrue(borehole.TopBedrockFreshMd.Value <= 100);
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithTopBedrockWeatheredMdRangeReturnsMatchingBoreholes()
    {
        var filterRequest = new FilterRequest
        {
            TopBedrockWeatheredMdMin = 0.1,
            TopBedrockWeatheredMdMax = 1.5,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.IsTrue(result.TotalCount > 0);

        // Get original Boreholes since TopBedrockWeatheredMd is not present in result BoreholeListItem.
        var originalBoreholes = context.Boreholes.Where(ob => result.Boreholes.Select(b => b.Id).Contains(ob.Id));
        Assert.AreEqual(result.Boreholes.Count(), await originalBoreholes.CountAsync());

        foreach (var borehole in originalBoreholes)
        {
            if (borehole.TopBedrockWeatheredMd.HasValue)
            {
                Assert.IsTrue(borehole.TopBedrockWeatheredMd.Value >= 0.1);
                Assert.IsTrue(borehole.TopBedrockWeatheredMd.Value <= 1.5);
            }
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithTopBedrockIntersectedFilterReturnsMatchingBoreholes()
    {
        var filterRequest = new FilterRequest
        {
            TopBedrockIntersected = NullableBooleanFilterValue.True,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.IsTrue(result.TotalCount > 0);

        // Get original Boreholes since TopBedrockIntersected is not present in result BoreholeListItem.
        var originalBoreholes = context.Boreholes.Where(ob => result.Boreholes.Select(b => b.Id).Contains(ob.Id));
        Assert.AreEqual(result.Boreholes.Count(), await originalBoreholes.CountAsync());

        foreach (var borehole in originalBoreholes)
        {
            Assert.IsTrue(borehole.TopBedrockIntersected == true);
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithHasGroundwaterFilterReturnsMatchingBoreholes()
    {
        var filterRequest = new FilterRequest
        {
            HasGroundwater = NullableBooleanFilterValue.True,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.IsTrue(result.TotalCount > 0);

        // Get original Boreholes since HasGroundwater is not present in result BoreholeListItem.
        var originalBoreholes = context.Boreholes.Where(ob => result.Boreholes.Select(b => b.Id).Contains(ob.Id));
        Assert.AreEqual(result.Boreholes.Count(), await originalBoreholes.CountAsync());

        foreach (var borehole in originalBoreholes)
        {
            Assert.IsTrue(borehole.HasGroundwater == true);
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithHasGeometryFilterReturnsMatchingBoreholes()
    {
        var filterRequest = new FilterRequest
        {
            HasGeometry = BooleanFilterValue.True,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(100, result.TotalCount); // rich boreholes with boreholeGeometry

        // Verify that all returned boreholes have a boreholeGeometry
        var originalBoreholes = await context.Boreholes
            .Include(b => b.BoreholeGeometry)
            .Where(b => result.Boreholes.Select(rb => rb.Id).Contains(b.Id))
            .ToListAsync();

        foreach (var borehole in originalBoreholes)
        {
            Assert.IsNotNull(borehole.BoreholeGeometry);
            Assert.IsGreaterThan(0, borehole.BoreholeGeometry.Count());
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithHasGeometryFilterFalseReturnsMatchingBoreholes()
    {
        var expectedCount = await context.Boreholes
            .CountAsync(b => b.BoreholeGeometry == null || !b.BoreholeGeometry.Any());

        var filterRequest = new FilterRequest
        {
            HasGeometry = BooleanFilterValue.False,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(expectedCount, result.TotalCount);

        // Verify that no returned borehole has borehole geometry
        var originalBoreholes = await context.Boreholes
            .Include(b => b.BoreholeGeometry)
            .Where(b => result.Boreholes.Select(rb => rb.Id).Contains(b.Id))
            .ToListAsync();

        foreach (var borehole in originalBoreholes)
        {
            Assert.IsTrue(borehole.BoreholeGeometry == null || !borehole.BoreholeGeometry.Any());
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithHasPhotosFilterReturnsMatchingBoreholes()
    {
        var filterRequest = new FilterRequest
        {
            HasPhotos = BooleanFilterValue.True,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.IsTrue(result.TotalCount > 0);

        // Verify that boreholes have photos
        foreach (var borehole in result.Boreholes)
        {
            var hasPhotos = await context.Photos.AnyAsync(p => p.BoreholeId == borehole.Id);
            Assert.IsTrue(hasPhotos);
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithHasPhotosFilterFalseReturnsMatchingBoreholes()
    {
        var expectedCount = await context.Boreholes
            .CountAsync(b => !context.Photos.Any(p => p.BoreholeId == b.Id));

        var filterRequest = new FilterRequest
        {
            HasPhotos = BooleanFilterValue.False,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(expectedCount, result.TotalCount);

        // Verify that no returned borehole has photos
        foreach (var borehole in result.Boreholes)
        {
            var hasPhotos = await context.Photos.AnyAsync(p => p.BoreholeId == borehole.Id);
            Assert.IsFalse(hasPhotos);
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithHasDocumentsFilterReturnsMatchingBoreholes()
    {
        var filterRequest = new FilterRequest
        {
            HasDocuments = BooleanFilterValue.True,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.IsTrue(result.TotalCount > 0);

        // Verify that boreholes have documents
        foreach (var borehole in result.Boreholes)
        {
            var hasDocuments = await context.Documents.AnyAsync(d => d.BoreholeId == borehole.Id);
            Assert.IsTrue(hasDocuments);
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithHasDocumentsFilterFalseReturnsMatchingBoreholes()
    {
        var expectedCount = await context.Boreholes
            .CountAsync(b => !context.Documents.Any(d => d.BoreholeId == b.Id));

        var filterRequest = new FilterRequest
        {
            HasDocuments = BooleanFilterValue.False,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(expectedCount, result.TotalCount);

        // Verify that no returned borehole has documents
        foreach (var borehole in result.Boreholes)
        {
            var hasDocuments = await context.Documents.AnyAsync(d => d.BoreholeId == borehole.Id);
            Assert.IsFalse(hasDocuments);
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithMultipleFiltersReturnsMatchingBoreholes()
    {
        // Find a borehole that meets multiple criteria
        var existingBorehole = await context.Boreholes
            .Where(b => b.TotalDepth.HasValue && b.TotalDepth > 100 && b.TotalDepth < 500
                && b.TypeId.HasValue
                && b.NationalInterest == true
                && !string.IsNullOrEmpty(b.OriginalName))
            .FirstOrDefaultAsync();

        Assert.IsNotNull(existingBorehole);
        var filterRequest = new FilterRequest
        {
            TotalDepthMin = 100,
            TotalDepthMax = 500,
            TypeId = existingBorehole.TypeId.HasValue ? new List<int> { existingBorehole.TypeId.Value } : null,
            NationalInterest = NullableBooleanFilterValue.True,
            OrderBy = BoreholeOrderBy.TotalDepth,
            Direction = OrderDirection.Asc,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(1, result.TotalCount);

        // Verify all filters are applied
        foreach (var borehole in result.Boreholes)
        {
            Assert.IsTrue(borehole.TotalDepth.Value >= 100);
            Assert.IsTrue(borehole.TotalDepth.Value <= 500);
            Assert.AreEqual(existingBorehole.TypeId, borehole.TypeId);
            Assert.IsTrue(borehole.NationalInterest == true);
        }

        // Verify ordering
        var boreholesList = result.Boreholes.ToList();
        for (int i = 1; i < boreholesList.Count; i++)
        {
            var prev = boreholesList[i - 1].TotalDepth ?? 0;
            var current = boreholesList[i].TotalDepth ?? 0;
            Assert.IsTrue(prev <= current, "Results should be ordered by TotalDepth ascending");
        }

        // Verify the test borehole is in the results
        Assert.IsTrue(result.Boreholes.Any(b => b.Id == existingBorehole.Id), "The test borehole should be in the filtered results");
    }

    [TestMethod]
    public async Task FilterBoreholesAssertsAllBoreholeProperties()
    {
        // The GeoJSON holds every filtered borehole, not only the page, so the filter must match a single one.
        var originalBorehole = await context.Boreholes.SingleAsync(b => b.Id == 1_000_010);
        var filterRequest = new FilterRequest
        {
            OriginalName = originalBorehole.OriginalName,
            PageNumber = 1,
            PageSize = 1,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(1, result.TotalCount);
        Assert.AreEqual(1, result.Boreholes.Count());

        var filteredBorehole = result.Boreholes.First();

        // Assert all Borehole properties
        Assert.AreEqual(originalBorehole.Id, filteredBorehole.Id);
        Assert.AreEqual(originalBorehole.Created, filteredBorehole.Created);
        Assert.AreEqual(originalBorehole.Updated, filteredBorehole.Updated);
        Assert.AreEqual(originalBorehole.Locked, filteredBorehole.Locked);
        Assert.AreEqual(originalBorehole.WorkgroupId, filteredBorehole.WorkgroupId);
        Assert.AreEqual(originalBorehole.TypeId, filteredBorehole.TypeId);
        Assert.AreEqual(originalBorehole.LocationX, filteredBorehole.LocationX);
        Assert.AreEqual(originalBorehole.LocationY, filteredBorehole.LocationY);
        Assert.AreEqual(originalBorehole.ElevationZ, filteredBorehole.ElevationZ);
        Assert.AreEqual(originalBorehole.TotalDepth, filteredBorehole.TotalDepth);
        Assert.AreEqual(originalBorehole.RestrictionId, filteredBorehole.RestrictionId);
        Assert.AreEqual(originalBorehole.RestrictionUntil, filteredBorehole.RestrictionUntil);
        Assert.AreEqual(originalBorehole.NationalInterest, filteredBorehole.NationalInterest);
        Assert.AreEqual(originalBorehole.OriginalName, filteredBorehole.OriginalName);
        Assert.AreEqual(originalBorehole.Name, filteredBorehole.Name);
        Assert.AreEqual(originalBorehole.PurposeId, filteredBorehole.PurposeId);
        Assert.AreEqual(originalBorehole.StatusId, filteredBorehole.StatusId);
    }

    [TestMethod]
    public async Task FilterBoreholesWithUnsupportedOrderByValueFallsBackToDefaultOrdering()
    {
        var filterRequest = new FilterRequest
        {
            OrderBy = (BoreholeOrderBy)999,
            PageNumber = 1,
            PageSize = 10,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(10, result.Boreholes.Count());

        // Verify fallback to default ordering by Name ascending
        var boreholesList = result.Boreholes.ToList();
        for (int i = 1; i < boreholesList.Count; i++)
        {
            var prev = boreholesList[i - 1].Name ?? string.Empty;
            var current = boreholesList[i].Name ?? string.Empty;
            Assert.IsTrue(
                string.Compare(prev, current, StringComparison.OrdinalIgnoreCase) <= 0,
                $"Expected default ordering by Name ascending, but found '{prev}' > '{current}'");
        }
    }

    private async Task AddTwoBoreholesToWorkgroupWithId3()
    {
        var borehole1 = new Borehole
        {
            WorkgroupId = 3,
            OriginalName = "Test Borehole 1 - Restricted",
            Workflow = new Workflow { ReviewedTabs = new(), PublishedTabs = new() },
        };
        var borehole2 = new Borehole
        {
            WorkgroupId = 3,
            OriginalName = "Test Borehole 2 - Restricted",
            Workflow = new Workflow { ReviewedTabs = new(), PublishedTabs = new() },
        };

        await context.Boreholes.AddAsync(borehole1);
        await context.Boreholes.AddAsync(borehole2);
        await context.SaveChangesAsync();
    }

    [TestMethod]
    public async Task FilterBoreholesWithMultipleStatusIdsReturnsMatchingBoreholes()
    {
        // Find boreholes with different status IDs. Order deterministically so the
        // set of picked StatusIds is stable across runs.
        var statusIds = await context.Boreholes
            .Where(b => b.StatusId.HasValue)
            .Select(b => b.StatusId.Value)
            .Distinct()
            .OrderBy(id => id)
            .Take(2)
            .ToListAsync();

        var expectedCount = await context.Boreholes
            .CountAsync(b => b.StatusId.HasValue && statusIds.Contains(b.StatusId.Value));

        var filterRequest = new FilterRequest
        {
            StatusId = statusIds,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(expectedCount, result.TotalCount);
        foreach (var borehole in result.Boreholes)
        {
            Assert.IsTrue(borehole.StatusId.HasValue);
            Assert.IsTrue(statusIds.Contains(borehole.StatusId.Value));
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithMultipleTypeIdsReturnsMatchingBoreholes()
    {
        // Find boreholes with different type IDs. Order deterministically so the
        // set of picked TypeIds is stable across runs.
        var typeIds = await context.Boreholes
            .Where(b => b.TypeId.HasValue)
            .Select(b => b.TypeId.Value)
            .Distinct()
            .OrderBy(id => id)
            .Take(3)
            .ToListAsync();

        var expectedCount = await context.Boreholes
            .CountAsync(b => b.TypeId.HasValue && typeIds.Contains(b.TypeId.Value));

        var filterRequest = new FilterRequest
        {
            TypeId = typeIds,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(expectedCount, result.TotalCount);
        Assert.IsTrue(result.TotalCount > 0);

        foreach (var borehole in result.Boreholes)
        {
            Assert.IsTrue(borehole.TypeId.HasValue);
            Assert.IsTrue(typeIds.Contains(borehole.TypeId.Value));
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithMultiplePurposeIdsReturnsMatchingBoreholes()
    {
        // Find boreholes with different purpose IDs. Order deterministically so the
        // set of picked PurposeIds is stable across runs.
        var purposeIds = await context.Boreholes
            .Where(b => b.PurposeId.HasValue)
            .Select(b => b.PurposeId.Value)
            .Distinct()
            .OrderBy(id => id)
            .Take(2)
            .ToListAsync();

        var expectedCount = await context.Boreholes
            .CountAsync(b => b.PurposeId.HasValue && purposeIds.Contains(b.PurposeId.Value));

        var filterRequest = new FilterRequest
        {
            PurposeId = purposeIds,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(expectedCount, result.TotalCount);

        foreach (var borehole in result.Boreholes)
        {
            Assert.IsTrue(borehole.PurposeId.HasValue);
            Assert.IsTrue(purposeIds.Contains(borehole.PurposeId.Value));
        }
    }

    [TestMethod]
    public async Task FilterBoreholesWithMultipleWorkgroupIdsReturnsMatchingBoreholes()
    {
        // Add test boreholes to different workgroups
        var borehole1 = new Borehole
        {
            WorkgroupId = 3,
            OriginalName = "Test Borehole - Workgroup 3",
            Workflow = new Workflow { ReviewedTabs = new(), PublishedTabs = new() },
        };
        var borehole2 = new Borehole
        {
            WorkgroupId = 4,
            OriginalName = "Test Borehole - Workgroup 4",
            Workflow = new Workflow { ReviewedTabs = new(), PublishedTabs = new() },
        };
        var borehole3 = new Borehole
        {
            WorkgroupId = 5,
            OriginalName = "Test Borehole - Workgroup 5",
            Workflow = new Workflow { ReviewedTabs = new(), PublishedTabs = new() },
        };

        await context.Boreholes.AddRangeAsync(borehole1, borehole2, borehole3);
        await context.SaveChangesAsync();

        var workgroupIds = new List<int> { 3, 4 };

        var filterRequest = new FilterRequest
        {
            WorkgroupId = workgroupIds,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(2, result.TotalCount);

        foreach (var borehole in result.Boreholes)
        {
            Assert.IsTrue(borehole.WorkgroupId.HasValue);
            Assert.IsTrue(workgroupIds.Contains(borehole.WorkgroupId.Value));
        }

        // Verify that borehole from workgroup 5 is NOT in the results
        Assert.IsFalse(result.Boreholes.Any(b => b.Id == borehole3.Id));
    }

    [TestMethod]
    public async Task FilterBoreholesWithMultipleRestrictionIdsReturnsMatchingBoreholes()
    {
        // Find boreholes with different restriction IDs
        var restrictionIds = await context.Boreholes
            .Where(b => b.RestrictionId.HasValue)
            .Select(b => b.RestrictionId.Value)
            .Distinct()
            .OrderBy(id => id)
            .Take(2)
            .ToListAsync();

        var filterRequest = new FilterRequest
        {
            RestrictionId = restrictionIds,
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);
        Assert.AreEqual(25, result.TotalCount);

        foreach (var borehole in result.Boreholes)
        {
            Assert.IsTrue(borehole.RestrictionId.HasValue);
            Assert.IsTrue(restrictionIds.Contains(borehole.RestrictionId.Value));
        }
    }

    [TestMethod]
    public async Task FilterBoreholesRespectsWorkgroupPermissions()
    {
        // Add a new borehole with workgroup that editor doesn't have access to
        var newBorehole = new Borehole
        {
            Name = "Test Borehole - Workgroup 4",
            WorkgroupId = 4,
            Workflow = new Workflow { ReviewedTabs = new(), PublishedTabs = new() },
        };
        await context.Boreholes.AddAsync(newBorehole);
        await context.SaveChangesAsync();

        var filterRequest = new FilterRequest
        {
            Name = newBorehole.Name,
            PageNumber = 1,
            PageSize = 100,
        };

        // Admin can see the borehole
        var adminResult = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.IsNotNull(adminResult);
        Assert.IsNotNull(adminResult.Boreholes);
        Assert.AreEqual(1, adminResult.Boreholes.Count());
        Assert.AreEqual(newBorehole.Id, adminResult.Boreholes.First().Id);

        // Editor cannot see the borehole (not in their workgroups)
        var editorResult = await filterService.FilterBoreholesAsync(filterRequest, editorUser);

        Assert.IsNotNull(editorResult);
        Assert.IsNotNull(editorResult.Boreholes);
        Assert.AreEqual(0, editorResult.Boreholes.Count());
        Assert.AreEqual(0, editorResult.TotalCount);
    }

    [TestMethod]
    public async Task ReturnsAllBoreholesForFilterRequestWithoutParameters()
    {
        var result = await filterService.FilterBoreholesAsync(null, adminUser);

        // Verify result with default pagination
        Assert.AreEqual(100, result.Boreholes.Count());
        Assert.AreEqual(100, result.PageSize);
        Assert.AreEqual(1, result.PageNumber);
        Assert.AreEqual(100, result.TotalCount);
        Assert.AreEqual(100, result.SelectableBoreholeIds.Count());
    }

    [TestMethod]
    public async Task FilterBoreholesWithWorkflowStatusReturnsMatchingBoreholes()
    {
        var testBoreholes = new List<Borehole>();
        var statusCounts = new Dictionary<WorkflowStatus, int>
        {
            { WorkflowStatus.Draft, 100 }, // from seeddata
            { WorkflowStatus.InReview, 3 },
            { WorkflowStatus.Reviewed, 4 },
            { WorkflowStatus.Published, 2 },
        };

        foreach (var status in new[] { WorkflowStatus.InReview, WorkflowStatus.Reviewed, WorkflowStatus.Published })
        {
            for (int i = 1; i <= statusCounts[status]; i++)
            {
                testBoreholes.Add(new Borehole
                {
                    OriginalName = $"{status} Borehole {i}",
                    WorkgroupId = 1,
                    Workflow = new Workflow
                    {
                        Status = status,
                        ReviewedTabs = new(),
                        PublishedTabs = new(),
                    },
                });
            }
        }

        await context.Boreholes.AddRangeAsync(testBoreholes);
        await context.SaveChangesAsync();

        // Test filtering by each workflow status
        foreach (var status in Enum.GetValues<WorkflowStatus>())
        {
            var filterRequest = new FilterRequest
            {
                WorkflowStatus = new[] { status },
                PageNumber = 1,
                PageSize = 100,
            };

            var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

            Assert.IsNotNull(result);
            Assert.AreEqual(statusCounts[status], result.TotalCount, $"Expected {statusCounts[status]} boreholes with status {status}");

            // Verify that all returned boreholes have the correct status
            var originalBoreholes = await context.Boreholes
                .Include(b => b.Workflow)
                .Where(b => result.Boreholes.Select(rb => rb.Id).Contains(b.Id))
                .ToListAsync();

            foreach (var borehole in originalBoreholes)
            {
                Assert.IsNotNull(borehole.Workflow);
                Assert.AreEqual(status, borehole.Workflow.Status, $"Borehole {borehole.Id} should have status {status}");
            }
        }
    }

    private async Task<(int MatchingBoreholeId, int CrossRowBoreholeId, int TypeAId, int TypeBId)> SeedBoreholesWithIdentifiersAsync()
    {
        var typeIds = await context.Codelists
            .Where(c => c.Schema == "borehole_identifier")
            .OrderBy(c => c.Id)
            .Select(c => c.Id)
            .Take(2)
            .ToListAsync();
        Assert.IsTrue(typeIds.Count >= 2, "Test requires at least 2 borehole_identifier codelists in the test DB.");
        var typeA = typeIds[0];
        var typeB = typeIds[1];

        var matching = new Borehole
        {
            WorkgroupId = 1,
            OriginalName = "Borehole MATCH",
            Workflow = new Workflow { ReviewedTabs = new(), PublishedTabs = new() },
            BoreholeCodelists = new List<BoreholeCodelist>
            {
                new() { CodelistId = typeA, Value = "FOO_ABC_BAR" },
            },
        };

        // Cross-row: typeA on one row, "ABC" only on the typeB row.
        // Strict same-row semantics must reject this borehole when filtering by typeA + "ABC".
        var crossRow = new Borehole
        {
            WorkgroupId = 1,
            OriginalName = "Borehole CROSS",
            Workflow = new Workflow { ReviewedTabs = new(), PublishedTabs = new() },
            BoreholeCodelists = new List<BoreholeCodelist>
            {
                new() { CodelistId = typeA, Value = "NO_MATCH_HERE" },
                new() { CodelistId = typeB, Value = "OTHER_ABC_VALUE" },
            },
        };

        await context.Boreholes.AddAsync(matching);
        await context.Boreholes.AddAsync(crossRow);
        await context.SaveChangesAsync();

        return (matching.Id, crossRow.Id, typeA, typeB);
    }

    private async Task<int> GetFirstIdentifierTypeIdAsync() => await context.Codelists
        .Where(c => c.Schema == "borehole_identifier")
        .OrderBy(c => c.Id)
        .Select(c => c.Id)
        .FirstAsync();

    // Adds a borehole in the test canton whose name, original name, project name and ID code all hold the value.
    private Task AddTextFilterTestBoreholeAsync(string value, int identifierTypeId) =>
        AddTextFilterTestBoreholesAsync(identifierTypeId, (value, 1));

    // Adds the given number of test canton boreholes for each value, each holding the value in every text column and as ID code.
    private async Task AddTextFilterTestBoreholesAsync(int identifierTypeId, params (string Value, int Count)[] valuesWithCounts)
    {
        foreach (var (value, count) in valuesWithCounts)
        {
            context.Boreholes.AddRange(Enumerable.Range(0, count).Select(_ => new Borehole
            {
                WorkgroupId = 1,
                Canton = TextFilterTestCanton,
                Name = value,
                OriginalName = value,
                ProjectName = value,
                BoreholeCodelists = new List<BoreholeCodelist> { new() { CodelistId = identifierTypeId, Value = value } },
            }));
        }

        await context.SaveChangesAsync();
    }

    private static Borehole NewTextFilterTestBorehole(params (int TypeId, string Value)[] identifiers) => new()
    {
        WorkgroupId = 1,
        Canton = TextFilterTestCanton,
        BoreholeCodelists = identifiers.Select(i => new BoreholeCodelist { CodelistId = i.TypeId, Value = i.Value }).ToList(),
    };

    private static FilterRequest InTestCanton(FilterRequest request)
    {
        request.Canton = new[] { TextFilterTestCanton };
        return request;
    }

    private async Task<int> CountInTestCantonAsync(FilterRequest request) =>
        (await filterService.FilterBoreholesAsync(InTestCanton(request), adminUser)).TotalCount;

    [TestMethod]
    public async Task FilterBoreholesByIdentifierTypeReturnsBoreholesWithThatType()
    {
        var (matchingId, crossRowId, typeA, _) = await SeedBoreholesWithIdentifiersAsync();

        var filterRequest = new FilterRequest
        {
            IdentifierTypeId = new[] { typeA },
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);
        var ids = result.SelectableBoreholeIds.ToHashSet();

        Assert.IsTrue(ids.Contains(matchingId), "Borehole with typeA row must be returned.");
        Assert.IsTrue(ids.Contains(crossRowId), "Borehole that also has a typeA row must be returned.");
    }

    [TestMethod]
    public async Task FilterBoreholesByIdentifierValueReturnsBoreholesWithMatchingValue()
    {
        var (matchingId, crossRowId, _, _) = await SeedBoreholesWithIdentifiersAsync();

        var filterRequest = new FilterRequest
        {
            IdentifierValue = "abc",
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);
        var ids = result.SelectableBoreholeIds.ToHashSet();

        Assert.IsTrue(ids.Contains(matchingId), "FOO_ABC_BAR matches case-insensitively.");
        Assert.IsTrue(ids.Contains(crossRowId), "OTHER_ABC_VALUE matches case-insensitively.");
    }

    [TestMethod]
    public async Task FilterBoreholesByIdentifierTypeAndValueOnSameRowMatches()
    {
        var (matchingId, crossRowId, typeA, _) = await SeedBoreholesWithIdentifiersAsync();

        var filterRequest = new FilterRequest
        {
            IdentifierTypeId = new[] { typeA },
            IdentifierValue = "abc",
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);
        var ids = result.SelectableBoreholeIds.ToHashSet();

        Assert.IsTrue(ids.Contains(matchingId), "typeA + ABC on the same row must match.");
        Assert.IsFalse(ids.Contains(crossRowId), "Strict same-row semantics: borehole with typeA on one row and 'ABC' on a different row must NOT match.");
    }

    [TestMethod]
    public async Task GetFilterStatsWithoutFiltersReturnsPopulatedCountsForAdmin()
    {
        // Derive expected truth from the seed data so assertions stay valid across seed changes.
        var totalBoreholes = await context.Boreholes.CountAsync();
        var expectedHasLogsTrue = await context.Boreholes.CountAsync(b => context.LogRuns.Any(lr => lr.BoreholeId == b.Id));
        var expectedHasProfilesTrue = await context.Boreholes.CountAsync(b => context.Profiles.Any(bf => bf.BoreholeId == b.Id));
        var expectedHasGeometryTrue = await context.Boreholes.CountAsync(b => b.BoreholeGeometry != null && b.BoreholeGeometry.Any());

        var result = await filterService.GetFilterStatsAsync(null, adminUser);

        Assert.IsNotNull(result);

        // Boolean dimensions must partition the admin-visible set exactly.
        Assert.AreEqual(expectedHasGeometryTrue, result.HasGeometry.True);
        Assert.AreEqual(totalBoreholes, result.HasGeometry.True + result.HasGeometry.False);
        Assert.AreEqual(expectedHasLogsTrue, result.HasLogs.True);
        Assert.AreEqual(totalBoreholes, result.HasLogs.True + result.HasLogs.False);
        Assert.AreEqual(expectedHasProfilesTrue, result.HasProfiles.True);
        Assert.AreEqual(totalBoreholes, result.HasProfiles.True + result.HasProfiles.False);
        Assert.AreEqual(totalBoreholes, result.HasPhotos.True + result.HasPhotos.False);
        Assert.AreEqual(totalBoreholes, result.HasDocuments.True + result.HasDocuments.False);

        // Nullable boolean dimensions must partition the full set across true/false/null.
        Assert.AreEqual(totalBoreholes, result.NationalInterest.True + result.NationalInterest.False + result.NationalInterest.Null);
        Assert.AreEqual(totalBoreholes, result.CoreRepositoryStored.True + result.CoreRepositoryStored.False + result.CoreRepositoryStored.Null);
        Assert.AreEqual(totalBoreholes, result.TopBedrockIntersected.True + result.TopBedrockIntersected.False + result.TopBedrockIntersected.Null);
        Assert.AreEqual(totalBoreholes, result.HasGroundwater.True + result.HasGroundwater.False + result.HasGroundwater.Null);

        // Every borehole has a workgroup, so workgroup counts should sum to the total.
        Assert.AreEqual(totalBoreholes, result.WorkgroupId.Values.Sum());

        // Id-dimension dictionaries skip nulls, so sums can be <= total but the maps must be populated.
        Assert.IsTrue(result.StatusId.Count > 0);
        Assert.IsTrue(result.TypeId.Count > 0);
        Assert.IsTrue(result.PurposeId.Count > 0);
        Assert.IsTrue(result.RestrictionId.Count > 0);
    }

    [TestMethod]
    public async Task GetFilterStatsExcludesSelfDimensionWhenApplyingFilters()
    {
        // Filter-exclusion semantic: stats for dimension D must be computed with D's filter excluded.
        // Other dimensions must see the filtered set. Verify with HasLogs=True.
        var totalBoreholes = await context.Boreholes.CountAsync();
        var expectedHasLogsTrue = await context.Boreholes.CountAsync(b => context.LogRuns.Any(lr => lr.BoreholeId == b.Id));
        var expectedHasLogsFalse = totalBoreholes - expectedHasLogsTrue;

        var filterRequest = new FilterRequest
        {
            HasLogs = BooleanFilterValue.True,
        };

        var result = await filterService.GetFilterStatsAsync(filterRequest, adminUser);

        Assert.IsNotNull(result);

        // Self-dimension: HasLogs counts ignore the HasLogs filter → full baseline.
        Assert.AreEqual(expectedHasLogsTrue, result.HasLogs.True);
        Assert.AreEqual(expectedHasLogsFalse, result.HasLogs.False);

        // Other dimensions are counted WITH HasLogs=True applied → partitioned set of expectedHasLogsTrue.
        Assert.AreEqual(expectedHasLogsTrue, result.HasGeometry.True + result.HasGeometry.False);
        Assert.AreEqual(expectedHasLogsTrue, result.HasProfiles.True + result.HasProfiles.False);
        Assert.AreEqual(expectedHasLogsTrue, result.HasPhotos.True + result.HasPhotos.False);
        Assert.AreEqual(expectedHasLogsTrue, result.HasDocuments.True + result.HasDocuments.False);
        Assert.AreEqual(expectedHasLogsTrue, result.NationalInterest.True + result.NationalInterest.False + result.NationalInterest.Null);
        Assert.AreEqual(expectedHasLogsTrue, result.WorkgroupId.Values.Sum());
    }

    [TestMethod]
    public async Task GetFilterStatsReturnsDistinctBoreholeCountPerIdentifierType()
    {
        var (matchingId, crossRowId, typeA, typeB) = await SeedBoreholesWithIdentifiersAsync();

        // No filter → counts include every borehole that has at least one row of that type.
        var noFilter = await filterService.GetFilterStatsAsync(new FilterRequest(), adminUser);

        Assert.IsTrue(noFilter.IdentifierTypeId.ContainsKey(typeA), "Stats must contain typeA.");
        Assert.IsTrue(noFilter.IdentifierTypeId.ContainsKey(typeB), "Stats must contain typeB.");

        // With value="abc" only matching rows count.
        // - matchingId has a typeA row "FOO_ABC_BAR" → typeA gets +1, typeB gets 0 from this borehole.
        // - crossRowId has a typeB row "OTHER_ABC_VALUE" matching "abc" → typeB gets +1; its typeA
        //   row "NO_MATCH_HERE" does NOT match, so typeA does NOT get a +1 from this borehole.
        var withValue = await filterService.GetFilterStatsAsync(
            new FilterRequest { IdentifierValue = "abc" },
            adminUser);

        var typeABaseline = noFilter.IdentifierTypeId[typeA];
        var typeBBaseline = noFilter.IdentifierTypeId[typeB];

        // typeA count drops by exactly the boreholes whose typeA row(s) don't match "abc".
        // We can't assert the absolute number against seed data, but we can assert the relationship:
        Assert.IsTrue(
            withValue.IdentifierTypeId.GetValueOrDefault(typeA) <= typeABaseline,
            "typeA count with value filter must be ≤ baseline.");
        Assert.IsTrue(
            withValue.IdentifierTypeId.GetValueOrDefault(typeB) <= typeBBaseline,
            "typeB count with value filter must be ≤ baseline.");

        // Specific assertions for the boreholes we explicitly seeded.
        // After value="abc": matchingId contributes +1 to typeA; crossRowId contributes +1 to typeB.
        // So filtering for typeA + value="abc" should match exactly matchingId.
        var combined = await filterService.FilterBoreholesAsync(
            new FilterRequest { IdentifierTypeId = new[] { typeA }, IdentifierValue = "abc", PageNumber = 1, PageSize = 100 },
            adminUser);
        Assert.IsTrue(combined.SelectableBoreholeIds.Contains(matchingId));
        Assert.IsFalse(combined.SelectableBoreholeIds.Contains(crossRowId));
    }

    [TestMethod]
    public async Task GetFilterStatsExcludesIdentifierTypeFromItsOwnDimension()
    {
        var (_, _, typeA, typeB) = await SeedBoreholesWithIdentifiersAsync();

        // When the user is already filtering by typeA, the per-type counts must STILL show typeB
        // — because the convention is "null only this dimension" so the user can switch to it.
        var stats = await filterService.GetFilterStatsAsync(
            new FilterRequest { IdentifierTypeId = new[] { typeA } },
            adminUser);

        Assert.IsTrue(
            stats.IdentifierTypeId.ContainsKey(typeB),
            "Per-type stats must show non-selected types (self-dimension excluded from filtering).");
    }

    [TestMethod]
    public async Task GetSuggestionsReturnsEmptyWhenNoMatch()
    {
        var suggestions = await filterService.GetSuggestionsAsync(
            BoreholeSuggestionField.OriginalName,
            query: "ZZNoMatchXYZABC",
            limit: 10,
            filterRequest: null,
            adminUser);

        Assert.IsFalse(suggestions.Any(), "Expected no suggestions for a prefix that matches nothing.");
    }

    [TestMethod]
    public async Task GetSuggestionsGroupsByValueAndOrdersByCountThenValue()
    {
        // Seed: 2 boreholes named "ZZAlpha-1", 1 named "ZZAlpha-2", 1 named "ZZBeta-1"
        context.Boreholes.AddRange(
            new Borehole { WorkgroupId = 1, OriginalName = "ZZAlpha-1" },
            new Borehole { WorkgroupId = 1, OriginalName = "ZZAlpha-1" },
            new Borehole { WorkgroupId = 1, OriginalName = "ZZAlpha-2" },
            new Borehole { WorkgroupId = 1, OriginalName = "ZZBeta-1" });
        await context.SaveChangesAsync();

        var suggestions = (await filterService.GetSuggestionsAsync(
            BoreholeSuggestionField.OriginalName,
            query: "zzalph",
            limit: 10,
            filterRequest: null,
            adminUser)).ToList();

        Assert.AreEqual(2, suggestions.Count, "Expected exactly 2 suggestion entries matching 'ZZAlpha-*'.");
        Assert.AreEqual("ZZAlpha-1", suggestions[0].Value, "ZZAlpha-1 should be first (higher count).");
        Assert.AreEqual(2, suggestions[0].Count, "ZZAlpha-1 should have count 2.");
        Assert.AreEqual("ZZAlpha-2", suggestions[1].Value, "ZZAlpha-2 should be second (lower count).");
        Assert.AreEqual(1, suggestions[1].Count, "ZZAlpha-2 should have count 1.");
    }

    [TestMethod]
    public async Task GetSuggestionsRespectsLimit()
    {
        for (int i = 0; i < 5; i++)
        {
            context.Boreholes.Add(new Borehole { WorkgroupId = 1, OriginalName = $"LIMITTEST_{i}" });
        }

        await context.SaveChangesAsync();

        var suggestions = (await filterService.GetSuggestionsAsync(
            BoreholeSuggestionField.OriginalName,
            query: "LIMITTEST_",
            limit: 3,
            filterRequest: null,
            adminUser)).ToList();

        Assert.AreEqual(3, suggestions.Count, "Expected exactly 3 results when limit is 3.");
    }

    [TestMethod]
    public async Task GetSuggestionsForProjectNameReturnsMatchingValues()
    {
        context.Boreholes.Add(new Borehole { WorkgroupId = 1, ProjectName = "ProjXYZ" });
        await context.SaveChangesAsync();

        var suggestions = (await filterService.GetSuggestionsAsync(
            BoreholeSuggestionField.ProjectName,
            query: "projx",
            limit: 10,
            filterRequest: null,
            adminUser)).ToList();

        Assert.IsTrue(suggestions.Any(s => s.Value == "ProjXYZ"), "Expected 'ProjXYZ' in suggestions for prefix 'projx'.");
    }

    [TestMethod]
    public async Task GetSuggestionsHidesBoreholesOutsideEditorWorkgroups()
    {
        // editorUser is not a member of workgroup 3 (see test data setup).
        await AddTwoBoreholesToWorkgroupWithId3();
        context.Boreholes.Add(new Borehole { WorkgroupId = 3, OriginalName = "SECRETVAL_xyz" });
        await context.SaveChangesAsync();

        var suggestions = (await filterService.GetSuggestionsAsync(
            BoreholeSuggestionField.OriginalName,
            query: "secretval",
            limit: 10,
            filterRequest: null,
            editorUser)).ToList();

        Assert.IsFalse(
            suggestions.Any(s => s.Value == "SECRETVAL_xyz"),
            "Editor must not see suggestions from workgroups they don't belong to.");
    }

    [TestMethod]
    public async Task GetSuggestionsRestrictsToBoreholesMatchingFilterRequest()
    {
        // Two values share the prefix but live in different workgroups.
        // A workgroup filter must restrict the suggestion set.
        context.Boreholes.AddRange(
            new Borehole { WorkgroupId = 1, OriginalName = "FILTERTEST_alpha" },
            new Borehole { WorkgroupId = 1, OriginalName = "FILTERTEST_alpha" },
            new Borehole { WorkgroupId = 4, OriginalName = "FILTERTEST_beta" });
        await context.SaveChangesAsync();

        var unfiltered = (await filterService.GetSuggestionsAsync(
            BoreholeSuggestionField.OriginalName,
            query: "FILTERTEST_",
            limit: 10,
            filterRequest: null,
            adminUser)).ToList();

        Assert.AreEqual(2, unfiltered.Count, "Without a filter both seeded values must appear.");

        var filtered = (await filterService.GetSuggestionsAsync(
            BoreholeSuggestionField.OriginalName,
            query: "FILTERTEST_",
            limit: 10,
            new FilterRequest { WorkgroupId = new List<int> { 1 } },
            adminUser)).ToList();

        Assert.AreEqual(1, filtered.Count, "Workgroup filter must drop suggestions from non-matching workgroups.");
        Assert.AreEqual("FILTERTEST_alpha", filtered[0].Value);
        Assert.AreEqual(2, filtered[0].Count, "Counts must reflect the filtered borehole set.");
    }

    [TestMethod]
    public async Task GetSuggestionsExcludesSameFieldFilterSoTypedQueryCanRefineIt()
    {
        // When the user is typing in OriginalName, a previously committed OriginalName filter
        // must NOT constrain the suggestion list — otherwise refining the value would only
        // surface results matching the old committed text.
        context.Boreholes.AddRange(
            new Borehole { WorkgroupId = 1, OriginalName = "EXCL_alpha" },
            new Borehole { WorkgroupId = 1, OriginalName = "EXCL_beta" });
        await context.SaveChangesAsync();

        var filtered = (await filterService.GetSuggestionsAsync(
            BoreholeSuggestionField.OriginalName,
            query: "EXCL_",
            limit: 10,
            new FilterRequest { OriginalName = "alpha" },
            adminUser)).ToList();

        Assert.AreEqual(2, filtered.Count, "Self-field text filter must be excluded so the typed prefix can refine the field.");
        CollectionAssert.AreEquivalent(
            new[] { "EXCL_alpha", "EXCL_beta" },
            filtered.Select(s => s.Value).ToArray());
    }

    [TestMethod]
    public async Task GetSuggestionsRanksExactThenWordBoundaryThenStartsWithThenContains()
    {
        var identifierTypeId = await GetFirstIdentifierTypeIdAsync();
        await AddTextFilterTestBoreholesAsync(identifierTypeId, ("B1", 1), ("KB B1", 2), ("B1/2", 1), ("B12", 3), ("GB12", 1));

        var suggestions = await filterService.GetSuggestionsAsync(
            BoreholeSuggestionField.Name, "B1", 10, InTestCanton(new FilterRequest()), adminUser);

        // B12 holds more boreholes than B1/2 but ranks lower, because it only starts with the typed text.
        // The count of B1 overlaps: it includes KB B1 and B1/2, which picking B1 returns too.
        CollectionAssert.AreEqual(
            new[] { "B1 (4)", "KB B1 (2)", "B1/2 (1)", "B12 (3)", "GB12 (1)" },
            suggestions.Select(s => $"{s.Value} ({s.Count})").ToArray());
    }

    [TestMethod]
    public async Task GetSuggestionsListsValuesEqualWithoutSeparatorsLast()
    {
        var identifierTypeId = await GetFirstIdentifierTypeIdAsync();
        await AddTextFilterTestBoreholesAsync(identifierTypeId, ("KB 12", 1), ("KB12", 2), ("KB-12", 1));

        var suggestions = await filterService.GetSuggestionsAsync(
            BoreholeSuggestionField.Name, "KB 12", 10, InTestCanton(new FilterRequest()), adminUser);

        CollectionAssert.AreEqual(
            new[] { "KB 12 (1)", "KB12 (2)", "KB-12 (1)" },
            suggestions.Select(s => $"{s.Value} ({s.Count})").ToArray());
    }

    [TestMethod]
    public async Task GetSuggestionsRemovesEverySeparatorBeforeComparing()
    {
        var identifierTypeId = await GetFirstIdentifierTypeIdAsync();
        await AddTextFilterTestBoreholesAsync(identifierTypeId, ("A-1-2", 1));

        var suggestions = await filterService.GetSuggestionsAsync(
            BoreholeSuggestionField.Name, "A12", 10, InTestCanton(new FilterRequest()), adminUser);

        // Removing only the first separator would leave "A1-2", which does not equal the typed text.
        CollectionAssert.AreEqual(new[] { "A-1-2 (1)" }, suggestions.Select(s => $"{s.Value} ({s.Count})").ToArray());
    }

    [TestMethod]
    public async Task GetSuggestionsForIdentifierValueMergesTypesAndRespectsSelectedTypes()
    {
        var typeIds = await context.Codelists
            .Where(c => c.Schema == "borehole_identifier")
            .OrderBy(c => c.Id)
            .Select(c => c.Id)
            .Take(2)
            .ToListAsync();
        var (typeA, typeB) = (typeIds[0], typeIds[1]);
        context.Boreholes.AddRange(
            NewTextFilterTestBorehole((typeA, "ID-7")),
            NewTextFilterTestBorehole((typeB, "ID-7")),
            NewTextFilterTestBorehole((typeA, "ID-7"), (typeB, "ID-7")),
            NewTextFilterTestBorehole((typeB, LongerIdCode)));
        await context.SaveChangesAsync();

        var anyType = await filterService.GetSuggestionsAsync(
            BoreholeSuggestionField.IdentifierValue, "ID-7", 10, InTestCanton(new FilterRequest()), adminUser);
        var typeAOnly = await filterService.GetSuggestionsAsync(
            BoreholeSuggestionField.IdentifierValue, "ID-7", 10, InTestCanton(new FilterRequest { IdentifierTypeId = new[] { typeA } }), adminUser);

        // One suggestion per value across types, counting boreholes, not identifier rows.
        CollectionAssert.AreEqual(new[] { "ID-7 (3)", "ID-77 (1)" }, anyType.Select(s => $"{s.Value} ({s.Count})").ToArray());
        CollectionAssert.AreEqual(new[] { "ID-7 (2)" }, typeAOnly.Select(s => $"{s.Value} ({s.Count})").ToArray());
    }

    [TestMethod]
    public async Task GetSuggestionsForIdentifierValueIgnoresTheIdentifierValueFilter()
    {
        var identifierTypeId = await GetFirstIdentifierTypeIdAsync();
        await AddTextFilterTestBoreholesAsync(identifierTypeId, ("ID-7", 1), (LongerIdCode, 1));

        var suggestions = await filterService.GetSuggestionsAsync(
            BoreholeSuggestionField.IdentifierValue, "ID-7", 10, InTestCanton(new FilterRequest { IdentifierValue = LongerIdCode }), adminUser);

        CollectionAssert.AreEqual(new[] { "ID-7", LongerIdCode }, suggestions.Select(s => s.Value).ToArray());
    }

    [TestMethod]
    public async Task FilterBoreholesByCantonReturnsOnlyMatchingBoreholes()
    {
        await AddBoreholesWithCantons("Bern", "Vaud", null);
        var filterRequest = new FilterRequest
        {
            Canton = new[] { "Bern" },
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.AreEqual(1, result.Boreholes.Count());
        var firstBorehole = await context.Boreholes.SingleAsync(b => b.Id == result.Boreholes.First().Id);
        Assert.AreEqual("Bern", firstBorehole.Canton);
    }

    [TestMethod]
    public async Task FilterBoreholesByMultipleCantonsReturnsUnion()
    {
        await AddBoreholesWithCantons("Bern", "Vaud", "Zurich");
        var filterRequest = new FilterRequest
        {
            Canton = new[] { "Bern", "Vaud" },
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.AreEqual(2, result.TotalCount);
        var completeBoreholes = context.Boreholes.Where(b => result.Boreholes.Select(rb => rb.Id).Contains(b.Id));
        Assert.IsTrue(await completeBoreholes.AnyAsync(b => b.Canton == "Bern"), "Results must include boreholes from Bern.");
        Assert.IsTrue(await completeBoreholes.AnyAsync(b => b.Canton == "Vaud"), "Results must include boreholes from Vaud.");
    }

    [TestMethod]
    public async Task FilterBoreholesByMunicipalityReturnsOnlyMatchingBoreholes()
    {
        await AddBoreholesWithMunicipalities("Aarau", "Lausanne", null);
        var filterRequest = new FilterRequest
        {
            Municipality = new[] { "Aarau" },
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.AreEqual(1, result.Boreholes.Count());
    }

    private async Task AddBoreholesWithCantons(params string?[] cantons)
    {
        foreach (var canton in cantons)
        {
            var borehole = new Borehole
            {
                WorkgroupId = 1,
                Name = $"BH-{Guid.NewGuid():N}",
                Canton = canton,
            };
            context.Boreholes.Add(borehole);
        }

        await context.SaveChangesAsync().ConfigureAwait(false);
    }

    private async Task AddBoreholesWithMunicipalities(params string?[] municipalities)
    {
        foreach (var municipality in municipalities)
        {
            var borehole = new Borehole
            {
                WorkgroupId = 1,
                Name = $"BH-{Guid.NewGuid():N}",
                Municipality = municipality,
            };
            context.Boreholes.Add(borehole);
        }

        await context.SaveChangesAsync().ConfigureAwait(false);
    }

    [TestMethod]
    public async Task FilterBoreholesByLogToolTypeReturnsBoreholesWithMatchingLogFiles()
    {
        var baseResult = await filterService.FilterBoreholesAsync(
            new FilterRequest { LogToolTypeId = new[] { 100003032 }, PageNumber = 1, PageSize = 100 },
            adminUser);
        var baseCount = baseResult.TotalCount;

        var addedBorehole = await AddBoreholeWithLogToolType(toolTypeCodelistId: 100003032);
        var boreholeWithoutLogs = await AddBoreholeWithoutLogs();

        var filterRequest = new FilterRequest
        {
            LogToolTypeId = new[] { 100003032 },
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.AreEqual(baseCount + 1, result.TotalCount);
        Assert.IsTrue(result.Boreholes.Any(b => b.Id == addedBorehole.Id), "Newly added borehole with matching tool type must appear in results.");
        Assert.IsFalse(result.Boreholes.Any(b => b.Id == boreholeWithoutLogs.Id), "Borehole without logs must not appear in results.");
    }

    [TestMethod]
    public async Task FilterBoreholesByLogToolTypeDoesNotDoubleCount()
    {
        var baseResult = await filterService.FilterBoreholesAsync(
            new FilterRequest { LogToolTypeId = new[] { 100003032 }, PageNumber = 1, PageSize = 100 },
            adminUser);
        var baseCount = baseResult.TotalCount;

        await AddBoreholeWithMultipleLogFilesSameToolType(toolTypeCodelistId: 100003032);

        var filterRequest = new FilterRequest
        {
            LogToolTypeId = new[] { 100003032 },
            PageNumber = 1,
            PageSize = 100,
        };

        var result = await filterService.FilterBoreholesAsync(filterRequest, adminUser);

        Assert.AreEqual(baseCount + 1, result.TotalCount);
    }

    [TestMethod]
    public async Task GetFilterStatsReturnsCantonAndCityCounts()
    {
        await AddBoreholesWithCantons("Bern", "Bern", "Vaud");
        await AddBoreholesWithMunicipalities("Lausanne", "Lausanne");

        var stats = await filterService.GetFilterStatsAsync(new FilterRequest(), adminUser);

        Assert.IsTrue(stats.Canton.ContainsKey("Bern"));
        Assert.IsTrue(stats.Canton["Bern"] >= 2);
        Assert.IsTrue(stats.Canton["Vaud"] >= 1);
        Assert.IsTrue(stats.Municipality.ContainsKey("Lausanne"));
        Assert.IsTrue(stats.Municipality["Lausanne"] >= 2);
    }

    [TestMethod]
    public async Task GetFilterStatsExcludesActiveCantonFromOwnCounts()
    {
        await AddBoreholesWithCantons("Bern", "Vaud");

        // When canton=Bern is the active filter, the canton counts should reflect
        // the universe of boreholes WITHOUT the canton filter applied — so Vaud is still counted.
        var filterRequest = new FilterRequest { Canton = new[] { "Bern" } };
        var stats = await filterService.GetFilterStatsAsync(filterRequest, adminUser);

        Assert.IsTrue(stats.Canton.ContainsKey("Bern"));
        Assert.IsTrue(stats.Canton.ContainsKey("Vaud"));
    }

    [TestMethod]
    public async Task GetFilterStatsReturnsLogToolTypeCounts()
    {
        var baselineStats = await filterService.GetFilterStatsAsync(new FilterRequest(), adminUser);
        var baselineCount = baselineStats.LogToolTypeId.TryGetValue(100003032, out var c) ? c : 0;

        await AddBoreholeWithLogToolType(toolTypeCodelistId: 100003032);
        await AddBoreholeWithLogToolType(toolTypeCodelistId: 100003032);

        var stats = await filterService.GetFilterStatsAsync(new FilterRequest(), adminUser);

        Assert.AreEqual(baselineCount + 2, stats.LogToolTypeId[100003032]);
    }

    private async Task<Borehole> AddBoreholeWithLogToolType(int toolTypeCodelistId)
    {
        var borehole = new Borehole
        {
            WorkgroupId = 1,
            Name = $"BH-{Guid.NewGuid():N}",
        };
        context.Boreholes.Add(borehole);
        await context.SaveChangesAsync().ConfigureAwait(false);

        var logRun = new LogRun
        {
            BoreholeId = borehole.Id,
            RunNumber = "1",
            FromDepth = 0,
            ToDepth = 100,
        };
        context.LogRuns.Add(logRun);
        await context.SaveChangesAsync().ConfigureAwait(false);

        var logFile = new LogFile
        {
            LogRunId = logRun.Id,
            Name = $"file-{Guid.NewGuid():N}.dlis",
            NameUuid = Guid.NewGuid().ToString(),
            Public = true,
            LogFileToolTypeCodes = new List<LogFileToolTypeCodes>
            {
                new() { CodelistId = toolTypeCodelistId },
            },
        };
        context.LogFiles.Add(logFile);
        await context.SaveChangesAsync().ConfigureAwait(false);

        return borehole;
    }

    private async Task<Borehole> AddBoreholeWithoutLogs()
    {
        var borehole = new Borehole
        {
            WorkgroupId = 1,
            Name = $"BH-{Guid.NewGuid():N}",
        };
        context.Boreholes.Add(borehole);
        await context.SaveChangesAsync().ConfigureAwait(false);
        return borehole;
    }

    private async Task<Borehole> AddBoreholeWithMultipleLogFilesSameToolType(int toolTypeCodelistId)
    {
        var borehole = new Borehole
        {
            WorkgroupId = 1,
            Name = $"BH-{Guid.NewGuid():N}",
        };
        context.Boreholes.Add(borehole);
        await context.SaveChangesAsync().ConfigureAwait(false);

        var logRun = new LogRun
        {
            BoreholeId = borehole.Id,
            RunNumber = "1",
            FromDepth = 0,
            ToDepth = 100,
        };
        context.LogRuns.Add(logRun);
        await context.SaveChangesAsync().ConfigureAwait(false);

        for (int i = 0; i < 2; i++)
        {
            context.LogFiles.Add(new LogFile
            {
                LogRunId = logRun.Id,
                Name = $"file-{Guid.NewGuid():N}.dlis",
                NameUuid = Guid.NewGuid().ToString(),
                Public = true,
                LogFileToolTypeCodes = new List<LogFileToolTypeCodes>
                {
                    new() { CodelistId = toolTypeCodelistId },
                },
            });
        }

        await context.SaveChangesAsync().ConfigureAwait(false);

        return borehole;
    }

    private async Task<List<int>> GetSourceTypeIdsAsync() =>
        await context.Codelists
            .Where(c => c.Schema == BoreholeSchemas.SourceTypeSchema)
            .OrderBy(c => c.Order)
            .Select(c => c.Id)
            .ToListAsync();

    private Borehole NewBoreholeWithSourceTypes(string originalName, bool? coreRepositoryStored, params int[] sourceTypeIds)
    {
        var borehole = new Borehole { OriginalName = originalName, WorkgroupId = 1, CoreRepositoryStored = coreRepositoryStored };
        borehole.SyncSourceTypeCodes(sourceTypeIds);
        context.Boreholes.Add(borehole);
        return borehole;
    }

    [TestMethod]
    [DataRow(NullableBooleanFilterValue.True)]
    [DataRow(NullableBooleanFilterValue.False)]
    [DataRow(NullableBooleanFilterValue.Null)]
    public async Task FilterBoreholesByCoreRepositoryStored(NullableBooleanFilterValue value)
    {
        var storedTrue = NewBoreholeWithSourceTypes("CORESTORE_FILTER_TRUE", true);
        var storedFalse = NewBoreholeWithSourceTypes("CORESTORE_FILTER_FALSE", false);
        var storedNull = NewBoreholeWithSourceTypes("CORESTORE_FILTER_NULL", null);
        await context.SaveChangesAsync();

        bool? expectedValue = value switch
        {
            NullableBooleanFilterValue.True => true,
            NullableBooleanFilterValue.False => false,
            _ => null,
        };
        var expectedId = value switch
        {
            NullableBooleanFilterValue.True => storedTrue.Id,
            NullableBooleanFilterValue.False => storedFalse.Id,
            _ => storedNull.Id,
        };

        var narrowed = await filterService.FilterBoreholesAsync(
            new FilterRequest { CoreRepositoryStored = value, OriginalName = "CORESTORE_FILTER_", PageSize = 100 }, adminUser);
        CollectionAssert.AreEqual(new[] { expectedId }, narrowed.Boreholes.Select(b => b.Id).ToArray());

        var all = await filterService.FilterBoreholesAsync(new FilterRequest { CoreRepositoryStored = value }, adminUser);
        Assert.AreEqual(await context.Boreholes.CountAsync(b => b.CoreRepositoryStored == expectedValue), all.TotalCount);
    }

    [TestMethod]
    public async Task FilterBoreholesBySourceTypeMatchesAnyOfTheSelectedTypes()
    {
        var ids = await GetSourceTypeIdsAsync();
        NewBoreholeWithSourceTypes("SOURCETYPE_FILTER_A", false, ids[0]);
        var bothAAndB = NewBoreholeWithSourceTypes("SOURCETYPE_FILTER_AB", false, ids[0], ids[1]);
        var onlyC = NewBoreholeWithSourceTypes("SOURCETYPE_FILTER_C", false, ids[2]);
        NewBoreholeWithSourceTypes("SOURCETYPE_FILTER_NONE", false);
        await context.SaveChangesAsync();

        var result = await filterService.FilterBoreholesAsync(
            new FilterRequest { SourceTypeId = new[] { ids[1], ids[2] }, OriginalName = "SOURCETYPE_FILTER_", PageSize = 100 }, adminUser);

        CollectionAssert.AreEquivalent(new[] { bothAAndB.Id, onlyC.Id }, result.Boreholes.Select(b => b.Id).ToArray());
    }

    [TestMethod]
    public async Task GetFilterStatsCountsCoreRepositoryStoredAndDistinctBoreholesPerSourceType()
    {
        var ids = await GetSourceTypeIdsAsync();
        NewBoreholeWithSourceTypes("SOURCETYPE_STATS_AB", null, ids[0], ids[1]);
        NewBoreholeWithSourceTypes("SOURCETYPE_STATS_A", true, ids[0]);
        await context.SaveChangesAsync();

        var result = await filterService.GetFilterStatsAsync(new FilterRequest { OriginalName = "SOURCETYPE_STATS_" }, adminUser);

        Assert.AreEqual(2, result.SourceTypeId[ids[0]]);
        Assert.AreEqual(1, result.SourceTypeId[ids[1]]);
        Assert.IsFalse(result.SourceTypeId.ContainsKey(ids[2]));
        Assert.AreEqual(1, result.CoreRepositoryStored.True);
        Assert.AreEqual(0, result.CoreRepositoryStored.False);
        Assert.AreEqual(1, result.CoreRepositoryStored.Null);

        // Self-exclusion: the source type filter does not narrow its own counts, but narrows the others.
        var filtered = await filterService.GetFilterStatsAsync(
            new FilterRequest { OriginalName = "SOURCETYPE_STATS_", SourceTypeId = new[] { ids[1] } }, adminUser);
        Assert.AreEqual(2, filtered.SourceTypeId[ids[0]]);
        Assert.AreEqual(0, filtered.CoreRepositoryStored.True);
        Assert.AreEqual(1, filtered.CoreRepositoryStored.Null);
    }

    [TestMethod]
    public async Task PagesDoNotSkipOrRepeatBoreholesWithEqualSortKeys()
    {
        var boreholes = Enumerable.Range(0, 5)
            .Select(_ => new Borehole { OriginalName = "SAME_SORT_KEY", Name = "SAME_SORT_KEY", WorkgroupId = 1 })
            .ToList();
        context.Boreholes.AddRange(boreholes);
        await context.SaveChangesAsync();

        var seen = new List<int>();
        for (var page = 1; page <= 3; page++)
        {
            var result = await filterService.FilterBoreholesAsync(
                new FilterRequest { OriginalName = "SAME_SORT_KEY", OrderBy = BoreholeOrderBy.Name, Direction = OrderDirection.Desc, PageNumber = page, PageSize = 2 },
                adminUser);
            seen.AddRange(result.Boreholes.Select(b => b.Id));
        }

        CollectionAssert.AreEqual(boreholes.Select(b => b.Id).OrderByDescending(id => id).ToArray(), seen.ToArray());
    }

    [TestMethod]
    public async Task GetMapFeaturesWithoutCriteriaReturnsAllBoreholesWithCoordinatesForAdmin()
    {
        var result = await filterService.GetMapFeaturesAsync(null, adminUser);

        var expectedCount = await context.Boreholes
            .AsNoTracking()
            .CountAsync(b => b.LocationX != null && b.LocationY != null);
        Assert.AreEqual(expectedCount, result.Count);
        var firstFeature = result.OrderBy(f => f.Attributes["id"]).First();
        var firstBorehole = await context.Boreholes
            .AsNoTracking()
            .Include(b => b.Workflow)
            .SingleAsync(b => b.Id == 1000000);
        CollectionAssert.AreEquivalent(
            new[] { "id", "type", "name", "restriction", "purpose", "totalDepth", HasProfilesAttribute, HasDocumentsAttribute, HasPhotosAttribute, "workflowStatus", "hasRequestedChanges" },
            firstFeature.Attributes.GetNames());
        Assert.AreEqual(1000000, firstFeature.Attributes["id"]);
        Assert.AreEqual(null, firstFeature.Attributes["type"]);
        Assert.AreEqual("Luther Littel", firstFeature.Attributes["name"]);
        Assert.AreEqual(null, firstFeature.Attributes["restriction"]);
        Assert.AreEqual(firstBorehole.PurposeId, firstFeature.Attributes["purpose"]);
        Assert.AreEqual(firstBorehole.TotalDepth, firstFeature.Attributes["totalDepth"]);
        Assert.AreEqual(firstBorehole.Workflow?.Status.ToString(), firstFeature.Attributes["workflowStatus"]);
        Assert.AreEqual(firstBorehole.Workflow?.HasRequestedChanges, firstFeature.Attributes["hasRequestedChanges"]);
    }

    [TestMethod]
    public async Task GetMapFeaturesReturnsOnlyWorkgroupBoreholesForEditor()
    {
        var hiddenBorehole = new Borehole
        {
            WorkgroupId = 3,
            OriginalName = "Hidden map borehole",
            LocationX = 2_600_000,
            LocationY = 1_200_000,
            Workflow = new Workflow { ReviewedTabs = new(), PublishedTabs = new() },
        };
        await context.Boreholes.AddAsync(hiddenBorehole);
        await context.SaveChangesAsync();

        var editorIds = (await filterService.GetMapFeaturesAsync(new BoreholeFilterCriteria(), editorUser))
            .Select(f => (int)f.Attributes["id"])
            .ToList();
        var adminIds = (await filterService.GetMapFeaturesAsync(new BoreholeFilterCriteria(), adminUser))
            .Select(f => (int)f.Attributes["id"])
            .ToList();

        var allowedWorkgroupIds = editorUser.WorkgroupRoles.Select(w => w.WorkgroupId).ToList();
        var expectedEditorIds = await context.Boreholes
            .AsNoTracking()
            .Where(b => b.WorkgroupId.HasValue && allowedWorkgroupIds.Contains(b.WorkgroupId.Value))
            .Where(b => b.LocationX != null && b.LocationY != null)
            .Select(b => b.Id)
            .ToListAsync();
        CollectionAssert.AreEquivalent(expectedEditorIds, editorIds);
        CollectionAssert.DoesNotContain(editorIds, hiddenBorehole.Id);
        CollectionAssert.Contains(adminIds, hiddenBorehole.Id);
    }

    [TestMethod]
    public async Task GetMapFeaturesWithCriteriaReturnsOnlyMatchingBoreholes()
    {
        var criteria = new BoreholeFilterCriteria { TotalDepthMin = 100, TotalDepthMax = 500 };

        var result = await filterService.GetMapFeaturesAsync(criteria, adminUser);

        var expectedIds = await context.Boreholes
            .AsNoTracking()
            .Where(b => b.TotalDepth >= 100 && b.TotalDepth <= 500)
            .Where(b => b.LocationX != null && b.LocationY != null)
            .Select(b => b.Id)
            .ToListAsync();
        Assert.IsTrue(expectedIds.Count > 0, "The test data must contain boreholes in the depth range.");
        CollectionAssert.AreEquivalent(expectedIds, result.Select(f => (int)f.Attributes["id"]).ToList());
    }

    [TestMethod]
    public void BoreholeFilterCriteriaReadsPolygonAsLv95()
    {
        var criteria = DeserializeFilterCriteriaWithSquare(2600000, 1200000, 10000);

        Assert.IsNotNull(criteria.Polygon);
        Assert.AreEqual(SpatialReferenceIdentifier.LV95, criteria.Polygon.SRID);
    }

    [TestMethod]
    public async Task GetMapFeaturesWithPolygonFromJsonReturnsOnlyBoreholesInPolygon()
    {
        var existingBorehole = await context.Boreholes
            .AsNoTracking()
            .FirstAsync(b => b.LocationX != null && b.LocationY != null && b.Geometry != null);
        var criteria = DeserializeFilterCriteriaWithSquare(existingBorehole.LocationX.Value, existingBorehole.LocationY.Value, 10000);
        var totalWithCoordinates = await context.Boreholes.CountAsync(b => b.LocationX != null && b.LocationY != null);

        var result = await filterService.GetMapFeaturesAsync(criteria, adminUser);

        Assert.IsTrue(result.Count < totalWithCoordinates, "The test polygon must exclude some boreholes.");
        var feature = result.Single(f => (int)f.Attributes["id"] == existingBorehole.Id);
        Assert.IsInstanceOfType(feature.Geometry, typeof(Point));
        var point = (Point)feature.Geometry;
        Assert.AreEqual(existingBorehole.LocationX, point.X);
        Assert.AreEqual(existingBorehole.LocationY, point.Y);
        Assert.AreEqual(SpatialReferenceIdentifier.LV95, point.SRID);
    }

    [TestMethod]
    public async Task GetMapFeaturesReturnsFeaturesOrderedById()
    {
        var result = await filterService.GetMapFeaturesAsync(null, adminUser);

        var ids = result.Select(f => (int)f.Attributes["id"]).ToList();
        CollectionAssert.AreEqual(ids.OrderBy(id => id).ToList(), ids);
    }

    [TestMethod]
    public async Task GetMapFeaturesReturnsWorkflowOfEachBorehole()
    {
        var result = await filterService.GetMapFeaturesAsync(null, adminUser);

        var workflowsById = await context.Boreholes
            .AsNoTracking()
            .Where(b => b.LocationX != null && b.LocationY != null)
            .Select(b => new { b.Id, Status = b.Workflow == null ? (WorkflowStatus?)null : b.Workflow.Status, HasRequestedChanges = b.Workflow == null ? (bool?)null : b.Workflow.HasRequestedChanges })
            .ToDictionaryAsync(b => b.Id);
        Assert.IsTrue(workflowsById.Values.Any(w => w.HasRequestedChanges == true), "The test data must contain boreholes with requested changes.");
        foreach (var attributes in result.Select(feature => feature.Attributes))
        {
            var workflow = workflowsById[(int)attributes["id"]];
            Assert.AreEqual(workflow.Status?.ToString(), attributes["workflowStatus"]);
            Assert.AreEqual(workflow.HasRequestedChanges, attributes["hasRequestedChanges"]);
        }
    }

    [TestMethod]
    public async Task GetMapFeaturesOmitsWorkflowInAnonymousMode()
    {
        var anonymousFilterService = new FilterService(context, CreateConfiguration(anonymousModeEnabled: true));

        var result = await anonymousFilterService.GetMapFeaturesAsync(null, adminUser);

        Assert.IsTrue(result.Count > 0, "The test data must contain boreholes with coordinates.");
        foreach (var feature in result)
        {
            CollectionAssert.AreEquivalent(
                new[] { "id", "type", "name", "restriction", "purpose", "totalDepth", HasProfilesAttribute, HasDocumentsAttribute, HasPhotosAttribute },
                feature.Attributes.GetNames());
        }
    }

    [TestMethod]
    public async Task GetMapFeaturesFlagsTheAttachmentsOfEachBorehole()
    {
        var boreholeWithoutAttachments = await AddMapBoreholeWithoutAttachmentsAsync();

        var result = await filterService.GetMapFeaturesAsync(null, adminUser);

        var attachmentBoreholeIds = new Dictionary<string, HashSet<int>>
        {
            [HasProfilesAttribute] = (await context.Profiles.Select(p => p.BoreholeId).ToListAsync()).ToHashSet(),
            [HasDocumentsAttribute] = (await context.Documents.Select(d => d.BoreholeId).ToListAsync()).ToHashSet(),
            [HasPhotosAttribute] = (await context.Photos.Select(p => p.BoreholeId).ToListAsync()).ToHashSet(),
        };
        var featureWithoutAttachments = result.Single(feature => (int)feature.Attributes["id"] == boreholeWithoutAttachments.Id);
        foreach (var (attribute, boreholeIds) in attachmentBoreholeIds)
        {
            Assert.IsTrue(result.Any(feature => (bool)feature.Attributes[attribute]), $"The test data must contain boreholes with {attribute}.");
            Assert.IsFalse((bool)featureWithoutAttachments.Attributes[attribute], attribute);
            foreach (var attributes in result.Select(feature => feature.Attributes))
            {
                Assert.AreEqual(boreholeIds.Contains((int)attributes["id"]), attributes[attribute], $"{attribute} of borehole {attributes["id"]}");
            }
        }
    }

    [TestMethod]
    public async Task GetMapFeaturesFlagsTheBoreholesTheAvailabilityFiltersSelect()
    {
        await AddMapBoreholeWithoutAttachmentsAsync();

        var result = await filterService.GetMapFeaturesAsync(null, adminUser);

        var filtersByAttribute = new Dictionary<string, BoreholeFilterCriteria>
        {
            [HasProfilesAttribute] = new() { HasProfiles = BooleanFilterValue.True },
            [HasDocumentsAttribute] = new() { HasDocuments = BooleanFilterValue.True },
            [HasPhotosAttribute] = new() { HasPhotos = BooleanFilterValue.True },
        };
        foreach (var (attribute, filter) in filtersByAttribute)
        {
            var filteredIds = (await filterService.GetMapFeaturesAsync(filter, adminUser)).Select(feature => (int)feature.Attributes["id"]).ToList();
            var flaggedIds = result.Where(feature => (bool)feature.Attributes[attribute]).Select(feature => (int)feature.Attributes["id"]).ToList();
            CollectionAssert.AreEquivalent(filteredIds, flaggedIds, attribute);
        }
    }

    [TestMethod]
    public async Task GetMapFeaturesFlagsTheAttachmentsInAnonymousMode()
    {
        var anonymousFilterService = new FilterService(context, CreateConfiguration(anonymousModeEnabled: true));

        var anonymousResult = await anonymousFilterService.GetMapFeaturesAsync(null, adminUser);
        var result = await filterService.GetMapFeaturesAsync(null, adminUser);

        foreach (var attribute in new[] { HasProfilesAttribute, HasDocumentsAttribute, HasPhotosAttribute })
        {
            CollectionAssert.AreEqual(
                result.Select(feature => feature.Attributes[attribute]).ToList(),
                anonymousResult.Select(feature => feature.Attributes[attribute]).ToList(),
                attribute);
        }
    }

    // Every seeded borehole has a profile, so the tests add a borehole without any attachment.
    private async Task<Borehole> AddMapBoreholeWithoutAttachmentsAsync()
    {
        var borehole = new Borehole
        {
            WorkgroupId = 1,
            OriginalName = "Map borehole without attachments",
            LocationX = 2_600_000,
            LocationY = 1_200_000,
            Workflow = new Workflow { ReviewedTabs = new(), PublishedTabs = new() },
        };
        await context.Boreholes.AddAsync(borehole);
        await context.SaveChangesAsync();
        return borehole;
    }

    // Deserializes like the API does for the map endpoint, see DeserializeFilterRequestWithSquare.
    private static BoreholeFilterCriteria DeserializeFilterCriteriaWithSquare(double centerX, double centerY, double halfSize)
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new GeoJsonConverterFactory() } };
        return JsonSerializer.Deserialize<BoreholeFilterCriteria>($$"""{"polygon":{{SquareGeoJson(centerX, centerY, halfSize)}}}""", options)
            ?? throw new InvalidOperationException("The JSON did not contain filter criteria.");
    }
}
