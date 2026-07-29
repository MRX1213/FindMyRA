using HousingApp.Domain.Entities;

namespace HousingApp.Application.Common.Interfaces;

public interface IApplicationDbContext
{
    IQueryable<User> Users { get; }
    IQueryable<HousingAssignment> HousingAssignments { get; }
    IQueryable<StaffAssignment> StaffAssignments { get; }
    IQueryable<SupplyRequest> SupplyRequests { get; }
    IQueryable<Conversation> Conversations { get; }
    IQueryable<ConversationMember> ConversationMembers { get; }
    IQueryable<Section> Sections { get; }
    IQueryable<RefreshToken> RefreshTokens { get; }

    void AddRefreshToken(RefreshToken token);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
