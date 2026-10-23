using HousingApp.Domain.Enums;
using HousingApp.Infrastructure.Authorization;
using HousingApp.Infrastructure.Data;
using HousingApp.Infrastructure.Data.Seed;
using Microsoft.EntityFrameworkCore;

namespace HousingApp.Tests.Authorization;

public class AssignmentAuthorizationServiceTests
{
    private static HousingDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<HousingDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        var context = new HousingDbContext(options);
        context.Database.EnsureCreated();
        DevelopmentSeedData.Seed(context);
        return context;
    }

    [Theory]
    [InlineData(false, UserRole.RA)]
    [InlineData(true, UserRole.Student)]
    public async Task Stale_ra_identity_cannot_use_assignment_helpers(bool active, UserRole currentRole)
    {
        await using var context = CreateContext();
        var ra = await context.UsersSet.SingleAsync(u => u.Id == DevelopmentSeedIds.RaNorthAId);
        ra.IsActive = active;
        ra.Role = currentRole;
        await context.SaveChangesAsync();
        var service = new AssignmentAuthorizationService(context);
        Assert.False(await service.HasActiveRaSectionAssignmentAsync(ra.Id, DevelopmentSeedIds.NorthSectionAId));
        Assert.Empty(await service.GetActiveRaSectionIdsAsync(ra.Id));
        Assert.False(await service.CanAccessSectionAsync(ra.Id, UserRole.RA, DevelopmentSeedIds.NorthSectionAId));
        Assert.False(await service.CanAccessSupplyRequestAsync(ra.Id, UserRole.RA, DevelopmentSeedIds.SampleRequest1Id));
        Assert.False(await service.CanAccessSectionAsync(ra.Id, UserRole.HousingAdmin, DevelopmentSeedIds.SouthSectionBId));
    }

    [Fact]
    public async Task Student_with_active_assignment_can_access_own_section()
    {
        await using var context = CreateContext();
        var service = new AssignmentAuthorizationService(context);

        var allowed = await service.CanAccessSectionAsync(
            DevelopmentSeedIds.Student1Id,
            UserRole.Student,
            DevelopmentSeedIds.NorthSectionAId);

        Assert.True(allowed);
    }

    [Fact]
    public async Task Student_cannot_access_unassigned_section()
    {
        await using var context = CreateContext();
        var service = new AssignmentAuthorizationService(context);

        var allowed = await service.CanAccessSectionAsync(
            DevelopmentSeedIds.Student1Id,
            UserRole.Student,
            DevelopmentSeedIds.SouthSectionBId);

        Assert.False(allowed);
    }

    [Fact]
    public async Task RA_can_access_assigned_section_only()
    {
        await using var context = CreateContext();
        var service = new AssignmentAuthorizationService(context);

        Assert.True(await service.CanAccessSectionAsync(
            DevelopmentSeedIds.RaNorthAId,
            UserRole.RA,
            DevelopmentSeedIds.NorthSectionAId));

        Assert.False(await service.CanAccessSectionAsync(
            DevelopmentSeedIds.RaNorthAId,
            UserRole.RA,
            DevelopmentSeedIds.SouthSectionBId));
    }

    [Fact]
    public async Task RD_can_access_sections_in_assigned_residence_halls()
    {
        await using var context = CreateContext();
        var service = new AssignmentAuthorizationService(context);

        Assert.True(await service.CanAccessSectionAsync(
            DevelopmentSeedIds.RdId,
            UserRole.RD,
            DevelopmentSeedIds.NorthSectionBId));

        Assert.True(await service.CanAccessSectionAsync(
            DevelopmentSeedIds.RdId,
            UserRole.RD,
            DevelopmentSeedIds.SouthSectionAId));
    }

    [Fact]
    public async Task HousingAdmin_can_access_any_section()
    {
        await using var context = CreateContext();
        var service = new AssignmentAuthorizationService(context);

        Assert.True(await service.CanAccessSectionAsync(
            DevelopmentSeedIds.HousingAdminId,
            UserRole.HousingAdmin,
            DevelopmentSeedIds.SouthSectionBId));
    }

    [Fact]
    public async Task Student_can_access_only_own_supply_request()
    {
        await using var context = CreateContext();
        var service = new AssignmentAuthorizationService(context);

        Assert.True(await service.CanAccessSupplyRequestAsync(
            DevelopmentSeedIds.Student1Id,
            UserRole.Student,
            DevelopmentSeedIds.SampleRequest1Id));

        Assert.False(await service.CanAccessSupplyRequestAsync(
            DevelopmentSeedIds.Student2Id,
            UserRole.Student,
            DevelopmentSeedIds.SampleRequest1Id));
    }
}
