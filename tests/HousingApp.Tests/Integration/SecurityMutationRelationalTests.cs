using HousingApp.Application.Common.Interfaces;
using HousingApp.Application.DTOs.Housing;
using HousingApp.Application.DTOs.Users;
using HousingApp.Application.Options;
using HousingApp.Application.Services;
using HousingApp.Domain.Entities;
using HousingApp.Domain.Enums;
using HousingApp.Infrastructure.Authorization;
using HousingApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HousingApp.Tests.Integration;

public sealed class LocalPostgresFactAttribute : FactAttribute
{
    public LocalPostgresFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("FINDMYRA_TEST_POSTGRES")))
            Skip = "Set FINDMYRA_TEST_POSTGRES to an isolated local PostgreSQL server (database creation required).";
    }
}

public sealed class SecurityMutationRelationalTests
{
    [LocalPostgresFact]
    public async Task Replay_of_ended_approval_cannot_restore_old_placement()
    {
        await using var fixture = await Fixture.CreateAsync();
        await using (var db = fixture.Context())
        {
            Assert.True((await Confirmations(db, new AuditService(db)).ConfirmAsync(fixture.OwnerId, UserRole.HousingAdmin,
                fixture.StudentId, new ConfirmHousingRequest(null, fixture.Version))).Succeeded);
            var assignment = await db.HousingAssignmentsSet.SingleAsync();
            assignment.Status = AssignmentStatus.Ended;
            assignment.EndsAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
        }
        await using var retry = fixture.Context();
        var result = await Confirmations(retry, new AuditService(retry)).ConfirmAsync(fixture.OwnerId, UserRole.HousingAdmin,
            fixture.StudentId, new ConfirmHousingRequest(null, fixture.Version));
        Assert.False(result.Succeeded);
        Assert.Equal("PENDING_STALE", result.ErrorCode);
        Assert.Equal(1, await retry.HousingAssignmentsSet.CountAsync());
    }

    [LocalPostgresFact]
    public async Task New_bed_approval_preserves_old_snapshot_and_ends_previous_assignment()
    {
        await using var fixture = await Fixture.CreateAsync();
        await using (var db = fixture.Context())
            Assert.True((await Confirmations(db, new AuditService(db)).ConfirmAsync(fixture.OwnerId, UserRole.HousingAdmin,
                fixture.StudentId, new ConfirmHousingRequest(null, fixture.Version))).Succeeded);
        await using (var db = fixture.Context())
        {
            var student = await db.UsersSet.SingleAsync(u => u.Id == fixture.StudentId);
            student.SelfReportedBedLocationCode = "D-A";
            student.UpdatedAt = fixture.Version.AddMinutes(1);
            await db.SaveChangesAsync();
        }
        await using (var db = fixture.Context())
            Assert.True((await Confirmations(db, new AuditService(db)).ConfirmAsync(fixture.OwnerId, UserRole.HousingAdmin,
                fixture.StudentId, new ConfirmHousingRequest(null, fixture.Version.AddMinutes(1)))).Succeeded);
        await using var check = fixture.Context();
        var history = await check.HousingAssignmentsSet.OrderBy(a => a.ApprovedReportVersion).ToListAsync();
        Assert.Equal(2, history.Count);
        Assert.Equal("C-A", history[0].ApprovedBedLocationCode);
        Assert.Equal(AssignmentStatus.Ended, history[0].Status);
        Assert.Equal("D-A", history[1].ApprovedBedLocationCode);
        Assert.Equal(AssignmentStatus.Active, history[1].Status);
    }

    [LocalPostgresFact]
    public async Task Rejection_audit_failure_rolls_back_pending_report()
    {
        await using var fixture = await Fixture.CreateAsync();
        await using var db = fixture.Context();
        await Assert.ThrowsAsync<IOException>(() => Confirmations(db, new FailingAudit()).RejectAsync(
            fixture.OwnerId, UserRole.HousingAdmin, fixture.StudentId, new RejectHousingRequest(fixture.Version)));
        await using var check = fixture.Context();
        var student = await check.UsersSet.SingleAsync(u => u.Id == fixture.StudentId);
        Assert.Equal("dorn", student.SelfReportedHouseCode);
        Assert.Equal("C-A", student.SelfReportedBedLocationCode);
        Assert.Equal(fixture.Version, student.UpdatedAt);
    }

    [LocalPostgresFact]
    public async Task Admin_create_audit_failure_rolls_back_new_user_and_assignment()
    {
        await using var fixture = await Fixture.CreateAsync();
        await using var db = fixture.Context();
        var service = new OwnerUserAdminService(db, new FailingAudit(), new SessionRevocationService(db, TimeProvider.System), TimeProvider.System);
        await Assert.ThrowsAsync<IOException>(() => service.CreateAsync(fixture.OwnerId,
            new AdminUserCreateRequest("new@example.edu", "New student", "Student", fixture.SectionId, null, null, null)));
        await using var check = fixture.Context();
        Assert.False(await check.UsersSet.AnyAsync(u => u.Email == "new@example.edu"));
        Assert.Empty(await check.HousingAssignmentsSet.ToListAsync());
    }

    [LocalPostgresFact]
    public async Task Database_rejects_duplicate_active_student_assignments()
    {
        await using var fixture = await Fixture.CreateAsync();
        await using var db = fixture.Context();
        using var suppression = db.SuppressStudentRaConversationProvisioning();
        db.HousingAssignmentsSet.AddRange(
            new HousingAssignment { Id = Guid.NewGuid(), UserId = fixture.StudentId, SectionId = fixture.SectionId, StartsAt = fixture.Version, Status = AssignmentStatus.Active },
            new HousingAssignment { Id = Guid.NewGuid(), UserId = fixture.StudentId, SectionId = fixture.SectionId, StartsAt = fixture.Version, Status = AssignmentStatus.Active });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [LocalPostgresFact]
    public async Task Confirmation_audit_failure_rolls_back_placement_and_preserves_report()
    {
        await using var fixture = await Fixture.CreateAsync();
        await using var db = fixture.Context();
        var service = Confirmations(db, new FailingAudit());
        await Assert.ThrowsAsync<IOException>(() => service.ConfirmAsync(fixture.OwnerId, UserRole.HousingAdmin,
            fixture.StudentId, new ConfirmHousingRequest(null, fixture.Version)));
        await using var check = fixture.Context();
        Assert.Empty(await check.HousingAssignmentsSet.ToListAsync());
        Assert.Equal(fixture.Version, (await check.UsersSet.SingleAsync(u => u.Id == fixture.StudentId)).UpdatedAt);
        Assert.Empty(await check.AuditEvents.ToListAsync());
    }

    [LocalPostgresFact]
    public async Task Admin_audit_failure_rolls_back_user_assignment_and_refresh_revocation()
    {
        await using var fixture = await Fixture.CreateAsync();
        await using var db = fixture.Context();
        var service = new OwnerUserAdminService(db, new FailingAudit(), new SessionRevocationService(db, TimeProvider.System), TimeProvider.System);
        await Assert.ThrowsAsync<IOException>(() => service.UpdateAsync(fixture.OwnerId, fixture.StudentId,
            new AdminUserUpdateRequest(null, "RA", null, fixture.SectionId, null, true)));
        await using var check = fixture.Context();
        Assert.Equal(UserRole.Student, (await check.UsersSet.SingleAsync(u => u.Id == fixture.StudentId)).Role);
        Assert.Null((await check.RefreshTokensSet.SingleAsync()).RevokedAt);
        Assert.Empty(await check.StaffAssignmentsSet.ToListAsync());
        Assert.Empty(await check.AuditEvents.ToListAsync());
    }

    [LocalPostgresFact]
    public async Task Concurrent_confirmations_are_conflicts_or_replays_not_duplicate_approvals()
    {
        await using var fixture = await Fixture.CreateAsync();
        async Task<bool> Confirm()
        {
            await using var db = fixture.Context();
            return (await Confirmations(db, new AuditService(db)).ConfirmAsync(fixture.OwnerId, UserRole.HousingAdmin,
                fixture.StudentId, new ConfirmHousingRequest(null, fixture.Version))).Succeeded;
        }
        var results = await Task.WhenAll(Confirm(), Confirm());
        Assert.Contains(true, results);
        // Explicit retries after a serialization conflict are safe.
        Assert.True(await Confirm());
        await using var check = fixture.Context();
        var assignment = Assert.Single(await check.HousingAssignmentsSet.ToListAsync());
        Assert.Equal(fixture.SectionId, assignment.SectionId);
        Assert.Equal("dorn", assignment.ApprovedHouseCode);
        Assert.Equal("1", assignment.ApprovedFloorCode);
        Assert.Equal("108", assignment.ApprovedRoomCode);
        Assert.Equal("C-A", assignment.ApprovedBedLocationCode);
        Assert.Equal("Upperclassman", assignment.ApprovedClassStanding);
        Assert.Equal(fixture.OwnerId, assignment.ApprovedByUserId);
        Assert.Equal(fixture.Version, assignment.ApprovedReportVersion);
        Assert.Single(await check.AuditEvents.ToListAsync());
    }

    [LocalPostgresFact]
    public async Task Self_report_change_after_read_conflicts_and_cannot_approve_stale_snapshot()
    {
        await using var fixture = await Fixture.CreateAsync();
        await using var db = fixture.Context();
        var audit = new CallbackAudit(async () =>
        {
            await using var other = fixture.Context();
            var student = await other.UsersSet.SingleAsync(u => u.Id == fixture.StudentId);
            student.SelfReportedBedLocationCode = "C-B";
            student.UpdatedAt = fixture.Version.AddMinutes(1);
            // Suppress provisioning to exercise a concurrent writer that does not share the advisory lock.
            using var suppression = other.SuppressStudentRaConversationProvisioning();
            await other.SaveChangesAsync();
        }, new AuditService(db));
        var result = await Confirmations(db, audit).ConfirmAsync(fixture.OwnerId, UserRole.HousingAdmin,
            fixture.StudentId, new ConfirmHousingRequest(null, fixture.Version));
        // A serial ordering may approve the previous report, but it must never claim the new report approved.
        await using var check = fixture.Context();
        var student = await check.UsersSet.SingleAsync(u => u.Id == fixture.StudentId);
        Assert.Equal("C-B", student.SelfReportedBedLocationCode);
        if (result.Succeeded)
        {
            Assert.Equal("C-A", (await check.HousingAssignmentsSet.SingleAsync()).ApprovedBedLocationCode);
            var pending = await Confirmations(check, new AuditService(check)).ListPendingAsync(fixture.OwnerId, UserRole.HousingAdmin);
            Assert.Contains(pending.Value!.Items, item => item.UserId == fixture.StudentId);
        }
        else
        {
            Assert.Equal("PENDING_STALE", result.ErrorCode);
            Assert.Empty(await check.HousingAssignmentsSet.ToListAsync());
        }
    }

    private static HousingConfirmationService Confirmations(HousingDbContext db, IAuditService audit) =>
        new(db, new AssignmentAuthorizationService(db), new CatalogSectionMappingService(db), new HousingCatalogService(),
            audit, TimeProvider.System, Options.Create(new HousingConfirmationOptions()));

    private sealed class FailingAudit : IAuditService
    {
        public Task LogAsync(Guid? actorUserId, string action, string resourceType, string? resourceId,
            AuditResult result, object? metadata = null, CancellationToken cancellationToken = default) =>
            throw new IOException("Injected audit failure");
    }

    private sealed class CallbackAudit(Func<Task> callback, IAuditService inner) : IAuditService
    {
        public async Task LogAsync(Guid? actorUserId, string action, string resourceType, string? resourceId,
            AuditResult result, object? metadata = null, CancellationToken cancellationToken = default)
        {
            await callback();
            await inner.LogAsync(actorUserId, action, resourceType, resourceId, result, metadata, cancellationToken);
        }
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly string _connection;
        public Guid OwnerId { get; } = Guid.NewGuid();
        public Guid StudentId { get; } = Guid.NewGuid();
        public Guid SectionId { get; } = Guid.NewGuid();
        public DateTimeOffset Version { get; } = new(2026, 10, 21, 12, 0, 0, TimeSpan.Zero);
        private Fixture(string connection) => _connection = connection;
        public HousingDbContext Context() => new(new DbContextOptionsBuilder<HousingDbContext>().UseNpgsql(_connection).Options);
        public static async Task<Fixture> CreateAsync()
        {
            var builder = new Npgsql.NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("FINDMYRA_TEST_POSTGRES"));
            if (builder.Host is not ("localhost" or "127.0.0.1" or "::1"))
                throw new InvalidOperationException("Relational tests only allow a local PostgreSQL server.");
            builder.Database = $"findmyra_test_{Guid.NewGuid():N}";
            var fixture = new Fixture(builder.ConnectionString);
            await using var db = fixture.Context();
            await db.Database.MigrateAsync();
            var hallId = Guid.NewGuid();
            db.ResidenceHalls.Add(new ResidenceHall { Id = hallId, Name = "Test hall", Campus = "Test", CatalogHouseCode = "dorn", IsActive = true });
            db.SectionsSet.Add(new Section { Id = fixture.SectionId, ResidenceHallId = hallId, Name = "Test section", Floor = 1, IsActive = true });
            db.UsersSet.AddRange(
                new User { Id = fixture.OwnerId, UniversityUserId = fixture.OwnerId.ToString(), Email = "owner@example.edu", NormalizedEmail = "owner@example.edu", DisplayName = "Owner", Role = UserRole.HousingAdmin, IsOwner = true, IsActive = true, CreatedAt = fixture.Version, UpdatedAt = fixture.Version },
                new User { Id = fixture.StudentId, UniversityUserId = fixture.StudentId.ToString(), Email = "student@example.edu", NormalizedEmail = "student@example.edu", DisplayName = "Student", Role = UserRole.Student, ClassStanding = ClassStanding.Upperclassman, IsActive = true, CreatedAt = fixture.Version, UpdatedAt = fixture.Version, SelfReportedHouseCode = "dorn", SelfReportedFloorCode = "1", SelfReportedRoomCode = "108", SelfReportedBedLocationCode = "C-A" });
            db.RefreshTokensSet.Add(new RefreshToken { Id = Guid.NewGuid(), UserId = fixture.StudentId, TokenHash = "test-only-hash", CreatedAt = fixture.Version, ExpiresAt = fixture.Version.AddDays(30) });
            await db.SaveChangesAsync();
            return fixture;
        }
        public async ValueTask DisposeAsync()
        {
            await using var db = Context();
            await db.Database.EnsureDeletedAsync();
        }
    }
}
