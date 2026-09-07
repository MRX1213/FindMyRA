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
    IQueryable<EmailLoginChallenge> EmailLoginChallenges { get; }

    void AddRefreshToken(RefreshToken token);
    void AddEmailLoginChallenge(EmailLoginChallenge challenge);
    void ClearTrackedChanges();
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
