using HousingApp.Application.Common.Interfaces;
using HousingApp.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace HousingApp.Infrastructure.Data;

public class HousingDbContext : DbContext, IApplicationDbContext
{
    private const long StudentRaProvisioningLockKey = 4_607_139_854_216_357_219L;
    private int _studentRaConversationProvisioningSuppression;

    public HousingDbContext(DbContextOptions<HousingDbContext> options) : base(options)
    {
    }

    public DbSet<User> UsersSet => Set<User>();
    public DbSet<ResidenceHall> ResidenceHalls => Set<ResidenceHall>();
    public DbSet<Section> SectionsSet => Set<Section>();
    public DbSet<HousingAssignment> HousingAssignmentsSet => Set<HousingAssignment>();
    public DbSet<StaffAssignment> StaffAssignmentsSet => Set<StaffAssignment>();
    public DbSet<SupplyItem> SupplyItems => Set<SupplyItem>();
    public DbSet<SupplyRequest> SupplyRequestsSet => Set<SupplyRequest>();
    public DbSet<SupplyRequestItem> SupplyRequestItems => Set<SupplyRequestItem>();
    public DbSet<TaskItem> Tasks => Set<TaskItem>();
    public DbSet<Equipment> Equipment => Set<Equipment>();
    public DbSet<EquipmentCheckout> EquipmentCheckouts => Set<EquipmentCheckout>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<Conversation> ConversationsSet => Set<Conversation>();
    public DbSet<ConversationMember> ConversationMembersSet => Set<ConversationMember>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();
    public DbSet<InAppNotification> InAppNotifications => Set<InAppNotification>();
    public DbSet<NotificationOutboxEntry> NotificationOutboxEntries => Set<NotificationOutboxEntry>();
    public DbSet<DevicePushToken> DevicePushTokens => Set<DevicePushToken>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<RefreshToken> RefreshTokensSet => Set<RefreshToken>();
    public DbSet<EmailLoginChallenge> EmailLoginChallengesSet => Set<EmailLoginChallenge>();

    IQueryable<User> IApplicationDbContext.Users => UsersSet;
    IQueryable<HousingAssignment> IApplicationDbContext.HousingAssignments => HousingAssignmentsSet;
    IQueryable<StaffAssignment> IApplicationDbContext.StaffAssignments => StaffAssignmentsSet;
    IQueryable<SupplyRequest> IApplicationDbContext.SupplyRequests => SupplyRequestsSet;
    IQueryable<Conversation> IApplicationDbContext.Conversations => ConversationsSet;
    IQueryable<ConversationMember> IApplicationDbContext.ConversationMembers => ConversationMembersSet;
    IQueryable<Section> IApplicationDbContext.Sections => SectionsSet;
    IQueryable<ResidenceHall> IApplicationDbContext.ResidenceHalls => ResidenceHalls;
    IQueryable<RefreshToken> IApplicationDbContext.RefreshTokens => RefreshTokensSet;
    IQueryable<EmailLoginChallenge> IApplicationDbContext.EmailLoginChallenges => EmailLoginChallengesSet;
    IQueryable<InAppNotification> IApplicationDbContext.InAppNotifications => InAppNotifications;
    IQueryable<NotificationOutboxEntry> IApplicationDbContext.NotificationOutboxEntries => NotificationOutboxEntries;
    IQueryable<DevicePushToken> IApplicationDbContext.DevicePushTokens => DevicePushTokens;

    public void AddUser(User user) => UsersSet.Add(user);
    public void AddRefreshToken(RefreshToken token) => RefreshTokensSet.Add(token);
    public void AddEmailLoginChallenge(EmailLoginChallenge challenge) => EmailLoginChallengesSet.Add(challenge);
    public void AddHousingAssignment(HousingAssignment assignment) => HousingAssignmentsSet.Add(assignment);
    public void AddStaffAssignment(StaffAssignment assignment) => StaffAssignmentsSet.Add(assignment);
    public void AddInAppNotification(InAppNotification notification) => InAppNotifications.Add(notification);
    public void AddNotificationOutboxEntry(NotificationOutboxEntry entry) => NotificationOutboxEntries.Add(entry);
    public void AddDevicePushToken(DevicePushToken token) => DevicePushTokens.Add(token);
    public void ClearTrackedChanges() => ChangeTracker.Clear();

    public async Task<T> ExecuteSerializableAsync<T>(Func<Task<T>> operation, CancellationToken cancellationToken = default)
    {
        if (!Database.IsRelational())
        {
            // InMemory supports behavior tests only, not transactional guarantees.
            return await operation();
        }

        if (Database.CurrentTransaction is not null)
            throw new InvalidOperationException("Security mutations must own their transaction.");

        if (ChangeTracker.HasChanges())
            throw new InvalidOperationException("Security mutations require a clean unit of work.");
        ChangeTracker.Clear(); // Never authorize or version-check a previously tracked snapshot.
        await using var transaction = await Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        try
        {
            await AcquireStudentRaProvisioningLockAsync(true, cancellationToken);
            var result = await operation();
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch (Exception exception)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            ChangeTracker.Clear();
            if (exception is DbUpdateConcurrencyException || IsTransactionConflict(exception))
                throw new MutationConflictException("Concurrent mutation; reload and retry.", exception);
            throw;
        }
    }

    private static bool IsTransactionConflict(Exception exception) =>
        exception is Npgsql.PostgresException { SqlState: "40001" or "40P01" or "23505" } ||
        (exception.InnerException is not null && IsTransactionConflict(exception.InnerException));

    public IDisposable SuppressStudentRaConversationProvisioning()
    {
        _studentRaConversationProvisioningSuppression++;
        return new ProvisioningSuppression(this);
    }

    public void EnsureStudentRaConversations()
    {
        using var transaction = BeginProvisioningTransactionIfNeeded(true);
        try
        {
            AcquireStudentRaProvisioningLock(true);
            if (StudentRaConversationProvisioner.Stage(this, DateTimeOffset.UtcNow))
            {
                base.SaveChanges();
            }

            transaction?.Commit();
        }
        catch
        {
            transaction?.Rollback();
            throw;
        }
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        var shouldProvision = acceptAllChangesOnSuccess && ShouldProvisionStudentRaConversations();
        using var transaction = BeginProvisioningTransactionIfNeeded(shouldProvision);
        try
        {
            AcquireStudentRaProvisioningLock(shouldProvision);
            var result = base.SaveChanges(acceptAllChangesOnSuccess);
            if (shouldProvision && StudentRaConversationProvisioner.Stage(this, DateTimeOffset.UtcNow))
            {
                result += base.SaveChanges(acceptAllChangesOnSuccess);
            }

            transaction?.Commit();
            return result;
        }
        catch
        {
            transaction?.Rollback();
            throw;
        }
    }

    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        var shouldProvision = acceptAllChangesOnSuccess && ShouldProvisionStudentRaConversations();
        var transaction = await BeginProvisioningTransactionIfNeededAsync(shouldProvision, cancellationToken);
        try
        {
            await AcquireStudentRaProvisioningLockAsync(shouldProvision, cancellationToken);
            var result = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            if (shouldProvision && await StudentRaConversationProvisioner.StageAsync(
                    this,
                    DateTimeOffset.UtcNow,
                    cancellationToken))
            {
                result += await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            }

            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            return result;
        }
        catch
        {
            if (transaction is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            throw;
        }
        finally
        {
            if (transaction is not null)
            {
                await transaction.DisposeAsync();
            }
        }
    }

    private void AcquireStudentRaProvisioningLock(bool shouldProvision)
    {
        if (shouldProvision && Database.ProviderName?.Contains("Npgsql", StringComparison.Ordinal) == true)
        {
            Database.ExecuteSqlInterpolated($"SELECT pg_advisory_xact_lock({StudentRaProvisioningLockKey})");
        }
    }

    private async Task AcquireStudentRaProvisioningLockAsync(
        bool shouldProvision,
        CancellationToken cancellationToken)
    {
        if (shouldProvision && Database.ProviderName?.Contains("Npgsql", StringComparison.Ordinal) == true)
        {
            await Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock({StudentRaProvisioningLockKey})",
                cancellationToken);
        }
    }

    private IDbContextTransaction? BeginProvisioningTransactionIfNeeded(bool shouldProvision) =>
        shouldProvision && Database.IsRelational() && Database.CurrentTransaction is null
            ? Database.BeginTransaction()
            : null;

    private async Task<IDbContextTransaction?> BeginProvisioningTransactionIfNeededAsync(
        bool shouldProvision,
        CancellationToken cancellationToken) =>
        shouldProvision && Database.IsRelational() && Database.CurrentTransaction is null
            ? await Database.BeginTransactionAsync(cancellationToken)
            : null;

    private bool ShouldProvisionStudentRaConversations() =>
        _studentRaConversationProvisioningSuppression == 0 && ChangeTracker.Entries().Any(entry =>
            (entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted) &&
            entry.Entity is User or HousingAssignment or StaffAssignment);

    private sealed class ProvisioningSuppression(HousingDbContext context) : IDisposable
    {
        private HousingDbContext? _context = context;

        public void Dispose()
        {
            if (_context is null)
            {
                return;
            }

            _context._studentRaConversationProvisioningSuppression--;
            _context = null;
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HousingDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
