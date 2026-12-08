using BDMS.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BDMS;

[TestClass]
public class BoreholeExtensionsTest
{
    private const int AssigneeUserId = 3;
    private const int SourceWorkgroupId = 1;
    private const int TargetWorkgroupId = 2;

    [TestMethod]
    public void IsWithinPredefinedTolerance()
    {
        var boreholeMaster = new Borehole { TotalDepth = 100, LocationX = 2617360.73, LocationY = 1221773.39, LocationXLV03 = 617360.35, LocationYLV03 = 221773.17 };
        var boreholeWithinSameDepth = new Borehole { TotalDepth = 100, LocationX = 2617360.95, LocationY = 1221773.89, LocationXLV03 = 617360.57, LocationYLV03 = 221773.67 };

        // Only the LV95 coordinates match; the LV03 coordinates are off by more than the tolerance.
        var boreholeWithinLV95Only = new Borehole { TotalDepth = 100, LocationX = 2617360.95, LocationY = 1221773.89, LocationXLV03 = 618000.00, LocationYLV03 = 222000.00 };

        // Only the LV03 coordinates match; the LV95 coordinates are off by more than the tolerance,
        // as happens after the coordinate maintenance task recalculates LV95 from LV03.
        var boreholeWithinLV03Only = new Borehole { TotalDepth = 100, LocationX = 2618000.00, LocationY = 1222000.00, LocationXLV03 = 617360.57, LocationYLV03 = 221773.67 };

        var boreholeWithinNotSameDepth = new Borehole { TotalDepth = 99.9, LocationX = 2617360.95, LocationY = 1221773.89, LocationXLV03 = 617360.57, LocationYLV03 = 221773.67 };
        var boreholeNotWithingSameDepth = new Borehole { TotalDepth = 100, LocationX = 2617333.35, LocationY = 1221764.47, LocationXLV03 = 617332.97, LocationYLV03 = 221764.25 };
        var boreholeNotWithingNotSameDepth = new Borehole { TotalDepth = 100.1, LocationX = 2617333.35, LocationY = 1221764.47, LocationXLV03 = 617332.97, LocationYLV03 = 221764.25 };

        Assert.IsTrue(boreholeMaster.IsWithinPredefinedTolerance([boreholeWithinSameDepth]));
        Assert.IsTrue(boreholeMaster.IsWithinPredefinedTolerance([boreholeWithinLV95Only]));
        Assert.IsTrue(boreholeMaster.IsWithinPredefinedTolerance([boreholeWithinLV03Only]));

        Assert.IsFalse(boreholeMaster.IsWithinPredefinedTolerance([boreholeWithinNotSameDepth]));
        Assert.IsFalse(boreholeMaster.IsWithinPredefinedTolerance([boreholeNotWithingSameDepth]));
        Assert.IsFalse(boreholeMaster.IsWithinPredefinedTolerance([boreholeNotWithingNotSameDepth]));
    }

    [TestMethod]
    public void CompareToWithTolerance()
    {
        Assert.IsTrue(BoreholeExtensions.CompareToWithTolerance(null, null, 0.0));
        Assert.IsTrue(BoreholeExtensions.CompareToWithTolerance(2_100_000.0, 2_099_998.0, 2.0));

        Assert.IsFalse(BoreholeExtensions.CompareToWithTolerance(2_100_000.0, 2_000_098.0, 1.99999));
        Assert.IsFalse(BoreholeExtensions.CompareToWithTolerance(2_100_002.0, 2_000_000.0, 1.99999));
        Assert.IsFalse(BoreholeExtensions.CompareToWithTolerance(2_100_0020.0, 2_000_000.0, 200000));
        Assert.IsFalse(BoreholeExtensions.CompareToWithTolerance(null, 2_000_000.0, 0.0));
        Assert.IsFalse(BoreholeExtensions.CompareToWithTolerance(2_000_000.0, null, 20.0));
    }

    [TestMethod]
    public void ValidateCasingReferences()
    {
        var casingSanBitter = new Casing { Id = 1 };
        var casingBitterLemon = new Casing { Id = 2 };
        var casingMintExtraction = new Casing { Id = 3 };

        var boreholeValidEmptyCasings = BuildBoreholeWithCasings([]);
        var boreholeValidNullCasings = BuildBoreholeWithCasings(null);
        var boreholeValidSingleCasing = BuildBoreholeWithCasings([casingMintExtraction], null, null, casingMintExtraction);
        var boreholeValidCompleteCasings = BuildBoreholeWithCasings([casingSanBitter, casingBitterLemon, casingMintExtraction], casingMintExtraction, casingSanBitter, casingBitterLemon);
        var boreholeMissingMintExtraction = BuildBoreholeWithCasings([casingBitterLemon], casingSanBitter, casingMintExtraction);
        var boreholeMissingSanBitter = BuildBoreholeWithCasings([], casingSanBitter);

        // Validate single borehole
        Assert.IsTrue(boreholeValidEmptyCasings.ValidateCasingReferences());
        Assert.IsTrue(boreholeValidNullCasings.ValidateCasingReferences());
        Assert.IsTrue(boreholeValidSingleCasing.ValidateCasingReferences());
        Assert.IsTrue(boreholeValidCompleteCasings.ValidateCasingReferences());

        Assert.IsFalse(boreholeMissingMintExtraction.ValidateCasingReferences());
        Assert.IsFalse(boreholeMissingSanBitter.ValidateCasingReferences());

        // Validate a list containing multiple boreholes
        Assert.IsTrue(Enumerable.Empty<Borehole>().ValidateCasingReferences());
        Assert.IsTrue(new List<Borehole> { boreholeValidNullCasings, boreholeValidCompleteCasings }.ValidateCasingReferences());

        Assert.IsFalse(new List<Borehole> { boreholeValidEmptyCasings, boreholeMissingMintExtraction }.ValidateCasingReferences());
        Assert.IsFalse(new List<Borehole> { boreholeMissingSanBitter, boreholeMissingMintExtraction }.ValidateCasingReferences());
    }

    [TestMethod]
    public void MoveToWorkgroupMovesBoreholeAndKeepsStatus()
    {
        var borehole = BuildBoreholeInReview();

        borehole.MoveToWorkgroup(TargetWorkgroupId, assignee: null);

        Assert.AreEqual(TargetWorkgroupId, borehole.WorkgroupId);
        Assert.AreEqual(WorkflowStatus.InReview, borehole.Workflow!.Status);
    }

    [TestMethod]
    public void MoveToWorkgroupClearsOnlyTheGeneralCheckmarks()
    {
        var borehole = BuildBoreholeInReview();

        borehole.MoveToWorkgroup(TargetWorkgroupId, assignee: null);

        var workflow = borehole.Workflow!;
        Assert.IsFalse(workflow.ReviewedTabs.General);
        Assert.IsFalse(workflow.PublishedTabs.General);
        Assert.IsTrue(workflow.ReviewedTabs.Location);
        Assert.IsTrue(workflow.PublishedTabs.Location);
        Assert.IsTrue(workflow.ReviewedTabs.Lithology);
    }

    [TestMethod]
    public void MoveToWorkgroupClearsChangesRequestedFlag()
    {
        var borehole = BuildBoreholeInReview();

        borehole.MoveToWorkgroup(TargetWorkgroupId, assignee: null);

        Assert.IsFalse(borehole.Workflow!.HasRequestedChanges);
    }

    [TestMethod]
    public void MoveToWorkgroupWritesNoWorkflowHistoryEntry()
    {
        // The status does not change, so the move is not a workflow change.
        var borehole = BuildBoreholeInReview();

        borehole.MoveToWorkgroup(TargetWorkgroupId, assignee: null);

        Assert.AreEqual(0, borehole.Workflow!.Changes.Count);
    }

    [TestMethod]
    public void MoveToWorkgroupKeepsAssigneeWhoMayEditTheStatusInTarget()
    {
        var assignee = BuildUserWithRoleInTarget(AssigneeUserId, Role.Reviewer);
        var borehole = BuildBoreholeInReview(assignee.Id);

        borehole.MoveToWorkgroup(TargetWorkgroupId, assignee);

        Assert.AreEqual(AssigneeUserId, borehole.Workflow!.AssigneeId);
    }

    [TestMethod]
    public void MoveToWorkgroupRemovesAssigneeWhoCannotEditTheStatusInTarget()
    {
        // A borehole in review needs a reviewer, so an editor in the target workgroup cannot keep the assignment.
        var assignee = BuildUserWithRoleInTarget(AssigneeUserId, Role.Editor);
        var borehole = BuildBoreholeInReview(assignee.Id);

        borehole.MoveToWorkgroup(TargetWorkgroupId, assignee);

        Assert.IsNull(borehole.Workflow!.AssigneeId);
    }

    [TestMethod]
    public void MoveToWorkgroupRemovesAssigneeWithRoleOnlyInSourceWorkgroup()
    {
        var assignee = new User { Id = AssigneeUserId };
        assignee.WorkgroupRoles.Add(new UserWorkgroupRole { WorkgroupId = SourceWorkgroupId, Role = Role.Publisher });
        var borehole = BuildBoreholeInReview(assignee.Id);

        borehole.MoveToWorkgroup(TargetWorkgroupId, assignee);

        Assert.IsNull(borehole.Workflow!.AssigneeId);
    }

    [TestMethod]
    public void MoveToWorkgroupKeepsAdminAssignee()
    {
        var admin = new User { Id = AssigneeUserId, IsAdmin = true };
        var borehole = BuildBoreholeInReview(admin.Id);

        borehole.MoveToWorkgroup(TargetWorkgroupId, admin);

        Assert.AreEqual(AssigneeUserId, borehole.Workflow!.AssigneeId);
    }

    private static Borehole BuildBoreholeInReview(int? assigneeId = null) => new()
    {
        WorkgroupId = SourceWorkgroupId,
        Workflow = new Workflow
        {
            Status = WorkflowStatus.InReview,
            HasRequestedChanges = true,
            AssigneeId = assigneeId,
            ReviewedTabs = new TabStatus { General = true, Location = true, Lithology = true },
            PublishedTabs = new TabStatus { General = true, Location = true },
        },
    };

    private static User BuildUserWithRoleInTarget(int id, Role role)
    {
        var user = new User { Id = id };
        user.WorkgroupRoles.Add(new UserWorkgroupRole { WorkgroupId = TargetWorkgroupId, Role = role });
        return user;
    }

    private static Borehole BuildBoreholeWithCasings(
        IEnumerable<Casing>? casingsInCompletions,
        Casing? casingInInstrumentation = null,
        Casing? casingInBackfill = null,
        Casing? casingInObservation = null)
    {
        return new Borehole
        {
            Completions =
            [
                new Completion
                {
                    Casings = casingsInCompletions?.ToList(),
                    Instrumentations =
                    [
                        new Instrumentation
                        {
                            Casing = casingInInstrumentation,
                            CasingId = casingInInstrumentation?.Id,
                        },
                    ],
                    Backfills =
                    [
                        new Backfill
                        {
                            Casing = casingInBackfill,
                            CasingId = casingInBackfill?.Id,
                        },
                    ],
                },
            ],
            Observations =
            [
                new Observation
                {
                    Casing = casingInObservation,
                    CasingId = casingInObservation?.Id,
                },
            ],
        };
    }
}
