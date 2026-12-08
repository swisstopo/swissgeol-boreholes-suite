using BDMS.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;

namespace BDMS.Services;

[TestClass]
public class BoreholePermissionServiceTest
{
    private const string AdminSubjectId = "sub_admin";
    private const string EditorSubjectId = "sub_editor";
    private const string ReaderSubjectId = "sub_reader";
    private const int AdminUserId = 1;
    private const int EditorUserId = 2;
    private const int DefaultWorkgroupId = 1;

    private readonly DateTime mockNow = new DateTime(2025, 4, 14, 16, 58, 24, DateTimeKind.Utc);

    private BoreholePermissionService boreholePermissionService;
    private BdmsContext context;

    [TestInitialize]
    public void TestInitialize()
    {
        context = ContextFactory.GetTestContext();
        var loggerMock = new Mock<ILogger<BoreholePermissionService>>();
        var timeProviderMock = new Mock<TimeProvider>();
        timeProviderMock.Setup(x => x.GetUtcNow()).Returns(mockNow);

        boreholePermissionService = new BoreholePermissionService(context, loggerMock.Object, timeProviderMock.Object);
    }

    [TestCleanup]
    public async Task TestCleanup()
    {
        await context.DisposeAsync();
    }

    private static User GetEditorUser()
    {
        var editor = new User
        {
            Name = "Editor",
            Id = EditorUserId,
            WorkgroupRoles = { new UserWorkgroupRole { WorkgroupId = DefaultWorkgroupId, Role = Role.Editor } },
        };

        return editor;
    }

    private static User GetPublisherUser()
    {
        var publisher = new User
        {
            Name = "Publisher",
            Id = 5,
            WorkgroupRoles = { new UserWorkgroupRole { WorkgroupId = DefaultWorkgroupId, Role = Role.Publisher } },
        };

        return publisher;
    }

    private static User GetAdminUser() => new User { Name = "Admin", IsAdmin = true };

    private static User GetOtherWorkgroupUser()
    {
        var editor = new User
        {
            Name = "Editor from another Workgroup",
            Id = 70816,
            WorkgroupRoles = { new UserWorkgroupRole { WorkgroupId = 613, Role = Role.Editor } },
        };

        return editor;
    }

    [TestMethod]
    public void BoreholeInEditing()
    {
        var borehole = new Borehole
        {
            Name = "Borehole in editing",
            WorkgroupId = DefaultWorkgroupId,
            Workflow = new Workflow { Id = 1, Status = WorkflowStatus.Draft },
        };

        Assert.IsFalse(boreholePermissionService.CanViewBorehole(new User(), borehole));
        Assert.IsFalse(boreholePermissionService.CanViewBorehole(GetOtherWorkgroupUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanViewBorehole(GetEditorUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanViewBorehole(GetPublisherUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanViewBorehole(GetAdminUser(), borehole));

        // Check if user can edit borehole
        Assert.IsFalse(boreholePermissionService.CanEditBorehole(new User(), borehole));
        Assert.IsFalse(boreholePermissionService.CanEditBorehole(GetOtherWorkgroupUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanEditBorehole(GetEditorUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanEditBorehole(GetPublisherUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanEditBorehole(GetAdminUser(), borehole));

        // Check if user can manage borehole
        Assert.IsFalse(boreholePermissionService.CanManageBorehole(new User(), borehole));
        Assert.IsFalse(boreholePermissionService.CanManageBorehole(GetOtherWorkgroupUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanManageBorehole(GetEditorUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanManageBorehole(GetPublisherUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanManageBorehole(GetAdminUser(), borehole));
    }

    [TestMethod]
    public void BoreholeInPublishing()
    {
        var borehole = new Borehole
        {
            Name = "Borehole in publication",
            WorkgroupId = DefaultWorkgroupId,
            Workflow = new Workflow
            {
                Id = 4,
                Status = WorkflowStatus.Published,
            },
        };

        Assert.IsFalse(boreholePermissionService.CanViewBorehole(new User(), borehole));
        Assert.IsFalse(boreholePermissionService.CanViewBorehole(GetOtherWorkgroupUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanViewBorehole(GetEditorUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanViewBorehole(GetPublisherUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanViewBorehole(GetAdminUser(), borehole));

        // Check if user can edit borehole
        Assert.IsFalse(boreholePermissionService.CanEditBorehole(new User(), borehole));
        Assert.IsFalse(boreholePermissionService.CanEditBorehole(GetOtherWorkgroupUser(), borehole));
        Assert.IsFalse(boreholePermissionService.CanEditBorehole(GetEditorUser(), borehole));
        Assert.IsFalse(boreholePermissionService.CanEditBorehole(GetPublisherUser(), borehole));
        Assert.IsFalse(boreholePermissionService.CanEditBorehole(GetAdminUser(), borehole));

        // Check if user can manage borehole
        Assert.IsFalse(boreholePermissionService.CanManageBorehole(new User(), borehole));
        Assert.IsFalse(boreholePermissionService.CanManageBorehole(GetOtherWorkgroupUser(), borehole));
        Assert.IsFalse(boreholePermissionService.CanManageBorehole(GetEditorUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanManageBorehole(GetPublisherUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanManageBorehole(GetAdminUser(), borehole));
    }

    [TestMethod]
    public void BoreholeLocked()
    {
        var editor = GetEditorUser();

        var editor2 = GetEditorUser();
        editor2.Id = 42;

        var borehole = new Borehole
        {
            Name = "Borehole locked by Editor",
            WorkgroupId = DefaultWorkgroupId,
            Workflow = new Workflow { Id = 93298, Status = WorkflowStatus.Draft },
            Locked = mockNow.AddMinutes(-1),
            LockedById = editor.Id,
        };

        Assert.IsFalse(boreholePermissionService.CanViewBorehole(new User(), borehole));
        Assert.IsFalse(boreholePermissionService.CanViewBorehole(GetOtherWorkgroupUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanViewBorehole(editor, borehole));
        Assert.IsTrue(boreholePermissionService.CanViewBorehole(editor2, borehole));
        Assert.IsTrue(boreholePermissionService.CanViewBorehole(GetPublisherUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanViewBorehole(GetAdminUser(), borehole));

        Assert.IsFalse(boreholePermissionService.CanEditBorehole(new User(), borehole));
        Assert.IsFalse(boreholePermissionService.CanEditBorehole(GetOtherWorkgroupUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanEditBorehole(editor, borehole));
        Assert.IsFalse(boreholePermissionService.CanEditBorehole(editor2, borehole));
        Assert.IsFalse(boreholePermissionService.CanEditBorehole(GetPublisherUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanEditBorehole(GetAdminUser(), borehole));
    }

    [TestMethod]
    public void BoreholeLockExpired()
    {
        var borehole = new Borehole
        {
            Name = "Borehole locked by Admin a day ago",
            WorkgroupId = DefaultWorkgroupId,
            Workflow = new Workflow { Id = 74028, Status = WorkflowStatus.Draft },
            Locked = mockNow.AddMinutes(-(BoreholePermissionService.LockTimeoutInMinutes + 1)),
            LockedById = AdminUserId,
        };

        Assert.IsFalse(boreholePermissionService.CanViewBorehole(new User(), borehole));
        Assert.IsFalse(boreholePermissionService.CanViewBorehole(GetOtherWorkgroupUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanViewBorehole(GetEditorUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanViewBorehole(GetPublisherUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanViewBorehole(GetAdminUser(), borehole));

        Assert.IsFalse(boreholePermissionService.CanEditBorehole(new User(), borehole));
        Assert.IsFalse(boreholePermissionService.CanEditBorehole(GetOtherWorkgroupUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanEditBorehole(GetEditorUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanEditBorehole(GetPublisherUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanEditBorehole(GetAdminUser(), borehole));
    }

    [TestMethod]
    public void BoreholeWithNullWorkflows()
    {
        var borehole = new Borehole
        {
            Name = "Borehole without workflows",
            WorkgroupId = DefaultWorkgroupId,
        };

        Assert.IsFalse(boreholePermissionService.CanViewBorehole(GetOtherWorkgroupUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanViewBorehole(GetEditorUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanViewBorehole(GetAdminUser(), borehole));

        Assert.IsFalse(boreholePermissionService.CanEditBorehole(GetOtherWorkgroupUser(), borehole));
        Assert.IsFalse(boreholePermissionService.CanEditBorehole(GetEditorUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanEditBorehole(GetAdminUser(), borehole));
    }

    [TestMethod]
    public void BoreholeWithoutWorkgroupId()
    {
        var borehole = new Borehole
        {
            Name = "Borehole without workgroupId",
        };

        Assert.IsFalse(boreholePermissionService.CanViewBorehole(GetOtherWorkgroupUser(), borehole));
        Assert.IsFalse(boreholePermissionService.CanViewBorehole(GetEditorUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanViewBorehole(GetAdminUser(), borehole));

        Assert.IsFalse(boreholePermissionService.CanEditBorehole(GetOtherWorkgroupUser(), borehole));
        Assert.IsFalse(boreholePermissionService.CanEditBorehole(GetEditorUser(), borehole));
        Assert.IsTrue(boreholePermissionService.CanEditBorehole(GetAdminUser(), borehole));
    }

    [TestMethod]
    public async Task CanEditBoreholeAsyncWithUserNotSet()
    {
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () => await boreholePermissionService.CanEditBoreholeAsync(null, null));
    }

    [TestMethod]
    public async Task CanEditBoreholeAsyncWithUnknownUser()
    {
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () => await boreholePermissionService.CanEditBoreholeAsync("NON-EXISTENT-NAME", null));
    }

    [TestMethod]
    public async Task CanEditBoreholeAsyncWithUnknownBorehole()
    {
        Assert.IsFalse(await boreholePermissionService.CanEditBoreholeAsync(EditorSubjectId, null));
    }

    [TestMethod]
    public async Task CanEditBoreholeAsync()
    {
        var borehole = await context.Boreholes.FirstAsync();
        Assert.IsFalse(await boreholePermissionService.CanEditBoreholeAsync(ReaderSubjectId, borehole.Id));
    }

    [TestMethod]
    public async Task CanViewBoreholeAsyncWithUserNotSet()
        => await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () => await boreholePermissionService.CanViewBoreholeAsync(null, null));

    [TestMethod]
    public async Task CanViewBoreholeAsyncWithUnknownUser()
        => await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () => await boreholePermissionService.CanViewBoreholeAsync("NON-EXISTENT-NAME", null));

    [TestMethod]
    public async Task CanViewBoreholeAsyncWithUnknownBorehole()
        => Assert.IsFalse(await boreholePermissionService.CanViewBoreholeAsync(EditorSubjectId, null));

    [TestMethod]
    public async Task CanViewBoreholeAsync()
    {
        var borehole = await context.Boreholes.FirstAsync();
        Assert.IsTrue(await boreholePermissionService.CanViewBoreholeAsync(ReaderSubjectId, borehole.Id));
    }

    [TestMethod]
    public async Task GetBoreholeIdsUserCannotViewAsyncReturnsBoreholesOutsideTheUsersWorkgroups()
    {
        var hiddenBorehole = await AddBoreholeInWorkgroupWithoutReaderAsync();
        var visibleBorehole = await context.Boreholes.FirstAsync();

        var deniedIds = await boreholePermissionService.GetBoreholeIdsUserCannotViewAsync(ReaderSubjectId, [visibleBorehole.Id, hiddenBorehole.Id]);

        CollectionAssert.AreEqual(new[] { hiddenBorehole.Id }, deniedIds.ToArray());
    }

    [TestMethod]
    public async Task GetBoreholeIdsUserCannotViewAsyncReturnsNothingForAdmin()
    {
        var hiddenBorehole = await AddBoreholeInWorkgroupWithoutReaderAsync();

        var deniedIds = await boreholePermissionService.GetBoreholeIdsUserCannotViewAsync(AdminSubjectId, [hiddenBorehole.Id]);

        Assert.AreEqual(0, deniedIds.Count);
    }

    [TestMethod]
    public async Task GetBoreholeIdsUserCannotViewAsyncReturnsEachDeniedIdOnce()
    {
        var hiddenBorehole = await AddBoreholeInWorkgroupWithoutReaderAsync();
        var visibleBorehole = await context.Boreholes.FirstAsync();

        var deniedIds = await boreholePermissionService.GetBoreholeIdsUserCannotViewAsync(ReaderSubjectId, [hiddenBorehole.Id, visibleBorehole.Id, hiddenBorehole.Id, visibleBorehole.Id]);

        CollectionAssert.AreEqual(new[] { hiddenBorehole.Id }, deniedIds.ToArray());
    }

    [TestMethod]
    public async Task GetBoreholeIdsUserCannotViewAsyncDeniesBoreholesThatDoNotExist()
    {
        var missingBoreholeId = await context.Boreholes.MaxAsync(b => b.Id) + 1;

        var deniedIds = await boreholePermissionService.GetBoreholeIdsUserCannotViewAsync(AdminSubjectId, [missingBoreholeId]);

        CollectionAssert.AreEqual(new[] { missingBoreholeId }, deniedIds.ToArray());
    }

    [TestMethod]
    public async Task GetBoreholeIdsUserCannotViewAsyncWithoutIdsReturnsNothing()
    {
        var deniedIds = await boreholePermissionService.GetBoreholeIdsUserCannotViewAsync(ReaderSubjectId, []);

        Assert.AreEqual(0, deniedIds.Count);
    }

    [TestMethod]
    public async Task GetBoreholeIdsUserCannotViewAsyncWithUnknownUser()
        => await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () => await boreholePermissionService.GetBoreholeIdsUserCannotViewAsync("NON-EXISTENT-NAME", [1]));

    private async Task<Borehole> AddBoreholeInWorkgroupWithoutReaderAsync()
    {
        var workgroup = new Workgroup { Name = "WORKGROUP_WITHOUT_READER" };
        context.Workgroups.Add(workgroup);
        await context.SaveChangesAsync();

        var borehole = new Borehole { WorkgroupId = workgroup.Id };
        context.Boreholes.Add(borehole);
        await context.SaveChangesAsync();
        return borehole;
    }

    [TestMethod]
    public void HasUserRoleOnWorkgroupNullUser()
    {
        Assert.ThrowsExactly<NullReferenceException>(() => boreholePermissionService.HasUserRoleOnWorkgroup(null, 1, Role.Editor));
    }

    [TestMethod]
    public void HasUserRoleOnWorkgroupNullWorkgroup()
    {
        Assert.IsFalse(boreholePermissionService.HasUserRoleOnWorkgroup(new User(), null, Role.Editor));
    }

    [TestMethod]
    public void HasUserRoleOnWorkgroupNoWorkgroups()
    {
        var userWithoutWorkgroups = new User();
        Assert.AreEqual(0, userWithoutWorkgroups.WorkgroupRoles.Count);

        Assert.IsFalse(boreholePermissionService.HasUserRoleOnWorkgroup(userWithoutWorkgroups, 1, Role.Editor));
    }

    [TestMethod]
    public void HasUserRoleOnWorkgroupNotPartOfWorkgroup()
    {
        var user = new User
        {
            WorkgroupRoles = { new UserWorkgroupRole { WorkgroupId = 2, Role = Role.Editor } },
        };

        Assert.IsFalse(boreholePermissionService.HasUserRoleOnWorkgroup(user, 1, Role.Editor));
    }

    [TestMethod]
    public void HasUserRoleOnWorkgroupWrongRole()
    {
        var user = new User
        {
            WorkgroupRoles = { new UserWorkgroupRole { WorkgroupId = 1, Role = Role.Reader } },
        };

        Assert.IsFalse(boreholePermissionService.HasUserRoleOnWorkgroup(user, 1, Role.Editor));
    }

    [TestMethod]
    public void HasUserRoleOnWorkgroup()
    {
        var user = new User
        {
            WorkgroupRoles = { new UserWorkgroupRole { WorkgroupId = 1, Role = Role.Editor } },
        };

        Assert.IsTrue(boreholePermissionService.HasUserRoleOnWorkgroup(user, 1, Role.Editor));
    }

    [TestMethod]
    public void HasUserRoleOnWorkgroupAdminUser()
    {
        var user = new User { IsAdmin = true };

        Assert.IsTrue(boreholePermissionService.HasUserRoleOnWorkgroup(user, 1, Role.Editor));
    }

    [TestMethod]
    public async Task HasUserRoleOnWorkgroupAsync()
    {
        Assert.IsTrue(await boreholePermissionService.HasUserRoleOnWorkgroupAsync(AdminSubjectId, DefaultWorkgroupId, Role.Editor));
    }

    [TestMethod]
    public void CanMoveDraftIntoWorkgroupWhereUserIsEditor()
    {
        var borehole = BuildBoreholeOutsideDefaultWorkgroup(WorkflowStatus.Draft);

        Assert.IsTrue(BoreholePermissionService.CanMoveBoreholeIntoWorkgroup(GetEditorUser(), borehole, DefaultWorkgroupId));
    }

    [TestMethod]
    public void CannotMoveBoreholeInReviewIntoWorkgroupWhereUserIsOnlyEditor()
    {
        var borehole = BuildBoreholeOutsideDefaultWorkgroup(WorkflowStatus.InReview);

        Assert.IsFalse(BoreholePermissionService.CanMoveBoreholeIntoWorkgroup(GetEditorUser(), borehole, DefaultWorkgroupId));
    }

    [TestMethod]
    public void CanMoveBoreholeInReviewIntoWorkgroupWhereUserIsReviewer()
    {
        var reviewer = new User
        {
            Name = "Reviewer",
            WorkgroupRoles = { new UserWorkgroupRole { WorkgroupId = DefaultWorkgroupId, Role = Role.Reviewer } },
        };
        var borehole = BuildBoreholeOutsideDefaultWorkgroup(WorkflowStatus.InReview);

        Assert.IsTrue(BoreholePermissionService.CanMoveBoreholeIntoWorkgroup(reviewer, borehole, DefaultWorkgroupId));
    }

    [TestMethod]
    public void CanMoveBoreholeWithoutWorkflowLikeADraft()
    {
        var borehole = BuildBoreholeOutsideDefaultWorkgroup(status: null);

        Assert.IsTrue(BoreholePermissionService.CanMoveBoreholeIntoWorkgroup(GetEditorUser(), borehole, DefaultWorkgroupId));
    }

    [TestMethod]
    public void CannotMoveBoreholeIntoWorkgroupWhereUserHasNoRole()
    {
        var borehole = BuildBoreholeOutsideDefaultWorkgroup(WorkflowStatus.Draft);

        Assert.IsFalse(BoreholePermissionService.CanMoveBoreholeIntoWorkgroup(GetOtherWorkgroupUser(), borehole, DefaultWorkgroupId));
    }

    [TestMethod]
    public void AdminCanMoveBoreholeIntoAnyWorkgroup()
    {
        var borehole = BuildBoreholeOutsideDefaultWorkgroup(WorkflowStatus.InReview);

        Assert.IsTrue(BoreholePermissionService.CanMoveBoreholeIntoWorkgroup(GetAdminUser(), borehole, 99));
    }

    [TestMethod]
    public async Task GetBoreholeIdsUserCannotMoveAsyncReturnsBoreholesWhoseStatusNeedsAHigherRole()
    {
        // The test database may give the editor test user other roles, so make it an editor in the default workgroup only.
        var editorRoles = await context.UserWorkgroupRoles.Where(r => r.UserId == EditorUserId).ToListAsync();
        context.UserWorkgroupRoles.RemoveRange(editorRoles);
        await context.SaveChangesAsync();
        context.UserWorkgroupRoles.Add(new UserWorkgroupRole { UserId = EditorUserId, WorkgroupId = DefaultWorkgroupId, Role = Role.Editor });

        var boreholes = await context.Boreholes
            .Include(b => b.Workflow)
            .Where(b => b.Workflow != null)
            .OrderBy(b => b.Id)
            .Take(2)
            .ToListAsync();
        boreholes[0].Workflow.Status = WorkflowStatus.Draft;
        boreholes[1].Workflow.Status = WorkflowStatus.InReview;
        await context.SaveChangesAsync();

        var unmovableIds = await boreholePermissionService.GetBoreholeIdsUserCannotMoveAsync(
            EditorSubjectId,
            [boreholes[0].Id, boreholes[1].Id],
            DefaultWorkgroupId);

        CollectionAssert.AreEqual(new[] { boreholes[1].Id }, unmovableIds.ToArray());
    }

    private static Borehole BuildBoreholeOutsideDefaultWorkgroup(WorkflowStatus? status) => new()
    {
        Name = "Borehole to move",
        WorkgroupId = 2,
        Workflow = status is null ? null : new Workflow { Status = status.Value },
    };
}
