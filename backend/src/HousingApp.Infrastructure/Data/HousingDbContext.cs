using HousingApp.Application.Common.Interfaces;
using HousingApp.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HousingApp.Infrastructure.Data;

public class HousingDbContext : DbContext, IApplicationDbContext
{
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
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<RefreshToken> RefreshTokensSet => Set<RefreshToken>();

    IQueryable<User> IApplicationDbContext.Users => UsersSet;
    IQueryable<HousingAssignment> IApplicationDbContext.HousingAssignments => HousingAssignmentsSet;
    IQueryable<StaffAssignment> IApplicationDbContext.StaffAssignments => StaffAssignmentsSet;
    IQueryable<SupplyRequest> IApplicationDbContext.SupplyRequests => SupplyRequestsSet;
    IQueryable<Conversation> IApplicationDbContext.Conversations => ConversationsSet;
    IQueryable<ConversationMember> IApplicationDbContext.ConversationMembers => ConversationMembersSet;
    IQueryable<Section> IApplicationDbContext.Sections => SectionsSet;
    IQueryable<RefreshToken> IApplicationDbContext.RefreshTokens => RefreshTokensSet;

    public void AddRefreshToken(RefreshToken token) => RefreshTokensSet.Add(token);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HousingDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
