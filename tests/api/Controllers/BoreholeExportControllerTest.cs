using Amazon.S3;
using BDMS.Json;
using BDMS.Models;
using BDMS.Services;
using CsvHelper;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Moq;
using NetTopologySuite.IO.Converters;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using System.Text.RegularExpressions;
using static BDMS.Helpers;

namespace BDMS.Controllers;

[SuppressMessage("StyleCop.CSharp.SpacingRules", "SA1010:Opening square brackets should be spaced correctly", Justification = "False positive for collection initializers.")]
[DeploymentItem("TestData")]
[TestClass]
public class BoreholeExportControllerTest
{
    private const string ExportFileName = "boreholes_export";
    private const int TestBoreholeId = 1000068;
    private const int OtherTestBoreholeId = 1_000_057;
    private BdmsContext context;
    private ProfileCloudService profileCloudService;
    private BoreholeExportController controller;
    private ImportController importController;
    private User adminUser;
    private static readonly JsonSerializerOptions jsonOptions = new()
    {
        WriteIndented = true,
        ReferenceHandler = ReferenceHandler.IgnoreCycles,
        Converters = { new DateOnlyJsonConverter(), new LTreeJsonConverter(), new ObservationConverter(), new GeoJsonConverterFactory() },
        TypeInfoResolver = new DefaultJsonTypeInfoResolver
        {
            Modifiers = { JsonExportHelper.RequireIncludeInExportAttribute },
        },
    };

    [TestInitialize]
    public void TestInitialize()
    {
        var configuration = new ConfigurationBuilder().AddJsonFile("appsettings.Development.json").Build();

        context = ContextFactory.GetTestContext();
        adminUser = context.Users.FirstOrDefault(u => u.SubjectId == "sub_admin") ?? throw new InvalidOperationException("No User found in database.");
        var contextAccessorMock = new Mock<IHttpContextAccessor>(MockBehavior.Strict);
        contextAccessorMock.Setup(x => x.HttpContext).Returns(new DefaultHttpContext());
        contextAccessorMock.Object.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, adminUser.SubjectId)]));

        var s3ClientMock = new AmazonS3Client(
            configuration["S3:ACCESS_KEY"],
            configuration["S3:SECRET_KEY"],
            new AmazonS3Config
            {
                ServiceURL = configuration["S3:ENDPOINT"],
                ForcePathStyle = true,
                UseHttp = configuration["S3:SECURE"] == "0",
            });

        var profileCloudServiceLoggerMock = new Mock<ILogger<ProfileCloudService>>(MockBehavior.Strict);
        profileCloudServiceLoggerMock.Setup(l => l.Log(It.IsAny<LogLevel>(), It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), It.IsAny<Exception>(), (Func<It.IsAnyType, Exception, string>)It.IsAny<object>()));
        profileCloudService = new ProfileCloudService(context, configuration, profileCloudServiceLoggerMock.Object, contextAccessorMock.Object, s3ClientMock, Mock.Of<IServiceScopeFactory>(), Mock.Of<IHostApplicationLifetime>());

        var boreholePermissionServiceMock = new Mock<IBoreholePermissionService>(MockBehavior.Strict);
        boreholePermissionServiceMock
            .Setup(x => x.CanEditBoreholeAsync(It.IsAny<string?>(), It.IsAny<int?>()))
            .ReturnsAsync(true);

        boreholePermissionServiceMock
            .Setup(x => x.CanEditBoreholeAsync("sub_reader", It.IsAny<int?>()))
            .ReturnsAsync(false);

        boreholePermissionServiceMock
            .Setup(x => x.CanEditBoreholeAsync("sub_admin", It.IsAny<int?>()))
            .ReturnsAsync(true);

        boreholePermissionServiceMock
            .Setup(x => x.GetBoreholeIdsUserCannotViewAsync(It.IsAny<string?>(), It.IsAny<IReadOnlyCollection<int>>()))
            .ReturnsAsync(Array.Empty<int>());

        boreholePermissionServiceMock
            .Setup(x => x.HasUserRoleOnWorkgroupAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<Role>()))
            .ReturnsAsync(true);

        var profileControllerLoggerMock = new Mock<ILogger<ProfileController>>(MockBehavior.Strict);
        profileControllerLoggerMock.Setup(l => l.Log(It.IsAny<LogLevel>(), It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), It.IsAny<Exception>(), (Func<It.IsAnyType, Exception, string>)It.IsAny<object>()));

        var exportLoggerMock = new Mock<ILogger<BoreholeExportController>>();
        var importLoggerMock = new Mock<ILogger<ImportController>>();

        var locationServiceLoggerMock = new Mock<ILogger<LocationService>>(MockBehavior.Strict);
        var httpClientFactoryMock = new Mock<IHttpClientFactory>(MockBehavior.Strict);
        var locationService = new LocationService(locationServiceLoggerMock.Object, httpClientFactoryMock.Object);
        var coordinateServiceLoggerMock = new Mock<ILogger<CoordinateService>>(MockBehavior.Strict);
        var coordinateService = new CoordinateService(coordinateServiceLoggerMock.Object, httpClientFactoryMock.Object);

        importController = new ImportController(context, importLoggerMock.Object, locationService, coordinateService, profileCloudService, boreholePermissionServiceMock.Object)
        {
            ControllerContext = GetControllerContextAdmin(),
        };

        controller = new BoreholeExportController(context, profileCloudService, exportLoggerMock.Object, boreholePermissionServiceMock.Object) { ControllerContext = GetControllerContextAdmin() };
    }

    [TestMethod]
    public async Task ExportGeopackage()
    {
        var id = 1_000_057;

        var response = await controller.ExportGeoPackageAsync(new List<int>() { id }).ConfigureAwait(false);
        FileContentResult fileContentResult = (FileContentResult)response!;
        Assert.IsNotNull(fileContentResult);
        Assert.AreEqual("application/geopackage+sqlite", fileContentResult.ContentType);
        Assert.AreEqual($"boreholes_export_{DateTime.Now:yyyyMMdd}.gpkg", fileContentResult.FileDownloadName);
        Assert.IsTrue(fileContentResult.FileContents.Length > 0);
    }

    // Export several seeded boreholes from borehole range (IDs 1_000_000 - 1_000_099), to increase likelihood, that each attribute is exported at least once.
    [TestMethod]
    [DataRow(1_000_000)]
    [DataRow(1_000_057)]
    [DataRow(1_000_068)]
    [DataRow(1_000_079)]
    public async Task ExportJson(int boreholeId)
    {
        var originalBorehole = await context.BoreholesWithIncludes.AsNoTracking().SingleAsync(b => b.Id == boreholeId);
        PopulateCodelistCollectionsFromJoinTables(originalBorehole);

        var exportedBorehole = await ExportSingleBoreholeAsync(originalBorehole.Id);

        ReorderBoreholeForComparison(originalBorehole);
        ReorderBoreholeForComparison(exportedBorehole);

        AssertEntitiesEqualByIncludeInExportAttribute(originalBorehole, exportedBorehole, new HashSet<object?>());
    }

    [TestMethod]
    public async Task ExportJsonWithAdditionalObservations()
    {
        var newBorehole = GetBoreholeToAdd();

        var fieldMeasurementResult = new FieldMeasurementResult
        {
            ParameterId = (await context.Codelists.Where(c => c.Schema == HydrogeologySchemas.FieldMeasurementParameterSchema).FirstAsync().ConfigureAwait(false)).Id,
            SampleTypeId = (await context.Codelists.Where(c => c.Schema == HydrogeologySchemas.FieldMeasurementSampleTypeSchema).FirstAsync().ConfigureAwait(false)).Id,
            Value = 10.0,
        };

        var fieldMeasurement = new FieldMeasurement
        {
            Borehole = newBorehole,
            StartTime = new DateTime(2021, 01, 01, 01, 01, 01, DateTimeKind.Utc),
            EndTime = new DateTime(2021, 01, 01, 13, 01, 01, DateTimeKind.Utc),
            Type = ObservationType.FieldMeasurement,
            Comment = "Field measurement observation for testing",
            FieldMeasurementResults = [fieldMeasurementResult],
        };

        var groundwaterLevelMeasurement = new GroundwaterLevelMeasurement
        {
            Borehole = newBorehole,
            StartTime = new DateTime(2021, 01, 01, 01, 01, 01, DateTimeKind.Utc),
            EndTime = new DateTime(2021, 01, 01, 13, 01, 01, DateTimeKind.Utc),
            Type = ObservationType.GroundwaterLevelMeasurement,
            Comment = "Groundwater level measurement observation for testing",
            LevelM = 10.0,
            LevelMasl = 11.0,
            KindId = (await context.Codelists.Where(c => c.Schema == HydrogeologySchemas.GroundwaterLevelMeasurementKindSchema).FirstAsync().ConfigureAwait(false)).Id,
        };

        var waterIngress = new WaterIngress
        {
            Borehole = newBorehole,
            IsOpenBorehole = true,
            Type = ObservationType.WaterIngress,
            Comment = "Water ingress observation for testing",
            QuantityId = (await context.Codelists.Where(c => c.Schema == HydrogeologySchemas.WateringressQualitySchema).FirstAsync().ConfigureAwait(false)).Id,
            ConditionsId = (await context.Codelists.Where(c => c.Schema == HydrogeologySchemas.WateringressConditionsSchema).FirstAsync().ConfigureAwait(false)).Id,
        };

        var hydroTestResult = new HydrotestResult
        {
            ParameterId = 15203191,
            Value = 10.0,
            MaxValue = 15.0,
            MinValue = 5.0,
        };

        var kindCodelistIds = await context.Codelists.Where(c => c.Schema == HydrogeologySchemas.HydrotestKindSchema).Take(2).Select(c => c.Id).ToListAsync().ConfigureAwait(false);
        var flowDirectionCodelistIds = await context.Codelists.Where(c => c.Schema == HydrogeologySchemas.FlowdirectionSchema).Take(2).Select(c => c.Id).ToListAsync().ConfigureAwait(false);
        var evaluationMethodCodelistIds = await context.Codelists.Where(c => c.Schema == HydrogeologySchemas.EvaluationMethodSchema).Take(2).Select(c => c.Id).ToListAsync().ConfigureAwait(false);

        var kindCodelists = await GetCodelists(context, kindCodelistIds).ConfigureAwait(false);
        var flowDirectionCodelists = await GetCodelists(context, flowDirectionCodelistIds).ConfigureAwait(false);
        var evaluationMethodCodelists = await GetCodelists(context, evaluationMethodCodelistIds).ConfigureAwait(false);

        var hydroTest = new Hydrotest
        {
            Borehole = newBorehole,
            StartTime = new DateTime(2021, 01, 01, 01, 01, 01, DateTimeKind.Utc),
            EndTime = new DateTime(2021, 01, 01, 13, 01, 01, DateTimeKind.Utc),
            Type = ObservationType.Hydrotest,
            Comment = "Hydrotest observation for testing",
            HydrotestResults = [hydroTestResult],
            HydrotestFlowDirectionCodes = [new() { CodelistId = flowDirectionCodelists[0].Id }, new() { CodelistId = flowDirectionCodelists[1].Id }],
            HydrotestKindCodes = [new() { CodelistId = kindCodelists[0].Id }, new() { CodelistId = kindCodelists[1].Id }],
            HydrotestEvaluationMethodCodes = [new() { CodelistId = evaluationMethodCodelists[0].Id }, new() { CodelistId = evaluationMethodCodelists[1].Id }],
        };

        newBorehole.Observations = [hydroTest, fieldMeasurement, groundwaterLevelMeasurement, waterIngress];
        PopulateCodelistCollectionsFromJoinTables(newBorehole);

        context.Add(newBorehole);
        await context.SaveChangesAsync().ConfigureAwait(false);

        var exportedBorehole = await ExportSingleBoreholeAsync(newBorehole.Id);

        ReorderBoreholeForComparison(newBorehole);
        ReorderBoreholeForComparison(exportedBorehole);

        AssertEntitiesEqualByIncludeInExportAttribute(newBorehole, exportedBorehole, new HashSet<object?>());
    }

    // Export several seeded boreholes from borehole range (IDs 1_000_000 - 1_000_099), to increase likelihood, that each attribute is exported at least once.
    [TestMethod]
    [DataRow(1_000_000)]
    [DataRow(1_000_049)]
    [DataRow(1_000_039)]
    [DataRow(1_000_029)]
    public async Task ExportAndReimportJson(int boreholeId)
    {
        var originalBorehole = await context.BoreholesWithIncludes.AsNoTracking().SingleAsync(b => b.Id == boreholeId);
        PopulateCodelistCollectionsFromJoinTables(originalBorehole);

        var exportedBorehole = await ExportSingleBoreholeAsync(originalBorehole.Id);

        ReorderBoreholeForComparison(originalBorehole);
        ReorderBoreholeForComparison(exportedBorehole);
        AssertEntitiesEqualByIncludeInExportAttribute(originalBorehole, exportedBorehole, new HashSet<object?>());

        var jsonToImport = JsonSerializer.Serialize(new List<Borehole> { exportedBorehole }, jsonOptions);
        var tempFilePath = Path.Combine(Path.GetTempPath(), $"borehole_export_{boreholeId}_{Guid.NewGuid()}.json");

        try
        {
            await System.IO.File.WriteAllTextAsync(tempFilePath, jsonToImport).ConfigureAwait(false);

            var jsonFile = GetFormFileByExistingFile(tempFilePath);

            var importResult = await importController.UploadJsonFileAsync(workgroupId: 2, jsonFile).ConfigureAwait(false);
            Assert.IsInstanceOfType(importResult.Result, typeof(OkObjectResult));
            var okResult = (OkObjectResult)importResult.Result!;
            Assert.AreEqual(1, okResult.Value);

            // Retrieve the imported borehole and compare
            var importedBorehole = await context.BoreholesWithIncludes.AsNoTracking()
                .Where(b => b.OriginalName == originalBorehole.OriginalName)
                .OrderByDescending(b => b.Id)
                .FirstAsync()
                .ConfigureAwait(false);

            PopulateCodelistCollectionsFromJoinTables(importedBorehole);
            ReorderBoreholeForComparison(importedBorehole);

            // Remove all Profiles from original borehole. Without attached files in the upload no Profiles are created in the imported borehole.
            originalBorehole.Profiles = [];
            AssertEntitiesEqualByIncludeInExportAttribute(originalBorehole, importedBorehole, new HashSet<object?>(), true);

            // Ignore Ids and change tracking attribute when serializing Json to compare
            var attributesToIgnore = new[] { "Id", "BoreholeId", "StratigraphyId", "LithologyId", "LithologyDescriptionId", "CompletionId", "CreatedById", "Created", "UpdatedById", "Updated", "CreatedAt", "SectionId", "FileId", "LogRunId", "WorkgroupId", "UserId", "User", "Creator", "CasingId", "LockedById", "AssigneeId", "ReviewedTabsId", "PublishedTabsId", "WorkflowId" };
            var comparableJsonOptions = new JsonSerializerOptions(jsonOptions)
            {
                TypeInfoResolver = new DefaultJsonTypeInfoResolver
                {
                    Modifiers =
                    {
                        JsonExportHelper.RequireIncludeInExportAttribute,
                        (typeInfo) =>
                        {
                            foreach (var property in typeInfo.Properties.Where(p => attributesToIgnore.Contains(p.Name)))
                            {
                                property.ShouldSerialize = (_, _) => false;
                            }
                        },
                    },
                },
            };

            // Compare serialized Json values.
            var serializedOriginal = JsonSerializer.Serialize(originalBorehole, comparableJsonOptions);
            var serializedImported = JsonSerializer.Serialize(importedBorehole, comparableJsonOptions);
            Assert.AreEqual(serializedOriginal, serializedImported, "Serialized JSON of original and imported borehole differ, indicating a mismatch in the export/import process.");
        }
        finally
        {
            if (System.IO.File.Exists(tempFilePath))
            {
                System.IO.File.Delete(tempFilePath);
            }
        }
    }

    [TestMethod]
    public async Task ExportJsonWithAttachments()
    {
        var newBorehole = GetBoreholeToAdd();
        context.Add(newBorehole);
        await context.SaveChangesAsync().ConfigureAwait(false);

        // Add pdf attachment
        var fileName = $"{Guid.NewGuid()}.pdf";
        var content = Guid.NewGuid().ToString();
        var fileBytes = Encoding.UTF8.GetBytes(content);
        await profileCloudService.UploadProfileAsync(new MemoryStream(fileBytes), fileName, null, false, "application/pdf", newBorehole.Id).ConfigureAwait(false);

        var photoName = $"{Guid.NewGuid()}.tif";

        var photo = new Photo
        {
            BoreholeId = newBorehole.Id,
            Name = photoName,
            NameUuid = Guid.NewGuid().ToString() + ".tif",
            FileType = "image/tiff",
        };

        context.Photos.Add(photo);
        Assert.IsNotNull(newBorehole.Photos);

        var result = await controller.ExportJsonWithAttachmentsAsync(new BoreholeJsonExportRequest { Ids = [newBorehole.Id] }, CancellationToken.None).ConfigureAwait(false);

        var streamedZipResult = result as StreamedZipResult;
        Assert.IsNotNull(streamedZipResult);
        Assert.AreEqual("Borehole 257", streamedZipResult.FileName[0..12]);

        using var zipArchive = await ExecuteZipResultAsync(result).ConfigureAwait(false);

        var jsonFile = zipArchive.Entries.FirstOrDefault(entry => entry.FullName.EndsWith(".json"));
        var pdfFile = zipArchive.Entries.FirstOrDefault(entry => entry.FullName.EndsWith(".pdf"));

        Assert.IsNotNull(jsonFile, "The ZIP file does not contain a JSON file.");
        Assert.IsNotNull(pdfFile, "The ZIP file does not contain a PDF file.");

        using var jsonStream = jsonFile.Open();
        var boreholes = await JsonSerializer.DeserializeAsync<List<Borehole>>(jsonStream, jsonOptions).ConfigureAwait(false);
        var borehole = boreholes.Single();

        // Check some properties of deserialized borehole
        Assert.AreEqual("Test borehole for project", borehole.Remarks);
        Assert.AreEqual("Borehole 257", borehole.Name);
        Assert.AreEqual("Project Alpha", borehole.ProjectName);

        // Assert that photos are not included in the JSON export
        Assert.IsNull(borehole.Photos);
    }

    [TestMethod]
    public async Task ExportJsonWithAttachmementsButFileDoesNotExist()
    {
        var newBorehole = GetBoreholeToAdd();

        context.Add(newBorehole);

        // Save first to get boreholeId
        await context.SaveChangesAsync().ConfigureAwait(false);

        var profileWithoutAttachment = new Profile
        {
            BoreholeId = newBorehole.Id,
            Name = "file.pdf",
            NameUuid = $"{Guid.NewGuid()}.pdf",
            Type = "pdf",
        };

        // Add profile to context but not to S3 store
        context.Add(profileWithoutAttachment);
        await context.SaveChangesAsync().ConfigureAwait(false);

        var result = await controller.ExportJsonWithAttachmentsAsync(new BoreholeJsonExportRequest { Ids = [newBorehole.Id] }, CancellationToken.None).ConfigureAwait(false);

        Assert.IsInstanceOfType(result, typeof(ObjectResult));
        ObjectResult objectResult = (ObjectResult)result;
        ProblemDetails problemDetails = (ProblemDetails)objectResult.Value!;
        StringAssert.StartsWith(problemDetails.Detail, "An error occurred while fetching a file from the cloud storage.");
    }

    [TestMethod]
    [DataRow(new int[] { 1_000_057, 1_000_058 }, typeof(FileContentResult), DisplayName = "Valid multiple ids.")]
    [DataRow(new int[] { 1, 2 }, typeof(NotFoundObjectResult), DisplayName = "No boreholes found for ids.")]
    public async Task ExportGeoPackageIdsValidation(IEnumerable<int> ids, Type responseResultType)
    {
        var result = await controller.ExportGeoPackageAsync(ids).ConfigureAwait(false);

        Assert.IsInstanceOfType(result, responseResultType);
    }

    [TestMethod]
    [DataRow(new int[] { 1_000_057, 1_000_058 }, typeof(JsonResult), DisplayName = "Valid multiple ids.")]
    [DataRow(new int[] { 1, 2 }, typeof(NotFoundObjectResult), DisplayName = "No boreholes found for ids.")]
    public async Task ExportJsonIdsValidation(IEnumerable<int> ids, Type responseResultType)
    {
        var result = await controller.ExportJsonAsync(new BoreholeJsonExportRequest { Ids = ids.ToList() }, CancellationToken.None).ConfigureAwait(false);

        Assert.IsInstanceOfType(result, responseResultType);
    }

    [TestMethod]
    public async Task ExportJsonWithAttachmentsIdsValidationValid()
    {
        // Use freshly created boreholes that have no seeded profiles attached.
        // Seeded boreholes all have profiles whose binary content is not present
        // in MinIO during tests, which would cause the S3 fetch to fail.
        var b1 = new Borehole
        {
            OriginalName = "ExportZipTest 1",
            Name = "ExportZipTest 1",
            WorkgroupId = 1,
            Workflow = new Workflow { ReviewedTabs = new(), PublishedTabs = new() },
        };
        var b2 = new Borehole
        {
            OriginalName = "ExportZipTest 2",
            Name = "ExportZipTest 2",
            WorkgroupId = 1,
            Workflow = new Workflow { ReviewedTabs = new(), PublishedTabs = new() },
        };
        context.Boreholes.AddRange(b1, b2);
        await context.SaveChangesAsync();

        var result = await controller.ExportJsonWithAttachmentsAsync(new BoreholeJsonExportRequest { Ids = [b1.Id, b2.Id] }, CancellationToken.None).ConfigureAwait(false);
        Assert.IsInstanceOfType(result, typeof(StreamedZipResult));
    }

    [TestMethod]
    public async Task ExportJsonWithAttachmentsIdsValidationNotFound()
    {
        var result = await controller.ExportJsonWithAttachmentsAsync(new BoreholeJsonExportRequest { Ids = [1, 2] }, CancellationToken.None).ConfigureAwait(false);
        Assert.IsInstanceOfType(result, typeof(NotFoundObjectResult));
    }

    [TestMethod]
    public async Task ExportExcludesPropertiesWithoutAttribute()
    {
        var newBorehole = GetBoreholeToAdd();

        context.Add(newBorehole);
        await context.SaveChangesAsync().ConfigureAwait(false);

        var response = await controller.ExportJsonAsync(new BoreholeJsonExportRequest { Ids = [newBorehole.Id] }, CancellationToken.None).ConfigureAwait(false);
        JsonResult jsonResult = (JsonResult)response!;
        Assert.IsNotNull(jsonResult.Value);

        // Serialize using export options
        using var jsonStream = new MemoryStream();
        await JsonSerializer.SerializeAsync(jsonStream, jsonResult.Value, (JsonSerializerOptions?)jsonResult.SerializerSettings);

        // Deserialize all properties
        jsonStream.Position = 0;
        var boreholes = await JsonSerializer.DeserializeAsync<List<Dictionary<string, JsonElement>>>(jsonStream);
        Assert.AreEqual(1, boreholes.Count);

        var borehole = boreholes.Single();
        Assert.AreEqual(newBorehole.Id, borehole[nameof(Borehole.Id)].GetInt32());
        Assert.AreEqual(newBorehole.Name, borehole[nameof(Borehole.Name)].GetString());
        Assert.IsFalse(borehole.ContainsKey(nameof(Borehole.CreatedBy)));
        Assert.IsFalse(borehole.ContainsKey(nameof(Borehole.CreatedById)));
        Assert.IsFalse(borehole.ContainsKey(nameof(Borehole.UpdatedBy)));
        Assert.IsFalse(borehole.ContainsKey(nameof(Borehole.UpdatedById)));
        Assert.IsFalse(borehole.ContainsKey(nameof(Borehole.LockedBy)));
        Assert.IsFalse(borehole.ContainsKey(nameof(Borehole.LockedById)));
    }

    [TestMethod]
    [DataRow(new int[] { 1_000_057, 1_000_058 }, typeof(StreamedCsvResult), DisplayName = "Valid multiple ids.")]
    [DataRow(new int[] { 1, 2 }, typeof(NotFoundObjectResult), DisplayName = "No boreholes found for ids.")]
    public async Task ExportCsvIdsValidation(IEnumerable<int> ids, Type responseResultType)
    {
        var result = await controller.ExportCsvAsync(new BoreholeExportRequest { Ids = ids.ToList() }, CancellationToken.None).ConfigureAwait(false);

        Assert.IsInstanceOfType(result, responseResultType);
    }

    [TestMethod]
    public async Task DownloadCsvReturnsTVD()
    {
        var boreholeQuery = context.Boreholes
             .Include(b => b.BoreholeGeometry);

        var boreholeIdsWithoutGeometry = await boreholeQuery
             .Where(b => b.BoreholeGeometry.Count < 2)
             .Take(3).Select(b => b.Id).ToListAsync();

        var boreholeIdsWithGeometry = await boreholeQuery
             .Where(b => b.BoreholeGeometry.Count > 1)
             .Take(3).Select(b => b.Id).ToListAsync();

        var boreholeIds = boreholeIdsWithoutGeometry.Concat(boreholeIdsWithGeometry);
        var result = await controller.ExportCsvAsync(new BoreholeExportRequest { Ids = boreholeIds.ToList() }, CancellationToken.None) as StreamedCsvResult;

        Assert.IsNotNull(result);
        Assert.AreEqual(ExportFileName, result.FileName[0..16]);
        var records = GetRecordsFromFileContent(await ExecuteCsvResultAsync(result));

        foreach (var record in records)
        {
            var totalDepthTvd = record.TotalDepthTvd;
            var totalDepthMd = record.TotalDepth;
            var topBedrockFreshTvd = record.TopBedrockFreshTvd;
            var topBedrockFreshMd = record.TopBedrockFreshMd;
            var topBedrockWeatheredTvd = record.TopBedrockWeatheredTvd;
            var topBedrockWeatheredMd = record.TopBedrockWeatheredMd;

            if (boreholeIdsWithoutGeometry.Contains(int.Parse(record.Id)))
            {
                Assert.AreEqual(totalDepthMd, totalDepthTvd);
                Assert.AreEqual(topBedrockFreshMd, topBedrockFreshTvd);
                Assert.AreEqual(topBedrockWeatheredMd, topBedrockWeatheredTvd);
            }

            if (boreholeIdsWithGeometry.Contains(int.Parse(record.Id)))
            {
                Assert.AreNotEqual(totalDepthMd, totalDepthTvd);
                Assert.AreNotEqual(topBedrockFreshMd, topBedrockFreshTvd);
                if (topBedrockWeatheredMd != "")
                {
                    Assert.AreNotEqual(topBedrockWeatheredMd, topBedrockWeatheredTvd);
                }
                else
                {
                    Assert.AreEqual("", topBedrockWeatheredTvd);
                }
            }
        }

        // Assert values for single borehole with geometry
        var singleRecord = records.Single(r => r.Id == "1000002");
        Assert.AreEqual("680.5358560199551", singleRecord.TotalDepth);
        Assert.AreEqual("601.9441138962023", singleRecord.TopBedrockFreshMd);
        Assert.AreEqual("", singleRecord.TopBedrockWeatheredMd);
        Assert.AreEqual("216.25173394135473", singleRecord.TotalDepthTvd);
        Assert.AreEqual("191.34988682963814", singleRecord.TopBedrockFreshTvd);
        Assert.AreEqual("", singleRecord.TopBedrockWeatheredTvd);
    }

    [TestMethod]
    public async Task DownloadCsvWithCustomIds()
    {
        string idInfoGeolValue = "ID InfoGeol value";
        string idGeoQuatValue = "ID GeoQuat value";
        string idCantonValue = "ID Canton value";
        var firstBoreholeId = 1_009_068;
        var boreholeWithCustomIds = new Borehole
        {
            Id = firstBoreholeId,
            BoreholeCodelists =
        [
            new()
            {
                BoreholeId = firstBoreholeId,
                CodelistId = 100000003,
                Value = idInfoGeolValue,
            },
            new()
            {
                BoreholeId = firstBoreholeId,
                CodelistId = 100000005,
                Value = idCantonValue,
            },
        ],
        };

        var secondBoreholeId = 1_009_069;
        var boreholeWithOtherCustomIds = new Borehole
        {
            Id = secondBoreholeId,
            BoreholeCodelists =
        [
            new()
            {
                BoreholeId = secondBoreholeId,
                CodelistId = 100000003,
                Value = idInfoGeolValue,
            },
            new()
            {
                BoreholeId = secondBoreholeId,
                CodelistId = 100000006,
                Value = idGeoQuatValue,
            },
        ],
        };

        context.Boreholes.AddRange(boreholeWithCustomIds, boreholeWithOtherCustomIds);
        await context.SaveChangesAsync();

        var ids = new List<int> { firstBoreholeId, secondBoreholeId };

        var result = await controller.ExportCsvAsync(new BoreholeExportRequest { Ids = ids }, CancellationToken.None) as StreamedCsvResult;
        Assert.IsNotNull(result);
        Assert.AreEqual(ExportFileName, result.FileName[0..16]);

        var records = GetRecordsFromFileContent(await ExecuteCsvResultAsync(result));

        var firstBorehole = records.Find(r => r.Id == firstBoreholeId.ToString());
        Assert.IsNotNull(firstBorehole);
        Assert.AreEqual(idInfoGeolValue, firstBorehole.InfoGeolID);
        Assert.AreEqual(idCantonValue, firstBorehole.cantonID);
        Assert.AreEqual("", firstBorehole.GeoQuatID);

        var secondBorehole = records.Find(r => r.Id == secondBoreholeId.ToString());
        Assert.IsNotNull(secondBorehole);
        Assert.AreEqual(idInfoGeolValue, secondBorehole.InfoGeolID);
        Assert.AreEqual("", secondBorehole.cantonID);
        Assert.AreEqual(idGeoQuatValue, secondBorehole.GeoQuatID);
    }

    [TestMethod]
    public async Task DownloadCsvWithInvalidIdsReturnsNotFound()
    {
        var ids = new List<int> { 8, 2, 11, 87 };

        var result = await controller.ExportCsvAsync(new BoreholeExportRequest { Ids = ids }, CancellationToken.None) as NotFoundObjectResult;

        Assert.IsNotNull(result);
        Assert.AreEqual("No borehole(s) found for the provided id(s).", result.Value);
    }

    [TestMethod]
    public async Task DownloadCsvWithPartiallyValidIdsReturnsFileForPartillyValidIds()
    {
        var ids = new List<int> { 9, 8, 0, TestBoreholeId };

        var result = await controller.ExportCsvAsync(new BoreholeExportRequest { Ids = ids }, CancellationToken.None) as StreamedCsvResult;

        Assert.IsNotNull(result);
        Assert.AreEqual(ExportFileName, result.FileName[0..16]);
        var csvData = Encoding.UTF8.GetString(await ExecuteCsvResultAsync(result));
        var fileLength = csvData.Split('\n').Length;
        var recordCount = fileLength - 2;
        Assert.AreEqual(recordCount, 1);
    }

    [TestMethod]
    public async Task DownloadCsvStartsWithUtf8Bom()
    {
        var result = await controller.ExportCsvAsync(new BoreholeExportRequest { Ids = [TestBoreholeId] }, CancellationToken.None) as StreamedCsvResult;

        Assert.IsNotNull(result);
        var fileContent = await ExecuteCsvResultAsync(result);

        // Without the byte order mark Excel opens the file as Windows-1252 and renders "é" as "Ã©".
        // A second mark would show up as a stray character in the first header cell.
        CollectionAssert.AreEqual(new byte[] { 0xEF, 0xBB, 0xBF }, fileContent.Take(3).ToArray());
        CollectionAssert.AreNotEqual(new byte[] { 0xEF, 0xBB, 0xBF }, fileContent.Skip(3).Take(3).ToArray());
    }

    [TestMethod]
    public async Task DownloadCsvKeepsAccentedCharacters()
    {
        var borehole = await context.Boreholes.SingleAsync(b => b.Id == TestBoreholeId);
        borehole.OriginalName = "Forêt de Bière";
        await context.SaveChangesAsync();

        var result = await controller.ExportCsvAsync(new BoreholeExportRequest { Ids = [TestBoreholeId] }, CancellationToken.None) as StreamedCsvResult;

        Assert.IsNotNull(result);
        StringAssert.Contains(Encoding.UTF8.GetString(await ExecuteCsvResultAsync(result)), "Forêt de Bière");
    }

    [TestMethod]
    public async Task DownloadCsvWithMoreThanHundredBoreholesKeepsRequestedOrder()
    {
        // The seed holds 100 boreholes, so add more to exceed the limit the other formats keep.
        context.Boreholes.AddRange(Enumerable.Range(0, 50).Select(i => new Borehole { Name = $"CSV_EXPORT_{i}" }));
        await context.SaveChangesAsync();

        var ids = await context.Boreholes.OrderByDescending(b => b.Id).Select(b => b.Id).ToListAsync();
        Assert.IsGreaterThan(100, ids.Count);

        var result = await controller.ExportCsvAsync(new BoreholeExportRequest { Ids = ids }, CancellationToken.None) as StreamedCsvResult;

        Assert.IsNotNull(result);
        var exportedIds = GetRecordsFromFileContent(await ExecuteCsvResultAsync(result)).Select(record => (string)record.Id).ToList();
        CollectionAssert.AreEqual(ids.Select(id => id.ToString(CultureInfo.InvariantCulture)).ToList(), exportedIds);
    }

    [TestMethod]
    public async Task DownloadCsvWithDuplicateIdsWritesEachBoreholeOnceAtItsFirstPosition()
    {
        var otherBoreholeId = OtherTestBoreholeId;
        var ids = new List<int> { otherBoreholeId, TestBoreholeId, otherBoreholeId };

        var result = await controller.ExportCsvAsync(new BoreholeExportRequest { Ids = ids }, CancellationToken.None) as StreamedCsvResult;

        Assert.IsNotNull(result);
        var exportedIds = GetRecordsFromFileContent(await ExecuteCsvResultAsync(result)).Select(record => (string)record.Id).ToList();
        CollectionAssert.AreEqual(new[] { otherBoreholeId, TestBoreholeId }.Select(id => id.ToString(CultureInfo.InvariantCulture)).ToList(), exportedIds);
    }

    [TestMethod]
    public async Task ExportControllerMethodsRejectASelectionWithOneDeniedBorehole()
    {
        var deniedBoreholeId = OtherTestBoreholeId;
        var boreholePermissionServiceMock = new Mock<IBoreholePermissionService>(MockBehavior.Strict);
        boreholePermissionServiceMock
            .Setup(x => x.GetBoreholeIdsUserCannotViewAsync(It.IsAny<string?>(), It.IsAny<IReadOnlyCollection<int>>()))
            .ReturnsAsync((string? _, IReadOnlyCollection<int> boreholeIds) => boreholeIds.Where(id => id == deniedBoreholeId).ToList());
        controller = new BoreholeExportController(context, profileCloudService, new Mock<ILogger<BoreholeExportController>>().Object, boreholePermissionServiceMock.Object) { ControllerContext = GetControllerContextAdmin() };

        var exportMethods = GetExportMethods();
        Assert.AreEqual(4, exportMethods.Count);

        foreach (var method in exportMethods)
        {
            var result = await InvokeExportMethodAsync(method, [TestBoreholeId, deniedBoreholeId]);

            var badRequestResult = result as BadRequestObjectResult;
            Assert.IsNotNull(badRequestResult, $"Method {method.Name} exported a selection that holds a borehole the user cannot view.");
            Assert.AreEqual("The user lacks permissions to export the borehole(s).", badRequestResult.Value);
        }
    }

    [TestMethod]
    public async Task DownloadCsvChecksPermissionsOnlyForBoreholesThatExist()
    {
        IReadOnlyCollection<int>? checkedIds = null;
        var boreholePermissionServiceMock = new Mock<IBoreholePermissionService>(MockBehavior.Strict);
        boreholePermissionServiceMock
            .Setup(x => x.GetBoreholeIdsUserCannotViewAsync(It.IsAny<string?>(), It.IsAny<IReadOnlyCollection<int>>()))
            .Callback((string? _, IReadOnlyCollection<int> boreholeIds) => checkedIds = boreholeIds)
            .ReturnsAsync([]);
        controller = new BoreholeExportController(context, profileCloudService, new Mock<ILogger<BoreholeExportController>>().Object, boreholePermissionServiceMock.Object) { ControllerContext = GetControllerContextAdmin() };

        var result = await controller.ExportCsvAsync(new BoreholeExportRequest { Ids = [0, TestBoreholeId, 87] }, CancellationToken.None) as StreamedCsvResult;

        Assert.IsNotNull(result);
        Assert.IsNotNull(checkedIds);
        CollectionAssert.AreEqual(new[] { TestBoreholeId }, checkedIds.ToArray());
    }

    [TestMethod]
    public void BoreholeExportRequestAcceptsMoreThanHundredIds()
    {
        var request = new BoreholeExportRequest { Ids = Enumerable.Range(1, 150).ToList() };

        Assert.IsTrue(Validator.TryValidateObject(request, new ValidationContext(request), new List<ValidationResult>(), validateAllProperties: true));
    }

    [TestMethod]
    public void CsvExportRequestBodyLimitFitsHundredThousandIds()
    {
        var sizeLimit = typeof(BoreholeExportController).GetMethod(nameof(BoreholeExportController.ExportCsvAsync))?.GetCustomAttribute<RequestSizeLimitAttribute>();
        Assert.IsNotNull(sizeLimit);

        // Eight-digit ids, one digit more than the seeded ones, leave room for the database to grow.
        var request = new BoreholeExportRequest { Ids = Enumerable.Range(10_000_000, 100_000).ToList() };
        var body = JsonSerializer.SerializeToUtf8Bytes(request, new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.IsLessThan(BoreholeExportRequest.MaxRequestBodySize, body.Length);
    }

    [TestMethod]
    public void BoreholeExportRequestRejectsEmptyIds()
    {
        var request = new BoreholeExportRequest { Ids = [] };

        Assert.IsFalse(Validator.TryValidateObject(request, new ValidationContext(request), new List<ValidationResult>(), validateAllProperties: true));
    }

    [TestMethod]
    [DataRow(1, true, DisplayName = "One id.")]
    [DataRow(BoreholeJsonExportRequest.MaxBoreholeCount, true, DisplayName = "As many ids as allowed.")]
    [DataRow(0, false, DisplayName = "No ids.")]
    [DataRow(BoreholeJsonExportRequest.MaxBoreholeCount + 1, false, DisplayName = "One id more than allowed.")]
    public void BoreholeJsonExportRequestLimitsTheNumberOfIds(int idCount, bool isValid)
    {
        var request = new BoreholeJsonExportRequest { Ids = Enumerable.Range(1, idCount).ToList() };

        Assert.AreEqual(isValid, Validator.TryValidateObject(request, new ValidationContext(request), new List<ValidationResult>(), validateAllProperties: true));
    }

    [TestMethod]
    public async Task ExportControllerMethodsShouldValidateUserHasPermissions()
    {
        // Deny viewing every borehole in this specific test
        var boreholePermissionServiceMock = new Mock<IBoreholePermissionService>(MockBehavior.Loose);
        boreholePermissionServiceMock
            .Setup(x => x.GetBoreholeIdsUserCannotViewAsync(It.IsAny<string?>(), It.IsAny<IReadOnlyCollection<int>>()))
            .ReturnsAsync((string? _, IReadOnlyCollection<int> boreholeIds) => boreholeIds.ToList());

        var profileControllerLoggerMock = new Mock<ILogger<ProfileController>>(MockBehavior.Strict);
        profileControllerLoggerMock.Setup(l => l.Log(It.IsAny<LogLevel>(), It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), It.IsAny<Exception>(), (Func<It.IsAnyType, Exception, string>)It.IsAny<object>()));

        var loggerMock = new Mock<ILogger<BoreholeExportController>>();
        controller = new BoreholeExportController(context, profileCloudService, loggerMock.Object, boreholePermissionServiceMock.Object) { ControllerContext = GetControllerContextAdmin() };

        var exportMethods = GetExportMethods();
        Assert.AreEqual(4, exportMethods.Count);

        foreach (var method in exportMethods)
        {
            var result = await InvokeExportMethodAsync(method, [OtherTestBoreholeId]);

            var badRequestResult = result as BadRequestObjectResult;
            Assert.IsNotNull(badRequestResult, $"Method {method.Name} did not return BadRequestObjectResult");
            Assert.AreEqual("The user lacks permissions to export the borehole(s).", badRequestResult.Value);
        }
    }

    private static List<MethodInfo> GetExportMethods()
    {
        return typeof(BoreholeExportController)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(m => !m.IsConstructor && m.Name.Contains("export", StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    /// <summary>
    /// Invokes an export method with <paramref name="ids"/>. The export methods take the borehole ids (all but the
    /// GeoPackage export as a request body), and some a cancellation token as well.
    /// </summary>
    private async Task<object?> InvokeExportMethodAsync(MethodInfo method, List<int> ids)
    {
        var arguments = method.GetParameters()
            .Select(parameter => parameter.ParameterType switch
            {
                Type type when type == typeof(CancellationToken) => (object)CancellationToken.None,
                Type type when type == typeof(BoreholeExportRequest) => new BoreholeExportRequest { Ids = ids },
                Type type when type == typeof(BoreholeJsonExportRequest) => new BoreholeJsonExportRequest { Ids = ids },
                _ => ids,
            })
            .ToArray();

        var resultTask = method.Invoke(controller, arguments) as Task;
        await resultTask.ConfigureAwait(false);

        return (resultTask as dynamic).Result;
    }

    private static void AssertEntitiesEqualByIncludeInExportAttribute(object? expected, object? actual, ISet<object?> visited, bool ignoreNonImportableProps = false)
    {
        if (expected == null && actual == null) return;

        // Prevent infinite recursion in case of cycles in the object graph.
        if (visited.Contains(expected))
        {
            return;
        }

        visited.Add(expected);

        var type = expected!.GetType();
        Assert.AreEqual(type, actual!.GetType(), "Entity types do not match.");

        foreach (var prop in GetComparedProperties(type, ignoreNonImportableProps))
        {
            var expectedValue = prop.GetValue(expected);
            var actualValue = prop.GetValue(actual);

            AssertPropertyEqual(prop, expectedValue, actualValue, visited, ignoreNonImportableProps);
        }
    }

    private static IEnumerable<PropertyInfo> GetExportProperties(Type type)
    {
        return type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.GetCustomAttribute<Json.IncludeInExportAttribute>() != null);
    }

    private static IEnumerable<PropertyInfo> GetComparedProperties(Type type, bool ignoreNonImportableProps)
    {
        string[] nonImportableProps = ["Created", "Updated", "Id", "BoreholeId", "StratigraphyId", "LithologyId", "LithostratigraphyId", "CompletionId", "ChronostratigraphyId", "CasingId", "LogRunId"];
        return GetExportProperties(type).Where(p => !ignoreNonImportableProps || !nonImportableProps.Contains(p.Name));
    }

    private static void AssertPropertyEqual(PropertyInfo prop, object? expectedValue, object? actualValue, ISet<object?> visited, bool ignoreNonImportableProps = false)
    {
        if (expectedValue == null && actualValue == null) return;

        var propertyType = prop.PropertyType;

        if (IsDateTime(propertyType))
        {
            AssertDateTimeEqual(prop, expectedValue, actualValue);
            return;
        }

        if (IsCollectionType(propertyType))
        {
            AssertCollectionEqual(prop, expectedValue, actualValue, visited, ignoreNonImportableProps);
            return;
        }

        if (!IsComplexType(propertyType))
        {
            Assert.AreEqual(expectedValue, actualValue, $"Property {prop.Name} differs between original and exported entity.");
            return;
        }

        // Complex nested entity: compare recursively.
        AssertEntitiesEqualByIncludeInExportAttribute(expectedValue, actualValue, visited, ignoreNonImportableProps);
    }

    private static bool IsDateTime(Type propertyType)
    {
        return propertyType == typeof(DateTime) || propertyType == typeof(DateTime?);
    }

    private static bool IsCollectionType(Type propertyType)
    {
        return typeof(System.Collections.IEnumerable).IsAssignableFrom(propertyType) && propertyType != typeof(string);
    }

    private static bool IsComplexType(Type propertyType)
    {
        return propertyType.IsClass && propertyType != typeof(string);
    }

    private static void AssertDateTimeEqual(PropertyInfo prop, object? expectedValue, object? actualValue)
    {
        var expectedDate = (DateTime?)expectedValue;
        var actualDate = (DateTime?)actualValue;

        Assert.AreEqual(expectedDate?.ToUniversalTime().ToString(), actualDate?.ToUniversalTime().ToString(), $"Date Property {prop.Name} differs between original and exported entity.");
    }

    private static void AssertCollectionEqual(PropertyInfo prop, object? expectedValue, object? actualValue, ISet<object?> visited, bool ignoreNonImportableProps = false)
    {
        if (expectedValue == null && actualValue == null) return;
        var expectedEnumerable = ((System.Collections.IEnumerable?)expectedValue)?.Cast<object?>().ToList();
        var actualEnumerable = ((System.Collections.IEnumerable?)actualValue)?.Cast<object?>().ToList();

        var expectedNullOrEmpty = expectedEnumerable == null || expectedEnumerable.Count == 0;
        var actualNullOrEmpty = actualEnumerable == null || actualEnumerable.Count == 0;

        if (expectedNullOrEmpty && actualNullOrEmpty)
        {
            return;
        }

        Assert.IsNotNull(expectedEnumerable, $"Expected collection for property {prop.Name} is null.");
        Assert.IsNotNull(actualEnumerable, $"Actual collection for property {prop.Name} is null.");
        Assert.AreEqual(expectedEnumerable!.Count, actualEnumerable!.Count, $"Collection size for property {prop.Name} differs between expected and actual entity.");

        var expectedCollectionType = expectedEnumerable.FirstOrDefault()?.GetType()?.Name ?? "Unknown";
        var actualCollectionType = actualEnumerable.FirstOrDefault()?.GetType()?.Name ?? "Unknown";

        Assert.AreEqual(expectedCollectionType, actualCollectionType, "Entity types do not match.");

        for (var i = 0; i < expectedEnumerable.Count; i++)
        {
            var expectedItem = expectedEnumerable[i];
            var actualItem = actualEnumerable[i];

            if (expectedItem == null && actualItem == null)
            {
                continue;
            }

            // Recursively compare each collection element, so nested entities are checked.
            AssertEntitiesEqualByIncludeInExportAttribute(expectedItem, actualItem, visited, ignoreNonImportableProps);
        }
    }

    [TestMethod]
    public async Task DownloadCsvWritesCoreRepositoryStoredAndSourceTypes()
    {
        var sourceTypeIds = await context.Codelists
            .Where(c => c.Schema == BoreholeSchemas.SourceTypeSchema)
            .OrderBy(c => c.Order)
            .Select(c => c.Id)
            .ToListAsync();

        var withTypes = new Borehole { OriginalName = "CORESTORE_CSV_TYPES", WorkgroupId = 1, CoreRepositoryStored = true };
        withTypes.SyncSourceTypeCodes(new[] { sourceTypeIds[2], sourceTypeIds[0] });
        var withoutTypes = new Borehole { OriginalName = "CORESTORE_CSV_NONE", WorkgroupId = 1, CoreRepositoryStored = null };
        context.AddRange(withTypes, withoutTypes);
        await context.SaveChangesAsync();

        var result = await controller.ExportCsvAsync(new BoreholeExportRequest { Ids = [withTypes.Id, withoutTypes.Id] }, CancellationToken.None) as StreamedCsvResult;
        Assert.IsNotNull(result);
        var records = GetRecordsFromFileContent(await ExecuteCsvResultAsync(result));

        var headers = ((IDictionary<string, object>)records[0]).Keys.ToList();
        var nationalInterestIndex = headers.IndexOf(nameof(Borehole.NationalInterest));
        Assert.AreEqual(nameof(Borehole.CoreRepositoryStored), headers[nationalInterestIndex + 1]);
        Assert.AreEqual(nameof(BoreholeImport.SourceTypeIds), headers[nationalInterestIndex + 2]);

        var first = records.Single(r => r.Id == withTypes.Id.ToString(CultureInfo.InvariantCulture));
        Assert.AreEqual("True", first.CoreRepositoryStored);
        Assert.AreEqual($"{sourceTypeIds[0]},{sourceTypeIds[2]}", first.SourceTypeIds);

        var second = records.Single(r => r.Id == withoutTypes.Id.ToString(CultureInfo.InvariantCulture));
        Assert.AreEqual("", second.CoreRepositoryStored);
        Assert.AreEqual("", second.SourceTypeIds);
    }

    private static List<dynamic> GetRecordsFromFileContent(byte[] fileContent)
    {
        var memoryStream = new MemoryStream(fileContent);
        var reader = new StreamReader(memoryStream);
        var csv = new CsvReader(reader, CsvConfigHelper.CsvWriteConfig);
        return csv.GetRecords<dynamic>().ToList();
    }

    private static void PopulateCodelistCollectionsFromJoinTables(Borehole newBorehole)
    {
        // Make sure all CodelistId collections are populated so they can be compared, to the export.
        newBorehole.MapSourceTypeCodelistIds();
        foreach (var strat in newBorehole.Stratigraphies ?? [])
        {
            foreach (var lithology in strat.Lithologies)
            {
                lithology.RockConditionCodelistIds = lithology.LithologyRockConditionCodes?.Select(c => c.CodelistId).ToList();
                lithology.UscsTypeCodelistIds = lithology.LithologyUscsTypeCodes?.Select(c => c.CodelistId).ToList();
                lithology.TextureMetaCodelistIds = lithology.LithologyTextureMetaCodes?.Select(c => c.CodelistId).ToList();

                foreach (var lithologyDescription in lithology.LithologyDescriptions)
                {
                    lithologyDescription.ComponentUnconOrganicCodelistIds = lithologyDescription.LithologyDescriptionComponentUnconOrganicCodes?.Select(c => c.CodelistId).ToList();
                    lithologyDescription.ComponentConParticleCodelistIds = lithologyDescription.LithologyDescriptionComponentConParticleCodes?.Select(c => c.CodelistId).ToList();
                    lithologyDescription.ComponentUnconDebrisCodelistIds = lithologyDescription.LithologyDescriptionComponentUnconDebrisCodes?.Select(c => c.CodelistId).ToList();
                    lithologyDescription.GrainShapeCodelistIds = lithologyDescription.LithologyDescriptionGrainShapeCodes?.Select(c => c.CodelistId).ToList();
                    lithologyDescription.GrainAngularityCodelistIds = lithologyDescription.LithologyDescriptionGrainAngularityCodes?.Select(c => c.CodelistId).ToList();
                    lithologyDescription.LithologyUnconDebrisCodelistIds = lithologyDescription.LithologyDescriptionLithologyUnconDebrisCodes?.Select(c => c.CodelistId).ToList();
                    lithologyDescription.ComponentConMineralCodelistIds = lithologyDescription.LithologyDescriptionComponentConMineralCodes?.Select(c => c.CodelistId).ToList();
                    lithologyDescription.StructureSynGenCodelistIds = lithologyDescription.LithologyDescriptionStructureSynGenCodes?.Select(c => c.CodelistId).ToList();
                    lithologyDescription.StructurePostGenCodelistIds = lithologyDescription.LithologyDescriptionStructurePostGenCodes?.Select(c => c.CodelistId).ToList();
                }
            }
        }

        foreach (var logrun in newBorehole.LogRuns ?? [])
        {
            foreach (var logFile in logrun.LogFiles ?? [])
            {
                logFile.ToolTypeCodelistIds = logFile.LogFileToolTypeCodes?.Select(c => c.CodelistId).ToList();
            }
        }

        foreach (var observation in newBorehole.Observations ?? [])
        {
            if (observation.Type == ObservationType.Hydrotest)
            {
                var hydroTest = observation as Hydrotest;
                hydroTest.EvaluationMethodCodelistIds = hydroTest.HydrotestEvaluationMethodCodes?.Select(c => c.CodelistId).ToList();
                hydroTest.FlowDirectionCodelistIds = hydroTest.HydrotestFlowDirectionCodes?.Select(c => c.CodelistId).ToList();
                hydroTest.KindCodelistIds = hydroTest.HydrotestKindCodes?.Select(c => c.CodelistId).ToList();
            }
        }
    }

    private static void ReorderBoreholeForComparison(Borehole borehole)
    {
        borehole.Observations = borehole.Observations?.Where(o => o.Type != ObservationType.None).ToList();

        // The database returns child rows in no particular order, and the order can differ between two reads.
        SortExportedCollections(borehole, new HashSet<object>(ReferenceEqualityComparer.Instance));
    }

    private static void SortExportedCollections(object entity, ISet<object> visited)
    {
        if (!visited.Add(entity)) return;

        foreach (var prop in GetExportProperties(entity.GetType()))
        {
            var value = prop.GetValue(entity);
            if (value == null || value is string) continue;

            if (IsCollectionType(prop.PropertyType))
            {
                var sortedItems = SortByContent((System.Collections.IEnumerable)value, prop.PropertyType);
                prop.SetValue(entity, sortedItems);
                foreach (var item in sortedItems.OfType<object>().Where(item => IsComplexType(item.GetType())))
                {
                    SortExportedCollections(item, visited);
                }
            }
            else if (IsComplexType(value.GetType()))
            {
                SortExportedCollections(value, visited);
            }
        }
    }

    private static System.Collections.IList SortByContent(System.Collections.IEnumerable items, Type collectionType)
    {
        var listType = typeof(List<>).MakeGenericType(collectionType.GetGenericArguments().Single());
        var sortedItems = (System.Collections.IList?)Activator.CreateInstance(listType) ?? throw new InvalidOperationException($"Could not create a {listType.Name}.");
        foreach (var item in items.Cast<object?>().OrderBy(GetSortKey, StringComparer.Ordinal))
        {
            sortedItems.Add(item);
        }

        return sortedItems;
    }

    // The key joins the item's exported scalar values. It leaves out ids and change tracking, which differ after a reimport,
    // so a borehole and its reimported copy list their children in the same order.
    private static string GetSortKey(object? item)
    {
        if (item == null || !IsComplexType(item.GetType()))
        {
            return FormatSortKeyValue(item);
        }

        var scalarValues = GetComparedProperties(item.GetType(), ignoreNonImportableProps: true)
            .Where(p => !IsCollectionType(p.PropertyType) && !IsComplexType(p.PropertyType))
            .Select(p => FormatSortKeyValue(p.GetValue(item)));
        return string.Join('\u001F', scalarValues);
    }

    // Dates are formatted like AssertDateTimeEqual compares them.
    private static string FormatSortKeyValue(object? value) => value switch
    {
        null => string.Empty,
        DateTime dateTime => dateTime.ToUniversalTime().ToString(CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty,
    };

    private async Task<Borehole> ExportSingleBoreholeAsync(int boreholeId)
    {
        var response = await controller.ExportJsonAsync(new BoreholeJsonExportRequest { Ids = [boreholeId] }, CancellationToken.None).ConfigureAwait(false);
        JsonResult jsonResult = (JsonResult)response!;
        Assert.IsNotNull(jsonResult.Value);
        List<Borehole> boreholes = (List<Borehole>)jsonResult.Value;
        Assert.AreEqual(1, boreholes.Count);
        return boreholes.Single();
    }

    private Borehole GetBoreholeToAdd()
    {
        return new Borehole
        {
            CreatedById = 3,
            UpdatedById = 3,
            Locked = null,
            LockedById = null,
            WorkgroupId = 1,
            TypeId = 20101003,
            LocationX = 2600000.0,
            PrecisionLocationX = 5,
            LocationY = 1200000.0,
            PrecisionLocationY = 5,
            LocationXLV03 = 600000.0,
            PrecisionLocationXLV03 = 5,
            LocationYLV03 = 200000.0,
            PrecisionLocationYLV03 = 5,
            OriginalReferenceSystemId = SpatialReferenceCodelistId.LV95,
            ElevationZ = 450.5,
            HrsId = 20106001,
            TotalDepth = 100.0,
            RestrictionId = 20111003,
            RestrictionUntil = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(1)),
            NationalInterest = false,
            OriginalName = "BH-257",
            Name = "Borehole 257",
            LocationPrecisionId = 20113002,
            ElevationPrecisionId = null,
            ProjectName = "Project Alpha",
            Country = "CH",
            Canton = "ZH",
            Municipality = "Zurich",
            PurposeId = 22103002,
            StatusId = 22104001,
            DepthPrecisionId = 22108005,
            TopBedrockFreshMd = 10.5,
            TopBedrockWeatheredMd = 8.0,
            HasGroundwater = true,
            Geometry = null,
            Remarks = "Test borehole for project",
            LithologyTopBedrockId = 100000659,
            LithostratigraphyTopBedrockId = 15300259,
            ChronostratigraphyTopBedrockId = 15001141,
            ReferenceElevation = 500.0,
            ReferenceElevationPrecisionId = 20114002,
            ReferenceElevationTypeId = 20117003,
        };
    }
}
